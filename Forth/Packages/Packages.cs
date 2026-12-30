using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth;

internal static partial class Packages {
    private record Source(string Url, string Git, string? Local, string By);

    private record Request(Dependency Dependency, string? From, string By);

    private record Choice(string Name, string Tag, Release Release, Source Source, string By, string Folder, string Commit, string Hash, Release? Needs);

    public const string Folder = "packages";
    public const string LockFile = "project.lock";

    private const string Root = "project.fth";

    public static string? UserFolder =>
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify) is { Length: > 0 } data ? Path.Combine(data, "ians-forth") : null;

    public static string? FindProject(string? start) {
        for (var folder = string.IsNullOrEmpty(start) ? null : Path.GetFullPath(start); folder is not null; folder = Path.GetDirectoryName(folder)) {
            if (File.Exists(Path.Combine(folder, Project.FileName))) {
                return folder;
            }
        }

        return null;
    }

    public static bool IsPackage(string path) =>
        Project.IsName(path);

    public static Location? FirstParty(State state, string name, string[] inner) {
        if (!Forth.FirstParty.IsPackage(name)) {
            return null;
        }

        var path = string.Join('/', [name, .. inner.Length > 0 ? inner : [$"{name}.fth"]]);

        if (state.FirstParty.Kind(path) != PathKind.File) {
            return null;
        }

        if (!state.PackageScopes.ContainsKey(name)) {
            state.PackageScopes[name] = new(name, name, [], null);
        }

        return new(path, false, name, state.FirstParty);
    }

    public static bool TryFind(State state, string path, out Location? found) {
        found = null;

        if (Path.IsPathRooted(path)) {
            return false;
        }

        var parts = path.Split(OperatingSystem.IsWindows() ? ['/', '\\'] : ['/']);

        if (!Project.IsName(parts[0]) || parts.Skip(1).Any(part => part is "" or "." or "..")) {
            return false;
        }

        var home = Home(state);
        var scope = state.Job.Scope ?? home.Scope;
        var name = parts[0];

        if (scope.Names.TryGetValue(name, out var dependency)) {
            found = Installed(state, home, scope, dependency, parts[1..]);
            return true;
        }

        if (FirstParty(state, name, parts[1..]) is { } first) {
            found = first;
            return true;
        }

        if (parts.Length > 1) {
            return false;
        }

        throw new Interruption(new Error(Errors.MissingFile, Undeclared(state, home, scope, name)));
    }

    private static Location? Installed(State state, Home home, Scope scope, Dependency dependency, string[] inner) {
        var name = dependency.Name;
        var key = Key(dependency.Url);
        var root = home.Bundled ? $"{Folder}/{key}" : Path.Combine(home.Packages, key ?? "");
        Locked? locked = null;

        if (home.Bundled) {
            if (key is null) {
                return null;
            }
        }
        else if (key is null || !home.Lock.TryGetValue(key, out locked) || !Satisfies(locked.Tag, dependency.Tag)) {
            throw new Interruption(new Error(Errors.MissingFile, Unlocked(home.User, scope.Name, dependency)));
        }
        else if (!Directory.Exists(root)) {
            throw new Interruption(new Error(Errors.MissingFile, Missing(home.User, name, Shown(home.User, home.Packages, key))));
        }

        if (!state.PackageScopes.TryGetValue(root, out var package)) {
            if (locked is not null && Hash(root) != locked.Hash) {
                throw new Interruption(new Error(Errors.FileError, Changed(home.User, name, locked.Tag, Shown(home.User, home.Packages, key!))));
            }

            package = Open(state, root, name, home.Bundled);
            state.PackageScopes[root] = package;
        }

        string[] file = inner.Length > 0 ? inner : package.Main is { } main ? main.Split('/') : [$"{name}.fth"];

        if (file.Any(part => part is "" or "." or "..") || Path.IsPathRooted(file[0])) {
            return null;
        }

        if (home.Bundled) {
            return state.Bundle!.Find($"{root}/{string.Join('/', file)}") is string bundled ? new(bundled, true, root) : null;
        }

        var path = Path.Combine([root, .. file]);

        return File.Exists(path) ? new(path, false, root) : null;
    }

    private static Scope Open(State state, string root, string name, bool bundled) {
        var path = bundled ? $"{root}/{Project.FileName}" : Path.Combine(root, Project.FileName);
        Stream stream;

        try {
            if (bundled ? state.Bundle!.Find(path) is null : !File.Exists(path)) {
                return new(name, root, [], null);
            }

            stream = bundled ? state.Bundle!.Open(path) : new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            throw new Interruption(new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}"));
        }

        var (project, result) = Project.Read(state, stream, path, root, bundled);

        if (result is Error error) {
            throw new Interruption(error);
        }

        if (Project.Refusal(name, project.Needs, state.Version) is string refused) {
            throw new Interruption(new Error(Errors.NewerVersion, refused));
        }

        return new(name, root, project.Dependencies.ToDictionary(dependency => dependency.Name), project.Main);
    }

    private static Home Home(State state) {
        if (state.Bundle is { } bundle) {
            if (state.PackageHome is null) {
                var names = bundle.Find(Project.FileName) is string file ? Names(state, bundle.Open(file), file, "", bundled: true) : [];
                state.PackageHome = new("", null, false, true, Folder, new(null, "", names, null), [], default, default);
            }

            return state.PackageHome;
        }

        var start = state.Main is { } main ? Path.GetDirectoryName(main)! : WorkingFolder.Current ?? "";
        var known = state.PackageHome;
        var folder = known is { User: false } && known.Start == start ? known.Folder : FindProject(start);
        var user = folder is null;

        folder ??= UserFolder;

        var project = folder is null ? null : Path.Combine(folder, Project.FileName);
        var lockFile = folder is null ? null : Path.Combine(folder, LockFile);
        var written = project is null ? default : File.GetLastWriteTimeUtc(project);
        var locking = lockFile is null ? default : File.GetLastWriteTimeUtc(lockFile);

        if (known is not null && known.Start == start && known.Folder == folder && known.ProjectTime == written && known.LockTime == locking) {
            return known;
        }

        Dictionary<string, Dependency> dependencies = [];

        if (project is not null && File.Exists(project)) {
            try {
                dependencies = Names(state, new FileStream(project, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), project, folder!, bundled: false);
            }
            catch (Exception exception) when (exception is (IOException and not Interruption) or UnauthorizedAccessException) {
                throw new Interruption(new Error(Errors.FileError, $"Unable to read {project}: {exception.Message}"));
            }
        }

        Dictionary<string, Locked> locked = [];

        if (lockFile is not null) {
            foreach (var entry in ReadLock(lockFile)) {
                if (Key(entry.Url) is string key) {
                    locked[key] = entry;
                }
            }
        }

        return state.PackageHome = new(start, folder, user, false, folder is null ? "" : Path.Combine(folder, Folder), new(null, folder ?? "", dependencies, null), locked, written, locking);
    }

    private static Dictionary<string, Dependency> Names(State state, Stream stream, string path, string folder, bool bundled) {
        var (project, result) = Project.Read(state, stream, path, folder, bundled);

        return result is Error error ? throw new Interruption(error) : project.Dependencies.ToDictionary(dependency => dependency.Name);
    }

    private static string? Beside(State state, string name) {
        for (var i = state.Sources.Count - 1; i >= 0; i--) {
            if (state.Sources[i] is FileSource { FileSystem: null } file) {
                var path = Path.Combine(file.Folder, name);

                if (file.Bundled ? state.Bundle!.Find(path) is not null : File.Exists(path)) {
                    return $"beside {Path.GetFileName(file.Path)}";
                }

                break;
            }

            if (state.Sources[i] is FileSource) {
                break;
            }
        }

        return state.Bundle is null && File.Exists(name) ? "in the current folder" : null;
    }

    private static string Undeclared(State state, Home home, Scope scope, string name) {
        if (scope.Name is { } package) {
            return $"{package} requires {name}, but {package}'s project.fth doesn't depend on it. A package can only require what its project.fth depends on, so {package}'s author has to add a DEPENDS line for {name}.";
        }

        var start = home.User ? $"Package not found: {name}. Your packages folder doesn't have it" : $"Package not found: {name}. project.fth doesn't depend on it";

        return Beside(state, name) is { } where
            ? $"{start}. There's a file named {name} {where}, and to load it instead, write REQUIRE ./{name}."
            : home.User
                ? $"{start}, so get it with ians-forth --get {name} URL TAG."
                : $"{start}, so add it with ians-forth --get {name} URL TAG.";
    }

    private static string Unlocked(bool user, string? package, Dependency dependency) {
        var owner = package is not null ? $"{package}'s project.fth" : user ? "Your packages folder" : "project.fth";
        var locks = !user ? "project.lock" : package is null ? "its lock" : "your packages folder's lock";

        return $"{owner} asks for {dependency.Name} {dependency.Tag} from {dependency.Url}, but {locks} doesn't have it, so run ians-forth --get.";
    }

    private static string Missing(bool user, string name, string folder) =>
        $"Package not found: {name}. {(user ? "Your packages folder lists it" : "project.lock has it")}, but {folder} isn't there, so run ians-forth --get.";

    private static string Changed(bool user, string name, string tag, string folder) =>
        $"The files in {folder} don't match {(user ? "your packages folder's lock" : "project.lock")}: something changed them after --get fetched {name} {tag}. Run ians-forth --get to put them back.";

    private static string Shown(bool user, string packages, string key) =>
        user ? Path.Combine(packages, key) : $"{Folder}/{key}";

    private static bool Satisfies(string locked, string wanted) =>
        Release.Parse(locked, tagged: true) is { } have
        && Release.Parse(wanted, tagged: true) is { } want
        && have.Major == want.Major
        && (want.Major > 0 || have.Minor == want.Minor)
        && have.CompareTo(want) >= 0;

    public static string? Key(string url) {
        List<string> parts;

        if (Local(url)) {
            var trimmed = url.TrimEnd('/', '\\');
            parts = [trimmed[(trimmed.LastIndexOfAny(['/', '\\']) + 1)..]];
        }
        else if (Remote().Match(url) is { Success: true } remote) {
            parts = [remote.Groups["host"].Value.ToLowerInvariant(), .. remote.Groups["path"].Value.Split('/', StringSplitOptions.RemoveEmptyEntries)];
        }
        else if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "ssh") {
            parts = [uri.Host.ToLowerInvariant(), .. uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)];
        }
        else {
            return null;
        }

        if (parts.Count > 1 && parts[^1].EndsWith(".git", StringComparison.Ordinal)) {
            parts[^1] = parts[^1][..^4];
        }

        return parts.All(part => part.Length > 0 && !part.StartsWith('.') && !part.EndsWith(' ') && part.All(c => !char.IsControl(c) && !"\\/:*?\"<>|".Contains(c)))
            ? string.Join('/', parts)
            : null;
    }

    public static Result Load(State state, Location found, Func<Result> include) {
        var root = found.Package!;
        var package = state.PackageScopes[root];
        var name = package.Name!;
        var known = state.PackageLists.TryGetValue(root, out var earlier) && state.WordLists.Contains(earlier);
        var list = List(state, found, root, name);
        var start = list.History.Count;
        var order = state.Order.ToArray();
        var current = state.Compiler.Current;
        var radix = state.Memory[State.Base];
        var stack = state.Stack;
        var (declaring, implementing) = (state.Compiler.Declaring, state.Compiler.Implementing);
        var job = state.Job;
        var folder = job.PackageFolder;
        var scope = job.Scope;
        var seals = job.Seals;

        Seal[] sealing = [.. state.WordLists.Take(state.BuiltInLists).Select(builtIn => new Seal(builtIn.History.Count))];

        job.Seals = sealing;
        state.Seal(sealing);
        state.SetOrder([list, state.Forth]);

        state.Compiler.Current = list;
        state.Memory[State.Base] = 10;
        state.Stack = new();
        state.Compiler.Declaring = null;
        state.Compiler.Implementing = null;
        job.PackageFolder = found.FileSystem is not null ? null : found.Bundled ? Path.Combine(state.Bundle!.Executable, root) : root;
        job.Scope = package;

        Result result;
        var failed = false;

        try {
            result = include();

            if (result is Ok && state.Stack.Count is > 0 and var left) {
                result = new Error(Errors.ControlMismatch, $"{name} left {left} {(left == 1 ? "item" : "items")} on the stack, but a package has to leave it empty. Check that each PACKAGE has its END-PACKAGE.");
            }

            if (result is Ok && found.FileSystem == state.FirstParty) {
                Forth.FirstParty.Document(name, list);
            }

            if (result is Ok && state.WordLists.IndexOf(list) is >= 0 and var index && index < state.BuiltInLists) {
                state.PackageWords[root] = [.. sealing[index].Added];
            }

            failed = result is not Ok;
        }
        finally {
            if (failed) {
                list.Truncate(start);

                if (!known && state.PackageLists.TryGetValue(root, out var made) && made == list) {
                    state.PackageLists.Remove(root);
                }
            }

            if (seals is not null) {
                for (var i = 0; i < seals.Length; i++) {
                    seals[i].Absorb(sealing[i]);
                }
            }

            job.Seals = seals;
            state.Seal(seals);
            state.SetOrder(order.Where(state.WordLists.Contains));

            state.Compiler.Current = state.WordLists.Contains(current) ? current : state.Forth;
            state.Memory[State.Base] = radix;
            state.Stack = stack;
            state.Compiler.Declaring = declaring;
            state.Compiler.Implementing = implementing;
            job.PackageFolder = folder;
            job.Scope = scope;
        }

        return result is Ok ? Use(state, found) : result;
    }

    public static Result Use(State state, Location found) {
        if (!state.PackageLists.TryGetValue(found.Package!, out var list) || !state.WordLists.Contains(list)) {
            return Result.Ok;
        }

        var index = state.WordLists.IndexOf(list);

        if (index < state.BuiltInLists) {
            if (state.Job.Seals is { } seals && state.PackageWords.TryGetValue(found.Package!, out var added)) {
                foreach (var word in added) {
                    if (!seals[index].TryGet(word.Name, out var known) || !ReferenceEquals(known, word)) {
                        seals[index].Remember(word);
                    }
                }
            }

            return Result.Ok;
        }

        if (state.Order.Contains(list)) {
            return Result.Ok;
        }

        List<WordList> order = [.. state.Order];
        var at = order.IndexOf(state.Forth) is >= 0 and var forth ? forth + 1 : order.Count;

        order.Insert(at, list);
        state.SetOrder(order);

        foreach (var word in state.Contents(list).Reverse()) {
            if (order.Take(at).FirstOrDefault(other => other.TryGet(word.Name, out _)) is { } above) {
                state.Warn($"{word.Name} in {list.Name} is hidden by {word.Name} in {above.Name}.", "hidden-word");
            }
            else if (order.Skip(at + 1).FirstOrDefault(other => other.TryGet(word.Name, out _)) is { } below) {
                state.Warn($"{word.Name} in {list.Name} hides {word.Name} in {below.Name}.", "hidden-word");
            }
        }

        return Result.Ok;
    }

    private static WordList List(State state, Location found, string root, string name) {
        if (state.PackageLists.TryGetValue(root, out var list) && state.WordLists.Contains(list)) {
            return list;
        }

        list = found.FileSystem == state.FirstParty && Forth.FirstParty.List(name) is { } builtIn
            ? state.WordLists.First(candidate => candidate.Name == builtIn)
            : state.CreateWordList(name);
        state.PackageLists[root] = list;

        return list;
    }

    public static (Project? Project, string? Error) Read(string folder) {
        var path = Path.Combine(folder, Project.FileName);

        if (!File.Exists(path)) {
            return (new Project(folder), null);
        }

        var state = new State(new Output(TextWriter.Null), new Input(TextReader.Null), [], TextWriter.Null);

        try {
            var (project, result) = Project.Read(state, File.OpenRead(path), path, folder);
            return result is Error error ? (null, error.Message) : (project, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return (null, $"Unable to read {path}: {exception.Message}");
        }
    }

    public static string? Get(string folder, Dependency? added, Action<string> report, Release? running) {
        if (added is not null && Check(added) is string invalid) {
            return invalid;
        }

        var (project, unreadable) = Read(folder);

        if (project is null) {
            return unreadable;
        }

        var user = folder == UserFolder;
        List<Dependency> wanted = [.. project.Dependencies];

        if (added is not null) {
            string? local = null;

            if (Local(added.Url) && !WorkingFolder.TryFull(added.Url, out local)) {
                return $"Unable to get {added.Name} from {added.Url}: {WorkingFolder.Deleted}";
            }

            var url = local is not null ? Portable(local, folder, user) : added.Url;
            var at = wanted.FindIndex(dependency => dependency.Name == added.Name);

            added = added with { Url = url };

            if (at >= 0) {
                wanted[at] = added;
            }
            else {
                wanted.Add(added);
            }
        }

        if (Project.Refusal(user ? "Your packages folder" : Root, project.Needs, running) is string refused) {
            return refused;
        }

        var locked = ReadLock(Path.Combine(folder, LockFile));
        var temporary = Directory.CreateTempSubdirectory("ians-forth-").FullName;

        try {
            Dictionary<string, Choice> chosen = [];
            Queue<Request> queue = new(wanted.Select(dependency => new Request(dependency, folder, Root)));

            while (queue.TryDequeue(out var request)) {
                var (dependency, from, by) = request;
                var name = dependency.Name;

                var (source, refusal) = Locate(dependency, from, by, folder, user);

                if (source is null) {
                    return refusal;
                }

                if (Key(source.Url) is null) {
                    return $"{by} gets {name} from {dependency.Url}, but --get can't name a folder after it.";
                }

                var release = Release.Parse(dependency.Tag, tagged: true)!.Value;

                if (chosen.TryGetValue(source.Url, out var previous)) {
                    if (previous.Release.Major != release.Major) {
                        return $"{previous.By} needs {name} {previous.Tag}, but {by} needs {name} {dependency.Tag}, which has a different major version.";
                    }

                    if (release.Major == 0 && previous.Release.Minor != release.Minor) {
                        return $"{previous.By} needs {name} {previous.Tag}, but {by} needs {name} {dependency.Tag}, which has a different minor version, and before 1.0 that can break programs as a new major version can.";
                    }

                    if (release.CompareTo(previous.Release) <= 0) {
                        continue;
                    }
                }

                var target = Path.Combine(temporary, $"{queue.Count}-{chosen.Count}-{name}@{dependency.Tag}");

                if (Fetch(source.Git, dependency.Tag, target, out var commit) is string failed) {
                    return $"Unable to get {name} {dependency.Tag} from {source.Url}: {Inside(source.Local, folder, user) ?? failed}";
                }

                var hash = Hash(target);

                if (locked.Find(entry => entry.Url == source.Url && entry.Tag == dependency.Tag) is { } entry && (entry.Commit != commit || entry.Hash != hash)) {
                    var change = entry.Commit != commit ? $"commit {commit}, where {LockFile} has {entry.Commit}" : $"different files from the ones {LockFile} has";

                    return $"The tag {dependency.Tag} of {name} has moved: it now gives {change}. Ask the package's author why, and if you trust the change, delete {name}'s line from {LockFile} and run --get again.";
                }

                var (needed, broken) = Read(target);

                if (needed is null) {
                    return $"{name} {dependency.Tag}: {broken}";
                }

                chosen[source.Url] = new(previous?.Name ?? name, dependency.Tag, release, source, by, target, commit, hash, needed.Needs);

                foreach (var next in needed.Dependencies) {
                    queue.Enqueue(new(next, source.Local, $"{name} {dependency.Tag}"));
                }
            }

            foreach (var choice in chosen.Values) {
                if (Project.Refusal($"{choice.Name} {choice.Tag}", choice.Needs, running) is string needs) {
                    return needs;
                }
            }

            List<Choice> ordered = [.. chosen.Values];

            ordered.Sort((one, other) => string.CompareOrdinal(one.Name, other.Name) is not 0 and var order ? order : string.CompareOrdinal(one.Source.Url, other.Source.Url));

            foreach (var first in ordered) {
                foreach (var second in ordered) {
                    var (one, other) = (Key(first.Source.Url)!, Key(second.Source.Url)!);

                    if (first != second && (one.Equals(other, StringComparison.OrdinalIgnoreCase) || other.StartsWith($"{one}/", StringComparison.OrdinalIgnoreCase))) {
                        return $"Two repositories would land in {Folder}/{one}: {first.Source.Url} and {second.Source.Url}.";
                    }
                }
            }

            var packages = Path.Combine(folder, Folder);
            HashSet<string> kept = [];
            List<string> removed = [];

            Directory.CreateDirectory(packages);

            foreach (var choice in ordered) {
                kept.Add(Key(choice.Source.Url)!);
            }

            foreach (var entry in locked) {
                var dropped = !chosen.ContainsKey(entry.Url);

                foreach (var old in (string?[])[dropped ? Key(entry.Url) : null, entry.Name]) {
                    if (old is not null && !kept.Contains(old) && Directory.Exists(Path.Combine(packages, old))) {
                        Delete(Path.Combine(packages, old));

                        if (dropped && !removed.Contains(entry.Name)) {
                            removed.Add(entry.Name);
                        }
                    }
                }
            }

            foreach (var choice in ordered) {
                var target = Path.Combine(packages, Key(choice.Source.Url)!);

                if (Directory.Exists(target)) {
                    Delete(target);
                }

                Copy(choice.Folder, target);
                report($"Got {choice.Name} {choice.Tag}");
            }

            foreach (var name in removed) {
                report($"Removed {name}");
            }

            File.WriteAllText(Path.Combine(packages, ".gitattributes"), "* -text\n");
            WriteLock(Path.Combine(folder, LockFile), ordered);

            if (added is not null) {
                Depend(Path.Combine(folder, Project.FileName), added);
            }

            return null;
        }
        catch (Win32Exception) {
            return "--get needs git, which isn't installed or isn't on the PATH. Install it from https://git-scm.com and try again.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return exception.Message;
        }
        finally {
            Delete(temporary);
        }
    }

    private static string? Check(Dependency dependency) =>
        !Project.IsName(dependency.Name)
        ? $"{dependency.Name} isn't a package name, which has only lowercase letters, digits and hyphens."
        : Release.Parse(dependency.Tag, tagged: true) is null
            ? $"{dependency.Tag} isn't a tag such as v1.2.0."
            : null;

    private static bool Local(string url) =>
        !url.StartsWith('-') && !url.StartsWith("https://", StringComparison.Ordinal) && !url.StartsWith("ssh://", StringComparison.Ordinal) && !Remote().IsMatch(url) && !Protocol().IsMatch(url);

    private static string Portable(string path, string folder, bool user) =>
        user ? path : Path.GetRelativePath(folder, path).Replace('\\', '/');

    private static (Source? Source, string? Refusal) Locate(Dependency dependency, string? from, string by, string folder, bool user) {
        var url = dependency.Url;
        var start = $"{by} gets {dependency.Name} from {url}";

        if (url.StartsWith('-')) {
            return (null, $"{start}, which starts with a dash, so --get won't pass it to git.");
        }

        if (!Local(url)) {
            return url.StartsWith("https://", StringComparison.Ordinal) || url.StartsWith("ssh://", StringComparison.Ordinal) || Remote().IsMatch(url)
                ? (new(url, url, null, by), null)
                : (null, $"{start}, but --get only uses https and ssh URLs and local paths.");
        }

        if (from is null) {
            return (null, $"{start}, a local path, but only packages that come from local paths can name others by local paths.");
        }

        var local = Path.GetFullPath(url, from);

        return (new(Portable(local, folder, user), new Uri(local).AbsoluteUri, local, by), null);
    }

    private static string? Fetch(string url, string tag, string target, out string commit) {
        commit = "";

        return Git(null, ["-c", "core.symlinks=false", "-c", "core.autocrlf=false", "-c", "core.eol=lf", "-c", "advice.detachedHead=false", "clone", "--quiet", "--depth", "1", "--branch", tag, "--no-recurse-submodules", "--", url, target], out _)
            ?? Git(target, ["rev-parse", "HEAD"], out commit)
            ?? Remove(Path.Combine(target, ".git"));

        static string? Remove(string folder) {
            Delete(folder);
            return null;
        }
    }

    private static string? Git(string? folder, string[] arguments, out string output) {
        var start = new ProcessStartInfo(Words.FindProgram("git") ?? "git") {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = folder ?? "",
        };

        foreach (var argument in arguments) {
            start.ArgumentList.Add(argument);
        }

        start.Environment["GIT_ALLOW_PROTOCOL"] = "https:ssh:file";

        using var git = Process.Start(start)!;
        var errors = "";
        var reader = new Thread(() => errors = git.StandardError.ReadToEnd());

        reader.Start();

        output = git.StandardOutput.ReadToEnd().Trim();

        reader.Join();
        git.WaitForExit();

        var lines = errors.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return git.ExitCode == 0
            ? null
            : lines.FirstOrDefault(line => line.StartsWith("fatal:", StringComparison.Ordinal)) ?? lines.LastOrDefault() ?? $"git stopped with exit code {git.ExitCode}.";
    }

    private static string? Inside(string? local, string folder, bool user) {
        if (local is null || !Directory.Exists(local) || Git(local, ["rev-parse", "--show-prefix"], out var prefix) is not null || prefix.Length == 0) {
            return null;
        }

        var outer = Path.TrimEndingDirectorySeparator(local);

        foreach (var _ in prefix.Split('/', StringSplitOptions.RemoveEmptyEntries)) {
            outer = Path.GetDirectoryName(outer)!;
        }

        return $"it's a folder inside the git repository at {Portable(outer, folder, user)}, and a package needs a repository of its own.";
    }

    private static string Hash(string folder) {
        var lines = new StringBuilder();
        var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);

        foreach (var file in files) {
            lines.Append(Convert.ToHexStringLower(new Sha256().Hash(File.ReadAllBytes(Path.Combine(folder, file))))).Append("  ").Append(file).Append('\n');
        }

        return Convert.ToHexStringLower(new Sha256().Hash(Encoding.UTF8.GetBytes(lines.ToString())));
    }

    private static List<Locked> ReadLock(string path) {
        List<Locked> locked = [];

        if (!File.Exists(path)) {
            return locked;
        }

        foreach (var line in File.ReadAllLines(path)) {
            if (line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is [var name, var url, var tag, var commit, var hash] && !name.StartsWith('\\') && Key(url) is not null) {
                locked.Add(new(name, url, tag, commit, hash));
            }
        }

        locked.Sort((one, other) => string.CompareOrdinal(one.Name, other.Name) is not 0 and var order ? order : string.CompareOrdinal(one.Url, other.Url));

        return locked;
    }

    private static void WriteLock(string path, List<Choice> chosen) {
        var text = new StringBuilder("\\ ians-forth --get wrote this file. REQUIRE, --build and --get --check compare each package's files with it.\n");

        foreach (var choice in chosen) {
            text.Append($"{choice.Name} {choice.Source.Url} {choice.Tag} {choice.Commit} {choice.Hash}\n");
        }

        File.WriteAllText(path, text.ToString());
    }

    public static List<Locked> Verify(string folder, bool user, List<string> problems, Action<string> report, Release? running) {
        List<Locked> packages = [];
        var (project, unreadable) = Read(folder);

        if (project is null) {
            problems.Add(unreadable!);
            return packages;
        }

        if (Project.Refusal(user ? "Your packages folder" : Root, project.Needs, running) is string refused) {
            problems.Add(refused);
        }

        var root = Path.Combine(folder, Folder);
        var locked = ReadLock(Path.Combine(folder, LockFile));
        Dictionary<string, Locked> keyed = [];
        HashSet<string> containers = [];

        foreach (var entry in locked) {
            var key = Key(entry.Url)!;
            keyed[key] = entry;

            for (var end = key.IndexOf('/'); end > 0; end = key.IndexOf('/', end + 1)) {
                containers.Add(key[..end]);
            }
        }

        foreach (var dependency in project.Dependencies) {
            if (!Locks(dependency)) {
                problems.Add(Unlocked(user, null, dependency));
            }
        }

        foreach (var entry in locked) {
            var key = Key(entry.Url)!;
            var path = Path.Combine(root, key);
            var shown = Shown(user, root, key);

            if (!Directory.Exists(path)) {
                problems.Add(Missing(user, entry.Name, shown));
                continue;
            }

            if (Hash(path) != entry.Hash) {
                problems.Add(Changed(user, entry.Name, entry.Tag, shown));
                continue;
            }

            var (package, broken) = Read(path);

            if (package is null) {
                problems.Add(broken!);
                continue;
            }

            var before = problems.Count;

            if (Project.Refusal($"{entry.Name} {entry.Tag}", package.Needs, running) is string needs) {
                problems.Add(needs);
            }

            foreach (var dependency in package.Dependencies) {
                if (!Locks(dependency)) {
                    problems.Add(Unlocked(user, entry.Name, dependency));
                }
            }

            if (problems.Count == before) {
                packages.Add(entry);
                report($"Checked {entry.Name} {entry.Tag} from {entry.Url}");
            }
        }

        if (Directory.Exists(root)) {
            Walk(root, "");
        }

        return packages;

        bool Locks(Dependency dependency) =>
            Key(dependency.Url) is string key && keyed.TryGetValue(key, out var entry) && Satisfies(entry.Tag, dependency.Tag);

        void Walk(string path, string prefix) {
            foreach (var entry in Directory.EnumerateFileSystemEntries(path).Order(StringComparer.Ordinal)) {
                var name = Path.GetFileName(entry);
                var relative = $"{prefix}{name}";

                if (name.StartsWith('.') || keyed.ContainsKey(relative)) {
                    continue;
                }

                if (containers.Contains(relative) && Directory.Exists(entry)) {
                    Walk(entry, $"{relative}/");
                }
                else {
                    problems.Add($"{Shown(user, root, relative)} isn't in {(user ? "your packages folder's lock" : LockFile)}, so delete it.");
                }
            }
        }
    }

    private static void Depend(string path, Dependency dependency) {
        var line = $"DEPENDS {dependency.Name} {dependency.Url} {dependency.Tag}";
        List<string> lines = File.Exists(path) ? [.. File.ReadAllLines(path)] : [];
        var at = lines.FindIndex(text =>
            text.Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries) is [var word, var name, ..]
            && word.Equals("DEPENDS", StringComparison.OrdinalIgnoreCase)
            && name == dependency.Name);

        if (at >= 0) {
            lines[at] = line;
        }
        else {
            lines.Add(line);
        }

        File.WriteAllText(path, string.Join('\n', lines) + "\n");
    }

    private static void Copy(string source, string target) {
        Directory.CreateDirectory(target);

        foreach (var file in Directory.EnumerateFiles(source)) {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.EnumerateDirectories(source)) {
            Copy(folder, Path.Combine(target, Path.GetFileName(folder)));
        }
    }

    private static void Delete(string folder) {
        if (!Directory.Exists(folder)) {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)) {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(folder, recursive: true);
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]+@(?<host>[A-Za-z0-9.-]+):(?<path>.*)")]
    private static partial Regex Remote();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9+.-]*(://|::)")]
    private static partial Regex Protocol();
}

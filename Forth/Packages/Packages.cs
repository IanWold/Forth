using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth;

public static partial class Packages {
    private record Source(string Url, string Git, string? Local, string By);

    private record Request(Dependency Dependency, string? From, string By);

    private record Choice(string Tag, Release Release, Source Source, string By, string Folder, string Commit, string Hash, Release? Needs);

    private record Locked(string Url, string Tag, string Commit, string Hash);
    
    public const string Folder = "packages";
    public const string LockFile = "project.lock";

    private const string Root = "project.fth";

    public static string? UserFolder =>
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify) is { Length: > 0 } data ? Path.Combine(data, "ians-forth") : null;

    public static string? FindProject(string start) {
        for (var folder = Path.GetFullPath(start); folder is not null; folder = Path.GetDirectoryName(folder)) {
            if (File.Exists(Path.Combine(folder, Project.FileName))) {
                return folder;
            }
        }

        return null;
    }

    public static bool IsPackage(string path) =>
        Project.IsName(path);

    public static Location? Find(State state, string path) {
        if (Path.IsPathRooted(path)) {
            return null;
        }

        var parts = path.Split(OperatingSystem.IsWindows() ? ['/', '\\'] : ['/']);

        if (!Project.IsName(parts[0]) || parts.Skip(1).Any(part => part is "" or "." or "..")) {
            return null;
        }

        var name = parts[0];
        string[] inner = parts.Length == 1 ? [$"{name}.fth"] : parts[1..];

        if (state.Bundle is { } bundle) {
            var root = $"{Folder}/{name}";
            return bundle.Find($"{root}/{string.Join('/', inner)}") is string found ? new(found, true, root) : null;
        }

        var start = state.Main is { } main ? Path.GetDirectoryName(main)! : Environment.CurrentDirectory;

        foreach (var folder in (string?[])[FindProject(start) ?? start, UserFolder]) {
            if (folder is null) {
                continue;
            }

            var root = Path.Combine(folder, Folder, name);
            var file = Path.Combine([root, .. inner]);

            if (File.Exists(file)) {
                return new(file, false, root);
            }
        }

        return null;
    }

    public static Result Check(State state, Location found) {
        var root = found.Package!;

        if (state.CheckedPackages.Contains(root)) {
            return Result.Ok;
        }

        var path = found.Bundled ? $"{root}/{Project.FileName}" : Path.Combine(root, Project.FileName);
        Stream stream;

        try {
            if (found.Bundled ? state.Bundle!.Find(path) is null : !File.Exists(path)) {
                state.CheckedPackages.Add(root);
                return Result.Ok;
            }

            stream = found.Bundled ? state.Bundle!.Open(path) : new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}");
        }

        var (project, result) = Project.Read(state, stream, path, root, found.Bundled);

        if (result is not Ok) {
            return result;
        }

        if (project.Needs is { } needs && state.Version is { } version && version < needs) {
            return new Error(Errors.NewerVersion, $"{Path.GetFileName(root)} needs Ian's Forth {needs} or newer, and this is {version}.");
        }

        state.CheckedPackages.Add(root);

        return Result.Ok;
    }

    public static Result Load(State state, Location found, Func<Result> include) {
        var root = found.Package!;
        var name = Path.GetFileName(root);
        var list = List(state, root, create: true)!;
        var order = state.Order.ToArray();
        var current = state.Current;
        var radix = state.Memory[State.Base];
        var stack = state.Stack;
        var (declaring, implementing) = (state.Declaring, state.Implementing);
        var folder = state.PackageFolder;
        var builtIns = state.WordLists.Take(state.BuiltInLists).ToArray();
        var seals = builtIns.Select(builtIn => builtIn.Seal(builtIn.History.Count)).ToArray();

        state.SetOrder([list, state.Forth]);

        state.Current = list;
        state.Memory[State.Base] = 10;
        state.Stack = new();
        state.Declaring = null;
        state.Implementing = null;
        state.PackageFolder = found.Bundled ? Path.Combine(state.Bundle!.Executable, root) : root;

        Result result;

        try {
            result = include();

            if (result is Ok && state.Stack.Count is > 0 and var left) {
                result = new Error(Errors.ControlMismatch, $"{name} left {left} {(left == 1 ? "item" : "items")} on the stack, but a package has to leave it empty. Check that each PACKAGE has its END-PACKAGE.");
            }
        }
        finally {
            for (var i = 0; i < builtIns.Length; i++) {
                builtIns[i].Seal(seals[i]);
            }

            state.SetOrder(order.Where(state.WordLists.Contains));

            state.Current = state.WordLists.Contains(current) ? current : state.Forth;
            state.Memory[State.Base] = radix;
            state.Stack = stack;
            state.Declaring = declaring;
            state.Implementing = implementing;
            state.PackageFolder = folder;
        }

        return result is Ok ? Use(state, found) : result;
    }

    public static Result Use(State state, Location found) {
        if (List(state, found.Package!, create: false) is not { } list || state.Order.Contains(list)) {
            return Result.Ok;
        }

        List<WordList> order = [.. state.Order];
        var at = order.IndexOf(state.Forth) is >= 0 and var forth ? forth + 1 : order.Count;

        order.Insert(at, list);
        state.SetOrder(order);

        foreach (var word in state.Contents(list).Reverse()) {
            if (order.Take(at).FirstOrDefault(other => other.TryGet(word.Name, out _)) is { } above) {
                state.Warn($"{word.Name} in {list.Name} is hidden by {word.Name} in {above.Name}.");
            }
            else if (order.Skip(at + 1).FirstOrDefault(other => other.TryGet(word.Name, out _)) is { } below) {
                state.Warn($"{word.Name} in {list.Name} hides {word.Name} in {below.Name}.");
            }
        }

        return Result.Ok;
    }

    private static WordList? List(State state, string root, bool create) {
        if (state.PackageLists.TryGetValue(root, out var list) && state.WordLists.Contains(list)) {
            return list;
        }

        if (!create) {
            return null;
        }

        list = state.CreateWordList(Path.GetFileName(root));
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
            var url = Local(added.Url) ? Portable(Path.GetFullPath(added.Url), folder, user) : added.Url;
            var at = wanted.FindIndex(dependency => dependency.Name == added.Name);

            added = added with { Url = url };

            if (at >= 0) {
                wanted[at] = added;
            }
            else {
                wanted.Add(added);
            }
        }

        if (Newer(project.Needs, running) is string version) {
            return $"This project needs Ian's Forth {project.Needs} or newer, and this is {version}.";
        }

        var locked = ReadLock(Path.Combine(folder, LockFile));
        var temporary = Directory.CreateTempSubdirectory("ians-forth-").FullName;

        try {
            Dictionary<string, Choice> chosen = [];
            Dictionary<string, Source> sources = [];
            Queue<Request> queue = new(wanted.Select(dependency => new Request(dependency, folder, Root)));

            while (queue.TryDequeue(out var request)) {
                var (dependency, from, by) = request;
                var name = dependency.Name;

                var (source, refusal) = Locate(dependency, from, by, folder, user);

                if (source is null) {
                    return refusal;
                }

                if (sources.TryGetValue(name, out var known) && known.Url != source.Url) {
                    if (known.By != Root) {
                        return $"{known.By} gets {name} from {known.Url}, but {by} gets it from {source.Url}.";
                    }

                    source = known;
                }

                sources.TryAdd(name, source);

                var release = Release.Parse(dependency.Tag, tagged: true)!.Value;

                if (chosen.TryGetValue(name, out var previous)) {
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

                var target = Path.Combine(temporary, $"{name}@{dependency.Tag}");

                if (Fetch(source.Git, dependency.Tag, target, out var commit) is string failed) {
                    return $"Unable to get {name} {dependency.Tag} from {source.Url}: {failed}";
                }

                var hash = Hash(target);

                if (locked.TryGetValue(name, out var entry) && entry.Url == source.Url && entry.Tag == dependency.Tag && (entry.Commit != commit || entry.Hash != hash)) {
                    var change = entry.Commit != commit ? $"commit {commit}, where {LockFile} has {entry.Commit}" : $"different files from the ones {LockFile} has";

                    return $"The tag {dependency.Tag} of {name} has moved: it now gives {change}. Ask the package's author why, and if you trust the change, delete {name}'s line from {LockFile} and run --get again.";
                }

                var (needed, broken) = Read(target);

                if (needed is null) {
                    return $"{name} {dependency.Tag}: {broken}";
                }

                chosen[name] = new(dependency.Tag, release, source, by, target, commit, hash, needed.Needs);

                foreach (var next in needed.Dependencies) {
                    queue.Enqueue(new(next, source.Local, $"{name} {dependency.Tag}"));
                }
            }

            foreach (var (name, choice) in chosen) {
                if (Newer(choice.Needs, running) is string current) {
                    return $"{name} {choice.Tag} needs Ian's Forth {choice.Needs} or newer, and this is {current}.";
                }
            }

            var packages = Path.Combine(folder, Folder);
            Directory.CreateDirectory(packages);

            foreach (var name in chosen.Keys.Order(StringComparer.Ordinal)) {
                var choice = chosen[name];
                var target = Path.Combine(packages, name);

                if (Directory.Exists(target)) {
                    Delete(target);
                }

                Copy(choice.Folder, target);
                report($"Got {name} {choice.Tag}");
            }

            foreach (var name in locked.Keys.Where(name => !chosen.ContainsKey(name)).Order(StringComparer.Ordinal)) {
                if (Directory.Exists(Path.Combine(packages, name))) {
                    Delete(Path.Combine(packages, name));
                    report($"Removed {name}");
                }
            }

            WriteLock(Path.Combine(folder, LockFile), chosen);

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

    private static string? Newer(Release? needs, Release? running) =>
        needs is { } version && running is { } current && current < version ? current.ToString() : null;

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
        var start = new ProcessStartInfo("git") {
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

        return git.ExitCode == 0 ? null : errors.Trim().Split('\n')[^1].Trim() is { Length: > 0 } last ? last : $"git stopped with exit code {git.ExitCode}.";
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

    private static Dictionary<string, Locked> ReadLock(string path) {
        Dictionary<string, Locked> locked = [];

        if (!File.Exists(path)) {
            return locked;
        }

        foreach (var line in File.ReadAllLines(path)) {
            if (line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is [var name, var url, var tag, var commit, var hash] && !name.StartsWith('\\')) {
                locked[name] = new(url, tag, commit, hash);
            }
        }

        return locked;
    }

    private static void WriteLock(string path, Dictionary<string, Choice> chosen) {
        var text = new StringBuilder("\\ ians-forth --get wrote this file, to check that each package's tag still gives the same code.\n");

        foreach (var name in chosen.Keys.Order(StringComparer.Ordinal)) {
            var choice = chosen[name];
            text.Append($"{name} {choice.Source.Url} {choice.Tag} {choice.Commit} {choice.Hash}\n");
        }

        File.WriteAllText(path, text.ToString());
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

    [GeneratedRegex(@"^[A-Za-z0-9._-]+@[A-Za-z0-9.-]+:")]
    private static partial Regex Remote();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9+.-]*(://|::)")]
    private static partial Regex Protocol();
}

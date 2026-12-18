using System.Diagnostics;

namespace Forth.Tests;

public class PackageTests {
    private static readonly string Program = Path.Combine(AppContext.BaseDirectory, "ians-forth");

    [Fact(Timeout = 60_000)]
    public async Task PackagePathOrder() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagePathOrder)));

        await Write(workspace, [
            ("home/ians-forth/packages/greet/greet.fth", ".( INCORRECT RESULT: greet from the user's folder) CR"),
            ("home/ians-forth/packages/shared/shared.fth", ".( shared from the user's folder) CR"),
            ("app/project.fth", "\\ A project with no packages to get\n"),
            ("app/packages/greet/greet.fth", ".( greet from the project) CR"),
            ("app/packages/greet/extras.fth", ".( INCORRECT RESULT: extras from the package) CR"),
            ("app/greet/extras.fth", ".( extras beside the program) CR"),
            ("app/main.fth", "REQUIRE greet\nREQUIRE shared\nREQUIRE greet/extras.fth\n"),
            ("app/tests/test.fth", "REQUIRE greet\n"),
            ("loose/script.fth", "REQUIRE beside\n"),
            ("loose/packages/beside/beside.fth", ".( beside from the script's folder) CR"),
        ], cancellation);

        Assert.Equal((0, "greet from the project\nshared from the user's folder\nextras beside the program\n", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal((0, "greet from the project\n", ""), await Run(workspace, "app", "tests/test.fth"));
        Assert.Equal((0, "greet from the project\n", ""), await Run(workspace, "", "app/tests/test.fth"));
        Assert.Equal((0, "greet from the project\n", ""), await Run(workspace, "app/tests", "-e", "REQUIRE greet"));
        Assert.Equal((0, "beside from the script's folder\n", ""), await Run(workspace, "", "loose/script.fth"));
        Assert.Equal((0, "shared from the user's folder\n", ""), await Run(workspace, "", "-e", "REQUIRE shared"));
        Assert.Equal((1, "", "REQUIRE: Package not found: missing\n"), await Run(workspace, "app", "-e", "REQUIRE missing"));
    }

    [Fact(Timeout = 120_000)]
    public async Task GetPicksVersionsAndLocksThem() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(GetPicksVersionsAndLocksThem)));
        var text = Path.Combine(workspace, "repos/text");

        await Publish(workspace, "text", "v1.0.0", """: TEXT ( -- )  ." text 1.0" CR ;""", cancellation);
        await Publish(workspace, "text", "v1.2.0", """: TEXT ( -- )  ." text 1.2" CR ;""", cancellation);
        await Publish(workspace, "text", "v2.0.0", """: TEXT ( -- )  ." text 2.0" CR ;""", cancellation);
        await Publish(workspace, "greet", "v1.0.0", "REQUIRE text\n: GREET ( -- )  .\" greet \" TEXT ;", cancellation, "DEPENDS text ../text v1.0.0\n");
        await Publish(workspace, "shout", "v1.0.0", "REQUIRE text\n: SHOUT ( -- )  .\" shout \" TEXT ;", cancellation, "DEPENDS text ../text v1.2.0\n");
        await Write(workspace, [
            ("app/project.fth", "DEPENDS greet ../repos/greet v1.0.0\nDEPENDS shout ../repos/shout v1.0.0\n"),
            ("app/main.fth", "REQUIRE greet  REQUIRE shout\nGREET SHOUT\n"),
            ("majors/project.fth", "DEPENDS greet ../repos/greet v1.0.0\nDEPENDS text ../repos/text v2.0.0\n"),
        ], cancellation);

        Assert.Equal((0, "Got greet v1.0.0\nGot shout v1.0.0\nGot text v1.2.0\n", ""), await Run(workspace, "app", "--get"));
        Assert.Equal((0, "greet text 1.2\nshout text 1.2\n", ""), await Run(workspace, "app", "main.fth"));
        Assert.False(Directory.Exists(Path.Combine(workspace, "app/packages/text/.git")));

        var locked = (await File.ReadAllLinesAsync(Path.Combine(workspace, "app/project.lock"), cancellation))
            .Where(line => !line.StartsWith('\\'))
            .Select(line => line.Split(' '))
            .ToList();

        Assert.Equal(["greet ../repos/greet v1.0.0", "shout ../repos/shout v1.0.0", "text ../repos/text v1.2.0"], locked.Select(parts => string.Join(' ', parts[..3])));
        Assert.Equal(Git(text, "rev-parse", "v1.2.0^{commit}"), locked[2][3]);
        Assert.All(locked, parts => Assert.Matches("^[0-9a-f]{64}$", parts[4]));

        Assert.Equal((0, "Got greet v1.0.0\nGot shout v1.0.0\nGot text v1.2.0\n", ""), await Run(workspace, "app", "--get"));

        await File.AppendAllTextAsync(Path.Combine(text, "text.fth"), "\n.( INCORRECT RESULT: a moved tag) CR\n", cancellation);
        Git(text, "commit", "-q", "-am", "Changed after the release");
        Git(text, "tag", "-f", "v1.2.0");

        var moved = await Run(workspace, "app", "--get");

        Assert.Equal(1, moved.Status);
        Assert.StartsWith($"The tag v1.2.0 of text has moved: it now gives commit {Git(text, "rev-parse", "v1.2.0^{commit}")}, where project.lock has {locked[2][3]}.", moved.Errors);
        Assert.Equal((0, "greet text 1.2\nshout text 1.2\n", ""), await Run(workspace, "app", "main.fth"));

        await File.WriteAllTextAsync(Path.Combine(workspace, "app/project.fth"), "DEPENDS greet ../repos/greet v1.0.0\n", cancellation);

        Assert.Equal((0, "Got greet v1.0.0\nGot text v1.0.0\nRemoved shout\n", ""), await Run(workspace, "app", "--get"));
        Assert.False(Directory.Exists(Path.Combine(workspace, "app/packages/shout")));

        Assert.Equal((1, "", "project.fth needs text v2.0.0, but greet v1.0.0 needs text v1.0.0, which has a different major version.\n"), await Run(workspace, "majors", "--get"));
        Assert.False(Directory.Exists(Path.Combine(workspace, "majors/packages")));
    }

    [Fact(Timeout = 60_000)]
    public async Task GetRefusesUrlsItShouldNotPassToGit() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(GetRefusesUrlsItShouldNotPassToGit)));
        var empty = Directory.CreateDirectory(Path.Combine(workspace, "empty")).FullName;

        await Publish(workspace, "greet", "v1.0.0", ": GREET ( -- ) ;", cancellation);

        foreach (var url in (string[])["ext::sh", "http://example.com/greet", "git://example.com/greet", "file:///tmp/greet"]) {
            await Write(workspace, [("app/project.fth", $"DEPENDS greet {url} v1.0.0\n")], cancellation);
            Assert.Equal((1, "", $"project.fth gets greet from {url}, but --get only uses https and ssh URLs and local paths.\n"), await Run(workspace, "app", "--get"));
        }

        await Write(workspace, [("app/project.fth", "DEPENDS greet -uowned v1.0.0\n")], cancellation);

        Assert.Equal((1, "", "project.fth gets greet from -uowned, which starts with a dash, so --get won't pass it to git.\n"), await Run(workspace, "app", "--get"));
        Assert.Equal((1, "", "project.fth gets greet from --upload-pack=touch, which starts with a dash, so --get won't pass it to git.\n"), await Run(workspace, "app", "--get", "greet", "--upload-pack=touch", "v1.0.0"));
        Assert.Equal((1, "", "Greet isn't a package name, which has only lowercase letters, digits and hyphens.\n"), await Run(workspace, "app", "--get", "Greet", "../repos/greet", "v1.0.0"));
        Assert.Equal((1, "", "1.0.0 isn't a tag such as v1.2.0.\n"), await Run(workspace, "app", "--get", "greet", "../repos/greet", "1.0.0"));

        await Write(workspace, [("app/project.fth", "DEPENDS greet ../repos/greet v1.0.0\n")], cancellation);

        Assert.Equal((1, "", "--get needs git, which isn't installed or isn't on the PATH. Install it from https://git-scm.com and try again.\n"), await Run(workspace, "app", ["--get"], path: empty));
        Assert.Equal((1, "", "Unable to get greet v9.0.0 from ../repos/greet: fatal: Remote branch v9.0.0 not found in upstream origin\n"), await Run(workspace, "app", "--get", "greet", "../repos/greet", "v9.0.0"));
        Assert.Equal("DEPENDS greet ../repos/greet v1.0.0\n", await File.ReadAllTextAsync(Path.Combine(workspace, "app/project.fth"), cancellation));
    }

    [Fact(Timeout = 60_000)]
    public async Task GetForScriptsAndProjects() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(GetForScriptsAndProjects)));
        var user = Path.Combine(workspace, "home/ians-forth");

        await Publish(workspace, "greet", "v1.0.0", """: GREET ( -- )  ." greet 1.0" CR ;""", cancellation);
        await Publish(workspace, "greet", "v1.1.0", """: GREET ( -- )  ." greet 1.1" CR ;""", cancellation);
        await Write(workspace, [
            ("scripts/script.fth", "REQUIRE greet GREET\n"),
            ("app/project.fth", "\\ My program\nMAIN main.fth\n"),
        ], cancellation);

        Assert.Equal((0, "Got greet v1.0.0\n", ""), await Run(workspace, "scripts", "--get", "greet", "../repos/greet", "v1.0.0"));
        Assert.Equal($"DEPENDS greet {Path.Combine(workspace, "repos/greet")} v1.0.0\n", await File.ReadAllTextAsync(Path.Combine(user, "project.fth"), cancellation));
        Assert.Equal((0, "greet 1.0\n", ""), await Run(workspace, "scripts", "script.fth"));

        Assert.Equal((0, "Got greet v1.1.0\n", ""), await Run(workspace, "scripts", "--get", "greet", "../repos/greet", "v1.1.0"));
        Assert.Equal($"DEPENDS greet {Path.Combine(workspace, "repos/greet")} v1.1.0\n", await File.ReadAllTextAsync(Path.Combine(user, "project.fth"), cancellation));
        Assert.Equal((0, "greet 1.1\n", ""), await Run(workspace, "scripts", "script.fth"));

        Assert.Equal((1, "", "There's no project.fth here or in a folder above. To get a package for scripts outside a project, use ians-forth --get NAME URL TAG.\n"), await Run(workspace, "scripts", "--get"));

        Assert.Equal((0, "Got greet v1.0.0\n", ""), await Run(workspace, "app", "--get", "greet", "../repos/greet", "v1.0.0"));
        Assert.Equal("\\ My program\nMAIN main.fth\nDEPENDS greet ../repos/greet v1.0.0\n", await File.ReadAllTextAsync(Path.Combine(workspace, "app/project.fth"), cancellation));
        Assert.True(File.Exists(Path.Combine(workspace, "app/packages/greet/greet.fth")));
        Assert.Equal((0, "greet 1.0\n", ""), await Run(workspace, "app", "-e", "REQUIRE greet GREET"));
    }

    [Fact(Timeout = 60_000)]
    public async Task BuiltProgramCarriesItsPackages() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(BuiltProgramCarriesItsPackages)));
        var elsewhere = Directory.CreateDirectory(Path.Combine(workspace, "elsewhere")).FullName;

        await Write(workspace, [
            ("app/project.fth", "MAIN main.fth\nOUTPUT hello\n"),
            ("app/main.fth", "REQUIRE greet\nGREET\n"),
            ("app/packages/greet/greet.fth", """: GREET ( -- )  ." Hello from a package" CR ;"""),
            ("app/packages/greet/project.fth", "IANS-FORTH 0.1.0\n"),
            ("nested/project.fth", "MAIN src/main.fth\n"),
            ("nested/src/main.fth", "REQUIRE greet\nGREET\n"),
            ("nested/packages/greet/greet.fth", """: GREET ( -- )  ." Hello from a package above the program" CR ;"""),
            ("home/ians-forth/packages/greet/greet.fth", ".( INCORRECT RESULT: greet from the user's folder) CR"),
        ], cancellation);

        Assert.Equal((0, "", ""), await Run(workspace, "app", "--build"));
        Assert.Equal((0, "", ""), await Run(workspace, "nested/src", "--build"));
        Assert.Equal((1, "", "There's no project.fth here or in a folder above, so use ians-forth --build FILE -o OUT.\n"), await Run(workspace, "elsewhere", "--build"));

        Directory.Delete(Path.Combine(workspace, "app/packages"), recursive: true);
        Directory.Delete(Path.Combine(workspace, "nested/packages"), recursive: true);

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(elsewhere, name));
        }

        File.Move(Path.Combine(workspace, "app/hello"), Path.Combine(elsewhere, "hello"));
        File.Move(Path.Combine(workspace, "nested/main"), Path.Combine(elsewhere, "main"));

        Assert.Equal((0, "Hello from a package\n", ""), await Run(workspace, "elsewhere", [], program: Path.Combine(elsewhere, "hello")));
        Assert.Equal((0, "Hello from a package above the program\n", ""), await Run(workspace, "elsewhere", [], program: Path.Combine(elsewhere, "main")));
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesCarryLibraries() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesCarryLibraries)));
        var elsewhere = Directory.CreateDirectory(Path.Combine(workspace, "elsewhere")).FullName;
        var library = Path.Combine(Suite.Root, "Forth.Tests/Programs/lib", Platform.Rid, Platform.LibraryFile("ctest"));
        var declaration = "C-LIBRARY {0}\nS\" ctest\" ADD-LIB\nC-FUNCTION {1} echo_int32 int -- int\nEND-C-LIBRARY\n";

        await Write(
            workspace,
            [
                ("app/project.fth", "MAIN main.fth\nOUTPUT hello\n"),
                ("app/main.fth", "REQUIRE echo\n42 ECHO . CR\n"),
                ("app/twice.fth", "REQUIRE echo\nREQUIRE copy\n"),
                ("app/packages/echo/echo.fth", string.Format(declaration, "echo", "ECHO")),
                ("app/packages/copy/copy.fth", string.Format(declaration, "copy", "COPY")),
            ],
            cancellation
        );

        foreach (var package in (string[])["echo", "copy"]) {
            var folder = Directory.CreateDirectory(Path.Combine(workspace, "app/packages", package, "lib", Platform.Rid)).FullName;
            File.Copy(library, Path.Combine(folder, Platform.LibraryFile("ctest")));
        }

        Assert.Equal((0, "42 \n", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal((0, "42 \n", ""), await Run(workspace, "", "app/main.fth"));

        var twice = await Run(workspace, "app", "twice.fth");

        Assert.Equal(1, twice.Status);
        Assert.Contains("copy.fth:2: ADD-LIB: Library loaded twice: ", twice.Errors);
        Assert.Contains(Path.Combine("echo/lib", Platform.Rid, Platform.LibraryFile("ctest")), twice.Errors);
        Assert.Contains(Path.Combine("copy/lib", Platform.Rid, Platform.LibraryFile("ctest")), twice.Errors);
        Assert.Equal((0, "", ""), await Run(workspace, "app", "--build"));

        Directory.Delete(Path.Combine(workspace, "app/packages"), recursive: true);

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(elsewhere, name));
        }

        File.Move(Path.Combine(workspace, "app/hello"), Path.Combine(elsewhere, "hello"));

        var cache = Path.Combine(workspace, "cache");
        var both = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Run(workspace, "elsewhere", [], program: Path.Combine(elsewhere, "hello"), cache: cache)));

        Assert.All(both, run => Assert.Equal((0, "42 \n", ""), run));
        Assert.Single(Directory.GetFiles(Path.Combine(cache, "ians-forth/lib"), Platform.LibraryFile("ctest"), SearchOption.AllDirectories));
        Assert.Equal((0, "42 \n", ""), await Run(workspace, "elsewhere", [], program: Path.Combine(elsewhere, "hello"), cache: cache));
    }

    [Fact(Timeout = 60_000)]
    public async Task NewerIansForthIsNeeded() {
        var cancellation = TestContext.Current.CancellationToken;

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(NewerIansForthIsNeeded)));
        var main = Path.Combine(workspace, "app/main.fth");
        var caught = Path.Combine(workspace, "app/caught.fth");

        await Write(workspace, [
            ("app/main.fth", "REQUIRE greet\n"),
            ("app/caught.fth", "S\" greet\" ' REQUIRED CATCH .\n"),
            ("app/packages/greet/greet.fth", ": GREET ( -- ) ;"),
            ("app/packages/greet/project.fth", "\\ Needs words from 1.0.0\nIANS-FORTH 1.0.0\n"),
        ], cancellation);

        var error = Assert.IsType<Error>(Include(main, "0.9.0").Value);

        Assert.Equal(Errors.NewerVersion, error.Code);
        Assert.Equal($"{main}:1: REQUIRE: greet needs Ian's Forth 1.0.0 or newer, and this is 0.9.0.", error.Message);
        Assert.IsType<Error>(Include(main, "1.0.0-beta.2").Value);
        Assert.IsType<Ok>(Include(main, "1.0.0").Value);
        Assert.IsType<Ok>(Include(main, "1.10.0").Value);

        var printed = new StringWriter();

        Assert.IsType<Ok>(new Interpreter(new Output(printed), new Input(TextReader.Null), version: "0.9.0").Include(caught).Value);
        Assert.Equal("-277 ", printed.ToString());

        static Result Include(string path, string version) =>
            new Interpreter(new Output(TextWriter.Null), new Input(TextReader.Null), version: version).Include(path);
    }

    private static async Task Write(string workspace, (string Name, string Text)[] files, CancellationToken cancellation) {
        foreach (var (name, text) in files) {
            var path = Path.Combine(workspace, name);

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, cancellation);
        }
    }

    private static async Task Publish(string workspace, string name, string tag, string code, CancellationToken cancellation, string project = "") {
        var folder = Path.Combine(workspace, "repos", name);

        if (!Directory.Exists(Path.Combine(folder, ".git"))) {
            Directory.CreateDirectory(folder);
            Git(folder, "init", "-q");
        }

        await Write(folder, [($"{name}.fth", code), ("project.fth", project)], cancellation);

        Git(folder, "add", "-A");
        Git(folder, "commit", "-q", "--allow-empty", "-m", tag);
        Git(folder, "tag", tag);
    }

    private static string Git(string folder, params string[] arguments) {
        var start = new ProcessStartInfo("git") {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in (string[])["-c", "init.defaultBranch=main", "-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgSign=false", "-c", "tag.gpgSign=false", .. arguments]) {
            start.ArgumentList.Add(argument);
        }

        using var git = Process.Start(start)!;
        var errors = git.StandardError.ReadToEndAsync();
        var output = git.StandardOutput.ReadToEnd();

        git.WaitForExit();
        Assert.True(git.ExitCode == 0, errors.Result);

        return output.Trim();
    }

    private static Task<(int Status, string Output, string Errors)> Run(string workspace, string folder, params string[] arguments) =>
        Run(workspace, folder, arguments, path: null);

    private static async Task<(int Status, string Output, string Errors)> Run(string workspace, string folder, string[] arguments, string? path = null, string? program = null, string? cache = null) {
        var cancellation = TestContext.Current.CancellationToken;
        var start = new ProcessStartInfo(program ?? Program) {
            WorkingDirectory = Path.Combine(workspace, folder),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments) {
            start.ArgumentList.Add(argument);
        }

        start.Environment["XDG_DATA_HOME"] = Path.Combine(workspace, "home");

        if (cache is not null) {
            start.Environment["XDG_CACHE_HOME"] = cache;
        }

        if (path is not null) {
            start.Environment["PATH"] = path;
        }

        using var forth = Process.Start(start)!;
        forth.StandardInput.Close();

        var output = forth.StandardOutput.ReadToEndAsync(cancellation);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        await forth.WaitForExitAsync(cancellation);

        return (forth.ExitCode, await output, await errors);
    }
}

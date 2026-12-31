using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Forth.Tests;

public class PackageTests {
    private static readonly string Program = Path.Combine(AppContext.BaseDirectory, "ians-forth");

    private static readonly string Template = Path.Combine(Suite.Root, "Templates/package");

    [Fact(Timeout = 60_000)]
    public async Task WhereRequireLooks() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(WhereRequireLooks)));

        await Install(workspace, [
            ("home/ians-forth/packages/greet/greet.fth", ".( INCORRECT RESULT: greet from the user's folder) CR"),
            ("home/ians-forth/packages/shared/shared.fth", ".( shared from the user's folder) CR"),
            ("app/project.fth", "\\ A project with one package\n"),
            ("app/packages/greet/greet.fth", ".( greet from the project) CR"),
            ("app/packages/greet/extras.fth", ".( extras from the package) CR"),
            ("app/greet/extras.fth", ".( INCORRECT RESULT: extras beside the program) CR"),
            ("app/greet/shout.fth", ".( INCORRECT RESULT: shout beside the program) CR"),
            ("app/main.fth", "REQUIRE greet\nREQUIRE greet/extras.fth\n"),
            ("app/tests/test.fth", "REQUIRE greet\n"),
            ("app/shared.fth", "REQUIRE shared\n"),
            ("app/weather", ".( weather beside the program) CR"),
            ("app/local.fth", "REQUIRE ./weather\nREQUIRE weather\n"),
        ], cancellation);
        await Write(workspace, [
            ("loose/script.fth", "REQUIRE beside\n"),
            ("loose/packages/beside/beside.fth", ".( INCORRECT RESULT: beside from the script's folder) CR"),
        ], cancellation);

        Assert.Equal((0, "greet from the project\nextras from the package\n", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal((0, "greet from the project\n", ""), await Run(workspace, "app", "tests/test.fth"));
        Assert.Equal((0, "greet from the project\n", ""), await Run(workspace, "", "app/tests/test.fth"));
        Assert.Equal((0, "greet from the project\n", ""), await Run(workspace, "app/tests", "-e", "REQUIRE greet"));
        Assert.Equal((1, "", "REQUIRE: File not found: greet/shout.fth\n"), await Run(workspace, "app", "-e", "REQUIRE greet/shout.fth"));
        Assert.Equal((1, "", "shared.fth:1:1: error: REQUIRE: Package not found: shared. project.fth doesn't depend on it, so add it with ians-forth --get shared URL TAG. [-38]\n"), await Run(workspace, "app", "shared.fth"));
        Assert.Equal((1, "", "REQUIRE: Package not found: missing. project.fth doesn't depend on it, so add it with ians-forth --get missing URL TAG.\n"), await Run(workspace, "app", "-e", "REQUIRE missing"));
        Assert.Equal((1, "weather beside the program\n", "local.fth:2:1: error: REQUIRE: Package not found: weather. project.fth doesn't depend on it. There's a file named weather beside local.fth, and to load it instead, write REQUIRE ./weather. [-38]\n"), await Run(workspace, "app", "local.fth"));
        Assert.Equal((0, "shared from the user's folder\n", ""), await Run(workspace, "", "-e", "REQUIRE shared"));
        Assert.Equal((1, "", "loose/script.fth:1:1: error: REQUIRE: Package not found: beside. Your packages folder doesn't have it, so get it with ians-forth --get beside URL TAG. [-38]\n"), await Run(workspace, "", "loose/script.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task PackageWordsAreLocated() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackageWordsAreLocated)));

        await Install(workspace, [
            ("app/packages/portions/portions.fth", ": PORTION ( n1 n2 -- n3 )  / ;\n"),
            ("app/main.fth", "REQUIRE portions\nLOCATE PORTION\n10 0 PORTION\n"),
        ], cancellation);

        Assert.Equal(
            (1, "packages/portions/portions.fth:1\n: PORTION ( n1 n2 -- n3 )  / ;\n", "main.fth:3:6: error: PORTION: portions: /: Division by zero. [-10]\n  at PORTION (packages/portions/portions.fth:1:28)\n"),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task PackageErrorsNameThePackage() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackageErrorsNameThePackage)));

        await Install(workspace, [
            ("app/packages/tides/tides.fth", """
                : STATION-OFFSET ( n -- n )  DUP 0= IF -24 S" Requires a station other than 0." THROW$ THEN ;
                : READ-TABLE ( -- )  S" tables/9414290.json" SLURP-FILE 2DROP ;
                : TIDE-TABLE ( -- )  ['] READ-TABLE CATCH ?DUP IF S" Unable to read the tide table." THROW$ THEN ;

                """),
            ("app/main.fth", """
                REQUIRE tides
                : ROW ( n -- )  STATION-OFFSET DROP ;
                0 ' ROW CATCH ERROR$ TYPE CR
                ' TIDE-TABLE CATCH ERROR$ TYPE CR
                : CHART ( -- )  ['] TIDE-TABLE CATCH ?DUP IF S" Unable to draw the chart." THROW$ THEN ;
                ' CHART CATCH ERROR$ TYPE CR
                0 ROW

                """),
        ], cancellation);

        Assert.Equal(
            (1, "tides: Requires a station other than 0.\ntides: Unable to read the tide table: File not found: tables/9414290.json\nUnable to draw the chart: tides: Unable to read the tide table: File not found: tables/9414290.json\n", "main.fth:7:3: error: STATION-OFFSET: tides: Requires a station other than 0. [-24]\n  at STATION-OFFSET (packages/tides/tides.fth:1:81)\n  at ROW (main.fth:2:17)\n"),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesSeeWordsWrittenInForth() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesSeeWordsWrittenInForth)));

        await Install(workspace, [
            ("app/packages/readings/readings.fth", """
                CREATE READINGS  3 FLOATS ALLOT
                1E READINGS F!  3E READINGS FLOAT+ F!  2E READINGS 2 FLOATS + F!
                READINGS 3 FMEDIAN FCONSTANT MIDDLE
                : TYPICAL ( addr u -- ) ( F: -- r )  FMEAN ;

                """),
            ("app/main.fth", """
                0 WARNINGS !
                : FMEAN ( addr u -- ) ( F: -- r )  2DROP 0E ;
                : FPERCENTILE ( addr u -- ) ( F: r1 -- r2 )  2DROP FDROP 0E ;
                -1 WARNINGS !
                REQUIRE readings
                MIDDLE F.  READINGS 3 TYPICAL F.  READINGS 3 FMEDIAN F.  READINGS 3 FMEAN F. CR
                PAD 0 TYPICAL

                """),
        ], cancellation);

        Assert.Equal(
            (1, "2. 2. 2. 0. \n", "main.fth:7:7: error: TYPICAL: readings: FMEAN: Requires at least 1 number. [-24]\n  at TYPICAL (packages/readings/readings.fth:4:38)\n"),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task ErrorsLeaveOutAPackagesPrivateWords() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(ErrorsLeaveOutAPackagesPrivateWords)));
        var gauge = """
            PACKAGE GAUGE-PARTS
            : CHECKED ( n -- n )  DUP 0< IF  -24 S" Requires a reading of 0 or more." THROW$  THEN ;
            : SCALED ( n -- n )  CHECKED 10 * ;
            PUBLIC
            : READING ( n -- n )  SCALED ;
            END-PACKAGE

            """;

        await Install(workspace, [
            ("app/packages/gauge/gauge.fth", gauge),
            ("app/main.fth", "REQUIRE gauge\n: SHOW ( n -- )  READING . ;\n3 SHOW CR\n-5 ' SHOW CATCH NIP DUP . ERROR$ TYPE CR\n-5 SHOW\n"),
        ], cancellation);
        await Write(workspace, [
            ("gauge/gauge.fth", gauge),
            ("gauge/tests/gauge-test.fth", "REQUIRE ../gauge.fth\n-5 READING\n"),
        ], cancellation);

        Assert.Equal(
            (1, "30 \n-24 gauge: Requires a reading of 0 or more.\n", "main.fth:5:4: error: READING: gauge: Requires a reading of 0 or more. [-24]\n  at SHOW (main.fth:2:18)\n"),
            await Run(workspace, "app", "main.fth")
        );
        Assert.Equal((1, "", "READING: gauge: Requires a reading of 0 or more.\n"), await Run(workspace, "app", "-e", "REQUIRE gauge  -5 READING"));
        Assert.Equal(
            (1, "", "tests/gauge-test.fth:2:4: error: Requires a reading of 0 or more. [-24]\n  at CHECKED (gauge.fth:2:75)\n  at SCALED (gauge.fth:3:22)\n  at READING (gauge.fth:5:23)\n"),
            await Run(workspace, "gauge", "tests/gauge-test.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task ErrorsLeaveOutTheWordsThatRunAnXt() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(ErrorsLeaveOutTheWordsThatRunAnXt)));

        await Install(workspace, [
            ("app/packages/gauge/gauge.fth", """
                PACKAGE GAUGE-PARTS
                : CHECKED ( n -- n )  DUP 0< IF  -24 S" Requires a reading of 0 or more." THROW$  THEN ;
                PUBLIC
                : READING ( n -- n )  ['] CHECKED SCOPE-EXECUTE ;
                : EACH-GAUGE ( xt -- )  3 SWAP EXECUTE ;
                END-PACKAGE

                """
            ),
            ("app/main.fth", "REQUIRE gauge\n: SHOW ( n -- )  READING . ;\n-5 ' SHOW CATCH NIP . -24 ERROR$ TYPE CR\n-5 SHOW\n"),
        ], cancellation);

        Assert.Equal(
            (1, "-24 gauge: Requires a reading of 0 or more.\n", "main.fth:4:4: error: READING: gauge: Requires a reading of 0 or more. [-24]\n  at SCOPE-EXECUTE (built in)\n  at READING (packages/gauge/gauge.fth:4:35)\n  at SHOW (main.fth:2:18)\n"),
            await Run(workspace, "app", "main.fth")
        );
        Assert.Equal((1, "", "SHOW: READING: gauge: Requires a reading of 0 or more.\n  at READING (packages/gauge/gauge.fth:4:35)\n"), await Run(workspace, "app", "-e", "REQUIRE gauge  : SHOW ( n -- )  READING . ;  -5 SHOW"));
        Assert.Equal((1, "", "EACH-GAUGE: BROKEN: /: Division by zero.\n  at EACH-GAUGE (packages/gauge/gauge.fth:5:32)\n"), await Run(workspace, "app", "-e", "REQUIRE gauge  : BROKEN ( n -- )  0 / DROP ;  ' BROKEN EACH-GAUGE"));
    }

    [Fact(Timeout = 60_000)]
    public async Task PackageHelpKeepsEveryStackGroup() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackageHelpKeepsEveryStackGroup)));

        await Install(workspace, [
            ("app/packages/gauges/gauges.fth", """
                : SCALED ( n -- ) ( F: r1 -- r2 )  S>F F* ;
                \G Multiplies a reading by a whole number.
                : SHIFTED ( F: r1 -- r2 ) ( n -- )  S>F F+ ;
                \G Adds a whole number to a reading.

                """),
            ("app/main.fth", """
                REQUIRE gauges
                HELP SCALED
                HELP SHIFTED
                2.5E 2 SCALED 1 SHIFTED F. CR

                """),
        ], cancellation);

        Assert.Equal(
            (0, "SCALED ( n -- ) ( F: r1 -- r2 )\n\nMultiplies a reading by a whole number.\n\nIts stack comment agrees with its code.\nSHIFTED ( F: r1 -- r2 ) ( n -- )\n\nAdds a whole number to a reading.\n\nIts stack comment agrees with its code.\n6. \n", ""),
            await Run(workspace, "app", "main.fth")
        );

        await using var server = await LanguageClient.Start(Path.Combine(workspace, "app"), cancellation);

        Assert.Empty(await server.Open("main.fth"));
        Assert.StartsWith(
            "```forth\n: SCALED ( n -- ) ( F: r1 -- r2 )\n```\n\nMultiplies a reading by a whole number.\n\nIts stack comment agrees with its code.\n",
            (string)(await server.Ask("textDocument/hover", "main.fth", 3, 7))!["contents"]!["value"]!
        );
        Assert.StartsWith(
            "```forth\n: SHIFTED ( F: r1 -- r2 ) ( n -- )\n```\n\nAdds a whole number to a reading.\n\nIts stack comment agrees with its code.\n",
            (string)(await server.Ask("textDocument/hover", "main.fth", 3, 16))!["contents"]!["value"]!
        );
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 60_000)]
    public async Task TasksLoadPackagesWhileOthersDefineWords() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(TasksLoadPackagesWhileOthersDefineWords)));

        await Install(workspace, [
            ("app/packages/slow/slow.fth", """
                : SLOW-ONE ( -- n )  1 ;
                PAUSE PAUSE
                [DEFINED] PROGRAM-WORD [IF] .( INCORRECT RESULT: the package sees the program's words) CR [THEN]
                [DEFINED] WHILE-LOADING [IF] .( INCORRECT RESULT: the package sees words defined while it loads) CR [THEN]
                : SLOW-TWO ( -- n )  2 ;

                """),
            ("app/packages/counted/counted.fth", """
                .( loading counted) CR
                : COUNTED-ONE ( -- n )  1 ;
                PAUSE PAUSE
                : COUNTED-TWO ( -- n )  2 ;

                """),
            ("app/main.fth", """
                TASK LOADER  LOADER CONSTRUCT
                : PROGRAM-WORD ( -- n )  10 ;
                : LOAD-SLOW ( -- )  S" slow" REQUIRED  S" SLOW-ONE SLOW-TWO + . CR" EVALUATE ;
                ' LOAD-SLOW LOADER START-TASK  PAUSE
                : WHILE-LOADING ( -- n )  PROGRAM-WORD 1+ ;
                WHILE-LOADING . CR
                100 MS
                REQUIRE slow
                SLOW-TWO . CR

                """),
            ("app/packages/marked/marked.fth", """
                PAUSE
                FORTH-WORDLIST SET-CURRENT
                : MARKED-HELPER ( -- n )  5 ;
                PAUSE
                [DEFINED] MARKED-HELPER [IF] .( INCORRECT RESULT: the package sees a word that a marker removed) [ELSE] .( removed) [THEN] CR

                """),
            ("app/marked.fth", """
                TASK LOADER  LOADER CONSTRUCT
                : LOAD-MARKED ( -- )  S" marked" REQUIRED ;
                ' LOAD-MARKED LOADER START-TASK  PAUSE
                MARKER BEFORE-HELPER  PAUSE
                BEFORE-HELPER  100 MS
                [DEFINED] MARKED-HELPER . CR

                """),
            ("app/twice.fth", """
                TASK FIRST  FIRST CONSTRUCT
                TASK SECOND  SECOND CONSTRUCT
                : USE-COUNTED ( -- )  S" counted" REQUIRED  S" COUNTED-ONE COUNTED-TWO + ." EVALUATE ;
                ' USE-COUNTED FIRST START-TASK  ' USE-COUNTED SECOND START-TASK
                FIRST JOIN SECOND JOIN CR

                """),
        ], cancellation);

        Assert.Equal((0, "11 \n3 \n2 \n", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal((0, "loading counted\n3 3 \n", ""), await Run(workspace, "app", "twice.fth"));
        Assert.Equal((0, "removed\n0 \n", ""), await Run(workspace, "app", "marked.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task IncludeAlwaysLoadsAFile() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(IncludeAlwaysLoadsAFile)));

        await Install(
            workspace,
            [
                ("home/ians-forth/packages/prelude/prelude.fth", ".( prelude from the user's folder) CR"),
                ("app/packages/greet/greet.fth", ".( greet from the project) CR"),
                ("app/greet", ".( greet beside the program) CR"),
                ("app/main.fth", "INCLUDE greet\nS\" greet\" INCLUDED\nREQUIRE greet\n"),
            ],
            cancellation
        );
        await Write(
            workspace,
            [
                ("loose/main.fth", "INCLUDE prelude\nINCLUDE setup\nREQUIRE prelude\n"),
                ("loose/prelude", ".( prelude beside main) CR"),
                ("loose/setup", ".( setup beside main) CR"),
            ],
            cancellation
        );

        Assert.Equal((0, "greet beside the program\ngreet beside the program\ngreet from the project\n", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal((0, "prelude beside main\nsetup beside main\nprelude from the user's folder\n", ""), await Run(workspace, "loose", "main.fth"));
        Assert.Equal((0, "prelude beside main\nsetup beside main\nprelude from the user's folder\n", ""), await Run(workspace, "", "loose/main.fth"));
        Assert.Equal((0, "prelude beside main\n", ""), await Run(workspace, "loose", "prelude"));
        Assert.Equal((1, "", "INCLUDE: File not found: nothing\n"), await Run(workspace, "loose", "-e", "INCLUDE nothing"));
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

        await Write(workspace, [("app/project.fth", "DEPENDS greet git@example.com:../greet v1.0.0\n")], cancellation);
        Assert.Equal((1, "", "project.fth gets greet from git@example.com:../greet, but --get can't name a folder after it.\n"), await Run(workspace, "app", "--get"));

        await Write(workspace, [("app/project.fth", "DEPENDS greet -uowned v1.0.0\n")], cancellation);

        Assert.Equal((1, "", "project.fth gets greet from -uowned, which starts with a dash, so --get won't pass it to git.\n"), await Run(workspace, "app", "--get"));
        Assert.Equal((1, "", "project.fth gets greet from --upload-pack=touch, which starts with a dash, so --get won't pass it to git.\n"), await Run(workspace, "app", "--get", "greet", "--upload-pack=touch", "v1.0.0"));
        Assert.Equal((1, "", "Greet isn't a package name, which has only lowercase letters, digits and hyphens.\n"), await Run(workspace, "app", "--get", "Greet", "../repos/greet", "v1.0.0"));
        Assert.Equal((1, "", "1.0.0 isn't a tag such as v1.2.0.\n"), await Run(workspace, "app", "--get", "greet", "../repos/greet", "1.0.0"));

        await Write(workspace, [("app/project.fth", "DEPENDS greet ../repos/greet v1.0.0\n")], cancellation);

        Assert.Equal((1, "", "--get needs git, which isn't installed or isn't on the PATH. Install it from https://git-scm.com and try again.\n"), await Run(workspace, "app", ["--get"], path: empty));
        Assert.Equal((1, "", "Unable to get greet v9.0.0 from ../repos/greet: fatal: Remote branch v9.0.0 not found in upstream origin\n"), await Run(workspace, "app", "--get", "greet", "../repos/greet", "v9.0.0"));
        Assert.Equal((1, "", $"Unable to get greet v1.0.0 from ../repos/missing: fatal: '{Path.Combine(workspace, "repos/missing")}' does not appear to be a git repository\n"), await Run(workspace, "app", "--get", "greet", "../repos/missing", "v1.0.0"));

        await Tag(workspace, "outer", "v1.0.0", [("pkg/hello/hello.fth", ": HELLO ( -- ) ;"), ("pkg/hello/project.fth", "")], cancellation);

        Assert.Equal((1, "", "Unable to get hello v1.0.0 from ../outer/pkg/hello: it's a folder inside the git repository at ../outer, and a package needs a repository of its own.\n"), await Run(workspace, "app", "--get", "hello", "../outer/pkg/hello", "v1.0.0"));
        Assert.Equal((1, "", "Unable to get hello v1.0.0 from ../outer/pkg/hello/: it's a folder inside the git repository at ../outer, and a package needs a repository of its own.\n"), await Run(workspace, "app", "--get", "hello", "../outer/pkg/hello/", "v1.0.0"));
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

        Assert.Equal((1, "", "There's no project.fth here or in a folder above. To get a package for scripts outside a project, use ians-forth --get NAME URL TAG.\n"), await Run(workspace, "scripts", "--get"));
        Assert.Equal((0, "", ""), await Run(workspace, "scripts", "--get", "--check"));

        Assert.Equal((0, "Got greet v1.0.0\n", ""), await Run(workspace, "scripts", "--get", "greet", "../repos/greet", "v1.0.0"));
        Assert.Equal($"DEPENDS greet {Path.Combine(workspace, "repos/greet")} v1.0.0\n", await File.ReadAllTextAsync(Path.Combine(user, "project.fth"), cancellation));
        Assert.Equal("* -text\n", await File.ReadAllTextAsync(Path.Combine(user, "packages/.gitattributes"), cancellation));
        Assert.Equal((0, "greet 1.0\n", ""), await Run(workspace, "scripts", "script.fth"));

        Assert.Equal((0, "Got greet v1.1.0\n", ""), await Run(workspace, "scripts", "--get", "greet", "../repos/greet", "v1.1.0"));
        Assert.Equal($"DEPENDS greet {Path.Combine(workspace, "repos/greet")} v1.1.0\n", await File.ReadAllTextAsync(Path.Combine(user, "project.fth"), cancellation));
        Assert.Equal((0, "greet 1.1\n", ""), await Run(workspace, "scripts", "script.fth"));

        Assert.Equal((0, "Got greet v1.1.0\n", ""), await Run(workspace, "scripts", "--get"));
        Assert.Equal((0, $"Checked greet v1.1.0 from {Path.Combine(workspace, "repos/greet")}\n", ""), await Run(workspace, "scripts", "--get", "--check"));

        await File.AppendAllTextAsync(Path.Combine(user, "packages/greet/greet.fth"), "\\ Changed by hand\n", cancellation);

        Assert.Equal((1, "", $"script.fth:1:1: error: REQUIRE: The files in {Path.Combine(user, "packages/greet")} don't match your packages folder's lock: something changed them after --get fetched greet v1.1.0. Run ians-forth --get to put them back. [-37]\n"), await Run(workspace, "scripts", "script.fth"));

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

        await Install(workspace, [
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

        foreach (var package in (string[])["echo", "copy"]) {
            var folder = Directory.CreateDirectory(Path.Combine(workspace, "repos/app", package, "lib", Platform.Rid)).FullName;
            File.Copy(library, Path.Combine(folder, Platform.LibraryFile("ctest")));
        }

        await Install(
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

        Assert.Equal((0, "42 \n", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal((0, "42 \n", ""), await Run(workspace, "", "app/main.fth"));

        var twice = await Run(workspace, "app", "twice.fth");

        Assert.Equal(1, twice.Status);
        Assert.Contains("packages/copy/copy.fth:2:11: error: ADD-LIB: Library loaded twice: ", twice.Errors);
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

        await Install(workspace, [
            ("app/main.fth", "REQUIRE greet\n"),
            ("app/caught.fth", "S\" greet\" ' REQUIRED CATCH .\n"),
            ("app/packages/greet/greet.fth", ": GREET ( -- ) ;"),
            ("app/packages/greet/project.fth", "\\ Needs words from 1.0.0\nIANS-FORTH 1.0.0\n"),
        ], cancellation);

        var error = Assert.IsType<Error>(Include(main, "0.9.0").Value);

        Assert.Equal(Errors.NewerVersion, error.Code);
        Assert.Equal($"{Path.GetRelativePath(Environment.CurrentDirectory, main)}:1:1: error: REQUIRE: greet needs Ian's Forth 1.0.0 or newer, and this is 0.9.0. [-277]", error.Message);
        Assert.IsType<Error>(Include(main, "1.0.0-beta.2").Value);
        Assert.IsType<Ok>(Include(main, "1.0.0").Value);
        Assert.IsType<Ok>(Include(main, "1.10.0").Value);

        var printed = new StringWriter();

        Assert.IsType<Ok>(new Interpreter(new Output(printed), new Input(TextReader.Null), version: "0.9.0").Include(caught).Value);
        Assert.Equal("-277 ", printed.ToString());

        static Result Include(string path, string version) =>
            new Interpreter(new Output(TextWriter.Null), new Input(TextReader.Null), version: version).Include(path);
    }

    [Fact(Timeout = 120_000)]
    public async Task ProjectsGetTheIansForthTheyNeed() {
        static string[] Diagnosed((int Status, string Output, string Errors) run) =>
            [.. JsonNode.Parse(run.Output)!["diagnostics"]!.AsArray().Select(diagnostic => $"{diagnostic!["file"]}:{diagnostic["line"]}:{diagnostic["column"]}: {diagnostic["severity"]}: {diagnostic["message"]} [{diagnostic["code"]}]")];

        var cancellation = TestContext.Current.CancellationToken;

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(ProjectsGetTheIansForthTheyNeed)));
        var running = Suite.Versioned(workspace, "1.0.0");
        var executable = OperatingSystem.IsWindows() ? ".exe" : "";
        var root = "project.fth needs Ian's Forth 1.1.0 or newer, and this is 1.0.0.";
        var manifest = $"project.fth:2:1: error: IANS-FORTH: {root} [-277]";
        var typo = "typo.fth:1:1: error: NOPE: Unable to recognize word. [-13]";
        var text = "text v1.0.0 needs Ian's Forth 1.1.0 or newer, and this is 1.0.0.";
        var required = $"{Path.Combine("packages", "greet", "greet.fth")}:1:1: error: REQUIRE: text needs Ian's Forth 1.1.0 or newer, and this is 1.0.0. [-277]";

        foreach (var (needs, line) in ((string, string)[])[("omitted", ""), ("older", "IANS-FORTH 0.9.0\n"), ("equal", "IANS-FORTH 1.0.0\n"), ("newer", "IANS-FORTH 1.1.0\n")]) {
            var folder = Path.Combine(workspace, needs);
            var refused = needs == "newer";
            var status = refused ? 1 : 0;
            var got = "Got greet v1.0.0\nGot text v1.0.0\n";

            await Publish(folder, "text", "v1.0.0", ".( text loaded) CR\n: TEXT ( -- )  .\" text\" CR ;", cancellation, line);
            await Publish(folder, "greet", "v1.0.0", "REQUIRE text\n: GREET ( -- )  .\" greet \" TEXT ;", cancellation, "DEPENDS text ../text v1.0.0\n");
            await Write(folder, [
                ("root/project.fth", $"MAIN hi.fth\n{line}"),
                ("root/hi.fth", "42 . CR\n"),
                ("root/typo.fth", "NOPE\n"),
                ($"root/hi{executable}", "old"),
                ("app/project.fth", "MAIN main.fth\nDEPENDS greet ../repos/greet v1.0.0\n"),
                ("app/main.fth", "REQUIRE greet\nGREET\n"),
                ($"app/main{executable}", "old"),
            ], cancellation);

            var problem = refused ? $"{root}\n" : "";

            Assert.Equal((status, "", problem), await Run(folder, "root", ["--get"], program: running));
            Assert.Equal(!refused, File.Exists(Path.Combine(folder, "root/project.lock")));
            Assert.Equal((status, "", problem), await Run(folder, "root", ["--get", "--check"], program: running));
            Assert.Equal((status, "", problem), await Run(folder, "root", ["--build"], program: running));
            Assert.Equal((status, "", problem), await Run(folder, "root", ["--build", "hi.fth", "-o", $"other{executable}"], program: running));
            Assert.Equal(refused, await File.ReadAllTextAsync(Path.Combine(folder, $"root/hi{executable}"), cancellation) == "old");
            Assert.Equal(!refused, File.Exists(Path.Combine(folder, $"root/other{executable}")));
            Assert.Equal((0, "42 \n", ""), await Run(folder, "root", ["hi.fth"], program: running));
            Assert.Equal((1, "", refused ? $"{manifest}\n{typo}\n" : $"{typo}\n"), await Run(folder, "root", ["--check", "hi.fth", "typo.fth"], program: running));
            Assert.Equal(refused ? [manifest] : (string[])[], Diagnosed(await Run(folder, "root", ["--json", "--check", "hi.fth"], program: running)));

            problem = refused ? $"{text}\n" : "";

            Assert.Equal(refused ? (1, "", problem) : (0, got, ""), await Run(folder, "app", ["--get"], program: running));
            Assert.Equal(!refused, File.Exists(Path.Combine(folder, "app/project.lock")));
            Assert.Equal(!refused, Directory.Exists(Path.Combine(folder, "app/packages")));

            if (refused) {
                Assert.Equal((0, got, ""), await Run(folder, "app", "--get"));

                var locked = await File.ReadAllTextAsync(Path.Combine(folder, "app/project.lock"), cancellation);

                Assert.Equal((1, "", problem), await Run(folder, "app", ["--get"], program: running));
                Assert.Equal(locked, await File.ReadAllTextAsync(Path.Combine(folder, "app/project.lock"), cancellation));
            }

            Assert.Equal((status, $"Checked greet v1.0.0 from ../repos/greet\n{(refused ? "" : "Checked text v1.0.0 from ../repos/text\n")}", problem), await Run(folder, "app", ["--get", "--check"], program: running));
            Assert.Equal((status, "", problem), await Run(folder, "app", ["--build"], program: running));
            Assert.Equal(refused, await File.ReadAllTextAsync(Path.Combine(folder, $"app/main{executable}"), cancellation) == "old");
            Assert.Equal(
                refused
                    ? (1, "", $"{required}\n  included from main.fth:1:1\n")
                    : (0, "text loaded\ngreet text\n", ""),
                await Run(folder, "app", ["main.fth"], program: running)
            );
            Assert.Equal(refused ? [required] : (string[])[], Diagnosed(await Run(folder, "app", ["--json", "main.fth"], program: running)));
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesClashVisibly() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesClashVisibly)));

        await Install(workspace, [
            ("app/project.fth", "\\ Two packages that both define DISTANCE\n"),
            ("app/packages/metric/metric.fth", "PACKAGE UNITS\n: METRES ( -- n )  1000 ;\n: METRIC-ONLY ( -- ) ;\nPUBLIC\n: DISTANCE ( n -- m )  METRES * ;\nEND-PACKAGE\n"),
            ("app/packages/imperial/imperial.fth", "PACKAGE UNITS\n: METRES ( -- n )  1609 ;\nPUBLIC\n: DISTANCE ( n -- m )  METRES * ;\n: SAW-METRIC? ( -- flag )  [DEFINED] METRIC-ONLY LITERAL ;\nEND-PACKAGE\n"),
            ("app/packages/quiet/quiet.fth", ": EMIT ( char -- )  DROP ;\n: HUSH ( -- )  [CHAR] ! EMIT ;\n"),
            ("app/main.fth", "REQUIRE metric\n2 DISTANCE . CR\nREQUIRE imperial\n2 DISTANCE . SAW-METRIC? . CR\nREQUIRE quiet\nHUSH CHAR ! EMIT CR\n: DISTANCE ( n -- m ) ;\n2 DISTANCE . CR\nORDER\n"),
        ], cancellation);

        Assert.Equal(
            (
                0,
                "2000 \n3218 0 \n!\n2 \nSearch order: FORTH quiet imperial metric\nCompilation: FORTH\n",
                "main.fth:3:1: warning: UNITS in imperial hides UNITS in metric. [hidden-word]\nmain.fth:3:1: warning: DISTANCE in imperial hides DISTANCE in metric. [hidden-word]\nmain.fth:5:1: warning: EMIT in quiet is hidden by EMIT in FORTH. [hidden-word]\n"
            ),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesLeaveTheStackEmpty() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesLeaveTheStackEmpty)));

        await Install(workspace, [
            ("app/project.fth", "\\ A package that forgot its END-PACKAGE\n"),
            ("app/packages/unfinished/unfinished.fth", "PACKAGE UNFINISHED-HELPERS\n: HELPER ( -- ) ;\n"),
            ("app/packages/careful/careful.fth", "DEPTH CONSTANT CAREFUL-DEPTH\n"),
            ("app/main.fth", "1 2 3 REQUIRE careful CAREFUL-DEPTH . .S CR\nREQUIRE unfinished\n"),
        ], cancellation);

        Assert.Equal(
            (1, "0 <3> 1 2 3 \n", "main.fth:2:1: error: REQUIRE: unfinished left 1 item on the stack, but a package has to leave it empty. Check that each PACKAGE has its END-PACKAGE. [-22]\n"),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesReadTheirOwnFiles() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesReadTheirOwnFiles)));
        var elsewhere = Directory.CreateDirectory(Path.Combine(workspace, "elsewhere")).FullName;

        await Install(workspace, [
            ("app/project.fth", "MAIN main.fth\nOUTPUT forecast\n"),
            ("app/main.fth", "REQUIRE forecast\nTODAY SLURP-FILE TYPE\n"),
            ("app/forecast.txt", "INCORRECT RESULT: the program's file\n"),
            ("app/packages/forecast/forecast.fth", ": TODAY ( -- addr u )  S\" forecast.txt\" PACKAGE-PATH ;\n"),
            ("app/packages/forecast/forecast.txt", "Sunny\n"),
            ("app/packages/forecast/project.fth", "EMBED forecast.txt\n"),
            ("broken/project.fth", "MAIN main.fth\n"),
            ("broken/main.fth", "REQUIRE forecast\n"),
            ("broken/packages/forecast/forecast.fth", "\n"),
            ("broken/packages/forecast/project.fth", "EMBED missing.txt\n"),
        ], cancellation);

        Assert.Equal((0, "Sunny\n", ""), await Run(workspace, "", "app/main.fth"));
        Assert.Equal((1, "", "PACKAGE-PATH: Only valid in a package's files, while REQUIRE loads them. A program finds its own files with PROGRAM-PATH.\n"), await Run(workspace, "app", "-e", "S\" forecast.txt\" PACKAGE-PATH", "main.fth"));
        Assert.Equal((0, "", ""), await Run(workspace, "app", "--build"));
        Assert.Equal((1, "", "No files match missing.txt in the package forecast.\n"), await Run(workspace, "broken", "--build"));

        Directory.Delete(Path.Combine(workspace, "app/packages"), recursive: true);

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(elsewhere, name));
        }

        File.Move(Path.Combine(workspace, "app/forecast"), Path.Combine(elsewhere, "forecast"));

        Assert.Equal((0, "Sunny\n", ""), await Run(workspace, "elsewhere", [], program: Path.Combine(elsewhere, "forecast")));
    }

    [Fact(Timeout = 120_000)]
    public async Task MinorVersionsBreakBeforeOne() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(MinorVersionsBreakBeforeOne)));

        await Publish(workspace, "units", "v0.1.0", """: UNITS ( -- )  ." units 0.1.0" CR ;""", cancellation);
        await Publish(workspace, "units", "v0.1.1", """: UNITS ( -- )  ." units 0.1.1" CR ;""", cancellation);
        await Publish(workspace, "units", "v0.2.0", """: UNITS ( -- )  ." units 0.2.0" CR ;""", cancellation);
        await Publish(workspace, "gauge", "v1.0.0", "REQUIRE units\n: GAUGE ( -- )  UNITS ;", cancellation, "DEPENDS units ../units v0.1.0\n");
        await Write(workspace, [
            ("patches/project.fth", "DEPENDS gauge ../repos/gauge v1.0.0\nDEPENDS units ../repos/units v0.1.1\n"),
            ("patches/main.fth", "REQUIRE gauge\nGAUGE\n"),
            ("minors/project.fth", "DEPENDS gauge ../repos/gauge v1.0.0\nDEPENDS units ../repos/units v0.2.0\n"),
        ], cancellation);

        Assert.Equal((0, "Got gauge v1.0.0\nGot units v0.1.1\n", ""), await Run(workspace, "patches", "--get"));
        Assert.Equal((0, "units 0.1.1\n", ""), await Run(workspace, "patches", "main.fth"));
        Assert.Equal((1, "", "project.fth needs units v0.2.0, but gauge v1.0.0 needs units v0.1.0, which has a different minor version, and before 1.0 that can break programs as a new major version can.\n"), await Run(workspace, "minors", "--get"));
        Assert.False(Directory.Exists(Path.Combine(workspace, "minors/packages")));
    }

    [Fact(Timeout = 120_000)]
    public async Task PackagesLoadOnTheirOwn() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesLoadOnTheirOwn)));
        var programs = Path.Combine(Suite.Root, "Forth.Tests/Programs");
        var fixtures = Path.Combine(programs, "packages");
        List<(string Name, string Text)> files = [("app/project.fth", "\\ The packages that requiretest.fth loads\n")];

        foreach (var file in Directory.EnumerateFiles(fixtures, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)) {
            files.Add(($"app/packages/{Path.GetRelativePath(fixtures, file).Replace('\\', '/')}", await File.ReadAllTextAsync(file, cancellation)));
        }

        files.Add(("app/ttester.fs", await File.ReadAllTextAsync(Path.Combine(Suite.Root, "forth-standard-test-suite/src/ttester.fs"), cancellation)));
        files.Add(("app/tester.fth", (await File.ReadAllTextAsync(Path.Combine(programs, "tester.fth"), cancellation)).Replace("../../forth-standard-test-suite/src/ttester.fs", "ttester.fs")));
        files.Add(("app/requiretest.fth", await File.ReadAllTextAsync(Path.Combine(programs, "requiretest.fth"), cancellation)));
        files.Add(("app/cover-test.fth", "REQUIRE tally\n: TALLY-TWICE ( n -- n+2 )  TALLY-UP TALLY-UP ;\nT{ 1 TALLY-TWICE -> 3 }T\n"));

        await Install(workspace, [.. files], cancellation);

        var (status, output, errors) = await Run(workspace, "app", "requiretest.fth");

        Assert.Equal((0, ""), (status, errors));
        Assert.DoesNotContain("INCORRECT", output);
        Assert.DoesNotContain("WRONG", output);
        Assert.EndsWith("End of package tests\n", output);
        Assert.Equal((0, "1 test passed.\nThere are no definitions to check.\n", ""), await Run(workspace, "app", "--test", "--cover", "cover-test.fth"));
    }

    [Fact(Timeout = 120_000)]
    public async Task PackagesKeepToTheirOwnNames() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesKeepToTheirOwnNames)));

        await Tag(workspace, "repos/alice/json", "v1.0.0", [("json.fth", ": WHOSE ( -- )  .\" alice's json\" CR ;\n")], cancellation);
        await Tag(workspace, "repos/other/json", "v1.0.0", [("json.fth", ": WHOSE ( -- )  .\" other json\" CR ;\n")], cancellation);
        await Tag(workspace, "repos/carol/json-forth", "v0.3.1", [("project.fth", "MAIN lib.fth\n"), ("lib.fth", ": WHOSE ( -- )  .\" carol's json\" CR ;\n")], cancellation);
        await Tag(workspace, "repos/bob/weather", "v2.0.0", [("project.fth", "DEPENDS json ../../carol/json-forth v0.3.1\n"), ("weather.fth", "REQUIRE json\n: FORECAST ( -- )  WHOSE ;\n")], cancellation);
        await Write(workspace, [
            ("app/project.fth", "DEPENDS json ../repos/alice/json v1.0.0\nDEPENDS weather ../repos/bob/weather v2.0.0\n"),
            ("app/main.fth", "REQUIRE json\nREQUIRE weather\nWHOSE FORECAST ORDER\n"),
            ("both/project.fth", "DEPENDS json ../repos/alice/json v1.0.0\nDEPENDS cjson ../repos/carol/json-forth v0.3.1\n"),
            ("both/main.fth", "REQUIRE json\nREQUIRE cjson\nWHOSE\n"),
            ("clash/project.fth", "DEPENDS json ../repos/alice/json v1.0.0\nDEPENDS other ../repos/other/json v1.0.0\n"),
        ], cancellation);

        Assert.Equal((0, "Got json v1.0.0\nGot json v0.3.1\nGot weather v2.0.0\n", ""), await Run(workspace, "app", "--get"));
        Assert.Equal((0, "alice's json\ncarol's json\nSearch order: FORTH weather json\nCompilation: FORTH\n", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal(["json", "json-forth", "weather"], Directory.GetDirectories(Path.Combine(workspace, "app/packages")).Select(Path.GetFileName).Order(StringComparer.Ordinal));

        var locked = (await File.ReadAllLinesAsync(Path.Combine(workspace, "app/project.lock"), cancellation)).Select(line => string.Join(' ', line.Split(' ').Take(3)));

        Assert.Equal(["\\ ians-forth --get", "json ../repos/alice/json v1.0.0", "json ../repos/carol/json-forth v0.3.1", "weather ../repos/bob/weather v2.0.0"], locked);

        Assert.Equal((0, "Got cjson v0.3.1\nGot json v1.0.0\n", ""), await Run(workspace, "both", "--get"));
        Assert.Equal((0, "carol's json\n", "main.fth:2:1: warning: WHOSE in cjson hides WHOSE in json. [hidden-word]\n"), await Run(workspace, "both", "main.fth"));

        Assert.Equal((1, "", "Two repositories would land in packages/json: ../repos/alice/json and ../repos/other/json.\n"), await Run(workspace, "clash", "--get"));
        Assert.False(Directory.Exists(Path.Combine(workspace, "clash/packages")));

        await Tag(workspace, "repos/bob/weather", "v2.1.0", [("weather.fth", "REQUIRE json\nREQUIRE text\n: FORECAST ( -- )  WHOSE ;\n")], cancellation);
        await Write(workspace, [
            ("careless/project.fth", "DEPENDS weather ../repos/bob/weather v2.1.0\n"),
            ("careless/main.fth", "REQUIRE weather\n"),
        ], cancellation);

        Assert.Equal((0, "Got json v0.3.1\nGot weather v2.1.0\n", ""), await Run(workspace, "careless", "--get"));
        Assert.Equal((1, "", "packages/weather/weather.fth:2:1: error: REQUIRE: weather requires text, but weather's project.fth doesn't depend on it. A package can only require what its project.fth depends on, so weather's author has to add a DEPENDS line for text. [-38]\n  included from main.fth:1:1\n"), await Run(workspace, "careless", "main.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task EditedPackagesAreNoticed() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(EditedPackagesAreNoticed)));
        var greet = Path.Combine(workspace, "app/packages/greet/greet.fth");
        var changed = "The files in packages/greet don't match project.lock: something changed them after --get fetched greet v1.0.0. Run ians-forth --get to put them back.";

        await Install(workspace, [
            ("app/project.fth", "MAIN main.fth\n"),
            ("app/main.fth", "REQUIRE greet\nGREET\n"),
            ("app/packages/greet/greet.fth", ": GREET ( -- )  .\" Hello\" CR ;\n"),
        ], cancellation);

        Assert.Equal((0, "Checked greet v1.0.0 from ../repos/app/greet\n", ""), await Run(workspace, "app", "--get", "--check"));
        Assert.Equal((0, "Hello\n", ""), await Run(workspace, "app", "main.fth"));

        await File.AppendAllTextAsync(greet, ": GREET ( -- )  .\" INCORRECT RESULT: an edited package\" CR ;\n", cancellation);
        Directory.CreateDirectory(Path.Combine(workspace, "app/packages/stray"));

        Assert.Equal((1, "", $"main.fth:1:1: error: REQUIRE: {changed} [-37]\n"), await Run(workspace, "app", "main.fth"));
        Assert.Equal((1, "", $"{changed}\npackages/stray isn't in project.lock, so delete it.\n"), await Run(workspace, "app", "--get", "--check"));
        Assert.Equal((1, "", $"{changed}\npackages/stray isn't in project.lock, so delete it.\n"), await Run(workspace, "app", "--build"));
        Assert.False(File.Exists(Path.Combine(workspace, "app/main")));

        Assert.Equal((0, "Got greet v1.0.0\n", ""), await Run(workspace, "app", "--get"));
        Directory.Delete(Path.Combine(workspace, "app/packages/stray"));
        Assert.Equal((0, "Hello\n", ""), await Run(workspace, "app", "main.fth"));

        await File.WriteAllTextAsync(Path.Combine(workspace, "app/project.fth"), "MAIN main.fth\nDEPENDS greet ../repos/app/greet v1.1.0\n", cancellation);

        Assert.Equal((1, "", "main.fth:1:1: error: REQUIRE: project.fth asks for greet v1.1.0 from ../repos/app/greet, but project.lock doesn't have it, so run ians-forth --get. [-38]\n"), await Run(workspace, "app", "main.fth"));

        await File.WriteAllTextAsync(Path.Combine(workspace, "app/project.fth"), "MAIN main.fth\nDEPENDS greet ../repos/app/greet v1.0.0\n", cancellation);
        Directory.Delete(Path.Combine(workspace, "app/packages/greet"), recursive: true);

        Assert.Equal((1, "", "main.fth:1:1: error: REQUIRE: Package not found: greet. project.lock has it, but packages/greet isn't there, so run ians-forth --get. [-38]\n"), await Run(workspace, "app", "main.fth"));
    }

    [Fact(Timeout = 120_000)]
    public async Task VendoredProjectsNeedNoNetwork() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(VendoredProjectsNeedNoNetwork)));
        var empty = Directory.CreateDirectory(Path.Combine(workspace, "empty")).FullName;

        await Tag(workspace, "repos/text", "v1.0.0", [("text.fth", ": SHOUTED ( addr u -- )  TYPE .\" !\" ;\n")], cancellation);
        await Tag(workspace, "repos/greet", "v1.0.0", [("project.fth", "DEPENDS text ../text v1.0.0\n"), ("greet.fth", "REQUIRE text\n: GREET ( -- )  S\" Hello\" SHOUTED CR ;\n")], cancellation);
        await Write(workspace, [
            ("app/project.fth", "MAIN main.fth\nOUTPUT hello\nDEPENDS greet ../repos/greet v1.0.0\n"),
            ("app/main.fth", "REQUIRE greet\nGREET\n"),
        ], cancellation);

        Assert.Equal((0, "Got greet v1.0.0\nGot text v1.0.0\n", ""), await Run(workspace, "app", "--get"));

        Copy(Path.Combine(workspace, "app"), Path.Combine(workspace, "clean/app"));

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(workspace, "clean/app", name));
        }
        Directory.Delete(Path.Combine(workspace, "repos"), recursive: true);

        Assert.Equal((0, "Checked greet v1.0.0 from ../repos/greet\nChecked text v1.0.0 from ../repos/text\n", ""), await Run(workspace, "clean/app", ["--get", "--check"], path: empty));
        Assert.Equal((0, "", ""), await Run(workspace, "clean/app", ["--build"], path: empty));
        Assert.Equal((0, "Hello!\n", ""), await Run(workspace, "clean/app", [], path: empty, program: Path.Combine(workspace, "clean/app/hello")));

        var definitions = await Run(workspace, "app", ["-e", "REQUIRE greet  SEE GREET  ORDER"], path: empty);

        Assert.Equal(0, definitions.Status);
        Assert.Equal(definitions, await Run(workspace, "clean/app", ["-e", "REQUIRE greet  SEE GREET  ORDER"], path: empty));
    }

    [Fact(Timeout = 60_000)]
    public async Task OldLocksMoveToTheNewFolders() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(OldLocksMoveToTheNewFolders)));
        var packages = Path.Combine(workspace, "app/packages");

        await Tag(workspace, "repos/units-forth", "v1.0.0", [("units.fth", ": UNITS ( -- )  .\" units\" CR ;\n")], cancellation);
        await Write(workspace, [
            ("app/project.fth", "DEPENDS units ../repos/units-forth v1.0.0\n"),
            ("app/main.fth", "REQUIRE units\nUNITS\n"),
        ], cancellation);

        Assert.Equal((0, "Got units v1.0.0\n", ""), await Run(workspace, "app", "--get"));

        Directory.Move(Path.Combine(packages, "units-forth"), Path.Combine(packages, "units"));
        File.Delete(Path.Combine(packages, ".gitattributes"));

        Assert.Equal((1, "", "main.fth:1:1: error: REQUIRE: Package not found: units. project.lock has it, but packages/units-forth isn't there, so run ians-forth --get. [-38]\n"), await Run(workspace, "app", "main.fth"));
        Assert.Equal((1, "", "Package not found: units. project.lock has it, but packages/units-forth isn't there, so run ians-forth --get.\npackages/units isn't in project.lock, so delete it.\n"), await Run(workspace, "app", "--get", "--check"));
        Assert.Equal((0, "Got units v1.0.0\n", ""), await Run(workspace, "app", "--get"));
        Assert.Equal([".gitattributes", "units-forth"], Directory.GetFileSystemEntries(packages).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal((0, "units\n", ""), await Run(workspace, "app", "main.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task GetRunsNoPackageCode() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(GetRunsNoPackageCode)));
        var loaded = Path.Combine(workspace, "app/loaded.txt");
        var read = Path.Combine(workspace, "careful/read.txt");

        await Tag(workspace, "repos/station", "v1.0.0", [
            ("project.fth", "MAIN station.fth\n"),
            ("station.fth", "S\" loaded.txt\" W/O CREATE-FILE THROW CLOSE-FILE THROW\n: READING ( -- n )  21 ;\n"),
        ], cancellation);
        await Tag(workspace, "repos/sensor", "v1.0.0", [
            ("project.fth", "S\" read.txt\" W/O CREATE-FILE THROW CLOSE-FILE THROW\n"),
            ("sensor.fth", ": SENSOR ( -- n )  7 ;\n"),
        ], cancellation);
        await Write(workspace, [
            ("app/project.fth", "DEPENDS station ../repos/station v1.0.0\n"),
            ("careful/project.fth", "DEPENDS sensor ../repos/sensor v1.0.0\n"),
        ], cancellation);

        Assert.Equal((0, "Got station v1.0.0\n", ""), await Run(workspace, "app", "--get"));
        Assert.Equal((0, "Checked station v1.0.0 from ../repos/station\n", ""), await Run(workspace, "app", "--get", "--check"));
        Assert.False(File.Exists(loaded));

        Assert.Equal((0, "21 ", ""), await Run(workspace, "app", "-e", "REQUIRE station READING ."));
        Assert.True(File.Exists(loaded));

        var got = await Run(workspace, "careful", "--get");

        Assert.Equal(1, got.Status);
        Assert.Contains("Only project words can be used here.", got.Errors);
        Assert.False(File.Exists(read));
    }

    [Fact(Timeout = 60_000)]
    public async Task TurtleComesWithIansForth() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(TurtleComesWithIansForth)));
        var elsewhere = Directory.CreateDirectory(Path.Combine(workspace, "elsewhere")).FullName;
        var line = new string('⠉', 60) + "\n";

        await Install(workspace, [
            ("own/project.fth", "\\ A project with a turtle of its own\n"),
            ("own/packages/turtle/turtle.fth", ": FORWARD ( n -- )  .\" The project's turtle walks \" . CR ;\n"),
            ("own/main.fth", "REQUIRE turtle\n10 FORWARD\n"),
        ], cancellation);
        await Write(workspace, [
            ("app/project.fth", "\\ A project that draws, with no DEPENDS line for turtle\n"),
            ("app/main.fth", "REQUIRE turtle\n90 RIGHT 100 FORWARD DRAW ORDER\n"),
            ("plain/project.fth", "\\ A project that doesn't draw\n"),
            ("plain/main.fth", "[DEFINED] FORWARD . CR\n10 FORWARD\n"),
            ("loose/script.fth", "REQUIRE turtle\n90 RIGHT 100 FORWARD DRAW\n"),
            ("built/project.fth", "MAIN main.fth\nOUTPUT drawing\n"),
            ("built/main.fth", "REQUIRE turtle\n90 RIGHT 100 FORWARD DRAW\n"),
        ], cancellation);

        Assert.Equal((0, $"{line}Search order: FORTH turtle\nCompilation: FORTH\n", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal((0, line, ""), await Run(workspace, "loose", "script.fth"));
        Assert.Equal((0, line, ""), await Run(workspace, "elsewhere", "-e", "REQUIRE turtle  ALSO TURTLE 90 RIGHT 100 FORWARD PREVIOUS  DRAW"));
        Assert.Equal((1, "0 \n", "main.fth:2:4: error: FORWARD: Unable to recognize word. FORWARD is in the turtle package, so REQUIRE turtle first. [-13]\n"), await Run(workspace, "plain", "main.fth"));
        Assert.Equal((0, "The project's turtle walks 10 \n", ""), await Run(workspace, "own", "main.fth"));
        Assert.Equal((1, "", "REQUIRE: File not found: turtle/missing.fth\n"), await Run(workspace, "app", "-e", "REQUIRE turtle/missing.fth"));

        Assert.Equal((0, "", ""), await Run(workspace, "built", "--build"));

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(elsewhere, name));
        }

        File.Move(Path.Combine(workspace, "built/drawing"), Path.Combine(elsewhere, "drawing"));

        Assert.Equal((0, line, ""), await Run(workspace, "elsewhere", [], program: Path.Combine(elsewhere, "drawing")));
    }

    [Fact(Timeout = 60_000)]
    public async Task TurtleLoadsOnItsOwn() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(TurtleLoadsOnItsOwn)));
        var line = new string('⠉', 60) + "\n";

        await Write(workspace, [
            ("app/project.fth", "\\ A project whose words share names with turtle's parts\n"),
            ("app/main.fth", """
                0 WARNINGS !
                : MOVE ( addr1 addr2 u -- )  DROP 2DROP ;
                : FSINCOS ( F: r1 -- r2 r3 )  FDROP 0E 0E ;
                : ALLOCATE ( u -- addr ior )  -1 ;
                : LINES ( -- )  ;
                -1 WARNINGS !
                REQUIRE turtle
                90 RIGHT 100 FORWARD DRAW
                [DEFINED] STEPS . [DEFINED] AT-X . CR
                ONLY FORTH REQUIRE turtle ORDER

                """),
            ("app/hidden.fth", ": DRAW ( -- )  .\" My own drawing\" CR ;\nREQUIRE turtle\n100 FORWARD DRAW\n"),
        ], cancellation);

        Assert.Equal((0, $"{line}0 0 \nSearch order: FORTH turtle\nCompilation: FORTH\n", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal((0, "My own drawing\n", "hidden.fth:2:1: warning: DRAW in turtle is hidden by DRAW in FORTH. [hidden-word]\n"), await Run(workspace, "app", "hidden.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task TurtleIsKnownBeforeItLoads() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(TurtleIsKnownBeforeItLoads)));
        var note = "PEN-UP is in the turtle package, so REQUIRE turtle first.\n";

        await Write(workspace, [
            ("app/project.fth", "\\ A project that checks its drawing\n"),
            ("app/main.fth", "REQUIRE turtle\n: STRIDE ( n -- )  DUP FORWARD FORWARD FORWARD ;\n"),
        ], cancellation);

        var help = await Run(workspace, "app", "--help", "PEN-UP");

        Assert.Equal((0, ""), (help.Status, help.Errors));
        Assert.StartsWith("PEN-UP ( -- )\n", help.Output);
        Assert.Contains(note, help.Output);
        Assert.Contains(note, (await Run(workspace, "app", "-e", "HELP PEN-UP")).Output);
        Assert.Equal((1, "", "': Unable to recognize FORWARD. FORWARD is in the turtle package, so REQUIRE turtle first.\n"), await Run(workspace, "app", "-e", "' FORWARD"));
        Assert.Equal((0, "", "main.fth:2:1: warning: STRIDE says ( n -- ) but takes 2 items and leaves none. [stack-comment]\n"), await Run(workspace, "app", "--check", "main.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task NetComesWithIansForth() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        WebServer.Start();

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(NetComesWithIansForth)));
        var elsewhere = Directory.CreateDirectory(Path.Combine(workspace, "elsewhere")).FullName;
        var fetch = "S\" http://localhost:8765/hello\" HTTP-GET . TYPE CR";
        var hello = "200 Hello, world!\n";
        var needed = "HTTP-GET is in the net package, so REQUIRE net and ALSO NET first.";

        await Install(workspace, [
            ("own/project.fth", "\\ A project with a net of its own\n"),
            ("own/packages/net/net.fth", ": HTTP-GET ( addr u -- )  .\" The project's net fetches \" TYPE CR ;\n"),
            ("own/main.fth", "REQUIRE net\nS\" http://localhost:8765/hello\" HTTP-GET\n"),
            ("forecast/project.fth", "\\ A project whose package loads net after the project has\n"),
            ("forecast/packages/weather/weather.fth", $"REQUIRE net\nALSO NET\n: FORECAST ( -- )  {fetch} ;\nPREVIOUS\n"),
            ("forecast/main.fth", "REQUIRE net\nREQUIRE weather\nFORECAST\n"),
        ], cancellation);
        await Write(workspace, [
            ("app/project.fth", "\\ A project that fetches, with no DEPENDS line for net\n"),
            ("app/main.fth", $"REQUIRE net\nORDER\nALSO NET\n{fetch}\n"),
            ("plain/project.fth", "\\ A project that forgets to load net\n"),
            ("plain/main.fth", $"ALSO NET\n{fetch}\n"),
            ("built/project.fth", "MAIN main.fth\nOUTPUT fetcher\n"),
            ("built/main.fth", $"REQUIRE net\nALSO NET\n{fetch}\n"),
        ], cancellation);

        Assert.Equal((0, $"Search order: FORTH\nCompilation: FORTH\n{hello}", ""), await Run(workspace, "app", "main.fth"));
        Assert.Equal((0, hello, ""), await Run(workspace, "elsewhere", "-e", $"REQUIRE net  ALSO NET  {fetch}"));
        Assert.Equal((1, "", $"main.fth:2:33: error: HTTP-GET: Unable to recognize word. {needed} [-13]\n"), await Run(workspace, "plain", "main.fth"));
        Assert.Equal((1, "", $"HTTP-GET: Unable to recognize word. {needed}\n"), await Run(workspace, "plain", "-e", "HTTP-GET"));
        Assert.Equal((0, "The project's net fetches http://localhost:8765/hello\n", ""), await Run(workspace, "own", "main.fth"));
        Assert.Equal((0, hello, ""), await Run(workspace, "forecast", "main.fth"));

        Assert.Equal((0, "", ""), await Run(workspace, "built", "--build"));

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(elsewhere, name));
        }

        File.Move(Path.Combine(workspace, "built/fetcher"), Path.Combine(elsewhere, "fetcher"));

        Assert.Equal((0, hello, ""), await Run(workspace, "elsewhere", [], program: Path.Combine(elsewhere, "fetcher")));
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesAllocateAsTheyLoadWithoutLeaking() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesAllocateAsTheyLoadWithoutLeaking)));

        await Install(workspace, [
            ("app/project.fth", "\\ A project whose package keeps memory from its load\n"),
            ("app/packages/samples/samples.fth", "CREATE SAMPLES  100 CELLS ALLOCATE THROW ,\n: SAMPLE ( n -- addr )  CELLS SAMPLES @ + ;\n"),
            ("app/tests/drawing-test.fth", "REQUIRE turtle\nREQUIRE samples\nT{ 100 FORWARD 90 RIGHT 100 FORWARD -> }T\nT{ 7 3 SAMPLE !  3 SAMPLE @ -> 7 }T\n"),
            ("app/tests/forgetful-test.fth", "REQUIRE turtle\nT{ 100 FORWARD 16 ALLOCATE NIP -> 0 }T\n"),
        ], cancellation);

        Assert.Equal((0, "2 tests passed.\n", ""), await Run(workspace, "app", "--test", "tests/drawing-test.fth"));
        Assert.Equal((0, "1 test passed.\ntests/forgetful-test.fth left 1 block of memory allocated:\ntests/forgetful-test.fth:2: ALLOCATE\n", ""), await Run(workspace, "app", "--test", "tests/forgetful-test.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task FailedLoadsStayUnpublished() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(FailedLoadsStayUnpublished)));

        await Install(workspace, [
            ("app/packages/probe/probe.fth", ": PARTIAL ( -- n )  7 ;\n99\n"),
            ("app/packages/unfinished/unfinished.fth", "PACKAGE UNFINISHED-PARTS\n: HELPER ( -- n )  6 ;\nPUBLIC\n: EXPORTED ( -- n )  HELPER 1+ ;\n"),
            ("app/packages/consumer/project.fth", "DEPENDS unfinished ../unfinished v1.0.0\n"),
            ("app/packages/consumer/consumer.fth", """
                : LOAD-UNFINISHED ( -- )  S" unfinished" REQUIRED ;
                ' LOAD-UNFINISHED CATCH CONSTANT CONSUMER-CODE
                [DEFINED] EXPORTED CONSTANT CONSUMER-SAW

                """),
            ("app/main.fth", """
                : LOAD-PROBE ( -- )  S" probe" REQUIRED ;
                ' LOAD-PROBE CATCH . CR
                ' LOAD-PROBE CATCH . CR
                [DEFINED] PARTIAL . CR
                REQUIRE consumer
                CONSUMER-CODE . CONSUMER-SAW . CR
                ' LOAD-UNFINISHED CATCH . [DEFINED] EXPORTED . [DEFINED] HELPER . CR

                """),
        ], cancellation);

        Assert.Equal((0, "-22 \n-22 \n0 \n-22 0 \n-22 0 0 \n", ""), await Run(workspace, "app", "main.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task TasksWaitingOnALoadShareItsOutcome() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(TasksWaitingOnALoadShareItsOutcome)));
        var tasks = """
            TASK LOADER  LOADER CONSTRUCT
            TASK FIRST  FIRST CONSTRUCT
            TASK SECOND  SECOND CONSTRUCT
            CREATE LOADED  2 CELLS ALLOT
            CREATE FIRST-SAW  2 CELLS ALLOT
            CREATE SECOND-SAW  2 CELLS ALLOT
            : WAITING? ( a-addr -- flag )  TASK-STATE TASK-WAITING = ;
            : SETTLE ( a-addr -- )  BEGIN PAUSE DUP WAITING? UNTIL DROP ;
            : SHOW ( a-addr -- )  DUP @ . CELL+ @ . ;
            : SHARE ( -- )
                LOADED 1 ['] ATTEMPT LOADER START-TASK-WITH  LOADER SETTLE
                FIRST-SAW 1 ['] ATTEMPT FIRST START-TASK-WITH  SECOND-SAW 1 ['] ATTEMPT SECOND START-TASK-WITH
                FIRST SETTLE  SECOND SETTLE  LOADER AWAKEN
                LOADER JOIN  FIRST JOIN  SECOND JOIN ;

            """;

        await Install(workspace, [
            ("app/packages/stalled/stalled.fth", ": HALFWAY ( -- n )  7 ;\nSTOP\n-100 THROW\n"),
            ("app/packages/steady/steady.fth", ".( steady loads) CR\n: STEADY ( -- n )  3 ;\nSTOP\n"),
            ("app/failing.fth", $"""
                : LOAD-STALLED ( -- )  S" stalled" REQUIRED ;
                : ATTEMPT ( a-addr -- )  ['] LOAD-STALLED CATCH OVER !  S" [DEFINED] HALFWAY" EVALUATE SWAP CELL+ ! ;
                {tasks}
                SHARE
                LOADED SHOW  FIRST-SAW SHOW  SECOND-SAW SHOW  [DEFINED] HALFWAY . CR

                """),
            ("app/steady.fth", $"""
                : LOAD-STEADY ( -- )  S" steady" REQUIRED ;
                : ATTEMPT ( a-addr -- )  ['] LOAD-STEADY CATCH OVER !  S" STEADY" EVALUATE SWAP CELL+ ! ;
                {tasks}
                SHARE
                LOADED SHOW  FIRST-SAW SHOW  SECOND-SAW SHOW  CR
                REQUIRE steady  REQUIRE steady  STEADY . CR

                """),
        ], cancellation);

        Assert.Equal((0, "-100 0 -100 0 -100 0 0 \n", ""), await Run(workspace, "app", "failing.fth"));
        Assert.Equal((0, "steady loads\n0 3 0 3 0 3 \n3 \n", ""), await Run(workspace, "app", "steady.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task FailedPackagesKeepTheirDependencies() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(FailedPackagesKeepTheirDependencies)));

        await Install(workspace, [
            ("app/packages/gauge/gauge.fth", ".( gauge loads) CR\n: GAUGE-READING ( -- n )  21 ;\n"),
            ("app/packages/station/project.fth", "DEPENDS gauge ../gauge v1.0.0\n"),
            ("app/packages/station/parts.fth", ".( station parts load) CR\n: STATION-PART ( -- n )  2 ;\n"),
            ("app/packages/station/station.fth", """
                REQUIRE gauge
                REQUIRE parts.fth
                : STATION-READING ( -- n )  GAUGE-READING STATION-PART * ;
                S" ready.flag" FILE-STATUS NIP [IF]  -100 THROW  [THEN]

                """),
            ("app/main.fth", """
                : LOAD-STATION ( -- )  S" station" REQUIRED ;
                ' LOAD-STATION CATCH . [DEFINED] STATION-READING . CR
                REQUIRE gauge  GAUGE-READING . CR
                S" ready.flag" W/O CREATE-FILE THROW CLOSE-FILE THROW
                ' LOAD-STATION CATCH . STATION-READING . CR
                REQUIRE station  STATION-READING . CR

                """),
        ], cancellation);

        Assert.Equal((0, "gauge loads\nstation parts load\n-100 0 \n21 \nstation parts load\n0 42 \n42 \n", ""), await Run(workspace, "app", "main.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task StoppedLoadsLeaveNothingBehind() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(StoppedLoadsLeaveNothingBehind)));

        await Install(workspace, [
            ("app/packages/lagging/lagging.fth", """
                REQUIRE lagging.fth
                : GO? ( -- flag )  S" go.flag" FILE-STATUS NIP 0= ;
                : WAIT-FOR-GO ( -- )  BEGIN GO? 0= WHILE 10 MS REPEAT ;
                WAIT-FOR-GO
                : LAGGING ( -- n )  11 ;

                """),
            ("app/main.fth", """
                TASK LOADER  LOADER CONSTRUCT
                TASK FIRST  FIRST CONSTRUCT
                VARIABLE LOADED  VARIABLE FIRST-SAW
                : LOAD-LAGGING ( -- )  S" lagging" REQUIRED ;
                : SOON ( -- )  50 ['] LOAD-LAGGING TIMEOUT-EXECUTE ;
                : ATTEMPT ( a-addr -- )  ['] LOAD-LAGGING CATCH SWAP ! ;
                : WAITING? ( a-addr -- flag )  TASK-STATE TASK-WAITING = ;
                : SETTLE ( a-addr -- )  BEGIN PAUSE DUP WAITING? UNTIL DROP ;
                ' SOON CATCH . CR
                LOADED 1 ' ATTEMPT LOADER START-TASK-WITH  LOADER SETTLE
                FIRST-SAW 1 ' ATTEMPT FIRST START-TASK-WITH  FIRST SETTLE
                LOADER KILL  FIRST JOIN
                LOADED @ . FIRST-SAW @ . CR
                S" go.flag" W/O CREATE-FILE THROW CLOSE-FILE THROW
                ' LOAD-LAGGING CATCH . LAGGING . CR

                """),
        ], cancellation);

        Assert.Equal((0, "-292 \n-299 -299 \n0 11 \n", ""), await Run(workspace, "app", "main.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task MarkersKeepStepWithAFailedLoad() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(MarkersKeepStepWithAFailedLoad)));

        await Install(workspace, [
            ("app/packages/brittle/parts.fth", ": BRITTLE-PART ( -- n )  1 ;\n"),
            ("app/packages/brittle/brittle.fth", "REQUIRE parts.fth\nSTOP\n-100 THROW\n"),
            ("app/later.fth", ".( later loads) CR\n: LATER ( -- n )  5 ;\n"),
            ("app/main.fth", """
                TASK LOADER  LOADER CONSTRUCT
                VARIABLE LOADED
                : LOAD-BRITTLE ( -- )  S" brittle" REQUIRED ;
                : ATTEMPT ( a-addr -- )  ['] LOAD-BRITTLE CATCH SWAP ! ;
                : WAITING? ( a-addr -- flag )  TASK-STATE TASK-WAITING = ;
                : SETTLE ( a-addr -- )  BEGIN PAUSE DUP WAITING? UNTIL DROP ;
                LOADED 1 ' ATTEMPT LOADER START-TASK-WITH  LOADER SETTLE
                MARKER UNDO
                REQUIRE later.fth
                LOADER AWAKEN  LOADER JOIN
                LOADED @ . CR
                UNDO
                [DEFINED] LATER . CR
                REQUIRE later.fth
                LATER . CR

                """),
        ], cancellation);

        Assert.Equal((0, "later loads\n-100 \n0 \nlater loads\n5 \n", ""), await Run(workspace, "app", "main.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task TasksTakeTurnsWithAPackage() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(TasksTakeTurnsWithAPackage)));

        await Install(workspace, [
            ("app/packages/units/units.fth", ": HALFWAY ( -- n )  7 ;\nSTOP\nS\" ready.flag\" FILE-STATUS NIP [IF]  -100 THROW  [THEN]\n"),
            ("app/packages/units/extras.fth", ": EXTRA ( -- n )  8 ;\n"),
            ("app/packages/gauges/gauges.fth", ": HALFWAY ( -- n )  7 ;\nREQUIRE extras.fth\nSTOP\n-100 THROW\n"),
            ("app/packages/gauges/extras.fth", ": EXTRA ( -- n )  8 ;\n"),
            ("app/packages/north/north.fth", ".( north starts) CR\nSTOP\n: NORTH ( -- n )  1 ;\n"),
            ("app/packages/south/south.fth", ".( south starts) CR\nSTOP\n: SOUTH ( -- n )  2 ;\n"),
            ("app/settle.fth", """
                : SETTLED? ( a-addr -- flag )  TASK-STATE DUP TASK-WAITING =  SWAP TASK-ENDED =  OR ;
                : SETTLE ( a-addr -- )  BEGIN PAUSE DUP SETTLED? UNTIL DROP ;

                """),
            ("app/watch.fth", """
                INCLUDE settle.fth
                TASK LOADER  LOADER CONSTRUCT
                TASK WANTER  WANTER CONSTRUCT
                VARIABLE LOADED  VARIABLE WANTED  VARIABLE SAW-HALFWAY  VARIABLE SAW-EXTRA
                : RUN-LOADER ( -- )  ['] LOAD-PACKAGE CATCH LOADED ! ;
                : RUN-WANTER ( -- )  ['] LOAD-EXTRAS CATCH WANTED !  S" [DEFINED] HALFWAY SAW-HALFWAY !  [DEFINED] EXTRA SAW-EXTRA !" EVALUATE ;
                : JOIN-BOTH ( -- )  LOADER JOIN  WANTER JOIN ;
                : WATCH ( -- )  10000 ['] JOIN-BOTH TIMEOUT-EXECUTE ;
                : WATCHED ( -- )  ['] WATCH CATCH DUP . CR  IF  LOADER KILL  WANTER KILL  THEN ;
                ' RUN-LOADER LOADER START-TASK  LOADER SETTLE
                ' RUN-WANTER WANTER START-TASK  WANTER SETTLE
                WANTER TASK-STATE TASK-WAITING = . CR
                LOADER WAKE  WATCHED
                LOADED @ . WANTED @ . SAW-HALFWAY @ . SAW-EXTRA @ . CR

                """),
            ("app/failing.fth", """
                : LOAD-PACKAGE ( -- )  S" units" REQUIRED ;
                : LOAD-EXTRAS ( -- )  S" units/extras.fth" REQUIRED ;
                : WAKE ( a-addr -- )  AWAKEN ;
                INCLUDE watch.fth
                REQUIRE units/extras.fth  [DEFINED] HALFWAY . EXTRA . CR

                """),
            ("app/helper.fth", """
                : LOAD-PACKAGE ( -- )  S" gauges" REQUIRED ;
                : LOAD-EXTRAS ( -- )  S" gauges/extras.fth" REQUIRED ;
                : WAKE ( a-addr -- )  AWAKEN ;
                INCLUDE watch.fth
                REQUIRE gauges/extras.fth  [DEFINED] HALFWAY . EXTRA . CR

                """),
            ("app/cancelled.fth", """
                : LOAD-PACKAGE ( -- )  S" units" REQUIRED ;
                : LOAD-EXTRAS ( -- )  S" units/extras.fth" REQUIRED ;
                : WAKE ( a-addr -- )  KILL ;
                INCLUDE watch.fth
                REQUIRE units/extras.fth  [DEFINED] HALFWAY . EXTRA . CR

                """),
            ("app/sideways.fth", """
                INCLUDE settle.fth
                TASK NORTHERN  NORTHERN CONSTRUCT
                TASK SOUTHERN  SOUTHERN CONSTRUCT
                VARIABLE NORTH-CODE  VARIABLE SOUTH-CODE
                : LOAD-NORTH ( -- )  S" north" REQUIRED ;
                : LOAD-SOUTH ( -- )  S" south" REQUIRED ;
                : RUN-NORTH ( -- )  ['] LOAD-NORTH CATCH NORTH-CODE ! ;
                : RUN-SOUTH ( -- )  ['] LOAD-SOUTH CATCH SOUTH-CODE ! ;
                : JOIN-BOTH ( -- )  NORTHERN JOIN  SOUTHERN JOIN ;
                ' RUN-NORTH NORTHERN START-TASK  NORTHERN SETTLE
                ' RUN-SOUTH SOUTHERN START-TASK  SOUTHERN SETTLE
                .( both started) CR
                NORTHERN AWAKEN  SOUTHERN AWAKEN  10000 ' JOIN-BOTH TIMEOUT-EXECUTE
                NORTH-CODE @ . SOUTH-CODE @ . CR
                REQUIRE north  REQUIRE south  NORTH SOUTH + . CR

                """),
        ], cancellation);

        Assert.Equal((0, "-1 \n0 \n-100 0 0 -1 \n0 8 \n", ""), await Run(workspace, "app", "failing.fth"));
        Assert.Equal((0, "-1 \n0 \n-100 0 0 -1 \n0 8 \n", ""), await Run(workspace, "app", "helper.fth"));
        Assert.Equal((0, "-1 \n0 \n-299 0 0 -1 \n0 8 \n", ""), await Run(workspace, "app", "cancelled.fth"));
        Assert.Equal((0, "north starts\nsouth starts\nboth started\n0 0 \n3 \n", ""), await Run(workspace, "app", "sideways.fth"));

        await File.WriteAllTextAsync(Path.Combine(workspace, "app", "ready.flag"), "", cancellation);

        Assert.Equal((0, "-1 \n0 \n0 0 -1 -1 \n-1 8 \n", ""), await Run(workspace, "app", "failing.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesThatNeedEachOther() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesThatNeedEachOther)));

        await Install(workspace, [
            ("app/packages/clock/project.fth", "DEPENDS calendar ../calendar v1.0.0\n"),
            ("app/packages/clock/clock.fth", "REQUIRE calendar\n: TICKS ( -- n )  60 ;\nS\" ready.flag\" FILE-STATUS NIP [IF]  -100 THROW  [THEN]\n"),
            ("app/packages/clock/zones.fth", ": ZONES ( -- n )  24 ;\n"),
            ("app/packages/calendar/project.fth", "DEPENDS clock ../clock v1.0.0\n"),
            ("app/packages/calendar/calendar.fth", "REQUIRE clock/zones.fth\n: DAYS ( -- n )  7 ;\n"),
            ("app/packages/left/project.fth", "DEPENDS right ../right v1.0.0\n"),
            ("app/packages/left/left.fth", """
                S" left.flag" FILE-STATUS NIP 0= [IF]  STOP  [THEN]
                REQUIRE right
                : LEFT ( -- n )  MORE RIGHT + ;
                S" left-fails.flag" FILE-STATUS NIP 0= [IF]  -100 THROW  [THEN]

                """),
            ("app/packages/left/more.fth", ": MORE ( -- n )  3 ;\n"),
            ("app/packages/right/project.fth", "DEPENDS left ../left v1.0.0\n"),
            ("app/packages/right/right.fth", "S\" right.flag\" FILE-STATUS NIP 0= [IF]  STOP  [THEN]\nREQUIRE left/more.fth\n: RIGHT ( -- n )  MORE 1+ ;\n"),
            ("app/packages/ping/project.fth", "DEPENDS pong ../pong v1.0.0\n"),
            ("app/packages/ping/ping.fth", "STOP\nREQUIRE pong\n: PING ( -- n )  1 ;\n"),
            ("app/packages/pong/project.fth", "DEPENDS ping ../ping v1.0.0\n"),
            ("app/packages/pong/pong.fth", "REQUIRE ping\n: PONG ( -- n )  PING 1+ ;\n"),
            ("app/one.fth", """
                : LOAD-CLOCK ( -- )  S" clock" REQUIRED ;
                ' LOAD-CLOCK CATCH . [DEFINED] TICKS . CR
                REQUIRE clock/zones.fth  ZONES . CR
                S" ready.flag" W/O CREATE-FILE THROW CLOSE-FILE THROW
                REQUIRE clock  TICKS . CR

                """),
            ("app/pair.fth", """
                : SETTLED? ( a-addr -- flag )  TASK-STATE DUP TASK-WAITING =  SWAP TASK-ENDED =  OR ;
                : SETTLE ( a-addr -- )  BEGIN PAUSE DUP SETTLED? UNTIL DROP ;
                : FLAG ( c-addr u -- )  W/O CREATE-FILE THROW CLOSE-FILE THROW ;
                TASK FIRST  FIRST CONSTRUCT
                TASK SECOND  SECOND CONSTRUCT
                VARIABLE FIRST-CODE  VARIABLE SECOND-CODE
                : RUN-FIRST ( -- )  ['] LOAD-FIRST CATCH FIRST-CODE ! ;
                : RUN-SECOND ( -- )  ['] LOAD-SECOND CATCH SECOND-CODE ! ;
                : JOIN-BOTH ( -- )  FIRST JOIN  SECOND JOIN ;
                : WATCH ( -- )  10000 ['] JOIN-BOTH TIMEOUT-EXECUTE  FIRST-CODE @ . SECOND-CODE @ . CR ;

                """),
            ("app/left-first.fth", """
                : LOAD-FIRST ( -- )  S" left" REQUIRED ;
                : LOAD-SECOND ( -- )  S" right" REQUIRED ;
                INCLUDE pair.fth
                S" left.flag" FLAG
                ' RUN-FIRST FIRST START-TASK  FIRST SETTLE
                ' RUN-SECOND SECOND START-TASK  SECOND SETTLE
                S" left.flag" DELETE-FILE THROW
                FIRST AWAKEN  WATCH
                REQUIRE left  REQUIRE right  LEFT . RIGHT . MORE . CR

                """),
            ("app/right-first.fth", """
                : LOAD-FIRST ( -- )  S" left" REQUIRED ;
                : LOAD-SECOND ( -- )  S" right" REQUIRED ;
                INCLUDE pair.fth
                S" right.flag" FLAG
                ' RUN-SECOND SECOND START-TASK  SECOND SETTLE
                ' RUN-FIRST FIRST START-TASK  FIRST SETTLE
                S" right.flag" DELETE-FILE THROW
                SECOND AWAKEN  WATCH
                REQUIRE left  REQUIRE right  LEFT . RIGHT . MORE . CR

                """),
            ("app/left-fails.fth", """
                : LOAD-FIRST ( -- )  S" left" REQUIRED ;
                : LOAD-SECOND ( -- )  S" right" REQUIRED ;
                INCLUDE pair.fth
                S" left.flag" FLAG  S" left-fails.flag" FLAG
                ' RUN-FIRST FIRST START-TASK  FIRST SETTLE
                ' RUN-SECOND SECOND START-TASK  SECOND SETTLE
                S" left.flag" DELETE-FILE THROW
                FIRST AWAKEN  WATCH
                S" left-fails.flag" DELETE-FILE THROW
                REQUIRE right  RIGHT . CR
                REQUIRE left/more.fth  MORE . CR
                REQUIRE left  LEFT . CR

                """),
            ("app/ping-pong.fth", """
                : LOAD-FIRST ( -- )  S" ping" REQUIRED ;
                : LOAD-SECOND ( -- )  S" pong" REQUIRED ;
                INCLUDE pair.fth
                ' RUN-FIRST FIRST START-TASK  FIRST SETTLE
                ' RUN-SECOND SECOND START-TASK  SECOND SETTLE
                FIRST AWAKEN  WATCH
                REQUIRE ping  REQUIRE pong  PING . PONG . CR

                """),
        ], cancellation);

        Assert.Equal((0, "-100 0 \n24 \n60 \n", ""), await Run(workspace, "app", "one.fth"));
        Assert.Equal((0, "0 0 \n7 4 3 \n", ""), await Run(workspace, "app", "left-first.fth"));
        Assert.Equal((0, "0 0 \n7 4 3 \n", ""), await Run(workspace, "app", "right-first.fth"));
        Assert.Equal((0, "-100 0 \n4 \n3 \n7 \n", ""), await Run(workspace, "app", "left-fails.fth"));
        Assert.Equal((0, "0 0 \n1 2 \n", ""), await Run(workspace, "app", "ping-pong.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task TasksInACycleOfLoadsGoAhead() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(TasksInACycleOfLoadsGoAhead)));

        await Install(workspace, [
            ("app/packages/alpha/project.fth", "DEPENDS beta ../beta v1.0.0\n"),
            ("app/packages/alpha/alpha.fth", "S\" alpha.flag\" FILE-STATUS NIP 0= [IF]  STOP  [THEN]\nREQUIRE beta\n: ALPHA ( -- n )  BETA TAIL + ;\n"),
            ("app/packages/alpha/tail.fth", "S\" tail.flag\" FILE-STATUS NIP 0= [IF]  STOP  [THEN]\n: TAIL ( -- n )  1 ;\n"),
            ("app/packages/beta/project.fth", "DEPENDS gamma ../gamma v1.0.0\n"),
            ("app/packages/beta/beta.fth", "S\" beta.flag\" FILE-STATUS NIP 0= [IF]  STOP  [THEN]\nREQUIRE gamma\n: BETA ( -- n )  GAMMA 1+ ;\n"),
            ("app/packages/gamma/project.fth", "DEPENDS alpha ../alpha v1.0.0\n"),
            ("app/packages/gamma/gamma.fth", "REQUIRE alpha/tail.fth\n: GAMMA ( -- n )  TAIL 1+ ;\n"),
            ("app/packages/crew/crew.fth", """
                TASK HELPER  HELPER CONSTRUCT
                : FETCH-PARTS ( -- )  S" crew/parts.fth" REQUIRED ;
                ' FETCH-PARTS HELPER START-TASK  HELPER JOIN
                : CREW ( -- n )  PARTS 1+ ;

                """),
            ("app/packages/crew/parts.fth", ": PARTS ( -- n )  4 ;\n"),
            ("app/packages/solo/solo.fth", """
                TASK INNER  INNER CONSTRUCT
                : LOAD-SOLO ( -- )  S" solo" REQUIRED ;
                ' LOAD-SOLO INNER START-TASK  INNER JOIN
                : SOLO ( -- n )  6 ;

                """),
            ("app/three.fth", """
                : SETTLED? ( a-addr -- flag )  TASK-STATE DUP TASK-WAITING =  SWAP TASK-ENDED =  OR ;
                : SETTLE ( a-addr -- )  BEGIN PAUSE DUP SETTLED? UNTIL DROP ;
                : FLAG ( c-addr u -- )  W/O CREATE-FILE THROW CLOSE-FILE THROW ;
                : UNFLAG ( c-addr u -- )  DELETE-FILE DROP ;
                TASK FIRST  FIRST CONSTRUCT
                TASK SECOND  SECOND CONSTRUCT
                TASK THIRD  THIRD CONSTRUCT
                VARIABLE FIRST-CODE  VARIABLE SECOND-CODE  VARIABLE THIRD-CODE
                : LOAD-ALPHA ( -- )  S" alpha" REQUIRED ;
                : LOAD-BETA ( -- )  S" beta" REQUIRED ;
                : LOAD-GAMMA ( -- )  S" gamma" REQUIRED ;
                : RUN-FIRST ( -- )  ['] LOAD-ALPHA CATCH FIRST-CODE ! ;
                : RUN-SECOND ( -- )  ['] LOAD-BETA CATCH SECOND-CODE ! ;
                : RUN-THIRD ( -- )  ['] LOAD-GAMMA CATCH THIRD-CODE ! ;
                : JOIN-FIRST ( -- )  FIRST JOIN ;
                : JOIN-ALL ( -- )  FIRST JOIN  SECOND JOIN  THIRD JOIN ;
                : WATCH ( -- )  10000 ['] JOIN-ALL TIMEOUT-EXECUTE  FIRST-CODE @ . SECOND-CODE @ . THIRD-CODE @ . CR ;
                : START ( -- )
                    S" alpha.flag" FLAG  S" beta.flag" FLAG
                    ['] RUN-FIRST FIRST START-TASK  FIRST SETTLE
                    ['] RUN-SECOND SECOND START-TASK  SECOND SETTLE
                    ['] RUN-THIRD THIRD START-TASK  THIRD SETTLE
                    SECOND AWAKEN  SECOND SETTLE
                    S" alpha.flag" UNFLAG  S" beta.flag" UNFLAG ;

                """),
            ("app/cycle.fth", """
                INCLUDE three.fth
                START  FIRST AWAKEN  WATCH
                REQUIRE alpha  ALPHA . TAIL . CR

                """),
            ("app/killed.fth", """
                INCLUDE three.fth
                S" tail.flag" FLAG  START  FIRST AWAKEN  FIRST SETTLE  THIRD SETTLE
                SECOND KILL  10000 ' JOIN-FIRST TIMEOUT-EXECUTE  S" tail.flag" UNFLAG  THIRD AWAKEN  WATCH
                REQUIRE alpha/tail.fth  TAIL .  REQUIRE gamma  GAMMA .  REQUIRE beta  BETA .  REQUIRE alpha  ALPHA . CR

                """),
            ("app/crew.fth", "REQUIRE crew  CREW . CR\n"),
            ("app/solo.fth", "REQUIRE solo  SOLO . CR\n"),
        ], cancellation);

        Assert.Equal((0, "0 0 0 \n4 1 \n", ""), await Run(workspace, "app", "cycle.fth"));
        Assert.Equal((0, "-299 -299 -299 \n1 2 3 4 \n", ""), await Run(workspace, "app", "killed.fth"));
        Assert.Equal((0, "5 \n", ""), await Run(workspace, "app", "crew.fth"));
        Assert.Equal((0, "6 \n", ""), await Run(workspace, "app", "solo.fth"));
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesStartWithStacksOfTheirOwn() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesStartWithStacksOfTheirOwn)));

        await Install(workspace, [
            ("app/packages/depth/depth.fth", "FDEPTH CONSTANT INITIAL\n"),
            ("app/packages/leaky/leaky.fth", ": LEAKY-WORD ( -- ) ;\n2E\n"),
            ("app/plain.fth", "FDEPTH CONSTANT PLAIN-SAW\n2E\n"),
            ("app/required.fth", "FDEPTH CONSTANT REQUIRED-SAW\n3E\n"),
            ("app/main.fth", """
                42E REQUIRE depth  INITIAL . FDEPTH . F. CR
                : LOAD-LEAKY ( -- )  S" leaky" REQUIRED ;
                42E ' LOAD-LEAKY CATCH . FDEPTH . F. [DEFINED] LEAKY-WORD . CR
                42E INCLUDE plain.fth  PLAIN-SAW . FDEPTH . F. F. CR
                42E REQUIRE required.fth  REQUIRED-SAW . FDEPTH . F. F. CR
                42E REQUIRE leaky

                """),
        ], cancellation);

        Assert.Equal(
            (
                1,
                "0 1 42. \n-22 1 42. 0 \n1 2 2. 42. \n1 2 3. 42. \n",
                "main.fth:6:5: error: REQUIRE: leaky left 1 item on the floating-point stack, but a package has to leave it empty. [-22]\n"
            ),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesLeaveTheirCallersStacksAlone() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesLeaveTheirCallersStacksAlone)));
        var meddle = """
            : MEDDLE
                DEPTH 2 >= IF  SWAP  THEN
                FDEPTH 2 >= IF  FSWAP  THEN
                BDEPTH 2 >= IF  BSWAP  THEN ;
            MEDDLE

            """;

        await Install(workspace, [
            ("app/packages/meddler/meddler.fth", $"{meddle}: MEDDLED ( -- n )  1 ;\n"),
            ("app/packages/thrower/thrower.fth", $"{meddle}-100 THROW\n"),
            ("app/packages/spiller/spiller.fth", $"{meddle}9 >BIG\n"),
            ("app/packages/inner/inner.fth", meddle),
            ("app/packages/nester/project.fth", "DEPENDS inner ../inner v1.0.0\n"),
            ("app/packages/nester/nester.fth", """
                10 30  10E 40E  10 >BIG 50 >BIG
                REQUIRE inner
                - CONSTANT NESTED-CELLS  F- F>S CONSTANT NESTED-FLOATS  B- BIG> CONSTANT NESTED-BIGS

                """),
            ("app/packages/pauser/pauser.fth", """
                100 300  100E 400E  100 >BIG 500 >BIG
                PAUSE PAUSE
                DEPTH FDEPTH + BDEPTH + CONSTANT PAUSED-DEPTH
                - CONSTANT PAUSED-CELLS  F- F>S CONSTANT PAUSED-FLOATS  B- BIG> CONSTANT PAUSED-BIGS

                """),
            ("app/main.fth", """
                : SENTINELS ( -- n1 n2 ) ( F: -- r1 r2 ) ( B: -- b1 b2 )  1 2  3E 4E  5 >BIG 6 >BIG ;
                : .SENTINELS ( n1 n2 -- ) ( F: r1 r2 -- ) ( B: b1 b2 -- )  DEPTH . FDEPTH . BDEPTH .  B. B.  F. F.  . . ;
                : LOAD-THROWER ( -- )  S" thrower" REQUIRED ;
                : LOAD-SPILLER ( -- )  S" spiller" REQUIRED ;
                TASK OTHER  OTHER CONSTRUCT
                : MEDDLING ( -- )  7 8  7E 8E  7 >BIG 9 >BIG  PAUSE  - . F- F. B- B. ;
                SENTINELS REQUIRE meddler  MEDDLED . .SENTINELS CR
                SENTINELS ' LOAD-THROWER CATCH . .SENTINELS CR
                SENTINELS ' LOAD-SPILLER CATCH . .SENTINELS CR
                SENTINELS REQUIRE nester  NESTED-CELLS . NESTED-FLOATS . NESTED-BIGS . .SENTINELS CR
                ' MEDDLING OTHER START-TASK
                SENTINELS REQUIRE pauser  OTHER JOIN  PAUSED-DEPTH . PAUSED-CELLS . PAUSED-FLOATS . PAUSED-BIGS . .SENTINELS CR

                """),
        ], cancellation);

        Assert.Equal(
            (
                0,
                "1 2 2 2 6 5 4. 3. 2 1 \n-100 2 2 2 6 5 4. 3. 2 1 \n-22 2 2 2 6 5 4. 3. 2 1 \n-20 -30 -40 2 2 2 6 5 4. 3. 2 1 \n-1 -1. -2 6 -200 -300 -400 2 2 2 6 5 4. 3. 2 1 \n",
                ""
            ),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesChangeSettingsOnlyForThemselves() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesChangeSettingsOnlyForThemselves)));

        await Install(workspace, [
            ("app/packages/counter/counter.fth", ": TALLY ( n -- n )  {: n :}  0  n 0 DO  I +  LOOP ;\n7 >R  4 TALLY CONSTANT COUNTED  R> DROP\n"),
            ("app/packages/hoarder/hoarder.fth", "5 >R\n"),
            ("app/packages/setter/setter.fth", """
                BASE @ CONSTANT SETTER-BASE  PRECISION CONSTANT SETTER-PRECISION
                HEX  3 SET-PRECISION
                C-LIBRARY setter-lib
                : LAST-SET ( -- n )  10 ;

                """),
            ("app/packages/unclosed/unclosed.fth", ": HALF ( n -- n )  2/\n"),
            ("app/packages/depth/depth.fth", "FDEPTH CONSTANT INITIAL\n"),
            ("app/main.fth", """
                : LOOPED ( n -- )
                    {: start :}
                    3 0 DO
                        I 1 = IF  start 10 * >R  S" counter" REQUIRED  R> .  THEN
                        I start + .
                    LOOP
                    start . ;
                5 LOOPED COUNTED . CR
                : LOAD-HOARDER ( -- n )  9 >R  S" hoarder" REQUIRED  R> ;
                ' LOAD-HOARDER CATCH . DEPTH . CR
                2 BASE !  111 SET-PRECISION
                : MINE ( -- n )  1 ;
                REQUIRE setter
                IMMEDIATE
                BASE @ DECIMAL . PRECISION . SETTER-BASE . SETTER-PRECISION . LAST-SET . CR
                : USES ( -- )  MINE ;
                .S DROP ' END-C-LIBRARY CATCH . CR
                : LOAD-UNCLOSED ( -- )  S" unclosed" REQUIRED ;
                ' LOAD-UNCLOSED CATCH . 1 2 + . CR
                : COMPILING-LOAD ( -- )  S" depth" REQUIRED ; IMMEDIATE
                : LOADS-WHILE-COMPILING ( -- n )  COMPILING-LOAD 2 ;
                LOADS-WHILE-COMPILING . INITIAL . CR
                REQUIRE unclosed

                """),
        ], cancellation);

        Assert.Equal(
            (
                1,
                "5 50 6 7 5 6 \n-22 0 \n2 7 10 15 16 \n<1> 1 -22 \n-22 3 \n2 0 \n",
                "packages/unclosed/unclosed.fth:1:1: error: Unclosed definition of HALF. [-22]\n  included from main.fth:23:1\n"
            ),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesHaveReturnStacksOfTheirOwn() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesHaveReturnStacksOfTheirOwn)));

        await Install(workspace, [
            ("app/packages/muck/muck.fth", "R> DROP  77 >R\n"),
            ("app/packages/peek/peek.fth", "R@ CONSTANT CALLER\n"),
            ("app/packages/keeper/keeper.fth", ": TWICE ( n -- n )  >R R@ R> + ;\n3 >R  R@ TWICE CONSTANT KEPT  R> DROP\n"),
            ("app/packages/leaver/leaver.fth", ": LEAVER-WORD ( -- ) ;\n5 >R\n"),
            ("app/packages/inner/inner.fth", "' R@ CATCH CONSTANT INNER-SAW  8 >R  R> CONSTANT INNER-KEPT\n"),
            ("app/packages/outer/project.fth", "DEPENDS inner ../inner v1.0.0\n"),
            ("app/packages/outer/outer.fth", "1 >R  2 >R  REQUIRE inner  R> R> - CONSTANT OUTER-KEPT\n: NESTED ( -- n1 n2 )  INNER-SAW INNER-KEPT ;\n"),
            ("app/swap.fth", ": TEST-SWAP ( -- n )  42 >R  S\" muck\" REQUIRED  R> ;\nTEST-SWAP .\n"),
            ("app/main.fth", """
                : LOAD-MUCK ( -- )  S" muck" REQUIRED ;
                : LOAD-PEEK ( -- )  S" peek" REQUIRED ;
                : LOAD-LEAVER ( -- )  S" leaver" REQUIRED ;
                : GUARDED ( xt -- n1 n2 )  42 >R  CATCH  R> ;
                ' LOAD-MUCK GUARDED . . CR
                ' LOAD-PEEK GUARDED . . [DEFINED] CALLER . CR
                ' LOAD-LEAVER GUARDED . . [DEFINED] LEAVER-WORD . CR
                : LOAD-KEEPER ( -- n )  42 >R  S" keeper" REQUIRED  R> ;
                LOAD-KEEPER . KEPT . CR
                : LOAD-OUTER ( -- n )  42 >R  S" outer" REQUIRED  R> ;
                LOAD-OUTER . OUTER-KEPT . NESTED . . CR
                REQUIRE leaver

                """),
        ], cancellation);

        Assert.Equal(
            (1, "", "packages/muck/muck.fth:1:1: error: R>: Requires 1 value on the return stack. [-6]\n  included from swap.fth:2:1\n"),
            await Run(workspace, "app", "swap.fth")
        );
        Assert.Equal(
            (
                1,
                "42 -6 \n42 -6 0 \n42 -22 0 \n42 6 \n42 1 8 -6 \n",
                "main.fth:12:1: error: REQUIRE: leaver left 1 item on the return stack, but a package has to leave it as it found it. [-22]\n"
            ),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task PackagesStayOutOfTheirCallersLoops() {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.SkipUnless(OperatingSystem.IsLinux(), "Moves the user's packages folder with XDG_DATA_HOME.");

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(PackagesStayOutOfTheirCallersLoops)));

        await Install(workspace, [
            ("app/packages/looker/looker.fth", ": LOOK ( -- n )  1 0 DO  UNLOOP I EXIT  LOOP 0 ;\nLOOK CONSTANT LOOKED\n"),
            ("app/packages/bumper/bumper.fth", ": BUMP ( -- )  1 0 DO  UNLOOP UNLOOP  99 98 DO  EXIT  LOOP  LOOP ;\nBUMP\n"),
            ("app/packages/spinner/spinner.fth", """
                : SPIN ( n1 n2 -- n3 )  {: a b :}  0  3 0 DO  2 0 DO  I J + +  LOOP  LOOP  a b - + ;
                11 >R  30 >R  7 5 SPIN CONSTANT SPUN  R> R> - CONSTANT SPUN-RETURNS

                """),
            ("app/packages/pauser/pauser.fth", """
                100 >R  300 >R
                : COUNTING ( -- n )  0  3 0 DO  I +  PAUSE  LOOP ;
                COUNTING CONSTANT PAUSED-COUNT  R> R> - CONSTANT PAUSED-RETURNS

                """),
            ("app/main.fth", """
                : LOAD-LOOKER ( -- )  S" looker" REQUIRED ;
                : LOAD-BUMPER ( -- )  S" bumper" REQUIRED ;
                : LOAD-SPINNER ( -- )  S" spinner" REQUIRED ;
                : WALK ( n1 n2 xt -- )
                    {: a b xt :}
                    2 0 DO
                        3 0 DO
                            J 1 = I 1 = AND IF
                                10 >R  20 >R  xt CATCH .  R> . R> .  a . b .
                            THEN
                            J 10 * I + .
                        LOOP
                    LOOP CR ;
                5 7 ' LOAD-LOOKER WALK
                5 7 ' LOAD-BUMPER WALK
                5 7 ' LOAD-SPINNER WALK
                SPUN . SPUN-RETURNS . CR
                TASK OTHER  OTHER CONSTRUCT
                : MEDDLING ( -- )  7 >R  8 >R  3 0 DO  I >R  PAUSE  R> DROP  LOOP  R> R> - . ;
                : LOAD-PAUSER ( -- n )  1 >R  5 >R  S" pauser" REQUIRED  R> R> - ;
                ' MEDDLING OTHER START-TASK
                LOAD-PAUSER  OTHER JOIN  . PAUSED-COUNT . PAUSED-RETURNS . CR

                """),
        ], cancellation);

        Assert.Equal(
            (
                0,
                "0 1 2 10 -26 20 10 5 7 11 12 \n0 1 2 10 -26 20 10 5 7 11 12 \n0 1 2 10 0 20 10 5 7 11 12 \n11 19 \n1 4 3 200 \n",
                ""
            ),
            await Run(workspace, "app", "main.fth")
        );
    }

    [Fact(Timeout = 60_000)]
    public async Task TemplateIsReadyToUse() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageTests), nameof(TemplateIsReadyToUse)));
        var empty = Directory.CreateDirectory(Path.Combine(workspace, "empty")).FullName;

        Copy(Template, Path.Combine(workspace, "repos/wind-forth"));

        string[] tests = [.. Directory.GetFiles(Path.Combine(workspace, "repos/wind-forth/tests"), "*.fth").Select(path => $"tests/{Path.GetFileName(path)}").Order(StringComparer.Ordinal)];

        Assert.Equal((0, "5 tests passed.\n", ""), await Run(workspace, "repos/wind-forth", ["--test", .. tests]));
        Assert.Equal((0, "", ""), await Run(workspace, "repos/wind-forth", ["--check", .. tests]));
        Assert.Equal((0, "", ""), await Run(workspace, "repos/wind-forth", "--format", "--check"));
        Assert.Equal((0, "", ""), await Run(workspace, "repos/wind-forth", ["--get", "--check"], path: empty));

        var reference = await Run(workspace, "repos/wind-forth", "--words", "wind", "--markdown");

        Assert.Equal((0, ""), (reference.Status, reference.Errors));
        Assert.StartsWith("# wind\n", reference.Output, StringComparison.Ordinal);
        Assert.Contains("\n## `BEAUFORT ( km/h -- force )`\n", reference.Output, StringComparison.Ordinal);

        await Tag(workspace, "repos/wind-forth", "v1.0.0", [], cancellation);
        await Write(workspace, [
            ("station/project.fth", "DEPENDS gusts ../repos/wind-forth v1.0.0\n"),
            ("station/station.fth", "REQUIRE gusts\n42 BEAUFORT . CR\n"),
        ], cancellation);

        Assert.Equal((0, "Got gusts v1.0.0\n", ""), await Run(workspace, "station", "--get"));
        Assert.Equal((0, "6 \n", ""), await Run(workspace, "station", "station.fth"));
    }

    private static async Task Install(string workspace, (string Name, string Text)[] files, CancellationToken cancellation) {
        List<(string Name, string Text)> written = [];
        Dictionary<string, List<string>> projects = [];

        foreach (var (name, text) in files) {
            var at = name.IndexOf("/packages/", StringComparison.Ordinal);

            if (at < 0) {
                written.Add((name, text));
                continue;
            }

            var project = name[..at];
            var inside = name[(at + "/packages/".Length)..];
            var package = inside[..inside.IndexOf('/')];

            written.Add(($"repos/{project}/{inside}", text));

            if (!projects.TryGetValue(project, out var packages)) {
                projects[project] = packages = [];
            }

            if (!packages.Contains(package)) {
                packages.Add(package);
            }
        }

        await Write(workspace, [.. written], cancellation);

        foreach (var (project, packages) in projects) {
            var folder = Path.Combine(workspace, project);
            var depends = new System.Text.StringBuilder();

            foreach (var package in packages) {
                var repository = Path.Combine(workspace, "repos", project, package);

                await Tag(workspace, Path.GetRelativePath(workspace, repository), "v1.0.0", [], cancellation);
                depends.Append($"DEPENDS {package} {Path.GetRelativePath(folder, repository).Replace('\\', '/')} v1.0.0\n");
            }

            Directory.CreateDirectory(folder);
            await File.AppendAllTextAsync(Path.Combine(folder, "project.fth"), depends.ToString(), cancellation);

            var got = await Run(workspace, project, "--get");

            Assert.True(got.Status == 0, got.Errors);
        }
    }

    private static async Task Tag(string workspace, string repository, string tag, (string Name, string Text)[] files, CancellationToken cancellation) {
        var folder = Path.Combine(workspace, repository);

        if (!Directory.Exists(Path.Combine(folder, ".git"))) {
            Directory.CreateDirectory(folder);
            Git(folder, "init", "-q");
        }

        await Write(folder, files, cancellation);

        Git(folder, "add", "-A");
        Git(folder, "commit", "-q", "--allow-empty", "-m", tag);
        Git(folder, "tag", tag);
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

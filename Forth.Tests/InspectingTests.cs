using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;

namespace Forth.Tests;

public class InspectingTests {
    private const string Ran = "ran.txt";

    private const string Marks = """
        : MARK-RAN ( -- )  S" ran.txt" W/O CREATE-FILE THROW CLOSE-FILE THROW ;

        """;

    private static readonly (string Name, string Text)[] Hazards = [
        ("synonym.fth", Marks + """
            SYNONYM CONSTANT MARK-RAN
            5 CONSTANT FIVE
            """),
        ("built-in-names.fth", Marks + """
            : VARIABLE ( "name" -- )  MARK-RAN ;
            VARIABLE TALLY
            : DUP ( x -- x x )  MARK-RAN ;
            1 DUP
            """),
        ("does.fth", Marks + """
            : SENSOR ( "name" -- )  CREATE  DOES> ( addr -- )  DROP MARK-RAN ;
            SENSOR PROBE
            PROBE
            """),
        ("immediate.fth", Marks + """
            : NOW ( -- )  MARK-RAN ; IMMEDIATE
            : LATER ( -- )  NOW ;
            1 : SKIPPED ( -- )  0 [IF] NOW [THEN] ;
            : INSIDE ( -- )  [ MARK-RAN ] ;
            """),
        ("deferred.fth", Marks + """
            DEFER ACTION
            ' MARK-RAN IS ACTION
            ACTION
            :NONAME ( -- )  MARK-RAN ; CONSTANT RUNNER
            RUNNER EXECUTE
            """),
        ("evaluated.fth", Marks + """
            S" MARK-RAN" EVALUATE
            """),
    ];

    [Fact(Timeout = 30_000)]
    public async Task CheckingNeverCallsC() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(CheckingNeverCallsC));

        await Write(workspace, "probe.fth", """
            C-LIBRARY probe
            C-FUNCTION CONSTANT exit n -- void
            END-C-LIBRARY
            42 CONSTANT

            """,
            cancellation
        );

        Assert.Equal((0, "probe.fth:2:1: warning: CONSTANT replaces a built-in word. [redefined]\n"), await Check(workspace, "probe.fth", cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task CDeclarationsKeepTheirSignatures() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(CDeclarationsKeepTheirSignatures));

        await Write(workspace, "gauges.fth", """
            C-LIBRARY gauges
            S" no-such-gauges-library" ADD-LIB
            C-FUNCTION GAUGE-READ gauge_read n -- r
            C-FUNCTION GAUGE-COUNT gauge_count -- n
            C-VALUE GAUGE-LEVEL gauge_level -- n
            END-C-LIBRARY
            : READING ( -- r )  3 GAUGE-READ ;
            : TOTAL ( -- n )  GAUGE-COUNT GAUGE-COUNT ;
            : LEVEL ( -- n )  GAUGE-LEVEL ;

            """,
            cancellation
        );

        Assert.Equal((0, "gauges.fth:8:1: warning: TOTAL says ( -- n ) but leaves 2 items. [stack-comment]\n"), await Check(workspace, "gauges.fth", cancellation));

        await using var server = await LanguageClient.Start(workspace, cancellation);

        await server.Open("gauges.fth");

        Assert.StartsWith("```forth\nc-function GAUGE-READ ( n -- ) ( F: -- r )\n```\n", Hover(await server.Ask("textDocument/hover", "gauges.fth", 2, 12)));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task NamesAndSourceTextGainNothing() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(NamesAndSourceTextGainNothing));

        foreach (var (name, text) in Hazards) {
            await Write(workspace, name, text, cancellation);

            var (status, _) = await Check(workspace, name, cancellation);

            Assert.InRange(status, 0, 1);
            Assert.False(File.Exists(Path.Combine(workspace, Ran)), name);
        }

        Assert.Equal(0, (await Run(workspace, ["does.fth"], cancellation)).Status);
        Assert.True(File.Exists(Path.Combine(workspace, Ran)));
    }

    [Fact(Timeout = 30_000)]
    public async Task EffectsStayUndone() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(EffectsStayUndone));
        using var listener = new TcpListener(IPAddress.Loopback, 0);

        listener.Start();

        await Write(workspace, "app/project.fth", """
            DEPENDS greet ../repos/greet v1.0.0

            """,
            cancellation
        );
        await Write(workspace, "app/main.fth", $$"""
            ALSO PROJECT DEFINITIONS
            : DEPENDS ( "name" "source" "version" -- )  S" ran.txt" W/O CREATE-FILE THROW CLOSE-FILE THROW ;
            PREVIOUS DEFINITIONS
            S" ran.txt" W/O CREATE-FILE THROW CLOSE-FILE THROW
            S" echo ran > ran.txt" SYSTEM
            ALSO NET
            S" localhost" {{((IPEndPoint)listener.LocalEndpoint).Port}} OPEN-SOCKET CONSTANT CALLER
            PREVIOUS
            REQUIRE greet

            """,
            cancellation
        );

        Assert.Equal(
            (1, "main.fth:2:1: warning: DEPENDS replaces a built-in word. [redefined]\nmain.fth:9:1: error: REQUIRE: project.fth asks for greet v1.0.0 from ../repos/greet, but project.lock doesn't have it, so run ians-forth --get. [-38]\n"),
            await Check(Path.Combine(workspace, "app"), "main.fth", cancellation)
        );
        Assert.False(File.Exists(Path.Combine(workspace, "app", Ran)));
        Assert.False(Directory.Exists(Path.Combine(workspace, "app/packages")));
        Assert.False(listener.Pending());
    }

    [Fact(Timeout = 30_000)]
    public async Task ThePortabilityReportNeverRunsTheProgram() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(ThePortabilityReportNeverRunsTheProgram));
        using var listener = new TcpListener(IPAddress.Loopback, 0);

        listener.Start();

        await Write(workspace, "top.fth", Marks + $$"""
            MARK-RAN
            S" echo ran > ran.txt" SYSTEM
            ALSO NET
            S" localhost" {{((IPEndPoint)listener.LocalEndpoint).Port}} OPEN-SOCKET CONSTANT CALLER
            PREVIOUS

            """,
            cancellation
        );

        foreach (var (name, text) in Hazards) {
            await Write(workspace, name, text, cancellation);
        }

        foreach (var name in Hazards.Select(hazard => hazard.Name).Append("top.fth")) {
            Assert.Equal((0, ""), await Run(workspace, ["--portability", name], cancellation));
            Assert.False(File.Exists(Path.Combine(workspace, Ran)), name);
        }

        Assert.Equal((0, ""), await Run(workspace, ["--portability", .. Hazards.Select(hazard => hazard.Name), "top.fth"], cancellation));
        Assert.False(File.Exists(Path.Combine(workspace, Ran)));
        Assert.False(listener.Pending());

        Assert.Equal(0, (await Run(workspace, ["evaluated.fth"], cancellation)).Status);
        Assert.True(File.Exists(Path.Combine(workspace, Ran)));
    }

    [Fact(Timeout = 30_000)]
    public async Task IncludesStayInTheProject() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(IncludesStayInTheProject));

        await Write(workspace, "app/project.fth", "", cancellation);
        await Write(workspace, "app/main.fth", """
            INCLUDE ../shared/units.fth
            INCLUDE helpers/inside.fth
            KILOMETRES INSIDE + DROP

            """,
            cancellation
        );
        await Write(workspace, "app/helpers/inside.fth", """
            : INSIDE ( -- n )  1 ;

            """,
            cancellation
        );
        await Write(workspace, "shared/units.fth", """
            : KILOMETRES ( -- n )  1000 ;
            NEVER-READ

            """,
            cancellation
        );

        Assert.Equal(
            (0, "main.fth:1:1: warning: INCLUDE: Not read, since ../shared/units.fth is outside the project's folder. [outside-folder]\nmain.fth:3:1: note: KILOMETRES: Unable to recognize word. [-13]\n"),
            await Check(Path.Combine(workspace, "app"), "main.fth", cancellation)
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task LinksOutOfTheProjectAreNotFollowed() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Making a symbolic link needs more rights on Windows.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(LinksOutOfTheProjectAreNotFollowed));

        await Write(workspace, "app/project.fth", "", cancellation);
        await Write(workspace, "app/main.fth", """
            INCLUDE linked.fth
            INCLUDE inside/units.fth

            """,
            cancellation
        );
        await Write(workspace, "shared/units.fth", """
            NEVER-READ

            """,
            cancellation
        );
        File.CreateSymbolicLink(Path.Combine(workspace, "app/linked.fth"), "../shared/units.fth");
        Directory.CreateSymbolicLink(Path.Combine(workspace, "app/inside"), "../shared");

        Assert.Equal(
            (0, "main.fth:1:1: warning: INCLUDE: Not read, since linked.fth is outside the project's folder. [outside-folder]\nmain.fth:2:1: warning: INCLUDE: Not read, since inside/units.fth is outside the project's folder. [outside-folder]\n"),
            await Check(Path.Combine(workspace, "app"), "main.fth", cancellation)
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task CyclesAndChainsOfIncludesEnd() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(CyclesAndChainsOfIncludesEnd));

        await Write(workspace, "a.fth", """
            INCLUDE b.fth
            : ALPHA ( -- )  ;

            """,
            cancellation
        );
        await Write(workspace, "b.fth", """
            INCLUDE a.fth
            : BETA ( -- )  ;

            """,
            cancellation
        );

        for (var i = 0; i < 70; i++) {
            await Write(workspace, $"chain{i}.fth", $"INCLUDE chain{i + 1}.fth\n", cancellation);
        }

        Assert.Equal((0, ""), await Check(workspace, "a.fth", cancellation));
        Assert.Equal((0, "chain64.fth:1:1: warning: INCLUDE: Not read, since files include each other more than 64 deep. [too-deep]\n"), await Check(workspace, "chain0.fth", cancellation));
    }

    [Fact(Timeout = 60_000)]
    public async Task LongChecksStop() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(LongChecksStop));

        await Write(workspace, "deep.fth", $": DEEP ( -- )  {string.Concat(Enumerable.Repeat("[: ", 100_000))}{string.Concat(Enumerable.Repeat(";] DROP ", 100_000))};\n", cancellation);
        await Write(workspace, "long.fth", string.Concat(Enumerable.Repeat("1 DROP\n", 600_000)), cancellation);

        Assert.Equal((0, "deep.fth:1:1: note: Not checked from here on, since checking the program took too long. [stopped]\n"), await Check(workspace, "deep.fth", cancellation));

        var (status, errors) = await Check(workspace, "long.fth", cancellation);

        Assert.Equal(0, status);
        Assert.Matches(@"^long\.fth:\d+:1: note: Not checked from here on, since checking the program took too long\. \[stopped\]\n$", errors);

        await Write(workspace, "main.fth", "INCLUDE long.fth\n", cancellation);

        Assert.Matches(@"^main\.fth:1:1: note: Not checked from here on, since checking the program took too long\. \[stopped\]\nlong\.fth:\d+:1: note: Not checked from here on, since checking the program took too long\. \[stopped\]\n$", (await Check(workspace, "main.fth", cancellation)).Errors);
    }

    [Fact(Timeout = 60_000)]
    public async Task ChecksSayWhetherTheyReadAllTheSource() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(ChecksSayWhetherTheyReadAllTheSource));
        var app = Path.Combine(workspace, "app");

        await Write(workspace, "app/project.fth", """
            DEPENDS greet ../repos/greet v1.0.0

            """
        , cancellation);
        await Write(workspace, "app/clean.fth", """
            : DOUBLE ( n -- n )  2 * ;

            """
        , cancellation);
        await Write(workspace, "app/made.fth", """
            S" : MADE ( -- n )  5 ;" EVALUATE
            MADE DROP

            """
        , cancellation);
        await Write(workspace, "app/deep.fth", $": DEEP ( -- )  {string.Concat(Enumerable.Repeat("[: ", 2_000))}{string.Concat(Enumerable.Repeat(";] DROP ", 2_000))};\n", cancellation);
        await Write(workspace, "app/outside.fth", """
            INCLUDE ../shared/units.fth
            KILOMETRES DROP

            """
        , cancellation);
        await Write(workspace, "shared/units.fth", """
            : KILOMETRES ( -- n )  1000 ;

            """
        , cancellation);

        for (var i = 0; i < 70; i++) {
            await Write(workspace, $"app/chain/chain{i}.fth", $"INCLUDE chain{i + 1}.fth\n", cancellation);
        }

        await Write(workspace, "app/missing.fth", """
            INCLUDE calibration.fth

            """
        , cancellation);
        await Write(workspace, "app/unfetched.fth", """
            REQUIRE greet

            """
        , cancellation);

        using (var big = File.Create(Path.Combine(app, "big.fth"))) {
            big.SetLength(64 * 1024 * 1024 + 1);
        }

        await Completes(app, ["clean.fth"], true, 0, 0, cancellation);
        await Completes(app, ["made.fth", "clean.fth"], true, 0, 0, cancellation);
        await Completes(app, ["deep.fth"], false, 0, 1, cancellation);
        await Completes(app, ["outside.fth"], false, 0, 1, cancellation);
        await Completes(app, ["chain/chain0.fth"], false, 0, 1, cancellation);
        await Completes(app, ["missing.fth"], false, 1, 1, cancellation);
        await Completes(app, ["unfetched.fth"], false, 1, 1, cancellation);
        await Completes(app, ["clean.fth", "nowhere.fth"], false, 1, 1, cancellation);
        await Completes(app, ["big.fth"], false, 1, 1, cancellation);
    }

    [Fact(Timeout = 30_000)]
    public async Task MetaprogrammingIsLeftUnknown() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(MetaprogrammingIsLeftUnknown));

        await Write(workspace, "sizes.fth", """
            : SIZE ( -- n )  10 ;
            SIZE 2 * CONSTANT DOUBLED
            3 4 + CONSTANT SEVEN
            S" : MADE ( -- n )  5 ;" EVALUATE
            MADE DROP
            BEGIN-STRUCTURE POINT  FIELD: P.X  FIELD: P.Y  END-STRUCTURE
            POINT CONSTANT POINT-SIZE
            BEGIN-STRUCTURE ROW  SIZE +FIELD R.DATA  END-STRUCTURE
            ROW CONSTANT ROW-SIZE

            """,
            cancellation
        );

        Assert.Equal((0, "sizes.fth:5:1: note: MADE: Unable to recognize word. [-13]\n"), await Check(workspace, "sizes.fth", cancellation));

        await using var server = await LanguageClient.Start(workspace, cancellation);

        await server.Open("sizes.fth");

        Assert.StartsWith("```forth\n7 constant SEVEN\n```\n", Hover(await server.Ask("textDocument/hover", "sizes.fth", 2, 19)));
        Assert.StartsWith("```forth\nconstant DOUBLED\n```\n\nIts value isn't known without running the program.\n", Hover(await server.Ask("textDocument/hover", "sizes.fth", 1, 20)));
        Assert.StartsWith("```forth\n2 constant POINT-SIZE\n```\n", Hover(await server.Ask("textDocument/hover", "sizes.fth", 6, 16)));
        Assert.StartsWith("```forth\nconstant ROW-SIZE\n```\n\nIts value isn't known without running the program.\n", Hover(await server.Ask("textDocument/hover", "sizes.fth", 8, 14)));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task LaterCodeLeavesAnErrorDefinite() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(LaterCodeLeavesAnErrorDefinite));

        await Write(workspace, "typo.fth", """
            : TOTAL ( n n -- n )  AD-D ;

            """,
            cancellation
        );
        await Reports(workspace, ["typo.fth"], 1, ["typo.fth:1:23: error: AD-D: Unable to recognize word. [-13]"], cancellation);

        await Write(workspace, "typo.fth", """
            : TOTAL ( n n -- n )  AD-D ;
            S" 2 3 +" EVALUATE .

            """,
            cancellation
        );
        await Reports(workspace, ["typo.fth"], 1, ["typo.fth:1:23: error: AD-D: Unable to recognize word. [-13]"], cancellation);
    }

    [Fact(Timeout = 30_000)]
    public async Task WordsThatBuildControlStructuresNeedADefinition() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(WordsThatBuildControlStructuresNeedADefinition));

        await Write(workspace, "outside.fth", """
            0 CS-PICK
            0 CS-ROLL
            CS-DROP
            S" x" (LOCAL)

            """,
            cancellation
        );
        await Write(workspace, "inside.fth", """
            : ?AGAIN ( flag -- )  0 CS-PICK POSTPONE UNTIL ; IMMEDIATE
            : OTHERWISE ( -- )  POSTPONE AHEAD 1 CS-ROLL POSTPONE THEN ; IMMEDIATE
            : END-REPEAT ( -- )  CS-DROP ; IMMEDIATE
            : LOCAL ( "name" -- )  PARSE-NAME (LOCAL) 0 0 (LOCAL) ; IMMEDIATE
            : ONCE ( flag -- )  IF [ 0 CS-PICK ] THEN [ CS-DROP ] ;

            """,
            cancellation
        );

        await Reports(
            workspace,
            ["outside.fth"],
            1,
            [
                "outside.fth:1:3: error: CS-PICK: Only valid inside a definition. [-14]",
                "outside.fth:2:3: error: CS-ROLL: Only valid inside a definition. [-14]",
                "outside.fth:3:1: error: CS-DROP: Only valid inside a definition. [-14]",
                "outside.fth:4:7: error: (LOCAL): Only valid inside a definition. [-14]",
            ],
            cancellation
        );
        await Reports(workspace, ["inside.fth"], 0, [], cancellation);
    }

    [Fact(Timeout = 30_000)]
    public async Task WordsAfterDynamicCodeAreNotes() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(WordsAfterDynamicCodeAreNotes));

        await Write(workspace, "made.fth", """
            S" : MADE ( -- n )  5 ;" EVALUATE
            MADE DROP

            """,
            cancellation
        );
        await Write(workspace, "mixed.fth", """
            : TOTAL ( n n -- n )  AD-D ;
            EXIT
            S" : MADE ( -- n )  5 ;" EVALUATE
            MADE DROP
            EXIT

            """,
            cancellation
        );

        await Reports(workspace, ["made.fth"], 0, ["made.fth:2:1: note: MADE: Unable to recognize word. [-13]"], cancellation);
        await Reports(
            workspace,
            ["mixed.fth"],
            1,
            [
                "mixed.fth:1:23: error: AD-D: Unable to recognize word. [-13]",
                "mixed.fth:2:1: error: EXIT: Only valid inside a definition. [-14]",
                "mixed.fth:4:1: note: MADE: Unable to recognize word. [-13]",
                "mixed.fth:5:1: note: EXIT: Only valid inside a definition. [-14]",
            ],
            cancellation
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task CodeThatRunsLaterCounts() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(CodeThatRunsLaterCounts));

        await Write(workspace, "ticked.fth", """
            : TRIED ( addr u -- )  ['] EVALUATE CATCH THROW ;
            : MAKE ( -- )  S" : MADE ( -- n )  5 ;" TRIED ;
            : TOTAL ( n n -- n )  AD-D ;
            ' MAKE CONSTANT MAKER
            MAKER EXECUTE
            MADE DROP

            """,
            cancellation
        );
        await Write(workspace, "deferred.fth", """
            DEFER ACTION
            : MAKE ( -- )  S" : MADE ( -- n )  5 ;" EVALUATE ;
            ' MAKE IS ACTION
            ACTION
            MADE DROP

            """,
            cancellation
        );
        await Write(workspace, "nameless.fth", """
            :NONAME ( -- )  S" : MADE ( -- n )  5 ;" EVALUATE ; EXECUTE
            MADE DROP

            """,
            cancellation
        );
        await Write(workspace, "blocks.fth", """
            : TOTAL ( n n -- n )  AD-D ;
            1 LOAD
            LOADED DROP

            """,
            cancellation
        );
        await Write(workspace, "parsed.fth", """
            : TOTAL ( n n -- n )  AD-D ;
            CHAR | PARSE rain| 2DROP

            """,
            cancellation
        );

        await Reports(
            workspace,
            ["ticked.fth"],
            1,
            [
                "ticked.fth:3:23: error: AD-D: Unable to recognize word. [-13]",
                "ticked.fth:6:1: note: MADE: Unable to recognize word. [-13]",
            ],
            cancellation
        );
        await Reports(workspace, ["deferred.fth"], 0, ["deferred.fth:5:1: note: MADE: Unable to recognize word. [-13]"], cancellation);
        await Reports(workspace, ["nameless.fth"], 0, ["nameless.fth:2:1: note: MADE: Unable to recognize word. [-13]"], cancellation);
        await Reports(
            workspace,
            ["blocks.fth"],
            1,
            [
                "blocks.fth:1:23: error: AD-D: Unable to recognize word. [-13]",
                "blocks.fth:3:1: note: LOADED: Unable to recognize word. [-13]",
            ],
            cancellation
        );
        await Reports(
            workspace,
            ["parsed.fth"],
            1,
            [
                "parsed.fth:1:23: error: AD-D: Unable to recognize word. [-13]",
                "parsed.fth:2:14: note: rain|: Unable to recognize word. [-13]",
            ],
            cancellation
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task IncludedFilesAreCheckedInOrder() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(IncludedFilesAreCheckedInOrder));

        await Write(workspace, "main.fth", """
            INCLUDE parts/sums.fth
            : AVERAGE ( n n -- n )  TOTL 2 / ;
            MADE DROP

            """,
            cancellation
        );
        await Write(workspace, "parts/sums.fth", """
            : TOTAL ( n n -- n )  AD-D ;
            INCLUDE maker.fth
            : DOUBLE ( n -- n )  DUP MADE + ;

            """,
            cancellation
        );
        await Write(workspace, "parts/maker.fth", """
            : SQUARE ( n -- n )  DUP MULTIPLY ;
            S" : MADE ( -- n )  5 ;" EVALUATE

            """,
            cancellation
        );

        await Reports(
            workspace,
            ["main.fth"],
            1,
            [
                "main.fth:2:25: note: TOTL: Unable to recognize word. [-13]",
                "main.fth:3:1: note: MADE: Unable to recognize word. [-13]",
                "parts/sums.fth:1:23: error: AD-D: Unable to recognize word. [-13]",
                "parts/sums.fth:3:26: note: MADE: Unable to recognize word. [-13]",
                "parts/maker.fth:1:26: error: MULTIPLY: Unable to recognize word. [-13]",
            ],
            cancellation
        );
        await Reports(
            workspace,
            ["parts/sums.fth"],
            1,
            [
                "parts/sums.fth:1:23: error: AD-D: Unable to recognize word. [-13]",
                "parts/sums.fth:3:26: note: MADE: Unable to recognize word. [-13]",
                "parts/maker.fth:1:26: error: MULTIPLY: Unable to recognize word. [-13]",
            ],
            cancellation
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task UnrelatedFilesLeaveAnErrorDefinite() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(UnrelatedFilesLeaveAnErrorDefinite));

        await Write(workspace, "typo.fth", """
            : TOTAL ( n n -- n )  AD-D ;

            """,
            cancellation
        );
        await Write(workspace, "made.fth", """
            S" : MADE ( -- n )  5 ;" EVALUATE
            MADE DROP

            """,
            cancellation
        );
        await Write(workspace, "app.fth", """
            INCLUDE typo.fth
            S" 2 3 +" EVALUATE .

            """,
            cancellation
        );

        await Reports(
            workspace,
            ["made.fth", "typo.fth"],
            1,
            [
                "made.fth:2:1: note: MADE: Unable to recognize word. [-13]",
                "typo.fth:1:23: error: AD-D: Unable to recognize word. [-13]",
            ],
            cancellation
        );
        await Reports(workspace, ["app.fth"], 1, ["typo.fth:1:23: error: AD-D: Unable to recognize word. [-13]"], cancellation);
    }

    [Fact(Timeout = 30_000)]
    public async Task BranchesAreCheckedInOrder() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(BranchesAreCheckedInOrder));

        await Write(workspace, "first.fth", """
            VARIABLE FAST?
            FAST? @ [IF]
                S" : MADE ( -- n )  5 ;" EVALUATE
                MADE DROP
            [ELSE]
                MADE DROP
            [THEN]
            MADE DROP

            """,
            cancellation
        );
        await Write(workspace, "second.fth", """
            VARIABLE FAST?
            FAST? @ [IF]
                MADE DROP
            [ELSE]
                S" : MADE ( -- n )  5 ;" EVALUATE
            [THEN]
            MADE DROP

            """,
            cancellation
        );
        await Write(workspace, "skipped.fth", """
            0 [IF]
                S" : MADE ( -- n )  5 ;" EVALUATE
            [THEN]
            MADE DROP

            """,
            cancellation
        );
        await Write(workspace, "open.fth", """
            VARIABLE FAST?
            FAST? @ [IF]
                S" : MADE ( -- n )  5 ;" EVALUATE
            [ELSE]

            """,
            cancellation
        );
        await Write(workspace, "after.fth", """
            INCLUDE open.fth
            MADE DROP

            """,
            cancellation
        );

        await Reports(
            workspace,
            ["first.fth"],
            1,
            [
                "first.fth:4:5: note: MADE: Unable to recognize word. [-13]",
                "first.fth:6:5: error: MADE: Unable to recognize word. [-13]",
                "first.fth:8:1: note: MADE: Unable to recognize word. [-13]",
            ],
            cancellation
        );
        await Reports(
            workspace,
            ["second.fth"],
            1,
            [
                "second.fth:3:5: error: MADE: Unable to recognize word. [-13]",
                "second.fth:7:1: note: MADE: Unable to recognize word. [-13]",
            ],
            cancellation
        );
        await Reports(workspace, ["skipped.fth"], 1, ["skipped.fth:4:1: error: MADE: Unable to recognize word. [-13]"], cancellation);
        await Reports(workspace, ["after.fth"], 0, ["after.fth:2:1: note: MADE: Unable to recognize word. [-13]"], cancellation);
    }

    [Fact(Timeout = 30_000)]
    public async Task EveryPlatformsBranchIsChecked() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(EveryPlatformsBranchIsChecked));

        await Write(workspace, "station.fth", """
            S" PLATFORM" ENVIRONMENT? DROP S" win-" STRING-PREFIX? CONSTANT WINDOWS?
            WINDOWS? [IF]
                : LOG-FOLDER ( -- addr u )  S" C:\Weather" 2DUP ;
                : LOG-DRIVE ( -- char )  DRIVE-LETTER DUP ;
            [ELSE]
                : LOG-FOLDER ( -- addr u )  S" /var/log/weather" 2DUP ;
                : LOG-OWNER ( -- n )  OWNER-ID DUP ;
            [THEN]
            S" PLATFORM" ENVIRONMENT? DROP S" osx-" STRING-PREFIX? [IF]
                : LIBC ( -- addr u )  S" libc.dylib" 2DUP ;
            [THEN]
            WINDOWS? [IF]
                : CONSOLE-WIDTH ( -- n )  80 ;
            [THEN]
            [DEFINED] CONSOLE-WIDTH [IF]
                : MARGIN ( -- n )  4 DUP ;
            [THEN]

            """
        , cancellation);

        var unknown = OperatingSystem.IsWindows() ? "station.fth:4:30: error: DRIVE-LETTER: Unable to recognize word. [-13]\n" : "";
        var elsewhere = OperatingSystem.IsWindows() ? "" : "station.fth:7:27: error: OWNER-ID: Unable to recognize word. [-13]\n";

        Assert.Equal(
            (1, $"station.fth:3:5: warning: LOG-FOLDER says ( -- addr u ) but leaves 4 items. [stack-comment]\n{unknown}station.fth:6:5: warning: LOG-FOLDER says ( -- addr u ) but leaves 4 items. [stack-comment]\n{elsewhere}station.fth:10:5: warning: LIBC says ( -- addr u ) but leaves 4 items. [stack-comment]\nstation.fth:16:5: warning: MARGIN says ( -- n ) but leaves 2 items. [stack-comment]\n"),
            await Check(workspace, "station.fth", cancellation)
        );
        Assert.Equal((0, ""), Formatted.WithoutCase(await Run(workspace, ["--format", "--check", "station.fth"], cancellation)));

        await using var server = await LanguageClient.Start(workspace, cancellation);

        await server.Open("station.fth");

        Assert.StartsWith("```forth\nconstant WINDOWS?\n```\n\nIts value depends on the platform that the program runs on.\n", Hover(await server.Ask("textDocument/hover", "station.fth", 1, 2)));
        Assert.StartsWith("```forth\n: LOG-DRIVE ( -- char )\n```\n", Hover(await server.Ask("textDocument/hover", "station.fth", 3, 7)));
        Assert.StartsWith("```forth\n: LOG-OWNER ( -- n )\n```\n", Hover(await server.Ask("textDocument/hover", "station.fth", 6, 7)));
        Assert.Equal(0, await server.Exit());
    }

    [Theory(Timeout = 60_000)]
    [InlineData("Packages/net/net.fth")]
    [InlineData("Packages/sqlite/sqlite.fth")]
    public async Task AFirstPartyPackageIsReadInItsWordList(string file) {
        var cancellation = TestContext.Current.CancellationToken;

        Assert.Equal((0, ""), await Check(Suite.Root, file, cancellation));
        Assert.Equal((0, ""), Formatted.WithoutCase(await Run(Suite.Root, ["--format", "--check", file], cancellation)));
    }

    [Fact(Timeout = 60_000)]
    public async Task TheSerialPackagesBranchesAreAllChecked() {
        var cancellation = TestContext.Current.CancellationToken;
        var file = "Packages/serial/serial.fth";
        var text = await File.ReadAllTextAsync(Path.Combine(Suite.Root, file), cancellation);
        (string After, string Probe)[] probes = [
            ("WINDOWS [IF]\n", "    : WINDOWS-PROBE ( -- )  DUP ;\n"),
            ("        35 CONSTANT EAGAIN\n", "        : MACOS-PROBE ( -- )  DUP ;\n"),
            ("        11 CONSTANT EAGAIN\n", "        : LINUX-PROBE ( -- )  DUP ;\n"),
        ];
        var probed = text.ReplaceLineEndings("\n");

        foreach (var (after, probe) in probes) {
            Assert.Single(probed.Split(after)[1..]);
            probed = probed.Replace(after, after + probe);
        }

        Assert.Equal((0, ""), await Check(Suite.Root, file, cancellation));
        Assert.Equal((0, ""), Formatted.WithoutCase(await Run(Suite.Root, ["--format", "--check", file], cancellation)));

        await using var server = await LanguageClient.Start(Suite.Root, cancellation);
        var diagnostics = await server.Open(file, probed);

        Assert.Equal(
            ["WINDOWS-PROBE says ( -- ) but takes 1 item and leaves 2.", "MACOS-PROBE says ( -- ) but takes 1 item and leaves 2.", "LINUX-PROBE says ( -- ) but takes 1 item and leaves 2."],
            diagnostics.Select(diagnostic => (string)diagnostic!["message"]!)
        );
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task TheServerNeverRunsTheProgram() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(TheServerNeverRunsTheProgram));

        await using var server = await LanguageClient.Start(workspace, cancellation);

        foreach (var (name, text) in Hazards) {
            await Write(workspace, name, text, cancellation);
            await server.Open(name, text);
            await server.Change(name, text + "\n");

            var lines = text.Split('\n');
            var last = lines.Length - 1;

            await server.Ask("textDocument/hover", name, last, 0);
            await server.Ask("textDocument/completion", name, last, lines[last].Length);
            await server.Ask("textDocument/definition", name, last, 0);
            await server.Ask("textDocument/references", name, last, 0, new JsonObject { ["context"] = new JsonObject { ["includeDeclaration"] = true } });
            await server.Ask("textDocument/documentSymbol", name);
            await server.Ask("textDocument/semanticTokens/full", name);
        }

        await Write(workspace, "unopened.fth", Hazards[2].Text, cancellation);
        await server.Ask("textDocument/hover", "unopened.fth", 3, 0);

        Assert.False(File.Exists(Path.Combine(workspace, Ran)));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 60_000)]
    public async Task ChangesAndCancelsStopTheServerChecking() {
        var workspace = Suite.CreateWorkspace(nameof(ChangesAndCancelsStopTheServerChecking));
        var cancellation = TestContext.Current.CancellationToken;
        var huge = string.Concat(Enumerable.Repeat(": STEP ( -- )  1 DROP ;\n", 300_000));

        await Write(workspace, "huge.fth", huge, cancellation);

        await using var server = await LanguageClient.Start(workspace, cancellation);

        await server.Notify("textDocument/didOpen", new JsonObject {
            ["textDocument"] = new JsonObject { ["uri"] = server.Uri("half.fth"), ["languageId"] = "forth", ["version"] = 1, ["text"] = huge },
        });
        await server.Notify("textDocument/didChange", new JsonObject {
            ["textDocument"] = new JsonObject { ["uri"] = server.Uri("half.fth"), ["version"] = 2 },
            ["contentChanges"] = new JsonArray(new JsonObject { ["text"] = ": HALF ( n -- n )  2 / 1 ;\n" }),
        });

        var diagnostics = await server.Diagnostics("half.fth");

        Assert.Equal("HALF says ( n -- n ) but leaves 2 items.", (string)Assert.Single(diagnostics)!["message"]!);

        var asked = await server.Begin("textDocument/hover", new JsonObject {
            ["textDocument"] = new JsonObject { ["uri"] = server.Uri("huge.fth") },
            ["position"] = new JsonObject { ["line"] = 0, ["character"] = 2 },
        });

        await server.Notify("$/cancelRequest", new JsonObject { ["id"] = asked });

        Assert.Equal(-32800, (int)(await server.Answer(asked))["error"]!["code"]!);
        Assert.Equal(0, await server.Exit());
    }

    private static string Hover(JsonNode? hover) =>
        (string)hover!["contents"]!["value"]!;

    private static async Task Write(string folder, string file, string text, CancellationToken cancellation) {
        var path = Path.Combine(folder, file);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, text, cancellation);
    }

    private static Task<(int Status, string Errors)> Check(string folder, string file, CancellationToken cancellation) =>
        Run(folder, ["--check", file], cancellation);

    private static async Task Reports(string folder, string[] files, int status, string[] expected, CancellationToken cancellation) {
        Assert.Equal((status, string.Concat(expected.Select(line => $"{line}\n"))), await Run(folder, ["--check", .. files], cancellation));

        var (code, output, _) = await Launch(folder, ["--json", "--check", .. files], cancellation);

        Assert.Equal(status, code);
        Assert.Equal(
            expected,
            JsonNode.Parse(output)!["diagnostics"]!.AsArray().Select(diagnostic => $"{diagnostic!["file"]}:{diagnostic["line"]}:{diagnostic["column"]}: {diagnostic["severity"]}: {diagnostic["message"]} [{diagnostic["code"]}]")
        );

        await using var server = await LanguageClient.Start(folder, cancellation);

        foreach (var file in files) {
            var diagnostics = await server.Open(file);

            Assert.Equal(
                expected.Where(line => line.StartsWith($"{file}:", StringComparison.Ordinal)).Order(StringComparer.Ordinal),
                diagnostics.Select(diagnostic => {
                    var start = diagnostic!["range"]!["start"]!;
                    var kind = (int)diagnostic["severity"]! switch {
                        1 => "error",
                        2 => "warning",
                        _ => "note",
                    };

                    return $"{file}:{(int)start["line"]! + 1}:{(int)start["character"]! + 1}: {kind}: {diagnostic["message"]} [{diagnostic["code"]}]";
                }).Order(StringComparer.Ordinal)
            );
        }

        Assert.Equal(0, await server.Exit());
    }

    private static async Task Completes(string folder, string[] files, bool complete, int status, int strict, CancellationToken cancellation) {
        static bool Unread(JsonNode? diagnostic) =>
            diagnostic!["code"]?.ToString() is "stopped" or "outside-folder" or "too-deep";

        var (code, output, _) = await Launch(folder, ["--json", "--check", .. files], cancellation);
        var document = JsonNode.Parse(output)!;

        Assert.Equal((status, complete), (code, (bool)document["complete"]!));
        Assert.Equal(["format", "release", "complete", "diagnostics"], document.AsObject().Select(member => member.Key));
        Assert.Equal(!complete && status == 0, document["diagnostics"]!.AsArray().Any(Unread));
        Assert.True(JsonNode.DeepEquals(document, await CheckFiles(folder, files, cancellation)), string.Join(' ', files));

        var (strictCode, strictOutput, _) = await Launch(folder, ["--json", "--check", "--strict", .. files], cancellation);
        var strictDocument = JsonNode.Parse(strictOutput)!;

        Assert.Equal((strict, complete), (strictCode, (bool)strictDocument["complete"]!));
        Assert.True(code == 0 || document["diagnostics"]!.AsArray().Count > 0, string.Join(' ', files));
        Assert.True(strictCode == 0 || strictDocument["diagnostics"]!.AsArray().Count > 0, string.Join(' ', files));
        Assert.Equal(
            document["diagnostics"]!.AsArray().Select(diagnostic => Unread(diagnostic) ? "error" : (string)diagnostic!["severity"]!),
            strictDocument["diagnostics"]!.AsArray().Select(diagnostic => (string)diagnostic!["severity"]!)
        );

        var (textCode, text) = await Run(folder, ["--check", "--strict", .. files], cancellation);

        Assert.Equal(strict, textCode);
        Assert.Equal(
            strictDocument["diagnostics"]!.AsArray().Where(Unread).Select(diagnostic => $"{diagnostic!["file"]}:{diagnostic["line"]}:{diagnostic["column"]}: error: {diagnostic["message"]} [{diagnostic["code"]}]"),
            text.Split('\n').Where(line => line.EndsWith("[stopped]", StringComparison.Ordinal) || line.EndsWith("[outside-folder]", StringComparison.Ordinal) || line.EndsWith("[too-deep]", StringComparison.Ordinal))
        );
    }

    private static async Task<JsonNode?> CheckFiles(string folder, string[] files, CancellationToken cancellation) {
        var call = new JsonObject {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["method"] = "tools/call",
            ["params"] = new JsonObject {
                ["name"] = "check_files",
                ["arguments"] = new JsonObject { ["files"] = new JsonArray([.. files.Select(file => JsonValue.Create(file))]) },
                ["_meta"] = new JsonObject {
                    ["io.modelcontextprotocol/protocolVersion"] = "2026-07-28",
                    ["io.modelcontextprotocol/clientCapabilities"] = new JsonObject(),
                },
            },
        };
        var (status, output, _) = await Launch(folder, ["--mcp"], cancellation, call.ToJsonString());
        var result = JsonNode.Parse(output)!["result"]!;

        Assert.Equal((0, false), (status, (bool)result["isError"]!));

        return result["structuredContent"];
    }

    private static async Task<(int Status, string Errors)> Run(string folder, string[] arguments, CancellationToken cancellation) {
        var (status, _, errors) = await Launch(folder, arguments, cancellation);

        return (status, errors);
    }

    private static async Task<(int Status, string Output, string Errors)> Launch(string folder, string[] arguments, CancellationToken cancellation, string input = "") {
        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), arguments) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var output = forth.StandardOutput.ReadToEndAsync(cancellation);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        if (input.Length > 0) {
            await forth.StandardInput.WriteLineAsync(input.AsMemory(), cancellation);
        }

        forth.StandardInput.Close();
        await forth.WaitForExitAsync(cancellation);

        return (forth.ExitCode, await output, await errors);
    }
}

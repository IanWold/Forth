using System.Diagnostics;

namespace Forth.Tests;

public class WorkingFolderTests {
    private const string Gone = "S\" \" PROGRAM-PATH DELETE-TREE THROW";

    private static readonly string Binary = Path.Combine(AppContext.BaseDirectory, "ians-forth");

    public static TheoryData<string, string[]> Failures => new() {
        {
            """
            : BOOM ( -- n )  1 0 / ;
            S" place" SET-DIR THROW  {gone}
            BOOM
            """,
            ["place/program.fth"]
        },
        {
            """
            S" place" SET-DIR THROW  {gone}
            1 0 /
            """,
            ["place/program.fth"]
        },
        {
            """
            : GONE ( x -- )  DROP  {gone} ;
            : STEP-IN ( -- )  S" place" SET-DIR THROW  0 ['] GONE EXECUTE-LATER DROP ;
            ' STEP-IN SCOPE-EXECUTE
            : BOOM ( -- n )  1 0 / ;
            BOOM
            """,
            ["place/program.fth"]
        },
        {
            """
            : FAIL-LATER ( x -- )  DROP  1 0 / DROP ;
            : WORK ( -- )  S" place" SET-DIR THROW  0 ['] FAIL-LATER EXECUTE-LATER DROP  {gone} ;
            ' WORK SCOPE-EXECUTE
            """,
            ["place/program.fth"]
        },
        {
            """
            : FAIL-LATER ( x -- )  DROP  1 0 / DROP ;
            S" place" SET-DIR THROW  0 ' FAIL-LATER EXECUTE-LATER DROP  {gone}
            """,
            ["place/program.fth"]
        },
        {
            """
            TASK WORKER  WORKER CONSTRUCT
            : BOOM ( -- n )  1 0 / ;
            S" place" SET-DIR THROW  {gone}
            ' BOOM WORKER START-TASK  WORKER JOIN
            """,
            ["place/program.fth"]
        },
        {
            """
            TASK WORKER  WORKER CONSTRUCT
            : BOOM ( -- n )  1 0 / ;
            S" place" SET-DIR THROW  {gone}
            ' BOOM WORKER START-TASK
            """,
            ["place/program.fth"]
        },
        {
            """
            : BOOM ( -- n )  1 0 / ;
            S" place" SET-DIR THROW  {gone}
            """,
            ["place/program.fth", "-e", "BOOM"]
        },
        {
            """
            : BOOM ( -- n )  1 0 / ;
            S" place" SET-DIR THROW  {gone}
            T{ 1 -> 1 }T
            T{ BOOM -> }T
            """,
            ["--test", "place/program.fth"]
        },
    };

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Failures))]
    public async Task FailingAfterDeletingTheFolderShowsTheError(string program, string[] arguments) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows doesn't let a program delete its current folder.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(FailingAfterDeletingTheFolderShowsTheError));
        var place = Path.Combine(workspace, "place");

        var deleted = await Run(Gone);
        var kept = await Run("");

        Assert.False(Directory.Exists(place));
        Assert.Equal(kept, deleted);
        Assert.Contains("program.fth:", deleted.Errors);
        Assert.Contains("Division by zero.", deleted.Errors);
        Assert.DoesNotContain("place/program.fth", deleted.Errors);
        Assert.Equal(1, deleted.Status);

        async Task<(string Output, string Errors, int Status)> Run(string gone) {
            Directory.CreateDirectory(place);
            await File.WriteAllTextAsync(Path.Combine(place, "program.fth"), program.Replace("{gone}", gone), cancellation);

            try {
                return await Start(workspace, null, [Binary, .. arguments]);
            }
            finally {
                if (Directory.Exists(place)) {
                    Directory.Delete(place, recursive: true);
                }
            }
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task FileWordsLeaveTheirIorsAfterTheFolderIsDeleted() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows doesn't let a program delete its current folder.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(FileWordsLeaveTheirIorsAfterTheFolderIsDeleted));

        Directory.CreateDirectory(Path.Combine(workspace, "place"));
        await File.WriteAllTextAsync(
            Path.Combine(workspace, "place/readings.fth"),
            $$"""
            : RELATIVE ( xt -- n )  >R S" notes.txt" S" /" R> CATCH >R 2DROP 2DROP R> ;
            : STARTED ( -- n )  S" ./weather-station" 1 ['] RUN CATCH >R DROP 2DROP R> ;
            : ECHOED ( -- u )  S" bin/echo" S" sun" 2 RUN SWAP FREE THROW ;
            : DELETED-LATER ( -- )  S" notes.txt" DELETE-LATER DROP ;
            S" place" SET-DIR THROW  {{Gone}}
            T{ PAD 256 GET-DIR -> 0 0 }T
            T{ S" notes.txt" R/O OPEN-FILE NIP -> -69 }T
            T{ S" notes.txt" W/O CREATE-FILE NIP -> -63 }T
            T{ S" notes.txt" FILE-STATUS NIP -> -67 }T
            T{ S" notes.txt" FILE-EXISTS? -> FALSE }T
            T{ S" notes.txt" DELETE-FILE -> -64 }T
            T{ S" notes" MAKE-DIR -> -266 }T
            T{ S" ." OPEN-DIR NIP -> -263 }T
            T{ S" notes.txt" ' SLURP-FILE CATCH NIP NIP -> -38 }T
            T{ S" Rain" S" notes.txt" ' SPIT-FILE CATCH >R 2DROP 2DROP R> -> -37 }T
            T{ S" notes.txt" REAL-PATH -> 0 0 -67 }T
            T{ S" notes.txt" ' FULL-PATH CATCH NIP NIP -> -263 }T
            T{ ' RELATIVE-PATH RELATIVE -> -263 }T
            T{ S" /" FULL-PATH NIP -> 1 }T
            T{ S" notes.fth" ' INCLUDED CATCH NIP NIP -> -38 }T
            T{ STARTED -> -291 }T
            T{ S" weather" ' STARTED PROGRAM-DIR-EXECUTE -> -291 }T
            T{ S" /" ' ECHOED PROGRAM-DIR-EXECUTE -> 4 }T
            T{ ' DELETED-LATER SCOPE-EXECUTE -> }T
            T{ S" .." SET-DIR -> -262 }T
            T{ S" " PROGRAM-PATH DIRNAME SET-DIR -> 0 }T
            T{ S" place" DIR-EXISTS?  PAD 256 GET-DIR NIP 0> -> FALSE TRUE }T
            """,
            cancellation
        );

        Assert.Equal(("22 tests passed.\n", "", 0), await Start(workspace, null, Binary, "--test", "place/readings.fth"));
        Assert.False(Directory.Exists(Path.Combine(workspace, "place")));
    }

    [Fact(Timeout = 60_000)]
    public async Task StartsInADeletedFolder() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows doesn't let a program delete its current folder.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(StartsInADeletedFolder));
        var boom = Path.Combine(workspace, "boom.fth");
        var place = Path.Combine(workspace, "place");

        await File.WriteAllTextAsync(boom, ": BOOM ( -- n )  1 0 / ;\nBOOM\n", cancellation);

        var script = ("", $"{boom}:2:1: error: /: Division by zero. [-10]\n  at BOOM ({boom}:1:22)\n", 1);

        Assert.Equal(script, await Both(null, boom));
        Assert.Equal(("3 \n", "BOOM: /: Division by zero.\n", 1), await Both(null, "-e", ": BOOM ( -- n )  1 0 / ;  1 2 + .  BOOM"));
        Assert.Equal(("", "Unable to read boom.fth: The current folder has been deleted.\n", 1), await Deleted(null, "boom.fth"));
        Assert.Equal(("", "Unable to read boom.fth: The current folder has been deleted.\n", 1), await Deleted(null, "--check", "boom.fth"));
        Assert.Equal(("0 tests passed, 1 failed.\n", "Unable to read boom.fth: The current folder has been deleted.\n", 1), await Deleted(null, "--test", "boom.fth"));
        Assert.Equal(("", "Unable to build out: The current folder has been deleted.\n", 1), await Deleted(null, "--build", boom, "-o", "out"));
        Assert.Equal(("", "FLUSH: Unable to write block 1: Ian's Forth started in a folder that had been deleted.\n", 1), await Deleted(null, "-e", "1 BLOCK DROP UPDATE FLUSH"));

        var prompt = await Both($"INCLUDE {boom}\nS\" notes.txt\" R/O OPEN-FILE . .\n");

        Assert.Contains("-69 0", prompt.Output);
        Assert.Contains("/: Division by zero.", prompt.Errors);
        Assert.Equal(0, prompt.Status);

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(workspace, name));
        }

        Assert.Equal(("", "", 0), await Start(workspace, null, Binary, "--build", "boom.fth", "-o", "boom"));
        Assert.Equal(("", "boom.fth:2:1: error: /: Division by zero. [-10]\n  at BOOM (boom.fth:1:22)\n", 1), await Compared(null, [Path.Combine(workspace, "boom")]));

        Task<(string Output, string Errors, int Status)> Deleted(string? input, params string[] arguments) =>
            In(true, input, [Binary, .. arguments]);

        Task<(string Output, string Errors, int Status)> Both(string? input, params string[] arguments) =>
            Compared(input, [Binary, .. arguments]);

        async Task<(string Output, string Errors, int Status)> Compared(string? input, string[] command) {
            var deleted = await In(true, input, command);

            Assert.Equal(await In(false, input, command), deleted);

            return deleted;
        }

        async Task<(string Output, string Errors, int Status)> In(bool delete, string? input, string[] command) {
            Directory.CreateDirectory(place);

            try {
                return await Start(workspace, input, ["/bin/sh", "-c", $"cd \"$1\" && {(delete ? "rmdir \"$1\" && " : "")}shift && exec \"$@\"", "sh", place, .. command]);
            }
            finally {
                if (Directory.Exists(place)) {
                    Directory.Delete(place, recursive: true);
                }
            }
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task LanguageServerWorksAfterItsFolderIsDeleted() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows doesn't let a program delete its current folder.");

        var cancellation = TestContext.Current.CancellationToken;
        var place = Directory.CreateDirectory(Path.Combine(Suite.CreateWorkspace(nameof(LanguageServerWorksAfterItsFolderIsDeleted)), "place")).FullName;

        await using var server = await LanguageClient.Start(place, cancellation);

        Directory.Delete(place);

        var diagnostics = await server.Open("rain.fth", ": INCHES ( mm -- in )  10 * 254 / ;\nINCHES DROP\nNO-SUCH-WORD\n");
        var hover = (string)(await server.Ask("textDocument/hover", "rain.fth", 1, 2))!["contents"]!["value"]!;

        Assert.Equal([-13], diagnostics.Select(diagnostic => (int)diagnostic!["code"]!));
        Assert.Contains("rain.fth:1", hover);
        Assert.DoesNotContain(place, hover);
        Assert.Equal(0, await server.Exit());
    }

    private static async Task<(string Output, string Errors, int Status)> Start(string folder, string? input, params string[] command) {
        var cancellation = TestContext.Current.CancellationToken;
        var start = new ProcessStartInfo(command[0], command[1..]) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using var forth = Process.Start(start)!;
        var output = forth.StandardOutput.ReadToEndAsync(cancellation);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        await forth.StandardInput.WriteAsync(input ?? "");
        forth.StandardInput.Close();
        await forth.WaitForExitAsync(cancellation);

        return (await output, await errors, forth.ExitCode);
    }
}

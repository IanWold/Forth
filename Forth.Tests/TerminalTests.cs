using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth.Tests;

[Collection(Suite.Alone)]
public class TerminalTests {
    private const string Script = "/usr/bin/script";

    private readonly StringWriter printed = new();

    private Output Terminal() =>
        new(printed, terminal: true);

    private string Run(string line, Output? output = null) {
        var interpreter = new Interpreter(output ?? Terminal(), new Input(TextReader.Null));

        Assert.IsType<Ok>(interpreter.Interpret(line).Value);

        return printed.ToString();
    }

    private static void With(string name, string? value, Action action) {
        var previous = Environment.GetEnvironmentVariable(name);

        Environment.SetEnvironmentVariable(name, value);

        try {
            action();
        }
        finally {
            Environment.SetEnvironmentVariable(name, previous);
        }
    }

    [Fact]
    public void ColorsBecomeEscapes() =>
        Assert.Equal("\e[31mStop\e[0m", Run("RED FG .\" Stop\" DEFAULT-COLOR"));

    [Fact]
    public void BackgroundsBrightColorsThePaletteAndRgb() =>
        Assert.Equal(
            "\e[44m\e[91m\e[100m\e[38;5;200m\e[48;5;16m\e[48;2;255;165;0m\e[38;2;0;0;0m",
            Run("BLUE BG RED BRIGHT FG BLACK BRIGHT BG 200 FG 16 BG 255 165 0 RGB BG 0 0 0 RGB FG")
        );

    [Fact]
    public void StylesBecomeEscapes() =>
        Assert.Equal("\e[1m\e[2m\e[3m\e[4m\e[5m\e[7m\e[9m\e[0m", Run("BOLD DIM ITALIC UNDERLINE BLINK INVERSE STRIKETHROUGH DEFAULT-COLOR"));

    [Fact]
    public void CursorWordsBecomeEscapes() =>
        Assert.Equal(
            "\e[?25l\e[?25h\e7\e8\e[3C\e[2A\e[4D\e[5B\e[1C",
            Run("CURSOR-HIDE CURSOR-SHOW SAVE-CURSOR-POSITION RESTORE-CURSOR-POSITION 3 -2 AT-DELTAXY -4 5 AT-DELTAXY 0 0 AT-DELTAXY 1 0 AT-DELTAXY")
        );

    [Fact]
    public void ScreenWordsBecomeEscapes() =>
        Assert.Equal("\e[?1049hPlaying\e[?1049l", Run("ALTERNATE-SCREEN .\" Playing\" MAIN-SCREEN"));

    [Fact]
    public void OutputThatIsNotATerminalStaysPlain() =>
        Assert.Equal("Stop", Run("RED FG BOLD CURSOR-HIDE ALTERNATE-SCREEN 1 1 AT-DELTAXY SAVE-CURSOR-POSITION .\" Stop\" MAIN-SCREEN DEFAULT-COLOR", new Output(printed)));

    [Fact]
    public void RedirectedOutputStaysPlain() =>
        Assert.Equal(
            "[Stop]\e[31mGo",
            Run(": STOP ( -- )  RED FG BOLD CURSOR-HIDE ALTERNATE-SCREEN 1 1 AT-DELTAXY SAVE-CURSOR-POSITION 2 2 AT-XY PAGE .\" Stop\" DEFAULT-COLOR ;  ' STOP >STRING-EXECUTE  .\" [\" TYPE .\" ]\"  RED FG .\" Go\"")
        );

    [Fact]
    public void NoColorKeepsTextPlainButStillMovesTheCursor() =>
        With("NO_COLOR", "1", () => Assert.Equal("Stop\e[?25l\e[1C", Run("RED FG BOLD .\" Stop\" DEFAULT-COLOR CURSOR-HIDE 1 0 AT-DELTAXY")));

    [Fact]
    public void AnEmptyNoColorIsIgnored() =>
        With("NO_COLOR", "", () => Assert.Equal("\e[31m", Run("RED FG")));

    [Fact(Timeout = 30_000)]
    public async Task ThePromptStartsOnAClearWindow() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal("");

        try {
            await session.StandardInput.WriteAsync("BYE\n");
            await session.StandardInput.FlushAsync(cancellation);

            var printed = await session.StandardOutput.ReadToEndAsync(cancellation);

            Assert.InRange(printed.IndexOf("\e[H\e[2J\e[3J"), 0, printed.IndexOf("||> ") - 1);
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task ArgumentsDoNotClearTheWindow() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal("-e '1 . BYE'");

        try {
            Assert.DoesNotContain("\e[2J", await session.StandardOutput.ReadToEndAsync(cancellation));
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Theory(Timeout = 30_000)]
    [InlineData("", "")]
    [InlineData(" 1 0 /", "/: Division by zero.")]
    public async Task ATerminalGetsANewlineAtTheEnd(string ending, string error) {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal($"-e '.\" 42\"{ending}'");

        try {
            Assert.Equal(
                error.Length > 0 ? $"42\r\n{Theme.Paint(error, Role.Error)}\r\n" : "42\r\n",
                await session.StandardOutput.ReadToEndAsync(cancellation)
            );
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task TheTerminalIsRestoredBeforeThePrompt() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal("");

        try {
            await session.StandardInput.WriteAsync(
                """
                RED FG CURSOR-HIDE ." hi"
                ALTERNATE-SCREEN CURSOR-HIDE RED FG ." hi"
                ALTERNATE-SCREEN MAIN-SCREEN
                RED FG DEFAULT-COLOR CURSOR-HIDE CURSOR-SHOW
                CR RED FG
                CR 1 0 AT-DELTAXY
                BYE

                """
            );
            await session.StandardInput.FlushAsync(cancellation);

            var printed = await session.StandardOutput.ReadToEndAsync(cancellation);
            var stack = Regex.Escape(Theme.Paint("<0>", Role.Faint));

            Assert.Matches($@"    \e\[31m\e\[\?25lhi\e\[0m\e\[\?25h\r?\n\r{stack}\r*\n\r\e\[J{Regex.Escape(Theme.Paint("||> ", Role.Prompt))}", printed);
            Assert.Matches($@"    \e\[\?1049h\e\[\?25l\e\[31mhi\e\[0m\e\[\?1049l\e\[\?25h\r?\n\r{stack}", printed);
            Assert.Matches($@"    \e\[\?1049h\e\[\?1049l\r{stack}", printed);
            Assert.Matches($@"    \e\[31m\e\[0m\e\[\?25l\e\[\?25h\r{stack}", printed);
            Assert.Matches($@"\n    \e\[31m\e\[0m\r{stack}", printed);
            Assert.Matches($@"\n\e\[1C\r?\n\r{stack}", printed);
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task WarningsComeBeforeTheStack() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal("");

        try {
            await session.StandardInput.WriteAsync("1 : SQUARE ( n -- n*n )  DUP DUP * ;\nBYE\n");
            await session.StandardInput.FlushAsync(cancellation);

            Assert.Matches($@"\r?\n    {Regex.Escape(Theme.Paint("Warning:", Role.Warning))} SQUARE says \( n -- n\*n \) but leaves 2 items\.\r?\n\r{Regex.Escape(Theme.Paint("<1>", Role.Faint))} \e\[97;100m 1 \e\[0m", await session.StandardOutput.ReadToEndAsync(cancellation));
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task TyposAreMarkedWithASuggestion() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal("");

        try {
            await session.StandardInput.WriteAsync(": square ( n -- n*n )  dup * ;\n5 sqaure .\nBYE\n");
            await session.StandardInput.FlushAsync(cancellation);

            var printed = await session.StandardOutput.ReadToEndAsync(cancellation);

            Assert.Contains($"{Theme.Paint("5", Role.Number)} \e[97;41msqaure\e[0m .", printed);
            Assert.Matches(@"    \e\[31msqaure: Unable to recognize word\.\e\[0m\r?\n    Did you mean square\?", printed);
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task ErrorsPointAtTheWord() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var lines = await Typed(
            """
            : square ( n -- n*n )  dup * ;
            1 2 SWPA
            VARAIBLE X
            ' SQAURE
            FROBNICATE
            10 FORWRAD
            OPEN-SOCKT
            1 0 /
            1 2 + + +
            : BROKEN 1 0 / ; 3 BROKEN
            S" 1 +" EVALUATE
            ." Hi" CR FROB
            1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 20 21 22 23 FROB 24 25 26 27 28 29 30

            """,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(
            [
                "||> : square ( n -- n*n )  dup * ;",
                "<0>",
                "||> 1 2 SWPA",
                "        ^^^^",
                "    SWPA: Unable to recognize word.",
                "    Did you mean swap?",
                "<0>",
                "||> VARAIBLE X",
                "    ^^^^^^^^",
                "    VARAIBLE: Unable to recognize word.",
                "    Did you mean variable?",
                "<0>",
                "||> ' SQAURE",
                "    ^",
                "    ': Unable to recognize SQAURE.",
                "    Did you mean square?",
                "<0>",
                "||> FROBNICATE",
                "    FROBNICATE: Unable to recognize word.",
                "<0>",
                "||> 10 FORWRAD",
                "       ^^^^^^^",
                "    FORWRAD: Unable to recognize word.",
                "    Did you mean FORWARD (in the turtle package)?",
                "<0>",
                "||> OPEN-SOCKT",
                "    OPEN-SOCKT: Unable to recognize word.",
                "    Did you mean open-socket (in the net word list)?",
                "<0>",
                "||> 1 0 /",
                "        ^",
                "    /: Division by zero.",
                "<0>",
                "||> 1 2 + + +",
                "          ^",
                "    +: Requires 2 values on the stack.",
                "<0>",
                "||> : BROKEN 1 0 / ; 3 BROKEN",
                "                       ^^^^^^",
                "    BROKEN: /: Division by zero.",
                "<0>",
                "||> S\" 1 +\" EVALUATE",
                "            ^^^^^^^^",
                "    EVALUATE: +: Requires 2 values on the stack.",
                "<0>",
                "||> .\" Hi\" CR FROB",
                "    Hi",
                "    .\" Hi\" CR FROB",
                "              ^^^^",
                "    FROB: Unable to recognize word.",
                "    Did you mean frot?",
                "<0>",
                "||> 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 20 21 22",
                " 23 FROB 24 25 26 27 28 29 30",
                "    ...16 17 18 19 20 21 22 23 FROB 24 25 26 27 28 29 30",
                "                               ^^^^",
                "    FROB: Unable to recognize word.",
                "    Did you mean frot?",
                "<0>",
                "||> BYE",
                "",
            ],
            lines
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task OutputIsIndentedUnderTheLine() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var lines = await Typed(
            """
            1 2 . .
            : TWO ." a" CR ." b" ;  ' TWO >STRING-EXECUTE TYPE
            ." a" 1 0 AT-DELTAXY ." b" CR ." c"

            """,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(
            [
                "||> 1 2 . .",
                "    2 1",
                "<0>",
                "||> : TWO .\" a\" CR .\" b\" ;  ' TWO >STRING-EXECUTE TYPE",
                "    a",
                "    b",
                "<0>",
                "||> .\" a\" 1 0 AT-DELTAXY .\" b\" CR .\" c\"",
                "    a b",
                "c",
                "<0>",
                "||> BYE",
                "",
            ],
            lines
        );
    }

    [Theory(Timeout = 30_000)]
    [InlineData("COLORTERM=truecolor IANS_FORTH_THEME=", "\e[38;2;166;226;46m||> ", "\e[38;2;166;226;46m:\e[0m \e[38;2;102;217;239mSQUARE\e[0m DUP * \e[38;2;249;38;114m;\e[0m")]
    [InlineData("COLORTERM= IANS_FORTH_THEME=", "\e[38;5;148m||> ", "\e[38;5;148m:\e[0m \e[38;5;81mSQUARE\e[0m DUP * \e[38;5;197m;\e[0m")]
    [InlineData("IANS_FORTH_THEME=terminal", "\e[35m||> ", ": \e[1mSQUARE\e[0m DUP * ;")]
    public async Task TheEnvironmentPicksThePalette(string environment, string prompt, string line) {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal("", setup: $"{environment} ");

        try {
            await session.StandardInput.WriteAsync(": SQUARE DUP * ;\nBYE\n");
            await session.StandardInput.FlushAsync(cancellation);

            var printed = await session.StandardOutput.ReadToEndAsync(cancellation);

            Assert.Contains(prompt, printed);
            Assert.Contains(line, printed);
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task CtrlCRestoresTheTerminalOfAProgram() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal("-e ': SPIN CURSOR-HIDE RED FG BEGIN 10 MS AGAIN ; SPIN'");

        try {
            var seen = new StringBuilder();
            var buffer = new char[256];

            while (!seen.ToString().Contains("\e[31m") && await session.StandardOutput.ReadAsync(buffer, cancellation) is > 0 and var count) {
                seen.Append(buffer, 0, count);
            }

            await session.StandardInput.WriteAsync("\x03");
            await session.StandardInput.FlushAsync(cancellation);

            seen.Append(await session.StandardOutput.ReadToEndAsync(cancellation));

            Assert.Matches(@"\e\[\?25l\e\[31m(\^C)?\e\[0m\e\[\?25h", seen.ToString());
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task TypingCtrlCAtThePromptStopsACFunctionThatReturnsEarly() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        var library = Path.Combine(Suite.Root, "Forth.Tests/Programs/lib", Platform.Rid, Platform.LibraryFile("ctest"));
        using var session = InTerminal("");

        try {
            await session.StandardInput.WriteAsync($"""
                C-LIBRARY naps
                S" {library}" ADD-LIB
                C-FUNCTION NAP announce_usleep uint -- int
                END-C-LIBRARY
                : NAPPED ( -- )  ." Res" ." ting"  10000000 NAP DROP  ." carried" ."  on" ;  NAPPED

                """
            );
            await session.StandardInput.FlushAsync(cancellation);

            var seen = new StringBuilder();
            var buffer = new char[256];

            while (!seen.ToString().Contains("RestingNapping") && await session.StandardOutput.ReadAsync(buffer, cancellation) is > 0 and var count) {
                seen.Append(buffer, 0, count);
            }

            await session.StandardInput.WriteAsync("\x03");
            await session.StandardInput.FlushAsync(cancellation);
            await session.StandardInput.WriteAsync("BYE\n");
            await session.StandardInput.FlushAsync(cancellation);

            seen.Append(await session.StandardOutput.ReadToEndAsync(cancellation));

            Assert.Contains("NAPPED: NAP: User interrupt.", seen.ToString());
            Assert.DoesNotContain("carried on", seen.ToString());
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task PicturesFitTheTerminal() {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal("-e \"' FSIN 0E 6E PLOT REQUIRE turtle 10 FORWARD DRAW BYE\"", setup: "stty cols 50 rows 12; ");

        try {
            var lines = (await session.StandardOutput.ReadToEndAsync(cancellation)).ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

            Assert.Equal(20, lines.Length);
            Assert.StartsWith(" 1 ┤", lines[0]);
            Assert.StartsWith("-1 ┤", lines[9]);
            Assert.Equal(41, lines[..10].Max(line => line.Length));
            Assert.All(lines[10..], line => Assert.Equal("⡇", line));
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    [Theory(Timeout = 30_000)]
    [InlineData("stty cols 50 rows 12; ", "0 DRAWING-SIZE . . 12 DRAWING-SIZE . . 100 DRAWING-SIZE . .", "10 49 10 37 10 4")]
    [InlineData("stty cols 3 rows 1; ", "0 DRAWING-SIZE . .", "2 4")]
    public async Task DrawingsFillTheTerminalBesideTheirLabels(string setup, string code, string sizes) {
        Assert.SkipUnless(File.Exists(Script), "Requires script from util-linux.");

        var cancellation = TestContext.Current.CancellationToken;
        using var session = InTerminal($"-e '{code} BYE'", setup);

        try {
            Assert.Equal(sizes, (await session.StandardOutput.ReadToEndAsync(cancellation)).Trim());
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    private static async Task<string[]> Typed(string lines, CancellationToken cancellation) {
        using var session = InTerminal("", setup: "stty cols 60 rows 24; ");

        try {
            await session.StandardInput.WriteAsync($"{lines}BYE\n");
            await session.StandardInput.FlushAsync(cancellation);

            var screen = new Screen(60);

            screen.Write(await session.StandardOutput.ReadToEndAsync(cancellation));

            return screen.Lines;
        }
        finally {
            session.Kill(entireProcessTree: true);
        }
    }

    private static Process InTerminal(string arguments, string setup = "") =>
        Process.Start(new ProcessStartInfo(Script, ["-qc", $"{setup}{Path.Combine(AppContext.BaseDirectory, "ians-forth")} {arguments}", "/dev/null"]) {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;
}

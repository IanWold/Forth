using System.Text;

namespace Forth.Tests;

public class FormatTests {
    private static readonly string[] Ours = ["Benchmarks", "Editors/vscode/test/workspace", "Examples", "Forth/Library", "Forth.Tests/Programs", "Packages", "Templates"];

    private static readonly string[] Deliberate = ["Forth.Tests/Programs/corpus", "Forth.Tests/Programs/prompt"];

    [Fact(Timeout = 60_000)]
    public void FormattingTwiceChangesNothing() {
        var (status, output, errors) = Formatted.Run(Formatted.Root, ["--format", "--check", .. Formatted.Arguments], TestContext.Current.CancellationToken);

        Assert.DoesNotContain(": warning: ", errors, StringComparison.Ordinal);
        Assert.Equal((0, ""), (status, output));
    }

    [Fact(Timeout = 60_000)]
    public void RepositoryIsFormatted() {
        var files = Ours.SelectMany(folder => Forth(Path.Combine(Suite.Root, folder)))
            .Where(file => !Deliberate.Any(folder => file.StartsWith(Path.Combine(Suite.Root, folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
            .Select(file => Path.GetRelativePath(Suite.Root, file))
            .ToArray();
        var (status, output, errors) = Formatted.WithoutCase(Formatted.Run(Suite.Root, ["--format", "--check", .. files], TestContext.Current.CancellationToken));

        Assert.DoesNotContain(": warning: ", errors, StringComparison.Ordinal);
        Assert.Equal((0, ""), (status, output));
    }

    [Fact(Timeout = 30_000)]
    public async Task KeepsLineEndingsAndMarks() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(FormatTests), nameof(KeepsLineEndingsAndMarks)));

        await File.WriteAllBytesAsync(Path.Combine(workspace, "humidity.fth"), [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(": HUMIDITY ( -- n )\r\n  42 ;\r\n\r\n\r\nHUMIDITY .\r\n")], cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "pressure.fth"), ": PRESSURE ( -- n )\n        1013 ;", cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "wind.fth"), ": WIND ( -- n )  12 ;\n", cancellation);

        Assert.Equal((0, "humidity.fth\npressure.fth\nwind.fth\n", ""), Formatted.Run(workspace, ["--format", "humidity.fth", "pressure.fth", "wind.fth"], cancellation));
        Assert.Equal([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(": humidity ( -- n )\r\n    42 ;\r\n\r\nhumidity .\r\n")], await File.ReadAllBytesAsync(Path.Combine(workspace, "humidity.fth"), cancellation));
        Assert.Equal(": pressure ( -- n )\n    1013 ;", await File.ReadAllTextAsync(Path.Combine(workspace, "pressure.fth"), cancellation));
        Assert.Equal((0, "", ""), Formatted.Run(workspace, ["--format", "--check", "humidity.fth", "pressure.fth", "wind.fth"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task LowercasesWordsAndNumbersButNotText() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(FormatTests), nameof(LowercasesWordsAndNumbersButNotText)));
        const string Printed = "255 255 1500. A343  B-1 Text in CapitalsDUP stays\nQ5 5 \nKeepHello, WORLD\nStation-ONE\nHi from the helpers\n295 \n";

        await File.WriteAllTextAsync(Path.Combine(workspace, "Helpers.fth"), ": greet ( -- )  .\" Hi from the helpers\" cr ;\n", cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "Extras.fth"), ": twenty ( -- n )  20 ;\n", cancellation);
        await File.WriteAllTextAsync(
            Path.Combine(workspace, "weather.fth"),
            """
            \ Weather in Capitals, with DUP in a comment
            INCLUDE Helpers.fth
            : SQUARE ( n -- n*n )  DUP * ;
            : Cube ( n -- n*n*n )  Dup SQUARE * ;
            7 CONSTANT SEVEN  0 VALUE TOTAL  VARIABLE Readings
            : ADD {: A B -- C :}  A B + DUP TO TOTAL ;
            DEFER SHOWN  ' . IS SHOWN
            $FF .  HEX FF DECIMAL .  1.5E3 F.  'A' EMIT  SEVEN Cube SHOWN SPACE
            CHAR B EMIT  [DEFINED] SQUARE .  S" Text in Capitals" TYPE  ." DUP stays" CR
            : LETTER ( -- c )  [CHAR] Q ;
            LETTER EMIT  2 3 ADD .  TOTAL .  ( a comment with DUP ) CR
            PARSE-NAME Keep TYPE  CHAR | PARSE Hello, WORLD| TYPE CR
            : NAMED ( "name" -- )  PARSE-NAME TYPE ;
            NAMED Station-ONE CR
            GREET
            : LOAD-EXTRAS ( -- )  S" Extras.fth" INCLUDED ;
            LOAD-EXTRAS
            TWENTY DUP + $FF + . CR

            """,
            cancellation
        );
        await File.WriteAllTextAsync(
            Path.Combine(workspace, "library.fth"),
            """
            C-LIBRARY Math
            C-FUNCTION HYPOTENUSE hypot R R -- R
            END-C-LIBRARY
            : COMPILE-DUP ( -- )  POSTPONE DUP ; IMMEDIATE
            SYNONYM TWICE 2*
            REQUIRE Helpers.fth

            """,
            cancellation
        );

        Assert.Equal((0, Printed, ""), Formatted.Run(workspace, ["weather.fth"], cancellation));
        Assert.Equal(
            (
                1,
                "",
                """
                weather.fth:2:1: warning: Written INCLUDE, not include. [lowercase]
                weather.fth:3:3: warning: Written SQUARE, not square. [lowercase]
                weather.fth:4:3: warning: Written Cube, not cube. [lowercase]
                weather.fth:5:3: warning: Written CONSTANT, not constant. [lowercase]
                weather.fth:6:3: warning: Written ADD, not add. [lowercase]
                weather.fth:7:1: warning: Written DEFER, not defer. [lowercase]
                weather.fth:8:1: warning: Written $FF, not $ff. [lowercase]
                weather.fth:9:1: warning: Written CHAR, not char. [lowercase]
                weather.fth:10:3: warning: Written LETTER, not letter. [lowercase]
                weather.fth:11:1: warning: Written LETTER, not letter. [lowercase]
                weather.fth:12:1: warning: Written PARSE-NAME, not parse-name. [lowercase]
                weather.fth:13:3: warning: Written NAMED, not named. [lowercase]
                weather.fth:14:1: note: Left as written, since it uses NAMED, which reads the text after it. [format]
                weather.fth:15:1: warning: Written GREET, not greet. [lowercase]
                weather.fth:16:3: warning: Written LOAD-EXTRAS, not load-extras. [lowercase]
                weather.fth:17:1: warning: Written LOAD-EXTRAS, not load-extras. [lowercase]
                weather.fth:18:8: warning: Written DUP, not dup. [lowercase]
                library.fth:1:1: warning: Written C-LIBRARY, not c-library. [lowercase]
                library.fth:2:1: warning: Written C-FUNCTION, not c-function. [lowercase]
                library.fth:3:1: warning: Written END-C-LIBRARY, not end-c-library. [lowercase]
                library.fth:4:3: warning: Written COMPILE-DUP, not compile-dup. [lowercase]
                library.fth:5:1: warning: Written SYNONYM, not synonym. [lowercase]
                library.fth:6:1: warning: Written REQUIRE, not require. [lowercase]

                """
            ),
            Formatted.Run(workspace, ["--format", "--check", "weather.fth", "library.fth"], cancellation)
        );
        Assert.Equal((0, "weather.fth\nlibrary.fth\n", ""), Formatted.Run(workspace, ["--format", "weather.fth", "library.fth"], cancellation));
        Assert.Equal(
            """
            \ Weather in Capitals, with DUP in a comment
            include Helpers.fth
            : square ( n -- n*n )  dup * ;
            : cube ( n -- n*n*n )  dup square * ;
            7 constant seven  0 value total  variable readings
            : add {: a b -- c :}  a b + dup to total ;
            defer shown  ' . is shown
            $ff .  hex ff decimal .  1.5e3 f.  'A' emit  seven cube shown space
            char B emit  [defined] square .  s" Text in Capitals" type  ." DUP stays" cr
            : letter ( -- c )  [char] Q ;
            letter emit  2 3 add .  total .  ( a comment with DUP ) cr
            parse-name Keep type  char | parse Hello, WORLD| TYPE CR
            : named ( "name" -- )  parse-name type ;
            NAMED Station-ONE CR
            greet
            : load-extras ( -- )  s" Extras.fth" included ;
            load-extras
            TWENTY dup + $ff + . cr

            """,
            await File.ReadAllTextAsync(Path.Combine(workspace, "weather.fth"), cancellation)
        );
        Assert.Equal(
            """
            c-library Math
            c-function hypotenuse hypot R R -- R
            end-c-library
            : compile-dup ( -- )  postpone dup ; immediate
            synonym twice 2*
            require Helpers.fth

            """,
            await File.ReadAllTextAsync(Path.Combine(workspace, "library.fth"), cancellation)
        );
        Assert.Equal((0, Printed, ""), Formatted.Run(workspace, ["weather.fth"], cancellation));
        Assert.Equal(
            (0, "", "weather.fth:14:1: note: Left as written, since it uses named, which reads the text after it. [format]\n"),
            Formatted.Run(workspace, ["--format", "--check", "weather.fth", "library.fth"], cancellation)
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task KeepsTheSpacesThatParseReads() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(FormatTests), nameof(KeepsTheSpacesThatParseReads)));
        const string Echo = "char | parse    hello| type cr\nchar , word    there, count type cr\n";
        const string Printed = "   hello\n   there\n";

        await File.WriteAllTextAsync(Path.Combine(workspace, "echo.fth"), Echo, cancellation);

        Assert.Equal((0, Printed, ""), Formatted.Run(workspace, ["echo.fth"], cancellation));
        Assert.Equal((0, "", ""), Formatted.Run(workspace, ["--format", "--check", "echo.fth"], cancellation));
        Assert.Equal((0, "", ""), Formatted.Run(workspace, ["--format", "echo.fth"], cancellation));
        Assert.Equal(Echo, await File.ReadAllTextAsync(Path.Combine(workspace, "echo.fth"), cancellation));
        Assert.Equal((0, Printed, ""), Formatted.Run(workspace, ["echo.fth"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task RefusesTextThatIsNotUtf8() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(FormatTests), nameof(RefusesTextThatIsNotUtf8)));
        byte[] latin = [.. Encoding.ASCII.GetBytes(": CELSIUS ( -- )\n  .\" 20 "), 0xB0, .. Encoding.ASCII.GetBytes("C\" ;\n")];

        await File.WriteAllBytesAsync(Path.Combine(workspace, "degrees.fth"), latin, cancellation);

        Assert.Equal((1, "", "Unable to format degrees.fth, since it isn't UTF-8 text.\n"), Formatted.Run(workspace, ["--format", "degrees.fth"], cancellation));
        Assert.Equal((1, "", "Unable to format degrees.fth, since it isn't UTF-8 text.\n"), Formatted.Run(workspace, ["--format", "--check", "degrees.fth"], cancellation));
        Assert.Equal(latin, await File.ReadAllBytesAsync(Path.Combine(workspace, "degrees.fth"), cancellation));
        Assert.Equal((1, "", "File not found: missing.fth\n"), Formatted.Run(workspace, ["--format", "missing.fth"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task FormatsFoldersAndTheProject() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(FormatTests), nameof(FormatsFoldersAndTheProject)));
        const string Unformatted = ": gust ( -- n )\n  30 ;\n";
        const string Unchanged = "[defined] sample [if]\n  sample\n[then]\n";
        string[] walked = ["station/station.fth", "station/src/sampler.4th", "station/src/tests/sampler-test.forth"];
        string[] skipped = ["station/.cache/old.fth", "station/packages/gauge/gauge.fth", "station/notes.txt", "station/legacy.fr"];

        foreach (var file in (string[])[.. walked, .. skipped, "elsewhere/vane.fth"]) {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(workspace, file))!);
            await File.WriteAllTextAsync(Path.Combine(workspace, file), Unformatted, cancellation);
        }

        await File.WriteAllTextAsync(Path.Combine(workspace, "station/project.fth"), "\\ Samples a weather station\nmain station.fth\n", cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "station/src/sample.fth"), Unchanged, cancellation);
        Directory.CreateDirectory(Path.Combine(workspace, "station/src/empty"));

        Assert.Equal(
            (1, "", $"{Path.Combine(workspace, "station/station.fth")}:2:1: warning: Indented 2 spaces, not 4. [format]\nsample.fth:2:1: note: Left as written, since the [if] on line 1 skips it. [format]\nsampler.4th:2:1: warning: Indented 2 spaces, not 4. [format]\ntests/sampler-test.forth:2:1: warning: Indented 2 spaces, not 4. [format]\n"),
            Formatted.Run(Path.Combine(workspace, "station/src"), ["--format", "--check"], cancellation)
        );
        Assert.Equal((0, $"{Path.Combine(workspace, "station/station.fth")}\nsampler.4th\ntests/sampler-test.forth\n", ""), Formatted.Run(Path.Combine(workspace, "station/src"), ["--format"], cancellation));
        Assert.Equal((0, "station/legacy.fr\n", ""), Formatted.Run(workspace, ["--format", "station", "station/legacy.fr"], cancellation));
        Assert.Equal((1, "", "There's no project.fth here or in a folder above, so use ians-forth --format FILE...\n"), Formatted.Run(Path.Combine(workspace, "elsewhere"), ["--format"], cancellation));

        foreach (var file in (string[])[.. walked, "station/legacy.fr"]) {
            Assert.Equal(": gust ( -- n )\n    30 ;\n", await File.ReadAllTextAsync(Path.Combine(workspace, file), cancellation));
        }

        foreach (var file in (string[])[.. skipped[..^1], "elsewhere/vane.fth"]) {
            Assert.Equal(Unformatted, await File.ReadAllTextAsync(Path.Combine(workspace, file), cancellation));
        }

        Assert.Equal(Unchanged, await File.ReadAllTextAsync(Path.Combine(workspace, "station/src/sample.fth"), cancellation));
    }

    private static IEnumerable<string> Forth(string folder) =>
        Directory.GetFiles(folder)
            .Where(file => Path.GetExtension(file) is ".fth" or ".4th" or ".forth")
            .Concat(Directory.GetDirectories(folder).Where(inner => !Path.GetFileName(inner).StartsWith('.') && Path.GetFileName(inner) is not ("bin" or "obj")).SelectMany(Forth))
            .Order(StringComparer.Ordinal);
}

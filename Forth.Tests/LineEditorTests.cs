namespace Forth.Tests;

[Collection(Suite.Shared)]
public class LineEditorTests {
    private static Interpreter Start(Screen screen, string code = "") {
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        Assert.IsType<Ok>(interpreter.Interpret(code).Value);

        return interpreter;
    }

    private static string? Read(Screen screen, string code = "") =>
        Start(screen, code).ReadLine();

    private static Screen Pause(Screen screen, string code = "") {
        Assert.Throws<InvalidOperationException>(() => Read(screen, code));

        return screen;
    }

    private static string Paint(string text, Role role) =>
        Theme.Paint(text, role);

    [Fact]
    public void ReadsALine() {
        var screen = new Screen().Type("1 2 +\r");

        Assert.Equal("1 2 +", Read(screen));
        Assert.Equal(["||> 1 2 +", ""], screen.Lines);
    }

    [Fact]
    public void ShowsThePromptBeforeTheLine() {
        var screen = Pause(new Screen());

        Assert.Equal(["||>"], screen.Lines);
        Assert.Equal((4, 0), (screen.Column, screen.Row));

        screen = Pause(new Screen().Type("1 2").Press(ConsoleKey.LeftArrow));

        Assert.Equal(["||> 1 2"], screen.Lines);
        Assert.Equal((6, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void ColorsThePrompt() =>
        Assert.Contains(Paint("||> ", Role.Prompt), Pause(new Screen()).Printed);

    [Fact]
    public void InsertsWhereTheCursorIs() {
        var screen = new Screen().Type("3 4 5").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Type("9\r");

        Assert.Equal("3 94 5", Read(screen));
        Assert.Equal(["||> 3 94 5", ""], screen.Lines);
    }

    [Fact]
    public void MovesToEitherEnd() {
        Assert.Equal("1 2 3 4", Read(new Screen().Type("2 3").Press(ConsoleKey.Home).Type("1 ").Press(ConsoleKey.End).Type(" 4\r")));
        Assert.Equal("abc", Read(new Screen().Type("b\u0001a\u0005c\r")));
    }

    [Fact]
    public void MovesByWords() {
        var screen = new Screen().Type("one two three").Press(ConsoleKey.LeftArrow, ConsoleModifiers.Control).Press(ConsoleKey.LeftArrow, ConsoleModifiers.Control).Type("X")
            .Press(ConsoleKey.RightArrow, ConsoleModifiers.Control).Type("Y\r");

        Assert.Equal("one XtwoY three", Read(screen));
    }

    [Fact]
    public void Deletes() {
        var screen = new Screen().Type("abcd").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Type("\b").Press(ConsoleKey.Delete).Type("\r");

        Assert.Equal("ad", Read(screen));
        Assert.Equal(["||> ad", ""], screen.Lines);
    }

    [Fact]
    public void DeletesWordsAndLines() {
        Assert.Equal("one two ", Read(new Screen().Type("one two three\u0017\r")));
        Assert.Equal("one ", Read(new Screen().Type("one two \u0017\r")));
        Assert.Equal("two", Read(new Screen().Type("one two").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Type("\u0015\r")));
        Assert.Equal("one", Read(new Screen().Type("one two").Press(ConsoleKey.Home).Press(ConsoleKey.RightArrow).Press(ConsoleKey.RightArrow).Press(ConsoleKey.RightArrow).Type("\u000b\r")));
    }

    [Fact]
    public void DeletesWholeCharacters() {
        Assert.Equal("a", Read(new Screen().Type("a😀\b\r")));
        Assert.Equal("a", Read(new Screen().Type("aé").Press(ConsoleKey.LeftArrow).Type("\u000b\r")));
    }

    [Fact]
    public void MeasuresWideCharacters() {
        Assert.Equal(8, Pause(new Screen().Type("ab漢")).Column);
        Assert.Equal(7, Pause(new Screen().Type("a😀")).Column);
        Assert.Equal(6, Pause(new Screen().Type("aé")).Column);
    }

    [Fact]
    public void RemembersEarlierLines() {
        var screen = new Screen();
        var interpreter = Start(screen);

        screen.Type("first\r");
        interpreter.ReadLine();

        screen.Type("second\r");
        interpreter.ReadLine();

        screen.Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Type("\r");
        Assert.Equal("first", interpreter.ReadLine());

        screen.Type("draft").Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Type("\r");
        Assert.Equal("draft", interpreter.ReadLine());

        screen.Press(ConsoleKey.UpArrow).Type("!\r");
        Assert.Equal("draft!", interpreter.ReadLine());
    }

    [Fact]
    public void SkipsRepeatsAndBlankLinesInHistory() {
        var screen = new Screen();
        var interpreter = Start(screen);

        foreach (var line in new[] { "one", "two", "two", "  " }) {
            screen.Type($"{line}\r");
            interpreter.ReadLine();
        }

        screen.Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Type("\r");
        Assert.Equal("one", interpreter.ReadLine());
    }

    [Fact]
    public void CompletesTheOnlyMatch() {
        Assert.Equal("DROP ", Read(new Screen().Type("DRO\t\r")));
        Assert.Equal("1 DROP 2", Read(new Screen().Type("1 DRO 2").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Type("\t\r")));
    }

    [Fact]
    public void CompletesAsFarAsTheMatchesAgree() =>
        Assert.Equal("CURSOR-", Read(new Screen().Type("CURS\t\r")));

    [Fact]
    public void CompletesInTheCaseTyped() {
        Assert.Equal("swap ", Read(new Screen().Type("swa\t\r")));
        Assert.Equal("SWAP ", Read(new Screen().Type("Swa\t\r")));
    }

    [Fact]
    public void CompletesNewWordsAndLocals() {
        Assert.Equal("SQUARE ", Read(new Screen().Type("SQUA\t\r"), ": SQUARE ( n -- n*n ) DUP * ;"));
        Assert.Equal("width ", Read(new Screen().Type("wid\t\r"), ": AREA {: width height :}"));
    }

    [Fact]
    public void CompletesWordsOnlyFromTheSearchOrder() {
        Assert.Equal("S>JS", Read(new Screen().Type("S>JS\t\r")));
        Assert.Equal("S>JSON", Read(new Screen().Type("S>JS\t\r"), "ALSO JSON"));
    }

    [Fact]
    public void CompletesNothingWithoutAPrefix() =>
        Assert.Equal("1  2", Read(new Screen().Type("1 \t 2\r")));

    [Fact]
    public void CompletesFileNamesAfterInclude() {
        var previous = Environment.CurrentDirectory;

        Environment.CurrentDirectory = Suite.CreateWorkspace(nameof(CompletesFileNamesAfterInclude));
        Directory.CreateDirectory("games");
        File.WriteAllText("greet.fth", "");
        File.WriteAllText(".hidden.fth", "");
        File.WriteAllText("with space.fth", "");

        try {
            Assert.Equal(["||> INCLUDE g", "      games/", "      greet.fth"], Pause(new Screen(60).Type("INCLUDE g\t")).Lines);
            Assert.Equal("require g", Read(new Screen().Type("require \t\r")));
            Assert.Equal("INCLUDE .hidden.fth ", Read(new Screen().Type("INCLUDE .\t\r")));
            Assert.Equal("INCLUDE missing/", Read(new Screen().Type("INCLUDE missing/\t\r")));
        }
        finally {
            Environment.CurrentDirectory = previous;
        }
    }

    [Fact]
    public void ShowsTheMatchesInAMenu() {
        var screen = Pause(new Screen(60).Type("1 2D\t"));

        Assert.Equal(["||> 1 2D", "      2DROP  ( x1 x2 -- )", "      2DUP   ( x1 x2 -- x1 x2 x1 x2 )"], screen.Lines);
        Assert.Equal((8, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void TabMovesThroughTheMenu() {
        Assert.Equal(["||> 1 2DROP", "    › 2DROP  ( x1 x2 -- )", "      2DUP   ( x1 x2 -- x1 x2 x1 x2 )"], Pause(new Screen(60).Type("1 2D\t\t")).Lines);
        Assert.Equal("1 2DROP", Read(new Screen().Type("1 2D\t\t\t\t\r\r"))!.TrimEnd());
        Assert.Equal("1 2DUP", Read(new Screen().Type("1 2D\t\t\t\r\r"))!.TrimEnd());
    }

    [Fact]
    public void ShiftTabAndTheArrowsMoveBothWays() {
        Assert.Equal("2DUP ", Read(new Screen().Type("2D\t").Press(ConsoleKey.Tab, ConsoleModifiers.Shift).Type("\r\r")));
        Assert.Equal("2DROP ", Read(new Screen().Type("2D\t").Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.UpArrow).Type("\r\r")));
    }

    [Fact]
    public void EnterTakesTheChoiceWithoutRunningTheLine() =>
        Assert.Equal(["||> 1 2DROP", "    2DROP ( x1 x2 -- )  Removes the top two items from t..."], Pause(new Screen(60).Type("1 2D\t\t\r")).Lines);

    [Fact]
    public void EnterWithoutAChoiceRunsTheLine() {
        var screen = new Screen(60).Type("1 2D\t\r");

        Assert.Equal("1 2D", Read(screen));
        Assert.Equal(["||> 1 2D", ""], screen.Lines);
    }

    [Fact]
    public void EscapePutsBackWhatWasTyped() =>
        Assert.Equal("1 2D", Read(new Screen().Type("1 2D\t\t\t").Press(ConsoleKey.Escape).Type("\r")));

    [Fact]
    public void TypingNarrowsTheMenu() {
        Assert.Equal(["||> DU", "      DU<              ( ud1 ud2 -- flag )", "      DUMP             ( addr u -- )", "      DUP              ( x -- x x )", "      DURATION-OPTION  ( addr1 u1 n addr2 u2 \"name\" -- )", "      DURATION>S       ( n -- addr u )"], Pause(new Screen(60).Type("DU\t")).Lines);
        Assert.Equal(["||> DUM", "      DUMP  ( addr u -- )"], Pause(new Screen(60).Type("DU\tM")).Lines);
        Assert.Equal("DUMP ", Read(new Screen().Type("DU\tM\t\r")));
        Assert.Equal(["||> DU", "      DU<              ( ud1 ud2 -- flag )", "      DUMP             ( addr u -- )", "      DUP              ( x -- x x )", "      DURATION-OPTION  ( addr1 u1 n addr2 u2 \"name\" -- )", "      DURATION>S       ( n -- addr u )"], Pause(new Screen(60).Type("DU\tM\b")).Lines);
        Assert.Equal(["||>"], Pause(new Screen(60).Type("DU\tM\b\b\b")).Lines);
    }

    [Fact]
    public void TypingAfterAChoiceKeepsIt() =>
        Assert.Equal("2DROP 5", Read(new Screen().Type("2D\t\t 5\r")));

    [Fact]
    public void ScrollsALongMenu() {
        const string Items = ": ITEM1 ; : ITEM2 ; : ITEM3 ; : ITEM4 ; : ITEM5 ; : ITEM6 ; : ITEM7 ; : ITEM8 ; : ITEM9 ; : ITEM10 ;";

        Assert.Equal(["||> ITEM", "      ITEM1", "      ITEM10", "      ITEM2", "      ITEM3", "      ITEM4", "      ITEM5", "      1-6 of 10"], Pause(new Screen(40, 8).Type("ITEM\t"), Items).Lines);
        Assert.Equal(["||> ITEM6", "      ITEM10", "      ITEM2", "      ITEM3", "      ITEM4", "      ITEM5", "    › ITEM6", "      2-7 of 10"], Pause(new Screen(40, 8).Type("ITEM\t\t\t\t\t\t\t\t"), Items).Lines);
    }

    [Fact]
    public void ShowsAHintBelowTheLine() {
        var screen = Pause(new Screen(80).Type("1 2 SWAP"));

        Assert.Equal(["||> 1 2 SWAP", "    SWAP ( x1 x2 -- x2 x1 )  Swaps the top two items on the stack."], screen.Lines);
        Assert.Equal((12, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void HintsAtTheWordByTheCursor() {
        Assert.Equal(["||> 1 2 SWAP  3", "    SWAP ( x1 x2 -- x2 x1 )  Swaps the top two items on the stack."], Pause(new Screen(80).Type("1 2 SWAP  3").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow)).Lines);
        Assert.Equal(["||> DUP SWAP", "    DUP ( x -- x x )  Copies the top item on the stack."], Pause(new Screen(80).Type("DUP SWAP").Press(ConsoleKey.Home)).Lines);
        Assert.Equal(["||> 5 SQUARE", "    SQUARE ( n -- n*n )"], Pause(new Screen(80).Type("5 SQUARE"), ": SQUARE ( n -- n*n )  DUP * ;").Lines);
        Assert.Equal(["||> 3 2E SCALE", "    SCALE ( n1 -- n2 ) ( F: r1 -- r2 )"], Pause(new Screen(80).Type("3 2E SCALE"), ": SCALE ( n1 -- n2 ) ( F: r1 -- r2 )  2* FDUP F+ ;").Lines);
        Assert.Equal(["||> 3 2E OFFSET", "    OFFSET ( F: r1 -- r2 ) ( n -- )  Drops a count and adds one."], Pause(new Screen(80).Type("3 2E OFFSET"), ": OFFSET ( F: r1 -- r2 ) ( n -- )  DROP 1E F+ ;\n\\G Drops a count and adds one.").Lines);
    }

    [Fact]
    public void HintsAtNothingElse() {
        Assert.Equal(["||> 1 2"], Pause(new Screen(80).Type("1 2")).Lines);
        Assert.Equal(["||> ( a comment )"], Pause(new Screen(80).Type("( a comment )").Press(ConsoleKey.LeftArrow)).Lines);
        Assert.Equal(["||> BARE"], Pause(new Screen(80).Type("BARE"), ": BARE 1 ;").Lines);
        Assert.Equal(["||> FROB"], Pause(new Screen(80).Type("FROB")).Lines);
    }

    [Fact]
    public void HintsAtWhatIsOpen() {
        Assert.Equal(["...", "    Inside : SQUARE IF"], Pause(new Screen(80), ": SQUARE 1 IF").Lines);
        Assert.Equal(["... 2", "    Inside : SQUARE IF"], Pause(new Screen(80).Type("2"), ": SQUARE 1 IF").Lines);
        Assert.Equal(["... DUP", "    DUP ( x -- x x )  Copies the top item on the stack."], Pause(new Screen(80).Type("DUP"), ": SQUARE 1 IF").Lines);
    }

    [Fact]
    public void ErasesTheHintWhenTheLineIsDone() {
        var screen = new Screen(80).Type("1 DUP\r");

        Assert.Equal("1 DUP", Read(screen));
        Assert.Equal(["||> 1 DUP", ""], screen.Lines);

        screen.Type("2\u0003");
        Read(screen);

        Assert.Equal(["||> 1 DUP", "||> 2^C", ""], screen.Lines);
    }

    [Fact]
    public void PutsTheHintBelowAWrappedLine() {
        var screen = Pause(new Screen(20).Type("1 2 SWAP 3 4 5 6 7 8").Press(ConsoleKey.Home).Press(ConsoleKey.RightArrow, ConsoleModifiers.Control).Press(ConsoleKey.RightArrow, ConsoleModifiers.Control).Press(ConsoleKey.RightArrow, ConsoleModifiers.Control));

        Assert.Equal(["||> 1 2 SWAP 3 4 5 6", " 7 8", "    SWAP ( x1 x2..."], screen.Lines);
        Assert.Equal((12, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void ColorsWhatItRecognizes() {
        var screen = new Screen().Type("1 2.5E DUP FROB $FF\r");

        Read(screen);
        Assert.Contains($"{Paint("1", Role.Number)} {Paint("2.5E", Role.Number)} DUP {Paint("FROB", Role.Unknown)} {Paint("$FF", Role.Number)}", screen.Printed);

        var plain = new Screen { Colors = false }.Type("1 FROB\r");

        Read(plain);
        Assert.DoesNotMatch(@"\e\[[\d;]*m", plain.Printed);
    }

    [Fact]
    public void ColorsCommentsAndText() {
        Assert.Contains(
            $"{Paint(":", Role.Parsing)} {Paint("GREET", Role.Name)} {Paint("( -- )", Role.Comment)}  {Paint(".\"", Role.Immediate)} {Paint("Hi, you\"", Role.Text)} CR {Paint(";", Role.Immediate)} {Paint("\\ says hi", Role.Comment)}",
            Pause(new Screen(80).Type(": GREET ( -- )  .\" Hi, you\" CR ; \\ says hi")).Printed
        );
        Assert.Contains($"{Paint("S\\\"", Role.Immediate)} {Paint("a\\\"b\"", Role.Text)} {Paint("X", Role.Unknown)}", Pause(new Screen(80).Type("S\\\" a\\\"b\" X ")).Printed);
        Assert.Contains(Paint("( open", Role.Comment), Pause(new Screen(80).Type("( open")).Printed);
    }

    [Fact]
    public void ColorsNamesThatWordsParse() {
        Assert.Contains($"{Paint("SQUARE", Role.Name)} DUP * {Paint(";", Role.Immediate)} {Paint("5", Role.Number)} SQUARE", Pause(new Screen(80).Type(": SQUARE DUP * ; 5 SQUARE")).Printed);
        Assert.Contains($"{Paint("'", Role.Parsing)} {Paint("DUP", Role.Name)} {Paint("CHAR", Role.Parsing)} {Paint("A", Role.Name)} {Paint("SYNONYM", Role.Parsing)} {Paint("NEW", Role.Name)} {Paint("OLD", Role.Name)} {Paint("BIG", Role.Immediate)} {Paint("123", Role.Number)}", Pause(new Screen(80).Type("' DUP CHAR A SYNONYM NEW OLD BIG 123")).Printed);
        Assert.Contains($"{Paint("[CHAR]", Role.Immediate)} {Paint("X", Role.Name)} {Paint("[']", Role.Immediate)} {Paint("Y", Role.Name)}", Pause(new Screen(80).Type(": F [CHAR] X ['] Y ;")).Printed);
    }

    [Fact]
    public void ColorsLocals() {
        Assert.Contains($"{Paint("AREA", Role.Name)} {Paint("{:", Role.Immediate)} {Paint("w", Role.Name)} {Paint("h", Role.Name)} :}} w h * {Paint(";", Role.Immediate)}", Pause(new Screen(80).Type(": AREA {: w h :} w h * ;")).Printed);
        var body = Pause(new Screen(80).Type("a b + c "), ": F {: a b :}").Printed;

        Assert.DoesNotContain(Paint("a", Role.Unknown), body);
        Assert.DoesNotContain(Paint("b", Role.Unknown), body);
        Assert.Contains(Paint("c", Role.Unknown), body);
    }

    [Fact]
    public void ColorsNumbersInTheBaseTheLineSets() =>
        Assert.Contains($"HEX {Paint("FF", Role.Number)} DECIMAL {Paint("FF", Role.Unknown)}", Pause(new Screen(80).Type("HEX FF DECIMAL FF ")).Printed);

    [Fact]
    public void LeavesAWordBeingTypedUncolored() {
        var typing = Pause(new Screen(80).Type("1 SWA")).Printed;

        Assert.Contains($"{Paint("1", Role.Number)} SWA", typing);
        Assert.DoesNotContain(Paint("SWA", Role.Unknown), typing);

        var done = new Screen(80).Type("1 SWA\r");

        Read(done);
        Assert.Contains(Paint("SWA", Role.Unknown), done.Printed);
        Assert.Contains(Paint("SWAZ", Role.Unknown), Pause(new Screen(80).Type("1 SWAZ")).Printed);
    }

    [Fact]
    public void KeepsPastedTabs() {
        var screen = new Screen().Paste("1\tDR\r");

        Assert.Equal("1\tDR", Read(screen));
        Assert.Equal(["||> 1 DR", ""], screen.Lines);
    }

    [Fact]
    public void StopsAtControlC() {
        var screen = new Screen().Type("abc\u0003");

        Assert.Equal("", Read(screen));
        Assert.Equal(["||> abc^C", ""], screen.Lines);
    }

    [Fact]
    public void EndsAtControlD() {
        Assert.Null(Read(new Screen().Type("\u0004")));
        Assert.Equal("a", Read(new Screen().Type("ab").Press(ConsoleKey.LeftArrow).Type("\u0004\r")));
    }

    [Fact]
    public void IgnoresAltKeys() {
        Assert.Equal("ab", Read(new Screen().Type("a").Press(ConsoleKey.B, ConsoleModifiers.Alt, 'b').Type("b\r")));
        Assert.Equal("a@", Read(new Screen().Type("a").Press(ConsoleKey.Q, ConsoleModifiers.Alt | ConsoleModifiers.Control, '@').Type("\r")));
    }

    [Fact]
    public void WrapsLongLines() {
        var screen = new Screen(10).Type("0123456789abc");
        screen.Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Type("X");

        screen.Press(ConsoleKey.Home).Type("\r");

        Assert.Equal("012345678X9abc", Read(screen));
        Assert.Equal(["||> 012345", "678X9abc", ""], screen.Lines);
    }

    [Fact]
    public void WrapsAfterThePrompt() {
        var screen = Pause(new Screen(10).Type("0123456789"));

        Assert.Equal(["||> 012345", "6789"], screen.Lines);
        Assert.Equal((4, 1), (screen.Column, screen.Row));
    }

    [Fact]
    public void KeepsTheCursorAtTheEdgeOfAWrappedLine() {
        var screen = Pause(new Screen(10).Type("012345").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.RightArrow).Type("a").Press(ConsoleKey.Backspace));

        Assert.Equal(["||> 012345", ""], screen.Lines);
        Assert.Equal((0, 1), (screen.Column, screen.Row));
    }

    [Fact]
    public void ErasesWhatWasDeleted() {
        var screen = Pause(new Screen(10).Type("0123456789abcdefghij").Press(ConsoleKey.Home).Type("\u000b"));

        Assert.Equal(["||>"], screen.Lines);
        Assert.Equal((4, 0), (screen.Column, screen.Row));
    }
}

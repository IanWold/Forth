namespace Forth.Tests;

public class LineEditorTests {
    private static readonly string[] Names = ["2DROP", "2DUP", "DROP", "DUP", "DUPLICATE"];

    private static Completion Complete(string line, int cursor) {
        var start = cursor;
        while (start > 0 && line[start - 1] > ' ') {
            start--;
        }

        var prefix = line[start..cursor];
        return new(start, [.. Names.Where(name => prefix.Length > 0 && name.StartsWith(prefix)).Select(name => new Candidate(name, $"( {name} )"))]);
    }

    private static string? Read(Screen screen) =>
        new LineEditor(screen, Complete).ReadLine(out _);

    private static Annotation Hinted(string line, int cursor) =>
        new(line.Length > 2 ? [new Mark(0, 1, Role.Number), new Mark(2, line.Length, Role.Unknown)] : [], line.Length > 0 ? $"about {line}" : "");

    private static Screen Pause(Screen screen, Func<string, int, Annotation>? annotate = null) {
        Assert.Throws<InvalidOperationException>(() => new LineEditor(screen, Complete, annotate: annotate).ReadLine(out _));
        return screen;
    }

    [Fact]
    public void ReadsALine() {
        var screen = new Screen().Type("1 2 +\r");

        Assert.Equal("1 2 +", Read(screen));
        Assert.Equal(["1 2 +"], screen.Lines);
        Assert.Equal((5, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void InsertsWhereTheCursorIs() {
        var screen = new Screen().Type("3 4 5").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Type("9\r");

        Assert.Equal("3 94 5", Read(screen));
        Assert.Equal(["3 94 5"], screen.Lines);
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
        Assert.Equal(["ad"], screen.Lines);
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
        Assert.Equal("a", Read(new Screen().Type("ae\u0301").Press(ConsoleKey.LeftArrow).Type("\u000b\r")));
    }

    [Fact]
    public void RemembersEarlierLines() {
        var screen = new Screen();
        var editor = new LineEditor(screen, Complete);

        screen.Type("first\r");
        editor.ReadLine(out _);

        screen.Type("second\r");
        editor.ReadLine(out _);

        screen.Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Type("\r");
        Assert.Equal("first", editor.ReadLine(out _));

        screen.Type("draft").Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Type("\r");
        Assert.Equal("draft", editor.ReadLine(out _));

        screen.Press(ConsoleKey.UpArrow).Type("!\r");
        Assert.Equal("draft!", editor.ReadLine(out _));
    }

    [Fact]
    public void SkipsRepeatsAndBlankLinesInHistory() {
        var screen = new Screen();
        var editor = new LineEditor(screen, Complete);

        foreach (var line in new[] { "one", "two", "two", "  " }) {
            screen.Type($"{line}\r");
            editor.ReadLine(out _);
        }

        screen.Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Type("\r");
        Assert.Equal("one", editor.ReadLine(out _));
    }

    [Fact]
    public void CompletesTheOnlyMatch() {
        Assert.Equal("DROP ", Read(new Screen().Type("DR\t\r")));
        Assert.Equal("1 DROP 2", Read(new Screen().Type("1 DR 2").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Type("\t\r")));
    }

    [Fact]
    public void CompletesAsFarAsTheMatchesAgree() {
        Assert.Equal("DUP", Read(new Screen().Type("DU\t\r")));
    }

    [Fact]
    public void ShowsTheMatchesInAMenu() {
        var screen = Pause(new Screen().Type("1 2D\t"));

        Assert.Equal(["1 2D", "  2DROP  ( 2DROP )", "  2DUP   ( 2DUP )"], screen.Lines);
        Assert.Equal((4, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void TabMovesThroughTheMenu() {
        var screen = Pause(new Screen().Type("1 2D\t\t"));

        Assert.Equal(["1 2DROP", "› 2DROP  ( 2DROP )", "  2DUP   ( 2DUP )"], screen.Lines);
        Assert.Equal("1 2DROP", Read(new Screen().Type("1 2D\t\t\t\t\r\r"))!.TrimEnd());
        Assert.Equal("1 2DUP", Read(new Screen().Type("1 2D\t\t\t\r\r"))!.TrimEnd());
    }

    [Fact]
    public void ShiftTabAndTheArrowsMoveBothWays() {
        Assert.Equal("2DUP ", Read(new Screen().Type("2D\t").Press(ConsoleKey.Tab, ConsoleModifiers.Shift).Type("\r\r")));
        Assert.Equal("2DROP ", Read(new Screen().Type("2D\t").Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.UpArrow).Type("\r\r")));
    }

    [Fact]
    public void EnterTakesTheChoiceWithoutRunningTheLine() {
        var screen = new Screen().Type("1 2D\t\t\r");

        Pause(screen);
        Assert.Equal(["1 2DROP"], screen.Lines);
    }

    [Fact]
    public void EnterWithoutAChoiceRunsTheLine() {
        var screen = new Screen().Type("1 2D\t\r");

        Assert.Equal("1 2D", Read(screen));
        Assert.Equal(["1 2D"], screen.Lines);
    }

    [Fact]
    public void EscapePutsBackWhatWasTyped() =>
        Assert.Equal("1 2D", Read(new Screen().Type("1 2D\t\t\t").Press(ConsoleKey.Escape).Type("\r")));

    [Fact]
    public void TypingNarrowsTheMenu() {
        var screen = Pause(new Screen().Type("DU\t\tL"));

        Assert.Equal(["DUPL", "  DUPLICATE  ( DUPLICATE )"], screen.Lines);
        Assert.Equal("DUPLICATE ", Read(new Screen().Type("DU\t\tL\t\r")));
        Assert.Equal(["D", "  DROP       ( DROP )", "  DUP        ( DUP )", "  DUPLICATE  ( DUPLICATE )"], Pause(new Screen().Type("DU\t\t\b\b")).Lines);
        Assert.Equal([""], Pause(new Screen().Type("DU\t\t\b\b\b")).Lines);
    }

    [Fact]
    public void TypingAfterAChoiceKeepsIt() =>
        Assert.Equal("2DROP 5", Read(new Screen().Type("2D\t\t 5\r")));

    [Fact]
    public void ScrollsALongMenu() {
        var candidates = Enumerable.Range(1, 10).Select(number => new Candidate($"W{number}")).ToList();
        var screen = new Screen(40, 8).Type("W\t");
        var editor = new LineEditor(screen, (line, cursor) => new(0, candidates));

        Assert.Throws<InvalidOperationException>(() => editor.ReadLine(out _));
        Assert.Equal(["W", "  W1", "  W2", "  W3", "  W4", "  W5", "  W6", "  1-6 of 10"], screen.Lines);
    }

    [Fact]
    public void KeepsTheChoiceInView() {
        var candidates = Enumerable.Range(1, 10).Select(number => new Candidate($"W{number}")).ToList();
        var screen = new Screen(40, 8).Type("W\t\t\t\t\t\t\t\t");

        Assert.Throws<InvalidOperationException>(() => new LineEditor(screen, (line, cursor) => new(0, candidates)).ReadLine(out _));
        Assert.Equal(["W7", "  W2", "  W3", "  W4", "  W5", "  W6", "› W7", "  2-7 of 10"], screen.Lines);
    }

    [Fact]
    public void ShowsAHintBelowTheLine() {
        var screen = Pause(new Screen().Type("1 DUP"), Hinted);

        Assert.Equal(["1 DUP", "about 1 DUP"], screen.Lines);
        Assert.Equal((5, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void ErasesTheHintWhenTheLineIsDone() {
        var screen = new Screen().Type("1 DUP\r");

        Assert.Equal("1 DUP", new LineEditor(screen, Complete, annotate: Hinted).ReadLine(out _));
        Assert.Equal(["1 DUP"], screen.Lines);

        screen.Write("\r\n");
        screen.Type("2\u0003");
        new LineEditor(screen, Complete, annotate: Hinted).ReadLine(out _);
        Assert.Equal(["1 DUP", "2^C"], screen.Lines);
    }

    [Fact]
    public void PutsTheHintBelowAWrappedLine() {
        var screen = Pause(new Screen(10).Type("0123456789ab").Press(ConsoleKey.Home), Hinted);

        Assert.Equal(["0123456789", "ab", "about ..."], screen.Lines);
        Assert.Equal((0, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void ShowsThePromptBeforeTheLine() {
        var screen = new Screen();
        var editor = new LineEditor(screen, Complete) { Prompt = ("||> ", Role.Prompt) };

        Assert.Throws<InvalidOperationException>(() => editor.ReadLine(out _));
        Assert.Equal(["||>"], screen.Lines);
        Assert.Equal((4, 0), (screen.Column, screen.Row));

        screen.Type("1 2").Press(ConsoleKey.LeftArrow);
        Assert.Throws<InvalidOperationException>(() => editor.ReadLine(out _));
        Assert.Equal(["||> 1 2"], screen.Lines);
        Assert.Equal((6, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void WrapsAfterThePrompt() {
        var screen = new Screen(10).Type("0123456789");
        var editor = new LineEditor(screen, Complete) { Prompt = ("||> ", Role.Prompt) };

        Assert.Throws<InvalidOperationException>(() => editor.ReadLine(out _));
        Assert.Equal(["||> 012345", "6789"], screen.Lines);
        Assert.Equal((4, 1), (screen.Column, screen.Row));
    }

    [Fact]
    public void PutsTheFooterUnderTheLine() {
        var screen = new Screen().Type("1 2D\t");
        var editor = new LineEditor(screen, Complete, annotate: Hinted) { Prompt = ("||> ", Role.Prompt) };

        Assert.Throws<InvalidOperationException>(() => editor.ReadLine(out _));
        Assert.Equal(["||> 1 2D", "      2DROP  ( 2DROP )", "      2DUP   ( 2DUP )"], screen.Lines);

        screen.Type("\u0015D");
        Assert.Throws<InvalidOperationException>(() => editor.ReadLine(out _));
        Assert.Equal(["||> D", "    about D"], screen.Lines);
    }

    [Fact]
    public void ColorsThePrompt() {
        var screen = new Screen().Type("\r");

        new LineEditor(screen, Complete) { Prompt = ("||> ", Role.Prompt) }.ReadLine(out _);
        Assert.Contains(Theme.Paint("||> ", Role.Prompt), screen.Printed);
    }

    [Fact]
    public void ColorsTheMarks() {
        var screen = new Screen().Type("1 FROB\r");

        new LineEditor(screen, Complete, annotate: Hinted).ReadLine(out _);
        Assert.Contains($"{Theme.Paint("1", Role.Number)} \e[97;41mFROB\e[0m", screen.Printed);
        Assert.Contains(Theme.Paint("about 1 FROB", Role.Faint), screen.Printed);

        var plain = new Screen { Colors = false }.Type("1 FROB\r");

        new LineEditor(plain, Complete, annotate: Hinted).ReadLine(out _);
        Assert.DoesNotMatch(@"\e\[[\d;]*m", plain.Printed);
    }

    [Fact]
    public void KeepsPastedTabs() {
        var screen = new Screen().Paste("1\tDR\r");

        Assert.Equal("1\tDR", Read(screen));
        Assert.Equal(["1 DR"], screen.Lines);
    }

    [Fact]
    public void StopsAtControlC() {
        var screen = new Screen().Type("abc\u0003");

        Assert.Null(new LineEditor(screen, Complete).ReadLine(out var interrupted));
        Assert.True(interrupted);
        Assert.Equal(["abc^C"], screen.Lines);
    }

    [Fact]
    public void EndsAtControlD() {
        Assert.Null(new LineEditor(new Screen().Type("\u0004"), Complete).ReadLine(out var interrupted));
        Assert.False(interrupted);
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
        Assert.Equal(["012345678X", "9abc"], screen.Lines);
        Assert.Equal((4, 1), (screen.Column, screen.Row));
    }

    [Fact]
    public void KeepsTheCursorAtTheEdgeOfAWrappedLine() {
        var screen = new Screen(10).Type("0123456789").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.RightArrow).Type("a").Press(ConsoleKey.Backspace).Type("\r");

        Assert.Equal("0123456789", Read(screen));
        Assert.Equal(["0123456789", ""], screen.Lines);
        Assert.Equal((0, 1), (screen.Column, screen.Row));
    }

    [Fact]
    public void ErasesWhatWasDeleted() {
        var screen = new Screen(10).Type("0123456789abcdefghij").Press(ConsoleKey.Home).Type("\u000b").Press(ConsoleKey.Escape);

        Assert.Throws<InvalidOperationException>(() => Read(screen));
        Assert.Equal([""], screen.Lines);
        Assert.Equal((0, 0), (screen.Column, screen.Row));
    }

    [Fact]
    public void PointsUnderAWord() {
        Assert.Equal(["      ^"], LineEditor.Point("1 2 + + +", 6, 80, repeat: false));
        Assert.Equal(["1 2 + + +", "      ^"], LineEditor.Point("1 2 + + +", 6, 80, repeat: true));
        Assert.Equal(["    ^^^^"], LineEditor.Point("1 2 SWAP", 4, 80, repeat: false));
        Assert.Equal(["1 2 SWAP", "    ^^^^"], LineEditor.Point("1\t2 SWAP", 4, 80, repeat: true));
    }

    [Fact]
    public void DoesNotPointAtALoneWord() {
        Assert.Empty(LineEditor.Point("NONSENSE", 0, 80, repeat: true));
        Assert.Empty(LineEditor.Point("  NONSENSE  ", 2, 80, repeat: true));
    }

    [Fact]
    public void ShortensLongLinesToPoint() {
        var line = $"{new string('x', 50)} FOO {new string('y', 50)}";

        Assert.Equal(2, LineEditor.Point(line, 51, 40, repeat: false).Length);

        var (excerpt, caret) = LineEditor.Point(line, 51, 40, repeat: false) is [var first, var second] ? (first, second) : ("", "");

        Assert.StartsWith("...", excerpt);
        Assert.EndsWith("...", excerpt);
        Assert.True(excerpt.Length < 40);
        Assert.Equal(excerpt.IndexOf("FOO"), caret.IndexOf('^'));
        Assert.Equal("^^^", caret.Trim());
    }

    [Fact]
    public void ShowsWhatTasksPrintAboveTheLine() {
        var screen = new Screen(width: 10).Paste("0123456789ab").Type("\r");
        var printed = new Queue<string>(["tick\n", "tock"]);
        var editor = new LineEditor(screen, Complete, () => new(printed.TryDequeue(out var text) ? text : "", Busy: printed.Count > 0, Interrupted: false));

        Assert.Equal("0123456789ab", editor.ReadLine(out _));
        Assert.Equal(["tick", "tock", "0123456789", "ab"], screen.Lines);
    }

    [Fact]
    public void StopsWhenInterruptedWhileWaiting() {
        var screen = new Screen().Type("x");
        var editor = new LineEditor(screen, Complete, () => new("", Busy: true, Interrupted: true));

        Assert.Null(editor.ReadLine(out var interrupted));
        Assert.True(interrupted);
        Assert.Equal(["^C"], screen.Lines);
    }

    [Fact]
    public void MeasuresWideCharacters() {
        Assert.Equal(4, LineEditor.Width("ab漢", 0, 3));
        Assert.Equal(3, LineEditor.Width("a😀", 0, 3));
        Assert.Equal(2, LineEditor.Width("ae\u0301", 0, 3));
    }
}

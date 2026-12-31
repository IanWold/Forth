using System.Text;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class Screen(int width = 40, int height = 24) : ITerminal {
    private readonly Queue<(ConsoleKeyInfo Key, bool Pasted)> keys = new();
    private readonly List<StringBuilder> rows = [new()];
    private readonly StringBuilder printed = new();
    private bool pending;

    public int Width => width;
    public int Height => height;
    public int Column { get; private set; }
    public int Row { get; private set; }
    public bool KeyAvailable => keys.TryPeek(out var next) && next.Pasted;
    public bool Colors { get; init; } = true;

    public string[] Lines => [.. rows.Select(row => row.ToString().TrimEnd())];

    public string Printed {
        get {
            lock (printed) {
                return printed.ToString();
            }
        }
    }

    public TextWriter Writer => new Forwarder(this);

    public Screen Type(string text) =>
        Enqueue(text, pasted: false);

    public Screen Paste(string text) =>
        Enqueue(text, pasted: true);

    public Screen Press(ConsoleKey key, ConsoleModifiers modifiers = 0, char character = '\0') {
        keys.Enqueue((new ConsoleKeyInfo(character, key, modifiers.HasFlag(ConsoleModifiers.Shift), modifiers.HasFlag(ConsoleModifiers.Alt), modifiers.HasFlag(ConsoleModifiers.Control)), false));
        return this;
    }

    public ConsoleKeyInfo ReadKey() =>
        keys.TryDequeue(out var next) ? next.Key : throw new InvalidOperationException("Ran out of keys.");

    public async Task Shows(string expected) {
        while (!Printed.Contains(expected)) {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    public void Write(string text) {
        lock (printed) {
            printed.Append(text);
        }

        for (var i = 0; i < text.Length; i++) {
            switch (text[i]) {
                case '\e':
                    var match = Escape().Match(text, i);
                    var count = int.TryParse(match.Groups["count"].Value, out var number) ? number : 1;

                    switch (match.Groups["command"].Value) {
                        case "A":
                            Row = Math.Max(0, Row - count);
                            break;
                        case "C":
                            Column = Math.Min(width - 1, Column + count);
                            break;
                        case "H":
                            (Row, Column) = (0, 0);
                            break;
                        case "J":
                            Erase();
                            break;
                    }

                    pending &= match.Groups["command"].Value is "m" or "h" or "l";
                    i += match.Length - 1;
                    break;

                case '\r':
                    Column = 0;
                    pending = false;
                    break;

                case '\n':
                    MoveDown();
                    break;

                default:
                    Put(text[i]);
                    break;
            }
        }
    }

    private Screen Enqueue(string text, bool pasted) {
        foreach (var character in text) {
            var key = character switch {
                '\r' => ConsoleKey.Enter,
                '\t' => ConsoleKey.Tab,
                '\b' => ConsoleKey.Backspace,
                _ => default,
            };

            keys.Enqueue((new ConsoleKeyInfo(character, key, false, false, character < ' ' && key == default), pasted));
        }

        return this;
    }

    private void Put(char character) {
        if (pending) {
            Column = 0;
            MoveDown();
        }

        var row = rows[Row];
        row.Append(' ', Math.Max(0, Column + 1 - row.Length));
        row[Column] = character;

        if (Column == width - 1) {
            pending = true;
        }
        else {
            Column++;
        }
    }

    private void MoveDown() {
        Row++;
        pending = false;

        while (rows.Count <= Row) {
            rows.Add(new());
        }
    }

    private void Erase() {
        var row = rows[Row];
        row.Length = Math.Min(row.Length, Column);
        rows.RemoveRange(Row + 1, rows.Count - Row - 1);
    }

    [GeneratedRegex(@"\G\e\[(?<count>[?\d;]*)(?<command>[A-Za-z])")]
    private static partial Regex Escape();

    private class Forwarder : TextWriter {
        private readonly Screen screen;

        public Forwarder(Screen screen) {
            this.screen = screen;
            NewLine = "\r\n";
        }

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value) =>
            screen.Write(value.ToString());

        public override void Write(string? value) =>
            screen.Write(value ?? "");

        public override void Write(ReadOnlySpan<char> buffer) =>
            screen.Write(buffer.ToString());
    }
}

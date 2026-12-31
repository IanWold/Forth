using System.Text;

namespace Forth.Tests;

public class Transcript : TextWriter {
    private readonly StringBuilder text = new();

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value) {
        lock (text) {
            text.Append(value);
        }
    }

    public override void Write(ReadOnlySpan<char> buffer) {
        lock (text) {
            text.Append(buffer);
        }
    }

    public override string ToString() {
        lock (text) {
            return text.ToString();
        }
    }

    public async Task Shows(string expected) {
        while (!ToString().Contains(expected)) {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }
}

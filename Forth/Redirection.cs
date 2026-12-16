using System.Text;

namespace Forth;

public class Redirection(State state, Channel? channel = null) {
    private readonly StringBuilder? text = channel is null ? new() : null;
    private bool midLine;

    public Error? Failure { get; private set; }

    public string Text => text?.ToString() ?? "";

    public void Write(ReadOnlySpan<char> chars) {
        if (chars.IsEmpty) {
            return;
        }

        midLine = chars[^1] != '\n';

        if (text is not null) {
            text.Append(chars);
            return;
        }

        if (Failure is not null) {
            return;
        }

        Span<long> codes = stackalloc long[256];
        var count = 0;

        try {
            while (!chars.IsEmpty) {
                Rune.DecodeFromUtf16(chars, out var rune, out var used);
                codes[count++] = rune.Value;
                chars = chars[used..];

                if (count == codes.Length) {
                    channel!.Write(codes);
                    count = 0;
                }
            }

            channel!.Write(codes[..count]);
        }
        catch (Interruption interruption) {
            Failure = interruption.Error;

            if (interruption.Error.Code == Errors.UserInterrupt) {
                state.Press();
            }
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException or ObjectDisposedException) {
            Failure = new Error(Errors.FileError, $"Unable to write to the file: {exception.Message}");
        }
    }

    public void EndLine() {
        if (midLine) {
            Write("\n");
        }
    }
}

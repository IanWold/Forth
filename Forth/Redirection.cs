using System.Text;

namespace Forth;

public class Redirection(State state, Fid? file = null) {
    private readonly StringBuilder? text = file is null ? new() : null;
    private readonly Redirection? outer = state.Output.Redirect;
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
        var output = state.Output;
        var redirect = output.Redirect;

        output.Redirect = outer;

        try {
            while (!chars.IsEmpty) {
                Rune.DecodeFromUtf16(chars, out var rune, out var used);
                codes[count++] = rune.Value;
                chars = chars[used..];

                if (count == codes.Length) {
                    file!.Write(codes);
                    count = 0;
                }
            }

            file!.Write(codes[..count]);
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
        finally {
            output.Redirect = redirect;
        }
    }

    public void EndLine() {
        if (midLine) {
            Write("\n");
        }
    }
}

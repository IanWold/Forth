using System.Text;

namespace Forth;

internal class InputStream(Input input) : ReadOnlyStream(() => { }) {
    private readonly byte[] pending = new byte[4];
    private int start;
    private int end;

    public override int Read(Span<byte> output) {
        var count = 0;

        while (count < output.Length) {
            if (start < end) {
                output[count++] = pending[start++];
                continue;
            }

            if (count > 0 && input.Ready is not true) {
                break;
            }

            var code = input.ReadCode();

            if (code < 0) {
                break;
            }

            start = 0;
            end = (code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code) ? new Rune((int)code) : Rune.ReplacementChar).EncodeToUtf8(pending);
        }

        return count;
    }
}

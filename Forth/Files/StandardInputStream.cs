namespace Forth;

internal class StandardInputStream(Stream inner) : ReadOnlyStream(inner.Dispose) {
    public override int Read(Span<byte> buffer) {
        Input.Blocking = true;

        try {
            return inner.Read(buffer);
        }
        finally {
            Input.Blocking = false;
        }
    }
}

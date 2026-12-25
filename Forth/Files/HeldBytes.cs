namespace Forth;

internal class HeldBytes : IDisposable {
    public const int Limit = 1 << 24;

    private MemoryStream memory = new();
    private FileStream? spilled;

    public long Length => spilled?.Length ?? memory.Length;

    public void Write(ReadOnlySpan<byte> bytes) {
        if (spilled is null && memory.Length + bytes.Length > Limit) {
            spilled = TemporaryFiles.Spill();
            spilled.Write(memory.GetBuffer().AsSpan(0, (int)memory.Length));
            memory = new MemoryStream();
        }

        if (spilled is null) {
            memory.Write(bytes);
        }
        else {
            spilled.Write(bytes);
        }
    }

    public void CopyTo(Action<ReadOnlySpan<byte>> output, Action check) {
        if (spilled is null) {
            output(memory.GetBuffer().AsSpan(0, (int)memory.Length));
            return;
        }

        var buffer = new byte[1 << 16];

        spilled.Position = 0;

        for (var read = spilled.Read(buffer); read > 0; read = spilled.Read(buffer)) {
            check();
            output(buffer.AsSpan(0, read));
        }
    }

    public void Dispose() {
        spilled?.Dispose();
        memory.Dispose();
    }
}

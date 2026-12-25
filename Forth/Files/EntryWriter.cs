namespace Forth;

internal class EntryWriter(WritingSystem system, ArchiveEntry entry) : Stream {
    private HeldBytes? arriving;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => !entry.Ended;

    public override long Length =>
        Math.Max(entry.Declared ?? 0, entry.Written + (arriving?.Length ?? 0));

    public override long Position {
        get => entry.Written + (arriving?.Length ?? 0);
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer) {
        Arrive();
        system.Write(entry, buffer);
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) {
        Hold(buffer.AsSpan(offset, count));
        return Task.CompletedTask;
    }

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) {
        Hold(buffer.Span);
        return ValueTask.CompletedTask;
    }

    public override void Flush() {
        Arrive();
        system.Flush(entry);
    }

    public override Task FlushAsync(CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public override void SetLength(long value) {
        Arrive();
        system.Declare(entry, value);
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    protected override void Dispose(bool disposing) {
        if (disposing && !entry.Ended) {
            try {
                Arrive();
            }
            finally {
                system.Close(entry);
            }
        }

        base.Dispose(disposing);
    }

    private void Hold(ReadOnlySpan<byte> bytes) {
        if (entry.Ended) {
            throw new IOException($"Requires {entry.Name} to be open, but it's been closed.");
        }

        (arriving ??= new HeldBytes()).Write(bytes);
    }

    private void Arrive() {
        if (arriving is null) {
            return;
        }

        var held = arriving;
        arriving = null;

        using (held) {
            system.Write(entry, held);
        }
    }
}

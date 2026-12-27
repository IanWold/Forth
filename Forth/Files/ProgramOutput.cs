using System.Text;

namespace Forth;

internal class ProgramOutput : Stream {
    private const int Capacity = 1 << 16;
    private const int Chunk = 4096;

    private readonly Stream source;
    private readonly ProgramStream program;
    private readonly Lock gate = new();
    private byte[] data = new byte[Capacity + Chunk];
    private Decoder? decoder;
    private char[]? text;
    private int start;
    private int end;
    private bool ended;
    private bool closed;
    private bool lifted;
    private TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource? room;

    public ProgramOutput(Stream source, ProgramStream program) {
        this.source = source;
        this.program = program;

        _ = Pump();
    }

    public override bool CanRead => true;

    public override bool CanWrite => false;

    public override bool CanSeek => false;

    public override long Length =>
        throw new NotSupportedException();

    public override long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> destination) {
        program.Share();

        while (true) {
            Task waiting;

            lock (gate) {
                if (start < end) {
                    var count = Math.Min(destination.Length, end - start);

                    data.AsSpan(start, count).CopyTo(destination);
                    start += count;

                    if (start == end && data.Length > Capacity + Chunk) {
                        data = new byte[Capacity + Chunk];
                        start = end = 0;
                    }

                    Free();

                    return count;
                }

                if (ended) {
                    return 0;
                }

                waiting = Arrival();
            }

            program.Await(waiting);
        }
    }

    public Task Arrived() {
        lock (gate) {
            return start < end || ended ? Task.CompletedTask : Arrival();
        }
    }

    public void Lift(bool on) {
        lock (gate) {
            lifted = on;
            Free();
        }
    }

    public bool Forward(Output output) {
        ReadOnlySpan<char> forwarded;
        bool finished;

        lock (gate) {
            finished = ended;

            if (start == end && !finished) {
                return false;
            }

            decoder ??= new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetDecoder();

            if (text is null || text.Length < end - start + 4) {
                text = new char[Math.Max(end - start, Capacity + Chunk) + 4];
            }

            var count = decoder.GetChars(data.AsSpan(start, end - start), text, flush: finished);

            forwarded = text.AsSpan(0, count);
            start = end = 0;

            Free();
        }

        output.Write(forwarded);

        return finished;
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    protected override void Dispose(bool disposing) {
        if (disposing) {
            lock (gate) {
                closed = true;
                Free();
            }

            source.Dispose();
        }

        base.Dispose(disposing);
    }

    private Task Arrival() {
        if (arrived.Task.IsCompleted) {
            arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        return arrived.Task;
    }

    private void Free() {
        room?.TrySetResult();
        room = null;
    }

    private async Task Pump() {
        var chunk = new byte[Chunk];

        try {
            while (true) {
                Task? full = null;

                lock (gate) {
                    if (closed) {
                        break;
                    }

                    if (end - start >= Capacity && !lifted) {
                        full = (room ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
                    }
                }

                if (full is not null) {
                    await full;
                    continue;
                }

                var count = await source.ReadAsync(chunk);

                if (count == 0) {
                    break;
                }

                lock (gate) {
                    if (end + count > data.Length) {
                        data.AsSpan(start, end - start).CopyTo(data);

                        end -= start;
                        start = 0;
                    }

                    if (end + count > data.Length) {
                        Array.Resize(ref data, data.Length * 2);
                    }

                    chunk.AsSpan(0, count).CopyTo(data.AsSpan(end));

                    end += count;
                    
                    arrived.TrySetResult();
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException) {
        }
        finally {
            lock (gate) {
                ended = true;
                arrived.TrySetResult();
            }
        }
    }
}

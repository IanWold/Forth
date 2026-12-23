using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Forth;

internal class ProgramStream : Stream {
    private readonly Process process;
    private readonly Scheduler scheduler;
    private readonly bool reading;
    private readonly Lock gate = new();
    private readonly Stream? output;
    private Stream? input;
    private byte[] data = new byte[4096];
    private int start;
    private int end;
    private bool ended;
    private TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ProgramStream(Process process, Scheduler scheduler, bool reading, bool writing) {
        this.process = process;
        this.scheduler = scheduler;
        this.reading = reading;
        input = writing ? process.StandardInput.BaseStream : null;
        output = process.StartInfo.RedirectStandardOutput ? process.StandardOutput.BaseStream : null;
        ended = output is null;

        if (output is not null) {
            _ = Pump(output);
        }
    }

    public override bool CanRead => reading;

    public override bool CanWrite => input is not null;

    public override bool CanSeek => false;

    public override long Length =>
        throw new NotSupportedException();

    public override long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public static void Stop(Process process) {
        try {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or NotSupportedException) {
        }
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> destination) {
        if (!reading) {
            throw new NotSupportedException();
        }

        while (true) {
            Task waiting;

            lock (gate) {
                if (start < end) {
                    var count = Math.Min(destination.Length, end - start);

                    data.AsSpan(start, count).CopyTo(destination);
                    start += count;

                    return count;
                }

                if (ended) {
                    return 0;
                }

                waiting = Arrival();
            }

            Await(waiting);
        }
    }

    public override void Write(byte[] buffer, int offset, int count) {
        if (input is null) {
            throw new NotSupportedException();
        }

        using var cancel = new CancellationTokenSource();
        var write = input.WriteAsync(buffer, offset, count, cancel.Token);

        Await(write, cancel);
        write.GetAwaiter().GetResult();
    }

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    public void CloseInput() {
        input?.Dispose();
        input = null;
    }

    public string Drain() {
        while (true) {
            Task waiting;

            lock (gate) {
                if (ended) {
                    var text = Encoding.UTF8.GetString(data, start, end - start);
                    start = end = 0;

                    return text;
                }

                waiting = Arrival();
            }

            Await(waiting);
        }
    }

    public int Finish() {
        CloseInput();
        output?.Dispose();
        Await(process.WaitForExitAsync());

        return process.ExitCode;
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            CloseInput();
            output?.Dispose();
            process.Dispose();
        }

        base.Dispose(disposing);
    }

    private Task Arrival() {
        if (arrived.Task.IsCompleted) {
            arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        return arrived.Task;
    }

    private void Await(Task task, CancellationTokenSource? cancel = null) {
        if (scheduler.Await(task, waits: "waits for a program") is Error error) {
            cancel?.Cancel();
            Stop(process);
            throw new Interruption(error);
        }
    }

    private async Task Pump(Stream stream) {
        var chunk = new byte[4096];

        try {
            for (var count = await stream.ReadAsync(chunk); count > 0; count = await stream.ReadAsync(chunk)) {
                lock (gate) {
                    if (end + count > data.Length) {
                        if (start > 0) {
                            data.AsSpan(start, end - start).CopyTo(data);
                            end -= start;
                            start = 0;
                        }

                        if (end + count > data.Length) {
                            Array.Resize(ref data, Math.Max(data.Length * 2, end + count));
                        }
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

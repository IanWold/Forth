using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Forth;

internal class ProgramStream : Stream {
    public const int Stopped = 137;

    private const int Terminated = 143;

    private readonly Process process;
    private readonly State state;
    private readonly bool reading;
    private readonly bool echoes;
    private readonly bool shares;
    private readonly ProgramOutput? output;
    private Stream? input;
    private bool stopped;
    private bool terminated;

    public ProgramStream(Process process, State state, bool reading, bool writing) {
        this.process = process;
        this.state = state;
        this.reading = reading;
        input = writing ? process.StandardInput.BaseStream : null;
        output = process.StartInfo.RedirectStandardOutput ? new ProgramOutput(process.StandardOutput.BaseStream, this) : null;
        Errors = process.StartInfo.RedirectStandardError ? new ProgramOutput(process.StandardError.BaseStream, this) : null;
        echoes = !reading && output is not null;
        shares = !reading && output is null;
    }

    public ProgramOutput? Errors { get; }

    public int Status =>
        stopped ? Stopped : terminated ? Terminated : process.ExitCode;

    public override bool CanRead => reading;

    public override bool CanWrite => input is not null;

    public override bool CanSeek => false;

    public override long Length =>
        throw new NotSupportedException();

    public override long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public static void Kill(Process process) {
        try {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or NotSupportedException) {
        }
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> destination) =>
        reading ? output!.Read(destination) : throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) {
        if (input is null) {
            throw new NotSupportedException();
        }

        Interrupt(state.Scheduler.Stops());

        if (shares) {
            state.Output.Flush();
        }

        using var cancel = new CancellationTokenSource();
        var write = input.WriteAsync(buffer, offset, count, cancel.Token);

        if (write.IsCompleted) {
            Forward();
            write.GetAwaiter().GetResult();
            return;
        }

        Lift(true);

        try {
            while (echoes && !write.IsCompleted && !output!.Forward(state.Output)) {
                Await(Task.WhenAny(write, output.Arrived()), cancel);
            }

            Await(write, cancel);
        }
        finally {
            Lift(false);
        }

        Forward();
        write.GetAwaiter().GetResult();
    }

    private void Lift(bool on) {
        if (reading) {
            output!.Lift(on);
        }

        Errors?.Lift(on);
    }

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    public void CloseInput() {
        if (shares) {
            state.Output.Flush();
        }

        input?.Dispose();
        input = null;
        Forward();
    }

    public void Forward() {
        if (echoes) {
            output!.Forward(state.Output);
        }
    }

    public void Stop() {
        if (Ended) {
            return;
        }

        stopped = true;
        Kill(process);
    }

    public void Terminate() {
        if (Ended) {
            return;
        }

        try {
            if (OperatingSystem.IsWindows()) {
                terminated = true;
                process.Kill();
            }
            else {
                process.Signal(PosixSignal.SIGTERM);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or PlatformNotSupportedException) {
        }
    }

    public int Finish() {
        if (shares) {
            state.Output.Flush();
        }

        input?.Dispose();
        input = null;

        if (echoes) {
            while (!output!.Forward(state.Output)) {
                Await(output.Arrived());
            }
        }

        output?.Dispose();
        Await(process.WaitForExitAsync());
        Errors?.Dispose();

        return Status;
    }

    public void Share() =>
        Interrupt(state.Scheduler.Share());

    private void Interrupt(Result result) {
        if (result is Error error) {
            Stop();
            throw new Interruption(error);
        }
    }

    public void Await(Task task, CancellationTokenSource? cancel = null) {
        if (state.Scheduler.Await(task, waits: "waits for a program") is Error error) {
            cancel?.Cancel();
            Stop();
            throw new Interruption(error);
        }
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            input?.Dispose();

            input = null;
            
            output?.Dispose();
            Errors?.Dispose();
            process.Dispose();
        }

        base.Dispose(disposing);
    }

    private bool Ended {
        get {
            try {
                return process.HasExited;
            }
            catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or NotSupportedException) {
                return true;
            }
        }
    }
}

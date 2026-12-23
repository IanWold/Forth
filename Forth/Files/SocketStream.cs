using System.Net.Sockets;

namespace Forth;

internal class SocketStream(Socket socket, Scheduler scheduler) : NetworkStream(socket, ownsSocket: true) {
    public override int Read(byte[] buffer, int offset, int count) {
        using var cancel = new CancellationTokenSource();
        var read = ReadAsync(buffer, offset, count, cancel.Token);

        Await(read, cancel);

        return read.GetAwaiter().GetResult();
    }

    public override void Write(byte[] buffer, int offset, int count) {
        using var cancel = new CancellationTokenSource();
        var write = WriteAsync(buffer, offset, count, cancel.Token);

        Await(write, cancel);
        write.GetAwaiter().GetResult();
    }

    private void Await(Task task, CancellationTokenSource cancel) {
        if (scheduler.Await(task, waits: "waits for the network") is Error error) {
            cancel.Cancel();
            throw new Interruption(error);
        }
    }
}

using System.Net;
using System.Net.Sockets;

namespace Forth;

internal class SocketStream(Socket socket, Scheduler scheduler) : NetworkStream(socket, ownsSocket: true) {
    public long Timeout { get; set; }

    public EndPoint? Peer =>
        Socket.RemoteEndPoint;

    public override int Read(byte[] buffer, int offset, int count) {
        Patience.Share(scheduler);

        using var cancel = new CancellationTokenSource();
        var read = ReadAsync(buffer, offset, count, cancel.Token);

        Patience.Await(scheduler, read, cancel, Patience.Until(Timeout));

        return read.GetAwaiter().GetResult();
    }

    public override void Write(byte[] buffer, int offset, int count) {
        Patience.Heed(scheduler);

        using var cancel = new CancellationTokenSource();
        var write = WriteAsync(buffer, offset, count, cancel.Token);

        Patience.Await(scheduler, write, cancel);
        write.GetAwaiter().GetResult();
    }
}

using System.Net;
using System.Net.Sockets;

namespace Forth;

internal class DatagramStream(Socket socket, Scheduler scheduler, bool server) : Stream {
    private readonly byte[] datagram = new byte[65536];
    private int start;
    private int end;

    public bool Server => server;

    public long Timeout { get; set; }

    public EndPoint? Sender { get; private set; }

    public EndPoint? Peer =>
        server ? Sender : socket.RemoteEndPoint;

    public EndPoint? Local =>
        socket.LocalEndPoint;

    public bool Holding => start < end;

    public override bool CanRead => true;

    public override bool CanWrite => true;

    public override bool CanSeek => false;

    public override long Length =>
        throw new NotSupportedException();

    public override long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public int Receive(Span<long> output) {
        if (output.IsEmpty) {
            return 0;
        }

        var count = Math.Min(output.Length, Next());

        for (var i = 0; i < count; i++) {
            output[i] = datagram[i];
        }

        start = end = 0;

        return count;
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer) {
        if (buffer.IsEmpty) {
            return 0;
        }

        if (start == end) {
            end = Next();
            start = 0;
        }

        var count = Math.Min(buffer.Length, end - start);

        datagram.AsSpan(start, count).CopyTo(buffer);
        start += count;

        return count;
    }

    public override void Write(byte[] buffer, int offset, int count) {
        if (server && Sender is null) {
            throw new IOException("No datagram has arrived yet, so there's no one to answer.");
        }

        var bytes = new ReadOnlyMemory<byte>(buffer, offset, count);

        Patience.Heed(scheduler);

        using var cancel = new CancellationTokenSource();
        var send = server
            ? socket.SendToAsync(bytes, SocketFlags.None, Sender!, cancel.Token).AsTask()
            : socket.SendAsync(bytes, SocketFlags.None, cancel.Token).AsTask();

        Patience.Await(scheduler, send, cancel);

        try {
            send.GetAwaiter().GetResult();
        }
        catch (SocketException exception) {
            throw new IOException(exception.Message, exception);
        }
    }

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    protected override void Dispose(bool disposing) {
        if (disposing) {
            socket.Dispose();
        }

        base.Dispose(disposing);
    }

    private int Next() {
        var until = Patience.Until(Timeout);

        while (true) {
            Patience.Share(scheduler);

            using var cancel = new CancellationTokenSource();
            int received;

            try {
                if (server) {
                    var anyone = new IPEndPoint(socket.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
                    var receive = socket.ReceiveFromAsync(datagram, SocketFlags.None, anyone, cancel.Token).AsTask();

                    Patience.Await(scheduler, receive, cancel, until);

                    var from = receive.GetAwaiter().GetResult();

                    received = from.ReceivedBytes;

                    if (received > 0) {
                        Sender = from.RemoteEndPoint;
                    }
                }
                else {
                    var receive = socket.ReceiveAsync(datagram, SocketFlags.None, cancel.Token).AsTask();

                    Patience.Await(scheduler, receive, cancel, until);
                    received = receive.GetAwaiter().GetResult();
                }
            }
            catch (SocketException exception) {
                throw new IOException(exception.Message, exception);
            }

            if (received > 0) {
                return received;
            }
        }
    }
}

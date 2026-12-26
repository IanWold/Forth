using System.Net.Sockets;

namespace Forth;

internal class ServerFid(Socket socket) : Fid {
    public Socket Socket => socket;

    public bool Closed { get; private set; }

    public override void Close() {
        Closed = true;
        socket.Dispose();
    }
}

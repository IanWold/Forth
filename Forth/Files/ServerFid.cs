using System.Net.Sockets;

namespace Forth;

internal class ServerFid(Socket socket) : Fid {
    public Socket Socket => socket;

    public override void Close() =>
        socket.Dispose();
}

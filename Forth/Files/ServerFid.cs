using System.Net.Sockets;

namespace Forth;

public class ServerFid(Socket socket) : Fid {
    public Socket Socket => socket;

    public override void Close() =>
        socket.Dispose();
}

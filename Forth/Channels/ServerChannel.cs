using System.Net.Sockets;

namespace Forth;

public class ServerChannel(Socket socket) : Channel {
    public Socket Socket => socket;

    public override void Close() =>
        socket.Dispose();
}

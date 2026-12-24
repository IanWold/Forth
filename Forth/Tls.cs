using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Forth;

internal static partial class Tls {
    private static readonly Lazy<bool> available = new(Find);

    public static async ValueTask<Stream> Connect(SocketsHttpConnectionContext context, CancellationToken cancellation) {
        if (Secure(context.InitialRequestMessage) && !available.Value) {
            throw new TlsUnavailableException();
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

        try {
            await socket.ConnectAsync(context.DnsEndPoint, cancellation);

            return new NetworkStream(socket, ownsSocket: true);
        }
        catch {
            socket.Dispose();
            throw;
        }
    }

    private static bool Secure(HttpRequestMessage request) =>
        request.Method == HttpMethod.Connect
        || request.RequestUri!.Scheme == Uri.UriSchemeHttps
        || OperatingSystem.IsLinux() && HttpClient.DefaultProxy.GetProxy(request.RequestUri)?.Scheme == Uri.UriSchemeHttps;

    private static bool Find() {
        if (Environment.GetEnvironmentVariable("IANS_FORTH_TEST_NO_LIBSSL") is { Length: > 0 }) {
            return false;
        }

        if (!OperatingSystem.IsLinux()) {
            return true;
        }

        try {
            return OpenSslAvailable() != 0;
        }
        catch (DllNotFoundException) {
            return true;
        }
        catch (EntryPointNotFoundException) {
            return true;
        }
    }

    [LibraryImport("libSystem.Security.Cryptography.Native.OpenSsl", EntryPoint = "CryptoNative_OpenSslAvailable")]
    private static partial int OpenSslAvailable();
}

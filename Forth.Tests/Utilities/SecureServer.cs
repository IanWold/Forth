using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Forth.Tests;

public static class SecureServer {
    public const int EchoPort = 8766;
    public const int WebPort = 8767;

    private static readonly string[] Bundles = ["/etc/ssl/certs/ca-certificates.crt", "/etc/pki/tls/certs/ca-bundle.crt", "/etc/ssl/cert.pem"];

    private static readonly Lazy<X509Certificate2> Certificate = new(Listen);

    public static void Start() =>
        _ = Certificate.Value;

    private static X509Certificate2 Listen() {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyCertSign, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        using var created = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(30));
        var certificate = X509CertificateLoader.LoadPkcs12(created.Export(X509ContentType.Pfx), null);

        var trusted = Environment.GetEnvironmentVariable("SSL_CERT_FILE") is { Length: > 0 } named
            ? [named]
            : Bundles.Where(File.Exists).Take(1);
        var bundle = Path.Combine(Path.GetTempPath(), $"ians-forth-tests-{Environment.ProcessId}.pem");
        File.WriteAllText(bundle, string.Concat(trusted.Select(path => File.ReadAllText(path) + "\n")) + certificate.ExportCertificatePem() + "\n");
        AppDomain.CurrentDomain.ProcessExit += (_, _) => File.Delete(bundle);
        Environment.SetEnvironmentVariable("SSL_CERT_FILE", bundle);

        Accept(EchoPort, certificate, EchoLines);
        Accept(WebPort, certificate, AnswerWeb);

        return certificate;
    }

    private static void Accept(int port, X509Certificate2 certificate, Func<SslStream, Socket, Task> serve) {
        var listener = new TcpListener(IPAddress.IPv6Any, port);
        listener.Server.DualMode = true;
        listener.Start();

        _ = Task.Run(async () => {
            while (true) {
                var client = await listener.AcceptSocketAsync();
                _ = Task.Run(() => Secure(client, certificate, serve));
            }
        });
    }

    private static async Task Secure(Socket client, X509Certificate2 certificate, Func<SslStream, Socket, Task> serve) {
        using (client) {
            try {
                await using var stream = new SslStream(new NetworkStream(client));
                await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate });
                await serve(stream, client);
            }
            catch (Exception exception) when (exception is IOException or AuthenticationException or SocketException or ObjectDisposedException or WebSocketException) {
            }
        }
    }

    private static async Task<string?> Line(Stream stream) {
        var line = new List<byte>();
        var next = new byte[1];

        while (await stream.ReadAsync(next) == 1) {
            if (next[0] == '\n') {
                return Encoding.Latin1.GetString([.. line]).TrimEnd('\r');
            }

            line.Add(next[0]);
        }

        return line.Count > 0 ? Encoding.Latin1.GetString([.. line]) : null;
    }

    private static async Task EchoLines(SslStream stream, Socket client) {
        while (await Line(stream) is { } line) {
            switch (line) {
                case "bye":
                    await stream.ShutdownAsync();
                    return;
                case "drop":
                    client.Shutdown(SocketShutdown.Both);
                    return;
                default:
                    await stream.WriteAsync(Encoding.Latin1.GetBytes(line + "\n"));
                    break;
            }
        }
    }

    private static async Task AnswerWeb(SslStream stream, Socket client) {
        var asked = await Line(stream) ?? "";
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        while (await Line(stream) is { Length: > 0 } header) {
            var colon = header.IndexOf(':');
            headers[header[..colon]] = header[(colon + 1)..].Trim();
        }

        var path = asked.Split(' ') is [_, var target, ..] ? target : "";

        if (path == "/socket" && headers.TryGetValue("Sec-WebSocket-Key", out var key)) {
            var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"));
            await WebServer.Echo(WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true }));
            return;
        }

        var (status, location, body) = path switch {
            "/hello" => ("200 OK", "", "Hello, world!"),
            "/redirect/http" => ("302 Found", $"Location: http://localhost:{WebServer.Port}/hello\r\n", ""),
            "/redirect/https" => ("302 Found", $"Location: https://localhost:{WebPort}/hello\r\n", ""),
            _ => ("404 Not Found", "", "Not found"),
        };

        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\n{location}Content-Type: text/plain; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}"));
        await stream.ShutdownAsync();
    }
}

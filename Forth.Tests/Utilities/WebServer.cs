using System.IO.Compression;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public static partial class WebServer {
    public const int Port = 8765;

    private static readonly Lazy<HttpListener> Listener = new(Listen);

    public static void Start() {
        _ = Listener.Value;
        SecureServer.Start();
    }

    internal static async Task Echo(WebSocket socket) {
        var buffer = new byte[65536];
        var message = new MemoryStream();

        while (true) {
            var received = await socket.ReceiveAsync(buffer, CancellationToken.None);

            if (received.MessageType == WebSocketMessageType.Close) {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
                return;
            }

            message.Write(buffer, 0, received.Count);

            if (received.EndOfMessage) {
                await socket.SendAsync(message.ToArray(), received.MessageType, true, CancellationToken.None);
                message.SetLength(0);
            }
        }
    }

    [GeneratedRegex(@"; (?<key>name|filename)=""(?<value>[^""]*)""")]
    private static partial Regex Disposition();

    private static HttpListener Listen() {
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{Port}/");
        listener.Start();

        _ = Task.Run(async () => {
            while (listener.IsListening) {
                var context = await listener.GetContextAsync();
                _ = Task.Run(() => Answer(context));
            }
        });

        return listener;
    }

    private static async Task Answer(HttpListenerContext context) {
        var request = context.Request;
        var response = context.Response;
        var path = request.Url!.AbsolutePath;
        var status = 200;
        var type = "text/plain; charset=utf-8";
        byte[] body;

        try {
            if (path == "/socket" && request.IsWebSocketRequest) {
                await Echo((await context.AcceptWebSocketAsync(null)).WebSocket);
                return;
            }

            if (path == "/events") {
                await Events(response);
                return;
            }

            var received = new MemoryStream();
            await request.InputStream.CopyToAsync(received);
            var sent = Encoding.UTF8.GetString(received.ToArray());

            switch (path.Split('/', StringSplitOptions.RemoveEmptyEntries)) {
                case ["hello"]:
                    body = Encoding.UTF8.GetBytes("Hello, world!");
                    break;
                case ["echo"]:
                    body = Encoding.UTF8.GetBytes($"{request.HttpMethod} {sent}");
                    break;
                case ["header", var name]:
                    body = Encoding.UTF8.GetBytes(request.Headers[name] ?? "");
                    break;
                case ["search"]:
                    body = Encoding.UTF8.GetBytes(request.QueryString["q"] ?? "");
                    break;
                case ["json"]:
                    type = "application/json";
                    body = Encoding.UTF8.GetBytes("""{"name":"Ada","born":1815,"langs":["en","fr"]}""");
                    break;
                case ["bytes"]:
                    type = "application/octet-stream";
                    body = [.. Enumerable.Range(0, 256).Select(value => (byte)value)];
                    break;
                case ["numbers.gz"]:
                    type = "application/gzip";
                    var packed = new MemoryStream();

                    using (var gzip = new GZipStream(packed, CompressionLevel.Optimal)) {
                        gzip.Write(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(1, 1000).Select(number => $"{number}\n"))));
                    }

                    body = packed.ToArray();
                    break;
                case ["slow"]:
                    await Task.Delay(2000);
                    body = Encoding.UTF8.GetBytes("Done");
                    break;
                case ["redirect"]:
                    status = 302;
                    response.RedirectLocation = "/hello";
                    body = [];
                    break;
                case ["redirect", "https"]:
                    status = 302;
                    response.RedirectLocation = "https://localhost:8765/hello";
                    body = [];
                    break;
                case ["status", var code]:
                    status = int.Parse(code);
                    body = Encoding.UTF8.GetBytes($"Status {code}");
                    break;
                case ["cookies", "set"]:
                    foreach (var name in request.QueryString.AllKeys) {
                        response.AppendCookie(new Cookie(name!, request.QueryString[name], "/"));
                    }

                    body = Encoding.UTF8.GetBytes("Set");
                    break;
                case ["cookies"]:
                    body = Encoding.UTF8.GetBytes(request.Headers["Cookie"] ?? "");
                    break;
                case ["upload"]:
                    body = Encoding.UTF8.GetBytes($"{request.HttpMethod} {received.Length} bytes of {request.ContentType}");
                    break;
                case ["form"]:
                    body = Encoding.UTF8.GetBytes(Form(request.ContentType ?? "", received.ToArray()));
                    break;
                case ["packed"]:
                    body = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("Packed tight. ", 300)));

                    if ((request.Headers["Accept-Encoding"] ?? "").Contains("gzip")) {
                        var squeezed = new MemoryStream();

                        using (var gzip = new GZipStream(squeezed, CompressionLevel.Optimal)) {
                            gzip.Write(body);
                        }

                        response.AddHeader("Content-Encoding", "gzip");
                        body = squeezed.ToArray();
                    }

                    break;
                case ["twice"]:
                    response.Headers.Add("X-Twice", "one");
                    response.Headers.Add("X-Twice", "two");
                    body = Encoding.UTF8.GetBytes("Twice");
                    break;
                default:
                    status = 404;
                    body = Encoding.UTF8.GetBytes("Not found");
                    break;
            }

            response.StatusCode = status;
            response.ContentType = type;
            response.ContentLength64 = body.Length;

            if (request.HttpMethod != "HEAD") {
                await response.OutputStream.WriteAsync(body);
            }

            response.Close();
        }
        catch (Exception exception) when (exception is HttpListenerException or IOException or ObjectDisposedException or InvalidOperationException or WebSocketException) {
            response.Abort();
        }
    }

    private static async Task Events(HttpListenerResponse response) {
        response.ContentType = "text/event-stream";
        response.SendChunked = true;

        for (var number = 1; ; number++) {
            await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes($"event {number}\n"));
            await response.OutputStream.FlushAsync();
            await Task.Delay(100);
        }
    }

    private static string Form(string type, byte[] sent) {
        static string Text(string latin) =>
            Encoding.UTF8.GetString(Encoding.Latin1.GetBytes(latin));

        var boundary = "\r\n--" + type[(type.IndexOf("boundary=") + 9)..].Trim('"');
        var parts = ("\r\n" + Encoding.Latin1.GetString(sent)).Split(boundary)[1..^1];
        var fields = new List<string>();

        foreach (var part in parts) {
            var split = part.IndexOf("\r\n\r\n");
            var named = Disposition().Matches(part[..split]).ToDictionary(match => match.Groups["key"].Value, match => Text(match.Groups["value"].Value));
            var value = part[(split + 4)..];

            fields.Add(
                named.TryGetValue("filename", out var file)
                    ? $"{named["name"]}={file} ({value.Length} bytes)"
                    : $"{named["name"]}={Text(value)}"
            );
        }

        return string.Join(", ", fields);
    }
}

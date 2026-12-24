using System.IO.Compression;
using System.Net;
using System.Text;

namespace Forth.Tests;

public static class WebServer {
    public const int Port = 8765;

    private static readonly Lazy<HttpListener> Listener = new(Listen);

    public static void Start() =>
        _ = Listener.Value;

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
            using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
            var sent = await reader.ReadToEndAsync();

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
        catch (Exception exception) when (exception is HttpListenerException or IOException or ObjectDisposedException or InvalidOperationException) {
            response.Abort();
        }
    }
}

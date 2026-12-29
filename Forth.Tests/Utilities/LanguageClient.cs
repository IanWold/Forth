using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace Forth.Tests;

public class LanguageClient : IAsyncDisposable {
    private readonly Process process;
    private readonly Stream input;
    private readonly Stream output;
    private readonly CancellationToken cancellation;
    private readonly List<JsonNode> notifications = [];
    private int next;

    private LanguageClient(Process process, CancellationToken cancellation) {
        this.process = process;
        this.cancellation = cancellation;
        input = process.StandardInput.BaseStream;
        output = process.StandardOutput.BaseStream;
    }

    public string Folder { get; private init; } = "";

    public JsonNode? Capabilities { get; private set; }

    public static async Task<LanguageClient> Start(string folder, CancellationToken cancellation, JsonObject? capabilities = null, JsonObject? options = null, string? program = null) {
        var process = Process.Start(new ProcessStartInfo(program ?? Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["--lsp"]) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var client = new LanguageClient(process, cancellation) { Folder = folder };

        client.Capabilities = (await client.Request("initialize", new JsonObject { ["processId"] = null, ["rootUri"] = client.Uri("."), ["capabilities"] = capabilities ?? new JsonObject(), ["initializationOptions"] = options }))?["capabilities"];
        await client.Notify("initialized", new JsonObject());

        return client;
    }

    public string Uri(string file) =>
        new Uri(Path.GetFullPath(Path.Combine(Folder, file))).AbsoluteUri;

    public async Task<JsonArray> Open(string file, string? text = null) {
        text ??= await File.ReadAllTextAsync(Path.Combine(Folder, file), cancellation);

        await Notify("textDocument/didOpen", new JsonObject {
            ["textDocument"] = new JsonObject { ["uri"] = Uri(file), ["languageId"] = "forth", ["version"] = 1, ["text"] = text },
        });

        return await Diagnostics(file);
    }

    public async Task<JsonArray> Change(string file, string text) {
        await Notify("textDocument/didChange", new JsonObject {
            ["textDocument"] = new JsonObject { ["uri"] = Uri(file), ["version"] = 2 },
            ["contentChanges"] = new JsonArray(new JsonObject { ["text"] = text }),
        });

        return await Diagnostics(file);
    }

    public Task<JsonNode?> Ask(string method, string file, int line, int character, JsonObject? more = null) {
        var parameters = new JsonObject {
            ["textDocument"] = new JsonObject { ["uri"] = Uri(file) },
            ["position"] = new JsonObject { ["line"] = line, ["character"] = character },
        };

        foreach (var (key, value) in more ?? []) {
            parameters[key] = value?.DeepClone();
        }

        return Request(method, parameters);
    }

    public Task<JsonNode?> Ask(string method, string file) =>
        Request(method, new JsonObject { ["textDocument"] = new JsonObject { ["uri"] = Uri(file) } });

    public async Task<JsonNode?> Request(string method, JsonNode? parameters) {
        var answer = await Answer(await Begin(method, parameters));

        return answer["error"] is { } error ? throw new InvalidOperationException(error.ToJsonString()) : answer["result"];
    }

    public async Task<int> Begin(string method, JsonNode? parameters) {
        var id = ++next;

        await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters });

        return id;
    }

    public async Task<JsonNode> Answer(int id) {
        while (true) {
            var message = notifications.FirstOrDefault(found => found["method"] is null && found["id"] is { } answered && answered.GetValue<int>() == id);

            if (message is not null) {
                notifications.Remove(message);
                return message;
            }

            notifications.Add(await Receive());
        }
    }

    public Task Notify(string method, JsonNode? parameters) =>
        Send(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method, ["params"] = parameters });

    public async Task<int> Exit() {
        await Request("shutdown", null);
        await Notify("exit", null);
        await process.WaitForExitAsync(cancellation);

        return process.ExitCode;
    }

    public async Task<JsonArray> Diagnostics(string file) {
        var uri = Uri(file);

        while (true) {
            var message = notifications.FirstOrDefault(found => (string?)found["method"] == "textDocument/publishDiagnostics" && (string?)found["params"]!["uri"] == uri);

            if (message is not null) {
                notifications.Remove(message);
                return message["params"]!["diagnostics"]!.AsArray();
            }

            notifications.Add(await Receive());
        }
    }

    public async Task Write(byte[] bytes) {
        await input.WriteAsync(bytes, cancellation);
        await input.FlushAsync(cancellation);
    }

    private async Task Send(JsonNode message) {
        var body = Encoding.UTF8.GetBytes(message.ToJsonString());

        await input.WriteAsync(Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"), cancellation);
        await input.WriteAsync(body, cancellation);
        await input.FlushAsync(cancellation);
    }

    private async Task<JsonNode> Receive() {
        var length = 0;
        var header = new List<byte>();
        var one = new byte[1];

        while (true) {
            await output.ReadExactlyAsync(one, cancellation);

            if (one[0] != '\n') {
                header.Add(one[0]);
                continue;
            }

            var line = Encoding.ASCII.GetString([.. header]).TrimEnd('\r');
            header.Clear();

            if (line.Length == 0) {
                break;
            }

            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) {
                length = int.Parse(line[15..].Trim());
            }
        }

        var body = new byte[length];
        await output.ReadExactlyAsync(body, cancellation);

        return JsonNode.Parse(body)!;
    }

    public async ValueTask DisposeAsync() {
        if (!process.HasExited) {
            process.Kill();
            await process.WaitForExitAsync(CancellationToken.None);
        }

        process.Dispose();
        GC.SuppressFinalize(this);
    }
}

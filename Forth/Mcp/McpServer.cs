using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Forth;

internal class McpServer(Stream input, Stream output) {
    private const string Modern = "2026-07-28";
    private const long Cached = 3_600_000;
    private const string Version = "io.modelcontextprotocol/protocolVersion";
    private const string Capabilities = "io.modelcontextprotocol/clientCapabilities";
    private const string Identity = "io.modelcontextprotocol/serverInfo";

    private static readonly string[] Legacy = ["2025-11-25", "2025-06-18"];

    private readonly Queue<McpMessage?> inbox = [];
    private readonly HashSet<object> cancelled = [];
    private readonly object gate = new();
    private object? running;
    private Process? child;
    private string? legacy;
    private bool gone;

    public static int Serve() {
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        var server = new McpServer(input, output);
        PosixSignal[] stops = OperatingSystem.IsWindows()
            ? [PosixSignal.SIGINT, PosixSignal.SIGHUP]
            : [PosixSignal.SIGTERM, PosixSignal.SIGINT, PosixSignal.SIGHUP];
        var registrations = stops.Select(signal => PosixSignalRegistration.Create(signal, _ => server.Stop())).ToList();

        Console.SetOut(Console.Error);

        try {
            return server.Run();
        }
        finally {
            foreach (var registration in registrations) {
                registration.Dispose();
            }
        }
    }

    public int Run() {
        new Thread(Listen) { IsBackground = true }.Start();

        while (!gone && Next() is { } message) {
            var reply = message.Problem is { } problem ? Fault(null, -32700, problem) : Answer(message.Value);
            bool dropped;

            lock (gate) {
                dropped = running is not null && cancelled.Remove(running);
                running = null;
            }

            if (!dropped && reply is not null) {
                Send(reply);
            }
        }

        return 0;
    }

    private void Stop() {
        lock (gate) {
            Kill();
        }
    }

    private OrderedDictionary<string, object?>? Answer(object? value) {
        if (value is not OrderedDictionary<string, object?> message) {
            return Fault(
                null,
                -32600,
                value is List<object?>
                    ? "Requires one request to a line, not a batch."
                    : "Requires a request, as a JSON object."
            );
        }

        var id = message.GetValueOrDefault("id");

        if (message.GetValueOrDefault("method") is not string method) {
            return message.ContainsKey("result") || message.ContainsKey("error")
                ? null
                : Fault(id is string or JsonNumber ? id : null, -32600, "Requires a method.");
        }

        if (!message.ContainsKey("id")) {
            return null;
        }

        if (id is not (string or JsonNumber)) {
            return Fault(null, -32600, "Requires an id that's a string or a number.");
        }

        if (message.GetValueOrDefault("jsonrpc") is not "2.0") {
            return Fault(id, -32600, "Requires jsonrpc to be \"2.0\".");
        }

        return message.GetValueOrDefault("params") switch {
            null => Handle(id, method, null),
            OrderedDictionary<string, object?> parameters => Handle(id, method, parameters),
            _ => Fault(id, -32602, "Requires params to be an object."),
        };
    }

    private OrderedDictionary<string, object?> Handle(object id, string method, OrderedDictionary<string, object?>? parameters) {
        var meta = parameters?.GetValueOrDefault("_meta") as OrderedDictionary<string, object?>;

        if (meta?.GetValueOrDefault(Version) is not { } version) {
            return (method, legacy) switch {
                ("initialize", _) => Initialize(id, parameters),
                ("ping", _) => Reply(id, McpTools.Of(), modern: false),
                ("tools/list", not null) => Reply(id, McpTools.Of(("tools", Tools())), modern: false),
                ("tools/call", not null) => Call(id, parameters, modern: false),
                (_, not null) => Fault(id, -32601, $"Unknown method {method}."),
                _ => Fault(id, -32602, $"Requires {Version} in params._meta, or an initialize request first."),
            };
        }

        if (version is not string asked) {
            return Fault(id, -32602, $"Requires {Version} to be a string.");
        }

        if (asked != Modern) {
            return Fault(
                id,
                -32022,
                $"Unsupported protocol version {asked}. Ian's Forth speaks {Modern}, or {string.Join(" and ", Legacy)} after initialize.",
                McpTools.Of(("supported", new List<object?> { Modern }), ("requested", asked))
            );
        }

        if (meta.GetValueOrDefault(Capabilities) is not OrderedDictionary<string, object?>) {
            return Fault(id, -32602, $"Requires {Capabilities} in params._meta.");
        }

        return method switch {
            "server/discover" => Reply(
                id,
                McpTools.Of(
                    ("supportedVersions", new List<object?> { Modern }),
                    ("capabilities", McpTools.Of(("tools", McpTools.Of()))),
                    ("instructions", McpTools.Instructions),
                    ("ttlMs", McpTools.Number(Cached)),
                    ("cacheScope", "public")
                ),
                modern: true
            ),
            "tools/list" => Reply(
                id,
                McpTools.Of(("tools", Tools()), ("ttlMs", McpTools.Number(Cached)), ("cacheScope", "public")),
                modern: true
            ),
            "tools/call" => Call(id, parameters, modern: true),
            _ => Fault(id, -32601, $"Unknown method {method}."),
        };
    }

    private OrderedDictionary<string, object?> Initialize(object id, OrderedDictionary<string, object?>? parameters) {
        var asked = parameters?.GetValueOrDefault("protocolVersion") as string;

        legacy = asked is not null && Legacy.Contains(asked) ? asked : Legacy[0];

        return Reply(
            id,
            McpTools.Of(
                ("protocolVersion", legacy),
                ("capabilities", McpTools.Of(("tools", McpTools.Of()))),
                ("serverInfo", Info()),
                ("instructions", McpTools.Instructions)
            ),
            modern: false
        );
    }

    private OrderedDictionary<string, object?> Call(object id, OrderedDictionary<string, object?>? parameters, bool modern) {
        if (parameters?.GetValueOrDefault("name") is not string name) {
            return Fault(id, -32602, "Requires the name of a tool.");
        }

        if (McpTools.All.FirstOrDefault(tool => tool.Name == name) is not { } tool) {
            return Fault(id, -32602, $"Unknown tool: {name}");
        }

        if (parameters.GetValueOrDefault("arguments") is not (null or OrderedDictionary<string, object?>)) {
            return Fault(id, -32602, "Requires arguments to be an object.");
        }

        var arguments = parameters.GetValueOrDefault("arguments") as OrderedDictionary<string, object?> ?? new();
        var (document, failed) = tool.Problem(arguments) is { } problem
            ? (Refused(problem), true)
            : tool.Runs
                ? Child(tool.Command(arguments))
                : Read(tool.Command(arguments));

        Json.Parse(document, out var structured);

        return Reply(
            id,
            McpTools.Of(
                ("content", new List<object?> { McpTools.Of(("type", "text"), ("text", document)) }),
                ("structuredContent", structured),
                ("isError", failed)
            ),
            modern
        );
    }

    private static (string Document, bool Failed) Read(string[] command) {
        var printed = new StringWriter();
        var captured = new Output(printed);
        var status = command[0] == "--check"
            ? LanguageServer.Check(command[1..], captured)
            : FindCommand.Run(command, json: true, markdown: false, captured);

        captured.Flush();

        return (printed.ToString().TrimEnd(), status == 2);
    }

    private (string Document, bool Failed) Child(string[] command) {
        var start = new ProcessStartInfo(Environment.ProcessPath ?? "ians-forth") {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Console.OutputEncoding,
        };

        start.ArgumentList.Add("--json");

        foreach (var argument in command) {
            start.ArgumentList.Add(argument);
        }

        Process process;

        try {
            process = Process.Start(start)!;
        }
        catch (Exception exception) when (exception is Win32Exception or IOException) {
            return (Refused($"Unable to start ians-forth: {exception.Message}"), true);
        }

        using (process) {
            lock (gate) {
                child = process;

                if (running is not null && cancelled.Contains(running)) {
                    Kill();
                }
            }

            process.StandardInput.Close();

            var printed = process.StandardOutput.ReadToEnd().TrimEnd();

            process.WaitForExit();

            lock (gate) {
                child = null;
            }

            var status = process.ExitCode;

            if (Json.Parse(printed, out var document) is Ok && document is OrderedDictionary<string, object?>) {
                return (printed, status == 2);
            }

            var problem = printed.Length == 0
                ? $"ians-forth ended with exit status {status} without printing a JSON document."
                : $"ians-forth ended with exit status {status}, and what it printed isn't one JSON document, as happens when a C library writes to standard output itself.";

            return (Refused(problem), true);
        }
    }

    private void Kill() {
        try {
            child?.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or NotSupportedException) {
        }
    }

    private void Listen() {
        var buffer = new byte[1 << 16];
        var pending = new MemoryStream();
        var skipping = false;

        while (true) {
            int count;

            try {
                count = input.Read(buffer);
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException) {
                count = 0;
            }

            if (count <= 0) {
                if (Message(pending, skipping) is { } last) {
                    Enqueue(last);
                }

                Enqueue(null);
                return;
            }

            var bytes = buffer.AsSpan(0, count);

            while (bytes.IndexOf((byte)'\n') is var end and >= 0) {
                skipping = Gather(pending, bytes[..end], skipping);

                if (Message(pending, skipping) is { } message) {
                    Enqueue(message);
                }

                pending.SetLength(0);
                
                skipping = false;
                bytes = bytes[(end + 1)..];
            }

            skipping = Gather(pending, bytes, skipping);
        }
    }

    private static bool Gather(MemoryStream pending, ReadOnlySpan<byte> bytes, bool skipping) {
        if (skipping || pending.Length + bytes.Length > LanguageServer.Largest) {
            pending.SetLength(0);
            return true;
        }

        pending.Write(bytes);
        return false;
    }

    private static McpMessage? Message(MemoryStream pending, bool skipping) {
        if (skipping) {
            return new(null, $"Requires a message of at most {LanguageServer.Largest / (1024 * 1024)} MiB.");
        }

        var text = Encoding.UTF8.GetString(pending.GetBuffer(), 0, (int)pending.Length).TrimEnd('\r');

        if (string.IsNullOrWhiteSpace(text)) {
            return null;
        }

        return Json.Parse(text, out var value) is Forth.Error error ? new(null, error.Message) : new(value);
    }

    private void Enqueue(McpMessage? message) {
        lock (gate) {
            if (message?.Value is OrderedDictionary<string, object?> members
                && members.GetValueOrDefault("method") is "notifications/cancelled"
                && !members.ContainsKey("id")
            ) {
                Cancel((members.GetValueOrDefault("params") as OrderedDictionary<string, object?>)?.GetValueOrDefault("requestId"));
                return;
            }

            inbox.Enqueue(message);
            Monitor.Pulse(gate);
        }
    }

    private void Cancel(object? id) {
        if (id is null) {
            return;
        }

        if (Equals(running, id)) {
            cancelled.Add(id);
            Kill();
        }
        else if (inbox.Any(queued => Requested(queued) is { } waiting && Equals(waiting, id))) {
            cancelled.Add(id);
        }
    }

    private McpMessage? Next() {
        lock (gate) {
            while (true) {
                while (inbox.Count == 0) {
                    Monitor.Wait(gate);
                }

                if (inbox.Peek() is null) {
                    return null;
                }

                var message = inbox.Dequeue();
                var id = Requested(message);

                if (id is not null && cancelled.Remove(id)) {
                    continue;
                }

                running = id;
                return message;
            }
        }
    }

    private static object? Requested(McpMessage? message) =>
        message?.Value is OrderedDictionary<string, object?> members && members.GetValueOrDefault("method") is string
            ? members.GetValueOrDefault("id")
            : null;

    private void Send(OrderedDictionary<string, object?> message) {
        var builder = new StringBuilder();

        Json.TryWrite(builder, message);
        builder.Append('\n');

        try {
            output.Write(Encoding.UTF8.GetBytes(builder.ToString()));
            output.Flush();
        }
        catch (IOException) {
            gone = true;
        }
    }

    private static string Refused(string message) {
        var report = new JsonReport();
        var printed = new StringWriter();
        var captured = new Output(printed);

        report.Error(message);
        report.Write(captured);
        captured.Flush();

        return printed.ToString().TrimEnd();
    }

    private static List<object?> Tools() =>
        [.. McpTools.All.Select(tool => (object?)tool.Json())];

    private static OrderedDictionary<string, object?> Info() =>
        McpTools.Of(("name", "ians-forth"), ("title", "Ian's Forth"), ("version", Release.Current?.ToString() ?? ""));

    private static OrderedDictionary<string, object?> Reply(object id, OrderedDictionary<string, object?> members, bool modern) {
        var result = modern ? McpTools.Of(("resultType", "complete")) : McpTools.Of();

        foreach (var (key, value) in members) {
            result[key] = value;
        }

        if (modern) {
            result["_meta"] = McpTools.Of((Identity, Info()));
        }

        return McpTools.Of(("jsonrpc", "2.0"), ("id", id), ("result", result));
    }

    private static OrderedDictionary<string, object?> Fault(object? id, int code, string message, object? data = null) {
        var error = McpTools.Of(("code", McpTools.Number(code)), ("message", message));

        if (data is not null) {
            error["data"] = data;
        }

        return McpTools.Of(("jsonrpc", "2.0"), ("id", id), ("error", error));
    }
}

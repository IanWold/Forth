using System.Globalization;
using System.Net.Sockets;
using System.Text;

namespace Forth;

internal class Connection(Socket socket) {
    public const int HeadLimit = 1 << 20;
    public const int IdleSeconds = 5;
    public const int Most = 256;

    private const int HeadSeconds = 10;
    private const int StallSeconds = 5;
    private const int SendSeconds = 10;
    private const int LineLimit = 4096;
    private const int Piece = 16 * 1024;

    private static readonly TimeSpan Lingering = TimeSpan.FromSeconds(1);

    private byte[] buffer = new byte[16 * 1024];
    private int start;
    private int end;

    public bool Broken { get; private set; }

    public bool Late { get; private set; }

    public void Close() =>
        socket.Dispose();

    public Result Next(State state, long limit, out Request? request, out int refusal) {
        request = null;
        refusal = 0;

        var scanned = 0;
        var lined = 0;
        var opened = false;
        DateTime? until = start < end ? DateTime.UtcNow.AddSeconds(HeadSeconds) : null;
        int head;

        while (true) {
            while (scanned == 0 && start < end && buffer[start] is (byte)'\r' or (byte)'\n') {
                start++;
            }

            if (!opened) {
                var first = buffer.AsSpan(start + lined, end - start - lined).IndexOf((byte)'\n');

                if (first >= 0 && Opening(Encoding.Latin1.GetString(buffer, start, lined + first)) is null) {
                    refusal = 400;
                    return Result.Ok;
                }

                opened = first >= 0;
                lined = end - start;
            }

            head = EndOfHead(ref scanned);

            if (head >= 0) {
                break;
            }

            if (end - start > HeadLimit) {
                refusal = 431;
                return Result.Ok;
            }

            var wait = until is { } deadline ? deadline - DateTime.UtcNow : TimeSpan.FromSeconds(IdleSeconds);

            if (wait <= TimeSpan.Zero) {
                refusal = 408;
                return Result.Ok;
            }

            if (Fill(state, wait, idle: until is null, out var count) is Error stopped) {
                return stopped;
            }

            if (Late) {
                refusal = 408;
                return Result.Ok;
            }

            if (count == 0) {
                return Result.Ok;
            }

            until ??= DateTime.UtcNow.AddSeconds(HeadSeconds);
        }

        if (head - start > HeadLimit) {
            refusal = 431;
            return Result.Ok;
        }

        var lines = Encoding.Latin1.GetString(buffer, start, head - start).Split('\n');
        start = head;

        if (lines[..^1].Any(line => !line.EndsWith('\r')) || Opening(lines[0]) is not var (method, target, version)) {
            refusal = 400;
            return Result.Ok;
        }

        var asked = new Request(this, method, target, version);

        foreach (var line in lines[1..^1].Select(line => line[..^1]).TakeWhile(line => line.Length > 0)) {
            if (Field(line) is not { } field) {
                refusal = 400;
                return Result.Ok;
            }

            asked.Headers.Add(field);
        }

        asked.KeepAlive = version == "HTTP/1.1" ? !asked.Lists("Connection", "close") : asked.Lists("Connection", "keep-alive");

        if (version == "HTTP/1.1" && !asked.HasHeader("Host")) {
            refusal = 400;
            return Result.Ok;
        }

        if (Body(state, asked, limit, out refusal) is Error failed) {
            return failed;
        }

        if (Late) {
            refusal = 408;
            return Result.Ok;
        }

        if (refusal == 0 && !Broken) {
            refusal = asked.Understood();
        }

        if (refusal == 0 && !Broken) {
            request = asked;
        }

        return Result.Ok;
    }

    public Result Send(State state, ReadOnlyMemory<byte> bytes) {
        while (!bytes.IsEmpty && !Broken) {
            if (state.Scheduler.Stops() is Error halted) {
                Broken = true;
                return halted;
            }

            using var cancel = new CancellationTokenSource();
            var send = socket.SendAsync(bytes[..Math.Min(bytes.Length, Piece)], SocketFlags.None, cancel.Token).AsTask();
            Task waited = send.IsCompleted
                ? send
                : Task.WhenAny(send, Task.Delay(TimeSpan.FromSeconds(SendSeconds), cancel.Token));

            var stopped = state.Scheduler.Await(waited, waits: "waits to send an answer");

            cancel.Cancel();

            if (stopped is Error) {
                Broken = true;
                return stopped;
            }

            if (!send.IsCompletedSuccessfully || send.Result == 0) {
                Broken = true;
                break;
            }

            bytes = bytes[send.Result..];
        }

        return Result.Ok;
    }

    public Result Refuse(State state, int status) =>
        Send(state, Refusal(status)) is Error stopped ? stopped : Linger(state);

    public static async Task TurnAway(Socket socket, bool lingering) {
        using (socket) {
            try {
                socket.Blocking = false;
                socket.Send(Refusal(503));
                socket.Shutdown(SocketShutdown.Send);

                if (!lingering) {
                    return;
                }

                await Task.Yield();

                using var waiting = new CancellationTokenSource(Lingering);
                var drained = new byte[4096];

                while (await socket.ReceiveAsync(drained, SocketFlags.None, waiting.Token) > 0) {
                }
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException or OperationCanceledException or IOException) {
            }
        }
    }

    public Result Linger(State state) {
        if (Broken) {
            return Result.Ok;
        }

        try {
            socket.Shutdown(SocketShutdown.Send);
        }
        catch (SocketException) {
            return Result.Ok;
        }

        var until = DateTime.UtcNow + Lingering;
        start = end = 0;

        while (!Broken && DateTime.UtcNow < until) {
            using var cancel = new CancellationTokenSource();
            var receive = socket.ReceiveAsync(buffer, SocketFlags.None, cancel.Token).AsTask();
            var waited = Task.WhenAny(receive, Task.Delay(until - DateTime.UtcNow, cancel.Token));

            var stopped = state.Scheduler.Await(waited, waits: "waits for the client to stop sending");
            cancel.Cancel();

            if (stopped is Error) {
                return stopped;
            }

            if (!receive.IsCompletedSuccessfully || receive.Result == 0) {
                break;
            }

            if (state.Scheduler.Share() is Error shared) {
                return shared;
            }
        }

        return Result.Ok;
    }

    private Result Body(State state, Request request, long limit, out int refusal) {
        refusal = 0;

        var chunked = request.HasHeader("Transfer-Encoding");
        var sized = request.HasHeader("Content-Length");

        if (chunked && sized) {
            refusal = 400;
            return Result.Ok;
        }

        if (chunked) {
            if (request.Header("Transfer-Encoding").Trim() is var coding && !coding.Equals("chunked", StringComparison.OrdinalIgnoreCase)) {
                refusal = 501;
                return Result.Ok;
            }

            return Continue(state, request) is Error stopped ? stopped : Chunks(state, request, limit, out refusal);
        }

        if (!sized) {
            return Result.Ok;
        }

        var lengths = request.Headers.Where(header => header.Name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)).ToList();

        if (lengths is not [(_, var text)] || text.Length is 0 or > 18 || !text.All(char.IsAsciiDigit)) {
            refusal = 400;
            return Result.Ok;
        }

        var length = long.Parse(text, CultureInfo.InvariantCulture);

        if (length > limit || length > Array.MaxLength) {
            refusal = 413;
            return Result.Ok;
        }

        if (length > 0 && Continue(state, request) is Error interrupted) {
            return interrupted;
        }

        var body = new byte[length];

        if (Exactly(state, body) is Error failed) {
            return failed;
        }

        request.Body = body;

        return Result.Ok;
    }

    private Result Continue(State state, Request request) =>
        request.Version == "HTTP/1.1" && request.Lists("Expect", "100-continue") && start == end
            ? Send(state, "HTTP/1.1 100 Continue\r\n\r\n"u8.ToArray())
            : Result.Ok;

    private Result Chunks(State state, Request request, long limit, out int refusal) {
        refusal = 0;

        var body = new MemoryStream();
        var trailers = 0;

        while (!Broken) {
            if (Line(state, out var line) is Error stopped) {
                return stopped;
            }

            if (line is null) {
                refusal = Broken ? 0 : 400;
                return Result.Ok;
            }

            var digits = line.Split(';')[0].Trim();

            if (digits.Length is 0 or > 15 || !long.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var size)) {
                refusal = 400;
                return Result.Ok;
            }

            if (size == 0) {
                while (true) {
                    if (Line(state, out var trailer) is Error interrupted) {
                        return interrupted;
                    }

                    if (trailer is null || (trailers += trailer.Length + 2) > HeadLimit) {
                        refusal = Broken ? 0 : trailer is null ? 400 : 431;
                        return Result.Ok;
                    }

                    if (trailer.Length == 0) {
                        request.Body = body.ToArray();
                        return Result.Ok;
                    }

                    if (Field(trailer) is null) {
                        refusal = 400;
                        return Result.Ok;
                    }
                }
            }

            if (body.Length + size > limit || body.Length + size > Array.MaxLength) {
                refusal = 413;
                return Result.Ok;
            }

            var chunk = new byte[size];

            if (Exactly(state, chunk) is Error failed) {
                return failed;
            }

            body.Write(chunk);

            if (Line(state, out var ending) is Error ended) {
                return ended;
            }

            if (ending is not "") {
                refusal = Broken ? 0 : 400;
                return Result.Ok;
            }
        }

        return Result.Ok;
    }

    private Result Line(State state, out string? line) {
        line = null;

        while (true) {
            var found = buffer.AsSpan(start, end - start).IndexOf((byte)'\n');

            if (found > LineLimit + 1 || found < 0 && end - start > LineLimit + 1) {
                return Result.Ok;
            }

            if (found >= 0) {
                var text = Encoding.Latin1.GetString(buffer, start, found);
                start += found + 1;

                line = text.EndsWith('\r') && !Controlled(text[..^1]) ? text[..^1] : null;

                return Result.Ok;
            }

            if (Fill(state, TimeSpan.FromSeconds(StallSeconds), idle: false, out var count) is Error stopped) {
                return stopped;
            }

            if (count == 0) {
                return Result.Ok;
            }
        }
    }

    private Result Exactly(State state, byte[] target) {
        var filled = 0;

        while (filled < target.Length) {
            var held = Math.Min(end - start, target.Length - filled);

            buffer.AsSpan(start, held).CopyTo(target.AsSpan(filled));
            start += held;
            filled += held;

            if (filled == target.Length) {
                break;
            }

            if (Fill(state, TimeSpan.FromSeconds(StallSeconds), idle: false, out var count) is Error stopped) {
                return stopped;
            }

            if (count == 0) {
                break;
            }
        }

        return Result.Ok;
    }

    private int EndOfHead(ref int scanned) {
        for (var i = start + scanned; i < end; i++) {
            if (buffer[i] != '\n') {
                continue;
            }

            if (i + 1 < end && buffer[i + 1] == '\n') {
                return i + 2;
            }

            if (i + 2 < end && buffer[i + 1] == '\r' && buffer[i + 2] == '\n') {
                return i + 3;
            }

            if (i + 2 >= end) {
                scanned = i - start;
                return -1;
            }
        }

        scanned = end - start;

        return -1;
    }

    private Result Fill(State state, TimeSpan wait, bool idle, out int count) {
        count = 0;

        if (Broken || Late) {
            return Result.Ok;
        }

        if (start == end) {
            start = end = 0;
        }
        else if (end == buffer.Length && start > 0) {
            buffer.AsSpan(start, end - start).CopyTo(buffer);
            end -= start;
            start = 0;
        }

        if (end == buffer.Length) {
            Array.Resize(ref buffer, buffer.Length * 2);
        }

        if (state.Scheduler.Share() is Error shared) {
            Broken = true;
            return shared;
        }

        using var cancel = new CancellationTokenSource();
        var receive = socket.ReceiveAsync(buffer.AsMemory(end), SocketFlags.None, cancel.Token).AsTask();
        var waited = Task.WhenAny(receive, Task.Delay(wait, cancel.Token));

        var stopped = state.Scheduler.Await(waited, waits: idle ? "waits for a request" : "waits for the rest of a request");
        var received = receive.IsCompleted;
        
        cancel.Cancel();

        if (stopped is Error) {
            Broken = true;
            return stopped;
        }

        if (!received) {
            Late = !idle;
            Broken = idle;

            return Result.Ok;
        }

        if (!receive.IsCompletedSuccessfully || receive.Result == 0) {
            Broken = true;
            return Result.Ok;
        }

        count = receive.Result;
        end += count;

        return Result.Ok;
    }

    public static bool Token(string text) =>
        text.Length > 0 && text.All(code => char.IsAsciiLetterOrDigit(code) || "!#$%&'*+-.^_`|~".Contains(code));

    private static (string Method, string Target, string Version)? Opening(string line) =>
        line.EndsWith('\r') && line[..^1].Split(' ') is [var method, var target, var version] && Token(method) && target.Length > 0 && !target.Any(code => code is < ' ' or '\x7F') && version is "HTTP/1.1" or "HTTP/1.0"
            ? (method, target, version)
            : null;

    private static (string Name, string Value)? Field(string line) {
        var colon = line.IndexOf(':');

        return colon > 0 && Token(line[..colon]) && !Controlled(line)
            ? (line[..colon], line[(colon + 1)..].Trim(' ', '\t'))
            : null;
    }

    private static bool Controlled(string text) =>
        text.Any(code => code is < ' ' and not '\t' or '\x7F');

    private static byte[] Refusal(int status) {
        var reason = Statuses.Reason(status);

        return Encoding.ASCII.GetBytes($"HTTP/1.1 {status} {reason}\r\nDate: {DateTime.UtcNow.ToString("R", CultureInfo.InvariantCulture)}\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {reason.Length}\r\nConnection: close\r\n\r\n{reason}");
    }
}

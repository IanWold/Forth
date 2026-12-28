using System.Globalization;
using System.Text;
using System.Text.Unicode;

namespace Forth;

internal class Request(Connection connection, string method, string target, string version) {
    public const int PartLimit = 1000;
    public const int PartHeadLimit = 16 * 1024;

    private readonly List<long> owned = [];
    private readonly Dictionary<string, (long Address, long Length)> kept = [];
    private readonly List<string> answering = [];

    public Connection Connection { get; } = connection;
    public string Method { get; } = method;
    public string Target { get; } = target;
    public string Version { get; } = version;
    public string Path { get; private set; } = "";
    public string? Moved { get; private set; }
    public List<(string Name, string Value)> Headers { get; } = [];
    public byte[] Body { get; set; } = [];
    public List<(string Name, string Value)> Query { get; } = [];
    public List<(string Name, string Value)> Fields { get; } = [];
    public List<FormPart> Parts { get; } = [];
    public bool KeepAlive { get; set; }
    public bool Answered { get; set; }
    public bool Closing { get; set; }
    public bool Head => Method == "HEAD";

    public string Header(string name) =>
        string.Join(", ", Headers.Where(header => header.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(header => header.Value));

    public bool HasHeader(string name) =>
        Headers.Exists(header => header.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public bool Lists(string name, string token) =>
        Header(name).Split(',').Any(part => part.Trim().Equals(token, StringComparison.OrdinalIgnoreCase));

    public bool Answers(string name) =>
        answering.Exists(line => line.StartsWith($"{name}:", StringComparison.OrdinalIgnoreCase));

    public void Add(string line) =>
        answering.Add(line);

    public int Understood() {
        var question = Target.IndexOf('?');
        var path = question < 0 ? Target : Target[..question];

        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) {
            var slash = path.IndexOf('/', path.IndexOf("//", StringComparison.Ordinal) + 2);
            path = slash < 0 ? "/" : path[slash..];
        }
        else if (path == "*") {
            if (Method != "OPTIONS" || question >= 0) {
                return 400;
            }
        }
        else if (!path.StartsWith('/')) {
            return 400;
        }

        if (Decoded(path, plus: false) is not { } decoded || decoded.Contains('\0') || decoded.Contains('\\') || Escapes(decoded)) {
            return 400;
        }

        Path = decoded;

        if (decoded != "*" && Cleaned(decoded) is var cleaned && cleaned != decoded) {
            Moved = question < 0 ? Encoded(cleaned) : $"{Encoded(cleaned)}{Target[question..]}";
        }

        if (question >= 0 && !Pairs(Target[(question + 1)..], Query)) {
            return 400;
        }

        var type = Header("Content-Type");

        if (Media(type, "application/x-www-form-urlencoded")) {
            return Pairs(Encoding.Latin1.GetString(Body), Fields) ? 0 : 400;
        }

        return Body.Length == 0 || !Media(type, "multipart/form-data") ? 0 : Multipart(Parameter(type, "boundary"));
    }

    public string Field(string name) {
        foreach (var (field, value) in Fields) {
            if (field == name) {
                return value;
            }
        }

        foreach (var part in Parts) {
            if (part.Name == name) {
                return part.FileName ?? Encoding.UTF8.GetString(Body, part.Start, part.Length);
            }
        }

        return "";
    }

    public string Asked(string name) {
        foreach (var (field, value) in Query) {
            if (field == name) {
                return value;
            }
        }

        return "";
    }

    public Result Own(State state, string key, Func<string> text, out long address, out long length) {
        if (kept.TryGetValue(key, out var held)) {
            (address, length) = held;
            return Result.Ok;
        }

        var made = text();
        length = 0;

        foreach (var _ in made.EnumerateRunes()) {
            length++;
        }

        if (length > Memory.Limit) {
            address = 0;
            return Errors.TooLong();
        }

        if (!state.Memory.TryAllocate(Math.Max(length, 1), out address)) {
            return Errors.Thrown(-59);
        }

        state.Memory.Store(address, made);
        owned.Add(address);
        kept[key] = (address, length);

        return Result.Ok;
    }

    public void Release(State state) {
        foreach (var address in owned) {
            state.Memory.TryFree(address);
        }

        owned.Clear();
        kept.Clear();
    }

    public byte[] Answer(int status, long length, List<string>? lines = null) {
        var head = new StringBuilder($"HTTP/1.1 {status} {Statuses.Reason(status)}\r\n");
        var empty = status is 204 or 304;

        if (lines is not null) {
            answering.Clear();
            answering.AddRange(lines);
        }

        if (!Answers("Date")) {
            head.Append(CultureInfo.InvariantCulture, $"Date: {DateTime.UtcNow:R}\r\n");
        }

        foreach (var line in answering) {
            head.Append(line).Append("\r\n");
        }

        if (!empty && !Answers("Content-Type")) {
            head.Append("Content-Type: text/plain; charset=utf-8\r\n");
        }

        if (!empty) {
            head.Append(CultureInfo.InvariantCulture, $"Content-Length: {length}\r\n");
        }

        if (Closing || !KeepAlive) {
            head.Append(Answers("Connection") ? "" : "Connection: close\r\n");
        }
        else if (Version == "HTTP/1.0") {
            head.Append("Connection: keep-alive\r\n");
        }

        return Encoding.UTF8.GetBytes(head.Append("\r\n").ToString());
    }

    public static string? Decoded(string text, bool plus) {
        var bytes = new List<byte>(text.Length);

        for (var i = 0; i < text.Length; i++) {
            var code = text[i];

            if (code == '%') {
                if (i + 2 >= text.Length || !byte.TryParse(text.AsSpan(i + 1, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)) {
                    return null;
                }

                bytes.Add(value);
                i += 2;
            }
            else {
                bytes.Add(plus && code == '+' ? (byte)' ' : (byte)code);
            }
        }

        var span = bytes.ToArray();

        return Utf8.IsValid(span) ? Encoding.UTF8.GetString(span) : null;
    }

    private static bool Escapes(string path) {
        var depth = 0;

        foreach (var segment in path.Split('/')) {
            if (segment == ".." && --depth < 0) {
                return true;
            }

            if (segment is not ("" or "." or "..")) {
                depth++;
            }
        }

        return false;
    }

    private static string Cleaned(string path) {
        List<string> segments = [];

        foreach (var segment in path.Split('/')) {
            if (segment == "..") {
                if (segments.Count > 0) {
                    segments.RemoveAt(segments.Count - 1);
                }
            }
            else if (segment is not ("" or ".")) {
                segments.Add(segment);
            }
        }

        var cleaned = $"/{string.Join('/', segments)}";

        return path.EndsWith('/') && cleaned != "/" ? $"{cleaned}/" : cleaned;
    }

    private static string Encoded(string path) {
        var text = new StringBuilder();

        foreach (var code in Encoding.UTF8.GetBytes(path)) {
            if (char.IsAsciiLetterOrDigit((char)code) || "-._~!$&'()*+,;=:@/".Contains((char)code)) {
                text.Append((char)code);
            }
            else {
                text.Append(CultureInfo.InvariantCulture, $"%{code:X2}");
            }
        }

        return text.ToString();
    }

    private static bool Pairs(string text, List<(string Name, string Value)> pairs) {
        foreach (var pair in text.Split('&', StringSplitOptions.RemoveEmptyEntries)) {
            var equals = pair.IndexOf('=');
            var name = Decoded(equals < 0 ? pair : pair[..equals], plus: true);
            var value = equals < 0 ? "" : Decoded(pair[(equals + 1)..], plus: true);

            if (name is null || value is null) {
                return false;
            }

            pairs.Add((name, value));
        }

        return true;
    }

    private static bool Media(string type, string expected) =>
        type.Split(';')[0].Trim().Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static string? Parameter(string header, string name) {
        foreach (var part in Split(header).Skip(1)) {
            var equals = part.IndexOf('=');

            if (equals > 0 && part[..equals].Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) {
                var value = part[(equals + 1)..].Trim();

                return value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? value[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\") : value;
            }
        }

        return null;
    }

    private static List<string> Split(string header) {
        List<string> parts = [];
        var start = 0;
        var quoted = false;

        for (var i = 0; i < header.Length; i++) {
            if (header[i] == '"' && (i == 0 || header[i - 1] != '\\')) {
                quoted = !quoted;
            }
            else if (header[i] == ';' && !quoted) {
                parts.Add(header[start..i]);
                start = i + 1;
            }
        }

        parts.Add(header[start..]);

        return parts;
    }

    private int Multipart(string? boundary) {
        if (string.IsNullOrEmpty(boundary) || boundary.Length > 70) {
            return 400;
        }

        var body = Body.AsSpan();
        var delimiter = Encoding.Latin1.GetBytes($"--{boundary}");
        var next = Encoding.Latin1.GetBytes($"\r\n--{boundary}");
        var at = body.StartsWith(delimiter) ? 0 : body.IndexOf(next) is >= 0 and var found ? found + 2 : -1;

        if (at < 0) {
            return 400;
        }

        at += delimiter.Length;

        while (true) {
            if (body[at..].StartsWith("--"u8)) {
                return 0;
            }

            while (at < body.Length && body[at] is (byte)' ' or (byte)'\t') {
                at++;
            }

            if (!body[at..].StartsWith("\r\n"u8)) {
                return 400;
            }

            at += 2;

            if (Parts.Count == PartLimit) {
                return 413;
            }

            var searched = body.Slice(at, Math.Min(body.Length - at, PartHeadLimit + 4));
            var ending = searched.IndexOf("\r\n\r\n"u8);

            if (ending < 0 && searched.Length == PartHeadLimit + 4) {
                return 413;
            }

            var close = ending < 0 ? -1 : body[(at + ending + 4)..].IndexOf(next);

            if (close < 0) {
                return 400;
            }

            var disposition = "";

            foreach (var line in Encoding.UTF8.GetString(body.Slice(at, ending)).Split("\r\n")) {
                var colon = line.IndexOf(':');

                if (colon > 0 && line[..colon].Trim().Equals("Content-Disposition", StringComparison.OrdinalIgnoreCase)) {
                    disposition = line[(colon + 1)..];
                }
            }

            var start = at + ending + 4;
            var name = Parameter(disposition, "name");
            var file = Parameter(disposition, "filename");

            if (name is null || file is null && !Utf8.IsValid(body.Slice(start, close))) {
                return 400;
            }

            Parts.Add(new(name, file, start, close));
            at = start + close + next.Length;
        }
    }
}

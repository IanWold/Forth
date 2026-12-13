namespace Forth;

public enum Role {
    Plain,
    Immediate,
    Parsing,
    Name,
    Number,
    Text,
    Comment,
    Unknown,
    Heading,
    Faint,
    Error,
    Warning,
    Selected,
    Prompt,
    Item,
}

public static class Theme {
    private static readonly Lazy<bool> Supported = new(() => ConsoleTerminal.EnableEscapes());
    private static readonly Lazy<bool> SupportedOnErrors = new(() => ConsoleTerminal.EnableEscapes(errors: true));

    private static readonly bool Basic = Environment.GetEnvironmentVariable("IANS_FORTH_THEME") is "terminal";
    private static readonly bool Exact = Environment.GetEnvironmentVariable("COLORTERM") is "truecolor" or "24bit";

    private static readonly string Pink = Color(0xF92672, 197);
    private static readonly string Green = Color(0xA6E22E, 148);
    private static readonly string Cyan = Color(0x66D9EF, 81);
    private static readonly string Purple = Color(0xAE81FF, 141);
    private static readonly string Yellow = Color(0xE6DB74, 186);
    private static readonly string Gray = Color(0x767676, 243);
    private static readonly string Orange = Color(0xFD971F, 208);

    public static bool Escapes => Supported.Value;

    public static bool Enabled => Environment.GetEnvironmentVariable("NO_COLOR") is null or "";

    public static bool OnErrors => Enabled && !Console.IsErrorRedirected && SupportedOnErrors.Value;

    public static string Paint(string text, Role role, bool enabled = true) =>
        enabled && text.Length > 0 && Code(role) is { Length: > 0 } code ? $"\e[{code}m{text}\e[0m" : text;

    private static string Color(int rgb, int index) =>
        Exact ? $"38;2;{rgb >> 16};{rgb >> 8 & 255};{rgb & 255}" : $"38;5;{index}";

    private static string Code(Role role) => role switch {
        Role.Heading => "1",
        Role.Unknown => "97;41",
        Role.Error => "31",
        Role.Selected => "7",
        Role.Item => "97;100",
        _ when Basic => role switch {
            Role.Name => "1",
            Role.Number => "36",
            Role.Text => "32",
            Role.Comment or Role.Faint => "2",
            Role.Warning => "33",
            Role.Prompt => "35",
            _ => "",
        },
        Role.Immediate => Pink,
        Role.Parsing or Role.Prompt => Green,
        Role.Name => Cyan,
        Role.Number => Purple,
        Role.Text => Yellow,
        Role.Comment or Role.Faint => Gray,
        Role.Warning => Orange,
        _ => "",
    };
}

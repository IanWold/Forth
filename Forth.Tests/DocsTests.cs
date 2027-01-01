using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth.Tests;

[Collection(Suite.Shared)]
public partial class DocsTests {
    private static readonly string Folder = Path.Combine(Suite.Root, "Docs");

    private static readonly string Template = Path.Combine(Suite.Root, "Templates/package");

    private static readonly string Readings = Path.Combine(Suite.Root, "Examples/readings");

    private const string ReadingsUrl = "https://github.com/IanWold/forth-weather-readings";

    private static readonly string[] Unformatted = [
        ": .BOTH ( celsius -- ) DUP",
        ": .RECEIPT ( loaves rolls -- ) .\"",
        "    0 ?DO\n    I 3 MOD",
        ": SPLIT-BILL ( total people tip -- share ) {:",
        ": AVERAGE ( t1 t2 -- t )\n  + 2 / ;",
    ];

    public const string SleepsInC = "CallingC.md";

    public static TheoryData<string> Pages =>
        [.. Directory.GetFiles(Folder, "*.md").Select(path => Path.GetFileName(path)).Order()];

    public static TheoryData<string> Awake =>
        [.. Directory.GetFiles(Folder, "*.md").Select(path => Path.GetFileName(path)).Where(page => page != SleepsInC).Order()];

    [Theory(Timeout = 60_000)]
    [MemberData(nameof(Awake))]
    public Task Examples(string page) =>
        Check(page, TestContext.Current.CancellationToken);

    internal static async Task Check(string page, CancellationToken cancellation) {
        WebServer.Start();

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(DocsTests), Path.GetFileNameWithoutExtension(page)));
        var previous = Environment.CurrentDirectory;
        var folder = workspace;
        var printed = new StringWriter();
        var relay = new Relay(printed);
        var output = new Output(relay);
        var text = await File.ReadAllTextAsync(Path.Combine(Folder, page), cancellation);
        var screen = text.Contains("```prompt\n", StringComparison.Ordinal) ? new Screen(200) { Colors = false } : null;
        var interpreter = new Interpreter(output, new Input(TextReader.Null), terminal: screen, errors: relay);

        interpreter.CheckLifetimes();

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(workspace, name));
        }

        Environment.CurrentDirectory = workspace;

        try {
            var repositories = Repository().Matches(text).Select(match => match.Groups["name"].Value).Distinct().ToList();
            var readings = text.Contains(ReadingsUrl, StringComparison.Ordinal);
            var remotes = new Uri(Path.Combine(workspace, ".remotes")).AbsoluteUri;

            if (repositories.Count > 0 || readings) {
                await File.WriteAllTextAsync(Path.Combine(workspace, ".gitconfig"), $"[init]\n\tdefaultBranch = main\n[url \"{remotes}/\"]\n\tinsteadOf = https://github.com/you/\n[url \"{remotes}/forth-weather-readings\"]\n\tinsteadOf = {ReadingsUrl}\n", cancellation);
            }

            if (readings) {
                Assert.Empty(await Run($"""
                    git init -q .readings
                    cp -R '{Readings}/.' .readings
                    git -C .readings add -A
                    git -C .readings commit -q -m 'Keep the readings'
                    git -C .readings tag v0.1.0
                    git clone -q --bare .readings .remotes/forth-weather-readings
                    rm -rf .readings
                    """
                ));
            }

            foreach (var name in repositories) {
                Assert.Empty(await Run($"""
                    git init -q .template
                    cp -R '{Template}/.' .template
                    git -C .template add -A
                    git -C .template commit -q -m 'Initial commit'
                    git clone -q --bare .template .remotes/{name}
                    rm -rf .template
                    """
                ));
            }

            foreach (Match block in Block().Matches(text)) {
                var body = block.Groups["body"].Value;

                switch (block.Groups["info"].Value.Split(' ')) {
                    case [_, var file]:
                        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(workspace, file))!);
                        await File.WriteAllTextAsync(Path.Combine(workspace, file), file.EndsWith(".csproj", StringComparison.Ordinal) ? Reference().Replace(body, _ => $"Include=\"{Path.Combine(Suite.Root, "Forth", "Forth.csproj")}\"") : body, cancellation);
                        break;

                    case ["forth"]:
                        foreach (Match example in HelpTests.Example().Matches(string.Join('\n', body.Split('\n').Select(line => $"    {line}")))) {
                            printed.GetStringBuilder().Clear();

                            var result = interpreter.Interpret(example.Groups["code"].Value);

                            interpreter.ReportWarnings();

                            if (result is Error error) {
                                printed.WriteLine(error.Message);
                            }

                            Assert.Equal(
                                example.Groups["output"].Captures.Select(capture => capture.Value.Trim()),
                                Suite.ExampleTime(printed.ToString()).Trim().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                            );
                        }

                        break;

                    case ["prompt"]:
                        var transcript = Transcript(body.Split('\n'));
                        var errors = Console.Error;

                        output.EndLine();
                        interpreter.State.Stack.Clear();
                        interpreter.State.Floats.Clear();
                        interpreter.State.Bigs.Clear();
                        screen!.Write("\e[H\e[J");
                        relay.Use(screen.Writer, terminal: true);
                        Console.SetError(relay);

                        try {
                            foreach (var line in transcript.Where(line => line.StartsWith("||>", StringComparison.Ordinal) || line.StartsWith("...", StringComparison.Ordinal))) {
                                screen.Type($"{(line[3..] is [' ', .. var typed] ? typed : line[3..])}\r");
                            }

                            screen.Type("\x04");
                            interpreter.RunPrompt();
                        }
                        finally {
                            Console.SetError(errors);
                            output.Indent("");
                            relay.Use(printed, terminal: false);
                        }

                        Assert.Equal(transcript, Transcript(screen.Lines.SkipWhile(line => !line.StartsWith("||>", StringComparison.Ordinal))));
                        break;

                    case ["console"]:
                        foreach (Match command in Command().Matches(body)) {
                            if (command.Groups["command"].Value.Split(' ') is ["cd", var next]) {
                                folder = Path.GetFullPath(next, folder);
                                continue;
                            }

                            var expected = Lines(command.Groups["output"].Value);
                            var shown = await Run(command.Groups["command"].Value);

                            Assert.Equal(
                                expected,
                                expected.Any(line => line.EndsWith("[lowercase]", StringComparison.Ordinal))
                                    ? shown
                                    : Lines(Formatted.WithoutCase(string.Join('\n', shown)))
                            );
                        }

                        break;
                }
            }

            Assert.False(interpreter.IsDefining);
        }
        finally {
            Suite.EndProgram(interpreter);
            Environment.CurrentDirectory = previous;
        }

        async Task<string[]> Run(string command) {
            var start = new ProcessStartInfo("sh", ["-c", $"exec 2>&1\n{command}"]) {
                WorkingDirectory = folder,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
            };

            start.Environment["PATH"] = $"{AppContext.BaseDirectory}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}";
            start.Environment["XDG_DATA_HOME"] = Path.Combine(workspace, ".home");
            start.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(workspace, ".gitconfig");
            start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
            start.Environment["DOTNET_NOLOGO"] = "1";
            start.Environment["GIT_AUTHOR_NAME"] = start.Environment["GIT_COMMITTER_NAME"] = "Ada Lovelace";
            start.Environment["GIT_AUTHOR_EMAIL"] = start.Environment["GIT_COMMITTER_EMAIL"] = "ada@example.com";

            using var shell = Process.Start(start)!;
            shell.StandardInput.Close();

            var output = await shell.StandardOutput.ReadToEndAsync(cancellation);
            await shell.WaitForExitAsync(cancellation);

            return Lines(Suite.ExampleTime(output));
        }

        static string[] Lines(string text) =>
            text.Length == 0 ? [] : [.. text.TrimEnd('\n').Split('\n').Select(line => line.TrimEnd())];
    }

    [Theory(Timeout = 60_000)]
    [MemberData(nameof(Pages))]
    public async Task Layout(string page) {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(DocsTests), nameof(Layout), Path.GetFileNameWithoutExtension(page)));
        List<string> files = [];

        foreach (Match block in Block().Matches(await File.ReadAllTextAsync(Path.Combine(Folder, page), cancellation))) {
            var body = block.Groups["body"].Value;

            if (block.Groups["info"].Value.Split(' ') is not ["forth", .. var named] || Unformatted.Any(body.Contains)) {
                continue;
            }

            var file = named is [var name] ? name : $"block-{files.Count + 1}.fth";

            if (files.Contains(file)) {
                file = Path.Combine($"again-{files.Count + 1}", file);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(workspace, file))!);
            await File.WriteAllTextAsync(Path.Combine(workspace, file), body, cancellation);
            files.Add(file);
        }

        if (files.Count > 0) {
            var (status, output, errors) = Formatted.WithoutCase(Formatted.Run(workspace, ["--format", "--check", .. files], cancellation));

            Assert.DoesNotContain(": warning: ", errors, StringComparison.Ordinal);
            Assert.Equal((0, ""), (status, output));
        }
    }

    private static string[] Transcript(IEnumerable<string> lines) {
        List<string> kept = [.. lines.Select(line => line.TrimEnd())];

        while (kept is [.., "" or "||>"]) {
            kept.RemoveAt(kept.Count - 1);
        }

        return [.. kept];
    }

    private class Relay(TextWriter to) : TextWriter {
        private TextWriter to = to;
        private bool terminal;

        public override Encoding Encoding => to.Encoding;

        public void Use(TextWriter writer, bool terminal) {
            to = writer;
            this.terminal = terminal;
            NewLine = writer.NewLine;
        }

        public override void Write(char value) {
            if (terminal && value == '\n') {
                to.Write('\r');
            }

            to.Write(value);
        }

        public override void Flush() =>
            to.Flush();
    }

    [GeneratedRegex(@"^```(?<info>.*)\n(?<body>(?:(?!```).*\n)*)```$", RegexOptions.Multiline)]
    private static partial Regex Block();

    [GeneratedRegex(@"^\$ (?<command>.*)\n(?<output>(?:(?!\$ ).*\n)*)", RegexOptions.Multiline)]
    private static partial Regex Command();

    [GeneratedRegex(@"Include=""[^""]*Forth/Forth\.csproj""")]
    private static partial Regex Reference();

    [GeneratedRegex(@"^\$ git clone (?:-q )?https://github\.com/you/(?<name>[\w-]+)", RegexOptions.Multiline)]
    private static partial Regex Repository();
}

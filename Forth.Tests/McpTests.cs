using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace Forth.Tests;

public class McpTests {
    private const string Spin = """
        : SPIN ( -- )  BEGIN AGAIN ;
        S" started" STDERR WRITE-LINE THROW  SPIN
        """;

    private static string Forth =>
        Path.Combine(AppContext.BaseDirectory, "ians-forth");

    public static TheoryData<string, string, string[]> Commands => new() {
        { "search_words", """{"text":"read a line"}""", ["--search", "read a line"] },
        { "describe_word", """{"name":"[']"}""", ["--help", "[']"] },
        { "describe_word", """{"name":"PUMPKIN"}""", ["--help", "PUMPKIN"] },
        { "describe_word", """{"name":"Dup"}""", ["--help", "Dup"] },
        { "list_words", "{}", ["--words"] },
        { "list_words", """{"set":"tasks"}""", ["--words", "tasks"] },
        { "check_files", """{"files":["broken.fth","garden.fth"]}""", ["--check", "broken.fth", "garden.fth"] },
        { "run_tests", """{"files":["checks.fth"],"cover":true}""", ["--test", "--cover", "checks.fth"] },
        { "run_tests", """{"files":["checks.fth:3"]}""", ["--test", "checks.fth:3"] },
        { "run_code", """{"code":"INCLUDE garden.fth  3 WATER  HARVEST ."}""", ["-e", "INCLUDE garden.fth  3 WATER  HARVEST ."] },
        { "run_code", """{"file":"show.fth","arguments":["-v","rows of beans"]}""", ["show.fth", "-v", "rows of beans"] },
        { "run_code", """{"code":"2 (BYE)"}""", ["-e", "2 (BYE)"] },
    };

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Commands))]
    public async Task EachToolGivesWhatItsCommandGives(string tool, string arguments, string[] command) {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Garden($"{nameof(EachToolGivesWhatItsCommandGives)}-{tool}-{string.Concat(string.Concat(command).Where(char.IsLetterOrDigit))}");
        var replies = await Converse(workspace, [Call(1, tool, JsonNode.Parse(arguments)!.AsObject())], cancellation);

        using var forth = Process.Start(new ProcessStartInfo(Forth, ["--json", .. command]) {
            WorkingDirectory = workspace,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;

        forth.StandardInput.Close();

        var printed = await forth.StandardOutput.ReadToEndAsync(cancellation);

        await forth.WaitForExitAsync(cancellation);

        var result = Assert.Single(replies)!["result"]!;
        var expected = JsonNode.Parse(printed);

        Assert.True(JsonNode.DeepEquals(expected, result["structuredContent"]), $"{result["structuredContent"]}\nisn't\n{printed}");
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse((string)result["content"]![0]!["text"]!)));
        Assert.Equal(forth.ExitCode == 2, (bool)result["isError"]!);
    }

    [Fact(Timeout = 30_000)]
    public async Task ClientsOfEitherVersionGetTheSameTools() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace($"{nameof(McpTests)}-{nameof(ClientsOfEitherVersionGetTheSameTools)}");
        var replies = await Converse(
            workspace,
            [
                Request(1, "tools/list", new JsonObject { ["_meta"] = Meta() }),
                Request(2, "initialize", new JsonObject { ["protocolVersion"] = "2025-11-25", ["capabilities"] = new JsonObject(), ["clientInfo"] = new JsonObject { ["name"] = "editor", ["version"] = "1.0" } }),
                """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
                Request(3, "tools/list", null),
            ],
            cancellation
        );
        var modern = replies[0]!["result"]!.AsObject();
        var legacy = replies[2]!["result"]!.AsObject();

        Assert.Equal(["resultType", "tools", "ttlMs", "cacheScope", "_meta"], modern.Select(member => member.Key));
        Assert.Equal(["tools"], legacy.Select(member => member.Key));
        Assert.True(JsonNode.DeepEquals(modern["tools"], legacy["tools"]));
        Assert.Equal(
            ["search_words", "describe_word", "list_words", "check_files", "run_tests", "run_code"],
            legacy["tools"]!.AsArray().Select(tool => (string)tool!["name"]!)
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task ACancelledCallGetsNoReplyAndItsProgramStops() {
        var cancellation = TestContext.Current.CancellationToken;
        using var server = Start(Suite.CreateWorkspace($"{nameof(McpTests)}-{nameof(ACancelledCallGetsNoReplyAndItsProgramStops)}"));

        try {
            await Send(server, Call(1, "run_code", new JsonObject { ["code"] = Spin }), cancellation);

            Assert.Equal("started", await server.StandardError.ReadLineAsync(cancellation));

            await Send(server, Call(2, "run_code", new JsonObject { ["code"] = "2 ." }), cancellation);
            await Send(server, """{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":2,"reason":"No longer needed"}}""", cancellation);
            await Send(server, """{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":1,"reason":"No longer needed"}}""", cancellation);
            await Send(server, Call(3, "run_code", new JsonObject { ["code"] = "3 ." }), cancellation);

            var reply = JsonNode.Parse((await server.StandardOutput.ReadLineAsync(cancellation))!)!;

            Assert.Equal((3, "3 "), ((int)reply["id"]!, (string)reply["result"]!["structuredContent"]!["output"]!));

            server.StandardInput.Close();

            Assert.Equal("", await server.StandardOutput.ReadToEndAsync(cancellation));
            Assert.Equal("", await server.StandardError.ReadToEndAsync(cancellation));

            await server.WaitForExitAsync(cancellation);

            Assert.Equal(0, server.ExitCode);
        }
        finally {
            server.Kill(entireProcessTree: true);
        }
    }

    [Theory(Timeout = 30_000)]
    [InlineData("TERM", 143)]
    [InlineData("INT", 130)]
    [InlineData("HUP", 129)]
    public async Task ASignalStopsTheRunningProgramToo(string signal, int code) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        using var server = Start(Suite.CreateWorkspace($"{nameof(McpTests)}-{nameof(ASignalStopsTheRunningProgramToo)}-{signal}"));

        try {
            await Send(server, Call(1, "run_code", new JsonObject { ["code"] = Spin }), cancellation);

            Assert.Equal("started", await server.StandardError.ReadLineAsync(cancellation));

            using (var kill = Process.Start("kill", [$"-{signal}", server.Id.ToString()])!) {
                await kill.WaitForExitAsync(cancellation);
            }

            Assert.Equal("", await server.StandardOutput.ReadToEndAsync(cancellation));
            Assert.Equal("", await server.StandardError.ReadToEndAsync(cancellation));

            await server.WaitForExitAsync(cancellation);

            Assert.Equal(code, server.ExitCode);
        }
        finally {
            server.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task AProgramThatEndsWithoutItsDocumentIsAnError() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Ends the program with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace($"{nameof(McpTests)}-{nameof(AProgramThatEndsWithoutItsDocumentIsAnError)}");
        var replies = await Converse(workspace, [Call(1, "run_code", new JsonObject { ["code"] = """S" kill -9 $PPID" SYSTEM""" })], cancellation);
        var result = Assert.Single(replies)!["result"]!;

        Assert.True((bool)result["isError"]!);
        Assert.Equal(
            "ians-forth ended with exit status 137 without printing a JSON document.",
            (string)Assert.Single(result["structuredContent"]!["diagnostics"]!.AsArray())!["message"]!
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task AnOverlongLineIsRefusedAndTheNextOneAnswered() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace($"{nameof(McpTests)}-{nameof(AnOverlongLineIsRefusedAndTheNextOneAnswered)}");
        var replies = await Converse(
            workspace,
            async server => {
                var padding = new string('x', 1024 * 1024);

                await server.StandardInput.WriteAsync("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\",\"params\":{\"padding\":\"".AsMemory(), cancellation);

                for (var megabyte = 0; megabyte <= 64; megabyte++) {
                    await server.StandardInput.WriteAsync(padding.AsMemory(), cancellation);
                }

                await Send(server, "\"}}", cancellation);
                await Send(server, Request(2, "ping", null), cancellation);
            },
            cancellation
        );

        Assert.Equal(
            [
                """{"jsonrpc":"2.0","id":null,"error":{"code":-32700,"message":"Requires a message of at most 64 MiB."}}""",
                """{"jsonrpc":"2.0","id":2,"result":{}}""",
            ],
            replies.Select(reply => reply!.ToJsonString())
        );
    }

    private static async Task<string> Garden(string name) {
        var workspace = Suite.CreateWorkspace($"{nameof(McpTests)}-{name}");
        (string Path, string Text)[] files = [
            ("garden.fth", """
                : WATER ( litres -- )  ." Watering with " . ." litres" CR ;
                : SEEDS ( packets -- seeds )  50 * ;
                : HARVEST ( -- n )  12 ;

                """),
            ("checks.fth", """
                INCLUDE garden.fth
                T{ 2 SEEDS -> 100 }T
                T{ 3 SEEDS -> 140 }T

                """),
            ("broken.fth", """
                : TOMATOES ( n -- n )  DUP ;
                : PLANT ( -- )  PUMPKIN ;

                """),
            ("show.fth", """
                : SHOW ( -- )  BEGIN  NEXT-ARG DUP WHILE  TYPE ." |"  REPEAT  2DROP ;
                SHOW

                """),
        ];

        foreach (var (path, text) in files) {
            await File.WriteAllTextAsync(Path.Combine(workspace, path), text, TestContext.Current.CancellationToken);
        }

        return workspace;
    }

    private static Task<List<JsonNode?>> Converse(string workspace, string[] messages, CancellationToken cancellation) =>
        Converse(
            workspace,
            async server => {
                foreach (var message in messages) {
                    await Send(server, message, cancellation);
                }
            },
            cancellation
        );

    private static async Task<List<JsonNode?>> Converse(string workspace, Func<Process, Task> talk, CancellationToken cancellation) {
        using var server = Start(workspace);

        try {
            var errors = server.StandardError.ReadToEndAsync(cancellation);
            var printed = server.StandardOutput.ReadToEndAsync(cancellation);

            await talk(server);

            server.StandardInput.Close();

            await server.WaitForExitAsync(cancellation);

            Assert.Equal((0, ""), (server.ExitCode, await errors));

            return [.. (await printed).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => JsonNode.Parse(line))];
        }
        finally {
            server.Kill(entireProcessTree: true);
        }
    }

    private static Process Start(string workspace) =>
        Process.Start(new ProcessStartInfo(Forth, ["--mcp"]) {
            WorkingDirectory = workspace,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        })!;

    private static async Task Send(Process server, string message, CancellationToken cancellation) {
        await server.StandardInput.WriteAsync($"{message}\n".AsMemory(), cancellation);
        await server.StandardInput.FlushAsync(cancellation);
    }

    private static string Call(int id, string tool, JsonObject arguments) =>
        Request(id, "tools/call", new JsonObject { ["name"] = tool, ["arguments"] = arguments, ["_meta"] = Meta() });

    private static string Request(int id, string method, JsonObject? parameters) {
        var request = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method };

        if (parameters is not null) {
            request["params"] = parameters;
        }

        return request.ToJsonString();
    }

    private static JsonObject Meta() =>
        new() {
            ["io.modelcontextprotocol/protocolVersion"] = "2026-07-28",
            ["io.modelcontextprotocol/clientCapabilities"] = new JsonObject(),
        };
}

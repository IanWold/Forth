using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Forth.Tests;

public class HashComparisonTests {
    private const int Seed = 61;

    [Fact(Timeout = 120_000)]
    public async Task HashesMatchDotNet() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(HashesMatchDotNet));
        var random = new Random(Seed);
        var program = new StringBuilder(": .HEX ( addr u -- )  >HEX TYPE CR ;\nVARIABLE INPUT\nVARIABLE SECRET\n");
        var expected = new List<(string Case, string Hex)>();

        for (var length = 0; length <= 1100; length++) {
            var message = Bytes(random, length);

            program.Append($"S\" {Convert.ToHexStringLower(message)}\" HEX> INPUT $!  INPUT $@ SHA1 .HEX  INPUT $@ SHA256 .HEX  INPUT $@ SHA512 .HEX  INPUT $@ MD5 .HEX\n");
            expected.Add(($"SHA1 of {length} bytes", Convert.ToHexStringLower(SHA1.HashData(message))));
            expected.Add(($"SHA256 of {length} bytes", Convert.ToHexStringLower(SHA256.HashData(message))));
            expected.Add(($"SHA512 of {length} bytes", Convert.ToHexStringLower(SHA512.HashData(message))));
            expected.Add(($"MD5 of {length} bytes", Convert.ToHexStringLower(MD5.HashData(message))));
        }

        for (var signature = 0; signature < 300; signature++) {
            var key = Bytes(random, random.Next(0, 301));
            var message = Bytes(random, random.Next(0, 301));

            program.Append($"S\" {Convert.ToHexStringLower(message)}\" HEX> INPUT $!  S\" {Convert.ToHexStringLower(key)}\" HEX> SECRET $!  INPUT $@ SECRET $@ HMAC-SHA1 .HEX  INPUT $@ SECRET $@ HMAC-SHA256 .HEX  INPUT $@ SECRET $@ HMAC-SHA512 .HEX\n");
            expected.Add(($"HMAC-SHA1 with a {key.Length}-byte key of {message.Length} bytes", Convert.ToHexStringLower(HMACSHA1.HashData(key, message))));
            expected.Add(($"HMAC-SHA256 with a {key.Length}-byte key of {message.Length} bytes", Convert.ToHexStringLower(HMACSHA256.HashData(key, message))));
            expected.Add(($"HMAC-SHA512 with a {key.Length}-byte key of {message.Length} bytes", Convert.ToHexStringLower(HMACSHA512.HashData(key, message))));
        }

        for (var derivation = 0; derivation < 40; derivation++) {
            var password = Bytes(random, random.Next(1, 65));
            var salt = Bytes(random, random.Next(1, 65));
            var rounds = random.Next(1, 3001);

            program.Append($"S\" {Convert.ToHexStringLower(password)}\" HEX> SECRET $!  S\" {Convert.ToHexStringLower(salt)}\" HEX> INPUT $!  SECRET $@ INPUT $@ {rounds} PBKDF2-SHA256 .HEX\n");
            expected.Add(($"PBKDF2-SHA256 of a {password.Length}-byte password and a {salt.Length}-byte salt with {rounds} rounds", Convert.ToHexStringLower(Rfc2898DeriveBytes.Pbkdf2(password, salt, rounds, HashAlgorithmName.SHA256, 32))));
        }

        program.Append("INPUT $FREE  SECRET $FREE\n");

        await File.WriteAllTextAsync(Path.Combine(workspace, "hashes.fth"), program.ToString(), cancellation);

        using var forth = Process.Start(new ProcessStartInfo(Binary(), ["hashes.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            forth.StandardInput.Close();
            await forth.WaitForExitAsync(cancellation);

            Assert.Equal("", await errors);
            Assert.Equal(0, forth.ExitCode);

            var lines = (await output).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')).ToList();

            var differences = expected.Zip(lines).Where(pair => pair.First.Hex != pair.Second).Select(pair => $"{pair.First.Case}: .NET gives {pair.First.Hex}, Ian's Forth {pair.Second}").ToList();

            Assert.Equal(expected.Count, lines.Count);
            Assert.True(differences.Count == 0, string.Join('\n', differences));
        }
        finally {
            forth.Kill();
        }
    }

    private static string Binary() {
        var path = Environment.GetEnvironmentVariable("IANS_FORTH") is { Length: > 0 } named ? Path.GetFullPath(named) : Path.Combine(AppContext.BaseDirectory, "ians-forth");

        return OperatingSystem.IsWindows() && !File.Exists(path) && File.Exists($"{path}.exe") ? $"{path}.exe" : path;
    }

    private static byte[] Bytes(Random random, int length) {
        var bytes = new byte[length];

        random.NextBytes(bytes);

        return bytes;
    }
}

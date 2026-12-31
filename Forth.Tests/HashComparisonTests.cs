using System.Security.Cryptography;
using System.Text;

namespace Forth.Tests;

public class HashComparisonTests {
    private const int Seed = 61;

    private static readonly string Saved = Path.Combine(Suite.Root, "Forth.Tests/Programs/vectors/dotnet/hashes.txt");

    [Fact]
    public async Task SavedHashesMatchDotNet() =>
        Assert.Equal(Hashes(), (await File.ReadAllTextAsync(Saved, TestContext.Current.CancellationToken)).ReplaceLineEndings("\n"));

    private static string Hashes() {
        static string Line(string name, byte[] bytes) =>
            bytes.Length == 0 ? $"{name} =\n" : $"{name} = {Convert.ToHexStringLower(bytes)}\n";

        var random = new Random(Seed);
        var text = new StringBuilder($"# .NET's results for random inputs from System.Random with seed {Seed}, which vectortest.fth checks Ian's Forth against and HashComparisonTests checks against .NET.\n");

        for (var length = 0; length <= 1100; length++) {
            var message = Bytes(random, length);

            text.Append('\n').Append(Line("Msg", message));
            text.Append(Line("SHA1", SHA1.HashData(message))).Append(Line("SHA256", SHA256.HashData(message)));
            text.Append(Line("SHA512", SHA512.HashData(message))).Append(Line("MD5", MD5.HashData(message)));
        }

        for (var signature = 0; signature < 300; signature++) {
            var key = Bytes(random, random.Next(0, 301));
            var message = Bytes(random, random.Next(0, 301));

            text.Append('\n').Append(Line("Key", key)).Append(Line("Msg", message));
            text.Append(Line("HMAC-SHA1", HMACSHA1.HashData(key, message))).Append(Line("HMAC-SHA256", HMACSHA256.HashData(key, message)));
            text.Append(Line("HMAC-SHA512", HMACSHA512.HashData(key, message)));
        }

        for (var derivation = 0; derivation < 40; derivation++) {
            var password = Bytes(random, random.Next(1, 65));
            var salt = Bytes(random, random.Next(1, 65));
            var rounds = random.Next(1, 3001);

            text.Append('\n').Append(Line("Password", password)).Append(Line("Salt", salt)).Append($"Rounds = {rounds}\n");
            text.Append(Line("PBKDF2-SHA256", Rfc2898DeriveBytes.Pbkdf2(password, salt, rounds, HashAlgorithmName.SHA256, 32)));
        }

        return text.ToString();
    }

    private static byte[] Bytes(Random random, int length) {
        var bytes = new byte[length];

        random.NextBytes(bytes);

        return bytes;
    }
}

namespace Forth.Tests;

[Collection(Suite.Shared)]
public class SupplementalTests {
    private static readonly string Folder = Path.GetDirectoryName(SupplementalSuite.Runner)!;

    private static readonly string Original = Path.Combine(Suite.Root, Path.GetDirectoryName(StandardFloatSuite.Runner)!, StandardFloatSuite.Adapted);

    private static readonly string Copy = Path.Combine(Suite.Root, Folder, StandardFloatSuite.Adapted);

    [Fact]
    public void CopyKeepsTheOriginalNumbersAndPatterns() {
        var original = Code(Original);
        var copy = Code(Copy);
        var (originalStart, originalEnd) = Replaced(original);
        var (copyStart, copyEnd) = Replaced(copy);

        Assert.Equal(original[..originalStart], copy[..copyStart]);
        Assert.Equal(original[originalEnd..], copy[copyEnd..]);
    }

    [Fact]
    public void WrongPatternsFail() {
        var failures = Assess(
            nameof(WrongPatternsFail),
            text => text.Replace("r4 L@  ->  3f800000 }t", "r4 L@  ->  3f800001 }t").Replace("3ff00000 00000001 }t", "3ff00000 00000002 }t")
        );

        Assert.Equal(
            [
                "INCORRECT RESULT: hex_t{  r4 L@  ->  3f800001 }t",
                "INCORRECT RESULT: hex_t{  r8 2L@ -> 3ff00000 00000002 }t",
            ],
            failures[StandardFloatSuite.Adapted].Split(Environment.NewLine)
        );
    }

    [Fact]
    public void StoppingBeforeTheEndFails() {
        var failures = Assess(nameof(StoppingBeforeTheEndFails), text => text.Replace("BASE !", "BYE BASE !"));

        Assert.Equal("Stopped before the end of the file.", failures[StandardFloatSuite.Adapted]);
    }

    private static string[] Code(string path) =>
        [
            .. File.ReadAllLines(path)
                .Select(line => string.Join(' ', line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).TakeWhile(word => word != "\\")))
                .Where(line => line.Length > 0),
        ];

    private static (int Start, int End) Replaced(string[] code) {
        var start = Array.FindIndex(code, line => line.EndsWith(" constant SYSTEM_PREC", StringComparison.Ordinal));
        var end = Array.FindIndex(code, line => line.StartsWith(": !r ", StringComparison.Ordinal));

        Assert.True(start >= 0 && end > start, "The words that read the patterns are no longer between SYSTEM_PREC and !r.");

        return (start, end);
    }

    private static Dictionary<string, string> Assess(string test, Func<string, string> change) {
        var root = Suite.CreateWorkspace(Path.Combine(nameof(SupplementalTests), test));

        foreach (var file in Suite.Files(SupplementalSuite.Runner).Append(Path.GetFileName(SupplementalSuite.Runner))) {
            var text = File.ReadAllText(Path.Combine(Suite.Root, Folder, file));
            var copy = new FileInfo(Path.Combine(root, Folder, file));

            copy.Directory!.Create();
            File.WriteAllText(copy.FullName, file == StandardFloatSuite.Adapted ? change(text) : text);
        }

        return Suite.Assess(Path.Combine(root, SupplementalSuite.Runner), Path.Combine(nameof(SupplementalTests), test, "run"));
    }
}

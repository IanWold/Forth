namespace Forth.Tests;

public class Runner(StandardCoreSuite core, StandardFloatSuite floats, ExtendedSuite extended) : IClassFixture<StandardCoreSuite>, IClassFixture<StandardFloatSuite>, IClassFixture<ExtendedSuite> {
    public static TheoryData<string> CoreFiles =>
        [.. Suite.Files(StandardCoreSuite.Runner)];

    public static TheoryData<string> FloatFiles =>
        [.. Suite.Files(StandardFloatSuite.Runner)];

    public static TheoryData<string> ExtendedFiles =>
        [.. Suite.Files(ExtendedSuite.Runner)];

    [Theory]
    [MemberData(nameof(CoreFiles))]
    public void Core(string file) =>
        core.Check(file);

    [Theory]
    [MemberData(nameof(FloatFiles))]
    public void Float(string file) {
        Assert.SkipWhen(file == "fpio-test.4th", "Requires byte-addressed memory.");
        floats.Check(file);
    }

    [Theory]
    [MemberData(nameof(ExtendedFiles))]
    public void Extended(string file) =>
        extended.Check(file);
}

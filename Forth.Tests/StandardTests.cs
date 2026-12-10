namespace Forth.Tests;

public class StandardTests(CoreSuite core, FloatSuite floats) : IClassFixture<CoreSuite>, IClassFixture<FloatSuite> {
    public static TheoryData<string> CoreFiles =>
        [.. Suite.Files("runtests.fth")];

    public static TheoryData<string> FloatFiles =>
        [.. Suite.Files("fp/runfptests.fth")];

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
}

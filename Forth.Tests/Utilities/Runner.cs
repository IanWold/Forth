namespace Forth.Tests;

public class Runner(
    StandardCoreSuite core,
    StandardFloatSuite floats,
    ExtendedSuite extended,
    SupplementalSuite supplemental
) : IClassFixture<StandardCoreSuite>, IClassFixture<StandardFloatSuite>, IClassFixture<ExtendedSuite>, IClassFixture<SupplementalSuite> {
    public const string Adapted = "fpio-test.4th";

    public const string ReadsBytes = "It reads the bits of each number a byte at a time, and an address here holds a whole cell, so Supplemental runs its tests on a copy that reads cells.";

    public static TheoryData<string> CoreFiles =>
        [.. Suite.Files(StandardCoreSuite.Runner)];

    public static TheoryData<string> FloatFiles =>
        [.. Suite.Files(StandardFloatSuite.Runner)];

    public static TheoryData<string> ExtendedFiles =>
        [.. Suite.Files(ExtendedSuite.Runner)];

    public static TheoryData<string> SupplementalFiles =>
        [.. Suite.Files(SupplementalSuite.Runner)];

    [Theory]
    [MemberData(nameof(CoreFiles))]
    public void Core(string file) =>
        core.Check(file);

    [Theory]
    [MemberData(nameof(FloatFiles))]
    public void Float(string file) {
        Assert.SkipWhen(file == Adapted, ReadsBytes);
        floats.Check(file);
    }

    [Theory]
    [MemberData(nameof(ExtendedFiles))]
    public void Extended(string file) =>
        extended.Check(file);

    [Theory]
    [MemberData(nameof(SupplementalFiles))]
    public void Supplemental(string file) =>
        supplemental.Check(file);
}

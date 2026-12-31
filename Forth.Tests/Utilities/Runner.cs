namespace Forth.Tests;

[Collection(Suite.Alone)]
public class Runner(
    StandardCoreSuite core,
    StandardFloatSuite floats,
    ExtendedSuite extended,
    SupplementalSuite supplemental
) : IClassFixture<StandardCoreSuite>, IClassFixture<StandardFloatSuite>, IClassFixture<ExtendedSuite>, IClassFixture<SupplementalSuite> {
    public static TheoryData<string> CoreFiles =>
        [.. Suite.Files(StandardCoreSuite.Runner)];

    public static TheoryData<string> FloatFiles =>
        [.. Suite.Files(StandardFloatSuite.Runner).Except([StandardFloatSuite.Adapted])];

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
    public void Float(string file) =>
        floats.Check(file);

    [Theory]
    [MemberData(nameof(ExtendedFiles))]
    public void Extended(string file) =>
        extended.Check(file);

    [Theory]
    [MemberData(nameof(SupplementalFiles))]
    public void Supplemental(string file) =>
        supplemental.Check(file);
}

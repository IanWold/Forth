namespace Forth.Tests;

[Collection(Suite.Shared)]
public class FormattedRunner(
    FormattedCoreSuite core,
    FormattedFloatSuite floats,
    FormattedSupplementalSuite supplemental
) : IClassFixture<FormattedCoreSuite>, IClassFixture<FormattedFloatSuite>, IClassFixture<FormattedSupplementalSuite> {
    [Theory]
    [MemberData(nameof(Runner.CoreFiles), MemberType = typeof(Runner))]
    public void Core(string file) =>
        core.Check(file);

    [Theory]
    [MemberData(nameof(Runner.FloatFiles), MemberType = typeof(Runner))]
    public void Float(string file) =>
        floats.Check(file);

    [Theory]
    [MemberData(nameof(Runner.SupplementalFiles), MemberType = typeof(Runner))]
    public void Supplemental(string file) =>
        supplemental.Check(file);
}

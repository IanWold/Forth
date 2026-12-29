namespace Forth.Tests;

public class FormattedRunner(
    FormattedCoreSuite core,
    FormattedFloatSuite floats,
    FormattedExtendedSuite extended,
    FormattedSupplementalSuite supplemental
) : IClassFixture<FormattedCoreSuite>, IClassFixture<FormattedFloatSuite>, IClassFixture<FormattedExtendedSuite>, IClassFixture<FormattedSupplementalSuite> {
    public const string Apart = "clibtest.fth";

    [Theory]
    [MemberData(nameof(Runner.CoreFiles), MemberType = typeof(Runner))]
    public void Core(string file) =>
        core.Check(file);

    [Theory]
    [MemberData(nameof(Runner.FloatFiles), MemberType = typeof(Runner))]
    public void Float(string file) {
        Assert.SkipWhen(file == Runner.Adapted, Runner.ReadsBytes);
        floats.Check(file);
    }

    [Theory]
    [MemberData(nameof(Runner.ExtendedFiles), MemberType = typeof(Runner))]
    public void Extended(string file) {
        Assert.SkipWhen(file == Apart, "A process loads a C library from one place, so FormatTests runs the formatted copy in a process of its own.");
        extended.Check(file);
    }

    [Theory]
    [MemberData(nameof(Runner.SupplementalFiles), MemberType = typeof(Runner))]
    public void Supplemental(string file) =>
        supplemental.Check(file);
}

namespace Forth.Tests;

public class FormattedRunner(FormattedCoreSuite core, FormattedFloatSuite floats, FormattedExtendedSuite extended) : IClassFixture<FormattedCoreSuite>, IClassFixture<FormattedFloatSuite>, IClassFixture<FormattedExtendedSuite> {
    public const string Apart = "clibtest.fth";

    [Theory]
    [MemberData(nameof(Runner.CoreFiles), MemberType = typeof(Runner))]
    public void Core(string file) =>
        core.Check(file);

    [Theory]
    [MemberData(nameof(Runner.FloatFiles), MemberType = typeof(Runner))]
    public void Float(string file) {
        Assert.SkipWhen(file == "fpio-test.4th", "Requires byte-addressed memory.");
        floats.Check(file);
    }

    [Theory]
    [MemberData(nameof(Runner.ExtendedFiles), MemberType = typeof(Runner))]
    public void Extended(string file) {
        Assert.SkipWhen(file == Apart, "A process loads a C library from one place, so FormatTests runs the formatted copy in a process of its own.");
        extended.Check(file);
    }
}

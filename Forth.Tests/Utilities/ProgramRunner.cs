namespace Forth.Tests;

public class ProgramRunner(ExtendedSuite extended) : IClassFixture<ExtendedSuite> {
    public static TheoryData<string> ExtendedFiles =>
        [.. Suite.Files(ExtendedSuite.Runner)];

    [Theory]
    [MemberData(nameof(ExtendedFiles))]
    public void Extended(string file) =>
        extended.Check(file);
}

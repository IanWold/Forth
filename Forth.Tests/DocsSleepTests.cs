namespace Forth.Tests;

[Collection(Suite.Sleeps)]
public class DocsSleepTests {
    [Fact(Timeout = 60_000)]
    public Task Examples() =>
        DocsTests.Check(DocsTests.SleepsInC, TestContext.Current.CancellationToken);
}

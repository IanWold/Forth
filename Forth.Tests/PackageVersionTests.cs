namespace Forth.Tests;

[Collection(Suite.Shared)]
public class PackageVersionTests {
    [Fact(Timeout = 60_000)]
    public async Task NewerIansForthIsNeeded() {
        static Result Include(string path, string version) =>
            new Interpreter(new Output(TextWriter.Null), new Input(TextReader.Null), version: version).Include(path);

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(PackageVersionTests), nameof(NewerIansForthIsNeeded)));
        var main = Path.Combine(workspace, "app/main.fth");
        var caught = Path.Combine(workspace, "app/caught.fth");

        await PackageTests.Install(
            workspace,
            [
                ("app/main.fth", "REQUIRE greet\n"),
                ("app/caught.fth", "S\" greet\" ' REQUIRED CATCH .\n"),
                ("app/packages/greet/greet.fth", ": GREET ( -- ) ;"),
                ("app/packages/greet/project.fth", "\\ Needs words from 1.0.0\nIANS-FORTH 1.0.0\n"),
            ],
            cancellation
        );

        var error = Assert.IsType<Error>(Include(main, "0.9.0").Value);

        Assert.Equal(Errors.NewerVersion, error.Code);
        Assert.Equal($"{Path.GetRelativePath(Environment.CurrentDirectory, main)}:1:1: error: REQUIRE: greet needs Ian's Forth 1.0.0 or newer, and this is 0.9.0. [-277]", error.Message);
        Assert.IsType<Error>(Include(main, "1.0.0-beta.2").Value);
        Assert.IsType<Ok>(Include(main, "1.0.0").Value);
        Assert.IsType<Ok>(Include(main, "1.10.0").Value);

        var printed = new StringWriter();

        Assert.IsType<Ok>(new Interpreter(new Output(printed), new Input(TextReader.Null), version: "0.9.0").Include(caught).Value);
        Assert.Equal("-277 ", printed.ToString());
    }
}

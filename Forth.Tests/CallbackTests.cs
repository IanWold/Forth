using System.Runtime.CompilerServices;
using Forth.Embedding;
using Host = Forth.Embedding.Interpreter;

namespace Forth.Tests;

[Collection(Suite.Shared)]
public class CallbackTests {
    private const int MoreThanAPool = 40;
    private const string Hello = ": HELLO ( -- )  .\" Hello\" ;  ' HELLO CT-VOID-CALLBACK DUP CT-CALL-VOID FREE-CALLBACK";

    private static readonly string Library = Path.Combine(Suite.Root, "Forth.Tests/Programs/clibrary.fth");

    [Fact(Timeout = 60_000)]
    public void DisposedHostsThatFreeTheirCallbacksLeaveTheirSlots() {
        var stop = TestContext.Current.CancellationToken;

        for (var i = 0; i < MoreThanAPool; i++) {
            var printed = new StringWriter();
            using var host = new Host(new InterpreterOptions { Output = printed, Errors = printed });

            Assert.Null(host.Include(Library, stop));
            Assert.Null(host.Evaluate(Hello, stop));
            Assert.Equal("Hello", printed.ToString());
        }

        var output = new StringWriter();
        using var last = new Host(new InterpreterOptions { Output = output, Errors = output });

        Assert.Null(last.Include(Library, stop));
        Assert.Null(last.Evaluate("""
            : HELLO ( -- )  ." Hello" ;
            : WORLD ( -- )  ." , world" ;
            : BANG ( -- )  ." !" ;
            ' HELLO CT-VOID-CALLBACK  ' WORLD CT-VOID-CALLBACK  ' BANG CT-VOID-CALLBACK
            2 PICK CT-CALL-VOID  OVER CT-CALL-VOID  DUP CT-CALL-VOID
            FREE-CALLBACK FREE-CALLBACK FREE-CALLBACK
            """,
            stop
        ));
        Assert.Equal("Hello, world!", output.ToString());
    }

    [Fact(Timeout = 60_000)]
    public void EachFileThatTestRunsCanFreeItsCallbacks() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(CallbackTests), nameof(EachFileThatTestRunsCanFreeItsCallbacks)));
        var files = Enumerable.Range(1, 20).Select(i => $"greeting-{i}.fth").ToArray();

        foreach (var file in files) {
            File.WriteAllText(Path.Combine(workspace, file), $"S\" {Library}\" INCLUDED\n: HELLO ( -- )  .\" Hello\" CR ;\nT{{ ' HELLO CT-VOID-CALLBACK DUP CT-CALL-VOID FREE-CALLBACK -> }}T\n");
        }

        var (status, output, errors) = Formatted.Run(workspace, ["--test", .. files], cancellation);

        Assert.True(status == 0, output + errors);
        Assert.Equal([.. Enumerable.Repeat("Hello", 20), "20 tests passed."], output.TrimEnd('\n').Split('\n'));
    }

    [Fact(Timeout = 30_000)]
    public void KeptCallbackThrowsOnceItsInterpreterIsDisposed() {
        var stop = TestContext.Current.CancellationToken;
        var printed = new StringWriter();

        using (var keeper = new Host(new InterpreterOptions { Output = printed, Errors = printed })) {
            Assert.Null(keeper.Include(Library, stop));
            Assert.Null(keeper.Evaluate(": HELLO ( -- )  .\" Hello\" ;  ' HELLO CT-VOID-CALLBACK CT-KEEP  CT-KEPT CT-CALL-VOID", stop));
        }

        using var caller = new Host(new InterpreterOptions { Output = printed, Errors = printed });

        Assert.Null(caller.Include(Library, stop));

        var error = caller.Evaluate("CT-KEPT CT-CALL-VOID", stop);

        Assert.Equal(ErrorCodes.Forgotten, error?.Code);
        Assert.Equal("CT-CALL-VOID: A C function called a callback that CT-VOID-CALLBACK made for HELLO in an interpreter that has ended.", error?.Message);
        Assert.Equal("Hello", printed.ToString());
    }

    [Fact(Timeout = 30_000)]
    public void FreeingAnotherInterpretersCallbackThrows() {
        var stop = TestContext.Current.CancellationToken;
        var printed = new StringWriter();
        using var maker = new Host(new InterpreterOptions { Output = printed, Errors = printed });
        using var other = new Host(new InterpreterOptions { Output = printed, Errors = printed });

        Assert.Null(maker.Include(Library, stop));
        Assert.Null(other.Include(Library, stop));
        Assert.Null(maker.Evaluate(": HELLO ( -- )  .\" Hello\" ;  ' HELLO CT-VOID-CALLBACK CT-KEEP", stop));

        var error = other.Evaluate("CT-KEPT FREE-CALLBACK", stop);

        Assert.Equal(ErrorCodes.InvalidAddress, error?.Code);
        Assert.Equal("FREE-CALLBACK: Requires a callback that this interpreter made, not one from another interpreter.", error?.Message);
        Assert.Null(maker.Evaluate("CT-KEPT FREE-CALLBACK", stop));
    }

    [Fact(Timeout = 30_000)]
    public void DisposedInterpreterWithACallbackIsCollected() {
        var disposed = Disposed(TestContext.Current.CancellationToken);

        for (var i = 0; i < 10 && disposed.IsAlive; i++) {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(disposed.IsAlive, "The interpreter is still reachable after Dispose.");

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Disposed(CancellationToken stop) {
            var host = new Host(new InterpreterOptions { Output = TextWriter.Null, Errors = TextWriter.Null });

            Assert.Null(host.Include(Library, stop));
            Assert.Null(host.Evaluate(": HELLO ( -- )  .\" Hello\" ;  ' HELLO CT-VOID-CALLBACK CT-CALL-VOID", stop));
            host.Dispose();

            return new WeakReference(host);
        }
    }
}

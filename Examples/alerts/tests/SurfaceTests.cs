using Forth.Embedding;

namespace Alerts.Tests;

public class SurfaceTests {
    [Fact]
    public void OnlyTheEmbeddingApiIsPublic() => Assert.Equal(
        [
            "Forth.Embedding.ErrorCodes",
            "Forth.Embedding.ForthError",
            "Forth.Embedding.ForthException",
            "Forth.Embedding.Interpreter",
            "Forth.Embedding.InterpreterOptions",
            "Forth.Embedding.Stacks",
            "Forth.Embedding.Xt",
        ],
        typeof(Interpreter).Assembly.GetExportedTypes().Select(type => type.FullName).Order()
    );
}

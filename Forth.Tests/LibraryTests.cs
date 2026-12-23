extern alias Generators;

using Generators::Forth.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Forth.Tests;

public class LibraryTests {
    private class Source(string text) : AdditionalText {
        public override string Path => "Library/Tides.fth";

        public override SourceText GetText(CancellationToken cancellationToken = default) =>
            SourceText.From(text);
    }

    private static State Fresh() =>
        new(new Output(TextWriter.Null), new Input(TextReader.Null), [], TextWriter.Null);

    private static Library Tides(string text, params string[] names) =>
        new(0, "Tides.fth", text, library => [.. names.Select((name, index) => new LibraryWord(library, index, name, "( i*x -- j*x )\n", ""))]);

    private static State Started(Library library) {
        var state = Fresh();

        foreach (var word in library.Words) {
            state.Forth.Add(word);
        }

        Bootstrap.Run(state, [library]);

        return state;
    }

    private static Result Run(State state, string code) =>
        Interpreter.Evaluate(state, code, 0);

    [Fact]
    public void EveryLibraryLoads() =>
        Assert.Equal(Libraries.All.OrderBy(library => library.Number), Bootstrap.Order.OrderBy(library => library.Number));

    [Theory]
    [InlineData(": HIGH ( -- )", "Tides.fth: Has an unclosed definition.")]
    [InlineData("1 IF", "Tides.fth:1: IF: Only valid inside a definition.")]
    [InlineData("\\ A comment.\n\nNO-SUCH-WORD", "Tides.fth:3: NO-SUCH-WORD: Unable to recognize word.")]
    [InlineData("BYE", "Tides.fth:1: Ends the program.")]
    [InlineData("1", "Tides.fth: Leaves items on a stack.")]
    [InlineData("1 >R", "Tides.fth: Leaves items on a stack.")]
    [InlineData("1E", "Tides.fth: Leaves items on a stack.")]
    [InlineData("1 >BIG", "Tides.fth: Leaves items on a stack.")]
    [InlineData("HEX", "Tides.fth: Changes BASE, WARNINGS or the search order.")]
    [InlineData("0 WARNINGS !", "Tides.fth: Changes BASE, WARNINGS or the search order.")]
    [InlineData("ALSO", "Tides.fth: Changes BASE, WARNINGS or the search order.")]
    [InlineData(": HIGH ( -- n )  ;", "Tides.fth: HIGH says ( -- n ) but leaves no items.")]
    [InlineData(": HIGH ( -- )  ;\n: HIGH ( -- )  ;", "Tides.fth: HIGH replaces an earlier definition.")]
    [InlineData(".( Hello)", "Tides.fth: Prints as it loads.")]
    [InlineData("' PAUSE EXECUTE-TASK DROP", "Tides.fth: Starts tasks or loads files.")]
    [InlineData(": LOW ( -- )  ;", "Tides.fth: Doesn't define HIGH.")]
    [InlineData(": LOW ( -- )  HIGH ;\n: HIGH ( -- )  ;", "Tides.fth: LOW uses HIGH, which Tides.fth hasn't defined yet.")]
    public void BrokenLibrariesStopTheStart(string text, string message) {
        var error = Assert.Throws<InvalidOperationException>(() => Started(Tides(text, "HIGH")));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void LibrariesUseTheOnesBeforeThem() {
        var tides = Tides(": HIGH ( -- n )  5 ;", "HIGH");
        var charts = new Library(1, "Charts.fth", ": HIGHER ( -- n )  HIGH 1+ ;", library => [new LibraryWord(library, 0, "HIGHER", "( -- n )\n", "")]);
        var state = Fresh();
        var early = Fresh();

        foreach (var word in tides.Words.Concat(charts.Words)) {
            state.Forth.Add(word);
            early.Forth.Add(word);
        }

        Bootstrap.Run(state, [tides, charts]);

        Assert.IsType<Ok>(Run(state, "HIGHER").Value);
        Assert.Equal([6], state.Stack);

        var error = Assert.Throws<InvalidOperationException>(() => Bootstrap.Run(early, [charts, tides]));

        Assert.Equal("Charts.fth: HIGHER uses HIGH, which Tides.fth hasn't defined yet.", error.Message);
    }

    [Fact]
    public void EachInterpreterHasItsOwnStorage() {
        var library = Tides("VARIABLE COUNT  : HIGH ( -- n )  1 COUNT +!  COUNT @ ;", "HIGH");
        var first = Started(library);
        var second = Started(library);

        Assert.IsType<Ok>(Run(first, "HIGH HIGH").Value);
        Assert.IsType<Ok>(Run(second, "HIGH").Value);
        Assert.Equal(2, first.Stack.Peek());
        Assert.Equal(1, second.Stack.Peek());
    }

    [Fact]
    public void MarkersKeepLibraries() {
        var library = Tides("CREATE LEVEL 5 ,  : HIGH ( -- n )  LEVEL @ ;", "HIGH");
        var state = Started(library);
        var target = state.LibraryTargets[0]![0];
        var floor = state.Memory.Here;

        for (var i = 0; i < 100; i++) {
            Assert.IsType<Ok>(Run(state, "MARKER UNDO HIGH DROP : HIGH ( -- n )  7 ; 9 , UNDO").Value);
        }

        Assert.Same(target, state.LibraryTargets[0]![0]);
        Assert.Equal(floor, state.Memory.Here);
        Assert.IsType<Error>(Run(state, "-1 ALLOT").Value);
        state.Stack.Clear();
        Assert.IsType<Ok>(Run(state, "HIGH").Value);
        Assert.Equal([5], state.Stack);
    }

    [Fact]
    public void ErrorsKeepTheProgramsFrames() {
        var library = Tides(
            """
            : INNER ( i*x xt -- j*x )  [: EXECUTE ;] EXECUTE ;
            : HIGH ( i*x xt -- j*x )  INNER ;
            : LOW ( -- )  [: 1 0 / DROP ;] EXECUTE ;
            """,
            "HIGH", "LOW"
        );
        var state = Started(library);
        var called = Assert.IsType<Error>(Run(state, ": MINE ( -- )  1 0 / DROP ;  : OUTER ( -- )  ['] MINE HIGH ;  OUTER").Value);
        var own = Assert.IsType<Error>(Run(state, ": CALLS ( -- )  LOW ;  CALLS").Value);

        Assert.Equal("OUTER: HIGH: MINE: /: Division by zero.", called.Message);
        Assert.Equal("CALLS: LOW: Division by zero.", own.Message);
    }

    [Theory]
    [InlineData("( addr u -- ) ( F: -- r )", 2, 0, 0)]
    [InlineData("( addr u -- ) ( F: r1 -- r2 )", 2, 1, 0)]
    [InlineData("( d -- )", 2, 0, 0)]
    [InlineData("( d ud -- )", 4, 0, 0)]
    [InlineData("( d1 n2 -- ud3 )", 3, 0, 0)]
    [InlineData("( \"name\" -- )", 0, 0, 0)]
    [InlineData("( n \"text with spaces\" -- )", 1, 0, 0)]
    [InlineData("( n -- ) ( B: b1 b2 -- b3 )", 1, 0, 2)]
    [InlineData("( n -- n true | false )", 1, 0, 0)]
    public void ContractsCountCells(string comment, int cells, int floats, int bigs) {
        var contract = Contract.Parse(comment)!;

        Assert.True(contract.Known);
        Assert.Equal((cells, floats, bigs), (contract.Takes, contract.FloatsTaken, contract.BigsTaken));
    }

    [Theory]
    [InlineData("( i*x xt -- j*x )")]
    [InlineData("( x1 ... xn -- )")]
    public void DynamicContractsAreUnknown(string comment) =>
        Assert.False(Contract.Parse(comment)!.Known);

    [Fact]
    public void WordsCheckTheirContracts() {
        var library = new Library(0, "Tides.fth", ": HIGH ( d -- ) ( B: b -- )  2DROP BDROP ;", library => [new LibraryWord(library, 0, "HIGH", "( d -- ) ( B: b -- )\n", "")]);
        var state = Started(library);

        Assert.Equal("HIGH: Requires 2 values on the stack.", Assert.IsType<Error>(Run(state, "1 HIGH").Value).Message);
        Assert.StartsWith("HIGH: Requires 1 ", Assert.IsType<Error>(Run(state, "1 HIGH").Value).Message);
    }

    [Theory]
    [InlineData("\\ Exports: HIGH\n: HIGH ( n -- )\n  DROP\n\n  ;\n\\G Help.")]
    [InlineData("\\ Exports: HIGH\n: HIGH\n  ( n -- ) ( F: -- r )\n  S>F ;\n\\G Help.\n\n: LOW 1 ;")]
    [InlineData("\\ Exports: HIGH\n: HIGH ( n -- )  DROP ;\n\\G Help.\n\\G\n\\G More.\n: LOW 1 ;")]
    [InlineData(": HIGH ( n -- )  DROP ;\n\\G Help.", "FORTH004:1")]
    [InlineData("\\ Exports: HIGH LOW\n: HIGH ( n -- )  DROP ;\n\\G Help.\n: LOW 1 ;", "FORTH005:1")]
    [InlineData("\\ Exports: HIGH\n\n: HIGH  DROP ;\n\\G Help.", "FORTH002:3")]
    [InlineData("\\ Exports: HIGH\n: HIGH ( n )  DROP ;\n\\G Help.", "FORTH002:2")]
    [InlineData("\\ Exports: HIGH\n: HIGH ( n -- -- )  DROP ;\n\\G Help.", "FORTH002:2")]
    [InlineData("\\ Exports: HIGH\n: HIGH ( n --\n  DROP ;\n\\G Help.", "FORTH002:2")]
    [InlineData("\\ Exports: HIGH high\n: HIGH ( n -- )  DROP ;\n\\G Help.", "FORTH006:1")]
    [InlineData("\\ Exports: HIGH\n: HIGH ( n -- )  DROP ;\n\\G Help.\n: High ( n -- )  DROP ;\n\\G Help.", "FORTH006:4")]
    [InlineData("\\ Exports: HIGH\n: HIGH ( n -- )  DROP ;\n\n\\G Help.", "FORTH003:4 FORTH005:1")]
    [InlineData("\\ Exports: HIGH\n  : HIGH ( n -- )  DROP ;\n\\G Help.", "FORTH003:3 FORTH005:1")]
    [InlineData("\\ Exports: HIGH\n5 CONSTANT HIGH\n\\G Help.", "FORTH003:3 FORTH005:1")]
    public void ExportsAreChecked(string text, string problems = "") {
        var driver = CSharpGeneratorDriver.Create(new LibraryGenerator()).AddAdditionalTexts([new Source(text)]);
        var reported = driver.RunGenerators(CSharpCompilation.Create("Tides"), TestContext.Current.CancellationToken).GetRunResult().Diagnostics;

        Assert.Equal(problems, string.Join(' ', reported.Select(problem => $"{problem.Id}:{problem.Location.GetLineSpan().StartLinePosition.Line + 1}").Order()));
        Assert.All(reported, problem => Assert.Equal(DiagnosticSeverity.Error, problem.Severity));
    }
}

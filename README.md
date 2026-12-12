<div align="center">

# Ian's Forth

<a href="https://github.com/IanWold/Forth/releases"><img src="https://img.shields.io/github/v/release/ianwold/forth?include_prereleases&style=for-the-badge" /></a>

A fully **standards-compliant** and **self-documenting** [Forth](https://en.wikipedia.org/wiki/Forth_(programming_language))

[Documentation](Docs/README.md) • [Reference](https://ian.wold.guru/Forth/words.html) • [Download](https://github.com/IanWold/Forth/releases)

</div>

---

An interpreter for the Forth Programming Language, compliant with the [2012 Forth Standard](https://forth-standard.org/standard/index) and verified directly against the [standard's test suite](https://github.com/Forth-Standard/forth-standard-test-suite). It has full support for local variables, exceptions, files, blocks, Unicode text, 64-bit integers, and uses a separate stack for floating-point numbers.

```forth
: SQUARE ( n -- n*n )  DUP * ;
7 SQUARE .  \ 49

: COUNTDOWN ( n -- )
  BEGIN DUP . 1- DUP 0= UNTIL
  DROP ." Liftoff!" ;
5 COUNTDOWN  \ 5 4 3 2 1 Liftoff!
```

## Getting Started

You can download and install the binaries manually [from the releases page], but I also have install scripts for Linux, Windows, and macOS to simplify things:

**On Linux or macOS:**

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
```

**On Windows (PowerShell):**

```powershell
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

The [full installation documentation](Docs/Install.md) covers specific versions, other folders, and uninstalling.

### Running Forth

To start a REPL session:

```
ians-forth
```

To exit the REPL session, `bye` or `CTRL+C` exit the program.

Alternatively if you have Forth files, you can run one or more:

```sh
ians-forth my-program.fth
```

### Getting Help

To make the interpreter standalone and self-documenting, you can get help for any word with `--help`:

```
$ ians-forth --help dup
DUP ( x -- x x )

Copies the top item on the stack.

    5 DUP .S  \ <2> 5 5

Most words remove the items they use, so copy an item first if you'll need it again.
This squares a number by multiplying it by a copy of itself:

    : SQUARE ( n -- n*n )  DUP * ;
    7 SQUARE .  \ 49

See also: ?DUP, OVER, 2DUP
```

The same descriptions are used to generate the [website's words reference](https://ian.wold.guru/Forth/words.html), and an automated test ensures all the sample code in the descriptions actually execute. Nifty!

## Standard Conformance

Ian's Forth implements the Core word set and its extensions, along with the Block, Double-Number, Exception, Facility, File-Access, Floating-Point, Locals, Memory-Allocation, Programming-Tools, Search-Order, String, and Extended-Character word sets.

The [standard's test suite](https://github.com/Forth-Standard/forth-standard-test-suite) is included as a submodule, and `dotnet test` runs all of it, floating-point tests included. The standard's tests don't cover everything though, so there's a second suite of Forth programs in [Forth.Tests/Programs](Forth.Tests/Programs) for the gaps: error messages, the prompt, Unicode text, and the corners of the word sets the standard's tests skip.

### A Few Things to Know

The standard leaves some decisions up to each system. Here are the ones you're most likely to run into:

* **Cells are 64 bits**, and integer arithmetic wraps on overflow.
* **Floats live on their own stack and need an exponent.** `1.5` and `123.` are double-cell integers, as the standard says; write `1.5e` or `2e` for a float.
* **Division rounds toward zero**, so `-7 2 /` gives `-3`.
* **Floats follow IEEE 754**, so `1e 0e F/` gives infinity rather than an error.
* **Words are case-insensitive**, so `dup` and `DUP` are the same word.
* **Blocks are stored in `blocks.blk`** in the working directory.
* **`INCLUDE` looks next to the including file first**, then in the working directory.
* **A few non-standard words are included**, like `NOT`, `CLEAR`, `CLAMP`, and `HYPOT`.

## Building from Source

You'll need the [.NET 11 SDK](https://dotnet.microsoft.com/download). Clone with submodules to get the standard's test suite:

```sh
git clone --recurse-submodules https://github.com/IanWold/Forth.git
cd Forth
dotnet run --project Forth
dotnet test
```

The website is built with [Metalsharp](https://github.com/IanWold/Metalsharp) from the pages in [Docs](Docs) and the descriptions in the interpreter's own dictionaries. `dotnet run BuildWebsite.cs` writes it to `WebsiteOutput`.

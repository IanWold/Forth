<div align="center">

<h1><img src="Docs/logo.svg" height="24">&nbsp;&nbsp;Ian's Forth</h1>

<a href="https://github.com/IanWold/Forth/releases"><img src="https://img.shields.io/github/v/release/ianwold/forth?include_prereleases&style=for-the-badge" /></a>

A modern, general-purpose [Forth](https://en.wikipedia.org/wiki/Forth_(programming_language)) for everyday programming

[Guides](Docs/Guides.md) • [Reference](https://ian.wold.guru/Forth/reference.html) • [Download](https://github.com/IanWold/Forth/releases)

</div>

---

Ian's Forth combines standard Forth with practical facilities for concurrency, modularity, scripting, and application development. Underneath, it's compliant with the [2012 Forth Standard](https://forth-standard.org/standard/index) and verified directly against the [standard's test suite](https://github.com/Forth-Standard/forth-standard-test-suite), and every word explains itself, with help whose examples are tested. [Design Principles](Docs/Design.md) says what it's for and how its words are designed.

```forth
: SQUARE ( n -- n*n )  DUP * ;
7 SQUARE .  \ 49

: COUNTDOWN ( n -- )
    BEGIN DUP . 1- DUP 0= UNTIL
    DROP ." Liftoff!" ;
5 COUNTDOWN  \ 5 4 3 2 1 Liftoff!
```

## Getting Started

You can download and install the binaries manually [from the releases page](https://github.com/IanWold/Forth/releases), but I also have install scripts for Linux, Windows, and macOS to simplify things:

**On Linux or macOS:**

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
```

**On Windows (PowerShell):**

```powershell
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

[Get Started](Docs/GetStarted.md) goes on from there: checking that it installed, a first session at the prompt, a first program, and where to go next. The [full installation documentation](Docs/Install.md) covers specific versions, other folders, and uninstalling.

### Running Forth

To start a REPL session:

```
ians-forth
```

You type after the `||>` prompt, and what each line prints appears underneath, indented to line up with what you typed, followed by what's on the stack. The arrow keys bring back earlier lines. As you type, it colors the line, marks words it doesn't know, and shows what the word under the cursor does. Tab completes the names of words, with a menu when more than one fits. `CTRL+C` stops a word that's running. To exit the REPL session, type `bye` or press `CTRL+D`.

Alternatively if you have Forth files, you can run one or more:

```sh
ians-forth my-program.fth
```

A program can read the arguments that follow it with `NEXT-ARG`, and a first line of `#!/usr/bin/env ians-forth` lets you run it directly as a script:

```sh
ians-forth greet.fth Ada
```

Code can also go straight on the command line, with `-e` to run it once, or `-n` to run it on each line of standard input:

```sh
ians-forth -e "2 3 + ."
```

`--watch` runs a program again whenever you save it, and `--build` turns it into a command of its own that runs without Ian's Forth installed. The [scripting guide](Docs/Scripting.md) covers these, along with files, folders, and running other commands.

For VS Code, the [Ian's Forth extension](https://marketplace.visualstudio.com/items?itemName=IanWold.ians-forth) colors your files, marks mistakes as you type, explains the word under the cursor, lays a file out when you save it, and runs programs and tests. [Editing Ian's Forth](Docs/Editing.md) sets it up, along with Neovim and Helix, and checks programs in CI with `ians-forth --check`, and their layout with `ians-forth --format --check`.

Programs can use packages that other people wrote: `ians-forth --get` fetches the ones a program's `project.fth` names from their git repositories, and `REQUIRE` loads them by name. The [packages guide](Docs/Packages.md) explains how, and how to write your own.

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

When you don't know a word's name, `ians-forth --search 'square root'` finds words by what they do, `--words` lists the word sets, and a name that's misspelled gets the names spelled most like it. Add `--json` to any of these, to `--version`, `--check` or `--test`, or to a program you run, to get JSON that a script or a coding agent can read, as [JSON output of the command line](Docs/JsonCliOutput.md) describes. An agent whose client speaks MCP can have the same as tools from `ians-forth --mcp`, which [Programming with Coding Agents](Docs/CodingAgents.md#the-commands-as-mcp-tools) sets up.

The same descriptions are used to generate the [website's reference](https://ian.wold.guru/Forth/reference.html), and an automated test ensures all the sample code in the descriptions actually execute. Nifty!

## Standard Conformance

Ian's Forth implements every word set in the 2012 standard, and `dotnet test` runs the standard's own test suite against it. [Standard Conformance](Docs/Conformance.md) lists the word sets, how they're tested, and the choices the standard leaves to each system, such as how big a cell is.

### Beyond the Standard

Ian's Forth also has words for everyday programming that the standard leaves out, such as for scripts, packages, JSON, the web, serial ports, and colors in the terminal. The [guides](Docs/Guides.md) show them at work, and [Ian's Forth for Forth Programmers](Docs/Extensions.md) introduces them to someone who knows Forth already.

## Building from Source

You'll need the [.NET 11 SDK](https://dotnet.microsoft.com/download). Clone with submodules to get the standard's test suite:

```sh
git clone --recurse-submodules https://github.com/IanWold/Forth.git
cd Forth
dotnet run --project Forth
dotnet test
```

The website is built with [Metalsharp](https://github.com/IanWold/Metalsharp) from the pages in [Docs](Docs) and the descriptions in the interpreter's own dictionaries. `dotnet run BuildWebsite.cs` writes it to `WebsiteOutput`.

## Contributing

To report a bug, propose a word, or make a change, read [Contributing](CONTRIBUTING.md). It also covers the C compiler that the tests need, and how a change is tested.

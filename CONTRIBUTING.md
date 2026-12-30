# Contributing

If you would like to contribute to Ian's Forth, please do! This document should get you up-to-speed, along with the [Design Principles](Docs/Design.md) document.

Feel free to open an issue or a pull request. A fix can go straight to a pull request, but a new word or word set, or a change to what a word does, should start as a proposal. A proposal is an issue that answers the questions in Design Principles' [Adding a word](Docs/Design.md#adding-a-word), and the proposal template asks them for you. Short answers are fine, and the answers can change as the proposal is discussed. Agreeing on it before writing the code saves you from writing a word that doesn't go in, or that goes in with another name or stack effect.

## Issues

There are templates for three kinds of issue: a bug, where Ian's Forth does something its help, a guide or the standard says it shouldn't; a problem with the docs, where a page or a word's help is wrong, out of date, unclear or missing something; and a proposal for a word or a word set. A security problem shouldn't be an issue, since issues are public: [SECURITY.md](SECURITY.md) says how to report one privately.

The most useful bug report is the smallest program that shows the problem, with what it printed, what you expected, the output of `ians-forth --version`, and your operating system. A question is welcome as an issue too, since the repository doesn't have Discussions, and a question the docs should have answered is a problem with the docs.

## Building and testing

You'll need the [.NET 11 SDK](https://dotnet.microsoft.com/download), git, and a C compiler: `cc` on Linux and macOS, or `clang` on Windows. The C compiler builds a small library that the tests call through the C interface. The standard's test suite is a git submodule, so clone with `--recurse-submodules`:

```sh
git clone --recurse-submodules https://github.com/IanWold/Forth.git
cd Forth
```

If you've already cloned without it, `git submodule update --init` fetches the suite.

These build Ian's Forth, start its prompt, run every test, and build the site:

```sh
dotnet build
dotnet run --project Forth
dotnet test
dotnet run BuildWebsite.cs
```

Anything after `--` goes to `ians-forth` itself, so `dotnet run --project Forth -- --help dup` shows DUP's help, and `dotnet run --project Forth -- program.fth` runs a program.

`dotnet run BuildWebsite.cs` writes the site to WebsiteOutput, from the pages in Docs and the help of every word. It also writes each reference page as Markdown, from the same help, for coding agents to read, and fails if a link names a page or a heading that the site doesn't have. Without a release it builds main's site, which says at the top that it's ahead of the latest release; `dotnet run BuildWebsite.cs 0.12.0` builds the site for 0.12.0.

The search box on every page runs in the browser, from the search.js that the build writes, so the tests don't try it. When you change it, try these in a browser and check what comes first: `>`, `S"`, `."`, `?`, `:`, `>R` and `dup` find that word, `json` finds JSON, "read a file" finds READ-FILE, "read a file a line at a time" finds EACH-LINE, "random number" finds the Random numbers page, and "stack underflow" finds -4 Stack underflow on the Errors page.

A release of Ian's Forth is one binary, built with Native AOT for each platform. Building one needs the [Native AOT prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites) for your system, and takes longer than an ordinary build:

```sh
dotnet publish Forth/Forth.csproj -c Release -r linux-x64 -o output
```

Put your own platform in place of linux-x64, such as osx-arm64 or win-x64.

## Where things are

The interpreter is in [Forth](Forth), in feature folders such as Files, Compiler, Packages, Prompt, Tasks and Words. Each word set is a file in Forth/Words, named for its topic, as Words.Stack.cs and Words.Json.cs are, and each word is an entry in its dictionary. The words that are written in Forth are in [Forth/Library](Forth/Library), in a file for each word set, such as Statistics.fth, and the set's C# file names its library. The packages that come with Ian's Forth, such as turtle, are in [Packages](Packages), a folder each.

Forth.Generators is a source generator. A helper marked `[Inline]` has its body copied into each word that calls it, so the word runs without a delegate call. Mark a helper `[Inline]` when it builds a run-time word from one lambda that captures nothing. A lambda that does capture gets warning FORTH001, and the word falls back to the plain helper.

[Docs](Docs) holds the site's pages, as Markdown, and Forth.Tests holds the tests.

[Templates/package](Templates/package) is the package template, which the [forth-package-template](https://github.com/IanWold/forth-package-template) repository on GitHub is a copy of, so a change to one goes in the other too. [action.yml](action.yml) is the GitHub Action that installs Ian's Forth in a workflow, with install.sh or install.ps1, which the template's workflow and the `action` job in build.yml use.

[Editors/vscode](Editors/vscode) is the VS Code extension, written in TypeScript, which starts `ians-forth --lsp` and adds commands to run programs and tests. With [Node.js](https://nodejs.org) 22, `npm ci` and `npm run compile` in that folder build it, `npx vsce package` makes a `.vsix` that VS Code's Install from VSIX installs, and `npm test` runs its tests in VS Code, with `VSCODE_EXECUTABLE` set to the VS Code program and `IANS_FORTH` to the `ians-forth` to test, as the `vscode` job in .github/workflows/build.yml does.

## Making a change

### Help

A word's help is the key of its dictionary entry, and it's used by HELP, `ians-forth --help` and the site's word reference. A word in Forth/Library has its help in its Forth instead, as the next section says. Its first line is the word's stack effect, which the checker uses, so it's a contract rather than a comment. Then come a description, examples indented four spaces, and a `See also:` line that names related words. DUP's help, in Forth/Words/Words.Stack.cs, is a good one to copy:

```
( x -- x x )

Copies the top item on the stack.

    5 DUP .S  \ <2> 5 5

Most words remove the items they use, so copy an item first if you'll need it again.
This squares a number by multiplying it by a copy of itself:

    : SQUARE ( n -- n*n )  DUP * ;
    7 SQUARE .  \ 49

See also: ?DUP, OVER, 2DUP
```

The help of a word that isn't in the Forth 2012 standard says so, as EACH-LINE's does with `EACH-LINE isn't part of the Forth 2012 standard, so other Forths may not have it.`, or `is new in the next version of the Forth standard` for a word from the next one. `ians-forth --portability` has its own list of the standard's words, by word set, in Forth/Portability/Standard.cs, and PortabilityTests checks that the list and the help agree, so a new word outside the standard needs the sentence.

### Words written in Forth

Each file in Forth/Library holds the Forth for one word set, and [Statistics.fth](Forth/Library/Statistics.fth) is a good one to copy. An `\ Exports:` line names the words that programs can use, and every other definition in the file is private to it. An exported word looks like this:

```
\ Exports: FMEAN

: FMEAN ( addr u -- ) ( F: -- r )  SOME TUCK FSUM S>F F/ ;
\G Leaves the mean of the u floating-point numbers in the cells starting at addr, which is their sum divided by u.
\G
\G See also: FMEDIAN, FSUM
```

The definition starts with `:` at the start of a line and ends with `;` at the end of one. Its stack comments come straight after its name, with one for each stack that it uses, and the word checks that its inputs are there before it runs. A comment with a varying number of items, such as `( i*x xt -- j*x )`, can't be checked, so the word's own code has to report what's missing. The `\G` lines come straight after the definition, with no blank line between. An exported `VALUE` or `DEFER` goes on a line of its own, with its stack comment after its name, as in `DEFER ON-ROW ( addr u -- )`. The build stops with an error from FORTH002 to FORTH006 at the line where any of this is wrong.

A new file also needs its place in `Bootstrap.Order`, after any library whose words it uses, and `library: Libraries.Name` in its set's C# file. A library word that makes something for its caller to close or free, lends something to an xt, or waits, gets its `Lifetime` or `Waiting` in the set's `Lifetimes` or `Waits`, by name, as the built-in words do in their entries, and a name there that the library doesn't define stops the interpreter from starting. A library sees only the built-in words and the libraries before it in that order, so a word from one after it is an unknown word there. A file that's missing from the order doesn't load at all, and its words throw exception -21, `Name.fth isn't loaded.`

A library loads each time the interpreter starts, before the program does anything, so whatever it leaves behind would be there at the start of every program. Code outside its definitions is only for making definitions and filling in the data they need, such as a table. Bootstrap.cs checks for the likely slips, and finding one stops the interpreter from starting: `ians-forth` ends with an unhandled `InvalidOperationException` before it runs anything, and the tests fail with the same message. An error while the file loads gives the line it's on, as in `Name.fth:12: NO-SUCH-WORD: Unable to recognize word.` Any other slip gives the file and one of `Has an unclosed definition.`, `Leaves items on a stack.`, `Changes a setting, such as BASE or PRECISION.`, `Changes the search order.`, `Prints as it loads.` or `Starts tasks or loads files.`, as in `Name.fth: Leaves items on a stack.` A warning stops it too, with the warning's own text, which is how a stack comment that disagrees with its code shows up, as in `Name.fth: FMEAN says ( addr u -- ) ( F: -- r ) but leaves 1 item.` The checks aren't a sandbox, since these files are part of Ian's Forth, so the rule holds for what they don't catch too. Several tasks can be inside a word at once, so keep what a call works on in locals, on the stacks or in memory from `ALLOCATE-EXECUTE` rather than in a `VARIABLE` or `VALUE`.

### Packages that come with Ian's Forth

Each folder in [Packages](Packages) is a package that comes with Ian's Forth, and [turtle.fth](Packages/turtle/turtle.fth) is a good one to copy. The binary carries the folder as it is, and `REQUIRE` loads it by the folder's name, with no `DEPENDS` line, under the same rules as anyone's package, so it uses nothing that someone else's package couldn't. Its main file has the folder's name and starts with two lines, a heading up to a colon, which names the package's page in the word reference, and an `\ Exports:` line:

```
\ Turtle graphics: a turtle carries a pen around a page and draws wherever it goes, as in Logo.
\ Exports: TURTLE FORWARD BACK LEFT RIGHT PEN-UP PEN-DOWN HOME ERASE-DRAWING DRAW SAVE-SVG SAVE-PNG
```

Each exported word is written with its stack comments and `\G` help as a library's word is, and the build checks it with the same errors, FORTH002 to FORTH006. It also makes an index of them, so HELP, `--help` and `--check` know the words before the package loads, and a program that uses one too early is told which package to `REQUIRE`. HelpTests runs each word's examples after `REQUIRE`, and checks that the package's word list has exactly the words that its `\ Exports:` line names. Unlike a library, a package loads only when a program asks for it, so what it allocates as it loads is its own for as long as the program runs, and `--test` doesn't count it as a leak. A private word hides the FORTH word of the same name for the rest of the package, with no warning, so a private `SPACE` that measures the room left in a buffer would turn every later `SPACE` in the package, meant to print a space, into that word.

A package that calls C, as [serial.fth](Packages/serial/serial.fth) does, chooses each platform's declarations with `S" PLATFORM" ENVIRONMENT?`, so the c-libraries job in [build.yml](.github/workflows/build.yml) runs its tests on every platform.

### Examples check their own output

An example line is code, two spaces, a backslash, and what the code prints, as in `7 SQUARE .  \ 49`. The tests run every example in every word's help and on every page in Docs, and compare what it prints, so an example that's wrong fails the tests.

On a page in Docs, a `forth` block runs this way, a `console` block runs each `$` command in a shell and compares what it prints, and a `prompt` block types each `||>` line at the prompt, with the stacks empty to start, and compares the screen with the block. A block with a file name after its language, as in `forth calc.fth`, saves the file for the blocks after it to use. Any other block isn't run.

### Tests

Ian's Forth is tested only through Forth programs, the prompt and the binary, never with C# unit tests of the interpreter's classes or of the source generator, so the tests keep working when the code under them changes shape.

Test a word with `T{ ... -> ... }T` in the program for its word set in Forth.

A word that reads data from outside the program, such as a new format, also gets a folder in Forth.Tests/Programs/untrusted, with valid, malformed and limits folders inside it, and a line in untrustedtest.fth for each file, with the code it gives and the place it says the trouble is. untrustedtest.fth cuts each valid file short at every length and runs damaged copies of them, so the reader has to give its own codes for all of those. To look for trouble for longer, give it more rounds and another seed, as in `FUZZ_ROUNDS=100000 FUZZ_SEED=7 dotnet run --project Forth -- --test Forth.Tests/Programs/untrustedtest.fth`, which also tries the inputs too big to try on every run, such as a tar file of 1,000,001 entries, whenever FUZZ_ROUNDS is more than 2,000. A reader that streams also gets a line in untrustedtest.fth that reads a stream with no end through it under TIMEOUT-EXECUTE and KILL, and, where it has a whole-string twin, a run of damaged copies through both that have to give the same code. An input that it catches goes in the format's found folder, with a line of its own, once it's fixed.

A word is done when its contract, its help, its examples and its tests agree.

### Docs

The docs are prose with small, tested examples, rather than lists of words, since the word reference lists every word and a guide shows what you can do with them.

The docs for a change go in the same pull request as the change: its help, the guide that shows it, and, if it breaks programs, its old and new code in [Upgrading](Docs/Upgrading.md), under an "Upgrading to the next release" section that you start above the newest release's section if there isn't one.

A guide gets one task done for someone who knows the basics. Start with the smallest example that does it, and show what goes wrong as well, with the message that Ian's Forth prints. A tutorial teaches a word or two at a time, with something to try after each, and [Implementing the Game Snake](Docs/Snake.md) is a good one to copy. A word's exact contract goes in its help, and its first sentence should make sense on its own, since `--search` shows only that sentence.

A page's examples run as one session, from top to bottom, so a block can use the words and files from the blocks before it. Lay out `forth` blocks as `ians-forth --format` would, since the tests check that too. Examples that need the network or hardware run against a stand-in that the page starts itself, so that they run anywhere.

Write Markdown a paragraph to a line, without wrapping it at a column, and link to other pages by file name, as in `[Tasks](Tasks.md)`.

A page's title in the browser comes from its file name, so WeatherStation.md is "Weather Station". Give a new page a line in Docs/Learn.md or Docs/Docs.md, so that readers can find it.

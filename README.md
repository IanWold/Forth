<div align="center">

# Ian's Forth

<a href="https://github.com/IanWold/Forth/releases"><img src="https://img.shields.io/github/v/release/ianwold/forth?include_prereleases&style=for-the-badge" /></a>

A fully **standards-compliant** and **self-documenting** [Forth](https://en.wikipedia.org/wiki/Forth_(programming_language))

[Tutorial](Docs/Tutorial.md) • [Reference](https://ian.wold.guru/Forth/reference.html) • [Download](https://github.com/IanWold/Forth/releases)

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

After each line it prints `ok` and what's on the stack, Tab completes the names of words, and the arrow keys bring back earlier lines. `CTRL+C` stops a word that's running. To exit the REPL session, type `bye` or press `CTRL+D`.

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

The same descriptions are used to generate the [website's reference](https://ian.wold.guru/Forth/reference.html), and an automated test ensures all the sample code in the descriptions actually execute. Nifty!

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
* **Blocks are stored in `blocks.blk`** in the folder where Ian's Forth was started.
* **`INCLUDE` looks next to the including file first**, then in the current folder.
* **Files are UTF-8 text**, unless they're opened with `BIN`, which reads and writes one byte per character.
* **A few non-standard words are included**, like `NOT`, `CLEAR`, `CLAMP`, and `HYPOT`.

### Beyond the Standard

Some words from other Forths and from the next version of the standard are included too:

* **Quotations** with `[:` and `;]`, and `FIND-NAME`, `FIND-NAME-IN`, `VOCABULARY`, and `CS-DROP` from the next standard.
* **Cooperative multitasking** with `TASK`, `START-TASK`, `PAUSE`, `STOP`, and `AWAKEN`, user variables with `+USER`, and mutexes with `GET` and `RELEASE`, following the multitasking proposal for the next standard. Tasks take turns while the prompt waits for you to type.
* **Scripting**, with `NEXT-ARG`, `ARG`, and `ARGC` for command-line arguments, `GETENV` for environment variables, and `SYSTEM` for shell commands. `STDIN`, `STDOUT`, and `STDERR` work with the file words, so a program can read what's piped into it with `READ-LINE`. `SH-GET` leaves a command's output as a string, and `OPEN-PIPE` and `CLOSE-PIPE` read from or write to a command as if it were a file. `SLURP-FILE`, `SLURP-FID`, and `SPIT-FILE` read and write whole files, `EACH-LINE` runs a word on every line of a file, and `(BYE)` leaves with an exit status.
* **Files and folders**, with `GET-DIR` and `SET-DIR` for the current folder, `OPEN-DIR`, `READ-DIR`, and `CLOSE-DIR` to list a folder, `MAKE-DIR` and `DELETE-DIR`, and `FILE-EXISTS?` and `DIR-EXISTS?`. `FILENAME-MATCH` checks a name against a pattern such as `*.txt`, and `GLOB` runs a word on every path that matches a pattern such as `src/**/*.fth`.
* **Text**: `N>S` and `S>N?` turn numbers into strings and back, and `FORMAT` fills in a string's placeholders, as in `3 10 S" %d of %d done" FORMAT`. `STRING-PREFIX?` and `STRING-SUFFIX?` check how a string starts and ends, `TRIM` removes spaces from both ends, `UPPER` and `LOWER` change capitals, and `SPLIT` runs a word on each piece of a string between separators. `$!`, `$@`, `$+!`, and `$FREE` keep a string of any length in a variable.
* **Regular expressions**, written the way .NET writes them: `MATCH?` checks whether a string contains a match for a pattern such as `(\d+)-(\d+)`, and `GROUP` gives the text of the match and of its captures. `EACH-MATCH` runs a word on every match, `SPLIT-MATCHES` runs a word on each piece of a string between matches, and `REPLACE-ALL` replaces every match, using `$1` for a capture.
* **Collections**: `VECTOR` makes a list of cells that grows as you `PUSH` to it, and `EACH`, `MAP`, `FILTER`, and `REDUCE` work through its items. `TABLE` keeps a value under each string, with `TABLE!`, `TABLE@`, `HAS?`, `REMOVE`, `#KEYS`, and `EACH-KEY`. `SORT` sorts cells with a word that compares them, including a vector's items.
* **JSON**, in a word list of its own that `ALSO JSON` puts in the search order. `S>JSON` reads JSON text, and `JSON@`, `JSONF@`, and `JSON$@` read the numbers and strings in it with paths such as `users[0].name`. `JSON?`, `JSON-TYPE`, `JSON-COUNT`, and `JSON-KEY@` tell what's there, and `JSON>S` gives the text of any part. `JSON{`, `JSON[`, `JSON-KEY`, `JSON$`, `JSON#`, and the other words that write JSON add to a string kept in a variable, and put in the commas.
* **CSV**: `EACH-ROW` runs a word on each row of an open file or of standard input, with the fields on the stack, and `READ-CSV` runs a word on each field of a file. Quoted fields can hold commas and line breaks, `CSV-SEPARATOR` and `CSV-QUOTE` change the characters, and `.QUOTED-CSV` prints a field.
* **Encodings and hashes** for bytes, such as those of a file opened with `BIN`: `>HEX` and `HEX>`, `>BASE64`, `>BASE64URL`, and `BASE64>`, `SHA256`, and `HMAC-SHA256`. `>UTF8` and `UTF8>` turn text into its UTF-8 bytes and back.
* **The web and sockets**, in the `NET` word list: `HTTP-GET`, `HTTP-POST`, `HTTP-PUT`, `HTTP-PATCH`, and `HTTP-DELETE`, and `HTTP-REQUEST` for any other method, leave the answer and its status, over HTTP or HTTPS. `HTTP-HEADER` adds a header to the next request, `HTTP-HEADER@` reads one from the answer, `HTTP-SAVE` downloads a file, and `HTTP-TIMEOUT` limits how long a request can take. `>URL` and `URL>` write text for a URL and read it back. Gforth's socket words, such as `OPEN-SOCKET`, `CREATE-SERVER`, and `ACCEPT-SOCKET`, make TCP connections that the file words read and write, and `SERVE` runs a word on each connection to a port. Other tasks get a turn while these words wait.
* **Colors and the terminal**: `FG` and `BG` set the color of what's printed, from `BLACK` to `WHITE`, `BRIGHT` versions of them, or any color from `RGB`, and `BOLD`, `DIM`, `ITALIC`, `UNDERLINE`, `INVERSE`, `STRIKETHROUGH`, and `BLINK` style it. `DEFAULT-COLOR` and `RESET-STYLE` go back to plain text. Colors only reach a terminal, and `NO_COLOR` turns them off. `FORM` gives the terminal's size, `AT-DELTAXY`, `SAVE-CURSOR-POSITION`, and `RESTORE-CURSOR-POSITION` move the cursor, and `CURSOR-HIDE` and `CURSOR-SHOW` hide and show it. The prompt goes back to plain text and shows the cursor before it prints ok, and so does a program when it ends, even when Ctrl+C stops it.
* **Pictures in the terminal**: `PLOT` draws a graph of a word, such as `FSIN`, with braille characters, and `SPARKLINE` prints numbers as a row of bars like ▁▃▅█▇▄. Turtle graphics are in the `TURTLE` word list: `FORWARD`, `BACK`, `LEFT`, and `RIGHT` move a pen around a page, `PEN-UP`, `PEN-DOWN`, `HOME`, and `ERASE-DRAWING` control it, `DRAW` shows the drawing in the terminal, and `SAVE-SVG` saves it as an SVG picture.
* **Bits and bases**: `POPCOUNT`, `CLZ`, and `CTZ` count bits, `ROL` and `ROR` rotate them, `ARSHIFT` shifts while keeping the sign, and `BYTE-SWAP` reverses a number's bytes. `HEX.`, `DEC.`, and `BIN.` print a number in base 16, 10, or 2 without changing `BASE`.
* **Big integers** with up to about 5 million digits, on their own stack like floating-point numbers, so `BIG 2 100 B** B.` prints 2 to the power 100. Their arithmetic, comparison, and stack words start with `B`, and `>BIG`, `BIG>`, `B>S`, and `S>B?` move them to and from cells and strings.
* **Command-line modes**: `-e` runs code, `-n` runs code on each line of standard input, `--watch` runs a program again whenever it or a file it includes changes, and `--build` makes a program into a single executable, with the `.fth` files from its folder attached.
* **Random numbers** with `RANDOM`, `CHOOSE`, and `SEED`, and **timing** with `UTIME`, `COUNTER`, and `TIMER`.
* **Debugging and developer tools**: `~~` prints where it is and what's on the stack, and `DBG` steps through a word one word at a time. `LOCATE` shows where a word was defined and its definition, `WHERE` lists the lines that use a word, and `EDIT` opens your text editor at a definition. `BENCH` times a word over many runs, and `PROFILE` shows how many times each of your words ran while a word ran, and how long each took. A warning points out a definition whose stack comment doesn't match its code, such as `: SQUARE ( n -- n*n )  DUP DUP * ;`, which leaves two items, and `0 WARNINGS !` turns warnings off.

## Building from Source

You'll need the [.NET 11 SDK](https://dotnet.microsoft.com/download). Clone with submodules to get the standard's test suite:

```sh
git clone --recurse-submodules https://github.com/IanWold/Forth.git
cd Forth
dotnet run --project Forth
dotnet test
```

The website is built with [Metalsharp](https://github.com/IanWold/Metalsharp) from the pages in [Docs](Docs) and the descriptions in the interpreter's own dictionaries. `dotnet run BuildWebsite.cs` writes it to `WebsiteOutput`.

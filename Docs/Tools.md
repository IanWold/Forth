The tools come with `ians-forth` itself, so there's nothing else to install, and they answer the same way however you reach them. At the command line they print text for you to read. An editor gets the same help, warnings and completions from the language server that `ians-forth --lsp` runs, and a script or a coding agent gets them as JSON with `--json`, or as tools from `ians-forth --mcp`, so what you learn here holds in your editor and for an agent too.

Apart from `--watch`, which runs your program again each time you save it, they read a program rather than run it, so nothing in it happens while they look.

## Finding a word

`ians-forth --help` with a word's name explains the word, as `HELP` does at the prompt. When the name isn't a word, it suggests the names that are spelled most like it, as the prompt does, and leaves with exit status 1:

```console
$ ians-forth --help dupp; echo "Exit status $?"
Unable to recognize dupp.
Did you mean dump or dup?
Exit status 1
```

When no name is that close, it suggests `--search` instead:

```console
$ ians-forth --help quaternion; echo "Exit status $?"
Unable to recognize quaternion.
Try ians-forth --search 'quaternion', which looks through the help as well as the names.
Exit status 1
```

`--search` finds words by what they do, for when you know what you want but not what it's called. It lists the words whose names have the text in them first, then the words whose help has its words, with the ones that have more of them, or have them in their name or their help's first sentence, ahead of the rest. Each line is a word's stack effect and the first sentence of its help:

```console
$ ians-forth --search square root | head -3
bsqrt ( B: b1 -- b2 )  Leaves the square root of a big integer, rounded down to a whole number.
fsqrt ( F: r1 -- r2 )  Leaves the square root of a floating-point number.
hypot ( F: r1 r2 -- r3 )  Leaves the length of the longest side of a right triangle, given the lengths of the other two.
```

It prints the first 20 and says how many more there are, and when nothing matches, it says so and leaves with exit status 1. Some words' help says what other Forths call them, so searching for another Forth's name often finds the word to use here, as `ians-forth --search MKDIR-PARENTS` finds `MAKE-DIR`.

`--words` lists the word sets, under the [layer](Design.md#layers) that each belongs to, with how many words each one has. Given a set's name, in any case, or a package's name, it lists the set's words with their stack effects:

```console
$ ians-forth --words 'random numbers'
rnd ( -- u )
random ( u1 -- u2 )
frandom ( F: -- r )
fnormal ( F: -- r )
shuffle ( addr u -- )
seed! ( x -- )
random-bytes ( u -- addr u )
uuid ( -- addr u )
uuid7 ( -- addr u )
s>uuid? ( addr1 u1 -- addr2 u2 flag )
```

In a project, all three know the words of the packages that `project.fth` names too, once `ians-forth --get` has fetched them. They read the packages as `--check` does, without running them, and say which packages they couldn't read and why. They treat a package that can't load as one they couldn't read. In a package's own folder, `--words` also takes the package's name, which is the name of the file that `MAIN` names without its `.fth`, and lists the package's public words.

## Checking a program without running it

`--check` reads a program and reports what's wrong with it, without running any of it:

```forth rainfall.fth
: INCHES ( mm -- in )  10 * 254 / ;
: TOTAL ( mm1 mm2 -- in )  + INCHS ;
: AVERAGE ( mm1 mm2 -- mm )  + 2 ;
```

```console
$ ians-forth --check rainfall.fth; echo "Exit status $?"
rainfall.fth:2:30: error: INCHS: Unable to recognize word. [-13]
rainfall.fth:3:1: warning: AVERAGE says ( mm1 mm2 -- mm ) but leaves 2 items. [stack-comment]
Exit status 1
```

Running the file would stop at the first error, but `--check` carries on and reports every unknown word, every control structure or comment that isn't closed, and the warnings that running would give, such as a stack comment that doesn't match its code. It follows `INCLUDE`, `REQUIRE` and the project's packages by reading them too, as long as they're in the project's folder, or in the script's own folder and your own packages folder when there's no project, and checks each file named after it. It exits with status 1 if it found an error, so it can stop a CI job.

It finds definitions by reading for the defining words it knows, such as `:`, `VARIABLE`, `CREATE` and `VALUE`. A word made by a defining word of the program's own, or by `EVALUATE`, is unknown to it, since that would mean running the program. Once `--check` reaches code like that, an unknown word is a note rather than an error, since that code might have defined it. An unknown word before that point is still an error, and so is a structure that isn't closed, wherever it is:

```forth gauges.fth
: INCHES ( mm -- in )  10 * 254 / ;
: TOTAL ( mm1 mm2 -- in )  + INCHS ;
S" : CALIBRATED ( mm -- mm )  2 + ;" EVALUATE
12 CALIBRATED INCHES DROP
```

```console
$ ians-forth --check gauges.fth; echo "Exit status $?"
gauges.fth:2:30: error: INCHS: Unable to recognize word. [-13]
gauges.fth:4:4: note: CALIBRATED: Unable to recognize word. [-13]
Exit status 1
```

`CALIBRATED` is a note, since the `EVALUATE` before it might have defined it. Nothing before `INCHS` could have defined it, so it stays an error. The order is the one the program would run in, so code in an included file counts from the line that includes it. Notes and warnings don't change the exit status, so `INCHS` alone makes it 1.

A check can also miss part of a program. It stops with a note when checking takes too long. A file outside the folders that it reads gives a warning and isn't read. So does a file that's more than 64 includes deep. `ians-forth --check --strict` makes each of these an error. That suits a CI job that has to know the whole program was checked. A file or package that the check can't find or read is an error with or without `--strict`. With `--json`, the document's `complete` is false whenever the check missed some of the source. [JSON output of the command line](JsonCliOutput.md) describes it.

The check doesn't show a package's own warnings and notes. It does show an error that would stop a package from loading, since the program can't run without the package. That error appears at the program's `REQUIRE`, even for a package that another package loads. It names the package that failed. It keeps the error's code, as in `main.fth:1:1: error: REQUIRE: Package gauges could not load calibration.fth. [-38]`. Only the first error in each package appears, since running the program would stop there. With `--strict`, a file in a package that the check didn't read is an error at that `REQUIRE` too.

`--check` checks a project file by its own rules, since a project file isn't a program. It reports each project word that's missing an argument, has an argument that isn't allowed, or appears more often than it can. It warns about files and packages that the project file names but that aren't in place yet. [Checking a project file](Projects.md#checking-a-project-file) shows both. In a project's folder, `--check *.fth` checks the project file along with the program.

Editors get the same from `ians-forth --lsp`, a language server that talks to an editor over standard input and output. As you type, it gives the same errors and warnings, colors words as the prompt does, shows a word's help or stack comment when you hover over it, completes the words in scope, and goes to a definition or finds every use of a word. [Editing Ian's Forth](Editing.md) sets it up in VS Code, Neovim and Helix.

## Watching a program as you write it

`--watch` runs a program, and then runs it again each time you save it:

```sh
ians-forth --watch game.fth
```

Each run starts afresh, in a new Ian's Forth, and the screen is cleared before it. Changes to the files that the program includes count too, and anything after the file is passed to the program as usual.

If a file changes while the program is still running, Ian's Forth stops it and starts again. An error is printed as usual, and Ian's Forth carries on watching, so you can fix the mistake and save again. Press Ctrl+C to stop watching, which stops a run that's still going in order first, as it would stop the program on its own.

## Output for other programs

With `--json`, `--version`, `--help`, `--search`, `--words`, `--portability`, `--check` and `--test` print one JSON document on one line in place of their text, for a script or a coding agent to read, and so does a program run from a file or with `-e` or `-n`, as in `ians-forth --json report.fth`. [JSON output of the command line](JsonCliOutput.md) describes each document, member by member, and a coding agent can have the same documents from `ians-forth --mcp`, as [The commands as MCP tools](CodingAgents.md#the-commands-as-mcp-tools) sets up.

With `--markdown`, `--help WORD` and `--words SET` print Markdown instead, laid out as the [word reference](https://ian.wold.guru/Forth/reference.html)'s pages are, with a heading for each word and its stack effect, a line that says where the word comes from, and its examples as Forth code:

```console
$ ians-forth --help ABS --markdown | head -n 5
## `abs ( n -- u )`

From the Core word set of the Forth 2012 standard.

Leaves the absolute value of a number, which is the number without its sign.
```

A word named in See also links to its place in the word reference, or is left as code when it belongs to a package that the word reference doesn't have. Standard output has only the Markdown on it, and with any other command, `--markdown` says what it works with and leaves with exit status 2. It can't be used with `--json`. It's how a package gets a reference of its own: in the package's folder, `ians-forth --words NAME --markdown > REFERENCE.md` writes a page of its public words and their help, as the [package tutorial](WritePackage.md#the-rest-of-the-template) does.

## Editors, coding agents and .NET

Three more guides take these tools further. [Editing Ian's Forth](Editing.md) sets up VS Code, Neovim and Helix with the language server, and checks programs and their layout in CI. [Programming with Coding Agents](CodingAgents.md) works with an agent through the MCP server, the checker and tests. [Embedding in .NET](Embedding.md) runs Ian's Forth inside a program written in C#, so the people who run the program can change what it does in Forth.

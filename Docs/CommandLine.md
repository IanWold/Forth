`ians-forth` runs programs, code and the prompt, and its options run the tools that come with it. This page lists every option, the exit statuses, and the environment variables that Ian's Forth reads. The [scripting guide](Scripting.md) shows them at work.

`ians-forth --help` prints the options:

```console
$ ians-forth --help
Usage:
  ians-forth                           Start a prompt
  ians-forth FILE...                   Run programs
  ians-forth FILE ARG...               Run a program that reads its arguments with next-arg
  ians-forth -e CODE                   Run code, before, between or after files
  ians-forth -n CODE                   Run code on each line of standard input
  ians-forth --debug FILE ARG...       Run a program, and stop at a prompt where it fails
  ians-forth --profile FILE ARG...     Run a program, and then show how long each of its words took
  ians-forth --watch FILE ARG...       Run a program again whenever it changes
  ians-forth --test FILE...            Run files of tests and count how many passed
  ians-forth --test --cover FILE...    Run tests and list the definitions that they didn't run
  ians-forth --test FILE:LINE          Run only the test that starts on LINE, and the rest of FILE without its other tests
  ians-forth --build FILE -o OUT       Make OUT, a program that runs FILE
  ians-forth --build                   Make the program that project.fth names
  ians-forth --build --embed PATTERN   With either of those, put the files that match PATTERN inside too
  ians-forth --get                     Get the packages that project.fth names
  ians-forth --get --check             Check packages against project.lock, without git or the network
  ians-forth --get NAME URL TAG        Get a package, for this project or for scripts outside one
  ians-forth --check FILE...           Report unknown words, unclosed structures and warnings, without running anything
  ians-forth --check --strict FILE...  Check, and fail if the check stops early or skips a file
  ians-forth --portability FILE...     List the words that programs use from outside the Forth 2012 standard, without running anything
  ians-forth --format FILE...          Lay out files and folders of Forth by Ian's Forth's conventions, changing spaces, blank lines and the case of words and numbers
  ians-forth --format                  Lay out every Forth file in the folder that project.fth is in
  ians-forth --format --check          With either of those, report what would change, without changing anything
  ians-forth --lsp                     Run a language server for editors, over standard input and output
  ians-forth --mcp                     Run an MCP server for coding agents, over standard input and output
  ians-forth --help WORD               Explain a word
  ians-forth --search TEXT             Find the words whose names or help match TEXT
  ians-forth --words                   List the word sets
  ians-forth --words SET               List the words in a set, with their stack effects
  ians-forth --version                 Print Ian's Forth's version
  ians-forth --json ...                With --version, --help, --search, --words, --portability, --test, --check, or a program to run, print JSON instead of text
  ians-forth --markdown ...            With --help WORD or --words SET, print Markdown instead of text
```

## Files and arguments

With nothing after it, `ians-forth` starts the prompt, which the [tutorial](Tutorial.md) introduces. Given a file, it runs it as if it had been typed at the prompt, and leaves when it gets to the end. With more than one, it runs them in order, so a file can use the words that an earlier one defined.

Anything after a file is passed to that file's program, which reads it with `NEXT-ARG` or `ARG`, and `PARSE-OPTIONS` for options of its own. When a program ends, Ian's Forth runs the arguments it didn't use up as files, so a program uses up the ones that are meant for it. Before the first file, an argument that starts with `--` is one of Ian's Forth's own options, and one it doesn't have stops it with exit status 2 before anything runs. [Arguments and the environment](Scripting.md#arguments-and-the-environment) shows a program reading its arguments.

## Options

### `-e`

`-e CODE` runs the code, as if it had been typed at the prompt. It can be given more than once and mixed with files, and they all run in order, as in `ians-forth square.fth -e "12 SQUARE ."`. Without a file after it, Ian's Forth leaves once the code has run. An error in the code says only the word and the message, since there's no file or line to give.

### `-n`

`-n CODE` runs the code once for each line of standard input, with the line on the stack as a string. The code is compiled once, before the first line, as a definition is, so it can use `IF` and loops, and the stack carries over from one line to the next. A `-e` before it runs before the first line, and a `-e` after it runs once standard input ends. An error says which line of standard input it happened on, as in `stdin:3:1:`. [Code on the command line](Scripting.md#code-on-the-command-line) has examples.

### `--debug`

`--debug FILE ARG...` runs a program, and when an error isn't caught, stops at a prompt where it happened, with the stacks as they were and every word defined, rather than ending. A task that fails stops in that task. Leaving the prompt lets the program fail as it would have. [Stopping where it failed](Debugging.md#stopping-where-it-failed) shows it.

### `--profile`

`--profile FILE ARG...` runs a program as usual, and when it ends, prints a table on standard error with each word that the program defined, how many times it ran, how long it spent working and how long it spent waiting, with the word that worked longest first. [Finding what's slow](Debugging.md#finding-whats-slow) reads one.

### `--watch`

`--watch FILE ARG...` runs a program, and runs it again in a new Ian's Forth, after clearing the screen, each time the file or a file it includes is saved. A run that's still going when a file changes is stopped first. An error is printed as usual, and watching carries on until Ctrl+C.

### `--test`

`--test FILE...` runs files of tests, each in a fresh Ian's Forth, and counts how many passed. A test that fails prints where it starts and what was wrong, and an error that isn't caught counts as a failure too, while the files after it still run. It leaves with exit status 1 when anything failed.

A file's name with a colon and a line, as in `calc-test.fth:8`, runs only the test that starts on that line, along with the rest of the file without its other tests, and a line where no test starts stops it with exit status 2 before anything runs. [Testing](Testing.md#files-of-tests) shows both.

### `--cover`

`--cover`, after `--test`, lists the definitions in the files being tested that no test ran, with where each one is. It works only with `--test`. [What the tests miss](Testing.md#what-the-tests-miss) shows it.

### `--build`

`--build FILE -o OUT` makes a program into a command of its own, called OUT, which runs without Ian's Forth installed. The command is a copy of `ians-forth` with the program attached, so it's about the same size, and it runs anywhere that `ians-forth` would. It carries every `.fth` file in the program's folder and the folders inside it, apart from folders whose names start with a dot, and `INCLUDE` and `REQUIRE` find them there before they look on the disk. All of the arguments go to the program, even `--help`, `0 ARG` is the command's own name, and it has the same exit statuses as `ians-forth`.

In a project, `--build` on its own makes the program that the project file's `MAIN` names into a command called after its `OUTPUT`, after checking the packages as `--get --check` does, and carries the packages too. [Projects](Projects.md#what-a-built-program-carries) lists what goes in, and [Building a program to share](Scripting.md#building-a-program-to-share) builds one.

Either form stops without writing anything when the project or one of its packages needs a newer Ian's Forth than the one running, as [The version of Ian's Forth](Projects.md#the-version-of-ians-forth) says.

On Windows, give OUT a name that ends in `.exe`. On macOS, `--build` signs the command with `codesign`, which macOS requires before it runs it.

### `-o`

`-o OUT`, after `--build FILE`, names the command to make. A path that's relative goes from the current folder.

### `--embed`

`--embed PATTERN`, with either form of `--build`, attaches more files to the command, such as templates, pages and data, which the program reads through `PROGRAM-PATH`. The pattern is one that `GLOB` takes, relative to the main file's folder, and a pattern that matches a folder takes everything in it apart from names that start with a dot. It can be given as many times as needed. A pattern that matches nothing stops the build. Put quotes around a pattern with `*` in it, so that the shell leaves it for Ian's Forth.

### `--get`

`--get` on its own reads `project.fth` in the current folder, or the nearest one above it, fetches each package that it names into `packages` with git, along with the packages they use, and writes `project.lock`. Outside a project, it fetches every package in your own packages folder again.

`--get NAME URL TAG` adds a `DEPENDS` line for the package to the project file, or changes the one that's there, and fetches it, and outside a project, adds it to your packages folder. `--get --check` checks the `packages` folder against `project.lock`, without git or the network. Each of them stops when the project or one of its packages needs a newer Ian's Forth than the one running. [Projects](Projects.md#getting-packages) has the details.

### `--check`

`--check FILE...` reads programs and reports what's wrong with them without running any of them: every unknown word, every control structure or comment that isn't closed, and the warnings that running would give, such as a stack comment that doesn't match its code. It follows `INCLUDE`, `REQUIRE` and the project's packages. It reports an error that would stop a package from loading at the program's `REQUIRE`. When the project needs a newer Ian's Forth than the one running, it reports that at the `IANS-FORTH` line of `project.fth`, and goes on. It leaves with exit status 1 if it found an error, or couldn't read a file, so it can stop a CI job. [Checking a program without running it](Tools.md#checking-a-program-without-running-it) shows its output.

Given `project.fth`, it checks the project file by its own rules. It also warns about the files and packages that the file names but that aren't in place yet. [Checking a project file](Projects.md#checking-a-project-file) has the details.

With `--get`, it checks the packages instead, as `--get` says, and with `--format`, it reports what the formatter would change, as `--format` says.

### `--strict`

`--strict`, after `--check`, makes a check fail when it couldn't read all of the source. Without it, a check that takes too long stops with a note. A file outside the folders that it reads gives a warning and isn't read. So does a file that's more than 64 includes deep. With `--strict`, each of these is an error. For a file in a package, the error is at the program's `REQUIRE`. The check then leaves with exit status 1. A file or package that the check can't find or read is an error either way. `--strict` works only with `--check`. [Checking a program without running it](Tools.md#checking-a-program-without-running-it) says which folders it reads.

### `--portability`

`--portability FILE...` reads programs without running them, and lists each word that they use from outside the Forth 2012 standard, grouped by where it comes from, with where it's used. It leaves with exit status 1 if it couldn't read a file. [Standard Forth and Ian's Forth](Portability.md#telling-them-apart) reads its report.

### `--format`

`--format FILE...` lays out the files, and the `.fth`, `.4th` and `.forth` files in the folders given, by Ian's Forth's conventions, changing only spaces, blank lines and the case of words and numbers, and prints the name of each file it changes. On its own, it lays out the project that the current folder is in, skipping its `packages` folder. `--format --check` changes nothing, and leaves with exit status 1 when a file would change. [The formatter](Layout.md#the-formatter) says what it changes.

### `--lsp`

`--lsp` runs a language server, which talks to an editor over standard input and output with the Language Server Protocol. It gives the editor errors and warnings as you type, colors, the help for the word under the cursor, completion, definitions, uses and formatting. [Editing Ian's Forth](Editing.md) sets it up.

### `--mcp`

`--mcp` runs an MCP server, which talks to a coding agent's client over standard input and output with the Model Context Protocol, in its 2026-07-28 version, or 2025-11-25 or 2025-06-18 for a client that asks for one of them. Its six tools are commands from this page: `search_words` is `--search`, `describe_word` is `--help WORD`, `list_words` is `--words`, `check_files` is `--check`, `run_tests` is `--test`, and `run_code` runs code as `-e` does, or a file with its arguments. Each result is the document that its command prints with `--json`. [The commands as MCP tools](CodingAgents.md#the-commands-as-mcp-tools) sets it up.

### `--help`

`--help` on its own prints the options, as above. `--help WORD` explains a word, as `HELP` does at the prompt, the words of the project's packages included once `--get` has fetched them. When the name isn't a word, it suggests the names spelled most like it, or `--search`, and leaves with exit status 1.

### `--search`

`--search TEXT` finds words by what they do. It lists the words whose names have the text in them first, then those whose help has its words, the better matches first, each with its stack effect and the first sentence of its help. It prints the first 20 and says how many more there are, and when nothing matches, it says so and leaves with exit status 1.

### `--words`

`--words` lists the word sets, under the layer that each belongs to, with how many words each has. `--words SET`, with a set's name in any case or a package's name, lists the set's words with their stack effects. In a package's own folder, it takes the package's name too, and lists its public words.

### `--version`

`--version` prints the version of Ian's Forth, as in `Ian's Forth 0.12.0`, and a build from source without a version prints `Ian's Forth, built without a version`.

### `--json`

`--json`, with `--version`, `--help`, `--search`, `--words`, `--portability`, `--check`, `--test`, or a program to run from a file or with `-e` or `-n`, prints one JSON document on one line in place of the text, for a script or a coding agent to read. It can go before or after the rest, but a program's own arguments come after its file, so for a program it goes before the file. With any other command, it's a mistake in the command line, which the document reports. [JSON output of the command line](JsonCliOutput.md) describes every document.

### `--markdown`

`--markdown`, with `--help WORD` or `--words SET`, prints Markdown in place of the text, laid out as the word reference's pages are, which is how a package makes a reference of its own. With any other command, or with `--json`, it says what it works with and leaves with exit status 2. [Output for other programs](Tools.md#output-for-other-programs) shows it.

## Exit statuses

When a program gets to its end, Ian's Forth leaves with exit status 0. To choose the exit status yourself, use `(BYE)`, as in `3 (BYE)`. Otherwise it's one of these, and they're the same for a program built with `--build`:

- 0: the program got to the end, or left with `BYE` or `QUIT`.
- 1: an error wasn't caught, a task failed and nothing joined it, a test failed, `--check` found an error, `--check` or `--portability` couldn't read a file, `--check --strict` didn't read all of the source, or `--help`, `--search` or `--words` found nothing.
- 2: an option or an argument was wrong, as `PARSE-OPTIONS` and `USAGE-ERROR` report, and as `ians-forth` reports for its own, such as an option it doesn't have, a command without the files it needs, as in `--test` or `--portability` on its own, `--json` or `--markdown` with a command it doesn't work with, or a line that no test starts on.
- 130: Ctrl+C stopped it, by sending SIGINT.
- 143: SIGTERM stopped it, as `kill`, docker and systemd send.
- 129: SIGHUP stopped it, as a terminal sends when it closes.
- 141: its standard output was a pipe that was closed, as `head` closes it once it has its lines.
- 137: SIGKILL stopped it, as the system does when it runs out of memory, with no chance to run anything first.
- n: `(BYE)` left with n.

130, 143, 129 and 141 are 128 plus the number of SIGINT, SIGTERM, SIGHUP or SIGPIPE, which is the status a shell gives a program that the signal ended, and the one `$?` leaves for a program that `RUN` or `SYSTEM` ran. A signal stops a program in order, so its scopes and its tasks' cleanup run first, and nothing is printed, since being asked to stop isn't an error. Then Ian's Forth ends as killed by the signal, as other commands do, so a shell loop that runs it stops at Ctrl+C. Windows has no signals to end with, so there it leaves with 130, 143 or 141 instead, as [Platforms](Platforms.md#signals) says. [Tasks and Channels](Tasks.md#ctrlc-and-other-signals-stop-a-program-cleanly) shows how a program can take the signals itself.

## Environment variables

### `IANS_FORTH_THEME`

`IANS_FORTH_THEME=terminal` colors the prompt, errors and warnings with the terminal's own colors, which suit a light background. Without it, Ian's Forth uses the Monokai theme's colors, which are made for a dark one.

### `NO_COLOR`

`NO_COLOR`, set to anything, turns colors off, as [no-color.org](https://no-color.org) describes. Without it, Ian's Forth colors only what goes to a terminal, so a file or another program never gets the codes that make the colors.

### `COLORTERM`

`COLORTERM=truecolor` or `COLORTERM=24bit`, which terminals with 24-bit color set, gives the theme's exact colors. Otherwise Ian's Forth uses the nearest of the 256 colors that every color terminal has.

### `VISUAL` and `EDITOR`

`EDIT` opens a word's file in the editor that `VISUAL` names, or `EDITOR` when `VISUAL` isn't set, at the word's line. Without either, it's `vi`, or Notepad on Windows. For VS Code and VSCodium, `EDIT` passes the line with `-g`, and for others with `+` and the line, as vi, Emacs and nano take it.

### Others

`PATH` is where `RUN`, `OPEN-PROGRAM` and `OPEN-PIPE` look for a program named without a folder, along with `PATHEXT`'s extensions on Windows. `HOME`, or `USERPROFILE` on Windows, is the folder that `HOME-DIR` leaves, and on Linux, `XDG_CONFIG_HOME`, `XDG_CACHE_HOME` and `XDG_DATA_HOME` move the folders that `CONFIG-DIR`, `CACHE-DIR` and your packages folder are in. A program reads any other variable with `GETENV`.

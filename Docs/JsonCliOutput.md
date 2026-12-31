With `--json`, `--version`, `--help`, `--search`, `--words`, `--portability`, `--check` and `--test` print one JSON document on one line in place of their text, for a script or a coding agent to read, and so does a program run from a file or with `-e` or `-n`. `--json` can go before or after the rest, as in `ians-forth --help DUP --json`, but a program's own arguments come after its file, so for a program it goes before the file, as in `ians-forth --json report.fth`. Standard output has nothing else on it, with no colors or prompts, even when the command line is wrong, and the exit status is the one the command leaves without `--json`, from the list in [Exit statuses](CommandLine.md#exit-statuses). The other commands, such as `--build` and `--debug`, aren't made for other programs to read, so `--json` with one of them is a mistake in the command line, and the document says so. A coding agent can have the same documents from `ians-forth --mcp`, as the results of tools, which [The commands as MCP tools](CodingAgents.md#the-commands-as-mcp-tools) sets up.

## Every document

Every document starts with `format` and `release`, and ends with `diagnostics`. `format` is 1, and changes only when a document changes in a way that could break a program that reads it. `release` is the release of Ian's Forth that printed the document, such as `"0.11.0"`, or null for a build without a version. A fact that Ian's Forth doesn't know, such as the file of an error in code from `-e`, is null rather than a guess.

## Diagnostics

`diagnostics` lists the errors and warnings, each with the same seven members, which are the parts of what the text form prints:

- `code`: the error's exception number, such as `-13`, or the warning's name, such as `"stack-comment"`, which is what the text form shows in brackets, or null when it has neither, as for a mistake in the command line.
- `severity`: `error`, `warning`, or `note` for an unknown word that `--check` can't be sure of, as [Checking a program without running it](Tools.md#checking-a-program-without-running-it) explains.
- `file`, `line` and `column`: where it happened, counting from 1, or null when that's not in a file. An error in code from [`-n`](Scripting.md#code-on-the-command-line) gives `stdin`, the line of standard input it was on, and column 1.
- `message`: what went wrong, without the place.
- `trace`: what the text form prints under the error, as records, innermost first.

Each of the trace's records has a `kind`, a `name`, a `file`, `line` and `column`, and `times`. A `word` is a word defined in a file that the error passed through, with the place in its definition, and `times` says how many times in a row it was there, for a word that calls itself. A `built-in` is a built-in word that ran the code, such as `EVALUATE`. An `include` is a file that loaded the one the error happened in, at the line that loaded it, a `task` is the task that the error happened in, named in `name`, and `more` stands for the outer records that a long trace leaves out. A member that doesn't apply to a record's kind is null.

## What each command adds

Between them, each command gives its own members:

- `--help WORD`: `words`, with the word's record, or with nothing when it isn't a word, and then `suggestions`, with the records of up to three names spelled like it.
- `--search TEXT`: `query`, `total`, which counts every match, and `words`, with the records of the first 20.
- `--words`: `sets`.
- `--words SET`: `set`, and the records of its words in `words`.
- `--help`: `options`, with the `usage` and what it `does` for each line that `ians-forth --help` prints.
- `--version`: `sets` and `options`.
- `--portability FILE...`: `files`, with the files it read, `words`, with a record for each use of a word from outside the standard, in the order that the text lists them, and `complete`, which is false when some of the program can't be followed without running it, so there may be more.
- `--check FILE...`: `complete`. It's false when the check missed some of the source, in one of four ways. The check stops when it takes too long. It skips a file outside the folders it reads. It also skips a file that's more than 64 includes deep. It can fail to find or read a file or package too. A note for a word that the check can't be sure of leaves `complete` true. `--strict` leaves `complete` as it is. It only makes the diagnostics for what the check missed into errors. For a file in a package, that diagnostic is at the program's `REQUIRE`. `--portability`'s `complete` is false in more cases. It's false whenever this one is. It's also false for any code that can't be followed without running it, such as code that `EVALUATE` runs. The rest of what `--check` finds is in `diagnostics`. A project that needs a newer Ian's Forth gives one with code -277 at the `IANS-FORTH` line of `project.fth`, even when `project.fth` isn't one of the files.
- `FILE`, `-e CODE` or `-n CODE`: `output`, with what the program printed.
- `--test FILE...`: `tests`, `totals`, `leaks`, `coverage` and `output`.

## Words

A word's record is what its help says, in parts:

- `name`: the word's name.
- `wordList`: the word list that has it, such as `FORTH`, `JSON`, or a package's name.
- `set`: its word set, or the name of a package of the project's.
- `layer`: `core-language`, `standard-library`, `official-package`, or `package` for a package of the project's.
- `origin`: `standard` for a word of the Forth 2012 standard, `ians-forth` for one of Ian's Forth's own, and `package` for one of a package of the project's.
- `package`: the package that `REQUIRE` loads to define it, or null for a built-in word.
- `effect`: its stack effect, or null when it has no stack comment.
- `checked`: what the stack-effect checker found: `agreed`, `disagreed`, `unchecked` when it couldn't count the items, or `uncommented`. It's `contract` for a built-in word, whose stack effect is part of what it is rather than a comment to compare with code, `skipped` for a word that isn't a colon definition, such as a variable, and null when its package couldn't be read.
- `immediate`: true for a word that runs while a definition is being compiled, as IF does, rather than being compiled into it.
- `compileOnly`: true for a word that works only inside a definition, as IF does, and throws exception -14 outside one.
- `lifetime`: how long what the word leaves lasts and who releases it, or null when its help says nothing about that. Its `kind` is `caller` for something that's yours to release, and then `release` names the word that releases it, such as `FREE` or `CLOSE-FILE`. The other kinds are `owner`, `short-lived`, `literal`, `view`, `lent`, `registered` and `permanent`, with `release` null, as [Who owns what](Design.md#who-owns-what) explains.
- `waits`: true for a word that can wait, giving other tasks a turn, as KEY and READ-FILE do.
- `help`: its help, as `--help` prints it.
- `examples`: the examples in its help.
- `seeAlso`: the names after "See also:".
- `reference`: its address in the [word reference](https://ian.wold.guru/Forth/reference.html), or null for a package of the project's.
- `file` and `line`: where its package defines it, or null for a built-in word.

A word from a package has null for `immediate`, `compileOnly`, `lifetime` and `waits`, since a package says those only in its help.

## Sets

A set has its `name`, `layer`, `wordList` and `package`, and a `count` of its words. When a package of the project's can't be read, its `count` is null, and `problem` says why.

## Portability

A record of `--portability`'s has the word's `name`, its `group`, which is `ians-forth`, `gforth`, `package`, `platform`, `tested` or `unknown`, for the headings of the text, the `package` and the `platform` it comes from, or null, the `file`, `line` and `column` where it's used, and the `message` that the language server shows for it.

## Programs

A program that runs with `--json` prints into `output` rather than onto standard output, so what it prints can't spoil the document, even when it looks like JSON or has control characters in it. An error that nothing catches, a task that fails, and every warning go in `diagnostics` rather than on standard error, but what the program writes to standard error itself is left there, as it's written. `output` is text, so bytes that aren't UTF-8 become U+FFFD, the replacement character. It has what the commands that `SYSTEM` and `RUN` start print too, but not what a C library that the program calls prints for itself, as `printf` does, since that goes straight to standard output, ahead of the document.

## Tests

`--test` lists every test that ran in `tests`, in the order they ran, each as a record:

- `file`, `line` and `column`: where the test's `T{` or `FOR-ALL` is.
- `label`: what the last `TESTING` before it said, or null.
- `kind`: `T{` or `FOR-ALL`.
- `result`: `passed`, `failed`, or `threw` when its code threw an exception. A `T{` that threw ends its file, as an error that nothing catches does, and the error is in `diagnostics` too.
- `problem`: what was wrong, or null for a test that passed. That's `INCORRECT RESULT`, `WRONG NUMBER OF RESULTS`, `INCORRECT FP RESULT`, `WRONG NUMBER OF FP RESULTS`, `INCORRECT BIG-INTEGER RESULT` or `WRONG NUMBER OF BIG-INTEGER RESULTS`, the message of the error that a test threw, or for a `FOR-ALL`, the run that failed and how.
- `expected` and `actual`: what the test expected and what its code left, as text, in decimal, with the floating-point numbers after `F:` and the big integers after `B:`, or null when it threw. For a `FOR-ALL`, `expected` is null, and `actual` is the input that failed, or null when none did.
- `seed`: for a `FOR-ALL` that failed, the seed to set with `SEED!` for the input that failed to come first, and for one that passed, the seed it started with, as text, since it can be larger than some JSON readers allow for a number.

`totals` has the counts of tests `passed` and `failed`, as the text form's last line does. `leaks` has a record for each file of tests that left memory allocated or files open, with its `file`, the `memory` and `files` it left, and the `places` that made them, each with a `file`, `line`, `word` and `task`. `coverage` is null without `--cover`, and with it has how many `definitions` there were, how many `ran`, and the ones that were `missed`, each with its `file`, `line` and `name`. `output` is what the files of tests printed, as it is for a program.

## Compatibility

From version 1.0, these documents come under the promise in [Design Principles](Design.md#compatibility). A program that reads one keeps working within a major version. A release can add a member to a document or to a record. A new command can give a new document. It doesn't remove a member, rename one or change what one means. `format` stays 1 within a major version. A program should skip the members it doesn't know rather than treat them as an error.

A member that holds one of a few names, such as `severity`, `kind`, `layer`, `group` or `result`, can gain a name in a later release. A program should do something sensible with a name it doesn't know, such as showing a new kind of trace record as text. The text that's written for people, such as `message` and `help`, can change in any release. A program that checks for an error compares its `code`. The MCP server's tools give the same documents. The same holds for them.

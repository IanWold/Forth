<section class="container" style="text-align: center; padding-block: 10rem">
    <h1><img src="./logo.svg" width="42" style="margin-bottom: -5px;"> Ian's Forth</h1>
    <p>
        A modern, general-purpose Forth for everyday programming
        <br/>
        <small><!-- version --></small>
    </p>
</section>

Ian's Forth combines standard Forth with practical facilities for concurrency, modularity, scripting, and application development. Underneath, it's compliant with the [2012 Forth Standard](https://forth-standard.org/standard/index) and verified directly against the [standard's test suite](https://github.com/Forth-Standard/forth-standard-test-suite), and every word explains itself, with help whose examples are tested. [Design Principles](Design.md) says what it's for and how its words are designed.

```forth
: SQUARE ( n -- n*n )  DUP * ;
7 SQUARE .  \ 49

: COUNTDOWN ( n -- )
    BEGIN DUP . 1- DUP 0= UNTIL
    DROP ." Liftoff!" ;
5 COUNTDOWN  \ 5 4 3 2 1 Liftoff!
```

## Install

On Linux or macOS:

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
```

On Windows, in PowerShell:

```powershell
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

The [install page](Install.md) covers specific versions, other folders and uninstalling.

## Run

Run `ians-forth` to start a prompt, and type `bye` to leave it. To run a program instead, give it the file:

```sh
ians-forth program.fth
```

Anything after the file is passed to the program, which reads it with `NEXT-ARG`. On Linux and macOS, start a file with `#!/usr/bin/env ians-forth` to run it like any other command.

To find out what a word does, use `HELP DUP` at the prompt, or `ians-forth --help dup` on the command line.

New to Forth? The [tutorial](Tutorial.md) walks you through the prompt, the language and running files, and the [guides](Guides.md) go on from there.


When someone has already written the code you need, such as a Markdown renderer, you can use theirs. A package is a folder of Forth that someone else wrote, which a program loads by its name, as in `REQUIRE markdown`. Packages come straight from git repositories, and there's no registry: a program's project file names each package it uses, where its repository is, and which version to use. The [package tutorial](WritePackage.md) writes one and uses it from start to finish, and this guide covers the details.

## Using packages

A program that uses packages lives in a folder with a project file, called `project.fth`. It's Forth, so it can have comments, but it can only use the project words: `DEPENDS`, `MAIN`, `OUTPUT`, `EMBED` and `IANS-FORTH`.

```forth server/project.fth
\ A server that renders its pages from Markdown
MAIN server.fth
OUTPUT server
IANS-FORTH 0.9.0
DEPENDS markdown https://github.com/someone/markdown-forth v1.2.0
```

Each `DEPENDS` line names a package, the git repository it comes from, and the tag of the version to use. `ians-forth --get` reads the project file and fetches each package into a folder called `packages`, beside `project.fth`, in a folder named for its repository, such as `packages/github.com/someone/markdown-forth`. Packages can use other packages, and `--get` fetches those too.

`--get` also writes `project.lock`, which records the commit that each tag gave and a SHA-256 hash of the package's files. Commit the `packages` folder and `project.lock` along with the program. Then the program still runs, and builds, if a package's repository changes or disappears, and the code that people read is the code that runs.

The examples here use packages from folders on your computer, each a git repository with a tag, as the tutorial makes them. Here's one called `hello`, with two files:

```forth repos/hello/hello.fth
: GREET ( -- )  ." Hello from a package" ;
```

```forth repos/hello/shout.fth
REQUIRE hello.fth
: SHOUT ( -- )  GREET ." !" ;
```

```forth project.fth
\ A program that greets people
```

`--get` with a package's name, its repository and a version adds a `DEPENDS` line to the project file and fetches the package:

```console
$ cd repos/hello
$ git init -q
$ git add .
$ git commit -q -m "Say hello"
$ git tag v1.0.0
$ cd ../..
$ ians-forth --get hello repos/hello v1.0.0
Got hello v1.0.0
```

A program loads a package with `REQUIRE` and its name. A package's words go in a word list named for the package, which `REQUIRE` adds to the search order, so the program can use them straight away:

```forth
REQUIRE hello
GREET  \ Hello from a package
```

`REQUIRE hello` loads `hello.fth` from the package's folder, and a path that starts with the package's name loads another file in it, whose words go in the same word list:

```forth
REQUIRE hello/shout.fth
SHOUT  \ Hello from a package!
```

`REQUIRE` loads each file only once, however many files ask for it, so packages can `REQUIRE` the packages they use without loading them twice.

A package that the project file doesn't name stops `REQUIRE` with exception -38, and the message says what to do about it:

```console
$ ians-forth -e 'REQUIRE markdown'
REQUIRE: Package not found: markdown. project.fth doesn't depend on it, so add it with ians-forth --get markdown URL TAG.
```

One that the project file names but `--get` hasn't fetched yet, such as after someone adds a `DEPENDS` line by hand, says "project.lock doesn't have it, so run ians-forth --get."

The package's word list goes just after `FORTH`, so the words that the program defines come first, and a package loaded later comes before one loaded earlier:

```forth
ORDER
\ Search order: FORTH hello
\ Compilation: FORTH
```

When a package has a word with the same name as a word in another word list in the search order, one of them hides the other, and `REQUIRE` warns about it, so two packages can't quietly change what a word means:

```forth repos/loud/loud.fth
: GREET ( -- )  ." HELLO FROM ANOTHER PACKAGE" ;
```

```console
$ cd repos/loud
$ git init -q
$ git add .
$ git commit -q -m "Say hello loudly"
$ git tag v1.0.0
$ cd ../..
$ ians-forth --get loud repos/loud v1.0.0
Got hello v1.0.0
Got loud v1.0.0
```

```forth
REQUIRE loud
\ Warning: GREET in loud hides GREET in hello.
GREET  \ HELLO FROM ANOTHER PACKAGE
```

Loading a package runs its code, and that code can do anything that the program can, such as read and write files, run commands and use the network. A package is code you trust, as a library is in any language, so know where a package comes from before you use it, and read what changed before you upgrade it. Fetching a package with `--get` doesn't run any of its code, so you can read it in the `packages` folder before anything loads it.

To upgrade a package, change its tag in the project file and run `--get` again. A name such as `hello` always means a package, never a file, so a file of your own with a name like that loads with `./` in front, as in `REQUIRE ./hello`. [Where REQUIRE looks](Projects.md#where-require-looks) and [Versions](Projects.md#versions) have the exact rules: which project file a program uses, the packages that come with Ian's Forth, such as `turtle` and `net`, and how `--get` chooses one version when packages ask for different ones.

## Packages for scripts

A script that isn't part of a project can still use packages, from your own packages folder, which works like a project of its own. Outside a folder with a project file, `--get` with a package's name, its repository and a version fetches the package into your packages folder, and adds it to the project file that `--get` keeps beside it:

```sh
ians-forth --get markdown https://github.com/someone/markdown-forth v1.2.0
```

It's `~/.local/share/ians-forth/packages` on Linux, `~/Library/Application Support/ians-forth/packages` on macOS, and `%LOCALAPPDATA%\ians-forth\packages` on Windows. A script outside a project, the prompt outside a project, and `-e` find packages there, by the names in that project file, and `REQUIRE` checks them against its `project.lock`. `ians-forth --get` on its own, outside a project, gets them all again.

Your packages folder has one version of each package, which every script on your computer shares. Fetching a new version upgrades the package for all of them, so a script that needs particular versions belongs in a project of its own. A `packages` folder beside a script without a project file isn't looked in.

Inside a project, `--get` with a package's name, its repository and a version adds that `DEPENDS` line to the project file, or changes the one that's there, and fetches it.

## Checking packages

`ians-forth --get --check` checks the `packages` folder against `project.lock`, without git or the network, so a project that commits its packages can be checked on any computer:

```console
$ ians-forth --get --check
Checked hello v1.0.0 from repos/hello
Checked loud v1.0.0 from repos/loud
```

It lists each problem instead, and stops with a status of 1, when a package is missing or its files have changed, when `project.lock` doesn't have a version that a project file asks for, or when `packages` has a folder that `project.lock` doesn't name. It can't tell whether a tag has moved since, which only `--get` can, with the network.

`REQUIRE` checks a package's files too, so a package can't be changed where it is, in `packages`. Here a change to hello stops both, with exception -37 from `REQUIRE`, and `--get` puts the package back as its tag has it:

```console
$ echo '\ A change' >> packages/hello/hello.fth
$ ians-forth -e 'REQUIRE hello'
REQUIRE: The files in packages/hello don't match project.lock: something changed them after --get fetched hello v1.0.0. Run ians-forth --get to put them back.
$ ians-forth --get --check; echo $?
Checked loud v1.0.0 from repos/loud
The files in packages/hello don't match project.lock: something changed them after --get fetched hello v1.0.0. Run ians-forth --get to put them back.
1
$ ians-forth --get
Got hello v1.0.0
Got loud v1.0.0
```

To change a package, change it in its repository instead, tag a new version, and `--get` it. `--get` writes a `.gitattributes` file in `packages` that tells git to leave the line endings of the files there alone, so a project checked out on Windows still matches its `project.lock`.

## Writing a package

A package is a git repository with the package's code at its top, and one package to a repository. The main file has the package's name, as in `markdown.fth`, unless `MAIN` in the package's project file names another, and the program can load any other file in it by its path, as in `REQUIRE markdown/extras.fth`. A package's own files load each other by their paths, as in `REQUIRE extras.fth`, since the name that a program gives the package is the program's to choose. A package's name has only lowercase letters, digits and hyphens, so that it's the same on every computer, including ones whose folders ignore case.

The [package template](https://github.com/IanWold/forth-package-template) is a repository to start one from, with a project file that sets `MAIN`, a package with one word and its help, tests, a README, a license, notes for coding agents and a workflow that tests it, and the [package tutorial](WritePackage.md) starts from it.

A package compiles against the words that Ian's Forth starts with, so nothing a program does before `REQUIRE` changes what the package's code means. While it loads, `FORTH` has only the built-in words, and not the ones the program has defined since. The search order has the package's own word list, where its new words go, then `FORTH`, then the word lists of the packages that it `REQUIRE`s itself. `BASE` is decimal, the stack is empty, and no interface or implementation is open, and all of those go back to how they were afterwards. A package has to leave the stack empty too, so `REQUIRE` stops with exception -22 if it leaves anything there, which usually means a `PACKAGE` without its `END-PACKAGE`, and the message says so: "leaky left 2 items on the stack, but a package has to leave it empty. Check that each PACKAGE has its END-PACKAGE."

A package's words are in a word list of their own already, so all it has to do is keep out of sight the words that only help the others, with `PACKAGE`, `PRIVATE` and `PUBLIC`:

```forth
PACKAGE SHAPES-HELPERS
: SIDES ( -- n )  4 ;
PUBLIC
: .SQUARE ( -- )  ." A square has " SIDES . ." sides" ;
END-PACKAGE
.SQUARE  \ A square has 4 sides
```

New words go into a list of the package's own after `PACKAGE`, and `PUBLIC` sends the words after it to the list they went to before, which is the package's word list when `REQUIRE` loads it. `PRIVATE` switches back again, and `END-PACKAGE` takes the package's own list away, so only `.SQUARE` can use `SIDES`. Errors leave the private words out too: when one throws, the message and the trace go only as far as the public word that the program called, and the message says which package it came from. The package's own tests load its file by its path, not as a package, so they see every word.

If your package keeps something for each task, such as a setting or what's queued for its next call, keep it in a user variable from `+USER`, since each task has its own copy. A word that changes one and then fails would leave the change behind, so `CATCH-RESTORES` has `CATCH` put the variable back as it was when `CATCH` started, whenever the word it runs throws, as it puts back the stack. A weather station's package might queue readings for its next upload, as `HTTP-HEADER` queues headers for the next request, and a reading queued by a word that failed shouldn't go with the upload:

```forth
1 CELLS +USER QUEUED
1 CELLS +USER UPLOADED
8 CELLS +USER READINGS
QUEUED CATCH-RESTORES
: WAITING ( -- u )  QUEUED @ UPLOADED @ - 0 MAX ;
: QUEUE ( n -- )  WAITING 8 = ABORT" The queue is full."  QUEUED @ UPLOADED @ MAX QUEUED !  READINGS WAITING CELLS + !  1 QUEUED +! ;
: UPLOAD ( -- )  WAITING 0 ?DO  READINGS I CELLS + ?  LOOP  QUEUED @ UPLOADED ! ;
: QUEUE-THEN-FAIL ( -- )  25 QUEUE  7 THROW ;
21 QUEUE  ' QUEUE-THEN-FAIL CATCH .  UPLOAD  \ 7 21
```

`QUEUED` counts every reading the task has queued and `UPLOADED` the ones that have gone, so the readings waiting are the difference, and putting `QUEUED` back drops only the ones queued since the `CATCH` started. The count only goes up because the word that failed might have uploaded first. A count that started again at 0 after each upload would then go back to readings that had already gone, and the next upload would send whatever had been queued in their place. This one goes back to no more than `UPLOADED`, which `WAITING` takes as nothing waiting, and `QUEUE` catches it up before it adds a reading:

```forth
: UPLOAD-THEN-FAIL ( -- )  UPLOAD  23 QUEUE  7 THROW ;
22 QUEUE  ' UPLOAD-THEN-FAIL CATCH .  24 QUEUE  UPLOAD  \ 22 7 24
```

Register a variable as the package loads, since a `CATCH` that was already running when it was registered doesn't put it back. A line at the prompt that fails puts it back too, as a `CATCH` around the line would.

A package finds its own files, such as the data it reads, with `PACKAGE-PATH`, which turns a path relative to the package's folder into a full one, as `PROGRAM-PATH` does for a program. In a definition, it leads to the package's folder whenever the definition runs, so the program can call it later:

```forth repos/forecast/forecast.fth
: TODAY ( -- addr u )  S" forecast.txt" PACKAGE-PATH ;
```

```text repos/forecast/forecast.txt
Sunny
```

A package can have a project file of its own, with `DEPENDS` lines for the packages it uses, `MAIN` for its main file, and `IANS-FORTH` for the oldest version of Ian's Forth it works with. `--get` reads it when it fetches the package, and `REQUIRE` stops with exception -277 when a package needs a newer Ian's Forth than the one running it, with a message such as "forecast needs Ian's Forth 0.13.0 or newer, and this is 0.12.0." `ians-forth --version` says which one is running. Its `EMBED` lines name the files that a program built with the package carries for it, relative to the package's folder:

```forth repos/forecast/project.fth
EMBED forecast.txt
```

```console
$ cd repos/forecast
$ git init -q
$ git add .
$ git commit -q -m "Forecast the weather"
$ git tag v1.0.0
$ cd ../..
$ ians-forth --get forecast repos/forecast v1.0.0
Got forecast v1.0.0
Got hello v1.0.0
Got loud v1.0.0
```

```forth
REQUIRE forecast
TODAY SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Sunny
```

A package can call the functions of a C library, such as SQLite's, with `C-LIBRARY` and `C-FUNCTION`, and carry a copy of the library for the platforms that don't have it. The [Calling C guide](CallingC.md) explains how, and says what a package that binds a library should do.

## Testing a package on every system

A package that works on your computer can still fail on another system, where paths, line endings or a C library differ. The [package template](https://github.com/IanWold/forth-package-template) comes with a GitHub Actions workflow that runs the package's tests on Linux, macOS and Windows for every push and pull request, and once a week, so a new release of Ian's Forth that breaks the package shows up even when nothing in the package has changed. It installs Ian's Forth with the Action in Ian's Forth's own repository, which any workflow can use:

```yaml
jobs:
  test:
    runs-on: ${{ matrix.os }}
    strategy:
      matrix:
        os: [ ubuntu-latest, macos-latest, windows-latest ]
    defaults:
      run:
        shell: bash
    steps:
    - uses: actions/checkout@v7
    - uses: IanWold/Forth@0.12.0
      with:
        version: latest
    - run: ians-forth --test tests/*.fth
```

`version` names the release of Ian's Forth to install, such as `0.12.0`, or `latest` for the newest one, which is what the Action installs without it. The `@0.12.0` after `IanWold/Forth` is the version of the Action itself, which comes with each release, so a workflow keeps installing Ian's Forth the same way until you change it. The Action runs the install script that a person would, `install.sh` on Linux and macOS and `install.ps1` on Windows, so it checks what it downloads against the release's SHA256SUMS file, and then it puts `ians-forth` on the PATH for the steps after it. Releases up to 0.11.0 have no SHA256SUMS, so the Action installs those with their own install scripts, without the check, and warns that it did.

On Windows, a workflow runs its commands in PowerShell, which passes `tests/*.fth` along as it is rather than finding the files it names, so the template's workflow runs its commands in bash on every system, as `shell: bash` says.

## Building a program that uses packages

In a folder with a project file, `ians-forth --build` with nothing after it makes the program that `MAIN` names into a command called `OUTPUT`, or named after the main file without `OUTPUT`, with `.exe` on the end on Windows. It checks every package first, as `--get --check` does, and stops if one doesn't match `project.lock`. Like any built program, it carries every `.fth` file in the main file's folder, and the project's packages too, so it runs on a computer that doesn't have them. Each `EMBED` line in the project file names more files for it to carry, such as `EMBED templates/*.html`, as `--embed` does on the command line, and the program reads them with `PROGRAM-PATH`, as the [scripting guide](Scripting.md) explains. It carries the files that each package's own `EMBED` lines name as well, which the package reads with `PACKAGE-PATH`. A built program only looks for packages among the ones it carries, and a program built from a script outside a project carries the packages in your own packages folder.

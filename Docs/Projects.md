A project is a folder with a project file, `project.fth`, which says which packages a program uses, which program `--build` makes from it, and which version of Ian's Forth it needs. This page has the exact rules: what a project file can say, what `project.lock` records, where `REQUIRE` looks for a package, how `--get` chooses versions, which commands check the version of Ian's Forth, what a package compiles against, and what a built program carries. The [packages guide](Packages.md) shows them at work, and the [package tutorial](WritePackage.md) writes a package and uses it.

## The project file

A project file is Forth, but Ian's Forth reads it with only the project words and the comment words, `\` and `(`, in the search order, so it can't run any other code. Anything else in it, a number included, throws -13 with the message "Only project words can be used here.", and the program that needed the file stops.

```forth garden/project.fth
\ Waters the garden when the soil is dry
MAIN garden.fth
OUTPUT garden
EMBED pages/*.html
IANS-FORTH 0.12.0
DEPENDS markdown https://github.com/someone/markdown-forth v1.2.0
```

`DEPENDS` names a package that the program uses, the git repository it comes from, and the tag of the version to use, and a project file has one for each package. `MAIN` names the file that starts the program, relative to the project file, and `OUTPUT` names the command that `--build` makes from it, which is otherwise named after `MAIN`'s file without `.fth`. `EMBED` names data files for `--build` to put inside the command, with a pattern like `GLOB`'s, relative to `MAIN`'s folder, and a project file can have as many as it needs. `IANS-FORTH` names the oldest version of Ian's Forth that the program works with. [The version of Ian's Forth](#the-version-of-ians-forth) says which commands check it.

`MAIN`, `OUTPUT` and `IANS-FORTH` can each appear only once in a project file. `DEPENDS` can appear once for each package, and `EMBED` as often as you need. A line that breaks one of these rules throws -24. So does a word that's missing an argument, or one whose argument isn't allowed, such as a tag that isn't a version. The message gives the line and column of the argument at fault, or of the word itself for a missing argument or a second line.

Each word's help has the details, and `ians-forth --words 'project files'` lists them. They're in the `PROJECT` word list, which with the comment words is all that the search order has while the file is read, and `ALSO PROJECT` adds it to the search order at the prompt. The project's folder is the one that holds `project.fth`, and its `packages` folder and `project.lock` go beside it.

## Checking a project file

`ians-forth --check project.fth` reads a project file by the same rules, without running anything or fetching any package. `--get`, `--build` and `REQUIRE` stop at the first mistake in a project file, but `--check` reports every one, each at its place:

```forth checked/project.fth
\ Records the readings from a weather station
MAIN station.fth
IANS-FORTH 0.12
DEPENDS charts https://github.com/someone/charts-forth v1.0.0
```

```console
$ cd checked
$ ians-forth --check project.fth; echo "Exit status $?"
project.fth:2:6: warning: MAIN: File not found: station.fth [missing-input]
project.fth:3:12: error: IANS-FORTH: 0.12 isn't a version such as 0.9.0. [-24]
project.fth:4:9: warning: DEPENDS: project.fth asks for charts v1.0.0 from https://github.com/someone/charts-forth, but project.lock doesn't have it, so run ians-forth --get. [lockfile]
Exit status 1
$ cd ..
```

The version is the only error here. The warnings are about what the project file names rather than about the file itself. A `missing-input` warning means that a file `MAIN` names isn't there, that a pattern `EMBED` names matches no files, or that a folder `DEPENDS` gets a package from doesn't exist. A `lockfile` warning means that `project.lock` or the `packages` folder doesn't match a `DEPENDS` line, and it says what to run. In a fresh copy of a project whose `packages` folder wasn't committed, each `DEPENDS` line gets one that says to run `ians-forth --get`. Warnings leave the exit status at 0, so only a mistake in the file itself stops a CI job.

`--check *.fth` in a project's folder checks the project file along with the program. An editor gets the same from the language server as you type, with completion and help for each of the project words.

## project.lock

`--get` writes `project.lock` beside the project file, with a comment on its first line and then a line for each package that the program uses, its packages' packages included. Each line has the package's name, its repository, its tag, the commit that the tag gave, and a SHA-256 hash of the package's files:

```text
\ ians-forth --get wrote this file. REQUIRE, --build and --get --check compare each package's files with it.
markdown https://github.com/someone/markdown-forth v1.2.0 3f0c5a1e9b2d47c6a8e1f3b5d7c9e2a4b6d8f0a1 9d4e1c7b2a5f8e3d6c9b2a5e8f1d4c7b0a3e6f9d2c5b8a1e4f7d0c3b6a9e2f5d
```

The hash is the SHA-256 of what `sha256sum` prints for every file in the package's folder, one line for each file in order of their paths, with each path relative to the package's folder and `/` between folders. `--get` removes the package's `.git` folder before it hashes, so the hash covers exactly the files that the program loads.

The first time `REQUIRE` loads a package in a run, it checks the package's files against the hash, and stops if they don't match. `--build` checks every package before it builds, and `--get --check` checks them all without loading any, so commit `project.lock` and the `packages` folder along with the program.

## Where REQUIRE looks

A name with only lowercase letters, digits and hyphens, such as `hello`, is always a package, and never a file. `REQUIRE` looks it up in the program's project file, whose `DEPENDS` line says which repository it is, and loads it from that repository's folder in `packages`. A program can only `REQUIRE` the packages that its own project file names, and a package only the ones that its own project file names, so nothing works by accident because another package happened to bring it in. Each project file's names are its own, so two packages can each call a different repository `json`, and each gets the one it asked for.

The program's project file is the one in the folder that holds its main file, or in the nearest folder above it, so a test in a folder of its own still finds the program's packages. The main file is the first file on the command line, and at the prompt, or with only `-e`, Ian's Forth looks from the current folder instead.

`REQUIRE hello` loads the package's main file, which `MAIN` in the package's own project file names, or `hello.fth` without it. A path that starts with the name of a package the project uses, as in `hello/shout.fth`, is a file in that package. Any other path is a file, beside the file that's loading it or in the current folder, so a file whose name looks like a package's needs `./` in front, as in `REQUIRE ./hello`. `INCLUDE` only ever loads files, as the standard has it, so `INCLUDE hello` loads a file named `hello`, never the package.

The first time `REQUIRE` loads a package, it checks the package's files against the hash in `project.lock`. It stops if they've changed, if the package isn't in `packages`, or if `project.lock` doesn't have the version that the project file asks for, and the message says what to do, which is usually to run `ians-forth --get`.

A few packages come with Ian's Forth, such as `turtle` for turtle graphics, `net` for HTTP, `serial` for serial ports and `iotest` for testing streams. They need no `DEPENDS` line, no `--get` and no entry in `project.lock`, since they're part of `ians-forth` and have its version, so `REQUIRE turtle` works in any program, script or prompt. A project whose project file names a package of the same name gets its own instead. HELP and `--help` know their words before they're loaded, and a program that uses one too early is told which package to `REQUIRE`. The `net` package puts its words in the `NET` word list, beside the built-in socket words, rather than in a word list of its own, so `ALSO NET` follows `REQUIRE net`, as the [Networking guide](Networking.md) shows.

Outside a project, your own packages folder stands in for one, with a project file, a `project.lock` and a `packages` folder of its own. Those are in `~/.local/share/ians-forth` on Linux, or `$XDG_DATA_HOME/ians-forth` when that's set, in `~/Library/Application Support/ians-forth` on macOS, and in `%LOCALAPPDATA%\ians-forth` on Windows. A script outside a project, the prompt outside a project, and `-e` find packages there, as [Packages for scripts](Packages.md#packages-for-scripts) shows.

## Getting packages

`ians-forth --get` reads the project file in the current folder, or in the nearest folder above it, or your own packages folder's outside a project. It fetches each package that the file names, and then the packages that those packages' own project files name, choosing one version of each as [Versions](#versions) says. It needs git on the PATH, and stops with a message that says where to get it otherwise.

Each package goes in a folder of `packages` named for its repository: the host and the path of a URL, without `.git` on the end, as in `packages/github.com/someone/markdown-forth`, and the folder's own name for a repository on your computer, as in `packages/hello`. `--get` deletes the folders of packages that no project file names any more, writes a `.gitattributes` file in `packages` so that git leaves the line endings of the files there alone, and writes `project.lock`. It prints `Got`, the name and the tag for each package it fetched, and `Removed` and the name for each one it took out.

`--get NAME URL TAG` does the same with one more package, and then adds its `DEPENDS` line to the project file, or changes the one that's there for that name. It stops before fetching anything if the name isn't a package's name or the tag isn't a version such as `v1.2.0`. Outside a project, it adds the line to your own packages folder's project file.

`--get` stops, and changes nothing, when it can't fetch a package, when a tag gives a different commit or different files from the ones `project.lock` has for it, when two packages need versions that can't both work, when two repositories would go in the same folder, or when the project or one of its packages needs a newer Ian's Forth than the one running.

`ians-forth --get --check` checks the `packages` folder against `project.lock`, without git or the network, and prints `Checked`, the name, the tag and the repository for each package that matches. It lists each problem instead, and stops with exit status 1, when a package is missing or its files have changed, when `project.lock` doesn't have a version that a project file asks for, when `packages` has a folder that `project.lock` doesn't name, or when the project or one of its packages needs a newer Ian's Forth. It can't tell whether a tag has moved since, which only `--get` can, with the network.

## Versions

A package's versions are the tags in its repository, and each is a semantic version such as `v1.2.0`: the last number goes up for fixes, the middle one for new words, and the first one for changes that could break the programs that use the package. Before 1.0, a package is still settling, and as semantic versioning has it, the middle number goes up for changes that could break programs, as in `v0.3.0`.

A program has one copy of each repository. When packages ask for different versions of another package, `--get` uses the newest version that any of them asks for, which keeps working for the ones that asked for older ones as long as the first number is the same, or the first two before 1.0. When they ask for versions that differ there, `--get` stops with a message naming both, because no one version can work for them.

To upgrade a package, change its tag in the project file and run `--get` again. When a project file stops naming a package, `--get` takes it out of the `packages` folder.

A tag can be moved to another commit after it's been published. When a tag gives anything different from what `project.lock` says it gave, `--get` stops and says so, rather than quietly fetching code that nobody has looked at. If you trust the change, delete the package's line from `project.lock` and run `--get` again.

The repository can be an `https://` or `ssh://` URL, an ssh address such as `git@github.com:someone/markdown-forth`, or a folder on your computer, relative to the project file. A folder has to be the top of a repository, since git fetches a whole repository, so a package kept inside a bigger repository needs one of its own, and `--get` says so when it's given a folder inside one. A package from a folder on your computer goes in a folder of `packages` with the same name as its own, as in `packages/hello`, and `--get` stops if two repositories would go in the same folder. `--get` fetches only the tag, with git, leaves out submodules, and never runs the package's code. It reads each package's project file with only the project words available, so that can't run any code either.

Only a package that came from a folder on your computer can name the packages it uses by folders on your computer, and a repository whose name starts with `-` is refused, so that git can't take it for an option.

## The version of Ian's Forth

`IANS-FORTH` in a project file names the oldest version of Ian's Forth that the program works with, and in a package's project file, the oldest that the package works with. `ians-forth --version` prints the version that's running. A build without a version, such as one from `dotnet build`, counts as newer than every release, so no `IANS-FORTH` line stops it.

`--get`, `--get --check` and `--build` work on a whole project, so they check what the project and each of its packages needs. `--get` stops before it fetches anything when the project needs a newer Ian's Forth. When a package does, `--get` stops before it changes `packages` or `project.lock`, since it only learns what a package needs once it has fetched it. `--get --check` lists either one as a problem. `--build` stops before it writes the program, so a program that's already there stays as it was. The message names the version needed, the version running, and the project file or the package:

```text
text v1.0.0 needs Ian's Forth 0.14.0 or newer, and this is 0.13.0.
```

`REQUIRE` checks a package's `IANS-FORTH` before it runs any of the package's code, and throws -277 when the package needs a newer version. `--check` reports that at the program's own `REQUIRE`, even when the package is one that another package loads. It reports the project's own `IANS-FORTH` at its line in `project.fth`, even after a mistake earlier in the file. Either way, it goes on to report everything else it finds.

Running a file, as `ians-forth main.fth` does, doesn't check the project's own `IANS-FORTH`, even when the file is the one that `MAIN` names. Nor do `-e`, `--test` or the prompt. Only the packages that a program loads are checked, as `REQUIRE` loads them.

## A package's files

A package is a git repository with its code at the top, and one package to a repository. Its name has only lowercase letters, digits and hyphens, and doesn't start with a hyphen, so it's the same on every computer, including ones whose folders ignore case. The name that a program gives it in `DEPENDS` is the program's own, so a package's files load each other by their paths, as in `REQUIRE extras.fth`, rather than by its name.

The main file is the package's name followed by `.fth`, or the file that `MAIN` names in the package's own project file. That project file can have `DEPENDS` lines for the packages that the package uses, `IANS-FORTH` for the oldest version of Ian's Forth it works with, and `EMBED` lines for the data files that a program built with the package carries for it, relative to the package's folder. The package reads those files with `PACKAGE-PATH`. A package's tests load its files by their paths, not as a package, so they see every word.

## What a package compiles against

A package compiles against the words that Ian's Forth starts with, so nothing that a program does before `REQUIRE` changes what the package's code means. While it loads, `FORTH` has only the built-in words, and not the ones that the program has defined since, even when other tasks define words while it loads. The search order has the package's own word list, where its new words go, then `FORTH`, then the word lists of the packages that it `REQUIRE`s itself. `BASE` is decimal and `PRECISION` is 15. The package has data, floating-point, big-integer and return stacks of its own. They start empty. It isn't inside any loop, even when the program loads it from one. It starts out interpreting. No interface, implementation or C library is open.

The package can change all of those for itself. They go back to how they were afterwards, even when the package fails. A `HEX` in the package doesn't change the program's `BASE`. An `IMMEDIATE` just after `REQUIRE` applies to the program's own last word. The program's return stack and loops are out of the package's reach. An `R@` at the start of a package throws -6 rather than reading what the program set aside. A definition that loads a package inside a `DO` loop still has its return stack, its loop index and its locals afterwards. None of this applies to a file that isn't part of a package. It runs with the program's stacks and settings, as it would with `INCLUDE`.

A package has to leave its stacks empty, including its return stack. It has to finish each definition that it starts. `REQUIRE` throws -22 if it doesn't, before the program gets anything back. Something left on the data stack usually means a `PACKAGE` without its `END-PACKAGE`.

A package that loads changes the program in a few lasting ways. `REQUIRE` puts the package's word list in the search order just after `FORTH`, so the program's own words come first. It warns about each of the package's words that has the same name as a word in another word list in the order, since one of them hides the other. What the package made stays made. That's its words, the data space and memory that it took, its `+USER` variables, its `EXCEPTION` codes, its interfaces and its C libraries. Settings other than `BASE` and `PRECISION` stay as the package left them. A package that stores 0 in `WARNINGS` turns warnings off for the program too.

Each task has its own search order, so a task that was already running when another task loaded the package needs a `REQUIRE` of its own. That adds the word list without loading the package again. A task that asks for a package, or for any file in it, while another task is loading the package waits until that load ends. It doesn't see the package's words before then. If that load fails, a task that asked for the same file gets the same exception. A task that asked for a different file loads that file itself. Sometimes the other task's load is waiting on the asking task in turn, as when two tasks each load one of two packages that need each other. Waiting then would never end. The task goes ahead instead, as a single task would. Its file loads as part of the other task's load. If that load fails, the file's words go with it.

A package that throws an exception as it loads, or fails one of those checks, isn't loaded. `REQUIRE` throws the exception, and none of the package's words join the search order of any task. The next `REQUIRE` of the package starts over. It runs the package's files again, and its words go in a new word list. The packages that the failed one required, and that loaded without an error, stay loaded and don't run again.

Only the package's words are held back. Anything else its code did before the exception stays done, such as writing a file or starting a task. A file that isn't part of a package keeps its words as well, so the ones it defined before the exception stay defined. `REQUIRE` still runs that file again the next time it's asked for, since it never finished.

The words between `PACKAGE` and `PUBLIC`, or after `PRIVATE`, are seen only by the package's own words. When one of them throws, the message and the trace go only as far as the public word that the program called, and the message says which package it came from. [Writing a package](Packages.md#writing-a-package) shows them.

## Help for a package's words

`\G` after a definition makes the rest of its line part of the definition's help, which `HELP` shows as it shows a built-in word's, with the stack comment from the definition:

```forth
: SHOUT ( n -- )  . ." !" ;
\G Prints n and an exclamation mark.
HELP SHOUT
\ SHOUT ( n -- )
\ Prints n and an exclamation mark.
\ Its stack comment agrees with its code.
```

Write it as Ian's Forth's own help is written, with one sentence to a line, examples indented four spaces, and a line that starts with `See also:` for related words. In a project, `--help` and `--words` know the words of the project's packages before anything loads them, and say which package to `REQUIRE`. In a package's own folder, with `MAIN` in its project file, `ians-forth --words NAME --markdown` writes a page of its words laid out like the word reference, as [The rest of the template](WritePackage.md#the-rest-of-the-template) shows.

## What a built program carries

`ians-forth --build` makes a copy of the `ians-forth` that runs it with the program's files attached to the end, so the command runs where that `ians-forth` would, and has the same version and the same packages that come with it. It carries:

- the main file, and every `.fth` file in its folder and the folders inside it, apart from names that start with a dot and folders that are links;
- the files in the `lib` folder for the platform it's built on, such as `lib/linux-x64`, in any of those folders, which are where a binding's C libraries go;
- the project file, and every package in `project.lock`, with its `.fth` files and its libraries in the same way;
- the files that `EMBED` in the project file and `--embed` on the command line name, and the ones that each package's own `EMBED` lines name.

`INCLUDE`, `REQUIRE` and the other words that read files find the carried ones through `PROGRAM-PATH` and `PACKAGE-PATH`, and a built program only looks for packages among the ones it carries. A program built from a script outside a project carries the packages in your own packages folder. A library that the program carries is written to Ian's Forth's folder in the cache folder, which `CACHE-DIR` gives, the first time the program loads it, since the system can only load a library from a file. [Building a program to share](Scripting.md#building-a-program-to-share) builds one, and [Platforms](Platforms.md#built-programs) says what each system needs of it.

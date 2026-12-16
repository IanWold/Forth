A package is a folder of Forth that someone else wrote, which a program loads by its name, as in `REQUIRE sqlite`. Packages come straight from git repositories, and there's no registry: a program's project file names each package it uses, where its repository is, and which version to use. The [package tutorial](WritePackage.md) writes one and uses it from start to finish, and this guide covers the details.

## Using packages

A program that uses packages lives in a folder with a project file, called `project.fth`. It's Forth, so it can have comments, but it can only use the project words: `DEPENDS`, `MAIN`, `OUTPUT` and `IANS-FORTH`.

```forth project.fth
\ A server that keeps its data in SQLite
MAIN server.fth
OUTPUT server
IANS-FORTH 0.9.0
DEPENDS sqlite https://github.com/someone/sqlite-forth v1.2.0
```

Each `DEPENDS` line names a package, the git repository it comes from, and the tag of the version to use. `ians-forth --get` reads the project file and fetches each package into a folder called `packages`, beside `project.fth`. Packages can use other packages, and `--get` fetches those too.

`--get` also writes `project.lock`, which records the commit that each tag gave and a SHA-256 hash of the package's files. Commit the `packages` folder and `project.lock` along with the program. Then the program still runs, and builds, if a package's repository changes or disappears, and the code that people read is the code that runs.

A program loads a package with `REQUIRE` and its name. Most packages keep their words in a word list named after the package, so use `ALSO` to find them:

```forth packages/hello/hello.fth
VOCABULARY HELLO  ALSO HELLO DEFINITIONS
: GREET ( -- )  ." Hello from a package" ;
PREVIOUS DEFINITIONS
```

```forth packages/hello/shout.fth
REQUIRE hello
ALSO HELLO
: SHOUT ( -- )  GREET ." !" ;
```

```forth
REQUIRE hello
ALSO HELLO GREET PREVIOUS  \ Hello from a package
```

`REQUIRE hello` loads `hello/hello.fth`, and a name with a slash loads another file in the package:

```forth
REQUIRE hello/shout.fth
SHOUT  \ Hello from a package!
```

`REQUIRE` loads each file only once, however many files ask for it, so packages can `REQUIRE` the packages they use without loading them twice.

## Where REQUIRE looks

`REQUIRE` and the other words that load files look in the same places as always first: beside the file that's loading it, then the current folder. Only when the file isn't there do they look for a package, so a file beside the program hides a package with the same name.

Then they look in the program's `packages` folder. That's the one beside the program's project file, which can be in the folder that holds the program's main file or any folder above it, so a test in a folder of its own still finds the program's packages. Without a project file, it's the `packages` folder beside the main file. The main file is the first file on the command line, and at the prompt, or with only `-e`, Ian's Forth looks from the current folder instead.

Last, they look in your own packages folder, which holds the packages for scripts that aren't in a project. It's `~/.local/share/ians-forth/packages` on Linux, `~/Library/Application Support/ians-forth/packages` on macOS, and `%LOCALAPPDATA%\ians-forth\packages` on Windows.

## Packages for scripts

A script that isn't part of a project can still use packages. Outside a folder with a project file, `--get` with a package's name, its repository and a version fetches the package into your own packages folder:

```sh
ians-forth --get sqlite https://github.com/someone/sqlite-forth v1.2.0
```

Your packages folder has one version of each package, which every script on your computer shares. Fetching a new version upgrades the package for all of them, so a script that needs particular versions belongs in a project of its own.

Inside a project, `--get` with a package's name, its repository and a version adds that `DEPENDS` line to the project file, or changes the one that's there, and fetches it.

## Versions

A package's versions are the tags in its repository, and each is a semantic version such as `v1.2.0`: the last number goes up for fixes, the middle one for new words, and the first one for changes that could break the programs that use the package.

A program has one copy of each package. When packages ask for different versions of another package, `--get` uses the newest version that any of them asks for, which keeps working for the ones that asked for older ones as long as the first number is the same. When they ask for versions with different first numbers, `--get` stops with a message naming both, because no one version can work for them.

To upgrade a package, change its tag in the project file and run `--get` again. When a project file stops naming a package, `--get` takes it out of the `packages` folder.

A tag can be moved to another commit after it's been published. When a tag gives anything different from what `project.lock` says it gave, `--get` stops and says so, rather than quietly fetching code that nobody has looked at. If you trust the change, delete the package's line from `project.lock` and run `--get` again.

The repository can be an `https://` or `ssh://` URL, an ssh address such as `git@github.com:someone/sqlite-forth`, or a folder on your computer, relative to the project file. `--get` fetches only the tag, with git, leaves out submodules, and never runs the package's code. It reads each package's project file with only the project words available, so that can't run any code either.

## Writing a package

A package is a git repository with the package's code at its top, and one package to a repository. The main file has the package's name, as in `sqlite.fth`, and the program can load any other file in it by its path, as in `REQUIRE sqlite/extras.fth`. A package's name has only lowercase letters, digits and hyphens, so that it's the same on every computer, including ones whose folders ignore case.

`REQUIRE` loads a package with only `FORTH` in the search order, with new words going into `FORTH`, and in decimal, and puts all three back the way they were afterwards. So a program's own word lists, an `ALSO JSON`, or a `HEX` before the `REQUIRE` don't change what the package's code means. Words that a program defines in `FORTH` itself before the `REQUIRE` can still get in the way, so programs should load their packages first.

A package should keep its words in a word list named after the package, so they can't clash with anyone else's, and keep the words that only help the others out of sight with `PACKAGE`, `PRIVATE` and `PUBLIC`:

```forth
VOCABULARY SHAPES  ALSO SHAPES DEFINITIONS
PACKAGE SHAPES-HELPERS
: SIDES ( -- n )  4 ;
PUBLIC
: .SQUARE ( -- )  ." A square has " SIDES . ." sides" ;
END-PACKAGE
PREVIOUS DEFINITIONS
ALSO SHAPES .SQUARE PREVIOUS  \ A square has 4 sides
```

New words go into a list of the package's own after `PACKAGE`, and `PUBLIC` sends the words after it to the list they went to before, `SHAPES` here. `PRIVATE` switches back again, and `END-PACKAGE` takes the package's own list away, so only `.SQUARE` can use `SIDES`.

A package can call the functions of a C library, such as SQLite's, with `C-LIBRARY` and `C-FUNCTION`, and carry a copy of the library for the platforms that don't have it. The [Calling C guide](CallingC.md) explains how, and says what a package that binds a library should do.

A package can have a project file of its own, with `DEPENDS` lines for the packages it uses, and `IANS-FORTH` for the oldest version of Ian's Forth it works with. `--get` reads it when it fetches the package, and `REQUIRE` stops with exception -277 when a package needs a newer Ian's Forth than the one running it. `ians-forth --version` says which one that is.

## Building a program that uses packages

In a folder with a project file, `ians-forth --build` with nothing after it makes the program that `MAIN` names into a command called `OUTPUT`, or named after the main file without `OUTPUT`. Like any built program, it carries every `.fth` file in the main file's folder, and its `packages` folder too, so it runs on a computer that doesn't have them. Each `EMBED` line in the project file names more files for it to carry, such as `EMBED templates/*.html`, as `--embed` does on the command line, and the program reads them with `PROGRAM-PATH`, as the [scripting guide](Scripting.md) explains. A built program only looks for packages among the ones it carries, so packages from your own packages folder have to be fetched into the project first.

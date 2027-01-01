In this tutorial, we'll write a package, which is a folder of Forth that other programs load by its name. Ours is `roman`, a small package that prints numbers as Roman numerals: we'll start it from the package template, publish it on GitHub, and then use it from another program. It assumes you've read the [tutorial](Tutorial.md), have [git](https://git-scm.com) installed, and have a GitHub account. The [packages guide](Packages.md) explains everything here in more detail.

## Starting from the template

The [package template](https://github.com/IanWold/forth-package-template) is a repository with everything a package needs at the start: a project file, a package with one word and its help, tests, a README, a license, notes for coding agents, and a workflow that tests the package on Linux, macOS and Windows whenever you push. On its page on GitHub, choose **Use this template**, then **Create a new repository**, and call the new repository `roman-forth`. GitHub copies the template's files into it, so you can clone it into a folder called `roman` and run its tests straight away:

```console
$ git clone -q https://github.com/you/roman-forth roman
$ cd roman
$ ians-forth --test tests/*.fth
5 tests passed.
```

Put your own GitHub name in place of `you`, here and below. The template's package is called `wind`, and its one word, `BEAUFORT`, gives the force on the Beaufort scale of a wind speed. We'll turn it into `roman`, one file at a time.

## The package

A package's code is in its main file, which is `wind.fth` in the template. Delete it, along with its tests, since they're for `BEAUFORT`:

```console
$ git rm -q wind.fth tests/wind-test.fth
```

Then save this as `roman.fth` in its place:

```forth roman/roman.fth
\ Roman numerals: numbers printed as the Romans wrote them.
\ Exports: .ROMAN

PACKAGE ROMAN-HELPERS

CREATE AMOUNTS  1000 , 900 , 500 , 400 , 100 , 90 , 50 , 40 , 10 , 9 , 5 , 4 , 1 ,

: AMOUNT ( i -- n )  CELLS AMOUNTS + @ ;
: NUMERAL ( i -- addr u )  2* S" M CMD CDC XCL XLX IXV IVI " DROP + 2 -TRAILING ;

PUBLIC

: .ROMAN ( n -- )
    13 0 DO
        BEGIN  DUP I AMOUNT >=  WHILE
            I NUMERAL TYPE  I AMOUNT -
        REPEAT
    LOOP
    DROP ;
\G Prints n in Roman numerals, with no space after it.
\G It prints nothing for zero or a negative number.

END-PACKAGE
```

The first two lines say what the package is and which words it exports, for anyone reading the file, as the packages that come with Ian's Forth do. `.ROMAN` works through the amounts from the biggest down, printing each one's numeral for as long as the number is at least that big, and taking it off each time. The `\G` lines after it are its help, which `HELP .ROMAN` shows as it does a built-in word's, so a program that uses the package can find out what `.ROMAN` does without reading its code. Every public word of a package should have some.

When a program loads the package with `REQUIRE`, its words go in a word list called `roman`, so they can't clash with words of the same name in another package without a warning. `PACKAGE` keeps some of them out of the way of the program too: `AMOUNTS`, `AMOUNT` and `NUMERAL` are only there to help `.ROMAN`, so they go in a word list of their own. `PUBLIC` sends the words after it back to the package's word list, and `END-PACKAGE` takes the helpers' word list away again, so only `.ROMAN` can still use them.

Try it out by loading the file directly with `INCLUDE`, which loads it as an ordinary file, so `.ROMAN` goes in with your own words:

```forth
INCLUDE roman/roman.fth
1994 .ROMAN  \ MCMXCIV
HELP .ROMAN
\ .ROMAN ( n -- )
\ Prints n in Roman numerals, with no space after it.
\ It prints nothing for zero or a negative number.
\ Its stack comment agrees with its code.
[DEFINED] NUMERAL .  \ 0
```

## The project file

A package's project file, called `project.fth`, says which file is the package's main one, which version of Ian's Forth it needs, and which other packages it uses, if any. The template's names `wind.fth`, so change it to name `roman.fth`, along with the description on its first line:

```forth roman/project.fth
\ roman prints numbers as Roman numerals
MAIN roman.fth
IANS-FORTH 0.12.0
```

`MAIN` names the file that `REQUIRE` loads. A program chooses the name it gives a package, and without `MAIN`, `REQUIRE` would look for a file with that name, so a program that called this package `numerals` couldn't load it. `IANS-FORTH` names the oldest version of Ian's Forth that the package works with. If someone with an older one loads it, `REQUIRE` stops with a message saying which version they need.

## Testing it

The tests go in the `tests` folder, and `ians-forth --test` runs them. `.ROMAN` prints its numeral rather than leaving it on the stack, so its tests use `PRINTS?`, which runs a word and leaves true if it printed exactly the string you give it. Save this as `tests/roman-test.fth`:

```forth roman/tests/roman-test.fth
REQUIRE ../roman.fth

TESTING .ROMAN
T{ 1994 S" MCMXCIV" ' .ROMAN PRINTS? -> TRUE }T
T{ 2026 S" MMXXVI" ' .ROMAN PRINTS? -> TRUE }T
T{ 4 S" IV" ' .ROMAN PRINTS? -> TRUE }T
T{ 0 S" " ' .ROMAN PRINTS? -> TRUE }T
```

The tests load the package by its path, as `../roman.fth`, rather than as `REQUIRE roman`, since the name that a program gives the package is the program's to choose. Run them, and check the package too:

```console
$ ians-forth --test tests/*.fth
4 tests passed.
$ ians-forth --check tests/*.fth
$ ians-forth --format --check
```

`--check` reads the tests and the files that they load, and reports words it doesn't know and definitions that disagree with their stack comments, without running anything. `--format --check` reports any file that isn't laid out by Ian's Forth's conventions. Neither has anything to say, so the package is ready to publish. These are the commands that the template's workflow runs, too.

## The rest of the template

The template's other files are about `wind` as well. Rewrite `README.md` for `roman`, with what it does, the `DEPENDS` line that a program needs to use it, an example, and how to test it, and delete its section about starting from the template. Change the first paragraph of `AGENTS.md`, which tells a coding agent what the package is, and put your name in `LICENSE`, or choose another license. The workflow, in `.github/workflows/test.yml`, runs whatever tests are in `tests`, so it can stay as it is.

Someone deciding whether to use the package reads its repository before they load it, so it's worth a page there with its words and their help. In the package's folder, `--words` finds the package by the name of the file that `MAIN` names, and `--markdown` writes the words as a page laid out like the reference for Ian's Forth's own words:

```console
$ ians-forth --words roman --markdown > REFERENCE.md
$ cat REFERENCE.md
# roman

These are the words in the roman package for Ian's Forth, with the help that `ians-forth --help` prints for each one.

A program whose project.fth depends on the package types `require roman` before using them.

## `.ROMAN ( n -- )`

From the roman package, so `require roman` first.

Prints n in Roman numerals, with no space after it.
It prints nothing for zero or a negative number.
```

Link to it from the README, and write it again whenever a word's help changes.

## Publishing it

A version of a package is a tag in its git repository. Tags are versions such as `v1.0.0`: change the last number for a fix, the middle one when you add words, and the first one when you change words in a way that could break the programs that use them. Commit the package, tag the first version, and push them both to GitHub:

```console
$ git add -A
$ git commit -q -m "Print numbers as Roman numerals"
$ git tag v1.0.0
$ git push -q origin main --tags
```

Pushing runs the template's workflow, which installs the latest release of Ian's Forth on Linux, macOS and Windows and runs the checks and the tests on each, and the repository's Actions tab on GitHub shows how they went. It runs again for every push and pull request, and once a week, so you'll hear about a release of Ian's Forth that breaks the package even when you haven't changed anything. The [packages guide](Packages.md#testing-a-package-on-every-system) says more about it.

That's all publishing takes, and `roman` is out in the world! There's no registry, by design: anyone who knows the repository's URL can use the package.

## Using it from another program

Programs that use packages live in a folder with a project file of their own. Make a folder called `years`, beside `roman`, and save this in it as `project.fth`:

```forth years/project.fth
MAIN years.fth
DEPENDS roman https://github.com/you/roman-forth v1.0.0
```

`MAIN` names the program's main file, which `ians-forth --build` makes into a command. `DEPENDS` takes the package's name, where its repository is, and the version to use. The repository can also be a folder on your computer, as in `DEPENDS roman ../roman v1.0.0`, which is a handy way to try a package before you push it.

`--get` fetches the packages that the project file names:

```console
$ cd ../years
$ ians-forth --get
Got roman v1.0.0
```

It puts each package in a folder called `packages`, beside `project.fth`, in a folder named for where the package came from, which is `packages/github.com/you/roman-forth` here. It writes down the exact version it got, and a hash of its files, in `project.lock`. Commit both of them with the program, so the program still runs if the package's repository changes or goes away.

Now save the program as `years.fth`:

```forth years/years.fth
REQUIRE roman

: .YEAR ( n -- )  DUP . ." is " .ROMAN CR ;

2026 .YEAR
```

`REQUIRE roman` looks for `roman` among the `DEPENDS` lines in `project.fth`, finds the package in the `packages` folder, checks its files against `project.lock`, loads the file that its `MAIN` names, and puts its word list in the search order, so `.ROMAN` is there for `.YEAR` to use:

```console
$ ians-forth years.fth
2026 is MMXXVI
```

## A new version

Medieval scholars wrote zero as N, for *nulla*, which `.ROMAN` can't do yet. A change goes in the package's own folder rather than in `years/packages`, since `REQUIRE` would stop at files that don't match `project.lock`. Change `.ROMAN` in `roman/roman.fth` so the whole file reads like this:

```forth roman/roman.fth
\ Roman numerals: numbers printed as the Romans wrote them.
\ Exports: .ROMAN

PACKAGE ROMAN-HELPERS

CREATE AMOUNTS  1000 , 900 , 500 , 400 , 100 , 90 , 50 , 40 , 10 , 9 , 5 , 4 , 1 ,

: AMOUNT ( i -- n )  CELLS AMOUNTS + @ ;
: NUMERAL ( i -- addr u )  2* S" M CMD CDC XCL XLX IXV IVI " DROP + 2 -TRAILING ;

PUBLIC

: .ROMAN ( n -- )
    DUP 0= IF  DROP ." N" EXIT  THEN
    13 0 DO
        BEGIN  DUP I AMOUNT >=  WHILE
            I NUMERAL TYPE  I AMOUNT -
        REPEAT
    LOOP
    DROP ;
\G Prints n in Roman numerals, with no space after it.
\G It prints N for zero, and nothing for a negative number.

END-PACKAGE
```

The test for zero changes too, since zero is what the new version does differently:

```forth roman/tests/roman-test.fth
REQUIRE ../roman.fth

TESTING .ROMAN
T{ 1994 S" MCMXCIV" ' .ROMAN PRINTS? -> TRUE }T
T{ 2026 S" MMXXVI" ' .ROMAN PRINTS? -> TRUE }T
T{ 4 S" IV" ' .ROMAN PRINTS? -> TRUE }T
T{ 0 S" N" ' .ROMAN PRINTS? -> TRUE }T
```

It's a new feature, so it's version 1.1.0. Run the tests, write the reference again, since the help has changed, then commit it, tag it and push it:

```console
$ cd ../roman
$ ians-forth --test tests/*.fth
4 tests passed.
$ ians-forth --words roman --markdown > REFERENCE.md
$ git commit -q -a -m "Print zero as N"
$ git tag v1.1.0
$ git push -q origin main --tags
```

Programs keep using the version they asked for until they ask for a new one. `--get` with a package's name, where it comes from and a version changes the program's `DEPENDS` line and gets that version:

```console
$ cd ../years
$ ians-forth --get roman https://github.com/you/roman-forth v1.1.0
Got roman v1.1.0
$ ians-forth -e "REQUIRE roman  0 .ROMAN"
N
```

You could also change the tag in `project.fth` and run `ians-forth --get` again.

## Binding a C library

A package can also call a C library, which is how word sets that need a lot of code, such as a database's, get into Ian's Forth. The [Calling C guide](CallingC.md) explains the words. Here we'll bind two functions from C's math library, which Ian's Forth has already loaded, so the package needs nothing installed. Save it in a folder of its own as `roots/roots.fth`:

```forth roots/roots.fth
PACKAGE ROOTS-C

C-LIBRARY roots
C-FUNCTION RAW-SQRT sqrt r -- r
C-FUNCTION RAW-CBRT cbrt r -- r
END-C-LIBRARY

PUBLIC

: SQUARE-ROOT ( F: r1 -- r2 )  FDUP F0< IF  -46 THROW  THEN  RAW-SQRT ;
\G Leaves the square root of r1.
\G It throws exception -46 if r1 is negative.
\G
\G     16e SQUARE-ROOT F.  \ 4.
\G
\G See also: CUBE-ROOT

: CUBE-ROOT ( F: r1 -- r2 )  RAW-CBRT ;
\G Leaves the cube root of r1, which can be negative.
\G
\G     -8e CUBE-ROOT F.  \ -2.
\G
\G See also: SQUARE-ROOT

END-PACKAGE
```

The words that `C-FUNCTION` defines go in the package's private word list, and the public words check their arguments before they call C. C's `sqrt` gives a value that isn't a number for a negative argument, and `SQUARE-ROOT` throws instead. Nothing checks a declaration against the C library's header, so a wrong one crashes rather than throwing, which is one more reason to keep the raw words private and test every one.

As with `.ROMAN`, each `\G` line after a definition becomes part of its help, which `HELP` shows with the stack comment from the definition, and with what the stack-effect checker found just before See also. Write it as the built-in words' help is written, a sentence a line, with examples indented four spaces, and a See also line for the words that go with it:

```forth
INCLUDE roots/roots.fth
HELP SQUARE-ROOT
\ SQUARE-ROOT ( F: r1 -- r2 )
\ Leaves the square root of r1.
\ It throws exception -46 if r1 is negative.
\ 16e SQUARE-ROOT F.  \ 4.
\ Its stack comment agrees with its code.
\ See also: CUBE-ROOT
-8e CUBE-ROOT F.  \ -2.
[DEFINED] RAW-SQRT .  \ 0
```

A word made with `DEFER`, `VALUE`, `CONSTANT` or `VARIABLE` can have `\G` help too, with its stack comment after its name on the same line, as in `DEFER ON-ROW ( addr u -- )`, so a package can export a hook that a program sets with `IS`, or the number of an exception it throws, as in `S" Requires a Roman numeral." EXCEPTION CONSTANT BAD-ROMAN ( -- n )`.

The guide also covers what a package does when the library isn't on every platform: it carries a copy for the ones that lack it, in a folder named for each platform, and `--build` puts it in the programs that use the package.

## Where to go next

The [packages guide](Packages.md) has the rest: how `REQUIRE` finds packages, what happens when two packages need different versions of a third, getting packages for scripts that aren't in a project, testing a package on every system with the Action that the template's workflow uses, and building a program that uses packages into a command of its own.

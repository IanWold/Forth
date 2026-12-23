This tutorial writes a package, which is a folder of Forth that other programs load by its name. It writes `roman`, a small package that prints numbers as Roman numerals, publishes it on GitHub, and then uses it from another program. It assumes you've read the [tutorial](Tutorial.md) and have [git](https://git-scm.com) installed. The [packages guide](Packages.md) explains everything here in more detail.

## The package

A package is a folder with the package's name, holding a file with the same name. Make a folder called `roman`, and save this in it as `roman.fth`:

```forth roman/roman.fth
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

`.ROMAN` works through the amounts from the biggest down, printing each one's numeral for as long as the number is at least that big, and taking it off each time. The `\G` lines after it are its help, which `HELP .ROMAN` shows as it does a built-in word's, so a program that uses the package can find out what `.ROMAN` does without reading its code. Every public word of a package should have some.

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

A package can have a project file, called `project.fth`, beside its code. A package's project file says which version of Ian's Forth it needs, and which other packages it uses, if any. Save this as `project.fth` in the `roman` folder:

```forth roman/project.fth
\ roman prints numbers as Roman numerals
IANS-FORTH 0.9.0
```

`IANS-FORTH` names the oldest version of Ian's Forth that the package works with. If someone with an older one loads it, `REQUIRE` stops with a message saying which version they need.

## Publishing it

A version of a package is a tag in its git repository. Tags are versions such as `v1.0.0`: change the last number for a fix, the middle one when you add words, and the first one when you change words in a way that could break the programs that use them. Make the folder a repository, and tag the first version:

```console
$ cd roman
$ git init -q
$ git add .
$ git commit -q -m "Print numbers as Roman numerals"
$ git tag v1.0.0
```

Then make an empty repository on GitHub, called `roman-forth`, and push the package and its tag to it:

```sh
git branch -M main
git remote add origin https://github.com/you/roman-forth.git
git push -u origin main --tags
```

That's all publishing takes. There's no registry: anyone who knows the repository's URL can use the package.

## Using it from another program

Programs that use packages live in a folder with a project file of their own. Make a folder called `years`, beside `roman`, and save this in it as `project.fth`:

```forth years/project.fth
MAIN years.fth
DEPENDS roman ../roman v1.0.0
```

`MAIN` names the program's main file, which `ians-forth --build` makes into a command. `DEPENDS` takes the package's name, where its repository is, and the version to use. The repository here is the folder you just made, which is a handy way to try a package before you push it. Once it's on GitHub, put the URL there instead, as in `DEPENDS roman https://github.com/you/roman-forth v1.0.0`.

`--get` fetches the packages that the project file names:

```console
$ cd ../years
$ ians-forth --get
Got roman v1.0.0
```

It puts each package in a folder called `packages`, beside `project.fth`, in a folder named for where the package came from: `packages/roman` here, and `packages/github.com/you/roman-forth` once it comes from GitHub. It writes down the exact version it got, and a hash of its files, in `project.lock`. Commit both of them with the program, so the program still runs if the package's repository changes or goes away.

Now save the program as `years.fth`:

```forth years/years.fth
REQUIRE roman

: .YEAR ( n -- )  DUP . ." is " .ROMAN CR ;

2026 .YEAR
```

`REQUIRE roman` looks for `roman` among the `DEPENDS` lines in `project.fth`, finds the package in the `packages` folder, checks its files against `project.lock`, loads it, and puts its word list in the search order, so `.ROMAN` is there for `.YEAR` to use:

```console
$ ians-forth years.fth
2026 is MMXXVI
```

## A new version

Medieval scholars wrote zero as N, for *nulla*, which `.ROMAN` can't do yet. A change goes in the package's own folder rather than in `years/packages`, since `REQUIRE` would stop at files that don't match `project.lock`. Change `.ROMAN` in `roman/roman.fth` so the whole file reads like this:

```forth roman/roman.fth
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

It's a new feature, so it's version 1.1.0. Commit it and tag it, and push the tag too if the package is on GitHub:

```console
$ cd ../roman
$ git commit -q -a -m "Print zero as N"
$ git tag v1.1.0
```

Programs keep using the version they asked for until they ask for a new one. `--get` with a package's name, where it comes from and a version changes the program's `DEPENDS` line and gets that version:

```console
$ cd ../years
$ ians-forth --get roman ../roman v1.1.0
Got roman v1.1.0
$ ians-forth -e "REQUIRE roman  0 .ROMAN"
N
```

You could also change the tag in `project.fth` and run `ians-forth --get` again.

## Binding a C library

A package can also call a C library, which is how word sets that need a lot of code, such as a database's, get into Ian's Forth. The [Calling C guide](CallingC.md) explains the words. This package binds two functions from C's math library, which Ian's Forth has already loaded, so it needs nothing installed. Save it in a folder of its own as `roots/roots.fth`:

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

The guide also covers what a package does when the library isn't on every platform: it carries a copy for the ones that lack it, in a folder named for each platform, and `--build` puts it in the programs that use the package.

## Where to go next

The [packages guide](Packages.md) has the rest: how `REQUIRE` finds packages, what happens when two packages need different versions of a third, getting packages for scripts that aren't in a project, and building a program that uses packages into a command of its own.

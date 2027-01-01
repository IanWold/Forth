This is the sixth part of Learning Forth. Everything in [the fifth part](Compiling.md) was typed at the prompt, and the words you define there are gone once you leave. This part puts a program in files, loads them from each other with `INCLUDE` and `REQUIRE`, keeps a file's helpers to itself, and makes the program's folder a project, which can use packages that other people wrote.

## Programs in files

Once you have words worth keeping, put them in a file. Save this as `table.fth`:

```forth table.fth
\ Prints a multiplication table.

: ROW ( n -- )
    6 1 DO  DUP I * 4 .R  LOOP
    DROP CR ;

: TIMES-TABLE ( -- )
    6 1 DO  I ROW  LOOP ;

TIMES-TABLE
```

`ROW` prints the first five multiples of a number, each one right-aligned in four columns by `.R`, and `TIMES-TABLE` runs `ROW` for each number from 1 to 5. Only the last line does anything you can see, because everything above it is definitions. Give the file to `ians-forth` to run it:

```console
$ ians-forth table.fth
   1   2   3   4   5
   2   4   6   8  10
   3   6   9  12  15
   4   8  12  16  20
   5  10  15  20  25
```

Ian's Forth runs a file as if you'd typed it at the prompt, and stops at the end, as the [Install](Install.md#a-program-in-a-file) page showed. One difference is that a comment in parentheses can run over several lines in a file, while at the prompt it ends with the line.

## Files and the prompt together

`INCLUDE` runs a file at the prompt, and leaves all of the file's words defined, so you can try them out. That's the best way to work on a program:

```prompt
||> INCLUDE table.fth
       1   2   3   4   5
       2   4   6   8  10
       3   6   9  12  15
       4   8  12  16  20
       5  10  15  20  25
<0>
||> 7 ROW
       7  14  21  28  35
<0>
```

Keep the file open in your editor, and `INCLUDE` it again whenever you change it, which defines its words again. `ians-forth --watch table.fth` runs a program again each time you save it, and [Editing Ian's Forth](Editing.md) sets up an editor to show each word's help and the checker's warnings as you type.

## Files that load files

As a program grows, its words go in files of their own, and each file loads the files whose words it uses. Here `ROW` moves to `rows.fth`, which only defines words, so loading it never prints anything:

```forth rows.fth
\ Prints rows of a multiplication table.

: ROW ( n -- )
    6 1 DO  DUP I * 4 .R  LOOP
    DROP CR ;
```

`table.fth` loads it with `REQUIRE`, and then uses it:

```forth table.fth
\ Prints a multiplication table.

REQUIRE rows.fth

: TIMES-TABLE ( -- )
    6 1 DO  I ROW  LOOP ;

TIMES-TABLE
```

```console
$ ians-forth table.fth
   1   2   3   4   5
   2   4   6   8  10
   3   6   9  12  15
   4   8  12  16  20
   5  10  15  20  25
```

A path that isn't a full one is looked for beside the file that's loading it, and then in the current folder, so a program can load its own files from wherever it's run. `INCLUDE` loads a file every time it's used, while `REQUIRE` loads it only the first time, like an `import` in most languages. So each file can `REQUIRE` what it uses itself, rather than counting on the main file to have loaded it first, and a file that several others need is still loaded once.

A file that only defines words can be tried on its own, too. `-e` runs code after the files before it, as if you'd typed it at the prompt:

```console
$ ians-forth rows.fth -e "7 ROW"
   7  14  21  28  35
```

## A file's own helpers

Every word a file defines goes in the dictionary, where every file loaded after it can find it. A helper that only one file needs can be kept out of the others' way, so its name can't clash with theirs. `PACKAGE` starts a word list for the file's own words, `PUBLIC` sends the words after it back to the dictionary's `FORTH` word list, and `END-PACKAGE` takes the file's word list away again:

```forth rows.fth
\ Prints rows of a multiplication table.

PACKAGE ROWS-HELPERS

: .CELL ( n -- )  4 .R ;

PUBLIC

: ROW ( n -- )
    6 1 DO  DUP I * .CELL  LOOP
    DROP CR ;

END-PACKAGE
```

`ROW` can use `.CELL`, since it was compiled while `.CELL` could be found, but nothing after `END-PACKAGE` can:

```forth
INCLUDE rows.fth
7 ROW  \ 7  14  21  28  35
[DEFINED] .CELL .  \ 0
```

`[DEFINED]` leaves a true flag if the name after it is a word that can be found. Most languages would call `ROW` public and `.CELL` private, and [Word Lists and Packages](WordLists.md) has more on deciding which is which.

## A project

A program in more than one file is a project: a folder with a file called `project.fth` in it, which says what the program is and where it starts. Save this in the same folder:

```forth project.fth
\ Prints a multiplication table
MAIN table.fth
```

Its first line is a comment that says what the program is, so whoever opens the folder knows before reading any code, and `MAIN` names the file that starts the program. That's enough for the tools: `ians-forth --build` makes the program into a command, and `ians-forth --format` lays out every file in the project, each without being told where the program starts. Tests go in a folder called `tests`, and [the eighth part](WeatherSummary.md) builds a whole project with them.

The main file is the only one that does anything when it loads, such as reading the program's options and running its word, and the other files hold the definitions. [Laying Out Source](Layout.md#a-projects-files) has the rest of how a project's files are laid out, and [Projects and Packages](Projects.md) has what a project file can say.

## Packages

A package is a folder of Forth that a program loads by its name. A few come with Ian's Forth, so they need nothing installed, and `REQUIRE` with a package's name loads one. Here the `turtle` package, for turtle graphics, draws a line that turns a corner, and saves it as a picture:

```forth
REQUIRE turtle
100 FORWARD  90 RIGHT  100 FORWARD
S" corner.svg" SAVE-SVG
```

A package's words go in a word list named for the package, and `REQUIRE` puts it in the search order just after `FORTH`, so the program can use them straight away, and its own words are found first:

```forth
ORDER
\ Search order: forth turtle
\ Compilation: forth
```

Anyone's packages come from git repositories, with no registry in between. A project's file names each package it uses with `DEPENDS`, along with the repository it comes from and the version to use, as in this line, for a package of someone's that reads Markdown:

```
DEPENDS markdown https://github.com/someone/markdown-forth v1.2.0
```

`ians-forth --get` fetches each package into a folder called `packages`, beside `project.fth`, and writes `project.lock`, which records exactly what it fetched, so commit both along with the program. Loading a package runs its code with the program's permissions, as any library's does, so know where a package comes from before you use it. The [packages guide](Packages.md) covers using them, and [Writing a Package](WritePackage.md) writes one and publishes it.

## Exercises

This program prints a table of distances in kilometers and miles. Split it into two files: `units.fth`, which only defines words, and `distances.fth`, which loads it and prints the table. Then run it, and try `KM>MILES` on its own with `-e`.

```forth distances.fth
: KM>MILES ( km -- miles )  1000 1609 */ ;
: .DISTANCE ( km -- )  DUP 4 .R  KM>MILES 6 .R CR ;
: .DISTANCES ( -- )  51 10 DO  I .DISTANCE  10 +LOOP ;
.DISTANCES
```

<details>
<summary>Solution</summary>

`units.fth` has the definitions:

```forth units.fth
: KM>MILES ( km -- miles )  1000 1609 */ ;
: .DISTANCE ( km -- )  DUP 4 .R  KM>MILES 6 .R CR ;
: .DISTANCES ( -- )  51 10 DO  I .DISTANCE  10 +LOOP ;
```

And `distances.fth` loads them, and runs the one that prints the table:

```forth distances.fth
REQUIRE units.fth

.DISTANCES
```

```console
$ ians-forth distances.fth
  10     6
  20    12
  30    18
  40    24
  50    31
$ ians-forth units.fth -e "100 KM>MILES ."
62
```

</details>

---

In `units.fth`, keep `.DISTANCE` to the file, so that only `KM>MILES` and `.DISTANCES` can be used once it's loaded.

<details>
<summary>Solution</summary>

`PRIVATE` sends the words after it to the file's own word list again, until the next `PUBLIC`, so the words can stay in the order they were in:

```forth units.fth
PACKAGE UNITS-HELPERS
PUBLIC

: KM>MILES ( km -- miles )  1000 1609 */ ;

PRIVATE

: .DISTANCE ( km -- )  DUP 4 .R  KM>MILES 6 .R CR ;

PUBLIC

: .DISTANCES ( -- )  51 10 DO  I .DISTANCE  10 +LOOP ;

END-PACKAGE
```

```forth
INCLUDE units.fth
100 KM>MILES .  \ 62
[DEFINED] .DISTANCE .  \ 0
```

</details>

---

The seventh part, [Catching Errors and Closing What You Open](CatchingErrors.md), is about what happens when a word fails, and about giving back what a program opens, whether it fails or not.

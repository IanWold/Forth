Most of the time, you can use what Ian's Forth adds to standard Forth freely, since that's what it's there for. Some code is worth keeping to the standard, though, such as a library that people using other Forths might want, or an algorithm you'd like to run elsewhere. This guide, part of Idiomatic Ian's Forth, is about telling the two apart, keeping the portable part portable, and the differences between Forths that catch code out. It assumes you know some Forth, and [Standard Conformance](Conformance.md) says what Ian's Forth has from the standard.

## Telling them apart

Every word that isn't in the 2012 standard says so in its help, so `HELP` or `--help` answers the question for any word:

```console
$ ians-forth --help each-line | grep standard
EACH-LINE isn't part of the Forth 2012 standard, so other Forths may not have it.
$ ians-forth --help dup | grep -c standard
0
```

Some of the words Ian's Forth adds come from Gforth or from the next standard, and keep their names, so another Forth may have them too, as [Beyond the Standard](Extensions.md) describes. Code that has to run on any standard Forth can't count on them, though.

For a whole program, `ians-forth --portability` asks about every word at once. It reads the program's files without running them, as `--check` does, including the branches of `[IF]` for every platform, and lists each word they use that isn't in the 2012 standard, with every place it's used. This program charts the day's rain with the `turtle` package. Save it as `rain.fth`:

```forth rain.fth
REQUIRE turtle

: BAR ( mm -- )  10 * FORWARD  90 RIGHT ;
: SHOW ( addr u -- )  SLURP-FILE  OVER FREE-LATER DROP  TYPE ;
S" rain.txt" ' SHOW SCOPE-EXECUTE
```

```console
$ ians-forth --portability rain.fth
Words in rain.fth that aren't part of the Forth 2012 standard:

Ian's Forth's own:
  FREE-LATER     rain.fth:4:40
  SCOPE-EXECUTE  rain.fth:5:21
  SLURP-FILE     rain.fth:4:23

The turtle package:
  REQUIRE turtle  rain.fth:1:1
  FORWARD         rain.fth:3:23
  RIGHT           rain.fth:3:35

Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out
```

The report groups the words by where they come from: Ian's Forth's own, a package's, or tied to a platform, which is the C interface, signals, the shell that `SYSTEM` runs commands in, and any package that uses them, such as `serial`. `REQUIRE turtle` is listed with its package, since another Forth's `REQUIRE` would look for a file named `turtle`, but the program's own words, such as `BAR`, aren't listed, since what they're made of already is. A word that's in the next standard, or in `ttester.fs`, which the standard's own tests load, says so beside its name.

A word that the report can't work out without running the program, such as one that a defining word of the program's own makes, or one that Ian's Forth doesn't have in a branch of `[IF]` for another platform, is listed as not known rather than left out, so the report never says that a program is portable, only what it found. It doesn't cover the [differences](#differences-that-catch-code-out) in what the standard leaves to each Forth, either, since a word can be standard and a use of it still not portable. The language server can mark the same words as you type, once you turn on its setting, as [Editing Ian's Forth](Editing.md#marking-words-outside-the-standard) shows, and `--json` gives the report as a JSON document, as [Output for other programs](Scripting.md#output-for-other-programs) describes.

## Keeping the portable part apart

Portable words go in files of their own that use only standard words, and the rest of the program uses Ian's Forth's words around them. That's the same division as [The Shape of a Program](Programs.md)'s, since most of what Ian's Forth adds is for reading and writing: the portable part takes values and leaves values, and the edges are Ian's Forth's. Here a word counts the vowels in a file, `words.txt`:

```text words.txt
The rain in Spain
```

It reads the file itself, with `SLURP-FILE` and a scope, so none of it can go to another Forth:

```forth
: VOWEL? ( char -- flag )  {: c :}  FALSE  S" aeiouAEIOU" OVER + SWAP ?DO  I C@ c = OR  LOOP ;
: VOWELS-IN ( addr u -- n )  SLURP-FILE  OVER FREE-LATER DROP  0 -ROT  OVER + SWAP ?DO  I C@ VOWEL? IF  1+  THEN  LOOP ;
S" words.txt" ' VOWELS-IN SCOPE-EXECUTE .  \ 6
```

Counting the vowels in a string uses only standard words, so it can go in a file that any Forth loads, and reading the file is left to the word that calls it. Save this as `vowels.fth`:

```forth vowels.fth
: VOWEL? ( char -- flag )  {: c :}  FALSE  S" aeiouAEIOU" OVER + SWAP ?DO  I C@ c = OR  LOOP ;
: VOWELS ( addr u -- n )  {: addr u :}  0  addr u + addr ?DO  I C@ VOWEL? IF  1+  THEN  LOOP ;
```

Given the string, it counts the same vowels, and `--portability` finds nothing in it from outside the standard:

```console
$ ians-forth vowels.fth -e 'S" The rain in Spain" VOWELS .'
6
$ ians-forth --portability vowels.fth
ians-forth found no words outside the Forth 2012 standard in vowels.fth.

Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out
```

## Filling a gap

A portable file that needs a word only some Forths have can define it where it's missing, with `[UNDEFINED]` and `[IF]`, which choose what to load as the file loads. Save this as `slurp.fth`:

```forth slurp.fth
[UNDEFINED] SLURP-FILE [IF]
    : SLURP-FILE ( addr1 u1 -- addr2 u2 )
        R/O OPEN-FILE THROW >R
        R@ FILE-SIZE THROW DROP  DUP ALLOCATE THROW
        SWAP 2DUP R@ READ-FILE THROW NIP
        R> CLOSE-FILE THROW ;
[THEN]
```

On a Forth without `SLURP-FILE`, the file defines it with standard words. In Ian's Forth it's already there, so loading the file skips the definition, and the built-in word goes on working as before:

```forth
INCLUDE slurp.fth
S" words.txt" ' VOWELS-IN SCOPE-EXECUTE .  \ 6
```

Keep shims like this to the words the program needs, and in one place, at the top of the file or in a file of their own, so it's clear what the program expects of a Forth.

Whether a shim fills the gap depends on the Forth that loads it, so `--portability` can't tell. It lists a word that the program tests for with `[DEFINED]` or `[UNDEFINED]` in a group of its own, rather than as Ian's Forth's, as a word the program may define where it's missing. Here a program uses the shim, saved as `show.fth`:

```forth show.fth
INCLUDE slurp.fth
: SHOW ( addr u -- )  SLURP-FILE  OVER SWAP TYPE  FREE THROW ;
S" words.txt" SHOW
```

```console
$ ians-forth --portability show.fth
Words in show.fth that aren't part of the Forth 2012 standard:

Tested for with [DEFINED] or [UNDEFINED], so the program may define them where they're missing:
  SLURP-FILE  show.fth:2:23

Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out
```

## Differences that catch code out

The standard leaves some things to each Forth, and portable code doesn't count on any one answer. These are in how a program uses standard words rather than in which words it uses, so `--portability` can't find them.

Memory is counted in cells in Ian's Forth, where a cell and a character each take one address, and a character is a whole Unicode character, so a string's length counts characters rather than bytes. In many Forths a cell takes eight addresses and a character one byte. Portable code writes `CELLS`, `CELL+`, `CHARS` and `CHAR+` rather than numbers, and doesn't count on a string's length being its size in bytes:

```forth
1 CELLS . 1 CHARS .  \ 1 1
S" café" NIP .  \ 4
```

Division rounds toward zero here, so -7 divided by 2 is -3, where some Forths round down and give -4. Code that needs one or the other says so with `SM/REM`, which rounds toward zero, or `FM/MOD`, which rounds down:

```forth
-7 2 / .  \ -3
-7 S>D 2 FM/MOD NIP .  \ -4
```

Cells are 64 bits, so a portable word doesn't count on a number above 2,147,483,647 fitting in one, since on some Forths a cell is 32 bits. And the standard only promises that standard words are found when they're written in capitals, which these guides write them in anyway, as [Laying Out Source](Layout.md#names) says.

Ian's Forth's own words take an execution token last, and words borrowed from another Forth keep the order they had there, as [Design Principles](Design.md#standard-forth-underneath) explains, so code moved from Gforth that uses a borrowed word still works. Quotations, `[:` and `;]`, are in the next standard, and Gforth and others already have them, so a portable file can use them, as it can use locals with `{:` and `:}`, which are in the 2012 standard.

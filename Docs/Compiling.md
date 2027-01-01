This is the fifth part of Learning Forth. Every part so far has used `:` to define words, and [the fourth part](ControlFlow.md) found that `IF` only works inside one. This part goes inside `:` to see why. Forth reads text in one of two states, interpreting or compiling, and a few words that run while it compiles make the rest of the language, which is something a program can do too. Then we'll make words that define words, look at the word lists that the dictionary is made of, and tell the words that are standard Forth from the ones that are Ian's Forth's own.

## What `:` does

Forth's text interpreter does the same thing with every word it reads: it looks the word up in the dictionary, and if the word isn't there, reads it as a number. What it does next depends on its state. While it's interpreting, which is how it starts, it runs the word, or puts the number on the stack. While it's compiling, it adds the word to the end of the definition being made instead, or adds the number, so that the definition puts it on the stack when it runs.

`:` is an ordinary word that reads the name after it, starts a new definition with that name, and switches the interpreter to compiling. Every word after that goes into the definition rather than running, until `;` ends the definition, adds it to the dictionary, and switches back to interpreting. `STATE` holds which one it is, 0 while interpreting:

```forth
STATE ?  \ 0
```

There's no separate step that compiles a program, as there is in C or Go. Each definition is compiled as it's read, at the prompt or in a file, and can be run the moment its `;` has. That's why a definition can only use the words that were defined before it, and why defining a word again doesn't change the words compiled before, as [the first part](Tutorial.md#the-dictionary) showed.

`[` switches to interpreting in the middle of a definition, and `]` switches back. `LITERAL` compiles the number on the stack, so the two together work out a number once, while the definition is compiled, rather than every time it runs:

```forth
: SECONDS-PER-DAY ( -- n )  [ 60 60 * 24 * ] LITERAL ;
SECONDS-PER-DAY .  \ 86400
```

## Immediate words

If every word in a definition were only compiled, nothing could end one, since `;` would be compiled too. So some words are immediate: they run as soon as the interpreter reads them, even while it's compiling. `;` is immediate, and so are `IF`, `THEN`, `DO`, `LOOP`, `."` and `(`.

That's what control structures are. `IF` doesn't test anything while it's compiled. It compiles a jump that's taken when the flag is false, and leaves where the jump is, so that `THEN` can fill in where it goes. While interpreting, there's no definition for `IF` to compile its jump into, which is why it gives an error outside one. To choose what's read outside a definition, such as code for one platform or another, `[IF]` and `[THEN]` skip text instead.

`IMMEDIATE` makes the word just defined immediate, and `POSTPONE` compiles a word into the definition being made, rather than running it, even when the word is immediate. With them, a program can add a control structure of its own. This `UNLESS` runs the code after it when a flag is false, by compiling `0=` and then `IF`:

```forth
: UNLESS ( flag -- )  POSTPONE 0= POSTPONE IF ; IMMEDIATE
: .CHECK ( n -- )  0< UNLESS  ." fine"  THEN ;
5 .CHECK  \ fine
-5 .CHECK
```

This is how much of Forth itself is written, and a language that can add control structures to itself is unusual. It's also easy to overdo. An immediate word can't be used at the prompt or passed as an xt, and the checker sees what it compiles rather than what it does, so an ordinary word is better wherever one will do, as [Choosing an Abstraction](Abstraction.md#code-that-runs-while-compiling) explains.

Some words, immediate or not, read the text after them rather than taking items off the stack. `:` reads a name, `'` reads the name of a word, and `."` and `S"` read text up to a quotation mark. Their stack effects show what they read in quotes, as in `: ( "name" -- )`.

## Defining words

`:` isn't the only word that adds to the dictionary. `VARIABLE`, `CONSTANT` and `VALUE` each read a name and make a word with it, and a word that does that is called a defining word. A program can make its own with `CREATE` and `DOES>`. `CREATE` makes a word that leaves the address of the data space after it, and `DOES>` gives the words that the defining word makes something to do with that address. Here's `CONSTANT` written that way:

```forth
: MY-CONSTANT ( x "name" -- )  CREATE ,  DOES> ( -- x )  @ ;
42 MY-CONSTANT ANSWER
ANSWER .  \ 42
```

The code before `DOES>` runs when `MY-CONSTANT` makes `ANSWER`, storing 42 after it with `,`. The code after `DOES>` runs whenever `ANSWER` does, with the address of that 42 on the stack, so `@` fetches it. Each part has a stack comment of its own.

A defining word earns its place when a program needs many words that each hold some data and do the same thing with it. An array that takes an index, as most languages' arrays do, is one:

```forth
: ARRAY ( n "name" -- )  CREATE CELLS ALLOT  DOES> ( i -- addr )  SWAP CELLS + ;
5 ARRAY SCORES
42 2 SCORES !
2 SCORES ?  \ 42
```

`5 ARRAY SCORES` reserves five cells after `SCORES`, and `2 SCORES` leaves the address of the third one. `>BODY` takes the xt of a word that `CREATE` made and leaves the address of its data, which is what `DOES>` gives its code.

`DEFER` is a defining word too. It makes a word whose action is set later with `IS`, so a program can choose what a word does as it runs, such as how to print a price, and `ACTION-OF` leaves the xt it was given:

```forth
DEFER .GREETING ( -- )
: .HELLO ( -- )  ." Hello" ;
' .HELLO IS .GREETING
.GREETING  \ Hello
```

Defining words and deferred words each cost something in what the tools can see, since a word that `CREATE` made has no stack comment for `HELP` or the checker to read, and a deferred word could be anything until it runs. [Choosing an Abstraction](Abstraction.md#defining-words) says when they're worth it.

## Word lists

The dictionary isn't one list, but several word lists. The search order is the word lists that the text interpreter searches, first to last, and `ORDER` shows it. At the start, there's only `FORTH`, which holds the built-in words and new definitions:

```forth
ORDER
\ Search order: forth
\ Compilation: forth
```

Ian's Forth keeps some families of words in word lists of their own, such as the JSON words in `JSON`. `ALSO` puts a word list first in the search order, and `PREVIOUS` takes it out again:

```forth
ALSO JSON ORDER PREVIOUS
\ Search order: json forth
\ Compilation: forth
```

`VOCABULARY` makes a word list with a name, and `DEFINITIONS` makes new definitions go into the first word list in the search order, which is the compilation word list that `ORDER` shows. A word in a word list that isn't in the search order can't be found, so its name can't clash with anything:

```forth
VOCABULARY KITCHEN
ALSO KITCHEN DEFINITIONS
: STIR ( -- )  ." stirring" ;
PREVIOUS DEFINITIONS
[DEFINED] STIR .  \ 0
ALSO KITCHEN STIR PREVIOUS  \ stirring
```

That's how Forth does namespaces. A package's words go in a word list of their own, which `REQUIRE` adds to the search order, as [the sixth part](Organizing.md) shows, and [Word Lists and Packages](WordLists.md) is about using them to keep a program's names straight.

## Standard Forth and Ian's Forth

Forth has a standard, Forth 2012, which says what the core words do, and Ian's Forth implements all of it, so a program written to the standard runs here. Most of what the earlier parts used is standard Forth: the stack words, arithmetic, `:` and `;`, `IF` and the loops, variables and values, `CREATE` and `DOES>`, the floating-point words and `{:` for locals. Some of it comes from Gforth, such as `CLEARSTACK` and `HELP`, some is Ian's Forth's own, such as `SPLIT`, and some is from the next version of the standard, such as quotations, which other Forths may not have yet.

You don't have to remember which is which, since every word that isn't in the 2012 standard says so at the end of its help, and a standard word doesn't:

```console
$ ians-forth --help clearstack | grep standard
CLEARSTACK is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
$ ians-forth --help '[:' | grep standard
[: is new in the next version of the Forth standard, so older Forths may not have it.
$ ians-forth --help dup | grep -c standard
0
```

On the [word reference](https://ian.wold.guru/Forth/reference.html), each word's entry says under its stack effect where it comes from, such as the Core word set of the standard, or Ian's Forth. For a whole program, `ians-forth --portability` lists every word it uses from outside the standard, without running it.

Most of the time, you can use Ian's Forth's words freely, since that's what they're there for, and the rest of Learning Forth does. It matters when code has to run on another Forth, such as a library that people using Gforth might want. The standard also leaves some choices to each system, such as the size of a cell, which Ian's Forth makes 64 bits, and whether names ignore case, which they do here. [Standard Forth and Ian's Forth](Portability.md) is about keeping the portable part of a program apart, [Standard Conformance](Conformance.md) lists every choice, and [Ian's Forth for Forth Programmers](Extensions.md) goes through what Ian's Forth adds and does differently, for someone who knows another Forth.

## Exercises

Define `SECONDS-PER-WEEK`, working out the number once, while it's compiled.

<details>
<summary>Solution</summary>

```forth
: SECONDS-PER-WEEK ( -- n )  [ 60 60 * 24 * 7 * ] LITERAL ;
SECONDS-PER-WEEK .  \ 604800
```

</details>

---

Write a defining word `TALLY ( "name" -- )`, whose words each count how many times they've run, leaving the count each time, so that `TALLY VISITS  VISITS . VISITS .` prints 1 2.

<details>
<summary>Solution</summary>

Each word that `TALLY` makes keeps its count in the cell after it, which starts at 0:

```forth
: TALLY ( "name" -- )  CREATE 0 ,  DOES> ( -- n )  1 OVER +! @ ;
TALLY VISITS
VISITS . VISITS .  \ 1 2
```

</details>

---

Find out which of `ROT`, `-ROT`, `TUCK` and `NIP` are standard Forth, without looking them up anywhere but Ian's Forth.

<details>
<summary>Solution</summary>

`--help` says so for any word that isn't, so a word whose help doesn't mention the standard is standard:

```console
$ ians-forth --help -rot | grep standard
-ROT is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
$ ians-forth --help rot | grep -c standard
0
$ ians-forth --help tuck | grep -c standard
0
$ ians-forth --help nip | grep -c standard
0
```

`-ROT` is the only one of them that isn't, and its help goes on to say that `ROT ROT` does the same in every Forth, as `BURY` did in [the first part](Tutorial.md#exercises).

</details>

---

The sixth part, [Organizing a Program](Organizing.md), puts a program in files, loads them with `INCLUDE` and `REQUIRE`, and makes it a project that can use packages.

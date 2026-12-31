This is the second part of Learning Forth. [The first part](Tutorial.md) put numbers on the stack and passed them from word to word, and this one is about what those items are. Each one is a cell, and a cell can stand for a number, a flag, a character or an address in memory. Two of them together make a string, and numbers with fractions have a stack of their own. Along the way, we'll keep values in variables, and lay out memory of our own.

## Cells

Every item on the data stack is a cell, which is 64 bits, and Forth doesn't keep a type with it. The word that uses an item decides what it means, much as an instruction decides what a register holds in assembly. So the same cell can be printed as a signed number with `.`, or as an unsigned one with `U.`:

```forth
-1 .  \ -1
-1 U.  \ 18446744073709551615
```

A flag is a cell too. Comparisons leave -1, which has every bit set, for true, and 0 for false, and a word that takes a flag treats any number other than 0 as true:

```forth
3 4 < .  \ -1
4 3 < .  \ 0
5 5 = .  \ -1
```

A character is a cell that holds the character's number in Unicode. Between two `'`s, a character is read as its number, and `EMIT` prints the character with a number:

```forth
'a' .  \ 97
97 EMIT  \ a
```

Since nothing checks what a cell is, nothing stops you adding a flag to a character, and a word that gets the wrong kind of item does whatever its code does with it. Stack comments are where the kinds are written down, which is why they matter more in Forth than comments do in most languages, and [the third part](Definitions.md) shows how Ian's Forth checks them.

## Variables and constants

The stack is usually all you need, but a variable holds a value until you change it. `VARIABLE` makes one, and the variable's name puts its address on the stack. `!` stores a value at an address, `@` fetches it, `+!` adds to it, and `?` prints it:

```forth
VARIABLE SCORE
10 SCORE !
SCORE @ .  \ 10
5 SCORE +!
SCORE ?  \ 15
```

So a variable works like a pointer in C, and `SCORE @` is what `*score` would be there. That's the most common surprise for someone coming from another language: `SCORE` on its own is the address, not the value, and forgetting the `@` puts the address on the stack instead.

A constant gives a name to a value that doesn't change, and leaves the value itself:

```forth
7 CONSTANT DAYS-PER-WEEK
DAYS-PER-WEEK 52 * .  \ 364
```

A value is between the two. Its name leaves the value, as a constant's does, and `TO` changes it, which makes it the closest thing in Forth to an ordinary variable in another language:

```forth
20 VALUE LIMIT
LIMIT .  \ 20
30 TO LIMIT
LIMIT .  \ 30
```

A value suits something that's set now and then and read often, such as a setting, and a variable suits something that words change where it is, such as a count that `+!` adds to. [Small Words](Factoring.md#a-variable-or-a-value) says more about when each one is the right choice, and when an item belongs on the stack instead.

## Memory

An address is just a number, the place of a cell in memory. Forth's memory is called data space, and `HERE` is the address of the next free cell in it. `,` stores a value at `HERE` and moves `HERE` on, and `CREATE` makes a word that leaves the address that `HERE` had when it was made. Together, they lay out a list of values that a name leads to, which is how Forth makes an array:

```forth
CREATE PRIMES  2 , 3 , 5 , 7 ,
PRIMES @ .  \ 2
PRIMES 2 CELLS + @ .  \ 5
```

`CELLS` turns a number of cells into the size they take in memory, so `PRIMES 2 CELLS +` is the address of the third cell, counting from 0. In Ian's Forth each address holds a whole cell, so `1 CELLS` is 1, but other Forths count addresses in bytes, so it's worth writing `CELLS` anyway, so the code says what it means. `ALLOT` reserves room without storing anything in it, and `ERASE` fills it with zeros:

```forth
CREATE TALLY  5 CELLS ALLOT
TALLY 5 CELLS ERASE
1 TALLY 3 CELLS + +!
TALLY 3 CELLS + ?  \ 1
```

`C@` and `C!` fetch and store a character, and `C,` lays one down as `,` lays down a cell. They're the words for text in memory, and since a character takes a cell in Ian's Forth, they work the same as `@`, `!` and `,` here, while other Forths keep a character in a byte. The [language reference](Language.md#memory-and-addresses) says how much data space there is, and `UNUSED` says how much of it is left.

Data space is for what a program knows it needs as it's compiled. Memory whose size is only known as the program runs, such as a list as long as a file, comes from `ALLOCATE`, and goes back with `FREE` once the program is done with it, as it would in C. [The seventh part](CatchingErrors.md) is about giving things back.

## Floating-point numbers

Numbers with fractions live on a separate stack, and the words that work with them start with F. To type one, give it an exponent with an E, as in `1.5E` or `2E`:

```forth
1.5E 2E F* F.  \ 3.
2E FSQRT F.  \ 1.4142135623731
```

Without the E, `1.5` is a double-cell integer, which takes up two places on the ordinary stack. That's what the Forth standard asks for, but it's rarely what you meant:

```forth
1.5 .S 2DROP  \ <2> 15 0
```

Since the floating-point stack is separate, a word that takes a number of each kind finds each one on its own stack, and the prompt shows the floating-point stack after `F:` when there's something on it:

```prompt
||> 3 1.5E
<1> 3  F: <1> 1.5
||> S>F F* F.
    4.5
<0>
```

`S>F` moves a number from the data stack to the floating-point stack, and `F>S` moves one back, dropping its fraction. A floating-point number has its own variables and values too, `FVARIABLE` and `FVALUE`, with `F!` and `F@`:

```forth
FVARIABLE TEMPERATURE
21.5E TEMPERATURE F!
TEMPERATURE F@ 1E F+ F.  \ 22.5
```

Stack effects show the floating-point stack in a group of its own after `F:`, as in `FSQRT ( F: r1 -- r2 )`, where `r` is a floating-point number.

## Text

A string is two cells: the address of its first character, and how many characters it has. `S"` leaves the text after it as a string, and `TYPE` prints one:

```forth
S" hello" TYPE  \ hello
S" hello" DEPTH .  \ 2
2DROP
```

That's like a slice in Go, or a pointer and a length in C, rather than an object or a string that ends with a zero. There's no string type, so a string is whatever a word treats as an address and a length, which also means that a part of a string is only a different address and length. `/STRING` moves the start along, and leaves what's after it:

```forth
S" hello" 1 /STRING TYPE  \ ello
S" café" NIP .  \ 4
S" hello" DROP C@ EMIT  \ h
```

The length counts characters, so `café` is 4 long, and `C@` at the address fetches the first character. `COMPARE` compares two strings, leaving 0 when they're the same, and -1 or 1 for which one comes first:

```forth
S" apple" S" banana" COMPARE .  \ -1
S" apple" S" apple" COMPARE .  \ 0
```

Strings get passed to words like any other items, so a word that takes a string has `addr u` in its stack comment:

```forth
: GREET ( addr u -- )  ." Hello, " TYPE ." !" ;
S" Ada" GREET  \ Hello, Ada!
```

What a string's address points at has to last as long as the string is used. Inside a definition, the text of `S"` is part of the definition, so it lasts as long as that does. Typed at the prompt, it lasts until eight more strings have been typed, which is plenty for trying things out. Other words' strings each last as long as their help says, which [the seventh part](CatchingErrors.md) comes back to, and the [Text guide](Text.md#strings) has the words for joining, splitting and searching them.

## Exercises

Make a table of how many days each month has, with `CREATE` and `,`, and a word `DAYS-IN ( month -- n )` that leaves the days in a month from 1 to 12, ignoring leap years.

<details>
<summary>Solution</summary>

Months count from 1, but cells count from 0, so `DAYS-IN` takes 1 away first:

```forth
CREATE MONTHS  31 , 28 , 31 , 30 , 31 , 30 , 31 , 31 , 30 , 31 , 30 , 31 ,
: DAYS-IN ( month -- n )  1- CELLS MONTHS + @ ;
2 DAYS-IN .  \ 28
12 DAYS-IN .  \ 31
```

</details>

---

Write `INITIAL ( addr u -- char )`, which leaves the first character of a string, so that `S" Grace" INITIAL EMIT` prints G.

<details>
<summary>Solution</summary>

The address is where the first character is, so the length isn't needed:

```forth
: INITIAL ( addr u -- char )  DROP C@ ;
S" Grace" INITIAL EMIT  \ G
```

</details>

---

Write `FAHRENHEIT ( F: celsius -- fahrenheit )`, which works out a temperature in Fahrenheit on the floating-point stack, so that `37.5E FAHRENHEIT F.` prints 99.5.

<details>
<summary>Solution</summary>

```forth
: FAHRENHEIT ( F: celsius -- fahrenheit )  9E F* 5E F/ 32E F+ ;
37.5E FAHRENHEIT F.  \ 99.5
```

</details>

---

The third part, [Definitions That Read Well](Definitions.md), is about writing words that someone else can read: small words with good names, stack comments, locals, and not juggling the stack.

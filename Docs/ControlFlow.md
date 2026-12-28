This is the fourth part of Learning Forth. The words in [the third part](Definitions.md) each ran their words once, in order, and this one makes decisions and loops. Then it passes words to other words as values, which is how Forth does what other languages do with callbacks and lambdas, and how many of Ian's Forth's own words go through a file, a table or a string.

## Making decisions

`IF` takes a flag off the stack, and runs the words after it only if the flag is true. `ELSE` is optional, and `THEN` marks the end, which reads oddly at first if you know other languages. It helps to read `THEN` as "and then carry on":

```forth
: PARITY ( n -- )  2 MOD 0= IF  ." even"  ELSE  ." odd"  THEN ;
4 PARITY  \ even
7 PARITY  \ odd
```

`0=` is true if the number is 0, so where C would write `if (n % 2 == 0) { ... } else { ... }`, Forth works out the flag first and then decides. `0<`, `0>`, `<`, `>` and `=` make flags too, and `AND`, `OR` and `INVERT` combine them, since a true flag has every bit set.

`IF` and the loops below only work inside a definition, so typing them straight into the prompt gives an error:

```forth
5 0> IF ." yes" THEN  \ IF: Only valid inside a definition.
```

That's because `IF` doesn't decide anything itself: it's a word that runs while a definition is compiled, and leaves a jump in it for the flag to take. [The fifth part](Compiling.md) shows how that works.

`EXIT` leaves a definition straight away, which is often clearer than an `ELSE` that holds the rest of the word:

```forth
: .SIGN ( n -- )
    DUP 0< IF  DROP ." negative"  EXIT  THEN
    0= IF  ." zero"  ELSE  ." positive"  THEN ;
-3 .SIGN  \ negative
0 .SIGN  \ zero
```

When a word chooses between several numbers, `CASE` is tidier than an `IF` inside an `IF`. Each `OF` compares the number with the one before it, and runs the words up to its `ENDOF` if they're equal, and anything before `ENDCASE` runs when none of them were:

```forth
: .DAY ( n -- )
    CASE
        0 OF  ." Sunday"  ENDOF
        6 OF  ." Saturday"  ENDOF
        ." a weekday"
    ENDCASE ;
6 .DAY  \ Saturday
3 .DAY  \ a weekday
```

## Counted loops

`DO` and `LOOP` count from one number up to another, not including the last. `DO` takes the limit and then the starting count, which is the other way around from a `for` loop's, and `I` puts the current count on the stack:

```forth
: STARS ( n -- )  0 ?DO  ." *"  LOOP ;
5 STARS  \ *****

: COUNT-UP ( n -- )  1+ 1 DO  I .  LOOP ;
5 COUNT-UP  \ 1 2 3 4 5
```

So `for (i = 1; i <= n; i++)` becomes `n 1+ 1 DO ... LOOP`. `STARS` uses `?DO`, which skips the loop when the limit and the start are the same, so `0 STARS` prints nothing, while a `DO` would go all the way around. `+LOOP` counts up by the number it takes, rather than by 1:

```forth
: .EVENS ( n -- )  0 ?DO  I .  2 +LOOP ;
10 .EVENS  \ 0 2 4 6 8
```

Inside a loop within a loop, `I` is the inner loop's count and `J` is the outer one's:

```forth
: .TIMES-TABLE ( -- )
    4 1 DO
        4 1 DO  I J * 3 .R  LOOP CR
    LOOP ;
.TIMES-TABLE  \ 1  2  3
\ 2  4  6
\ 3  6  9
```

`.R` prints a number right-aligned in as many columns as it's given. `LEAVE` ends a loop early, and `UNLOOP` before an `EXIT` leaves a definition from inside one. A counted loop is also how Forth goes through memory, since an address is a number to count with. `OVER + SWAP` turns a string into the address after its end and the address of its start, which are a limit and a start for `?DO`, and `I` is then each character's address:

```forth
: VOWELS ( addr u -- n )
    0 -ROT  OVER + SWAP ?DO
        S" aeiou" I C@ SCAN NIP IF  1+  THEN
    LOOP ;
S" programming" VOWELS .  \ 3
```

`SCAN` looks for the character in `aeiou`, and leaves what's left of the string from there, so its length is 0 when the character isn't a vowel.

## Loops that test

`BEGIN` and `UNTIL` repeat the words between them until there's a true flag at `UNTIL`. This one prints the number, takes 1 from it, and stops when it reaches 0:

```forth
: COUNTDOWN ( n -- )  BEGIN  DUP .  1- DUP 0=  UNTIL DROP ;
3 COUNTDOWN  \ 3 2 1
```

`BEGIN`, `WHILE` and `REPEAT` test at the top instead, which is a `while` loop. `WHILE` takes a flag, and leaves the loop when it's false:

```forth
: .HALVES ( n -- )  BEGIN  DUP WHILE  DUP .  2/  REPEAT DROP ;
100 .HALVES  \ 100 50 25 12 6 3 1
```

`BEGIN` and `AGAIN` loop until something leaves the definition, such as `EXIT` or an exception. If a loop never stops, such as `0 COUNTDOWN`, press Ctrl+C to stop it. Everything you've defined stays defined.

## Execution tokens

An execution token, or xt, is a number that stands for a word. `'` leaves the xt of the word after it, and `EXECUTE` runs the word that an xt stands for:

```forth
: SQUARE ( n -- n*n )  DUP * ;
7 ' SQUARE EXECUTE .  \ 49
```

That makes a word a value, like a function pointer in C, or a function passed as an argument in most languages. A word that takes an xt can run code that its caller chooses. This one runs a word on each number in a list of primes:

```forth
CREATE PRIMES  2 , 3 , 5 , 7 ,
: EACH-PRIME ( xt -- )  4 0 DO  PRIMES I CELLS + @  OVER EXECUTE  LOOP DROP ;
' . EACH-PRIME  \ 2 3 5 7
: .SQUARE ( n -- )  SQUARE . ;
' .SQUARE EACH-PRIME  \ 4 9 25 49
```

Inside a definition, `[']` does what `'` does at the prompt, and leaves the xt of the word after it when the definition runs:

```forth
: .SQUARES ( -- )  ['] .SQUARE EACH-PRIME ;
.SQUARES  \ 4 9 25 49
```

Many of Ian's Forth's own words take an xt, to run a word on each line of a file, each row of CSV, each key in a table or each piece of a string. `SPLIT` splits a string wherever a character is, and runs a word on each piece:

```forth
: .PIECE ( addr u -- )  ." [" TYPE ." ] " ;
S" red,green,blue" ',' ' .PIECE SPLIT  \ [red] [green] [blue]
```

Ian's Forth's own words take the xt last, after what they work on, so the word to run reads after the data, as it does here. A few words borrowed from other Forths keep the order they have there, as [the language reference](Language.md#execution-tokens) says.

## Quotations

A word that's only there to be passed to another word is often a phrase or two long. A quotation is that phrase without a name: `[:` and `;]` inside a definition make a word without a name, and leave its xt where they are, like a lambda in another language:

```forth
: .WORDS ( addr u -- )  BL [: TYPE CR ;] SPLIT ;
S" the quick fox" .WORDS  \ the
\ quick
\ fox
```

`BL` leaves a space's character, so `SPLIT` splits the sentence at its spaces, and the quotation prints each word on a line. The quotation runs with the stack as `SPLIT` leaves it, so it can use what's under the piece, which is how this one counts the pieces:

```forth
: COUNT-WORDS ( addr u -- n )  0 -ROT  BL [: 2DROP 1+ ;] SPLIT ;
S" the quick fox" COUNT-WORDS .  \ 3
```

A quotation isn't a closure, though. It can't see the locals of the definition around it, since it's a definition of its own, so whatever it needs goes on the stack, as the count does here:

```forth
: ADDER ( n -- xt )  {: n :}  [: n + ;] ;  \ n: Unable to recognize word.
```

A quotation suits code that's short and used in one place. Once one grows past a line, it reads better as a word with a name, which can be tried at the prompt and tested, as [Choosing an Abstraction](Abstraction.md#quotations) shows.

## Exercises

Write `FIZZBUZZ ( n -- )`, which prints the numbers from 1 to n, but prints Fizz in place of a number that 3 divides, Buzz in place of one that 5 divides, and FizzBuzz in place of one that both divide.

<details>
<summary>A solution</summary>

A word for one number keeps the loop short, and `EXIT` saves nesting the `IF`s:

```forth
: .FIZZBUZZ ( n -- )
    DUP 15 MOD 0= IF  DROP ." FizzBuzz "  EXIT  THEN
    DUP 3 MOD 0= IF  DROP ." Fizz "  EXIT  THEN
    DUP 5 MOD 0= IF  DROP ." Buzz "  EXIT  THEN
    . ;
: FIZZBUZZ ( n -- )  1+ 1 ?DO  I .FIZZBUZZ  LOOP ;
15 FIZZBUZZ  \ 1 2 Fizz 4 Buzz Fizz 7 8 Fizz Buzz 11 Fizz 13 14 FizzBuzz
```

</details>

Write `COUNT-CHAR ( addr u char -- n )`, which counts how many times a character is in a string, so that `S" banana" 'a' COUNT-CHAR .` prints 3.

<details>
<summary>A solution</summary>

A local keeps the character out of the way while the loop counts:

```forth
: COUNT-CHAR ( addr u char -- n )
    {: char :}
    0 -ROT  OVER + SWAP ?DO  I C@ char = IF  1+  THEN  LOOP ;
S" banana" 'a' COUNT-CHAR .  \ 3
```

</details>

Write `.LONGEST ( addr u -- )`, which prints the longest word in a sentence, using `SPLIT` and a quotation.

<details>
<summary>A solution</summary>

The quotation keeps the longest word so far under each piece, and swaps in the piece when it's longer:

```forth
: .LONGEST ( addr u -- )  0 0 2SWAP  BL [: 2OVER NIP OVER < IF  2SWAP  THEN  2DROP ;] SPLIT  TYPE ;
S" the quick brown fox" .LONGEST  \ quick
```

</details>

The fifth part, [Interpreting and Compiling](Compiling.md), goes inside `:`, to see what compiling a definition does, why `IF` only works there, and how to make words that define words.

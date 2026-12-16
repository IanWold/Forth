This tutorial writes a calculator that works out expressions such as `2 + 3 * (4 - 1)`, multiplying before it adds, as arithmetic does, and that keeps values in variables. It reads the text a token at a time with a scanner, and works out the value with a recursive-descent parser, where each rule of a grammar becomes a word. The same approach reads configuration files, small languages and data formats that one regular expression can't describe. It assumes you've read the [tutorial](Tutorial.md), and that you've met regular expressions, which the [Text and Data guide](Data.md) introduces.

## Tokens

A token is a piece of the text that means something on its own, such as a number, a name or a `+`. `SCANNER` copies a string into a scanner, which keeps a position in the text, starting at the beginning. `SCAN?` checks whether a regular expression matches at the position. If it does, `SCAN?` leaves true and moves the position past the match, and `GROUP` gives the text of the match, as it does after `MATCH?`:

```forth
S" 12 + 34" SCANNER VALUE SRC
S" \d+" SRC SCAN? . 0 GROUP TYPE  \ -1 12
S" \d+" SRC SCAN? .  \ 0
S" \s*\+\s*" SRC SCAN? .  \ -1
SRC SCAN-REST TYPE  \ 34
SRC FREE THROW
```

The second `SCAN?` leaves false, because the match has to start right at the position, where there's a space rather than a digit. `SCAN-REST` leaves the text that the scanner hasn't reached yet, and `FREE` gives back the scanner once you've finished with it.

`MATCH?` on the rest of the text could do the same job. But it copies the whole of the rest for every token, so the time it takes grows with the square of the text's length. A scanner goes through the text once, and reads a megabyte of tokens in about a tenth of a second.

The calculator reads numbers, names, operators and brackets. Each word that reads one skips spaces first, so an expression can have spaces wherever it likes. `NUMBER?` turns the digits it reads into a number with `S>N?`, and `OPERATOR?` leaves the character it read, so that the parser can tell `+` from `-`:

```forth
: SKIP-SPACE ( -- )  S" \s*" SRC SCAN? DROP ;
: NUMBER? ( -- n true | false )  SKIP-SPACE S" \d+" SRC SCAN? DUP IF 0 GROUP S>N? DROP SWAP THEN ;
: NAME? ( -- flag )  SKIP-SPACE S" [a-z]\w*" SRC SCAN? ;
: SYMBOL? ( addr u -- flag )  SKIP-SPACE SRC SCAN? ;
: OPERATOR? ( addr u -- char true | false )  SYMBOL? DUP IF 0 GROUP DROP @ SWAP THEN ;
```

They read from whichever scanner is in `SRC`, so that the words of the parser don't have to pass it around. Try them on a scanner of their own:

```forth
S" 7 * (2" SCANNER TO SRC
NUMBER? . .  \ -1 7
S" [*/]" OPERATOR? . EMIT  \ -1 *
NUMBER? .  \ 0
S" \(" SYMBOL? .  \ -1
SRC SCAN-REST TYPE  \ 2
SRC FREE THROW
```

A bracket means something in a regular expression, so the pattern that matches `(` is `\(`, and the same goes for `)`, `*` and `+`. Inside the square brackets of `[*/]` and `[-+]`, they're ordinary characters.

## The grammar

A grammar is a set of rules that say what the text can be. These are the calculator's rules, where `{ }` around something means any number of it, `|` separates choices, and the tokens are in quotes:

```
expression = term { ("+" | "-") term }
term       = factor { ("*" | "/") factor }
factor     = number | name | "-" factor | "(" expression ")"
```

An expression is terms joined by `+` and `-`, and a term is factors joined by `*` and `/`, so `2 + 3 * 4` is the term `2` plus the term `3 * 4`. That's how the grammar puts multiplication before addition. Brackets make a whole expression into a factor, so `(2 + 3) * 4` adds first.

Each rule becomes a word that reads what the rule describes and leaves its value. A name stands for a variable, whose value the table `VARIABLES` keeps. When the text doesn't fit a rule, the word calls `FAIL`, which says what it expected and where. `SCAN-LINE` leaves the line and the column of the scanner's position, both counting from 1. The calculator reads one line at a time, so `FAIL` prints the column, and then `THROW` leaves the parser:

```forth
TABLE VALUE VARIABLES
: FAIL ( addr u -- )  ." Expected " TYPE ."  at column " SRC SCAN-LINE NIP . 1 THROW ;
```

A factor can hold a whole expression in brackets, so the words call each other in a circle: `EXPRESSION` uses `TERM`, `TERM` uses `FACTOR`, and `FACTOR` uses `EXPRESSION`. That circle is the recursion in recursive descent. Forth only finds words that are already defined, so `DEFER` makes `EXPRESSION` first, and `IS` fills it in once `TERM` exists:

```forth
DEFER EXPRESSION ( -- n )

: FACTOR ( -- n )
  NUMBER? IF EXIT THEN
  NAME? IF  0 GROUP VARIABLES TABLE@ DROP  EXIT THEN
  S" -" SYMBOL? IF  RECURSE NEGATE  EXIT THEN
  S" \(" SYMBOL? IF
    EXPRESSION  S" \)" SYMBOL? 0= IF S" )" FAIL THEN  EXIT
  THEN
  S" a number or (" FAIL ;

: TERM ( -- n )
  FACTOR
  BEGIN  S" [*/]" OPERATOR?  WHILE
    FACTOR  SWAP [CHAR] * = IF * ELSE / THEN
  REPEAT ;

:NONAME ( -- n )
  TERM
  BEGIN  S" [-+]" OPERATOR?  WHILE
    TERM  SWAP [CHAR] + = IF + ELSE - THEN
  REPEAT ; IS EXPRESSION
```

`FACTOR` tries each kind of factor in turn, and leaves with the value of the first one that it finds. A name gives the value that `VARIABLES` keeps for it, or 0 if it hasn't been given one, since that's what `TABLE@` leaves for a key that the table doesn't have. `TERM` reads a factor, and then another for each `*` or `/` after it, so `8 / 2 / 2` works out from left to right as 2. `EXPRESSION` does the same with terms. Try it:

```forth
S" 2 + 3 * 4" SCANNER TO SRC
EXPRESSION .  \ 14
SRC FREE THROW
```

## Going back

`x = 6` gives the variable x a value. A statement like that and an expression can both start with a name, so the parser can't tell which it's reading until it has read the name and looked for an `=` after it. If there's no `=`, it goes back to before the name and reads an expression instead. `SCAN-POS` leaves the scanner's position, and `SCAN-SEEK` moves it back there:

```forth
VARIABLE TARGET
: STATEMENT ( -- n )
  SRC SCAN-POS
  NAME? IF
    0 GROUP TARGET $!
    S" =" SYMBOL? IF  DROP EXPRESSION  DUP TARGET $@ VARIABLES TABLE!  EXIT  THEN
  THEN
  SRC SCAN-SEEK  EXPRESSION ;
```

The string that `0 GROUP` leaves is temporary, and reading the expression would soon replace it, so `$!` keeps a copy of the name in `TARGET` until the value is ready. A statement leaves the value it gave the variable, so the calculator can print it.

## Putting it together

`CALCULATE` reads a statement, and then checks that the scanner has reached the end of the text, so that anything left over, like the 3 in `2 3`, is an error rather than ignored. `CALC` makes a scanner from a string, works it out and prints the value:

```forth
: CALCULATE ( -- n )  STATEMENT  SKIP-SPACE SRC SCAN-END? 0= IF S" an operator" FAIL THEN ;
: CALC ( addr u -- )
  SCANNER TO SRC
  ['] CALCULATE CATCH  SRC FREE THROW
  DUP 1 = IF DROP ELSE THROW . THEN ;
```

`CATCH` catches the `THROW` from `FAIL`, which has already printed its message, and the scanner is given back either way. Any other exception, such as the one `/` throws for dividing by 0, goes on to whatever called `CALC`:

```forth
S" 2 + 3 * (4 - 1)" CALC  \ 11
S" -(2 + 3) * 4" CALC  \ -20
S" x = 6" CALC  \ 6
S" x * 7" CALC  \ 42
S" 2 * (3 + 4" CALC  \ Expected ) at column 11
S" 2 + * 3" CALC  \ Expected a number or ( at column 5
S" 2 3" CALC  \ Expected an operator at column 3
```

## The whole program

Here's the calculator as a program that works out each line of its standard input. Save it as `calc.fth`:

```forth calc.fth
0 VALUE SRC
TABLE VALUE VARIABLES
VARIABLE TARGET

: SKIP-SPACE ( -- )  S" \s*" SRC SCAN? DROP ;
: NUMBER? ( -- n true | false )  SKIP-SPACE S" \d+" SRC SCAN? DUP IF 0 GROUP S>N? DROP SWAP THEN ;
: NAME? ( -- flag )  SKIP-SPACE S" [a-z]\w*" SRC SCAN? ;
: SYMBOL? ( addr u -- flag )  SKIP-SPACE SRC SCAN? ;
: OPERATOR? ( addr u -- char true | false )  SYMBOL? DUP IF 0 GROUP DROP @ SWAP THEN ;
: FAIL ( addr u -- )  ." Expected " TYPE ."  at column " SRC SCAN-LINE NIP . 1 THROW ;

DEFER EXPRESSION ( -- n )

: FACTOR ( -- n )
  NUMBER? IF EXIT THEN
  NAME? IF  0 GROUP VARIABLES TABLE@ DROP  EXIT THEN
  S" -" SYMBOL? IF  RECURSE NEGATE  EXIT THEN
  S" \(" SYMBOL? IF
    EXPRESSION  S" \)" SYMBOL? 0= IF S" )" FAIL THEN  EXIT
  THEN
  S" a number or (" FAIL ;

: TERM ( -- n )
  FACTOR
  BEGIN  S" [*/]" OPERATOR?  WHILE
    FACTOR  SWAP [CHAR] * = IF * ELSE / THEN
  REPEAT ;

:NONAME ( -- n )
  TERM
  BEGIN  S" [-+]" OPERATOR?  WHILE
    TERM  SWAP [CHAR] + = IF + ELSE - THEN
  REPEAT ; IS EXPRESSION

: STATEMENT ( -- n )
  SRC SCAN-POS
  NAME? IF
    0 GROUP TARGET $!
    S" =" SYMBOL? IF  DROP EXPRESSION  DUP TARGET $@ VARIABLES TABLE!  EXIT  THEN
  THEN
  SRC SCAN-SEEK  EXPRESSION ;

: CALCULATE ( -- n )  STATEMENT  SKIP-SPACE SRC SCAN-END? 0= IF S" an operator" FAIL THEN ;

: CALC ( addr u -- )
  SCANNER TO SRC
  ['] CALCULATE CATCH  SRC FREE THROW
  DUP 1 = IF DROP ELSE THROW . THEN ;

: CALC-LINE ( addr u -- )  CALC CR ;
STDIN ' CALC-LINE EACH-LINE
```

Then pipe some lines into it:

```console
$ printf 'x = 6\nx * 7\n(x + 1) * (x - 1)\nwidth = 2 * (x + 1\n' | ians-forth calc.fth
6
42
35
Expected ) at column 19
```

Run without anything piped into it, it works out each line you type, until you press Ctrl+D.

## Making it your own

Here are a few ways to take the calculator further:

- Dividing by 0 stops the program with Forth's own error. Make `TERM` check for a 0 and call `FAIL` instead.
- Add `%` for the remainder, which goes with `*` and `/`, and which `MOD` works out.
- Add `^` for powers. It comes before `*`, so it needs a rule of its own between term and factor. `2 ^ 3 ^ 2` is `2 ^ 9`, so that rule reads its right-hand side by calling itself, rather than with a loop.
- Add functions such as `max(a, b)`. A name followed by `(` is a call, whose arguments are expressions with commas between them.
- Work in floats, reading numbers such as `1.5` with `>FLOAT` and working them out with `F+`, `F*` and the other float words.

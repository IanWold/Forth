In this tutorial, we'll write a calculator that works out expressions such as `2 + 3 * (4 - 1)`, multiplying before it adds, as arithmetic does, and that keeps values in variables. We'll read the text a token at a time with a scanner, and work out the value with a recursive-descent parser, where each rule of a grammar becomes a word. The same approach reads configuration files, small languages and data formats that one regular expression can't describe. It assumes you've read the [tutorial](Tutorial.md), and that you've met regular expressions, which the [Text guide](Text.md#matching-text) introduces.

You can type each piece at the prompt as you go, and try out each word once it's defined. The whole program is at the end, ready to save in a file.

## Scanners

A token is a piece of the text that means something on its own, such as a number, a name or a `+`. A scanner reads text a token at a time. `SCANNER` copies a string into a new scanner, which keeps a position in the text, starting at the beginning:

```forth
S" 12 + 34" SCANNER VALUE SRC
```

`SCAN?` checks whether a regular expression matches at the position. If it does, `SCAN?` leaves true and moves the position past the match, and `GROUP` gives the text of the match, as it does after `MATCH?`:

```forth
S" \d+" SRC SCAN? . 0 GROUP TYPE  \ -1 12
```

The position is now just after the `12`, at a space. Looking for digits again leaves false, because the match has to start right at the position, and the position stays where it was:

```forth
S" \d+" SRC SCAN? .  \ 0
```

A pattern that takes the spaces and the plus moves on to the `34`. A plain `+` in a regular expression means one or more of what comes before it, so `\+` is the pattern for the character itself. `SCAN-REST` leaves the text that the scanner hasn't reached yet:

```forth
S" \s*\+\s*" SRC SCAN? .  \ -1
SRC SCAN-REST TYPE  \ 34
```

`FREE` gives back the scanner once you've finished with it:

```forth
SRC FREE THROW
```

`MATCH?` on the rest of the text could do the same job. But it copies the whole of the rest for every token, so the time it takes grows with the square of the text's length. A scanner goes through the text once, and reads a megabyte of tokens in about a tenth of a second.

## Tokens

The calculator reads four kinds of token: numbers, names, operators and brackets. We'll give each kind a word of its own. They all read from whichever scanner is in `SRC`, so that the words of the parser don't have to pass it around.

An expression can have spaces wherever it likes, so each of these words skips spaces first, with `SKIP-SPACE`. `\s*` matches any number of spaces, none included, so it always matches, and the flag that `SCAN?` leaves isn't needed:

```forth
: SKIP-SPACE ( -- )  S" \s*" SRC SCAN? DROP ;
```

`NUMBER?` reads digits and turns them into a number with `S>N?`. It leaves the number under a true flag, or just false when the next token isn't a number. `DUP` keeps a copy of the flag for `IF` to use up. Inside the `IF`, `S>N?` leaves the number with a flag of its own, which `DROP` drops, since digits always make a number. Then `SWAP` puts the number under the flag that `SCAN?` left:

```forth
: NUMBER? ( -- n true | false )  SKIP-SPACE S" \d+" SRC SCAN? DUP IF 0 GROUP S>N? DROP SWAP THEN ;
```

Try it on a scanner that holds each kind of token, which we'll read to the end in the rest of this section:

```forth
S" 7 * (2 + x)" SCANNER TO SRC
NUMBER? . .  \ -1 7
NUMBER? .  \ 0
```

The second `NUMBER?` skipped the space and found a `*`, so it left false. Operators and brackets are single characters, and `SYMBOL?` reads one with the pattern it's given. Like `+`, the characters `*`, `(` and `)` mean something in a regular expression, so their patterns are `\*`, `\(` and `\)`:

```forth
: SYMBOL? ( addr u -- flag )  SKIP-SPACE SRC SCAN? ;
S" \*" SYMBOL? .  \ -1
S" \(" SYMBOL? .  \ -1
```

The parser needs to know which operator it read, to tell `+` from `-`, so `OPERATOR?` leaves the character under the flag. `0 GROUP DROP` leaves the address of the match, and `C@` fetches the character there. Its pattern is a choice of characters in square brackets, such as `[-+]`, and inside square brackets `+` and `*` are ordinary characters that don't need a backslash:

```forth
: OPERATOR? ( addr u -- char true | false )  SYMBOL? DUP IF 0 GROUP DROP C@ SWAP THEN ;
NUMBER? . .  \ -1 2
S" [-+]" OPERATOR? . EMIT  \ -1 +
```

A name starts with a letter and goes on with any letters, digits and underscores, which `\w` matches. `NAME?` leaves only a flag, and `0 GROUP` gives the name. Once the closing bracket has been read, `SCAN-END?` says that the scanner has reached the end of the text:

```forth
: NAME? ( -- flag )  SKIP-SPACE S" [a-z]\w*" SRC SCAN? ;
NAME? . 0 GROUP TYPE  \ -1 x
S" \)" SYMBOL? .  \ -1
SRC SCAN-END? .  \ -1
SRC FREE THROW
```

## The grammar

A grammar is a set of rules that say what the text can be. These are the calculator's rules, where `{ }` around something means any number of it, `|` separates choices, and the tokens are in quotes:

```
expression = term { ("+" | "-") term }
term       = factor { ("*" | "/") factor }
factor     = number | name | "-" factor | "(" expression ")"
```

An expression is terms joined by `+` and `-`, and a term is factors joined by `*` and `/`, so `2 + 3 * 4` is the term `2` plus the term `3 * 4`. That's how the grammar puts multiplication before addition. Brackets make a whole expression into a factor, so `(2 + 3) * 4` adds first.

Each rule becomes a word that reads what the rule describes and leaves its value. A factor can hold a whole expression in brackets, so the words call each other in a circle: `EXPRESSION` uses `TERM`, `TERM` uses `FACTOR`, and `FACTOR` uses `EXPRESSION`. That circle is the recursion in recursive descent.

Forth only finds words that are already defined, so one of them has to exist before its definition does. `DEFER` makes a word whose definition comes later, and `EXPRESSION` gets its definition once `TERM` exists:

```forth
DEFER EXPRESSION ( -- n )
```

When the text doesn't fit a rule, the word calls `FAIL`, which says what it expected and where. `SCAN-LINE` leaves the line and the column of the scanner's position, both counting from 1. The calculator reads one line at a time, so `FAIL` drops the line with `NIP` and prints the column. Then `THROW` leaves the parser with exception number 1, which tells the calculator later on that the message has already been printed:

```forth
: FAIL ( addr u -- )  ." Expected " TYPE ."  at column " SRC SCAN-LINE NIP . 1 THROW ;
```

Trying out each rule's word takes a scanner made from some text, and giving the scanner back afterwards. `TRY` does both around the word you give it, and prints the number that the word leaves. `'` leaves the execution token of the word after it, a number that stands for the word, and `EXECUTE` runs the word that an execution token stands for. `-ROT` tucks the execution token under the string while `SCANNER` uses the string:

```forth
: TRY ( addr u xt -- )  -ROT SCANNER TO SRC  EXECUTE .  SRC FREE THROW ;
```

`TRY` is only for trying the words out, and the finished calculator doesn't need it.

## Factors

A factor is a number, a name, a minus in front of another factor, or an expression in brackets. A name stands for a variable, and the table `VARIABLES` keeps the value of each one:

```forth
TABLE VALUE VARIABLES
```

`FACTOR` tries each kind of factor in turn, a line for each, and leaves the value of the first one that it finds:

```forth
: FACTOR ( -- n )
    NUMBER? IF EXIT THEN
    NAME? IF  0 GROUP VARIABLES TABLE@ DROP  EXIT THEN
    S" -" SYMBOL? IF  RECURSE NEGATE  EXIT THEN
    S" \(" SYMBOL? IF
        EXPRESSION  S" \)" SYMBOL? 0= IF S" )" FAIL THEN  EXIT
    THEN
    S" a number or (" FAIL ;
```

`EXIT` leaves the word straight away, so each line that finds its kind of factor leaves with its value, and the lines after it don't run. A number is its own value, so the first line has nothing to do once `IF` has taken the flag.

The second line looks the name up in `VARIABLES`. `TABLE@` leaves the value and a flag that says whether the table had one. For a name that hasn't been given a value, it leaves 0, so `DROP` drops the flag, and a variable is 0 until it's given a value.

The third line reads a minus, then the factor after it, and negates that. A word can't use its own name while it's being defined, so `RECURSE` calls `FACTOR` instead. The fourth line reads an expression in brackets, and calls `FAIL` when the closing bracket isn't there. If none of the lines find a factor, the last one fails.

Since the factor after a minus can be another minus, `--7` is 7. A name gives its variable's value, which `TABLE!` stores:

```forth
S" 42" ' FACTOR TRY  \ 42
S" -7" ' FACTOR TRY  \ -7
S" --7" ' FACTOR TRY  \ 7
S" width" ' FACTOR TRY  \ 0
5 S" width" VARIABLES TABLE!
S" width" ' FACTOR TRY  \ 5
```

We can't try a factor in brackets yet, since that has to wait until `EXPRESSION` has its definition.

## Terms

A term is factors joined by `*` and `/`. `TERM` reads a factor, and then, while the next token is one of those operators, reads another factor and works out the two:

```forth
: TERM ( -- n )
    FACTOR
    BEGIN  S" [*/]" OPERATOR?  WHILE
        FACTOR  SWAP [CHAR] * = IF * ELSE / THEN
    REPEAT ;
```

The value so far stays on the stack all through the loop. Each time round, `OPERATOR?` leaves the operator's character and a flag, and `WHILE` takes the flag. `FACTOR` leaves the next value, `SWAP` brings the character back to the top, and `[CHAR] * =` checks which operator it was. What `*` or `/` leaves is the value so far for the next time round. When the next token isn't `*` or `/`, `WHILE` leaves the loop, and the value so far is the term's value.

Each operator works on the value so far, so `8 / 2 / 2` works out from the left, as `(8 / 2) / 2`. And `TERM` stops at a `+`, leaving it for whichever word reads next:

```forth
S" 6 * 7" ' TERM TRY  \ 42
S" 8 / 2 / 2" ' TERM TRY  \ 2
S" 2 * 3 + 4" ' TERM TRY  \ 6
```

## Expressions

An expression is terms joined by `+` and `-`, so its word is `TERM` again, with terms in place of factors. `EXPRESSION` already exists, from `DEFER`, so its definition is made without a name. `:NONAME` starts a definition that has no name, and `;` leaves its execution token, which `IS` gives to `EXPRESSION` to run:

```forth
:NONAME ( -- n )
    TERM
    BEGIN  S" [-+]" OPERATOR?  WHILE
        TERM  SWAP [CHAR] + = IF + ELSE - THEN
    REPEAT ; IS EXPRESSION
```

To work out `2 + 3 * 4`, `EXPRESSION` calls `TERM`, which reads the 2 and stops at the `+`, as it did above. `EXPRESSION` reads the `+` and calls `TERM` again, which reads `3 * 4` and leaves 12. Then `+` adds the two terms:

```forth
S" 2 + 3 * 4" ' EXPRESSION TRY  \ 14
```

Now that the circle is closed, brackets work too. In `(2 + 3) * 4`, `FACTOR` reads the `(` and calls `EXPRESSION`, which reads `2 + 3` and stops at the `)`, since that isn't an operator. Then `FACTOR` reads the `)`, and `TERM` multiplies the 5 that it leaves by 4:

```forth
S" (2 + 3) * 4" ' EXPRESSION TRY  \ 20
S" -(2 + 3)" ' EXPRESSION TRY  \ -5
```

## Going back

`x = 6` gives the variable x a value. A statement like that and an expression can both start with a name, so the parser can't tell which it's reading until it has read the name and looked for an `=` after it. If there's no `=`, it goes back to before the name and reads an expression instead.

`SCAN-POS` leaves the scanner's position, and `SCAN-SEEK` moves the scanner back to it:

```forth
S" x + 1" SCANNER TO SRC
SRC SCAN-POS
NAME? . 0 GROUP TYPE  \ -1 x
SRC SCAN-SEEK
SRC SCAN-REST TYPE  \ x + 1
SRC FREE THROW
```

The string that `0 GROUP` leaves is temporary, and reading the expression would soon replace it. So we'll keep a copy of the name in `TARGET`, where `$!` stores it and `$@` gives it back:

```forth
VARIABLE TARGET
```

`STATEMENT` keeps the position on the stack while it looks for a name and an `=`. When it finds both, it doesn't need to go back, so `DROP` drops the position. Then it reads the expression, and stores its value under the name. `DUP` keeps a copy of the value, so that a statement leaves the value it gave the variable, and the calculator can print it. Otherwise, `SCAN-SEEK` goes back to the position, and the statement is read as an expression:

```forth
: STATEMENT ( -- n )
    SRC SCAN-POS
    NAME? IF
        0 GROUP TARGET $!
        S" =" SYMBOL? IF  DROP EXPRESSION  DUP TARGET $@ VARIABLES TABLE!  EXIT  THEN
    THEN
    SRC SCAN-SEEK  EXPRESSION ;
```

The first statement here gives y a value, and the second reads y as part of an expression:

```forth
S" y = 2 * 3" ' STATEMENT TRY  \ 6
S" y + 1" ' STATEMENT TRY  \ 7
```

## Putting it together

`CALCULATE` reads a statement, and then checks with `SCAN-END?` that the scanner has reached the end of the text, after any spaces. That way, anything left over, like the 3 in `2 3`, is an error rather than ignored:

```forth
: CALCULATE ( -- n )  STATEMENT  SKIP-SPACE SRC SCAN-END? 0= IF S" an operator" FAIL THEN ;
```

`CALC` works out a string and prints its value. It does what `TRY` does, but it also has to cope with `FAIL`, giving the scanner back even after an exception. `SCANNER-EXECUTE` makes a scanner from a string, runs a word with the scanner on top of the stack, and gives the scanner back when the word ends, whether it returns or throws. The word it runs is `CALCULATE-WITH`, which keeps the scanner in `SRC` and runs `CALCULATE` with `CATCH`. `CATCH` runs a word from its execution token, as `EXECUTE` does, but it stops any exception that the word throws. If the word finishes, `CATCH` leaves 0 on top of what the word left. If the word throws, `CATCH` puts the stack back as it was and leaves the exception's number. `[']` is the `'` to use inside a definition:

```forth
: CALCULATE-WITH ( scanner -- n 0 | error )  TO SRC  ['] CALCULATE CATCH ;
: CALC ( addr u -- )
    ['] CALCULATE-WITH SCANNER-EXECUTE
    DUP 1 = IF DROP ELSE THROW . THEN ;
```

Whichever happened, the scanner goes back once `CALCULATE-WITH` is done. A 1 comes from `FAIL`, which has already printed its message, so `CALC` drops it. Every other number goes to `THROW`. A 0 means nothing went wrong, so `THROW` does nothing with it, and `.` prints the value. Any other exception, such as the one `/` throws for dividing by 0, `THROW` passes on to whatever called `CALC`:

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
: OPERATOR? ( addr u -- char true | false )  SYMBOL? DUP IF 0 GROUP DROP C@ SWAP THEN ;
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

: CALCULATE-WITH ( scanner -- n 0 | error )  TO SRC  ['] CALCULATE CATCH ;
: CALC ( addr u -- )
    ['] CALCULATE-WITH SCANNER-EXECUTE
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

There's our calculator, brackets, variables, error messages and all. Run without anything piped into it, it works out each line you type, until you press Ctrl+D.

## Making it your own

Here are a few ways to take the calculator further:

- Dividing by 0 stops the program with Forth's own error. Make `TERM` check for a 0 and call `FAIL` instead.
- Add `%` for the remainder, which goes with `*` and `/`, and which `MOD` works out.
- Add `^` for powers. It comes before `*`, so it needs a rule of its own between term and factor. `2 ^ 3 ^ 2` is `2 ^ 9`, so that rule reads its right-hand side by calling itself, rather than with a loop.
- Add functions such as `max(a, b)`. A name followed by `(` is a call, whose arguments are expressions with commas between them.
- Work in floats, reading numbers such as `1.5` with `>FLOAT` and working them out with `F+`, `F*` and the other float words.

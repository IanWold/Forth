Forth doesn't mind where a line ends or how far it's indented, so two programs that do the same thing can look nothing alike, and a program that someone else wrote can take a while to find your way around. Idiomatic Ian's Forth is a series of guides about writing programs that read well, and that read like each other. This first one is about how source is laid out: where a definition breaks its lines, how control structures are indented, stack comments and other comments, blank lines, names, and how a project's files are laid out. It assumes you've read the [tutorial](Tutorial.md).

Each convention here is advice, with the reason for it and an example before and after, so you can see what it changes and decide for yourself. Nothing enforces them: the checker and `--check` warn about what a program does, never about how it's laid out, so a program laid out another way still runs and gets the same warnings. They're the conventions that Ian's Forth's own guides and examples follow, though, so code written with them looks like the code you'll read there.

## One line or several

A short definition goes on one line: its name, its stack comment, two spaces, and its code. Inside it, two spaces go between phrases, where a phrase is the few words that do one step. Here's one with single spaces throughout, where you have to work out the stack to see where one step ends and the next begins:

```forth
: .BOTH ( celsius -- ) DUP . ." C is " 9 * 5 / 32 + . ." F" ;
```

With two spaces after the stack comment and between the phrases, its two steps, printing the temperature in Celsius and printing it in Fahrenheit, stand apart:

```forth
: .BOTH ( celsius -- )  DUP . ." C is "  9 * 5 / 32 + . ." F" ;
20 .BOTH  \ 20 C is 68 F
```

When a definition no longer reads at a glance, break it into lines. This one prints a receipt, and on one line it's hard to see where each part of the receipt is printed:

```forth
: .RECEIPT ( loaves rolls -- ) ." Loaves: " OVER . CR ." Rolls: " DUP . CR ." Total: " SWAP 300 * SWAP 80 * + . CR ;
```

Broken into lines, the name and the stack comment stay on the first line, each step goes on a line of its own, and the semicolon ends the last line, as it ends a definition on one line. Since Forth doesn't mind where lines end, they're free to show the steps. I indent the steps four spaces, as Ian's Forth's guides and examples do:

```forth
: .RECEIPT ( loaves rolls -- )
    ." Loaves: " OVER . CR
    ." Rolls: " DUP . CR
    ." Total: " SWAP 300 *  SWAP 80 *  + . CR ;
2 3 .RECEIPT  \ Loaves: 2
\ Rolls: 3
\ Total: 840
```

There's no limit on how long a line or a definition can be. A definition that needs more than a few lines is usually doing more than one thing, though, and [Small Words](Factoring.md) is about splitting it up.

## Control structures

A short `IF`, loop or `CASE` stays on the line it's part of. When it's longer than that, its body goes on the lines after it, indented four spaces more than the line that opened it, and the word that closes it lines up with that line, so the indentation shows what runs inside the structure and what runs after it. In this one, every line after the first starts in the same column, so you can't see where the loop's body or the `IF` ends without reading every word:

```forth
: .LEVELS ( n -- )
    0 ?DO
    I 3 MOD 0= IF
    ." | "
    ELSE
    ." . "
    THEN
    LOOP ;
```

Indented, the loop's body sits under `?DO`, with `LOOP` back in line with it, and the `IF` turns out to be short enough for one line:

```forth
: .LEVELS ( n -- )
    0 ?DO
        I 3 MOD 0= IF  ." | "  ELSE  ." . "  THEN
    LOOP ;
7 .LEVELS  \ | . . | . . |
```

Inside a structure that holds several phrases, two spaces set its words apart from the phrases, as in `IF  ." | "  ELSE  ." . "  THEN`. One that holds a single phrase reads well enough with one, as in `0= IF DROP THEN`.

A loop whose test comes first keeps `BEGIN`, the test and `WHILE` on one line, with the body indented under it. When a loop does some work before its test, `BEGIN`, `WHILE` and `REPEAT` each start a line at the same depth instead, with the test just before `WHILE`, so that each part of the loop starts in the same column:

```forth
: .LIST ( n -- )
    1 BEGIN
        DUP 0 .R
    2DUP > WHILE
        ." , "  1+
    REPEAT 2DROP ;
4 .LIST  \ 1, 2, 3, 4
```

## Locals

A definition that breaks its lines puts its locals on the first line of its body, by themselves, so you've read their names before the code that uses them. Locals are written in lowercase, so they read apart from words, and they have the names that the stack comment gives the items they hold. In this one, the locals are in capitals and run straight into the code, so they look like more words:

```forth
: SPLIT-BILL ( total people tip -- share ) {: TOTAL PEOPLE TIP :} TOTAL TIP 100 */ TOTAL + PEOPLE / ;
```

On a line of their own and in lowercase, they're plainly names, and the arithmetic reads as what it does with the total, the people and the tip:

```forth
: SPLIT-BILL ( total people tip -- share )
    {: total people tip :}
    total tip 100 */  total +  people / ;
120 4 10 SPLIT-BILL .  \ 33
```

## Stack comments

Every colon definition has a stack comment, on the line with its name. It's written as the first line of each built-in word's help is: the items the word takes, then `--`, then the items it leaves, with the top of the stack last on each side. Without one, `HELP` can only say so:

```forth
: PER-HOUR  60 / ;
HELP PER-HOUR
\ : PER-HOUR  60 / ;
\ It has no stack comment.
```

With one, `HELP` shows it, along with what the checker found when it compared the comment with the code:

```forth
: PER-HOUR ( minutes -- hours )  60 / ;
HELP PER-HOUR
\ : PER-HOUR ( minutes -- hours )  60 / ;
\ Its stack comment agrees with its code.
```

The comment is there for three readers. The checker compares it with the code and warns when they disagree, `HELP` shows it with what the checker found, and someone reading the program can follow the data from word to word without reading each body.

An item can be a kind, such as `n`, `u`, `flag`, `xt` or `fileid`, or a name of your own, which says more when the item is a number that means something, as `minutes` does. [Design Principles](Design.md#comments-and-contracts) lists the kinds. Two items of the same kind get digits, as in `n1 n2`. A string takes two items, so it's `addr u`. Give a string a name of its own, and the checker counts it as one item and warns:

```forth
: GREET ( name -- )  ." Hello, " TYPE ;
\ Warning: GREET says ( name -- ) but takes 2 items and leaves none.
```

Written as `addr u`, the comment agrees with the code, and there's no warning:

```forth
: GREET ( addr u -- )  ." Hello, " TYPE ;
S" Ada" GREET  \ Hello, Ada
```

Items on the floating-point stack go in a group of their own after `F:`, as in `( F: r1 -- r2 )`, text that the word reads after it goes in quotes, as in `( "name" -- )`, and a word that takes and leaves nothing has `( -- )`.

## Comments that say why

A word's name and its stack comment say what it does, so a comment that says it again is one more thing to keep up to date, and it's the first thing to go out of date. Save comments for what the code can't say: where a number comes from, why things happen in an order that matters, or why the obvious way doesn't work. A comment goes on a line of its own, above the code it's about and indented with it, so you read it just before the code it explains. Here are two versions of the same word, one with a comment that says what the code does, and one with a comment that says where its numbers come from. Save them as `sensor-before.fth` and `sensor.fth`:

```forth sensor-before.fth
\ Divides the reading by 16 and takes away 40.
: CELSIUS ( raw -- celsius )
    16 / 40 - ;
```

```forth sensor.fth
: CELSIUS ( raw -- celsius )
    \ The sensor's datasheet gives the temperature as raw / 16 - 40.
    16 / 40 - ;
```

They do the same thing, but only the second tells a reader where to check the numbers:

```forth
INCLUDE sensor-before.fth
1000 CELSIUS .  \ 22
INCLUDE sensor.fth
1000 CELSIUS .  \ 22
```

A package's public words are different, since the people who use them read their help rather than their code. Each one has `\G` lines after it, which `HELP` shows, and they say what the word does, as [Word Lists and Packages](WordLists.md) shows.

## Blank lines and order

A file starts with what it `REQUIRE`s, so you can see what it depends on before you read any of it, then its constants, variables, values and exceptions, and then its definitions, each after the words it uses, as Forth needs. Definitions that go together sit together, a blank line separates one group from the next, and a definition that takes several lines has a blank line before and after it. A definition never has a blank line inside it, since one that needs a gap to be read has become several words. This scoreboard has its definitions in no particular order, with a gap in the middle of `LEADER`:

```forth
VARIABLE HOME-POINTS
: SCORE-HOME ( n -- )  HOME-POINTS +! ;
VARIABLE AWAY-POINTS

: SCORE-AWAY ( n -- )  AWAY-POINTS +! ;
: LEADER ( -- addr u )
    HOME-POINTS @ AWAY-POINTS @  2DUP = IF  2DROP S" level"  EXIT  THEN

    > IF  S" home"  ELSE  S" away"  THEN ;
: .SCORE ( -- )  HOME-POINTS @ .  ." - "  AWAY-POINTS @ . ;
: NEW-GAME ( -- )  0 HOME-POINTS !  0 AWAY-POINTS ! ;
```

In order, the variables come first, then the words that change them, then `LEADER` with a blank line on each side, and the word that prints the score last:

```forth
VARIABLE HOME-POINTS
VARIABLE AWAY-POINTS

: NEW-GAME ( -- )  0 HOME-POINTS !  0 AWAY-POINTS ! ;
: SCORE-HOME ( n -- )  HOME-POINTS +! ;
: SCORE-AWAY ( n -- )  AWAY-POINTS +! ;

: LEADER ( -- addr u )
    HOME-POINTS @ AWAY-POINTS @  2DUP = IF  2DROP S" level"  EXIT  THEN
    > IF  S" home"  ELSE  S" away"  THEN ;

: .SCORE ( -- )  HOME-POINTS @ .  ." - "  AWAY-POINTS @ . ;
NEW-GAME  3 SCORE-HOME  7 SCORE-AWAY  .SCORE LEADER TYPE  \ 3 - 7 away
```

## Names

Names are written in capitals, as the built-in words are in their help and in these guides, with a hyphen between the words of a name. Forth doesn't mind case, so this is only for readers, but capitals keep a program's words looking like the words they're built from, and leave lowercase for locals.

A word that does the same kind of thing as a built-in word takes the same prefix or suffix, so its name says how to use it. A word that leaves a flag ends in `?`, a word that prints starts with `.`, a conversion has `>` in it, a word that runs an xt on each item starts with `EACH-`, a word that runs an xt with something set up around it ends in `-EXECUTE`, and a string variable starts with `$`. [Design Principles](Design.md#names) has the whole list. These names say what the words do, but not in the built-in words' terms:

```forth
: CHECK-EMPTY ( addr u -- flag )  NIP 0= ;
: PRINT-TOTAL ( n -- )  ." Total: " . ;
: CONVERT-TO-INCHES ( mm -- in )  10 * 254 / ;
```

Named the way the built-in words are, they're shorter, and if you know what `?`, `.` and `>` mean, you know how to use each one without reading it:

```forth
: EMPTY? ( addr u -- flag )  NIP 0= ;
: .TOTAL ( n -- )  ." Total: " . ;
: MM>INCHES ( mm -- in )  10 * 254 / ;
S" " EMPTY? .  \ -1
42 .TOTAL  \ Total: 42
254 MM>INCHES .  \ 10
```

I name a structure's fields for the structure and the field, with a dot between them, as `POINT.X` is in `FIELD:`'s help and `p.x` is in the standard's own examples. Then two structures with a field of the same name don't clash, and a field reads as part of its structure. A `>` in place of the dot, as in `READING>TIME`, would read wrongly, since in a name it means a conversion, as in `MM>INCHES`. These fields could belong to anything:

```forth
BEGIN-STRUCTURE READING
    FIELD: WHEN
    FIELD: HUM
END-STRUCTURE
```

Named for their structure, each one says whose it is:

```forth
BEGIN-STRUCTURE READING
    FIELD: READING.TIME
    FIELD: READING.HUMIDITY
END-STRUCTURE
```

An exception is named for what went wrong, as `SILENT` and `GARBLED` are for a station that stops answering or answers with nonsense. A variable or a value is named for what it holds. A word is named for what it does for whoever calls it, rather than for how it does it, so a word that finds a customer is `FIND-CUSTOMER` whether it reads a file or asks a database.

A name that a built-in word already has gets a warning, as the [tutorial](Tutorial.md#defining-words) shows, since the words defined before yours, and every package, keep using the built-in one. Pick another name.

## A project's files

A program in more than one file is a project: a folder with a `project.fth`, whose first line is a comment that says what the program is, so that whoever opens the folder knows before reading any code, then `MAIN` with the name of its main file, and `DEPENDS` for each package it uses. Here's a small one, which works out the tip on a bill:

```forth tip/project.fth
\ Works out the tip on a bill
MAIN tip.fth
```

The main file is named after the program. It's the only file that does anything when it loads: it declares the program's options, reads them, and runs the program's word. The other files hold the definitions, and each one `REQUIRE`s what it uses itself, rather than counting on the main file to have loaded it first:

```forth tip/bill.fth
: TIP ( cents percent -- cents )  100 */ ;
: .TIP ( cents percent -- )  ." Tip: " TIP . CR ;
```

```forth tip/tip.fth
REQUIRE bill.fth

S" The bill, in cents" 0 S" -b --bill" NUMBER-OPTION BILL
S" The tip, in percent" 15 S" -t --tip" NUMBER-OPTION PERCENT
PARSE-OPTIONS

BILL PERCENT .TIP
```

Tests go in a folder called `tests`, with a file for each file they test, named after it, as `bill-test.fth` is for `bill.fth`. A test file can `REQUIRE` any file but the main one and get only definitions, which it couldn't if those definitions were in the main file, since loading it runs the program:

```forth tip/tests/bill-test.fth
REQUIRE ../bill.fth

TESTING TIP
T{ 4000 15 TIP -> 600 }T
T{ 4000 0 TIP -> 0 }T
```

```console
$ cd tip
$ ians-forth tip.fth --bill 4000
Tip: 600
$ ians-forth --test tests/*.fth
2 tests passed.
```

Both tests pass, and since `bill-test.fth` only `REQUIRE`s `bill.fth`, running them never reads an option or prints a tip.

A `README.md` beside `project.fth` says what the program does and how to run, test and build it. The [weather station](https://github.com/IanWold/Forth/tree/main/Examples/weather) in Examples is laid out this way, with a file for the station, one for the task that samples it, the program itself, and their tests.

A package is laid out the same way, with its main file named after the package, and its project file saying which version of Ian's Forth it needs, as the [package tutorial](WritePackage.md) shows.

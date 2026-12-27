This tutorial starts at the prompt and ends with a program in a file, introducing Forth along the way. It assumes you've [installed Ian's Forth](GetStarted.md), but not that you've used Forth before.

## The prompt

Run `ians-forth` with nothing after it to start a prompt:

```
$ ians-forth
```

Type a line of Forth after the `||>` and press Enter. Ian's Forth runs the line and prints whatever it was asked to print underneath, lined up with what you typed, and then waits for the next line:

```prompt
||> 2 3 + .
    5
<0>
||>
```

You typed `2 3 + .`, which added 2 and 3 and printed the answer. To leave, type `bye` or `exit`, or press Ctrl+D.

The arrow keys move along the line as you type, and Up brings back the lines you've typed before, so you can run one again or fix a mistake in it.

Ian's Forth colors the line as you type. Numbers, text in quotes, comments and words like `IF` and `:` each get their own color, and a word it doesn't know is white on red, so you can spot a typo before you press Enter. Under the line, it shows what the word you're on does, which goes away when you press Enter:

```
||> 1 2 SWAP
    SWAP ( x1 x2 -- x2 x1 )  Swaps the top two items on the stack.
```

The colors come from the Monokai theme, which is made for a dark background. If your terminal has a light background, set the `IANS_FORTH_THEME` environment variable to `terminal`, and Ian's Forth uses your terminal's own colors instead. If you'd rather not have colors at all, set the `NO_COLOR` environment variable.

From here on, each example is written on one line, with what it prints after a backslash:

```forth
2 3 + .  \ 5
```

A backslash starts a comment in Forth, so you can paste the examples into the prompt as they are.

## The stack

Forth keeps the numbers it's working with on a stack. A number you type goes on top of the stack, and a word like `+` or `.` takes the numbers it needs off the top and puts its results back. In `2 3 + .`, the 2 and the 3 go on the stack, `+` replaces them with 5, and `.` takes the 5 off and prints it.

Forth splits a line only at spaces, so every number and word needs a space around it. `2 3+` doesn't work, because Forth reads `3+` as one word, and there's no word by that name.

`.S` prints everything on the stack without removing any of it. The number of items comes first, and the top of the stack is on the right:

```forth
1 2 3 .S  \ <3> 1 2 3
. . .  \ 3 2 1
```

The stack stays as you left it from one line to the next. After every line, Ian's Forth shows what's on it the same way `.S` does, even when it's empty, so you can always see where you are:

```prompt
||> 1 2 3
<3> 1 2 3
||> . . .
    3 2 1
<0>
||>
```

The count starts at the left edge, and with colors on each item is shaded, so the stack stands apart from what your program printed. When the stack gets deep, it only shows the items nearest the top.

Arithmetic works just like `+`. Each operator takes the two numbers below it, so there are no parentheses or rules of precedence: things happen in the order you write them.

```forth
2 3 4 + * .  \ 14
10 3 - .  \ 7
7 2 / .  \ 3
7 2 MOD .  \ 1
```

Numbers are 64-bit integers, and division rounds toward zero, so `-7 2 /` gives -3.

Some words do nothing but rearrange the stack. Here is what each one does, written the way Forth programmers usually write it: the stack before is on the left of the dashes, the stack after is on the right, and the top of the stack is the last item on each side.

```
DUP   ( x -- x x )
DROP  ( x -- )
SWAP  ( x1 x2 -- x2 x1 )
OVER  ( x1 x2 -- x1 x2 x1 )
ROT   ( x1 x2 x3 -- x2 x3 x1 )
```

Try them with `.S` to see what they do, and use `CLEAR` to empty the stack when you want to start again:

```forth
1 2 3 ROT .S  \ <3> 2 3 1
CLEAR .S  \ <0>
```

Words are case-insensitive, so `clear` works as well as `CLEAR`. This tutorial writes them in capitals so they stand out.

When something goes wrong, Ian's Forth prints what happened in red and empties the stack:

```forth
1 2 FROB  \ FROB: Unable to recognize word.
.S  \ <0>
.  \ .: Requires 1 value on the stack.
```

## Getting help

Every word built into Ian's Forth comes with its own explanation, so you never have to leave the prompt to look one up. Type `HELP` and then the word:

```prompt
||> HELP SWAP
    SWAP ( x1 x2 -- x2 x1 )

    Swaps the top two items on the stack.

        1 2 SWAP .S  \ <2> 2 1

    Use it when two items are in the wrong order for the next word.
    This subtracts a number from 100, so it has to put the 100 underneath:

        : REMAINING ( n -- n )  100 SWAP - ;
        30 REMAINING .  \ 70

    See also: ROT, 2SWAP
<0>
```

The first line is the word's stack effect, written as above. The names say what kind of item each one is, like `n` for a number or `addr` for an address, and `HELP HELP` lists them all. Built-in words always give the same kind of item the same name, and [Design Principles](Design.md) has the whole notation. Every example in these explanations is run by Ian's Forth's tests, so they show what really gets printed.

You can get the same explanation from the command line:

```sh
ians-forth --help swap
```

Put quotes around a name with characters that mean something to your shell, as in `ians-forth --help '>R'`.

When you're not sure what a word is called, `--search` looks for it by what it does, and lists the words that fit, best first:

```console
$ ians-forth --search square root | head -1
SQRT ( F: r1 -- r2 )  Leaves the square root of a floating-point number.
```

Tab finishes the name of a word that you've started typing. When more than one word fits, it shows them in a menu under the line, with their stack effects:

```
||> 2D
      2DROP  ( x1 x2 -- )
      2DUP   ( x1 x2 -- x1 x2 x1 x2 )
```

Press Tab again, or use the arrow keys, to pick one, and then carry on typing. Typing more narrows the menu down, and Escape puts back what you'd typed.

`WORDS` prints the name of every word you can use, and the [reference](https://ian.wold.guru/Forth/reference.html) has all of their explanations. `HELP` isn't part of standard Forth, so other Forths may not have it.

## Defining words

A Forth program is made of new words built from old ones. A colon starts a definition, followed by the new word's name, then the words it runs, then a semicolon to end it:

```forth
: SQUARE ( n -- n*n )  DUP * ;
7 SQUARE .  \ 49
```

Forth ignores anything in parentheses, so `( n -- n*n )` is a comment. Most definitions start with one like it, written the same way as the stack effects that `HELP` shows, to say what the word does to the stack.

A word you've defined works just like a built-in one, so the next definition can use it:

```forth
: CUBE ( n -- n*n*n )  DUP SQUARE * ;
3 CUBE .  \ 27
```

A definition can also run over several lines, since Ian's Forth keeps reading until it sees the semicolon. Until then, the prompt is `...` instead of `||>`, and the line under it says which definition you're in:

```
||> : CUBE ( n -- n*n*n )
...
    Inside : CUBE
```

If you change your mind halfway through, Ctrl+C abandons the definition.

`HELP` shows how you defined a word, and says whether its stack comment agrees with its code, which the next part explains:

```forth
HELP SQUARE
\ : SQUARE ( n -- n*n )  DUP * ;
\ Its stack comment agrees with its code.
```

`SEE` shows just the definition.

Defining a word again replaces it in everything you type afterwards, but words you defined before that keep using the old one.

Ian's Forth has words of its own with common names, and it warns you when a definition replaces one of them, since that's usually a clash of names rather than what you meant:

```forth
: TABLE ( -- )  ." Name  Score" CR ;
\ Warning: TABLE replaces a built-in word.
```

Pick another name, such as `HEADINGS`, unless you meant to replace it.

Ian's Forth also compares each stack comment with what the definition's code does, and warns you when they don't agree, which usually means something is missing:

```forth
: TWICE ( n -- n*2 )  DUP 2 ;
\ Warning: TWICE says ( n -- n*2 ) but leaves 3 items.
```

The warning doesn't stop you from using the word, and `0 WARNINGS !` turns warnings off. `HELP WARNINGS` explains what they check.

`HELP` says what the checker found, too, so you can see it later:

```forth
HELP TWICE
\ : TWICE ( n -- n*2 )  DUP 2 ;
\ Its stack comment says it leaves 1 item, but its code leaves 3.
```

The checker counts items, so a comment that agrees has the right number of them, which doesn't prove the word is right. When the checker can't count them, as for a word that runs another word with `EXECUTE`, `HELP` says the stack comment couldn't be checked, and for a word without one, it says that it has no stack comment.

## Making decisions

Comparison words leave a flag on the stack: -1 for true, or 0 for false.

```forth
3 4 < .  \ -1
4 3 < .  \ 0
5 5 = .  \ -1
```

`IF` takes a flag, and runs the words after it only if the flag is true. `ELSE` is optional, and `THEN` marks the end, which reads oddly at first if you know other languages:

```forth
: PARITY ( n -- )  2 MOD 0= IF ." even" ELSE ." odd" THEN ;
4 PARITY  \ even
7 PARITY  \ odd
```

`0=` is true if the number is 0, and `."` prints the text after it, up to the next quotation mark.

`IF` and the loops below only work inside a definition, so typing them straight into the prompt gives an error.

## Loops

`DO` and `LOOP` count from one number up to another, not including the last. `DO` takes the limit and then the starting count, and `I` puts the current count on the stack:

```forth
: STARS ( n -- )  0 DO ." *" LOOP ;
5 STARS  \ *****

: COUNT-UP ( n -- )  1+ 1 DO I . LOOP ;
5 COUNT-UP  \ 1 2 3 4 5
```

`BEGIN` and `UNTIL` repeat the words between them until there's a true flag at `UNTIL`. This one prints the number, takes 1 from it, and stops when it reaches 0:

```forth
: COUNTDOWN ( n -- )  BEGIN DUP . 1- DUP 0= UNTIL DROP ;
3 COUNTDOWN  \ 3 2 1
```

If a loop never stops, such as `0 COUNTDOWN`, press Ctrl+C to stop it. Everything you've defined stays defined.

## Variables and constants

The stack is usually all you need, but a variable holds a number until you change it. The variable's name puts its address on the stack, `!` stores a number at an address, `@` fetches it, and `+!` adds to it:

```forth
VARIABLE SCORE
10 SCORE !
SCORE @ .  \ 10
5 SCORE +!
SCORE @ .  \ 15
```

A constant gives a name to a number that doesn't change:

```forth
7 CONSTANT DAYS-PER-WEEK
DAYS-PER-WEEK 52 * .  \ 364
```

## Floating-point numbers

Numbers with fractions live on a separate stack, and the words that work with them start with F. To type one, give it an exponent with an E, as in `1.5E` or `2E`:

```forth
1.5E 2E F* F.  \ 3.
2E FSQRT F.  \ 1.4142135623731
```

Without the E, `1.5` is a double-cell integer, which takes up two places on the ordinary stack. That's what the Forth standard asks for, but it's rarely what you meant:

```forth
1.5 .S  \ <2> 15 0
```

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

`ROW` prints the first five multiples of a number, each one right-aligned in four columns by `.R`, and `CR` starts a new line. `TIMES-TABLE` runs `ROW` for each number from 1 to 5. Only the last line does anything you can see, because everything above it is definitions.

Give the file to `ians-forth` to run it:

```console
$ ians-forth table.fth
   1   2   3   4   5
   2   4   6   8  10
   3   6   9  12  15
   4   8  12  16  20
   5  10  15  20  25
```

Ian's Forth runs a file as if you'd typed it at the prompt, and stops at the end. One difference is that a comment in parentheses can run over several lines in a file, while at the prompt it ends with the line.

When there's an error, Ian's Forth says which file, line and column it was on, and stops with an exit code of 1. If `DUP` were misspelled as `DPU`:

```
$ ians-forth table.fth
table.fth:4:13: error: DPU: Unable to recognize word. [-13]
```

The number in brackets is the error's code, and [Finding mistakes](#finding-mistakes) has more on reading errors.

Give more than one file to run them in order, so that each can use the words the ones before it defined:

```sh
ians-forth library.fth program.fth
```

A file can also run another file with `INCLUDE library.fth`, which looks for it next to the file that includes it.

## Programs that take arguments

A program can read what comes after its file on the command line. `NEXT-ARG` takes the next argument and leaves it as a string, or leaves `0 0` when there aren't any left. Save this as `greet.fth`:

```forth greet.fth
#!/usr/bin/env ians-forth
: GREET ( -- )
    BEGIN  NEXT-ARG DUP WHILE  ." Hello, " TYPE ." !" CR  REPEAT
    2DROP ;

GREET
```

```console
$ ians-forth greet.fth Ada Grace
Hello, Ada!
Hello, Grace!
```

Ian's Forth runs any arguments that are left when a program ends as programs too, which is how `ians-forth library.fth program.fth` works. So a program should use up all of the arguments that are meant for it.

Ian's Forth skips the first line of a file if it starts with `#!`. On Linux and macOS, that line lets you run the file like any other command, once you've made it executable:

```console
$ chmod +x greet.fth
$ ./greet.fth Ada
Hello, Ada!
```

## Files and the prompt together

`INCLUDE` works at the prompt too, and that's the best way to work on a program. It runs the file and leaves all of the file's words defined, so you can try them out:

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

Keep the file open in your editor, and `INCLUDE` it again whenever you change it.

## Finding mistakes

When a line you've typed at the prompt fails, Ian's Forth marks the word that failed:

```prompt
||> 1 2 + + .
          ^
    +: Requires 2 values on the stack.
<0>
```

When it's a word that Ian's Forth doesn't know, it also suggests words with a similar name:

```prompt
||> 5 SQAURE .
      ^^^^^^
    SQAURE: Unable to recognize word.
    Did you mean SQUARE?
<0>
```

In a file, an error starts with the file, line and column that Ian's Forth was reading. When it happened inside words that you defined, a line under it for each of them says where it was in that word, starting with the innermost. Save this as `average.fth`:

```forth average.fth
: AVERAGE ( sum count -- n )  / ;
: REPORT ( sum count -- )  AVERAGE ." Average: " . CR ;
120 4 REPORT
75 0 REPORT
```

```console
$ ians-forth average.fth
Average: 30
average.fth:4:6: error: /: Division by zero. [-10]
  at AVERAGE (average.fth:1:31)
  at REPORT (average.fth:2:28)
```

Ian's Forth was reading the second `REPORT`, which ran `AVERAGE` on line 2, which ran `/` on line 1, and that's what failed. Editors such as VS Code and CI systems such as GitHub Actions understand this form, so they can take you to each place.

At the prompt, the words that an error passed through come before it instead, as in `REPORT: AVERAGE: /: Division by zero.`, followed by the same `at` lines for the words that came from files.

Run a program with `--debug`, as in `ians-forth --debug average.fth`, and when an error isn't caught, it stops at a prompt rather than ending, with its words defined and its stacks as they were, so you can look around and try its words out. The [guide to finding bugs](Debugging.md) shows it at work.

When a word doesn't do what you expect, there are two ways to watch it work.

`~~` prints where it is and everything on the stack when your program gets to it, and then carries on as if it wasn't there. Put it in a definition wherever you want to look:

```
||> : AVERAGE ( n1 n2 -- n3 )  + ~~ 2 / ;
<0>
||> 10 20 AVERAGE .
    Line 1: <1> 30
    15
<0>
```

At the prompt, it counts the lines that you've typed since Ian's Forth started. In a file, it shows the file and the line number instead, as in `average.fth:3`.

`DBG` runs a word one step at a time. Before each step, it shows what's on the stack and the rest of the line that's about to run, and then waits for you to type a line. An empty line runs the next step, and `i` goes into the next word if it's one that you defined, so you can step through that too:

```prompt
||> 3 DBG CUBE
    Enter: next, I: into, O: out, C: continue, Q: quit, or type words to run them
    : CUBE
    <1> 3 | DUP SQUARE * ;
||>
    <2> 3 3 | SQUARE * ;
||> i
      : SQUARE
      <2> 3 3 | DUP * ;
||>
      <3> 3 3 3 | * ;
||>
      <2> 3 9 | ;
    <2> 3 9 | * ;
||>
    <1> 27 | ;
<1> 27
```

`o` finishes the word that you're in, `c` runs everything that's left, and `q` stops and leaves the stack as it is. Any other line runs as Forth, with the stack as it is at that step, so `.S` shows it and `DROP 5` changes what the next step gets. If the line fails, the stack goes back to how it was, and you're still at the same step.

To stop partway through a program, rather than at the start of a word, put `BREAK:` in a definition where you want it to stop. When the program gets there, it says where it stopped, and steps through the rest of the definition as `DBG` does:

```prompt
||> : CUBE ( n -- n*n*n )  DUP BREAK: SQUARE * ;
<0>
||> 3 CUBE .
    Stopped at BREAK: in CUBE. Other tasks wait until you carry on.
    Enter: next, I: into, O: out, C: continue, Q: quit, or type words to run them
    <2> 3 3 | SQUARE * ;
||> c
    27
<0>
```

`c` carries on until the program gets to a `BREAK:` again. It stops at the prompt, and in a program run from a file when its input and output are a terminal, or when it's run with `--debug`. Anywhere else, such as in a pipeline, it does nothing, so a program that still has one in it runs as usual.

Once a program spreads over a few files, `LOCATE SQUARE` shows the file and the line where `SQUARE` was defined, along with its definition, and `WHERE SQUARE` lists each line of your definitions that uses it. `EDIT SQUARE` opens the file in your text editor at that line, and your changes take effect when you `INCLUDE` the file again.

When a program is slower than you'd like, `PROFILE` runs a word and then shows how many times each word that you defined was used, how long it spent working, and how long it spent waiting, with the one that worked longest first:

```
||> : SQUARES ( -- )  1000 0 DO I SQUARE DROP LOOP ;
<0>
||> ' SQUARES PROFILE
    Calls  Working  Waiting  Word
        1   131 µs           SQUARES
     1000  65.7 µs           SQUARE
<0>
```

Waiting is blank here, since neither word waited, as `MS` or a channel would make it. `ians-forth --profile` runs a whole program this way, as the [guide to finding bugs](Debugging.md#finding-whats-slow) shows.

`BENCH` runs a word many times and prints its average and fastest times, so `100 ' SQUARES BENCH` is a quick way to compare two ways of writing `SQUARES`.

## Tasks

A task runs a word while the rest of your program carries on. Tasks take turns: each one runs until it waits, as `MS` does, or gives the others a turn with `PAUSE`, and then the next task carries on from where it left off.

Making a task takes three steps. `TASK` names it and `CONSTRUCT` gets it ready:

```forth
TASK CLOCK
CLOCK CONSTRUCT
: TICKS ( -- )  4 1 DO ." Tick " I . CR 1000 MS LOOP ;
```

Then `START-TASK` gives it a word to run. At the prompt, tasks take their turns while Ian's Forth waits for you to type, so once `CLOCK` has started, it prints a line every second above the line that you're typing, and you can carry on in the meantime:

```
||> ' TICKS CLOCK START-TASK
    Tick 1
    Tick 2
<0>
||> 2 3 + .
    5
    Tick 3
<0>
||>
```

A task that never waits never lets the others have a turn, so put `PAUSE` in any long loop. If a task gets stuck anyway, press Ctrl+C at the prompt to stop it.

`STOP` makes a task wait until another task wakes it with `AWAKEN`. The task that runs the prompt is called `OPERATOR`, so another task can use `OPERATOR AWAKEN` to tell it that a job is done. `JOIN` waits for a task's word to finish, and throws the exception that stopped it, if one did, and `KILL` cancels a task. When a program's file ends, Ian's Forth waits for its tasks before it leaves. The [reference](https://ian.wold.guru/Forth/reference.html) has the rest of the task words, such as `GET` and `RELEASE` for keeping tasks out of each other's way.

`.TASKS` lists the tasks, with what each one is doing, and what it's waiting for if it's waiting, which is the place to start when a program with tasks seems stuck:

```
||> .TASKS
    OPERATOR  running
    CLOCK     waiting  waits in MS, 399 ms left
<0>
```

Tasks pass work to each other through channels. `CHANNEL` makes one that holds as many items as you say. `SEND` puts a number in, and `RECEIVE` takes the next one out with a true flag. `RECEIVE` waits while the channel is empty and `SEND` waits while it's full, and the other tasks take turns in the meantime. `SEND$` and `RECEIVE$` pass a copy of a string, which `RECEIVE$` leaves in memory that you give back with `FREE`.

Here two tasks fetch web pages at the same time. Each one takes an address from one channel, fetches the page with `HTTP-GET`, and sends the page back through another channel:

```forth
REQUIRE net
ALSO NET
2 CHANNEL VALUE ADDRESSES
2 CHANNEL VALUE PAGES
: FETCH ( -- )  ADDRESSES RECEIVE$ DROP  OVER FREE-LATER DROP  HTTP-GET DROP  OVER FREE-LATER DROP  PAGES SEND$ ;
TASK FETCHER-1  FETCHER-1 CONSTRUCT  ' FETCH FETCHER-1 START-TASK
TASK FETCHER-2  FETCHER-2 CONSTRUCT  ' FETCH FETCHER-2 START-TASK
S" http://localhost:8765/slow" ADDRESSES SEND$
S" http://localhost:8765/hello" ADDRESSES SEND$
: SHOW-PAGE ( -- )  PAGES RECEIVE$ DROP  2DUP TYPE CR  DROP FREE THROW ;
SHOW-PAGE SHOW-PAGE  \ Hello, world!
\ Done
```

`REQUIRE net` loads `HTTP-GET` from a package that comes with Ian's Forth, and `ALSO NET` makes the networking words available. The addresses belong to a test server that Ian's Forth's tests start, as in the [networking guide](Networking.md), so put real ones in their place to try it. The page at `/slow` takes two seconds, so the page from `/hello` arrives first, although it was asked for second, because both tasks wait at the same time.

`HTTP-GET` leaves the page in memory that you give back with `FREE` too. `FREE-LATER` gives back a string's memory when the task's word ends, rather than straight away, so `FETCH` uses it as soon as it has each string, and the address is given back even if `HTTP-GET` throws an exception because the server can't be reached. It leaves a number for what it registered, which `FETCH` drops, since it has no other use for it. The [memory guide](Memory.md) has more on how long things last.

`CLOSE-CHANNEL` tells the tasks that receive that nothing more is coming, and `WAIT-CHANNELS` waits, with a time limit, for whichever of several channels has something first. The [tasks guide](Tasks.md) has more: starting tasks with values on their stacks, groups that wait for every task a word starts, what happens when a task fails or is cancelled, and a pool of workers.

## Where to go next

- `WORDS` and `HELP` at the prompt, or the [reference](https://ian.wold.guru/Forth/reference.html), for everything Ian's Forth can do.
- The [guides](Guides.md), for scripts and command-line tools, text and data, networking, colors and pictures in the terminal, and a game to build.
- [Starting FORTH](https://www.forth.com/starting-forth/) by Leo Brodie, a classic introduction to the language.
- The [Forth 2012 standard](https://forth-standard.org/standard/index), which Ian's Forth follows, for the exact details of every standard word.

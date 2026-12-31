This is the first part of Learning Forth, a tutorial in nine parts for someone who programs in another language and hasn't used Forth. Forth works differently from most languages, so the first two parts are about how it works, the next five are about writing it well, the eighth builds a whole program, and the last says where to go from there. Each part is meant for one sitting, and ends with an exercise or two, with a solution you can open once you've tried.

This part is about the model itself: a program is words that run in order, they pass values to each other on a stack, every word lives in the dictionary, and a stack effect says what a word does to the stack. It starts where the [Install](Install.md) page leaves off, so install Ian's Forth and try the first session there before this.

## The prompt

Most of the examples in Learning Forth run at the prompt, which `ians-forth` starts when there's nothing after it. You typed a sum there on the Install page, and the prompt printed the answer under it, lined up with what was typed, and then showed what was left on the stack:

```prompt
||> 2 3 + .
    5
<0>
```

From here on, most examples are written on one line, with what they print after a backslash:

```forth
2 3 + .  \ 5
```

A backslash starts a comment in Forth, so you can paste the examples into the prompt as they are.

Ian's Forth colors the line as you type. Numbers, text in quotes, comments and words like `IF` and `:` each get their own color, and a word it doesn't know is white on red, so you can spot a typo before you press Enter. Under the line, it shows what the word you're on does, which goes away when you press Enter:

```
||> 1 2 SWAP
    SWAP ( x1 x2 -- x2 x1 )  Swaps the top two items on the stack.
```

The colors are made for a dark background, and [the command line's environment variables](CommandLine.md#environment-variables) change them for a light one or turn them off. The arrow keys move along the line, Up brings back the lines you've typed before, so you can run one again or fix a mistake in it, and Ctrl+C abandons the line you're typing.

## Words run in order

Forth reads a line from left to right, a word at a time, and a word is anything between spaces. A number goes on the stack, and any other word runs. That's all there is to how a line is read: `2 3 + .` is four words, run one after the other, and there's no grammar that groups them into an expression first.

So Forth splits a line only at spaces, and every number and word needs a space around it. `2 3+` doesn't work, because Forth reads `3+` as one word, and there's no word by that name.

It also means arithmetic is written after the numbers it works on, which is called postfix. In most languages, `(2 + 3) * 4` needs its parentheses, since `*` would go first without them. In Forth, each word works on what's there when it runs, so the order you write things in is the order they happen in, and there are no parentheses or rules of precedence:

```forth
2 3 + 4 * .  \ 20
2 3 4 * + .  \ 14
```

The first line adds 2 and 3 and then multiplies by 4, and the second multiplies 3 by 4 and then adds 2. Try writing a sum from another language this way, working out which step comes first and writing that first.

## The stack

Forth keeps the values it's working with on a stack. A number you type goes on top of the stack, and a word like `+` or `.` takes the values it needs off the top and puts its results back. In `2 3 + .`, the 2 and the 3 go on the stack, `+` replaces them with 5, and `.` takes the 5 off and prints it.

That's how words pass values to each other. A function in another language gets its arguments in parentheses and returns a result, while a Forth word takes whatever is on top of the stack when it runs, and leaves its results there for the next word. Most of what makes Forth look strange at first comes from that one difference.

`.S` prints everything on the stack without removing any of it. The number of items comes first, and the top of the stack is on the right:

```forth
1 2 3 .S  \ <3> 1 2 3
. . .  \ 3 2 1
```

The stack stays as you left it from one line to the next. After every line, the prompt shows what's on it the same way `.S` does, even when it's empty, so you can always see where you are:

```prompt
||> 1 2 3
<3> 1 2 3
||> . . .
    3 2 1
<0>
||>
```

With colors on, each item is shaded, so the stack stands apart from what your program printed. When the stack gets deep, the prompt only shows the items nearest the top, and `DEPTH` leaves how many there are.

Arithmetic takes the two numbers on top, and leaves the answer in their place:

```forth
10 3 - .  \ 7
7 2 / .  \ 3
7 2 MOD .  \ 1
```

Numbers are 64-bit integers, and division rounds toward zero, so `-7 2 /` gives -3. Numbers with fractions are on a stack of their own, which the next part shows, and [the language reference](Language.md#arithmetic) has the exact rules.

Some words do nothing but rearrange the stack. `DUP` copies the top item, `DROP` throws it away, `SWAP` swaps the top two, `OVER` copies the second one to the top, and `ROT` brings the third one up to the top. Try them with `.S` to see what they do, and use `CLEARSTACK` to empty the stack when you want to start again:

```forth
1 2 3 ROT .S  \ <3> 2 3 1
CLEARSTACK .S  \ <0>
```

Words are case-insensitive, so `clearstack` works as well as `CLEARSTACK`. These pages write them in capitals so they stand out.

## Stack effects

Since a word's inputs aren't named in parentheses, Forth programmers write down what a word does to the stack in a notation of its own, called a stack effect. The stack before is on the left of the dashes, the stack after is on the right, and the top of the stack is the last item on each side:

```
DUP   ( x -- x x )
DROP  ( x -- )
SWAP  ( x1 x2 -- x2 x1 )
OVER  ( x1 x2 -- x1 x2 x1 )
ROT   ( x1 x2 x3 -- x2 x3 x1 )
```

It's the same idea as a function's signature, such as `swap(a, b) -> (b, a)`, without the types. A stack effect only lists the items that the word uses, so everything underneath them is left as it was. `x` means any item, and the digits tell items of the same kind apart, so `SWAP ( x1 x2 -- x2 x1 )` says that `SWAP` takes two items and leaves the same two the other way around.

Reading a stack effect is most of what you need to use a word you haven't met. Here are three more, which you can work out before you try them:

```
NIP    ( x1 x2 -- x2 )
TUCK   ( x1 x2 -- x2 x1 x2 )
2SWAP  ( x1 x2 x3 x4 -- x3 x4 x1 x2 )
```

`NIP` drops the item under the top one, `TUCK` puts a copy of the top item under the second one, and `2SWAP` swaps two pairs:

```forth
1 2 NIP .S  \ <1> 2
CLEARSTACK 1 2 TUCK .S  \ <3> 2 1 2
CLEARSTACK 1 2 3 4 2SWAP .S  \ <4> 3 4 1 2
CLEARSTACK
```

The names say what kind of item each one is, like `n` for a number, `flag` for true or false, and `addr` for an address, so most words' stack effects say more than `x` does, such as `+ ( n1 n2 -- n3 )`. Built-in words always give the same kind of item the same name, and [the language reference](Language.md#stack-effects) has every kind.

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

The first line is the word's stack effect. `HELP HELP` lists the names of the kinds of item, and every example in these explanations is run by Ian's Forth's tests, so they show what really gets printed. A word that isn't part of standard Forth says so at the end of its help, which [the fifth part](Compiling.md) comes back to.

You can get the same explanation from the command line:

```sh
ians-forth --help swap
```

Put quotes around a name with characters that mean something to your shell, as in `ians-forth --help '>R'`.

When you're not sure what a word is called, `--search` looks for it by what it does, and lists the words that fit, best first:

```console
$ ians-forth --search square root | head -2
BSQRT ( B: b1 -- b2 )  Leaves the square root of a big integer, rounded down to a whole number.
FSQRT ( F: r1 -- r2 )  Leaves the square root of a floating-point number.
```

Tab finishes the name of a word that you've started typing. When more than one word fits, it shows them in a menu under the line, with their stack effects:

```
||> 2D
      2DROP  ( x1 x2 -- )
      2DUP   ( x1 x2 -- x1 x2 x1 x2 )
```

Press Tab again, or use the arrow keys, to pick one, and then carry on typing. Typing more narrows the menu down, and Escape puts back what you'd typed.

`WORDS` prints the name of every word you can use, and the [word reference](https://ian.wold.guru/Forth/reference.html) has all of their explanations.

## Defining words

A Forth program is made of new words built from old ones. A colon starts a definition, followed by the new word's name, then the words it runs, then a semicolon to end it:

```forth
: SQUARE ( n -- n*n )  DUP * ;
7 SQUARE .  \ 49
```

Forth ignores anything in parentheses, so `( n -- n*n )` is a comment. Most definitions start with one like it, written the same way as a stack effect, to say what the word does to the stack. Where a function in another language lists its parameters, a Forth word has this comment, since the word takes whatever is on the stack when it runs.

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

`HELP` shows how you defined a word, and says whether its stack comment agrees with its code, which [the third part](Definitions.md) goes into:

```forth
HELP SQUARE
\ : SQUARE ( n -- n*n )  DUP * ;
\ Its stack comment agrees with its code.
```

`SEE` shows just the definition.

## The dictionary

Every word, whether it's built in or one of yours, is an entry in the dictionary, and Forth looks each word that it reads up there. A definition adds an entry, and Forth looks for a name from the newest entry back, so the newest definition with a name is the one it finds.

Defining a word again adds a new entry rather than changing the old one. So it replaces the word in everything you type afterwards, but words you defined before that keep using the old one, since a definition holds the words it found when it was defined. Here `GREET` was defined while `GREETING` said hello:

```forth
: GREETING ( -- )  ." Hello" ;
: GREET ( -- )  GREETING ."  there" ;
: GREETING ( -- )  ." Goodbye" ;
GREET  \ Hello there
GREETING  \ Goodbye
```

`."` prints the text after it, up to the next quotation mark. In a language that looks a name up each time a function is called, `GREET` would say goodbye now. In Forth, it keeps the `GREETING` it was built from, which is what makes it safe to try a new version of a word at the prompt: nothing that was working changes under you.

Ian's Forth has words of its own with common names, and it warns you when a definition replaces one of them, since that's usually a clash of names rather than what you meant:

```forth
: TABLE ( -- )  ." Name  Score" CR ;
\ Warning: TABLE replaces a built-in word.
```

Pick another name, such as `HEADINGS`, unless you meant to replace it. The dictionary is made of word lists, which keep a program's words apart from a package's, as [the fifth part](Compiling.md) shows.

## Finding mistakes

When something goes wrong, Ian's Forth prints what happened in red and empties the stack, so you start again from nothing:

```forth
1 2 FROB  \ FROB: Unable to recognize word.
.S  \ <0>
.  \ .: Requires 1 value on the stack.
```

At the prompt, it also marks the word that failed:

```prompt
||> 1 2 + + .
          ^
    +: Requires 2 values on the stack.
<0>
```

When it's a word that Ian's Forth doesn't know, it suggests words with a similar name:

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

Ian's Forth was reading the second `REPORT`, which ran `AVERAGE` on line 2, which ran `/` on line 1, and that's what failed. The number in brackets is the error's code, and [Errors](Errors.md) says what each one means and what to do about it. Editors such as VS Code and CI systems such as GitHub Actions understand this form, so they can take you to each place.

At the prompt, the words that an error passed through come before it instead, as in `REPORT: AVERAGE: /: Division by zero.`, followed by the same `at` lines for the words that came from files.

When the error doesn't make it plain what went wrong, Ian's Forth can show the stack as a program runs, stop a program where it failed with its stacks as they were, step through a word, and find the code for a word and the words that use it. [Finding Bugs](Debugging.md) goes through each of them.

## Exercises

Write `(7 + 5) * (3 - 1)` in Forth, so that it prints 24.

<details>
<summary>Solution</summary>

Each pair of parentheses is a step that comes first, and the multiplication comes last:

```forth
7 5 + 3 1 - * .  \ 24
```

</details>

---

`-ROT` has the stack effect `( x1 x2 x3 -- x3 x1 x2 )`. Work out what `1 2 3 -ROT .S` prints before you try it, and then define a word of your own, `BURY`, that does the same with `ROT`.

<details>
<summary>Solution</summary>

`-ROT` takes the top item down to third place, which is `ROT` twice:

```forth
1 2 3 -ROT .S  \ <3> 3 1 2
CLEARSTACK
: BURY ( x1 x2 x3 -- x3 x1 x2 )  ROT ROT ;
1 2 3 BURY .S  \ <3> 3 1 2
CLEARSTACK
```

</details>

---

Define `SUM-OF-SQUARES`, with the stack effect `( n1 n2 -- n )`, which adds the squares of two numbers, so that `3 4 SUM-OF-SQUARES .` prints 25.

<details>
<summary>Solution</summary>

`SQUARE` squares the number on top, and `SWAP` brings the other one up to be squared:

```forth
: SUM-OF-SQUARES ( n1 n2 -- n )  SQUARE SWAP SQUARE + ;
3 4 SUM-OF-SQUARES .  \ 25
```

</details>

---

The second part, [Values and Memory](Values.md), is about what the items on the stack are: cells, addresses, numbers with fractions, and text.

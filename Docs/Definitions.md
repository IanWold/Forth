This is the third part of Learning Forth. [The first part](Tutorial.md) defined a few words, and [the second](Values.md) gave them values and memory to work with. This one is about writing definitions that someone else can read, which in Forth matters more than in most languages, since there are no parameter names or types to read instead. We'll take one word that works but is hard to follow, and make it read well: splitting it into small words, naming them, writing stack comments that Ian's Forth checks, using locals where they help, and keeping the stack short.

## Small words

Here's a word that works out how many litres of paint a room's walls need. It takes the room's length, width and height in centimeters, and how many coats to give it, and a litre covers 10 square meters:

```forth
: PAINT ( length width height coats -- litres )
    >R >R  + 2*  R> * 10000 /  R> *  9 + 10 / ;
400 300 250 2 PAINT .  \ 7
```

It's correct, but you have to work out the stack at each step to see what it does. `>R` moves the top item to a second stack, the return stack, to keep it out of the way, and `R>` brings it back, so the coats and the height wait there while the length and the width become the distance around the room, which times the height is the walls' area. Each step of that is a rule about rooms or paint, with no name.

In Forth, the answer is nearly always more words. Given a name, each rule is a word you can read, try at the prompt, and test on its own:

```forth
: PERIMETER ( length width -- cm )  + 2* ;
: WALLS ( length width height -- m2 )  >R PERIMETER R> *  10000 / ;
: M2>LITRES ( m2 -- litres )  9 + 10 / ;
```

Try each one before going on:

```forth
400 300 PERIMETER .  \ 1400
400 300 250 WALLS .  \ 35
35 M2>LITRES .  \ 4
```

`M2>LITRES` adds 9 before dividing by 10, which rounds up, since 35 square meters needs a fourth litre. With those, `PAINT` says how they go together:

```forth
: PAINT ( length width height coats -- litres )  >R WALLS R> *  M2>LITRES ;
400 300 250 2 PAINT .  \ 7
```

A definition in another language would usually stay one function, with local variables for its steps. Forth makes a word so cheap to define and call that the steps become words instead, and a program ends up as a vocabulary of small words, each built from the ones before it, until the last few read like a description of the job. A word is too long when you can't tell what it does at a glance, and [Small Words](Factoring.md) has more on where to split one.

## Names

A name is most of what a reader gets, so it's worth choosing one that says what the word does for whoever calls it. Names are written in capitals with a hyphen between their words, and a word that does the same kind of thing as a built-in word takes the same prefix or suffix, so its name says how to use it. `M2>LITRES` has a `>` because it's a conversion, as `S>F` is. A word that prints starts with `.`, as `.` and `.S` do:

```forth
: .PAINT ( length width height coats -- )  PAINT . ." litres" ;
400 300 250 2 .PAINT  \ 7 litres
```

And a word that leaves a flag ends in `?`. This one says whether a number of 5-litre tins hold enough paint:

```forth
: ENOUGH? ( litres tins -- flag )  5 * <= ;
7 2 ENOUGH? .  \ -1
```

[Laying Out Source](Layout.md#names) has the rest of the conventions, and [Design Principles](Design.md#names) lists what each prefix and suffix means.

## Stack comments

Every definition here has a stack comment, written as a stack effect: what the word takes, then `--`, then what it leaves. An item can be a kind, such as `n`, `flag` or `addr`, or a name of your own, such as `litres`, which says more when the item is a number that means something. Since Forth has no parameter list, the stack comment is the only place that says what a word takes, and a reader can follow the data from word to word by reading the comments alone.

Ian's Forth reads them too. It compares each stack comment with what the definition's code does, and warns when they disagree, which usually means something is missing. Here `WALLS` has lost its height from the comment:

```forth
: WALLS ( length width -- m2 )  >R PERIMETER R> *  10000 / ;
\ Warning: WALLS says ( length width -- m2 ) but takes 3 items and leaves 1.
```

The warning doesn't stop you from using the word, and `HELP` says what the checker found, so you can see it later:

```forth
HELP WALLS
\ : WALLS ( length width -- m2 )  >R PERIMETER R> *  10000 / ;
\ Its stack comment says it takes 2 items, but its code takes 3.
```

The checker counts items rather than checking kinds, since a cell has no kind, so a comment that agrees doesn't prove the word is right. It does catch the most common slip in a stack comment, which is a string written as one item. A string is two cells, so it's `addr u`:

```forth
: GREET ( name -- )  ." Hello, " TYPE ;
\ Warning: GREET says ( name -- ) but takes 2 items and leaves none.
: GREET ( addr u -- )  ." Hello, " TYPE ;
S" Ada" GREET  \ Hello, Ada
```

Items on the floating-point stack go in a group after `F:`, as in `( F: r1 -- r2 )`, and a word that takes and leaves nothing has `( -- )`. [Laying Out Source](Layout.md#stack-comments) has more on writing them, and `HELP WARNINGS` explains what the checker checks.

## Locals

Some words need several items at once, or one item more than once. This one works out the area of a room's walls and ceiling together, which uses the length and the width twice each:

```forth
: SURFACES ( length width height -- m2 )  >R 2DUP *  -ROT + 2* R> *  +  10000 / ;
400 300 250 SURFACES .  \ 47
```

Following it means keeping track of four items while `2DUP`, `-ROT` and `>R` move them around. Locals give each item a name for the rest of the definition, as a function's parameters do in another language. `{:` takes the items it names from the stack, with the last name taking the top item, and each name leaves its item wherever it's used:

```forth
: SURFACES ( length width height -- m2 )
    {: length width height :}
    length width *  length width + 2* height *  +  10000 / ;
400 300 250 SURFACES .  \ 47
```

Now the arithmetic says what it does: the ceiling, then the walls, added together. Locals are written in lowercase, so they read apart from words. A local reads better than the stack when a word uses four or more items, uses them in a different order from the one they came in, or uses one of them several times. In a short word that uses each item once, in order, the stack is shorter and just as clear, which is why `PERIMETER` doesn't have any.

Locals hold cells, so a floating-point number goes in an `FVALUE` instead, and a quotation can't see the locals of the definition around it, as [the next part](ControlFlow.md) shows. The [language reference](Language.md#locals) has the rest of the rules.

## Keeping the stack short

Two or three items are about as many as a reader can follow on the stack. When `SWAP`, `ROT` and `OVER` come before nearly every step, the items are usually arriving in the wrong order, and it's the words they come from that should change. Here a door takes 2 square meters off the walls, and the word takes the number of doors first, so it has to swap them:

```forth
: LESS-DOORS ( doors m2 -- m2 )  SWAP 2* - ;
2 35 LESS-DOORS .  \ 31
```

The area is what the word works on, so it goes first, and the number of doors after it, as a setting does. The `SWAP` goes, and so does the one that each caller would have needed:

```forth
: LESS-DOORS ( m2 doors -- m2 )  2* - ;
35 2 LESS-DOORS .  \ 31
```

That's the order Ian's Forth's own words take their inputs in: data first, then the thing the word works on. `>R` and `R>` are fine for keeping an item out of the way for a phrase, as `WALLS` does with the height, as long as both are on the same line so the reader sees the item come back. An item that has to wait longer than that is better as a local, and an item reached with `PICK` or `ROLL`, which dig into the stack by depth, is a sign that a word needs splitting or locals.

What a variable isn't for is passing an item from one word to the next, to save putting it on the stack. That hides where the data goes, and breaks when two tasks run the words at once. [Small Words](Factoring.md#when-the-stack-gets-crowded) goes through the ways out of a crowded stack.

## Exercises

This prints a number of seconds as hours, minutes and seconds. `S>D <# # # #> TYPE` prints a number as two digits, with a 0 in front if it needs one, and it's here twice. Factor it out into a word of its own, with a good name and a stack comment.

```forth
: .TIME ( seconds -- )
    3600 /MOD 0 .R [CHAR] : EMIT
    60 /MOD  S>D <# # # #> TYPE  [CHAR] : EMIT  S>D <# # # #> TYPE ;
3725 .TIME  \ 1:02:05
```

<details>
<summary>Solution</summary>

The phrase prints, so its name starts with `.`:

```forth
: .TWO-DIGITS ( n -- )  S>D <# # # #> TYPE ;
: .TIME ( seconds -- )  3600 /MOD 0 .R [CHAR] : EMIT  60 /MOD .TWO-DIGITS [CHAR] : EMIT .TWO-DIGITS ;
3725 .TIME  \ 1:02:05
```

</details>

---

This word works out what each person pays when a bill is split, with a tip, but it has no stack comment. Work out what it takes and what it leaves, write one, and check it with `HELP`.

```forth
: EACH-PAYS  100 + 100 */  SWAP / ;
```

<details>
<summary>Solution</summary>

`100 + 100 */` adds the tip's percentage to the bill, so the bill is under the percentage, and `SWAP /` divides by the number of people, which is under the bill:

```forth
: EACH-PAYS ( people cents percent -- cents )  100 + 100 */  SWAP / ;
HELP EACH-PAYS
\ : EACH-PAYS ( people cents percent -- cents )  100 + 100 */  SWAP / ;
\ Its stack comment agrees with its code.
4 12000 15 EACH-PAYS .  \ 3450
```

</details>

---

Write `BOX-AREA ( length width height -- area )`, the area of the six sides of a box, which is twice the sum of the length times the width, the length times the height, and the width times the height.

<details>
<summary>Solution</summary>

Each item is used twice, so locals read better than the stack:

```forth
: BOX-AREA ( length width height -- area )
    {: length width height :}
    length width *  length height *  +  width height *  +  2* ;
2 3 4 BOX-AREA .  \ 52
```

</details>

---

The fourth part, [Control Flow and xts](ControlFlow.md), makes decisions and loops, and passes words to other words.

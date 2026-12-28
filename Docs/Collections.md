Ian's Forth has two collections: vectors, which are lists of cells that grow as you add to them, and tables, which keep a value under each string. They share a few rules, so what you learn for one holds for the other. The words that go through one, such as `EACH`, `MAP` and `EACH-KEY`, take the collection first and the word to run on each item last, so inside a definition a quotation can take the word's place. That word mustn't change the collection it's going through, since these words read the collection rather than a copy of it. And whatever a word makes for you, whether it's a vector, a table or the new vector that `MAP` leaves, is yours to give back with `FREE`.

This guide assumes you've read [Learning Forth](Tutorial.md).

## Tables

A table keeps a value under each string you give it. `TABLE!` stores a value under a string, and `TABLE@` leaves the value and a flag that says whether there was one. `HAS?` leaves only the flag, and `REMOVE` takes a string and its value out of the table. `TABLE+!` adds to the value under a string, starting from 0 the first time, so this counts how many times it sees each color:

```forth
TABLE VALUE SEEN
: SAW ( addr u -- )  1 -ROT SEEN TABLE+! ;
S" red" SAW  S" blue" SAW  S" red" SAW
```

`EACH-KEY` runs a word on every string and its value, in the order they were first stored:

```forth
: .COUNT ( addr u n -- )  -ROT TYPE SPACE . ;
SEEN ' .COUNT EACH-KEY  \ red 2 blue 1
```

The table keeps its own copy of each string, so the strings that you store values under don't have to last, like the lines that [`-n`](Scripting.md#code-on-the-command-line) gives.

`COPY-KEYS`, `KEEP-KEYS` and `REMOVE-KEYS` combine two tables by changing the second one. `COPY-KEYS` stores every key of the first table in the second, `KEEP-KEYS` keeps only the keys that both have, and `REMOVE-KEYS` removes the keys that the first one has. This finds the stations that reported yesterday but not today:

```forth
TABLE VALUE YESTERDAY  TABLE VALUE TODAY  TABLE VALUE SILENT
1 S" north" YESTERDAY TABLE!  1 S" harbor" YESTERDAY TABLE!
1 S" north" TODAY TABLE!  1 S" hill" TODAY TABLE!
YESTERDAY SILENT COPY-KEYS  TODAY SILENT REMOVE-KEYS
SILENT ' .COUNT EACH-KEY  \ harbor 1
```

The word that `EACH-KEY` runs mustn't store anything in the table it's going through, or remove anything from it, since `EACH-KEY` reads the table itself as it goes. If the word does, `EACH-KEY` throws -21:

```forth
: FORGET-RARE ( addr u n -- )  2 < IF  SEEN REMOVE  ELSE  2DROP  THEN ;
SEEN ' FORGET-RARE EACH-KEY  \ EACH-KEY: Requires a table that doesn't change until EACH-KEY is done.
```

To remove keys as you go, collect them in another table and remove them all afterwards. This takes the colors seen only once out of `SEEN`:

```forth
TABLE VALUE RARE
: ?RARE ( addr u n -- )  2 < IF  1 -ROT RARE TABLE!  ELSE  2DROP  THEN ;
SEEN ' ?RARE EACH-KEY  RARE SEEN REMOVE-KEYS
SEEN ' .COUNT EACH-KEY  \ red 2
```

`EDIT-DISTANCE` counts the fewest letters that have to be added, removed, changed, or swapped with the one next to them to turn one string into another. That's how Ian's Forth suggests a word when you mistype one, and with a table of commands, a program can do the same:

```forth
TABLE VALUE COMMANDS
1 S" start" COMMANDS TABLE!  2 S" stop" COMMANDS TABLE!  3 S" status" COMMANDS TABLE!
2VARIABLE TYPED  VARIABLE BEST  VARIABLE FEWEST
: NEARER ( addr u n -- )
    DROP 2DUP TYPED 2@ EDIT-DISTANCE  DUP FEWEST @ < IF FEWEST ! BEST $! ELSE DROP 2DROP THEN ;
: SUGGEST ( addr u -- )  TYPED 2!  1000 FEWEST !  COMMANDS ['] NEARER EACH-KEY  ." Did you mean " BEST $@ TYPE ." ?" ;
S" stauts" SUGGEST  \ Did you mean status?
```

## Vectors

A vector is a list of cells that grows as you add to it. `PUSH` adds an item to the end, and `EACH` runs a word on every item. `MAP` and `FILTER` make new vectors from the items, and `REDUCE` combines them into one:

```forth
VECTOR VALUE TIMES
42 TIMES PUSH  17 TIMES PUSH  30 TIMES PUSH
0 TIMES ' + REDUCE .  \ 89
: SLOW? ( n -- flag )  20 > ;
TIMES ' SLOW? FILTER  DUP ' . EACH  FREE THROW  \ 42 30
```

To ask about the items without making a new vector, `ANY?` and `ALL?` leave whether any or all of them pass, `COUNT-IF` leaves how many do, and `FIND-NTH` leaves where the first one that passes is, and a flag that says whether one did. All but `COUNT-IF` stop at the first item that settles the answer:

```forth
TIMES ' SLOW? ANY? .  \ -1
TIMES ' SLOW? ALL? .  \ 0
TIMES ' SLOW? COUNT-IF .  \ 2
TIMES ' SLOW? FIND-NTH . .  \ -1 0
```

As with `EACH-KEY`, the word mustn't add items to the vector it's going through or take them off, and these words throw -21 if it does.

## Sorting and searching

The first cell of a vector holds the number of items, and the items follow it. So `TIMES @` leaves how many there are, and words that work on cells, such as `SORT`, work on the items too:

```forth
TIMES CELL+ TIMES @ ' < SORT
TIMES ' . EACH  \ 17 30 42
```

`UNIQUE` removes each cell that's the same as the one before it, so after a sort it leaves one of each. It leaves the address and how many cells are left, and storing that number in a vector's first cell makes the vector that long:

```forth
VECTOR VALUE VISITORS
3 VISITORS PUSH  1 VISITORS PUSH  3 VISITORS PUSH  2 VISITORS PUSH  1 VISITORS PUSH
VISITORS CELL+ VISITORS @ ' < SORT
VISITORS CELL+ VISITORS @ ' < UNIQUE NIP VISITORS !
VISITORS ' . EACH  \ 1 2 3
```

`BINARY-SEARCH` finds an item in cells that are sorted already, and leaves where it is, or where it would go if it isn't there. Each comparison halves the cells it has left to look through, so a million cells take about 20. `INSERT-NTH` puts an item in a given place and moves the ones after it up, so together they keep a vector sorted as items arrive, and `REMOVE-NTH` takes an item out from anywhere:

```forth
: ADD-TIME ( n -- )  DUP >R  TIMES CELL+ TIMES @ R> ['] < BINARY-SEARCH DROP  TIMES INSERT-NTH ;
25 ADD-TIME
TIMES ' . EACH  \ 17 25 30 42
0 TIMES REMOVE-NTH .  \ 17
```

`REVERSE` turns cells around, so the times go from slowest to quickest. A character takes up a cell in Ian's Forth, so it reverses strings too:

```forth
TIMES CELL+ TIMES @ REVERSE
TIMES ' . EACH  \ 42 30 25
```

## Priority queues

A heap is a vector kept in an order where its first item is always the one that goes first. `HEAP-PUSH` adds an item and `HEAP-POP` takes the first one off, both quickly however many items there are, which makes a priority queue. This keeps the three largest numbers it's given, by taking the smallest off whenever there are more than three:

```forth
VECTOR VALUE TOP
: KEEP ( n -- )  TOP ['] < HEAP-PUSH  TOP @ 3 > IF  TOP ['] < HEAP-POP DROP  THEN ;
5 KEEP  42 KEEP  7 KEEP  19 KEEP  3 KEEP  30 KEEP
: .TOP ( -- )  BEGIN  TOP @  WHILE  TOP ['] < HEAP-POP .  REPEAT ;
.TOP  \ 19 30 42
```

## Giving them back, and grouping

A vector is in memory reserved by `ALLOCATE`, and a table is a handle, a number that stands for something that Ian's Forth keeps for you, as a scanner and a JSON document are. `FREE` gives back either one when you've finished with it, and a table's strings go with it. `VECTOR-EXECUTE` and `TABLE-EXECUTE` make one for a word, and give it back when the word ends.

`GROUP-BY` splits the items of a vector into new vectors, kept in a table under the string that a word leaves for each item. This groups the times into quick ones and slow ones:

```forth
: SPEED ( n -- addr u )  30 > IF  S" slow"  ELSE  S" quick"  THEN ;
TIMES ' SPEED GROUP-BY VALUE SPEEDS
S" slow" SPEEDS TABLE@ DROP ' . EACH  \ 42
S" quick" SPEEDS TABLE@ DROP ' . EACH  \ 30 25
```

The table and each vector in it are yours to give back, so give back the vectors as `EACH-KEY` goes through the table, and then the table. Giving back a vector doesn't change the table, so `EACH-KEY` lets its word do that:

```forth
: FREE-GROUP ( addr u vector -- )  NIP NIP FREE THROW ;
SPEEDS ' FREE-GROUP EACH-KEY  SPEEDS FREE THROW
```

## Summing up

Once a program has read its data, the statistics words sum it up and the chart words draw it. Save this as `orders.csv`:

```csv orders.csv
region,amount
north,12.50
south,8.00
north,30.25
east,4.75
north,9.50
south,21.00
```

`ADD-ORDER` counts the orders from each region in a table, as `SAW` counted colors, and `FPUSH` adds each amount to a vector of floating-point numbers. The heading's `amount` isn't a number, so `>FLOAT` leaves false for it, and that row is left out:

```forth
TABLE VALUE REGIONS
VECTOR VALUE AMOUNTS
: TALLY ( addr u -- )  1 -ROT REGIONS TABLE+! ;
: ADD-ORDER ( addr1 u1 addr2 u2 n -- )  DROP >FLOAT IF  AMOUNTS FPUSH TALLY  ELSE  2DROP  THEN ;
S" orders.csv" R/O OPEN-FILE THROW VALUE ORDERS
ORDERS ' ADD-ORDER EACH-ROW  ORDERS CLOSE-FILE THROW
```

`SORT-TABLE` puts a table's keys in the order of their values, with a word that compares two values as `SORT` takes, and `BAR-CHART` draws a bar for each key:

```forth
REGIONS ' > SORT-TABLE  REGIONS BAR-CHART  \ north ████████████████████████████████████████████████████ 3
\ south ██████████████████████████████████▋ 2
\ east  █████████████████▍ 1
```

`SORT-KEYS` puts the keys in alphabetical order instead. `SAVE-CHART` saves the chart as a PNG or SVG picture, which can go in a report, and `CHART>SVG` leaves the SVG picture as a string, which can go straight into a web page. Each task has a last chart of its own, so the tasks that answer a web server's requests can draw at the same time. A chart prints as it's drawn, so a word that draws one for a page runs inside `>STRING-EXECUTE`, which keeps the printing out of the way:

```forth
: DRAW-REGIONS ( -- )  REGIONS BAR-CHART ;
' DRAW-REGIONS >STRING-EXECUTE DROP FREE THROW
CHART>SVG 4 MIN TYPE  \ <svg
```

[The Terminal](Terminal.md) has the other charts.

The statistics words take floating-point numbers in cells, the way `SORT` takes cells, so they work on a vector's items. `FMEAN` is the mean, `FMEDIAN` is the middle number, and `FSTDDEV` says how far the numbers usually are from their mean:

```forth
: SALES ( -- addr n )  AMOUNTS CELL+ AMOUNTS @ ;
SALES FMEAN  SALES FMEDIAN  SALES FSTDDEV  S" mean %.2f, median %.2f, deviation %.2f" FORMAT TYPE  \ mean 14.33, median 11.00, deviation 9.55
SALES 90E FPERCENTILE F.  \ 25.625
```

`FPERCENTILE` leaves the number that a given percent of them are below, so 90 percent of these orders are below 25.625. `FSUM` adds them up, without the rounding errors that adding them one at a time builds up, and `FSORT` sorts them.

A file with only its heading leaves no numbers at all, and the statistics words throw -24 for that rather than make up a mean, so a report checks the count first:

```forth
VECTOR VALUE NO-SALES
NO-SALES CELL+ NO-SALES @ FMEAN  \ FMEAN: Requires at least 1 number.
NO-SALES FREE THROW
```

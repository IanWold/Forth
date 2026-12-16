Ian's Forth has words for the text and data that programs work with: strings of any length, regular expressions, lists and tables, JSON, CSV, dates and times, and bytes. This guide goes through each of them. It assumes you've read the [tutorial](Tutorial.md), and a few of its examples use `-n` from the [scripting guide](Scripting.md) to work through what's piped into them.

## Strings

A string in Forth is two numbers on the stack: the address of its first character, and how many characters it has. `S"` makes one, and `TYPE` prints one. `FORMAT` fills in the placeholders in a string, such as `%d` for a number and `%s` for a string, with values that go on the stack in the same order as the placeholders:

```forth
S" Ada" 36 S" %s is %d" FORMAT TYPE  \ Ada is 36
```

`N>S` turns a number into a string, and `S>N?` reads one back, with a flag that says whether the whole string was a number:

```forth
1815 N>S TYPE  \ 1815
S" 1815" S>N? . .  \ -1 1815
S" 18x5" S>N? . .  \ 0 0
```

`TRIM` removes the spaces from both ends of a string, and `UPPER` and `LOWER` change its capitals. `STRING-PREFIX?` and `STRING-SUFFIX?` check how a string starts and ends:

```forth
S"   Ada Lovelace  " TRIM UPPER TYPE  \ ADA LOVELACE
S" notes.txt" S" .txt" STRING-SUFFIX? .  \ -1
```

`SPLIT` runs a word on each piece of a string between a character:

```forth
: .PIECE ( addr u -- )  ." [" TYPE ." ] " ;
S" red,green,blue" ',' ' .PIECE SPLIT  \ [red] [green] [blue]
```

The strings that `S"` makes outside a definition don't last, and neither do the ones that `FORMAT`, `N>S` and `UPPER` leave: each is replaced once you've made eight more. To keep a string, or to build one up a piece at a time, keep it in a variable. `$!` stores a copy of a string in a variable, `$+!` adds to the end of it, and `$@` gives it back:

```forth
VARIABLE GREETING
S" Hello" GREETING $!
S" , world" GREETING $+!
GREETING $@ TYPE  \ Hello, world
GREETING $FREE
```

The copy is in memory reserved by `ALLOCATE`, so the string can be as long as you like, and `$FREE` gives the memory back when you've finished with it.

## Matching text

`MATCH?` checks whether a string contains a match for a regular expression, and `GROUP` gives the parts of the match in brackets. This prints who logged in, and when:

```console
$ printf 'login ada 09:14\nlogout ada 17:02\nlogin grace 08:55\n' | ians-forth -n 'S" ^login (\w+) (\S+)" MATCH? IF 1 GROUP TYPE ."  at " 2 GROUP TYPE CR THEN'
ada at 09:14
grace at 08:55
```

`REPLACE-ALL` replaces every match. In the text that it puts in, `$1` stands for the first part in brackets, `$2` for the second, and so on:

```forth
S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" S" $3/$2/$1" REPLACE-ALL TYPE  \ 25/12/2026
```

`SPLIT-MATCHES` runs a word on each piece of a string between matches, so it can split a line into fields, however many spaces are between them:

```forth
: .FIELD ( addr u -- )  ." [" TYPE ." ] " ;
S" ada  09:14   ok" S" \s+" ' .FIELD SPLIT-MATCHES  \ [ada] [09:14] [ok]
```

`EACH-MATCH` runs a word on every match. Regular expressions are written the way .NET writes them, and `HELP MATCH?` lists the parts of them that you'll use most.

## Lists and tables

A table keeps a value under each string you give it. `TABLE!` stores a value under a string, and `TABLE@` leaves the value and a flag that says whether there was one. This counts how many times it sees each color:

```forth
TABLE VALUE SEEN
: SAW ( addr u -- )  2DUP SEEN TABLE@ DROP 1+ -ROT SEEN TABLE! ;
S" red" SAW  S" blue" SAW  S" red" SAW
```

`EACH-KEY` runs a word on every string and its value, in the order they were first stored:

```forth
: .COUNT ( addr u n -- )  -ROT TYPE SPACE . ;
SEEN ' .COUNT EACH-KEY  \ red 2 blue 1
```

The table keeps its own copy of each string, so the strings that you store values under don't have to last, like the lines that `-n` gives.

A vector is a list of cells that grows as you add to it. `PUSH` adds an item to the end, and `EACH` runs a word on every item. `MAP` and `FILTER` make new vectors from the items, and `REDUCE` combines them into one:

```forth
VECTOR VALUE TIMES
42 TIMES PUSH  17 TIMES PUSH  30 TIMES PUSH
TIMES 0 ' + REDUCE .  \ 89
: SLOW? ( n -- flag )  20 > ;
TIMES ' SLOW? FILTER  DUP ' . EACH  FREE THROW  \ 42 30
```

The first cell of a vector holds the number of items, and the items follow it. So `TIMES @` leaves how many there are, and words that work on cells, such as `SORT`, work on the items too:

```forth
TIMES CELL+ TIMES @ ' < SORT
TIMES ' . EACH  \ 17 30 42
```

Vectors and tables are in memory reserved by `ALLOCATE`, so give them back with `FREE` when you've finished with them.

## Reading JSON

The words for JSON are in a word list of their own, so put it in the search order first with `ALSO JSON`. Save this as `users.json`:

```json users.json
{
  "users": [
    { "name": "Ada", "born": 1815 },
    { "name": "Grace", "born": 1906 }
  ]
}
```

`S>JSON` reads JSON text and leaves a handle to the document. This reads the file, and then gives back the text, which isn't needed once the document has been read:

```forth
ALSO JSON
S" users.json" SLURP-FILE  2DUP S>JSON VALUE DOC  DROP FREE THROW
```

The words that read a value take the handle and a path to the value. A path has a key after each dot, and an index in brackets that counts from 0:

```forth
DOC S" users[0].name" JSON$@ TYPE  \ Ada
DOC S" users[1].born" JSON@ .  \ 1906
DOC S" users" JSON-COUNT .  \ 2
```

`JSON$@` reads a string, and `JSON@` reads a whole number, or -1 for true and 0 for false. `JSONF@` reads any number onto the float stack, and `JSON-COUNT` tells how many items an array has, or how many keys an object has.

With `FORMAT` to fill in the index, a loop can go through every item. `FREE` gives the document back at the end:

```forth
: .USERS ( -- )
  DOC S" users" JSON-COUNT 0 ?DO
    DOC I S" users[%d].name" FORMAT JSON$@ TYPE SPACE
    DOC I S" users[%d].born" FORMAT JSON@ . CR
  LOOP ;
.USERS  \ Ada 1815
\ Grace 1906
DOC FREE THROW
```

`JSON?` checks whether there's a value at a path at all, and `JSON-TYPE` tells what kind of value it is. To read JSON that's piped into a program, use `STDIN SLURP-FID` in place of `SLURP-FILE`.

## Writing JSON

To write JSON, start with an empty variable, like the ones that `$!` and `$+!` use. The words that write JSON add to the string in it, and put in the commas. They throw an exception if a key or a value doesn't belong where it would go. Like the words that read JSON, they're in the `JSON` word list:

```forth
VARIABLE OUT
OUT JSON{
  S" name" OUT JSON-KEY  S" Ada" OUT JSON$
  S" langs" OUT JSON-KEY  OUT JSON[  S" en" OUT JSON$  S" fr" OUT JSON$  OUT ]JSON
  S" active" OUT JSON-KEY  TRUE OUT JSON-FLAG
OUT }JSON
OUT $@ TYPE  \ {"name":"Ada","langs":["en","fr"],"active":true}
OUT $FREE
```

After a line break, the next value starts a new line of its own, which is how JSON Lines files keep one value on each line:

```forth
: RECORD ( n -- )  OUT JSON{  S" n" OUT JSON-KEY  OUT JSON#  OUT }JSON  S\" \n" OUT $+! ;
1 RECORD  2 RECORD  OUT $@ TYPE  \ {"n":1}
\ {"n":2}
```

`JSON>S` gives the JSON text of any value in a document, and `JSON-TEXT` adds JSON text as one value, so a program can copy part of one document into another.

## CSV

`EACH-ROW` reads CSV a row at a time, from an open file or from standard input, and runs a word on each row. Save this as `people.csv`:

```csv people.csv
name,born
"Lovelace, Ada",1815
Grace Hopper,1906
```

The word gets each field of the row as a string, and then the number of fields. Each row here has two, so `.ROW` drops the number and prints the two fields:

```forth
: .ROW ( addr1 u1 addr2 u2 n -- )  DROP 2SWAP TYPE ." : " TYPE CR ;
S" people.csv" R/O OPEN-FILE THROW VALUE PEOPLE
PEOPLE ' .ROW EACH-ROW  \ name: born
\ Lovelace, Ada: 1815
\ Grace Hopper: 1906
PEOPLE CLOSE-FILE THROW
```

A field in double quotes can hold commas and line breaks, and two double quotes in a row stand for one. The strings only last until the word finishes, so copy any that you want to keep.

To read tab-separated values, store a tab in `CSV-SEPARATOR` with `9 TO CSV-SEPARATOR`. `READ-CSV`, which Gforth has as well, is another way to read CSV: it takes a file's name, and runs a word on each field, along with the field's place in its row and the row's number.

`.QUOTED-CSV` prints a field in double quotes, with each double quote in it written twice, so a program can write CSV a field at a time:

```forth
: .PERSON ( addr u n -- )  >R .QUOTED-CSV  CSV-SEPARATOR EMIT  R> 0 .R CR ;
S" Lovelace, Ada" 1815 .PERSON  \ "Lovelace, Ada",1815
```

`OUTFILE-EXECUTE` runs a word with everything that it prints going to a file instead of the screen, so the same word writes a CSV file:

```forth
: .PEOPLE ( -- )  ." name,born" CR  S" Lovelace, Ada" 1815 .PERSON  S" Grace Hopper" 1906 .PERSON ;
S" born.csv" W/O CREATE-FILE THROW VALUE BORN
' .PEOPLE BORN OUTFILE-EXECUTE
BORN CLOSE-FILE THROW
S" born.csv" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ name,born
\ "Lovelace, Ada",1815
\ "Grace Hopper",1906
```

Printing goes back to the screen afterwards, even if the word throws an exception. The file can be a pipe from `OPEN-PIPE` or a socket too, and `>STRING-EXECUTE` leaves what a word prints as a string instead.

## Reports

A number between the `%` and the letter of one of `FORMAT`'s placeholders is a width, the fewest columns that the value takes up. Values line up on the right, or on the left with a `-` in front of the width, and a `.` and a number after it is the precision, such as how many decimal places `%f` writes. That's enough to print a table a row at a time:

```forth
: .ITEM ( addr u n -- ) ( F: r -- )  S" %-8s%4d%9.2f" FORMAT TYPE CR ;
S" Apples" 12 0.5E0 .ITEM  \ Apples    12     0.50
S" Pears" 3 1.25E0 .ITEM  \ Pears      3     1.25
```

When the widths aren't known ahead of time, print a tab between the cells and let `TABULATE` work them out. It pads each column to its widest cell, and puts a column on the right when it holds numbers, so a heading sits over its numbers. With `>STRING-EXECUTE`, it lines up anything that a word prints:

```forth
: .FRUIT ( addr u n -- )  >R TYPE 9 EMIT R> . CR ;
: .FRUITS ( -- )  ." Fruit" 9 EMIT ." Count" CR  S" Apples" 12 .FRUIT  S" Watermelons" 3 .FRUIT ;
' .FRUITS >STRING-EXECUTE  2DUP TABULATE  2DUP TYPE  DROP FREE THROW  DROP FREE THROW  \ Fruit        Count
\ Apples          12
\ Watermelons      3
```

Both count columns on the screen, so a Chinese character, which takes two, still lines up. The strings that `>STRING-EXECUTE` and `TABULATE` leave are in memory reserved by `ALLOCATE`, so `FREE` gives each one back.

## Dates and times

`NOW` leaves the current time as Unix time, the number of seconds since the start of 1970 in UTC. It's a single number that means the same moment everywhere, so times are easy to store, compare and subtract. `S>TIME?` reads a date written as ISO 8601, the way JSON, logs and most web services write them, and `TIME>S` writes one, as ISO 8601 when its pattern is empty:

```forth
S" 2026-12-14T09:30:00Z" S>TIME? . .  \ -1 1797240600
1797240600 S" " TIME>S TYPE  \ 2026-12-14T09:30:00Z
```

Like `S>N?`, `S>TIME?` leaves a flag that says whether the string was a date. It reads an offset from UTC at the end of a time, such as `+01:00`, and takes a time without one as UTC. It also reads the dates in HTTP headers, so `S" Last-Modified" HTTP-HEADER@ S>TIME?` says when a web page last changed.

`TIME>S` takes the placeholders that the `date` command and C's `strftime` use, such as `%Y` for the year and `%B` for the name of the month. A `-` after the `%` leaves out a leading zero:

```forth
1797240600 S" %A %-d %B %Y, %H:%M" TIME>S TYPE  \ Monday 14 December 2026, 09:30
```

`TIME>DATE` takes a time apart into the second, minute, hour, day, month and year, in the order that `TIME&DATE` leaves them, and `DATE>TIME` puts them back together. A number past the end of its range carries over, so month 13 is January of the next year:

```forth
: NEXT-MONTH ( n -- n2 )  TIME>DATE >R 1+ R> DATE>TIME ;
1797240600 NEXT-MONTH S" %F" TIME>S TYPE  \ 2027-01-14
```

All of these work in UTC. `UTC-OFFSET` leaves how many seconds the computer's time zone is ahead of UTC at a given time, so adding it gives the local time, and `ZONE-OFFSET` does the same for a zone that you name. The offset changes with summer time, so it depends on the time as well as the zone:

```forth
1797240600 DUP S" Asia/Tokyo" ZONE-OFFSET + S" %H:%M in Tokyo" TIME>S TYPE  \ 18:30 in Tokyo
```

Zones have names such as `Asia/Tokyo` and `Europe/Paris` on Linux and macOS, while Windows has names of its own, such as `Tokyo Standard Time`.

`S>DURATION?` reads a duration such as `1h30m` or `250ms`, as Go writes them, and leaves it in milliseconds, which is what `MS` and `HTTP-TIMEOUT` take. `DURATION>S` writes one. A Unix time counts seconds, so multiply the difference between two times by 1000 to write it as a duration:

```forth
S" 1h30m" S>DURATION? . .  \ -1 5400000
S" 2026-12-25" S>TIME? DROP  S" 2026-12-14T09:30:00Z" S>TIME? DROP  -  1000 * DURATION>S TYPE  \ 10d14h30m
```

## Bytes, base64 and hashes

Ian's Forth keeps one character in each cell, so a string can hold text or bytes. A file opened with `BIN` reads bytes, from 0 to 255. `>UTF8` turns text into the bytes that UTF-8 uses for it, and `UTF8>` turns them back. The words for hexadecimal, base64 and hashes work on bytes:

```forth
S" café" >UTF8 >HEX TYPE  \ 636166c3a9
S" café" >UTF8 >BASE64 TYPE  \ Y2Fmw6k=
S" Y2Fmw6k=" BASE64> UTF8> TYPE  \ café
S" café" >UTF8 SHA256 >HEX TYPE  \ 850f7dc43910ff890f8879c0ed26fe697c93a067ad93a7d50f466a7028a9bf4e
```

Text that only has ASCII characters is the same as its bytes, so it doesn't need `>UTF8`. A character above 255 isn't a byte, so these words throw an exception for it rather than guess.

`SHA256` leaves the hash as 32 bytes, so `>HEX` shows it as the digits that `sha256sum` prints, and `SHA256` of a file opened with `BIN` gives the same hash. `>BASE64URL` writes the kind of base64 that goes in URLs and JSON Web Tokens, and `BASE64>` reads either kind. `HMAC-SHA256` signs a message with a secret key, as many web services ask you to, and leaves bytes too, so the signature can be written however the service wants it:

```forth
S" GET /orders" S" secret" HMAC-SHA256 >HEX TYPE  \ 6437ed8bb9899709b3d01886ef60e4f7acbf8a8bf5817b12a3b1df41c737a890
S" GET /orders" S" secret" HMAC-SHA256 >BASE64URL TYPE  \ ZDfti7mJlwmz0BiG72Dk96y_iov1gXsSo7HfQcc3qJA
```

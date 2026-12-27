Ian's Forth has words for the text and data that programs work with: strings of any length, regular expressions, lists and tables, JSON, XML, CSV, statistics and charts, dates and times, bytes, with their hashes and checksums, compressed files and archives, and big integers. This guide goes through each of them. It assumes you've read the [tutorial](Tutorial.md), and a few of its examples use `-n` from the [scripting guide](Scripting.md) to work through what's piped into them.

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

`COMPARE` leaves 0 when two strings are the same, and -1 or 1 to say which comes first. `CAPSCOMPARE` does the same but takes no notice of capitals, which suits commands that people type:

```forth
S" Help" S" HELP" COMPARE .  \ 1
S" Help" S" HELP" CAPSCOMPARE .  \ 0
```

`UPPER`, `LOWER` and `CAPSCOMPARE` follow Unicode's rules for every language that has capitals, so the German ß becomes SS. `CASEFOLD` leaves text in the form that `CAPSCOMPARE` compares, which suits the keys of a table that shouldn't mind capitals. Two strings can also look the same but be written differently, as é can be one character or an e followed by an accent that goes over it, and `>NFC` writes both the same way:

```forth
S" Straße" UPPER TYPE  \ STRASSE
S" Straße" CASEFOLD TYPE  \ strasse
CREATE COMBINED 'e' , $301 ,
COMBINED 2 >NFC S" é" COMPARE .  \ 0
```

`SPLIT` runs a word on each piece of a string between a character:

```forth
: .PIECE ( addr u -- )  ." [" TYPE ." ] " ;
S" red,green,blue" ',' ' .PIECE SPLIT  \ [red] [green] [blue]
```

`SCAN` leaves the rest of a string from the first place a character is, and `SKIP` skips past any of a character at the start. `LETTER?`, `SPACE?`, `UPPER?` and `LOWER?` check what kind of character something is, in any language, `XC-CATEGORY` leaves the two letters of Unicode's name for its kind, and `DIGIT?` leaves the value of a digit:

```forth
S" key=value" '=' SCAN 1 /STRING TYPE  \ value
S"    indented" BL SKIP TYPE  \ indented
CHAR é LETTER? .  \ -1
CHAR € XC-CATEGORY TYPE  \ Sc
CHAR 7 DIGIT? . .  \ -1 7
```

The strings that `S"` makes outside a definition don't last, and neither do the ones that `FORMAT`, `N>S` and `UPPER` leave, as [Memory and Resources](Memory.md) explains: one from `S"` lasts until your task has read eight more, and the others until it runs another word that might make one. To keep a string, copy it with `SAVE-MEM`, or keep it in a variable, which also builds one up a piece at a time. `$!` stores a copy of a string in a variable, `$+!` adds to the end of it, and `$@` gives it back:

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

To read text a piece at a time, as a parser does, `SCANNER` makes a scanner, which keeps a position in its text. `SCAN?` reads what a pattern matches right at the position, and moves past it:

```forth
S" width=80" SCANNER VALUE SETTING
S" \w+" SETTING SCAN? DROP 0 GROUP TYPE  \ width
S" =(\d+)" SETTING SCAN? DROP 1 GROUP TYPE  \ 80
SETTING FREE THROW
```

The [parser tutorial](Parser.md) writes a calculator with one.

## Lists and tables

A table keeps a value under each string you give it. `TABLE!` stores a value under a string, and `TABLE@` leaves the value and a flag that says whether there was one. `TABLE+!` adds to the value under a string, starting from 0 the first time, so this counts how many times it sees each color:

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

The table keeps its own copy of each string, so the strings that you store values under don't have to last, like the lines that `-n` gives.

`COPY-KEYS`, `KEEP-KEYS` and `REMOVE-KEYS` combine two tables by changing the second one. `COPY-KEYS` stores every key of the first table in the second, `KEEP-KEYS` keeps only the keys that both have, and `REMOVE-KEYS` removes the keys that the first one has. This finds the stations that reported yesterday but not today:

```forth
TABLE VALUE YESTERDAY  TABLE VALUE TODAY  TABLE VALUE SILENT
1 S" north" YESTERDAY TABLE!  1 S" harbor" YESTERDAY TABLE!
1 S" north" TODAY TABLE!  1 S" hill" TODAY TABLE!
YESTERDAY SILENT COPY-KEYS  TODAY SILENT REMOVE-KEYS
SILENT ' .COUNT EACH-KEY  \ harbor 1
```

The word that `EACH-KEY` runs mustn't store anything in the table it's going through, or remove anything from it, since `EACH-KEY` reads the table itself as it goes. If the word does, `EACH-KEY` throws -21. To remove keys as you go, collect them in another table and remove them all afterwards. This takes the colors seen only once out of `SEEN`:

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

A heap is a vector kept in an order where its first item is always the one that goes first. `HEAP-PUSH` adds an item and `HEAP-POP` takes the first one off, both quickly however many items there are, which makes a priority queue. This keeps the three largest numbers it's given, by taking the smallest off whenever there are more than three:

```forth
VECTOR VALUE TOP
: KEEP ( n -- )  TOP ['] < HEAP-PUSH  TOP @ 3 > IF  TOP ['] < HEAP-POP DROP  THEN ;
5 KEEP  42 KEEP  7 KEEP  19 KEEP  3 KEEP  30 KEEP
: .TOP ( -- )  BEGIN  TOP @  WHILE  TOP ['] < HEAP-POP .  REPEAT ;
.TOP  \ 19 30 42
```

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

## Reading JSON

The words for JSON are in a word list of their own, so put it in the search order first with `ALSO JSON`. Their names all have `JSON` in them, which keeps them apart from a program's own words, and a program that uses `ALSO JSON` gets a warning for a word of its own with one of their names, since `ALSO JSON` hides it. Save this as `users.json`:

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

The words that read a value take a path to the value, and the handle on top of it. A path has a key after each dot, and an index in brackets that counts from 0:

```forth
S" users[0].name" DOC JSON$@ TYPE  \ Ada
S" users[1].born" DOC JSON@ .  \ 1906
S" users" DOC JSON-COUNT .  \ 2
```

`JSON$@` reads a string, and `JSON@` reads a whole number, or -1 for true and 0 for false. `JSONF@` reads any number onto the float stack, and `JSON-COUNT` tells how many items an array has, or how many keys an object has.

With `FORMAT` to fill in the index, a loop can go through every item. `FREE` gives the document back at the end:

```forth
: .USERS ( -- )
    S" users" DOC JSON-COUNT 0 ?DO
        I S" users[%d].name" FORMAT DOC JSON$@ TYPE SPACE
        I S" users[%d].born" FORMAT DOC JSON@ . CR
    LOOP ;
.USERS  \ Ada 1815
\ Grace 1906
DOC FREE THROW
```

`JSON?` checks whether there's a value at a path at all, and `JSON-TYPE` tells what kind of value it is. To read JSON that's piped into a program, use `STDIN SLURP-FID` in place of `SLURP-FILE`.

`EACH-JSON` runs a word on the path to each item of an array, or each value of an object, so a loop doesn't need `FORMAT` or `JSON-COUNT`. The paths start from the outside of the document, ready for the other JSON words:

```forth
: .PATH ( addr u -- )  TYPE SPACE ;
S\" {\"red\":3,\"green\":[1,2]}" S>JSON VALUE COUNTS
S" " COUNTS ' .PATH EACH-JSON  \ red green
S" green" COUNTS ' .PATH EACH-JSON  \ green[0] green[1]
COUNTS FREE THROW
```

A file of JSON Lines, or any file too big to read into a string, can be read a value at a time. Save this as `readings.jsonl`:

```json readings.jsonl
{"station": "ws-07", "temp": 21}
{"station": "ws-12", "temp": -3}
```

`EACH-JSON-VALUE` reads each value in an open file in turn, and runs a word on a handle to it. The handle only lasts until the word finishes, so the word doesn't free it, and copies anything it needs to keep:

```forth
: .READING ( json -- )  >R  S" station" R@ JSON$@ TYPE SPACE  S" temp" R> JSON@ . CR ;
S" readings.jsonl" R/O OPEN-FILE THROW VALUE READINGS
READINGS ' .READING EACH-JSON-VALUE  \ ws-07 21
\ ws-12 -3
READINGS CLOSE-FILE THROW
```

`EACH-JSON-ITEM` takes a path as well, and runs a word on each item of the array, or each value of the object, at that path, with the path to it. Only one item is in memory at a time, however long the array is:

```forth
: .USER ( addr u json -- )  >R TYPE ." : " S" name" R> JSON$@ TYPE CR ;
S" users.json" R/O OPEN-FILE THROW VALUE USERS
S" users" USERS ' .USER EACH-JSON-ITEM  \ users[0]: Ada
\ users[1]: Grace
USERS CLOSE-FILE THROW
```

A `[*]` in the path stands for every index, so `[*].readings` goes through the readings of every record in an array. `READ-JSON` reads just the next value, and leaves a handle to free with `FREE` and a flag that's false at the end of the file. All three read from any file id, such as a pipe, a socket or `STDIN`. When a file ends partway through a value, they throw exception -39, and the message tells where the value started.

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

`WRITE-JSON` writes what a variable holds so far to an open file, and empties it, and the words go on from where they were, so a document too big for a string is written a part at a time:

```forth
VARIABLE PART
S" squares.json" W/O CREATE-FILE THROW VALUE SQUARES
: WRITE-SQUARES ( n -- )  PART JSON[  0 ?DO  I I * PART JSON#  PART SQUARES WRITE-JSON THROW  LOOP  PART ]JSON  PART SQUARES WRITE-JSON THROW ;
5 WRITE-SQUARES  SQUARES CLOSE-FILE THROW
S" squares.json" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ [0,1,4,9,16]
PART $FREE
```

When a value at the top level ends, `WRITE-JSON` writes a line break after it, so values written one after another make a JSON Lines file that `EACH-JSON-VALUE` reads back.

`JSON>S` gives the JSON text of any value in a document, and `JSON-TEXT` adds JSON text as one value, so a program can copy part of one document into another.

## Reading XML

The words for XML are in a word list of their own, like the ones for JSON, so put it in the search order with `ALSO XML`. Save this news feed as `feed.xml`:

```xml feed.xml
<?xml version="1.0" encoding="UTF-8"?>
<rss version="2.0">
  <channel>
    <title>Ada's Notes</title>
    <item>
      <title>On the Analytical Engine</title>
      <link>https://example.com/engine</link>
      <pubDate>Mon, 14 Dec 2026 09:30:00 GMT</pubDate>
    </item>
    <item>
      <title>Notes &amp; Translations</title>
      <link>https://example.com/notes</link>
      <pubDate>Tue, 15 Dec 2026 08:00:00 GMT</pubDate>
    </item>
  </channel>
</rss>
```

`S>XML` reads XML text and leaves a handle to the document, as `S>JSON` does:

```forth
ALSO XML
S" feed.xml" SLURP-FILE  2DUP S>XML VALUE FEED  DROP FREE THROW
```

A path to an element is written like a path in JSON. It starts inside the outermost element, which is `rss` here, and has the name of an element after each dot, with an index in brackets, counting from 0, when there's more than one with that name. `XML$@` leaves the text of an element, with `&amp;` and the other entities turned into the characters they stand for, and `XML-COUNT` tells how many elements a path leads to:

```forth
S" channel.title" FEED XML$@ TYPE  \ Ada's Notes
S" channel.item[1].title" FEED XML$@ TYPE  \ Notes & Translations
S" channel.item" FEED XML-COUNT .  \ 2
```

An attribute goes at the end of a path, after `.@`, or after `@` for an attribute of the outermost element:

```forth
S" @version" FEED XML$@ TYPE  \ 2.0
```

With `FORMAT` to fill in the index, a loop can go through every item. The dates in a feed are written the way email writes them, which `S>TIME?` reads:

```forth
: .ITEMS ( -- )
    S" channel.item" FEED XML-COUNT 0 ?DO
        I S" channel.item[%d].pubDate" FORMAT FEED XML$@ S>TIME? DROP S" %-d %b" TIME>S TYPE ." : "
        I S" channel.item[%d].title" FORMAT FEED XML$@ TYPE CR
    LOOP ;
.ITEMS  \ 14 Dec: On the Analytical Engine
\ 15 Dec: Notes & Translations
FEED FREE THROW
```

`XML?` checks whether there's an element or an attribute at a path, for when there might not be one, since `XML$@` and `XML-COUNT` throw when there's nothing there. `XML-NAME@` gives the names of the elements inside one, for documents whose names you don't know in advance. A prefix is part of a name, as in `atom:link`. The DOCTYPE is skipped, so the entities that it defines stay as they're written.

`S>XML` needs the whole document in a string. `EACH-XML-ELEMENT` reads an open file as it goes instead, and runs a word on each element at a path as soon as the element ends, with a handle to that element alone. The path is written as for `S>XML`, without indexes or attributes, so `channel.item` is each item in turn:

```forth
: .TITLE ( xml -- )  S" title" ROT XML$@ TYPE CR ;
S" feed.xml" R/O OPEN-FILE THROW VALUE FEED-FILE
S" channel.item" FEED-FILE ' .TITLE EACH-XML-ELEMENT  \ On the Analytical Engine
\ Notes & Translations
FEED-FILE CLOSE-FILE THROW
```

The handle is freed when the word finishes, so copy anything you want to keep. Only the element at hand is in memory, so a feed of a million items needs no more room than a feed of two.

`EACH-XML-EVENT` goes a level lower, and runs a word on each start tag, each run of text and each end tag, with `XML-START`, `XML-TEXT` or `XML-END` to say which. This counts the items without building any of them:

```forth
VARIABLE ITEMS
: ?ITEM ( addr u xml n -- )  NIP XML-START = IF  S" item" COMPARE 0= IF  1 ITEMS +!  THEN  ELSE  2DROP  THEN ;
S" feed.xml" R/O OPEN-FILE THROW TO FEED-FILE
FEED-FILE ' ?ITEM EACH-XML-EVENT  ITEMS ?  \ 2
FEED-FILE CLOSE-FILE THROW
```

Both check the XML as `S>XML` does, but they find a problem only when they reach it, after running the word on everything before it. A program that mustn't act on part of a broken document can read it once to check it, and again to act on it.

There are no words that write XML, because `FORMAT` and `>HTML`, which turns `&`, `<` and the other characters that XML gives a meaning to into entities, write it as easily as any other text:

```forth
S" Fish & Chips" >HTML S" <title>%s</title>" FORMAT TYPE  \ <title>Fish &amp; Chips</title>
```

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

CSV that's already in memory, such as the body of a page that `HTTP-GET` fetched, becomes a file that `EACH-ROW` reads with `S>FILE`:

```forth
S\" item,price\nbread,2\n" S>FILE VALUE PRICES
PRICES ' .ROW EACH-ROW  \ item: price
\ bread: 2
PRICES CLOSE-FILE THROW
```

To read tab-separated values, store a tab in `CSV-SEPARATOR` with `9 TO CSV-SEPARATOR`. `READ-CSV`, which Gforth has as well, is another way to read CSV: it takes a file's name, and runs a word on each field, along with the field's place in its row and the row's number.

`WRITE-ROW` writes a row to an open file. It takes the fields as strings and then the number of fields, as `EACH-ROW` gives them, and puts quotes only around the fields that need them:

```forth
S" readings.csv" W/O CREATE-FILE THROW VALUE SHEET
S" station" S" temp" S" note" 3 SHEET WRITE-ROW THROW
S" ws-07" S" 21.5" S" roof, north" 3 SHEET WRITE-ROW THROW
SHEET CLOSE-FILE THROW
S" readings.csv" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ station,temp,note
\ ws-07,21.5,"roof, north"
```

`.CSV` prints a field as `WRITE-ROW` writes one, in double quotes only if it needs them, so a program can write CSV a field at a time, and print each number as it comes rather than make it into a string first:

```forth
: .PERSON ( addr u n -- )  >R .CSV  CSV-SEPARATOR EMIT  R> 0 .R CR ;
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
\ Grace Hopper,1906
```

`.QUOTED-CSV` always puts the quotes in, for a program that reads the file back expecting them.

Printing goes back to the screen afterwards, even if the word throws an exception. The file can be a pipe from `OPEN-PIPE` or a socket too, and `>STRING-EXECUTE` leaves what a word prints as a string instead. `$>FILE` makes a file that adds what's written to it to the string in a variable, so the same word can add CSV to a string that the program is building, such as the body of a request:

```forth
VARIABLE BODY
BODY $>FILE VALUE BODY-FILE
' .PEOPLE BODY-FILE OUTFILE-EXECUTE  BODY-FILE CLOSE-FILE THROW
BODY $@ TYPE  \ name,born
\ "Lovelace, Ada",1815
\ Grace Hopper,1906
BODY $FREE
```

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
' .FRUITS >STRING-EXECUTE  2DUP TABULATE TYPE  DROP FREE THROW  \ Fruit        Count
\ Apples          12
\ Watermelons      3
```

Both count columns on the screen, so a Chinese character, which takes two, still lines up. The string that `>STRING-EXECUTE` leaves is in memory reserved by `ALLOCATE`, so `FREE` gives it back, but `TABULATE` works out a short-lived string from the one it's given, as `FORMAT` does.

## Templates

Some reports are mostly text with a few values in it, such as a letter, a web page or a file of code that a program writes. Those are easier to write as the text they'll be, with the code that fills them in where its value goes. `TEMPLATE` turns a string like that into a word: the text prints as it is, and the code between `{{` and `}}` runs where it sits, so that what the code prints lands there. A template usually lives in a file of its own, which `TEMPLATE-FILE` reads:

```text stock.txt
In stock:
{{ STOCK [: ( addr u n -- ) }}
  {{ -ROT TYPE }}: {{ . }}
{{ ;] EACH-KEY }}
That's all.
```

```forth
TABLE VALUE STOCK
12 S" apples" STOCK TABLE!  3 S" pears" STOCK TABLE!
S" stock.txt" TEMPLATE-FILE CONSTANT STOCK-REPORT
STOCK-REPORT EXECUTE
\ In stock:
\ apples: 12
\ pears: 3
\ That's all.
```

The code in all the blocks goes into one definition, so the quotation that `EACH-KEY` runs starts in one block and ends in another, with a line of text in between. A line with nothing on it but blocks, and spaces before or after them, doesn't print its line break, so the lines that start and end the quotation don't leave blank lines, while a space or a tab between two blocks prints as it is, so a line can hold a row of a table. `EXECUTE` runs a template, `>STRING-EXECUTE` makes a string of what it prints, and `OUTFILE-EXECUTE` writes it to a file.

In a web page, what the code prints has to be escaped, or a name such as `<script>` would become part of the page. Templates made while `HTML-ESCAPE` is `TRUE` escape what their code prints, while their own text prints as it is. As Go's html/template does, they follow the page as it's printed, and escape each value to suit where it lands. In text and attributes, that's what `>HTML` does. A link has to start with `http:`, `https:` or `mailto:`, or have no scheme, or it becomes `#ZgotmplZ`, Go's marker, so `javascript:` can't get in:

```forth
TRUE TO HTML-ESCAPE
S" <a href='{{ TYPE }}'>{{ TYPE }}</a>" TEMPLATE CONSTANT LINK
FALSE TO HTML-ESCAPE
S" Fish & Chips" S" /menu?dish=fish&chips" LINK EXECUTE  \ <a href='/menu?dish=fish&amp;chips'>Fish &amp; Chips</a>
S" Click me" S" javascript:alert(1)" LINK EXECUTE  \ <a href='#ZgotmplZ'>Click me</a>
```

In a script, text goes in as a JavaScript string and a number as a number, so the text can't end the script or run code of its own:

```forth
TRUE TO HTML-ESCAPE
S" <script>const user = {{ TYPE }}, visits = {{ . }};</script>" TEMPLATE CONSTANT GREETER
FALSE TO HTML-ESCAPE
3 S" </script>" GREETER EXECUTE  \ <script>const user = "\u003c\/script\u003e", visits = 3;</script>
```

Styles, URLs in a query, and the names of attributes get escaping of their own, which `HTML-ESCAPE`'s help goes through. `RAW-TYPE` prints HTML that the program made and trusts, such as the page that another template made, without escaping it.

## Analysis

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

Zones have names such as `Asia/Tokyo` and `Europe/Paris` on Linux and macOS, while Windows has names of its own, such as `Tokyo Standard Time`. An empty name means the computer's own zone, the one `UTC-OFFSET` uses.

`TIME>ZONE-DATE` takes a time apart as a clock in a zone shows it, and `ZONE-DATE>TIME` puts a date and time in a zone back together, carrying over as `DATE>TIME` does. Between them, they add days, months and years in a zone. That keeps the time on the clock when summer time starts or ends along the way, where adding the seconds in a month doesn't:

```forth
: NEW-YORK ( -- addr u )  S" America/New_York" ;
: .NEW-YORK ( n -- )  DUP NEW-YORK ZONE-OFFSET +  S" %F %R" TIME>S TYPE ;
: MONTH-LATER ( n -- n2 )  NEW-YORK TIME>ZONE-DATE  >R 1+ R>  NEW-YORK ZONE-DATE>TIME ;
S" 2027-03-01T09:30:00-05:00" S>TIME? DROP CONSTANT LESSON
LESSON MONTH-LATER .NEW-YORK  \ 2027-04-01 09:30
LESSON 31 86400 * + .NEW-YORK  \ 2027-04-01 10:30
```

A month after January 31 is March 3, since February 31 carries over into March:

```forth
0 30 9 31 1 2027 NEW-YORK ZONE-DATE>TIME MONTH-LATER .NEW-YORK  \ 2027-03-03 09:30
```

When the clocks go forward, the times that they skip never happen, so `ZONE-DATE>TIME` moves one of them forward by as much as the clocks went forward, and half past two on the morning that summer time starts is half past three. When the clocks go back, the times that they repeat happen twice, and it takes the earlier one, from before the clocks went back. Either way, every date and time in a zone means one moment:

```forth
0 30 2 14 3 2027 NEW-YORK ZONE-DATE>TIME .NEW-YORK  \ 2027-03-14 03:30
0 30 1 7 11 2027 NEW-YORK ZONE-DATE>TIME S" %R UTC" TIME>S TYPE  \ 05:30 UTC
```

`S>DURATION?` reads a duration such as `1h30m` or `250ms`, as Go writes them, and leaves it in milliseconds, which is what `MS` and `HTTP-TIMEOUT` take. `DURATION>S` writes one. A Unix time counts seconds, so multiply the difference between two times by 1000 to write it as a duration:

```forth
S" 1h30m" S>DURATION? . .  \ -1 5400000
S" 2026-12-25" S>TIME? DROP  S" 2026-12-14T09:30:00Z" S>TIME? DROP  -  1000 * DURATION>S TYPE  \ 10d14h30m
```

## Bytes, base64 and hashes

Ian's Forth keeps one character in each cell, whatever the character, so a string can hold text or bytes, and bytes are simply characters from 0 to 255. A file opened with `BIN` reads and writes bytes. `>UTF8` turns text into the bytes that UTF-8 uses for it, and `UTF8>` turns them back. The words for hexadecimal, base64 and hashes work on bytes:

```forth
S" café" >UTF8 >HEX TYPE  \ 636166c3a9
S" café" >UTF8 >BASE64 TYPE  \ Y2Fmw6k=
S" Y2Fmw6k=" BASE64> UTF8> TYPE  \ café
S" café" >UTF8 SHA256 >HEX TYPE  \ 850f7dc43910ff890f8879c0ed26fe697c93a067ad93a7d50f466a7028a9bf4e
```

Text that only has ASCII characters is the same as its bytes, so it doesn't need `>UTF8`. A character above 255 isn't a byte, so these words throw exception -12 for it rather than guess, and so does `WRITE-FILE` to a file opened with `BIN`, before it writes anything.

Windows, and some file formats, keep text as UTF-16 instead, with two bytes to most characters. `>UTF16` and `UTF16>` convert it, lowest byte first, as Windows has it:

```forth
S" Hi" >UTF16 >HEX TYPE  \ 48006900
S" 48006900" HEX> UTF16> TYPE  \ Hi
```

Text that a C function leaves in its own memory comes out as bytes with `NATIVE>BYTES`, ready for `UTF8>` or `UTF16>`, as [Calling C](CallingC.md) shows.

Bytes that come from outside the program can be damaged or cut short, so the words that decode them check as they go. `UTF8>`, `UTF16>`, `HEX>`, `BASE64>` and the others throw exception -273 for bytes that aren't what they should be, and -39 for bytes that end partway through, as a message arriving over a socket can, so a program can tell "wait for the rest" from "give up". Either way, the message says where the trouble starts:

```forth
S" 636166c3" HEX> ' UTF8> CATCH .  2DROP  \ -39
S" 636166c328" HEX> UTF8>  \ UTF8>: Requires UTF-8, not the malformed character at index 3.
```

Reading text is more forgiving. A file opened without `BIN`, or a `UTF8` layer from `OPEN-TEXT` over a socket or a program's output, puts the replacement character, `�`, in place of each broken sequence, so one bad byte in a log doesn't stop a program reading the rest. To find out whether the bytes are good instead, read them through `UTF8 STRICT`, which leaves -273 at the first bad one, or open the file with `BIN` and use `UTF8>`.

`SHA256` leaves the hash as 32 bytes, so `>HEX` shows it as the digits that `sha256sum` prints, and `SHA256` of a file opened with `BIN` gives the same hash. `>BASE64URL` writes the kind of base64 that goes in URLs and JSON Web Tokens, and `BASE64>` reads either kind. `HMAC-SHA256` signs a message with a secret key, as many web services ask you to, and leaves bytes too, so the signature can be written however the service wants it:

```forth
S" GET /orders" S" secret" HMAC-SHA256 >HEX TYPE  \ 6437ed8bb9899709b3d01886ef60e4f7acbf8a8bf5817b12a3b1df41c737a890
S" GET /orders" S" secret" HMAC-SHA256 >BASE64URL TYPE  \ ZDfti7mJlwmz0BiG72Dk96y_iov1gXsSo7HfQcc3qJA
```

`SHA512` and `HMAC-SHA512` work the same way, with a longer hash. `SHA1` and `MD5` are broken for security, since people can make two strings with the same hash, but they're still fine for finding damaged data and for the protocols that ask for them. A WebSocket server answers each new connection with the SHA-1 of the key that the browser sent, in base64:

```forth
S" dGhlIHNhbXBsZSBub25jZQ==258EAFA5-E914-47DA-95CA-C5AB0DC85B11" SHA1 >BASE64 TYPE  \ s3pPLMBiTxaQ9kYGzzhZRbK+xOo=
```

`>BASE32` and `BASE32>` work like the base64 words, with only capital letters and the digits 2 to 7, so that people can read the text out and type it in.

The words so far take a whole string at once. For a file that's too big to hold in one string, or bytes that arrive a piece at a time, `OPEN-BASE64` and `OPEN-HEX` leave a file id that writes what's written to it as base64 or hexadecimal to the file under it, as it goes. That file stays open, and yours, so close it after the new one, or let `OPEN-BASE64-EXECUTE` close the new one when a word ends and `CREATE-FILE-EXECUTE` close the file under it. `COPY-FID` copies a whole file through, a block at a time:

```forth
S\" station,celsius\nws-07,21.5\n" S" readings.csv" SPIT-FILE
: COPY-READINGS ( fileid -- )  S" readings.csv" R/O BIN OPEN-FILE THROW  DUP ROT COPY-FID THROW  CLOSE-FILE THROW ;
: ENCODE-READINGS ( fileid -- )  ['] COPY-READINGS OPEN-BASE64-EXECUTE ;
S" readings.b64" W/O ' ENCODE-READINGS CREATE-FILE-EXECUTE
S" readings.b64" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ c3RhdGlvbixjZWxzaXVzCndzLTA3LDIxLjUK
```

`OPEN-HMAC` signs bytes as they're written in the same way, with a key and `' HMAC-SHA256`, `' HMAC-SHA1` or `' HMAC-SHA512`, and `DIGEST` leaves the signature so far. However the message is split, the signature is the one that `HMAC-SHA256` gives for all of it at once:

```forth
S" secret" ' HMAC-SHA256 OPEN-HMAC VALUE SIGNER
S" GET " SIGNER WRITE-FILE THROW  S" /orders" SIGNER WRITE-FILE THROW
SIGNER DIGEST >HEX TYPE  \ 6437ed8bb9899709b3d01886ef60e4f7acbf8a8bf5817b12a3b1df41c737a890
SIGNER CLOSE-FILE THROW
```

`OPEN-HASH` does the same for `SHA256` and the other hashes, without a key, as [Streams](Scripting.md#streams) shows.

## Numbers in bytes

File formats and network protocols keep each number in a few bytes. `BE@` reads a number from the bytes most significant first, as most of them write it, and `LE@` reads one least significant first, as zip files and WAV sounds do. `SLICE` takes the bytes that a number is in, by where they start and how many there are, and throws exception -39 if they'd go past the end, so a short or damaged file can't make a program read what isn't there. A PNG picture has its width and height in 4 bytes each, 16 bytes into the file, and `SAVE-MEM` keeps the short-lived bytes that `HEX>` leaves for the lines after:

```forth
S" 89504e470d0a1a0a0000000d494844520000012c000000c8" HEX> SAVE-MEM 2CONSTANT PNG
PNG 16 4 SLICE BE@ .  \ 300
PNG 20 4 SLICE BE@ .  \ 200
PNG 24 4 ' SLICE CATCH .  2DROP 2DROP  \ -39
```

A file opened with `BIN` has its bytes in the same form, one to a character, so `SLURP-FID` leaves bytes that these words read.

The numbers come out unsigned, and `SIGN-EXTEND` makes one negative when its top bit is set. `BE!` and `LE!` write a number into bytes, ready for `WRITE-FILE`:

```forth
S" ff38" HEX> BE@ 2 SIGN-EXTEND .  \ -200
CREATE FRAME 4 CHARS ALLOT
1000 FRAME 4 LE!  FRAME 4 >HEX TYPE  \ e8030000
```

Protocol Buffers, WebAssembly and Go write numbers as varints, which take fewer bytes for smaller numbers. `>VARINT` writes one, and `VARINT@` reads one and leaves how many bytes it took, so you know where the next thing starts:

```forth
300 >VARINT >HEX TYPE  \ ac02
S" ac0205" HEX> VARINT@ . .  \ 2 300
```

`FBE@` and `FLE@` read a floating-point number from 4 or 8 bytes, C's `float` and `double`, or from the 2 bytes of a half-size one, and `FBE!` and `FLE!` write one. A sensor that sends its temperature as a 4-byte float, most significant byte first, can be read like this:

```forth
S" 41bc0000" HEX> FBE@ F.  \ 23.5
CREATE READING 4 CHARS ALLOT
-4.25E0 READING 4 FLE!  READING 4 >HEX TYPE  \ 000088c0
```

## Checksums

A checksum is a small number worked out from some bytes, which changes when any of them are damaged. `CRC32` is the one that zip, gzip and PNG files use, and `ADLER32` is the one that zlib uses:

```forth
S" 123456789" CRC32 HEX.  \ $CBF43926
```

`OPEN-HASH` works out a checksum as bytes are written to it, with `' CRC32` or `' ADLER32`, and `CHECKSUM` leaves it so far. However the bytes are split, it's the number that `CRC32` or `ADLER32` gives for all of them, so `COPY-FID` into it checks a file of any size without reading all of it into memory:

```forth
' CRC32 OPEN-HASH VALUE CHECKED
S" 1234" CHECKED WRITE-FILE THROW  S" 56789" CHECKED WRITE-FILE THROW
CHECKED CHECKSUM HEX.  \ $CBF43926
CHECKED CLOSE-FILE THROW
```

Devices on serial lines usually use a CRC-16, of which there are many kinds. `CRC16-MODBUS` is the one that Modbus puts at the end of each message, low byte first:

```forth
CREATE REQUEST 8 CHARS ALLOT
S" 010300000001" HEX> REQUEST SWAP MOVE
REQUEST 6 CRC16-MODBUS  REQUEST 6 CHARS + 2 LE!
REQUEST 8 >HEX TYPE  \ 010300000001840a
```

A serial port carries bytes as they are, so `REQUEST 8 PORT WRITE-FILE THROW` sends the message, CRC and all, to a device on the port that `OPEN-SERIAL` left in `PORT`.

`CRC16-XMODEM` is the one that XMODEM and YMODEM file transfers use.

`FNV1A` is a quick hash that spreads strings evenly over its 64 bits. That suits sharing things out, such as choosing which of 8 servers keeps someone's data:

```forth
S" user-42" FNV1A 0 8 UM/MOD DROP .  \ 3
```

It's easy to make strings that have the same `FNV1A`, so use `SHA256` wherever someone might try.

## Compressed files and archives

`GZIP` compresses bytes in the format that the `gzip` command uses, and `GUNZIP` unpacks them, checking their CRC32 on the way. Both leave a short-lived string, as `FORMAT` does, so write it out or copy it with `SAVE-MEM` before your task runs another word that might make one. Write the bytes to a file opened with `BIN`, so that they go into it as they are:

```forth
VARIABLE LOG
: STATUS ( n -- code )  37 MOD 0= IF 500 ELSE 200 THEN ;
: LOG-LINE ( n -- )  DUP STATUS S" GET /page/%d %d" FORMAT LOG $+!  S\" \n" LOG $+! ;
: MAKE-LOG ( -- )  1000 0 DO  I LOG-LINE  LOOP ;
MAKE-LOG  LOG $@ NIP .  \ 17890
S" access.log.gz" W/O BIN CREATE-FILE THROW VALUE PACKED
LOG $@ GZIP  DUP .  PACKED WRITE-FILE THROW  \ 2249
PACKED CLOSE-FILE THROW
S" gzip -dc access.log.gz | tail -n 1" SYSTEM  \ GET /page/999 500
```

`OPEN-GUNZIP` unpacks a file as it's read, so `EACH-LINE` goes through a compressed log without unpacking all of it into memory first. It leaves an ior, as `OPEN-FILE` does. The file that it reads from stays open, as it does for Go's `gzip.NewReader`, so close it after the file that `OPEN-GUNZIP` leaves, or let `OPEN-GUNZIP-EXECUTE` and `OPEN-FILE-EXECUTE` close both:

```forth
VARIABLE FAILURES
: FAILED ( addr u -- )  S"  500" STRING-SUFFIX? IF 1 FAILURES +! THEN ;
: COUNT-FAILURES ( fileid -- )  ['] FAILED EACH-LINE ;
: UNPACKED ( fileid -- )  ['] COUNT-FAILURES OPEN-GUNZIP-EXECUTE ;
S" access.log.gz" R/O ' UNPACKED OPEN-FILE-EXECUTE
FAILURES @ .  \ 28
```

`OPEN-GZIP` compresses as it writes, so a program writes a big log or report compressed without holding all of it in memory, and the bytes come out the same as the ones `GZIP` leaves for all of it. It leaves an ior and leaves the file under it open, as `OPEN-GUNZIP` does, and `OPEN-GZIP-EXECUTE` closes the new file id when a word ends, which finishes the gzip data:

```forth
: WRITE-LOG ( fileid -- )  1000 0 DO  I DUP STATUS S" GET /page/%d %d" FORMAT  2 PICK WRITE-LINE THROW  LOOP  DROP ;
: PACK-LOG ( fileid -- )  ['] WRITE-LOG OPEN-GZIP-EXECUTE ;
S" streamed.log.gz" W/O BIN ' PACK-LOG CREATE-FILE-EXECUTE
S" cmp -s access.log.gz streamed.log.gz && echo same" SYSTEM  \ same
```

Until it's closed, the gzip data is cut off. One that's still open when the program ends, at `BYE` or the end of its file, is closed then, before the file under it, since Ian's Forth closes the files a program left open newest first, so `CLOSE-FILE` is for finishing it sooner. `FLUSH-FILE` writes out what it has so far, so that `zcat`, or `OPEN-GUNZIP` in another program, can read every line written up to then, as `tail -f` would. Each flush costs a few bytes and some of the compression, so flush when a reader needs the lines, rather than after each one.

`DEFLATE` and `INFLATE` do the same for deflate data without gzip's header, which is how zip files and PNG pictures keep it. `INFLATE` also reads the zlib format, which Python's `zlib.compress` writes.

`EACH-TAR-FILE` runs a word on the name of each file in a tar file, and `UNTAR-FILE` leaves what's in one of them. A tar file compressed with gzip, such as a `.tar.gz`, works too:

```forth
S" site/css" MAKE-DIR THROW
S" <h1>Hello</h1>" S" site/index.html" SPIT-FILE
S" h1 { color: teal }" S" site/css/style.css" SPIT-FILE
S" tar" S" czf" S" site.tar.gz" S" site/index.html" S" site/css/style.css" 5 RUN  DROP FREE THROW
: .NAME ( addr u -- )  TYPE CR ;
S" site.tar.gz" ' .NAME EACH-TAR-FILE  \ site/index.html
\ site/css/style.css
S" site/index.html" S" site.tar.gz" UNTAR-FILE  2DUP TYPE  DROP FREE THROW  \ <h1>Hello</h1>
```

`TAR-SYSTEM` reads an open tar file as a [file system](Scripting.md#file-systems), so `FILE-SYSTEM-EXECUTE` runs a word that reads files by name on what's inside it, without unpacking it to the disk. The tar file has to stay open while the file system is in use:

```forth
S" site.tar.gz" R/O BIN OPEN-FILE THROW VALUE SITE-TAR
SITE-TAR TAR-SYSTEM VALUE SITE
: .STYLES ( -- )  S" **/*.css" ['] .NAME GLOB ;
SITE ' .STYLES FILE-SYSTEM-EXECUTE  \ site/css/style.css
: .PAGE ( -- )  S" site/index.html" SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
SITE ' .PAGE FILE-SYSTEM-EXECUTE  \ <h1>Hello</h1>
SITE FREE THROW  SITE-TAR CLOSE-FILE THROW
```

`ZIP-SYSTEM` does the same for a zip file. A file opened in either is read from the archive as the program reads it, so it can be bigger than memory, and two can be open at once. Reaching a file in a `.tar.gz` means unpacking the tar file from its start, though, so for every file in turn, `EACH-TAR-ENTRY` is quicker. It reads the tar file once, from start to end, and runs a word on each file with its name and a file id that reads what's in it:

```forth
: .SIZE ( addr u fileid -- )  SLURP-FID  DUP .  DROP FREE THROW  TYPE CR ;
S" site.tar.gz" R/O BIN OPEN-FILE THROW VALUE SITE-ENTRIES
SITE-ENTRIES ' .SIZE EACH-TAR-ENTRY  \ 14 site/index.html
\ 18 site/css/style.css
SITE-ENTRIES CLOSE-FILE THROW
```

`EACH-TAR-ENTRY` closes the file id when the word returns, and skips whatever the word didn't read. It never goes back, so the tar file can come from a pipe, a socket or `STDIN >BYTES`, as [Streams](Scripting.md#streams) shows.

`EACH-ZIP-FILE` and `UNZIP-FILE` work the same way for zip files. A spreadsheet saved as `.xlsx` is a zip file of XML, and the text in its cells is in the file `xl/sharedStrings.xml`, so this word runs a word on each piece of text in a spreadsheet:

```forth
ALSO XML
: EACH-STRING ( xt sheet -- )
    {: xt sheet :}
    S" si" sheet XML-COUNT 0 ?DO
        I S" si[%d].t" FORMAT sheet XML$@ xt EXECUTE
    LOOP ;
: SHEET-STRINGS ( addr u xt -- )
    >R  S" xl/sharedStrings.xml" 2SWAP UNZIP-FILE  OVER >R  UTF8>  R> FREE THROW
    R> -ROT ['] EACH-STRING S>XML-EXECUTE ;
PREVIOUS
```

`S>XML-EXECUTE` reads the XML, runs `EACH-STRING` with the document on top of the stack, and gives the document back when `EACH-STRING` ends, even if the word that it runs on each string throws. `S" budget.xlsx" ' .NAME SHEET-STRINGS` would print each one on a line of its own.

`CREATE-ZIP-SYSTEM` goes the other way. It leaves a file system that puts the files made in it into a new zip file, so a word that `FILE-SYSTEM-EXECUTE` runs writes the archive's files with `SPIT-FILE`, `CREATE-FILE` and `WRITE-LINE`, or `COPY-FID` and `HTTP-SAVE`, just as it would write them on the disk. The zip file goes to an open file id as it's written, and `FREE` finishes it with the list of files that ends a zip file. Under `REPLACE-FILE-EXECUTE`, other programs read the old archive until the new one is whole:

```forth
: WRITE-STATIONS ( -- )
    S\" station,celsius\nws-07,21.5\n" S" stations/ws-07.csv" SPIT-FILE
    S\" station,celsius\nws-12,-3.0\n" S" stations/ws-12.csv" SPIT-FILE ;
: WRITE-ARCHIVE ( fileid -- )  CREATE-ZIP-SYSTEM  DUP ['] WRITE-STATIONS FILE-SYSTEM-EXECUTE  FREE THROW ;
S" stations.zip" W/O BIN ' WRITE-ARCHIVE REPLACE-FILE-EXECUTE
S" stations.zip" ' .NAME EACH-ZIP-FILE  \ stations/ws-07.csv
\ stations/ws-12.csv
```

An archive is written one file at a time, so `CREATE-FILE` gives -63 until the file before it is closed, and nothing in it can be read back until `FREE` has finished it. Folders come from the `/` in the names, as they do in zip files, so `stations/` needs no `MAKE-DIR`. Each file has the time from the task's clock when it was made, so under `FAKE-CLOCK-EXECUTE` the same files make the same archive byte for byte, and a build that checks its archives in only changes them when what's in them changes.

`CREATE-TAR-SYSTEM` does the same for a tar file, and `OPEN-GZIP` under it makes a `.tar.gz`. A tar file has each file's size ahead of what's in it, so the file system holds each file in memory, or in a temporary file once it passes 16 MiB, until `CLOSE-FILE`. `RESIZE-FILE` on a new file gives its size first, and then a big file goes straight through instead:

```forth
: WRITE-TAR ( fileid -- )  CREATE-TAR-SYSTEM  DUP ['] WRITE-STATIONS FILE-SYSTEM-EXECUTE  FREE THROW ;
: WRITE-PACKED ( fileid -- )  ['] WRITE-TAR OPEN-GZIP-EXECUTE ;
S" stations.tar.gz" W/O BIN ' WRITE-PACKED REPLACE-FILE-EXECUTE
: .SIZES ( fileid -- )  ['] .SIZE EACH-TAR-ENTRY ;
S" stations.tar.gz" R/O BIN ' .SIZES OPEN-FILE-EXECUTE  \ 27 stations/ws-07.csv
\ 27 stations/ws-12.csv
```

The words that unpack data throw an exception rather than fill memory when the result would be more than a string can hold, so a small file that unpacks to something huge does no harm.

## Data you didn't write

A file that someone sends you, an answer from a server or an upload can be damaged, cut short, or made to cause trouble, and the words in this guide expect that. Each format throws its own exception for input it can't read, with a message that says where the trouble starts, so `CATCH` can deal with it and `ERROR$` can tell the person who sent it:

```forth
ALSO JSON
S\" {\"station\": \"North ridge\", \"wind\": 12,}" ' S>JSON CATCH .  2DROP  \ -270
-270 ERROR$ TYPE  \ Invalid JSON at line 1, column 39: expected a key in double quotes.
PREVIOUS
```

The decoders tell input that stops partway apart from input that's wrong. `UTF8>` throws -39 for bytes that end in the middle of a character, as they can when they arrive from a socket a few at a time, and -273 for bytes that can never be UTF-8, so a program knows whether to wait for more or to give up:

```forth
S" 636166c3" HEX> ' UTF8> CATCH .  2DROP  \ -39
S" 636166c328" HEX> ' UTF8> CATCH .  2DROP  \ -273
```

`GUNZIP`, `INFLATE`, `PEM>` and `URL>` do the same, and the CSV words throw -39 for a file that ends inside quotes, while `BASE64>` and `BASE32>` are lenient, as most programs that read them are, so check that a key or a token decodes to as many bytes as it should.

Each reader also has limits, so that a few bytes of input can't make it nest forever, fill memory or work for minutes: JSON and XML nest up to 1,000 deep, a CSV row has up to 65,536 fields, a zip file lists up to 1,000,000 files, and `JSON@` refuses a number written with more than 4,300 digits. Each word's help gives its limits. A regular expression stops matching after `REGEX-TIMEOUT` milliseconds, 5,000 unless you change it, since some patterns backtrack for hours on text made for them, and `TIMEOUT-EXECUTE` puts a limit on everything a word does.

Archives keep each file's name as it was written, and the person who made one can write any name, such as `../../.profile`. `EACH-ZIP-FILE` and `EACH-TAR-FILE` give you those names as they are, so check one before you write a file by it on the disk. `ZIP-SYSTEM`, `TAR-SYSTEM` and `EACH-TAR-ENTRY` leave out names that start with `/` or have `..` in them, so a word that reads through them can't reach outside the archive. `EACH-TAR-FILE` and `EACH-TAR-ENTRY` read a tar file as they go, so they run your word on the files before any damage further on, and a program that should only act on a whole, sound archive runs one once to check, then again to act. `CREATE-ZIP-SYSTEM` and `CREATE-TAR-SYSTEM` won't write those names, or ones with a `\`, which programs on Windows take for a folder, or a drive letter such as `C:`, and they make no links, so an archive made with them unpacks the same everywhere.

## Secrets

`RANDOM` and `CHOOSE` are quick and repeatable, which suits games and tests, but someone who sees a few of their numbers can work out the rest. `RANDOM-BYTES` gets bytes from the operating system's secure generator instead, for anything that has to be hard to guess, such as a token in a link that resets a password:

```forth
32 RANDOM-BYTES >BASE64URL NIP .  \ 43
```

`UUID` makes a random name that nothing else will have. `UUID7` makes one that starts with the time, so they sort in the order they were made, which keeps a database's index tidy when they're its keys. Both write it as text, and `S>UUID?` reads that text back as the 16 bytes that a binary format or a database's key keeps, with a flag that says whether it was a UUID:

```forth
S" 0190a4f2-7c1e-7a3b-9d44-5e6f7a8b9c0d" S>UUID? .  >BASE64 TYPE  \ -1 AZCk8nweejudRF5veoucDQ==
S" 0190a4f2" S>UUID? . 2DROP  \ 0
```

A program shouldn't store passwords, but a key made from each one. A new program does that best with `PASSWORD-HASH` from the `crypto` package below, which uses Argon2id. `PBKDF2-SHA256` is built in for the formats and systems that already keep keys made with PBKDF2. It makes a key from a password and a salt, which is a few random bytes kept with the key, and takes many rounds, so that someone who gets the keys can't try passwords quickly. To check a password, make its key again and compare the keys with `DIGEST?`, which takes as long however much of them matches:

```forth
600000 CONSTANT ROUNDS
CREATE SALT 16 CHARS ALLOT  CREATE STORED-KEY 32 CHARS ALLOT
16 RANDOM-BYTES SALT SWAP MOVE
S" correct horse" SALT 16 ROUNDS PBKDF2-SHA256 STORED-KEY SWAP MOVE
: PASSWORD? ( addr u -- flag )  SALT 16 ROUNDS PBKDF2-SHA256 STORED-KEY 32 DIGEST? ;
S" correct horse" PASSWORD? .  \ -1
S" Correct horse" PASSWORD? .  \ 0
```

The 600,000 rounds take about a quarter of a second on a recent x64 laptop, which nobody signing in will notice, but which makes guessing slow. On x64, OpenSSL's PBKDF2 does them about four times faster, since it uses the processor's SHA instructions and .NET doesn't give them to Ian's Forth's own code there, so in the same quarter of a second a program using OpenSSL affords four times the rounds, which is one more reason to use Argon2id for new passwords.

The six-digit codes that authenticator apps show for two-factor sign-in come from `HMAC-SHA1` of the time, counted in steps of 30 seconds, with a secret key that the app got in base32. This works one out:

```forth
CREATE STEP 8 CHARS ALLOT
: TOTP ( addr u time -- n )
    30 / STEP 8 BE!  STEP 8 2SWAP HMAC-SHA1
    DROP DUP 19 CHARS + C@ 15 AND CHARS +  4 BE@  $7FFFFFFF AND  1000000 MOD ;
S" GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ" BASE32> 59 TOTP .  \ 287082
```

`BE!` writes the step as an 8-byte message, and the last byte of the signature says where to take 4 bytes from for the code. With `NOW` in place of 59, `TOTP` leaves the code that an app would show now.

## Encryption and signatures

Encrypting and signing need code that cryptographers have checked, so rather than build them in, Ian's Forth leaves them to the `crypto` package, which carries [libsodium](https://libsodium.org) for every platform that Ian's Forth runs on. In a project, `--get` fetches it:

```sh
ians-forth --get crypto https://github.com/IanWold/Forth.Crypto v0.1.0
```

Its keys are bytes, and `>PEM` turns bytes into text to keep in a file, which `PEM>` reads back:

```forth
32 RANDOM-BYTES S" SECRET KEY" >PEM S" station.pem" SPIT-FILE
S" station.pem" SLURP-FILE  2DUP PEM> NIP .  DROP FREE THROW  \ 32
```

`ENCRYPT` encrypts bytes with a key of 32 bytes, and `DECRYPT` gives them back with the same key, or throws an exception if anyone changed them. This encrypts a file with the key from `station.pem`, and keeps the encrypted bytes in base64, since `SPIT-FILE` writes text:

```forth secure.fth
REQUIRE crypto
VARIABLE STATION-KEY  S" station.pem" SLURP-FILE  2DUP PEM> STATION-KEY $!  DROP FREE THROW
S" readings.csv" SLURP-FILE  2DUP >UTF8 STATION-KEY $@ ENCRYPT >BASE64 S" readings.enc" SPIT-FILE  DROP FREE THROW
S" readings.enc" SLURP-FILE  2DUP BASE64> STATION-KEY $@ DECRYPT UTF8> TYPE  DROP FREE THROW
```

`SIGNATURE` signs a message with a secret key, and `VERIFY` checks it with the public key that goes with it, so a program can tell that a message came from whoever has the secret key and hasn't changed. The package's [README](https://github.com/IanWold/Forth.Crypto#readme) shows how, along with sealing a message so that only the holder of a secret key can read it, agreeing on a key with another program, and hashing passwords with Argon2id, and says where its copies of libsodium come from.

## Big integers

Big integers can have millions of digits, so they hold the numbers that cryptography works with. They have a stack of their own, and `BIG` puts the number after it there, even inside a definition. RSA, which signs and encrypts with a pair of keys, makes its public key from two primes, `P` and `Q`. `BPRIME?` checks that they're prime:

```forth
: P ( B: -- p )  BIG 18446744073709551629 ;
: Q ( B: -- q )  BIG 36893488147419103363 ;
P BPRIME? .  Q BPRIME? .  \ -1 -1
```

The public key is their product and 65537, so anyone can encrypt a message as a number, with `B**MOD`. The private key is the inverse of 65537 modulo the product of one less than each prime, which `BMODINV` works out. Without the primes, that takes factoring the product, which is too slow when the primes are large enough:

```forth
: ENCRYPT ( B: m -- c )  BIG 65537  P Q B*  B**MOD ;
: DECRYPT ( B: c -- m )  BIG 65537  P BIG 1 B-  Q BIG 1 B-  B*  BMODINV  P Q B*  B**MOD ;
S" hi!" BYTES>B ENCRYPT BDUP B.  \ 17688157007817331728407339277961230624
DECRYPT B>BYTES TYPE  \ hi!
```

`BYTES>B` turns the message's bytes into a number, and `B>BYTES` turns the number back. Real keys come from random primes of 1,024 bits or more, which `RANDOM-BYTES`, `BYTES>B` and `BPRIME?` can find, and real messages are padded before they're encrypted, so this shows how RSA works rather than keeping secrets.

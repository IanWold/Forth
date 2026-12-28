Ian's Forth reads and writes JSON and CSV, reads XML, and fills in templates for pages and reports. You can read each format in one of two ways. JSON or XML that fits in memory is read whole, into a handle that the words find values in by a path, such as `users[0].name`, and that you give back with `FREE` when you've finished with it. A file too big for that, or one that arrives a piece at a time, is read a value, an element or a row at a time from a file id. What your word gets for each one lasts only until it returns, so there's nothing to give back, and you copy whatever you want to keep.

The words for JSON and XML are in word lists of their own, so their names stay out of your program's way until you ask for them with `ALSO JSON` or `ALSO XML`. The words that write add to the string in a variable, or write to a file, so a document too big for a string can go out a part at a time. Since the data often comes from somewhere else, every reader checks what it reads, and has limits, as [Data you didn't write](#data-you-didnt-write) explains.

This guide assumes you've read [Learning Forth](Tutorial.md). [Text](Text.md) has the words for the strings inside a document, and [Collections](Collections.md) has the tables and vectors to keep what you read in.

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

A path that leads nowhere throws -272, and the message says how far it got:

```forth
S" users[2].name" DOC JSON$@  \ JSON$@: Requires users[2] to exist, but users has 2 items.
```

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

`JSON?` checks whether there's a value at a path at all, and `JSON-TYPE` tells what kind of value it is: `JSON-NULL`, `JSON-BOOLEAN`, `JSON-NUMBER`, `JSON-STRING`, `JSON-ARRAY` or `JSON-OBJECT`. A service often sends null for a value it doesn't have, which `JSON@` won't read as a number, so check first when a value can be missing:

```forth
S\" {\"high\":4,\"low\":null}" S>JSON VALUE TODAY
S" low" TODAY JSON-TYPE JSON-NULL = .  \ -1
S" low" TODAY JSON@  \ JSON@: Requires low to be a number, not null.
TODAY FREE THROW
```

To read JSON that's piped into a program, use `STDIN SLURP-FID` in place of `SLURP-FILE`.

`EACH-JSON` runs a word on the path to each item of an array, or each value of an object, so a loop doesn't need `FORMAT` or `JSON-COUNT`. The paths start from the outside of the document, ready for the other JSON words:

```forth
: .PATH ( addr u -- )  TYPE SPACE ;
S\" {\"red\":3,\"green\":[1,2]}" S>JSON VALUE COUNTS
S" " COUNTS ' .PATH EACH-JSON  \ red green
S" green" COUNTS ' .PATH EACH-JSON  \ green[0] green[1]
COUNTS FREE THROW
```

`JSON-KEY@` leaves the name of an object's key by its place, counting from 0 in the order the keys were written, for a loop with `JSON-COUNT` that wants the names rather than the paths.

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

A `[*]` in the path stands for every index, so `[*].readings` goes through the readings of every record in an array. `READ-JSON` reads just the next value, and leaves a handle to free with `FREE` and a flag that's false at the end of the file. All three read from any file id, such as a pipe, a socket or `STDIN`. When a file ends partway through a value, they throw exception -39, and the message tells where the value started:

```forth
S\" {\"station\": \"ws-07\", \"temp\"" S>FILE VALUE CUT-SHORT
CUT-SHORT ' .READING EACH-JSON-VALUE  \ EACH-JSON-VALUE: Requires the rest of the JSON value that starts at line 1, column 1, but the file ends at line 1, column 28.
CUT-SHORT CLOSE-FILE THROW
```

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

A key outside an object, or a value where a key should be, throws -270 with what's wrong:

```forth
VARIABLE LOOSE
S" name" LOOSE JSON-KEY  \ JSON-KEY: Requires JSON{ before JSON-KEY, because keys go in objects.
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

A path to an element is written like a path in JSON. It starts inside the outermost element, which is `rss` here, and has the name of an element after each dot, with an index in brackets, counting from 0, when there's more than one with that name. `XML$@` leaves the text of an element, with `&amp;` and the other entities turned into the characters they stand for, and `XML-COUNT` tells how many elements a path leads to. A path that leads to none, such as `channel.link`, since the links are in the items, throws -282, and `XML?` checks first:

```forth
S" channel.title" FEED XML$@ TYPE  \ Ada's Notes
S" channel.item[1].title" FEED XML$@ TYPE  \ Notes & Translations
S" channel.item" FEED XML-COUNT .  \ 2
S" channel.link" FEED XML$@  \ XML$@: Requires channel.link to exist.
S" channel.link" FEED XML? .  \ 0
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

`XML?` works for an attribute too, and `XML-COUNT` throws as `XML$@` does when there's nothing there. `XML-NAME@` gives the names of the elements inside one, for documents whose names you don't know in advance. A prefix is part of a name, as in `atom:link`. The DOCTYPE is skipped, so the entities that it defines stay as they're written.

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
: ?ITEM ( addr u xml n -- )  NIP XML-START = IF  S" item" STR= IF  1 ITEMS +!  THEN  ELSE  2DROP  THEN ;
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

CSV that's already in memory, such as the body of a page that the [net package](Networking.md#web-pages)'s `HTTP-GET` fetched, becomes a file that `EACH-ROW` reads with `S>FILE`:

```forth
S\" item,price\nbread,2\n" S>FILE VALUE PRICES
PRICES ' .ROW EACH-ROW  \ item: price
\ bread: 2
PRICES CLOSE-FILE THROW
```

A file that ends inside a field's quotes, as one cut short can, throws -39 once `EACH-ROW` reaches the end, after running the word on the rows before it:

```forth
S\" name,born\n\"Hopper, Grace,1906\n" S>FILE TO PRICES
PRICES ' .ROW EACH-ROW  \ name: born
\ EACH-ROW: Requires a " to close the field that starts with one, field 1 of row 2, but the file ends first.
PRICES CLOSE-FILE THROW
```

To read tab-separated values, store a tab in `CSV-SEPARATOR`, and for a file that puts something other than double quotes around its fields, store that in `CSV-QUOTE`:

```forth
9 TO CSV-SEPARATOR
S\" item\tprice\nbread\t2\n" S>FILE TO PRICES
PRICES ' .ROW EACH-ROW  \ item: price
\ bread: 2
PRICES CLOSE-FILE THROW  ',' TO CSV-SEPARATOR
```

`READ-CSV`, which Gforth has as well, is another way to read CSV: it takes a file's name, and runs a word on each field, along with the field's place in its row and the row's number.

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

## Summing a CSV column

To add up a column, the word that `EACH-ROW` runs turns the field it wants into a number, with `S>N?` for a whole number or `>FLOAT` for one with a fraction. Both leave a flag rather than throwing, so the word can skip the row of headings, and say which row is wrong when a field isn't a number, rather than add up what it can and leave you a total that's quietly wrong. Save this as `rides.csv`:

```csv rides.csv
date,km,minutes
2026-12-01,12.5,41
2026-12-03,8.2,30
2026-12-06,21.0,75
```

`ADD-RIDE` counts the rows, skips the first, adds each ride's minutes to a variable, and keeps each distance in a vector of floating-point numbers. `FSUM` adds those up at the end, without the rounding errors that adding them one at a time with `F+` builds up:

```forth
VARIABLE ROW  VARIABLE MINUTES  VECTOR VALUE DISTANCES
: NOT-A-NUMBER ( addr u -- )  -24 -ROT ROW @ S" Requires a number, not %s, on row %d." FORMAT THROW$ ;
: WHOLE-IN ( addr u -- n )  2DUP S>N? IF  NIP NIP  EXIT  THEN  DROP NOT-A-NUMBER ;
: FLOAT-IN ( addr u -- ) ( F: -- r )  2DUP >FLOAT IF  2DROP  EXIT  THEN  NOT-A-NUMBER ;
: ADD-RIDE ( addr1 u1 addr2 u2 addr3 u3 n -- )
    DROP  1 ROW +!  ROW @ 1 = IF  2DROP 2DROP 2DROP  EXIT  THEN
    WHOLE-IN MINUTES +!  FLOAT-IN DISTANCES FPUSH  2DROP ;
: ADD-RIDES ( fileid -- )  0 ROW !  ['] ADD-RIDE EACH-ROW ;
S" rides.csv" R/O ' ADD-RIDES OPEN-FILE-EXECUTE
MINUTES ?  DISTANCES CELL+ DISTANCES @ FSUM F.  \ 146 41.7
```

A field that isn't a number stops the sum, with the message that `NOT-A-NUMBER` gives and the words it was in, so you know which row to fix:

```forth
S\" date,km,minutes\n2026-12-08,9.5,3O\n" ' ADD-RIDES S>FILE-EXECUTE
\ S>FILE-EXECUTE: ADD-RIDES: EACH-ROW: ADD-RIDE: WHOLE-IN: NOT-A-NUMBER: Requires a number, not 3O, on row 2.
```

`>FLOAT` reads an empty field as 0, while `S>N?` refuses one, so where an empty distance shouldn't count as no distance at all, check the field's length first. `ADD-RIDE` also counts on three fields in each row, which is the number `EACH-ROW` gives it last, so a word for a file that someone else wrote checks that number before it takes the fields, and throws in the same way. [Summing up](Collections.md#summing-up) goes on from a column of numbers to the mean, the median and a bar chart.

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

The code is compiled when the template is made, so a mistake in it stops `TEMPLATE` or `TEMPLATE-FILE` rather than each run, and the message says which line of the template it's on:

```forth
S" Dear {{ CUSTOMER TYPE }}," TEMPLATE  \ TEMPLATE: Line 1 of the template: CUSTOMER: Unable to recognize word.
```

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

## Data you didn't write

A file that someone sends you, an answer from a server or an upload can be damaged, cut short, or made to cause trouble, and the words in this guide expect that. Each format throws its own exception for input it can't read, with a message that says where the trouble starts, so `CATCH` can deal with it and `ERROR$` can tell the person who sent it:

```forth
ALSO JSON
S\" {\"station\": \"North ridge\", \"wind\": 12,}" ' S>JSON CATCH .  2DROP  \ -270
-270 ERROR$ TYPE  \ Invalid JSON at line 1, column 39: expected a key in double quotes.
PREVIOUS
```

The decoders tell input that stops partway apart from input that's wrong. `UTF8>` throws -39 for bytes that end in the middle of a character, as they can when they arrive from a socket a few at a time, and -273 for bytes that can never be UTF-8, so a program knows whether to wait for more or to give up, as [Encodings and Hashes](Encodings.md#bytes-base64-and-hashes) shows. `GUNZIP`, `INFLATE`, `PEM>` and `URL>` do the same, and the CSV words throw -39 for a file that ends inside quotes, while `BASE64>` and `BASE32>` are lenient, as most programs that read them are, so check that a key or a token decodes to as many bytes as it should.

Each reader also has limits, so that a few bytes of input can't make it nest forever, fill memory or work for minutes: JSON and XML nest up to 1,000 deep, a CSV row has up to 65,536 fields, a zip file lists up to 1,000,000 files, and `JSON@` refuses a number written with more than 4,300 digits. Each word's help gives its limits. A regular expression stops matching after `REGEX-TIMEOUT` milliseconds, 5,000 unless you change it, since some patterns backtrack for hours on text made for them, and `TIMEOUT-EXECUTE` puts a limit on everything a word does.

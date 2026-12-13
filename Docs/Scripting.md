Ian's Forth runs programs from the command line as well as at the prompt, so you can use it for the small tools and scripts you might otherwise write for a shell. This page covers running programs, code on the command line, coloring output, drawing pictures in the terminal, reading and writing files and folders, matching text, keeping lists and tables, reading and writing JSON and CSV, encoding and hashing bytes, talking to web services, running other commands, and turning a program into a command you can share. It assumes you've read the [tutorial](tutorial.md), or know some Forth already.

## Running a program

Give Ian's Forth a file, and it runs it and then leaves:

```sh
ians-forth hello.fth
```

With more than one file, it runs them in order, so a file can use the words that an earlier one defined.

On Linux and macOS, start a file with `#!/usr/bin/env ians-forth` to run it like any other command. Save this as `hello.fth`:

```forth hello.fth
#!/usr/bin/env ians-forth
.( Hello from a script) CR
```

Then make it executable and run it:

```console
$ chmod +x hello.fth
$ ./hello.fth
Hello from a script
```

When a program gets to the end, Ian's Forth leaves with exit status 0, which tells the shell that it worked. When an error isn't caught, it prints the error on standard error with the file and line it happened on, and leaves with exit status 1. Save this as `oops.fth`:

```forth oops.fth
.( Starting) CR
1 0 /
.( Never gets here) CR
```

```console
$ ians-forth oops.fth; echo "Exit status $?"
Starting
oops.fth:2: /: Division by zero.
Exit status 1
```

To choose the exit status yourself, use `(BYE)`, as in `3 (BYE)`.

## Code on the command line

`-e` runs the code that follows it, so a quick calculation doesn't need a file:

```console
$ ians-forth -e "2 3 + ."
5
```

`-e` can be used more than once and mixed with files, and they all run in order. Save this as `square.fth`:

```forth square.fth
: SQUARE ( n -- n*n )  DUP * ;
```

```console
$ ians-forth square.fth -e "12 SQUARE ."
144
```

`-n` runs its code once for each line of standard input, with the line on the stack as a string. This prints the lines that have `error` in them:

```console
$ printf 'ok\nerror: disk full\nok\n' | ians-forth -n '2DUP S" error" SEARCH NIP NIP IF TYPE CR ELSE 2DROP THEN'
error: disk full
```

The code is compiled once before the first line, as if it were a definition, so it can use `IF`, loops, and any word you've defined. The string only lasts until the code finishes with that line, so copy it with `MOVE` if you need it for longer.

A `-e` before `-n` runs before the first line, and a `-e` after it runs once standard input ends. The stack carries over from line to line, so this counts the lines:

```console
$ printf 'one\ntwo\nthree\n' | ians-forth -e 0 -n '2DROP 1+' -e .
3
```

If the code fails on a line, the error says which line of standard input it was on, as in `stdin:3:`.

## Arguments and the environment

Anything after a file is passed to the program. `NEXT-ARG` uses up the next argument and leaves it as a string, or leaves `0 0` once they've all been used. Save this as `greet.fth`:

```forth greet.fth
: GREET-ALL ( -- )
  BEGIN NEXT-ARG DUP WHILE ." Hello, " TYPE ." !" CR REPEAT 2DROP ;
GREET-ALL
```

```console
$ ians-forth greet.fth Ada Grace
Hello, Ada!
Hello, Grace!
```

`ARG` leaves an argument without using it up: `1 ARG` is the next one, and `0 ARG` is the name of the program, `ians-forth`. `ARGC @` is how many there are, counting `0 ARG`. When a program ends, Ian's Forth runs any arguments that are left as programs too, so use up the ones that are meant for yours.

`GETENV` leaves the value of an environment variable, or an empty string if there isn't one with that name:

```console
$ GREETING=Hi ians-forth -e 'S" GREETING" GETENV TYPE'
Hi
```

## Standard input and output

`STDIN`, `STDOUT`, and `STDERR` stand for standard input, output, and error, and the file words work on them as if they were files. `EACH-LINE` runs a word on every line that's left in a file, so this numbers the lines that are piped into it. Save this as `number.fth`:

```forth number.fth
VARIABLE #LINES
: NUMBERED ( addr u -- )  1 #LINES +!  #LINES @ 3 .R SPACE TYPE CR ;
' NUMBERED STDIN EACH-LINE
```

```console
$ printf 'first\nsecond\n' | ians-forth number.fth
  1 first
  2 second
```

`READ-LINE` reads one line at a time instead, and `SLURP-FID` leaves everything that's left as one string.

Messages that aren't part of a program's output belong on standard error, so they still show up when the output is piped somewhere else:

```forth
S" Something went wrong" STDERR WRITE-LINE THROW  \ Something went wrong
```

## Colors

`FG` and `BG` print what follows in a color, `BOLD`, `UNDERLINE` and the other styles change how it looks, and `DEFAULT-COLOR` goes back to plain text:

```forth
: PASSED ( -- )  GREEN FG ." passed" DEFAULT-COLOR ;
: FAILED ( -- )  RED FG BOLD ." FAILED" DEFAULT-COLOR ;
PASSED SPACE FAILED  \ passed FAILED
```

The eight colors from `BLACK` to `WHITE` work in any terminal, `BRIGHT` makes them lighter, and `RGB` makes any color at all. Colors only reach a terminal: when the output goes to a file or another program, or the `NO_COLOR` environment variable is set, the text stays plain, so files and `grep` never see the codes that make the colors. A program that ends, or that Ctrl+C stops, leaves the terminal in its own colors again.

For programs that draw on the screen, `FORM` gives its size, `AT-XY` and `AT-DELTAXY` move the cursor, and `CURSOR-HIDE` keeps it from flickering over what's drawn.

## Pictures

`SPARKLINE` prints numbers in cells as a row of bars, which shows at a glance how they rise and fall:

```forth
CREATE TEMPS  12 , 15 , 19 , 23 , 21 , 16 ,
." Temperatures " TEMPS 6 SPARKLINE  \ Temperatures ▁▃▅█▇▄
```

`PLOT` draws a graph of a word that takes a floating-point number and leaves another, for x from one number to another. This one is a wave that dies away:

```forth
: DAMPED ( F: x -- y )  FDUP FSIN  FSWAP -5E F/ FEXP F* ;
' DAMPED 0E 20E PLOT
\  0.745 ┤   ⡰⠉⢆
\        │  ⢰⠁ ⠘⡄
\        │  ⡎   ⢣
\        │ ⢀⠇   ⠸⡀
\        │ ⢸     ⡇
\        │ ⡎     ⢸
\        │ ⡇     ⠈⡆
\        │⢰⠁      ⢣            ⢀⠔⠢⢄
\        │⢸       ⠸⡀          ⡰⠁   ⠱⡀
\        │⡎        ⡇         ⡰⠁     ⠈⢆           ⣀⠤⠤⠤⠤⣀
\        │⠃        ⢱        ⢰⠁       ⠈⠢⡀      ⡠⠔⠉      ⠉⠑⠢⠤⢄⣀⣀⣀⠤⠤⠔⠒⠒⠉⠉
\        │         ⠈⡆      ⢀⠇          ⠑⠤⣀⣀⣀⠤⠊
\        │          ⢱      ⡜
\        │          ⠈⡆    ⡰⠁
\        │           ⠱⡀  ⢠⠃
\ -0.397 ┤            ⠱⣀⡠⠃
```

The graph is made of braille characters, which have eight dots each, and the numbers on the left are the largest and smallest y. In a terminal it fills the screen, and when the output goes to a file it's 60 characters wide and 16 lines high.

The `TURTLE` word list has turtle graphics, as in Logo. The turtle carries a pen around a page: `FORWARD` and `BACK` move it, `LEFT` and `RIGHT` turn it, and `PEN-UP` and `PEN-DOWN` lift and lower its pen. `DRAW` shows the drawing in the terminal, and `SAVE-SVG` saves it as a picture that web browsers can open:

```forth
ALSO TURTLE
: SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;
: FLOWER ( -- )  36 0 DO  100 SQUARE  10 RIGHT  LOOP ;
FLOWER  S" flower.svg" SAVE-SVG
PREVIOUS
```

## Files

`SPIT-FILE` writes a string to a file, replacing what was in it, and `SLURP-FILE` reads a whole file back as a string:

```forth
S\" milk\neggs\n" S" shopping.txt" SPIT-FILE
S" shopping.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ milk
\ eggs
```

`SLURP-FILE` puts the string in memory reserved by `ALLOCATE`, so give it back with `FREE` once you've finished with it.

To work through a file a line at a time, open it and use `EACH-LINE`:

```forth
: ITEM ( addr u -- )  ." - " TYPE CR ;
S" shopping.txt" R/O OPEN-FILE THROW VALUE SHOPPING
' ITEM SHOPPING EACH-LINE  \ - milk
\ - eggs
SHOPPING CLOSE-FILE THROW
```

The standard file words, such as `OPEN-FILE`, `READ-LINE`, and `WRITE-LINE`, work too. Files are UTF-8 text, unless they're opened with `BIN`, which reads and writes one byte at a time.

## Folders

`MAKE-DIR` makes a folder, along with any folders it's in that don't exist yet. `FILE-EXISTS?` and `DIR-EXISTS?` check whether a file or folder is there:

```forth
S" notes/2026" MAKE-DIR THROW
S" Hello" S" notes/2026/first.txt" SPIT-FILE
S" Again" S" notes/2026/second.txt" SPIT-FILE
S" notes/2026/first.txt" FILE-EXISTS? .  \ -1
```

`GLOB` runs a word on every path that matches a pattern, in order. In the pattern, `*` matches any number of characters in a name, `?` matches any one, and `**` matches any number of folders:

```forth
: .NAME ( addr u -- )  TYPE SPACE ;
' .NAME S" notes/**/*.txt" GLOB  \ notes/2026/first.txt notes/2026/second.txt
```

`SET-DIR` changes the current folder, which is where file names that don't start from the root are looked for, and `GET-DIR` leaves it:

```forth
S" notes" SET-DIR THROW
' .NAME S" 2026/f*" GLOB  \ 2026/first.txt
S" .." SET-DIR THROW
```

`OPEN-DIR`, `READ-DIR`, and `CLOSE-DIR` list a folder one name at a time, `DELETE-DIR` deletes an empty folder, and `FILENAME-MATCH` checks a name against a pattern.

## Matching text

`MATCH?` checks whether a string contains a match for a regular expression, and `GROUP` gives the parts of the match in brackets. This prints who logged in, and when:

```console
$ printf 'login ada 09:14\nlogout ada 17:02\nlogin grace 08:55\n' | ians-forth -n 'S" ^login (\w+) (\S+)" MATCH? IF 1 GROUP TYPE ."  at " 2 GROUP TYPE CR THEN'
ada at 09:14
grace at 08:55
```

`REPLACE-ALL` replaces every match, and in what it puts in, `$1` stands for the first part in brackets, `$2` for the second, and so on:

```forth
S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" S" $3/$2/$1" REPLACE-ALL TYPE  \ 25/12/2026
```

`SPLIT-MATCHES` runs a word on each piece of a string between matches, so it can split a line into fields, however many spaces are between them:

```forth
: .FIELD ( addr u -- )  ." [" TYPE ." ] " ;
S" ada  09:14   ok" S" \s+" ' .FIELD SPLIT-MATCHES  \ [ada] [09:14] [ok]
```

`EACH-MATCH` runs a word on every match, and `HELP MATCH?` lists the parts of a regular expression that you'll use most. Regular expressions are written the way .NET writes them.

## Lists and tables

A table keeps a value under each string you give it. `TABLE!` stores a value under a string, and `TABLE@` leaves the value and a flag, or 0 and false if nothing is stored under that string. `EACH-KEY` runs a word on every string and its value, in the order they were first stored. This counts how many times each line appears:

```console
$ printf 'red\nblue\nred\nred\n' | ians-forth -e 'TABLE VALUE SEEN' -n '2DUP SEEN TABLE@ DROP 1+ -ROT SEEN TABLE!' -e ": .COUNT ( addr u n -- )  -ROT TYPE SPACE . CR ;  SEEN ' .COUNT EACH-KEY"
red 3
blue 1
```

The table keeps its own copy of each string, so it can keep the line, which only lasts until the code finishes with it.

A vector is a list of cells that grows as you add to it. `PUSH` adds an item to the end, `EACH` runs a word on every item, `MAP` and `FILTER` make new vectors from the items, and `REDUCE` combines them into one:

```forth
VECTOR VALUE TIMES
42 TIMES PUSH  17 TIMES PUSH  30 TIMES PUSH
TIMES 0 ' + REDUCE .  \ 89
: SLOW? ( n -- flag )  20 > ;
TIMES ' SLOW? FILTER  DUP ' . EACH  FREE THROW  \ 42 30
```

The first cell of a vector holds the number of items, and the items follow it, so `TIMES @` leaves how many there are, and words that work on cells work on the items too, such as `SORT`:

```forth
TIMES CELL+ TIMES @ ' < SORT
TIMES ' . EACH  \ 17 30 42
```

Vectors and tables are in memory reserved by `ALLOCATE`, so give them back with `FREE` when you've finished with them.

## JSON

The words for JSON are in a word list of their own, so put it in the search order first with `ALSO JSON`. `S>JSON` reads JSON text and leaves a handle to what it read, and the words that read JSON take the handle and a path to a value, such as `users[0].name`:

```console
$ echo '{"users": [{"name": "Ada", "born": 1815}, {"name": "Grace", "born": 1906}]}' | ians-forth -e 'ALSO JSON  STDIN SLURP-FID 2DUP S>JSON VALUE DOC  DROP FREE THROW' -e ': .USERS ( -- )  DOC S" users" JSON-COUNT 0 ?DO  DOC I S" users[%d].name" FORMAT JSON$@ TYPE SPACE  DOC I S" users[%d].born" FORMAT JSON@ . CR  LOOP ;  .USERS'
Ada 1815
Grace 1906
```

A path has a key after each dot and an index in brackets, counting from 0, and the empty path is the whole document. `JSON@` reads a whole number, or -1 for true and 0 for false, `JSONF@` reads any number onto the float stack, and `JSON$@` reads a string. `JSON?` tells whether there's a value at a path, `JSON-TYPE` tells what kind of value it is, `JSON-COUNT` tells how many items an array or keys an object has, and `JSON-KEY@` gives the keys of an object in order. Give the handle back with `FREE` when you've finished with it.

To write JSON, keep it in a variable, as `$!` and `$+!` do. The words that write JSON add to the string, put in the commas, and throw an exception if a key or a value doesn't belong where it would go:

```forth
ALSO JSON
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

`EACH-ROW` reads CSV a row at a time, from an open file or from standard input, and runs a word on each row. The word gets each field as a string, then the number of fields:

```console
$ printf 'name,born\n"Lovelace, Ada",1815\nGrace Hopper,1906\n' | ians-forth -e ':NONAME ( addr1 u1 addr2 u2 2 -- )  DROP 2SWAP TYPE ." : " TYPE CR ;  STDIN EACH-ROW'
name: born
Lovelace, Ada: 1815
Grace Hopper: 1906
```

A field in double quotes can hold commas and line breaks, and two double quotes in a row stand for one. The strings only last until the word finishes, so copy any that you want to keep. `CSV-SEPARATOR` is a value that holds the comma, so `9 TO CSV-SEPARATOR` reads tab-separated values, and `CSV-QUOTE` holds the double quote. `READ-CSV`, which Gforth has as well, reads a file by its name and runs a word on each field, with the field's place in its row and the row's number.

`.QUOTED-CSV` prints a field in double quotes, with each double quote in it written twice, so a program can print CSV a field at a time:

```forth
: .PERSON ( addr u n -- )  >R .QUOTED-CSV  CSV-SEPARATOR EMIT  R> 0 .R CR ;
S" Lovelace, Ada" 1815 .PERSON  \ "Lovelace, Ada",1815
```

## Bytes, base64 and hashes

Ian's Forth keeps one character in each cell, so a string can hold text or bytes. A file opened with `BIN` reads bytes, from 0 to 255, and `>UTF8` turns text into the bytes that UTF-8 uses for it, while `UTF8>` turns them back. The words for hexadecimal, base64 and hashes work on bytes:

```forth
S" café" >UTF8 >HEX TYPE  \ 636166c3a9
S" café" >UTF8 >BASE64 TYPE  \ Y2Fmw6k=
S" Y2Fmw6k=" BASE64> UTF8> TYPE  \ café
S" café" >UTF8 SHA256 TYPE  \ 850f7dc43910ff890f8879c0ed26fe697c93a067ad93a7d50f466a7028a9bf4e
```

Text that only has ASCII characters is the same as its bytes, so it doesn't need `>UTF8`. A character above 255 isn't a byte, so these words throw an exception for it rather than guess. `SHA256` of a file opened with `BIN` gives what `sha256sum` prints for it. `>BASE64URL` writes the kind of base64 that goes in URLs and JSON Web Tokens, and `BASE64>` reads either kind. `HMAC-SHA256` signs a message with a secret key, as many web services ask:

```forth
S" GET /orders" S" secret" HMAC-SHA256 TYPE  \ 6437ed8bb9899709b3d01886ef60e4f7acbf8a8bf5817b12a3b1df41c737a890
```

## The web and sockets

The words that talk over a network are in the `NET` word list, so `ALSO NET` comes first. `HTTP-GET` asks a web server for a page, and leaves the page as a string and the HTTP status. The examples here ask a test server on port 8765 that Ian's Forth's tests start, so put the address of a real server in place of `http://localhost:8765`. The page is in memory reserved by `ALLOCATE`, so give it back with `FREE`. A status of 400 or above, such as 404 for a missing page, isn't an exception, so check it:

```forth
ALSO NET
S" http://localhost:8765/hello" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 Hello, world!
S" http://localhost:8765/missing" HTTP-GET .  DROP FREE THROW  \ 404
```

Most web services answer with JSON, which `S>JSON` reads:

```forth
ALSO JSON
S" http://localhost:8765/json" HTTP-GET DROP  2DUP S>JSON VALUE PERSON  DROP FREE THROW
PERSON S" name" JSON$@ TYPE  \ Ada
PREVIOUS
```

`HTTP-POST` sends a string, and `HTTP-PUT`, `HTTP-PATCH` and `HTTP-DELETE` use the methods they're named for, while `HTTP-REQUEST` takes the name of any other method. `HTTP-HEADER` adds a header to the next request, such as the Content-Type that most services want with JSON, and `HTTP-HEADER@` reads a header of the answer:

```forth
S" Content-Type: application/json" HTTP-HEADER
S\" {\"name\":\"Ada\"}" S" http://localhost:8765/echo" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 POST {"name":"Ada"}
S" Content-Type" HTTP-HEADER@ TYPE  \ text/plain; charset=utf-8
```

`>URL` writes text so it can go in a URL, and `FORMAT` puts it there:

```forth
S" café & co" >URL S" http://localhost:8765/search?q=%s" FORMAT HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 café & co
```

`HTTP-GET` reads the page as text, so `HTTP-SAVE` downloads pictures and other files to a file, byte for byte. A request that takes longer than `HTTP-TIMEOUT`, 100 seconds at first, throws exception -274, as it does when the server can't be reached, and Ctrl+C stops a request that's waiting. HTTPS works too, with the certificates the computer trusts.

`OPEN-SOCKET` connects over TCP to a port of a computer, and leaves a number that the file words read and write like a file. This one asks the test server for a page by hand:

```forth
S" localhost" 8765 OPEN-SOCKET VALUE WEB
S\" GET /hello HTTP/1.0\r\nHost: localhost\r\n\r\n" WEB WRITE-SOCKET
PAD 80 WEB READ-LINE THROW DROP  PAD SWAP TYPE  \ HTTP/1.1 200 OK
WEB CLOSE-SOCKET
```

`CREATE-SERVER` listens on a port, and `ACCEPT-SOCKET` waits for a connection to it. `SERVE` does both, and runs a word on each connection, one after another, closing it afterwards, so a server can be a few lines:

```forth server.fth
ALSO NET
: GREET ( n -- )  S" Hello from Forth" ROT WRITE-LINE THROW ;
' GREET 8080 SERVE
```

While `ians-forth server.fth` runs, `nc localhost 8080` prints the greeting, until Ctrl+C stops the server. Other tasks get a turn while a network word waits, so a task can run a server, or wait for a page, while the rest of the program goes on.

## Running other commands

`SYSTEM` runs a command as if it was typed into the shell, which is `sh` on Linux and macOS and `cmd` on Windows. Afterwards, `$?` leaves the command's exit status:

```forth
S" echo Hello" SYSTEM  \ Hello
S" exit 3" SYSTEM $? .  \ 3
```

`SH-GET` runs a command and leaves what it printed as a string, in memory reserved by `ALLOCATE`:

```forth
S" echo Hello" SH-GET  2DUP TYPE  DROP FREE THROW  \ Hello
```

`OPEN-PIPE` starts a command and gives you a file to read what it prints, with `R/O`, or to write what it reads, with `W/O`. `CLOSE-PIPE` waits for the command to finish and leaves its exit status:

```forth
S" sort" W/O OPEN-PIPE THROW VALUE SORTER
S" pear" SORTER WRITE-LINE THROW
S" apple" SORTER WRITE-LINE THROW
SORTER CLOSE-PIPE THROW .  \ apple
\ pear
\ 0
```

## Watching a program as you write it

`--watch` runs a program, and then runs it again each time you save it:

```sh
ians-forth --watch game.fth
```

Each run starts afresh, in a new Ian's Forth, and the screen is cleared before it. Changes to the files that the program includes count too, and anything after the file is passed to the program as usual. If a file changes while the program is still running, Ian's Forth stops it and starts again. An error is printed as usual, and Ian's Forth carries on watching, so you can fix the mistake and save again. Press Ctrl+C to stop watching.

## Building a program to share

`--build` makes a program into a command of its own, which runs without Ian's Forth installed:

```console
$ ians-forth --build greet.fth -o greet
$ ./greet Ada
Hello, Ada!
```

The new file is a copy of `ians-forth` with the program attached to the end, so it's about the same size, and it runs anywhere that `ians-forth` itself would. Every `.fth` file in the program's folder, and in the folders inside it, is attached as well, apart from folders whose names start with a dot. `INCLUDE` and `REQUIRE` look for files among the attached ones before they look on the disk, so a program that's split across several files still works. Other files, such as data that the program reads, aren't attached.

All the arguments go to the program, even ones like `--help`, and `0 ARG` is the new command's own name. On Windows, give it a name that ends in `.exe`. On macOS, `--build` signs it with `codesign`, which macOS requires before it will run it.

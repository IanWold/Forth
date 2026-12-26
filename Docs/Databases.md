Ian's Forth talks to databases through the words in the `SQL` word list, which work the same whatever the database is, as Go's database/sql does. A driver connects them to one kind of database, and the `sqlite` package, which comes with Ian's Forth, is the driver for SQLite, which keeps a whole database in one file, or in memory, with no server to run. This guide keeps a weather station's readings in SQLite, then writes a driver of its own, and then talks to Redis, which isn't an SQL database, over a socket. It assumes you've read the [tutorial](Tutorial.md).

## Opening a database

`REQUIRE sqlite` loads the driver, without fetching anything, and `ALSO SQL` puts the words in the search order. `OPEN-DB` takes the name of a driver and the name of a database, and leaves a value that stands for the connection:

```forth
REQUIRE sqlite
ALSO SQL
S" sqlite" S" weather.db" OPEN-DB VALUE WEATHER
```

SQLite makes weather.db if it isn't there. The name `:memory:` opens a database in memory instead, which goes when it's closed, and suits a scratch table or a test. A name that starts with `file:` is a URI, so `file:weather.db?mode=ro` opens the file for reading only.

The connection stays open until `CLOSE-DB` closes it. `OPEN-DB-EXECUTE` opens one for a word and closes it when the word ends, even when it throws.

## Running SQL

`EXEC-SQL` runs SQL that leaves no rows, such as `CREATE TABLE` and `INSERT`, and `CHANGES` says how many rows the last one changed:

```forth
S" CREATE TABLE readings (station TEXT, celsius REAL)" WEATHER EXEC-SQL
S" INSERT INTO readings VALUES ('Hilltop', 12.5), ('Harbor', 9.5), ('Hilltop', 11.5)" WEATHER EXEC-SQL
WEATHER CHANGES .  \ 3
```

The string can hold several statements, separated by semicolons, which run in turn. `LAST-ROWID` leaves the id of the row that the last `INSERT` added, which is what a program needs when another table refers to the new row.

## Reading rows

A query leaves rows, so it takes three steps instead of one. `PREPARE` turns the SQL into a statement, `STEP` runs the statement until it has a row, leaving true, and the column words read the row, counting the columns from 0:

```forth
S" SELECT station, celsius FROM readings ORDER BY celsius" WEATHER PREPARE VALUE COLDEST
COLDEST STEP .  0 COLDEST COLUMN$@ TYPE SPACE  1 COLDEST COLUMNF@ F.  \ -1 Harbor 9.5
```

`COLUMN$@` leaves a column as a string, `COLUMN@` as a number and `COLUMNF@` as a floating-point number, and SQLite converts a column to what's asked for. `STEP` leaves false once the rows run out, so a loop reads them all. The statement is the program's until `FINALIZE` gives it back:

```forth
: .READINGS ( stmt -- )
    BEGIN  DUP STEP  WHILE  0 OVER COLUMN$@ TYPE SPACE  1 OVER COLUMNF@ F.  REPEAT  DROP ;
COLDEST RESET-SQL  COLDEST .READINGS  \ Harbor 9.5 Hilltop 11.5 Hilltop 12.5
COLDEST FINALIZE
```

`RESET-SQL` takes a statement back to its start, as here, after the first row was read above. A statement prepared once can run as many times as a program likes, which saves SQLite working out the query again each time.

`EACH-RESULT` runs a word on each row, and resets the statement afterwards, even when the word throws. The word gets the stack as it was below the statement, so it can keep a running total there:

```forth
S" SELECT celsius FROM readings WHERE station = 'Hilltop'" WEATHER PREPARE VALUE HILLTOP
: ADD-READING ( F: r1 -- r2 )  0 HILLTOP COLUMNF@ F+ ;
0e HILLTOP ' ADD-READING EACH-RESULT F.  \ 24.
HILLTOP FINALIZE
```

A string from `COLUMN$@` lasts until the next `STEP`, `RESET-SQL` or `FINALIZE` of its statement, so the strings of one row's columns can be used together, but one that a program keeps for longer needs a copy, such as `SAVE-MEM` makes. `PREPARE-EXECUTE` prepares a statement for a word and finalizes it when the word ends:

```forth
: .WARMEST ( stmt -- )  DUP STEP DROP  0 SWAP COLUMNF@ F. ;
S" SELECT max(celsius) FROM readings" WEATHER ' .WARMEST PREPARE-EXECUTE  \ 12.5
```

## Parameters

A value that comes from outside the program, such as a name someone typed, goes into a statement as a parameter, never into the SQL itself. A `?` in the SQL is a parameter, and `BIND$` gives one text, `BINDF` a floating-point number, `BIND` a number, `BIND-BYTES` bytes and `BIND-NULL` nothing, counting the parameters from 1:

```forth
S" INSERT INTO readings VALUES (?, ?)" WEATHER PREPARE VALUE RECORDING
: RECORD ( addr u -- ) ( F: r -- )
    RECORDING RESET-SQL  2 RECORDING BINDF  1 RECORDING BIND$  RECORDING STEP DROP ;
S" Ridge" 4.5e RECORD
S" Harbor" 10.5e RECORD
WEATHER LAST-ROWID .  \ 5
```

`FORMAT` could put the name in the SQL too, but then the name would be SQL, and a station called `x'); DROP TABLE readings; --` would end the statement and start another. A parameter is only ever a value, whatever it holds, so the database stores that name as it is. Binding is faster, too, since the statement is prepared once.

A statement keeps its parameters' values when it's reset, so each `RECORD` resets the statement before it binds, and a statement that has run can't be given new values until it's reset. Each `INSERT` on its own waits for the disk to have the row before it returns, so a program that adds many rows at once puts them in a transaction. SQLite then writes them all at the `COMMIT`, which is many times faster, and a program that fails partway adds none of them:

```forth
: RECORD-HOURLY ( -- )  24 0 DO  S" Ridge" I S>F 0.25e F* RECORD  LOOP ;
S" BEGIN" WEATHER EXEC-SQL  RECORD-HOURLY  S" COMMIT" WEATHER EXEC-SQL
RECORDING FINALIZE
```

## Types and NULL

Each value in SQLite has a type of its own, and `COLUMN-TYPE` says which, as `SQL-INTEGER`, `SQL-FLOAT`, `SQL-TEXT`, `SQL-BLOB` or `SQL-NULL`. NULL is SQL's value for one that's missing, and the other column words read it as 0 or an empty string, so `COLUMN-TYPE` is how a program tells it from those:

```forth
S" SELECT celsius, NULL FROM readings LIMIT 1" WEATHER PREPARE VALUE LATEST
LATEST STEP DROP
0 LATEST COLUMN-TYPE SQL-FLOAT = .  1 LATEST COLUMN-TYPE SQL-NULL = .  1 LATEST COLUMN@ .  \ -1 -1 0
LATEST FINALIZE
```

Text goes in and comes out as characters, in UTF-8 inside the database. A BLOB holds bytes, one to a cell as `BIN` reads them, for pictures, compressed data and anything else that isn't text, so `BIND-BYTES` stores them as they are and `COLUMN$@` gives them back the same.

## Errors

A statement that fails throws exception -309, with SQLite's own message, which `ERROR$` leaves after a `CATCH`:

```forth
: RAINFALL ( -- )  S" SELECT rainfall FROM readings" WEATHER PREPARE FINALIZE ;
' RAINFALL CATCH DUP .  ERROR$ TYPE  \ -309 sqlite: no such column: rainfall at index 7.
```

The index is where in the SQL the mistake is, counting characters from 0, which SQLite 3.38 and later can say. A column or parameter that the statement doesn't have throws -24, a statement used after `FINALIZE` or a connection after `CLOSE-DB` throws -269, and a driver that no package has registered throws -310.

## Tasks and locks

Each connection works on its own, so tasks can each open one and use them at once. Tasks can share a connection too, and they take turns at it: while one task's statement runs, another task that uses the same connection waits until it's done. A long query gives other tasks a turn every thousand of SQLite's steps, which `PROGRESS-STEPS` sets, and that's where Ctrl+C, `TIMEOUT-EXECUTE` and `KILL` stop it. Here a query that would count forever stops when its time runs out:

```forth
S" WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT count(*) FROM n" WEATHER PREPARE VALUE FOREVER
: COUNT-UP ( -- )  FOREVER STEP DROP ;
: COUNT-FOR-A-WHILE ( -- )  100 ['] COUNT-UP TIMEOUT-EXECUTE ;
' COUNT-FOR-A-WHILE CATCH .  \ -292
FOREVER FINALIZE
```

The statement is reset as it stops, and the connection works as before. Two connections to the same file can both read it at once, but only one can write at a time, so while one writes, the other waits for its lock for as long as `PATIENCE` says, which is five seconds at first. Other tasks take turns while it waits, and if the time runs out, the statement throws -309 with database is locked. `TO PATIENCE` changes the wait, and a program whose tasks write a lot can give each task a connection of its own, keep its transactions short, and catch -309 to try again.

## Linux without SQLite

On Linux, the `sqlite` package needs libsqlite3, which Fedora, openSUSE, Arch, Amazon Linux 2023 and Red Hat's UBI images have from the start. Debian 12's and Ubuntu's container images don't, and there `REQUIRE sqlite` fails with exception -295 and a message that names the command for each distribution, such as `apt-get install libsqlite3-0` on Debian and Ubuntu, or `apk add sqlite-libs` on Wolfi. macOS comes with SQLite, and Windows 10 and later come with winsqlite3.dll, which the driver uses there.

Images with no package manager, such as Google's distroless images and Ubuntu's chiseled .NET images, can't install it, so copy it in from a build stage of the same distribution instead, such as debian:12 for distroless's debian12 images or ubuntu:24.04 for the chiseled noble ones. Copy libsqlite3.so.0 and the libraries that `ldd` lists for it into the final image's /usr/lib, leaving out the C library's, which the image already has.

The driver uses whichever SQLite the system has, and older ones lack some of the newer SQL: Red Hat Enterprise Linux 9's SQLite, 3.34, has no `->>` operator, `STRICT` tables, `RETURNING` or math functions, and Ubuntu 22.04's, 3.37, has no `->>`. A program that has to run there keeps to the rest.

## Writing a driver

A driver is a word that opens a connection, registered under a name with `SQL-DRIVER`, and the connection and its statements are values of two [interfaces](Interfaces.md), `DATABASE` and `STATEMENT`, whose selectors are the words above. So the rest of a program works the same with any driver, and a driver of a program's own can stand in for a real database. This one runs nothing, and shows what a program would have run, which is handy for checking what a change to a program's SQL does before it touches real data. A statement's item is the address of a variable that keeps its SQL, as [`$!`](Data.md#strings) keeps a string:

```forth
BEGIN-IMPLEMENTATION SHOWN-STATEMENT
    STATEMENT IMPLEMENTATION
    : STEP ( a-addr -- flag )  $@ TYPE CR  FALSE ;
    : RESET-SQL ( a-addr -- )  DROP ;
    : FINALIZE ( a-addr -- )  DUP $FREE  FREE THROW ;
    : BIND ( n u a-addr -- )  DROP ." ?" 0 .R ."  is " . CR ;
    : BIND$ ( addr1 u1 u2 a-addr -- )  DROP ." ?" 0 .R ."  is " TYPE CR ;
    : BIND-BYTES ( addr1 u1 u2 a-addr -- )  DROP ." ?" 0 .R ."  is " NIP . ." bytes" CR ;
    : BINDF ( u a-addr -- ) ( F: r -- )  DROP ." ?" 0 .R ."  is " F. CR ;
    : BIND-NULL ( u a-addr -- )  DROP ." ?" 0 .R ."  is NULL" CR ;
    : COLUMN@ ( u a-addr -- n )  2DROP 0 ;
    : COLUMN$@ ( u a-addr -- addr u2 )  2DROP 0 0 ;
    : COLUMNF@ ( u a-addr -- ) ( F: -- r )  2DROP 0e ;
    : COLUMN-TYPE ( u a-addr -- n )  2DROP SQL-NULL ;
    : COLUMN-NAME ( u a-addr -- addr u2 )  2DROP 0 0 ;
    : #COLUMNS ( a-addr -- n )  DROP 0 ;
END-IMPLEMENTATION
```

Each method gets the statement's item where the selector took the statement, as any method does, and the implementation has to have every selector, even the ones that have nothing to do. Its `STEP` shows the SQL and says there are no rows. Its `FINALIZE` frees the string, and `FINALIZE` gives back the value itself once the method returns. The connection's `PREPARE` makes the string and a value of `SHOWN-STATEMENT` for it, and its `EXEC-SQL` shows the SQL straight away:

```forth
BEGIN-IMPLEMENTATION SHOWN-DATABASE
    DATABASE IMPLEMENTATION
    : EXEC-SQL ( addr u x -- )  DROP TYPE CR ;
    : PREPARE ( addr u x -- stmt )  DROP  1 CELLS ALLOCATE THROW  0 OVER !  DUP >R $!  R> SHOWN-STATEMENT ;
    : CLOSE-DB ( x -- )  DROP ;
    : LAST-ROWID ( x -- n )  DROP 0 ;
    : CHANGES ( x -- n )  DROP 0 ;
END-IMPLEMENTATION
: OPEN-SHOWN ( addr u -- db )  2DROP  0 SHOWN-DATABASE ;
S" shown" ' OPEN-SHOWN SQL-DRIVER
```

A real driver's `CLOSE-DB` method closes the connection, and finalizes any of its statements that the program didn't, which the sqlite driver does, and a method that fails throws -309 with the database's own message. Now a word written for any database runs on this one, and shows what it would do:

```forth
: ADD-STATION ( addr u db -- ) ( F: r -- )
    S" INSERT INTO stations (name, height) VALUES (?, ?)" ROT PREPARE {: adding :}
    2 adding BINDF  1 adding BIND$  adding STEP DROP  adding FINALIZE ;
S" shown" S" " OPEN-DB VALUE TRIAL
S" Ridge" 840e TRIAL ADD-STATION
\ ?2 is 840.
\ ?1 is Ridge
\ INSERT INTO stations (name, height) VALUES (?, ?)
TRIAL CLOSE-DB
```

A package for a database is a driver like this one, whose methods talk to the database's library through [the C interface](CallingC.md), as the sqlite package's do, or over a socket, as the next section does. Loading the package registers its driver, so `REQUIRE` and `OPEN-DB` are all a program needs.

## Talking to Redis

Redis keeps keys and values in memory, and a program talks to it over a TCP socket in a protocol called RESP, which is simple enough to show whole. A command is an array of strings: a line with `*` and how many there are, and then each string as a line with `$` and its length in bytes, followed by a line with the string itself. Every line ends with a carriage return and a line feed. The answer is one line whose first character says what it is: `+` and a short string, `-` and an error, `:` and an integer, or `$` and a length, followed by a line with that many bytes, or `$-1` for a key that isn't there. Two words send the lines:

```forth
ALSO NET
: SEND-LINE ( addr u socket -- )  DUP >R WRITE-SOCKET  S\" \r\n" R> WRITE-SOCKET ;
: SEND-PART ( addr u socket -- )  {: socket :}  S" $" socket WRITE-SOCKET  DUP 0 <# #S #> socket SEND-LINE  socket SEND-LINE ;
```

`SEND-PART` writes the length with `<# #S #>` rather than `FORMAT`, since the string it sends may be one that `FORMAT` left, which another `FORMAT` would replace before it went.

`READ-LINE` reads a line from a socket as from a file, and takes off the carriage return as well as the line feed. An error throws -309, as a driver's does, an empty string stands for a missing key, and the rest leave the text after their first character. A string's bytes are read with `READ-EXACTLY` rather than as a line, since a string can hold a line break:

```forth
CREATE REPLY 256 ALLOT
: REPLY-LINE ( socket -- addr u )  REPLY 256 ROT READ-LINE THROW DROP  REPLY SWAP ;
: AFTER ( addr u -- n )  1 /STRING  0 0 2SWAP >NUMBER 2DROP D>S ;
: READ-REPLY ( socket -- addr u )
    DUP REPLY-LINE  OVER C@ {: socket line length kind :}
    kind [CHAR] - = IF  -309 line length 1 /STRING THROW$  THEN
    kind [CHAR] $ <> IF  line length 1 /STRING EXIT  THEN
    line 1+ C@ [CHAR] - = IF  0 0 EXIT  THEN
    line length AFTER  DUP 2 +  REPLY SWAP socket READ-EXACTLY THROW DROP  REPLY SWAP ;
```

To try them without a Redis server, this guide starts a stand-in of its own, which knows three commands, `PING`, `INCR` and `GET`, and keeps its counts in a table. It runs in a task, so the rest of the page can talk to it, and it reads each string as a line, which is enough for the commands here:

```forth
CREATE HEARD-LINE 80 ALLOT
TABLE VALUE COUNTS
: HEARD ( socket -- addr u flag )  HEARD-LINE 80 ROT READ-LINE THROW  HEARD-LINE -ROT ;
: PART ( socket -- addr u )  DUP HEARD 2DROP DROP  HEARD DROP ;
: ANSWER ( addr1 u1 addr2 u2 socket -- )
    {: socket :}
    2SWAP S" INCR" COMPARE 0= IF
        2DUP 1 -ROT COUNTS TABLE+!  COUNTS TABLE@ DROP  S" :%d" FORMAT socket SEND-LINE  EXIT
    THEN
    COUNTS TABLE@ IF  S" %d" FORMAT socket SEND-PART  ELSE  DROP S" $-1" socket SEND-LINE  THEN ;
: STAND-IN ( socket -- )
    {: socket :}
    BEGIN  socket HEARD  WHILE
        AFTER 1 = IF  socket PART 2DROP  S" +PONG" socket SEND-LINE
        ELSE  socket PART SAVE-MEM  socket PART  2OVER 2SWAP socket ANSWER  DROP FREE THROW  THEN
    REPEAT  2DROP ;
: OPEN-STAND-IN ( -- )  8863 ['] STAND-IN SERVE ;
TASK STAND-IN-SERVER  STAND-IN-SERVER CONSTRUCT  ' OPEN-STAND-IN STAND-IN-SERVER START-TASK  PAUSE
```

A real Redis listens on port 6379, so a program that talks to one uses that in place of 8863. `PING` checks that the server is there:

```forth
S" localhost" 8863 OPEN-SOCKET VALUE REDIS
S" *1" REDIS SEND-LINE  S" PING" REDIS SEND-PART  REDIS READ-REPLY TYPE  \ PONG
```

Most commands take a key, so one word sends a command with one, and reads the answer. `INCR` adds 1 to a count, as a weather station might count the readings from each station, and `GET` reads a value:

```forth
: ASK ( addr1 u1 addr2 u2 socket -- addr3 u3 )
    {: socket :}  S" *2" socket SEND-LINE  2SWAP socket SEND-PART  socket SEND-PART  socket READ-REPLY ;
S" INCR" S" readings:Hilltop" REDIS ASK TYPE  \ 1
S" INCR" S" readings:Hilltop" REDIS ASK TYPE  \ 2
S" GET" S" readings:Hilltop" REDIS ASK TYPE  \ 2
S" GET" S" readings:Harbor" REDIS ASK NIP .  \ 0
REDIS CLOSE-SOCKET
STAND-IN-SERVER KILL
COUNTS FREE THROW
```

Redis keeps no tables and runs no SQL, so these words stand on their own rather than being a driver. A connection to Redis that tasks share needs the turns that the sqlite driver takes, since answers come back in the order the commands went, so a program that talks to Redis from several tasks gives each task a socket of its own.

The last of the readings are still in weather.db, so close it:

```forth
WEATHER CLOSE-DB
PREVIOUS PREVIOUS
```

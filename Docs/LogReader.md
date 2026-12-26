This tutorial builds a program that reads a web server's access logs and reports on the requests in them: how many there were, from how many clients, what statuses they got, how long they took, and which paths were busiest. It reports in text for a person, or in CSV for a spreadsheet. It reads the logs as logrotate leaves them, today's in `access.log` and older ones beside it, numbered, and some of them gzipped, as one stream, a line at a time, so a year of logs takes no more memory than a day of them.

Logs come from outside, so the program can't trust what's in them. A line might not be a request at all, or might be cut short, or might be a megabyte long, and the program counts those rather than stopping at them. The program we'll end up with is a smaller version of the [log analyzer](https://github.com/IanWold/Forth/tree/main/Examples/logs) in Examples, and the end of this tutorial says what that one does besides. It assumes you've read the [tutorial](Tutorial.md), and the [Text and Data](Data.md) guide says more about the words we'll use for text than we will here.

Make a folder for the program, and start `ians-forth` in it. You can type each piece at the prompt as you go, and try out each word once it's defined. The whole program is at the end, in the files that make it a project.

## Some logs

Each line of a log is one request, with its time, the client's address, the method, the path, the status, the bytes sent, and how long it took to answer. Today's log is `access.log`. Save this as `access.log`:

```text access.log
2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5288 20ms
2026-12-14T09:30:04Z 192.0.2.9 GET / 304 0 3ms
2026-12-14T09:32:00Z 192.0.2.40 - - 400 0 0ms
2026-12-14T09:35:30Z 192.0.2.21 GET /readings 200 5307 9ms
```

The third line isn't a request. It's what the server writes when what a client sent isn't HTTP, with a `-` for the method and the path. Every night, logrotate renames `access.log` to `access.log.1`, and `access.log.1` to `access.log.2`, and so on, and gzips the older ones to save room. Save yesterday's log as `access.log.1`:

```text access.log.1
2026-12-13T07:02:44Z 192.0.2.17 GET /readings 200 5321 12ms
2026-12-13T07:02:45Z 192.0.2.17 GET /readings/latest 200 154 4ms
2026-12-13T12:30:00Z 192.0.2.9 GET /alerts 503 0 952ms
```

The day before's is gzipped, so it isn't text, and we'll make it at the prompt instead. `GZIP` compresses a string, and `SPIT-BYTES` writes the bytes to a file opened with `BIN`, so they're written as they are:

```forth
: OLD-LOG ( -- addr u )
    S\" 2026-12-12T08:15:02Z 192.0.2.9 GET / 200 1187 3ms\n2026-12-12T08:15:03Z 192.0.2.9 GET /readings 200 5120 14ms\n2026-12-12T21:40:11Z 192.0.2.40 GET /wp-login.php 404 0 1ms\n" ;
: SPIT-BYTES ( addr1 u1 addr2 u2 -- )  W/O BIN CREATE-FILE THROW  >R  R@ WRITE-FILE THROW  R> CLOSE-FILE THROW ;
OLD-LOG GZIP S" access.log.2.gz" SPIT-BYTES
```

The clients' addresses are 192.0.2.x, which are set aside for examples, so they'll never be anyone's.

## Reading a line

A request goes in a structure, with a field for each part of the line that the report needs:

```forth
BEGIN-STRUCTURE REQUEST
    FIELD: REQUEST.TIME
    2 CELLS +FIELD REQUEST.CLIENT
    2 CELLS +FIELD REQUEST.PATH
    FIELD: REQUEST.STATUS
    FIELD: REQUEST.MS
END-STRUCTURE
```

A scanner reads a line one field at a time. `SCAN?` matches a regular expression at the scanner's position, and moves the position past the match, or leaves false if it doesn't match. `FIELD?` is `SCAN?` with the scanner first, which reads better in what follows, and `NUMBER-FIELD?` reads a field as a number, from the part of the pattern in parentheses, which `GROUP` leaves:

```forth
: FIELD? ( scanner addr u -- flag )  ROT SCAN? ;

: NUMBER-FIELD? ( scanner addr u -- n flag )  FIELD? IF  1 GROUP S>N? EXIT  THEN  0 FALSE ;
```

`SCANNER-EXECUTE` makes a scanner over a line, and runs a word with it. Try it out on the time and the client:

```forth
: .FIELDS ( scanner -- )  DUP S" (\S+) " FIELD? DROP  1 GROUP TYPE SPACE  S" (\S+) " FIELD? DROP  1 GROUP TYPE ;
S" 2026-12-14T09:30:04Z 192.0.2.9 GET / 304 0 3ms" ' .FIELDS SCANNER-EXECUTE  \ 2026-12-14T09:30:04Z 192.0.2.9
```

The scanner reads a copy of the line, which it gives back when it's done, and `GROUP` leaves part of that copy, so it lasts no longer than the scanner. A number lasts, but the client and the path have to outlast the scanner. `TEXT-FIELD?` doesn't keep the part of the copy, but the same part of the line itself, from the scanner's position before and after the field, less the space after it:

```forth
: TEXT-FIELD? ( addr1 u1 scanner addr2 u2 -- addr3 u3 flag )
    2 PICK SCAN-POS {: line len scanner pattern plen start :}
    scanner pattern plen FIELD? 0= IF  0 0 FALSE EXIT  THEN
    line start +  scanner SCAN-POS 1- start -  TRUE ;
```

`PARSE-SCANNED` reads the fields one after another, each with a small pattern of its own, and stops at the first that doesn't fit. A time has to be one that `S>TIME?` can read, a status from 100 to 599, and a time taken at most nine digits, so that it fits in a cell. The pattern for the time taken ends with `$`, so a line cut short partway never fits. `PARSE-REQUEST` makes the scanner:

```forth
: PARSE-SCANNED ( request addr u scanner -- flag )
    {: request line len scanner :}
    scanner S" (\S+) " FIELD? 0= IF  FALSE EXIT  THEN
    1 GROUP S>TIME? 0= IF  DROP FALSE EXIT  THEN  request REQUEST.TIME !
    line len scanner S" \S+ " TEXT-FIELD? 0= IF  2DROP FALSE EXIT  THEN  request REQUEST.CLIENT 2!
    scanner S" [A-Z]+ " FIELD? 0= IF  FALSE EXIT  THEN
    line len scanner S" /\S* " TEXT-FIELD? 0= IF  2DROP FALSE EXIT  THEN  request REQUEST.PATH 2!
    scanner S" ([1-5]\d\d) \d+ " NUMBER-FIELD? 0= IF  DROP FALSE EXIT  THEN  request REQUEST.STATUS !
    scanner S" (\d{1,9})ms$" NUMBER-FIELD? 0= IF  DROP FALSE EXIT  THEN  request REQUEST.MS !
    TRUE ;

: PARSE-REQUEST ( request addr u -- flag )  2DUP ['] PARSE-SCANNED SCANNER-EXECUTE ;
```

Try it out on a request, and on the line that isn't one:

```forth
CREATE ONE  REQUEST ALLOT
: .REQUEST ( request -- )  DUP REQUEST.PATH 2@ TYPE SPACE  DUP REQUEST.STATUS @ .  REQUEST.MS @ . ;
ONE S" 2026-12-14T09:30:04Z 192.0.2.9 GET / 304 0 3ms" PARSE-REQUEST .  ONE .REQUEST  \ -1 / 304 3
ONE S" 2026-12-14T09:32:00Z 192.0.2.40 - - 400 0 0ms" PARSE-REQUEST .  \ 0
```

## Counting requests

The report counts the requests, the lines that aren't requests, and the requests with each class of status, 2xx to 5xx, in an array of five cells. It counts the clients and the paths in tables, which keep a number under each string, and a table of the time taken by each path's requests, from which it works out their mean. `START-COUNTS` makes the tables, which `FREE-LATER` gives back when the scope around it ends:

```forth
VARIABLE REQUESTS
VARIABLE OTHERS
CREATE CLASSES  5 CELLS ALLOT
0 VALUE CLIENTS
0 VALUE PATHS
0 VALUE PATH-MS

: KEPT-TABLE ( -- table )  TABLE DUP FREE-LATER DROP ;

: START-COUNTS ( -- )
    0 REQUESTS !  0 OTHERS !  CLASSES 5 CELLS ERASE
    KEPT-TABLE TO CLIENTS  KEPT-TABLE TO PATHS  KEPT-TABLE TO PATH-MS ;
```

`COUNTED` counts a request. `TABLE+!` adds to the number under a string, and starts it at 0 for a string the table hasn't seen, which it keeps a copy of, so the client and the path can be part of a line that's gone by the next:

```forth
: COUNTED ( request -- )
    1 REQUESTS +!
    1 OVER REQUEST.STATUS @ 100 / 1- CELLS CLASSES +  +!
    1 OVER REQUEST.CLIENT 2@ CLIENTS TABLE+!
    1 OVER REQUEST.PATH 2@ PATHS TABLE+!
    DUP REQUEST.MS @  SWAP REQUEST.PATH 2@ PATH-MS TABLE+! ;
```

Try it out on two requests from today's log. `#KEYS` says how many strings a table has, and `TABLE@` leaves the number under one, and whether it's there:

```forth
: COUNT-LINE ( addr u -- )  ONE -ROT PARSE-REQUEST IF  ONE COUNTED  THEN ;
START-COUNTS
S" 2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5288 20ms" COUNT-LINE
S" 2026-12-14T09:35:30Z 192.0.2.21 GET /readings 200 5307 9ms" COUNT-LINE
REQUESTS @ .  CLIENTS #KEYS .  S" /readings" PATHS TABLE@ . .  \ 2 2 -1 2
```

## How long they took

The mean time hides the slow requests that people notice, so the report gives the median and the 95th percentile too: the time that half the requests took no longer than, and the time that all but the slowest 5% took no longer than. Working those out usually takes a list of every time, sorted, but that grows with the logs. A histogram doesn't: `TIMES` counts the requests that took each number of milliseconds, up to a minute, in 60,001 cells, so a request that took 12ms adds one to the cell for 12. A request that took longer than a minute counts as a minute, which makes no difference to the median unless half the requests took that long, and `SLOWEST` keeps the slowest exactly. `TIMED` counts a request's time:

```forth
60000 CONSTANT MAX-MS
VARIABLE SLOWEST
0 VALUE TIMES

: START-TIMES ( -- )
    0 SLOWEST !
    MAX-MS 1+ CELLS ALLOCATE THROW  DUP FREE-LATER DROP  DUP MAX-MS 1+ CELLS ERASE  TO TIMES ;

: TIMED ( request -- )  REQUEST.MS @  DUP SLOWEST @ MAX SLOWEST !  MAX-MS MIN CELLS TIMES +  1 SWAP +! ;
```

`NTH-TIME` finds the time that the request at a place in the sorted list would have, by adding up the counts until it's past that place. `PERCENTILE` works out the place for a percentile, which usually falls between two requests, and goes the same part of the way from the one's time to the next's, as spreadsheets do:

```forth
: NTH-TIME ( u -- n )
    0  MAX-MS 1+ 0 DO
        TIMES I CELLS + @ +  2DUP < IF  2DROP I UNLOOP EXIT  THEN
    LOOP  2DROP MAX-MS ;

: PERCENTILE ( -- n ) ( F: r -- )
    REQUESTS @ 1- S>F F* 100E F/  FDUP F>S  DUP S>F F-
    DUP NTH-TIME S>F  1+ REQUESTS @ 1- MIN NTH-TIME S>F
    FOVER F-  FROT F*  F+  FROUND F>S ;
```

`TALLY` reads a line, and counts it as a request, or as another line. Try it out on yesterday's log, which has a slow request:

```forth
: TALLY ( request addr u -- request )  2 PICK -ROT PARSE-REQUEST IF  DUP COUNTED  DUP TIMED  ELSE  1 OTHERS +!  THEN ;
START-COUNTS START-TIMES
ONE S" 2026-12-13T07:02:44Z 192.0.2.17 GET /readings 200 5321 12ms" TALLY
S" 2026-12-13T07:02:45Z 192.0.2.17 GET /readings/latest 200 154 4ms" TALLY
S" 2026-12-13T12:30:00Z 192.0.2.9 GET /alerts 503 0 952ms" TALLY  DROP
50E PERCENTILE .  95E PERCENTILE .  SLOWEST @ .  \ 12 858 952
```

## A line at a time

`READ-LINE` reads a line into a buffer, and a line can be longer than any buffer. `READ-LINES` reads each line into a buffer one character longer than the longest line it keeps, 4096 characters, so it can tell a line that's too long, and `SKIP-REST` reads the rest of that one, in the same buffer, until the line ends. It counts as another line, since no request is that long:

```forth
4096 CONSTANT LINE-LIMIT

: SKIP-REST ( addr u fileid -- )
    {: buffer size fileid :}
    BEGIN  buffer size fileid READ-LINE THROW  0=  SWAP size <  OR  UNTIL ;

: READ-LINES ( request fileid buffer -- request )
    {: fileid buffer :}
    BEGIN  buffer LINE-LIMIT 1+ fileid READ-LINE THROW  WHILE
        DUP LINE-LIMIT > IF
            DROP  buffer LINE-LIMIT 1+ fileid SKIP-REST  1 OTHERS +!
        ELSE
            buffer SWAP TALLY
        THEN
    REPEAT  DROP ;
```

`TALLY-LINES` reads a file's lines with a request and a buffer from `ALLOCATE-EXECUTE`, which gives them back when it's done. `TALLY-ALL` says which line it was reading when reading failed, since the error alone, such as `Unexpected end of file.` for a gzipped log cut short, doesn't say where in a year of logs to look:

```forth
: TALLY-LINES ( fileid -- )
    REQUEST [: SWAP LINE-LIMIT 1+ ['] READ-LINES ALLOCATE-EXECUTE  DROP ;] ALLOCATE-EXECUTE ;

: TALLY-ALL ( fileid -- )
    ['] TALLY-LINES CATCH ?DUP IF
        NIP  REQUESTS @ OTHERS @ + 1+  S" Stopped reading at line %d." FORMAT THROW$
    THEN ;
```

Try it out on today's log:

```forth
START-COUNTS START-TIMES
S" access.log" R/O OPEN-FILE THROW  DUP TALLY-ALL  CLOSE-FILE THROW
REQUESTS @ .  OTHERS @ .  \ 3 1
```

## Rotated logs

The program is given `access.log`, and finds the older logs beside it. `ROTATED` and `GZIPPED` make the name of an older one, and `OLDEST` counts how many there are, by looking for each in turn, gzipped or not, until there isn't a next one:

```forth
: ROTATED ( addr1 u1 n -- addr2 u2 )  S" %s.%d" FORMAT ;
: GZIPPED ( addr1 u1 n -- addr2 u2 )  S" %s.%d.gz" FORMAT ;
: ROTATED? ( addr u n -- flag )  >R  2DUP R@ ROTATED FILE-EXISTS?  -ROT R> GZIPPED FILE-EXISTS?  OR ;
: OLDEST ( addr u -- n )  {: path len :}  0  BEGIN  path len 2 PICK 1+ ROTATED?  WHILE  1+  REPEAT ;
S" access.log" OLDEST .  \ 2
```

`OPEN-PART` opens one of the files, and says which one it couldn't open, and `OPEN-ROTATED` opens an older one, through `OPEN-GUNZIP` if it's gzipped, which unpacks it as it's read. Each file id goes to `CLOSE-LATER`, which closes it when the scope around it ends, and `OPENED` does the same for a word that leaves an ior:

```forth
: OPENED ( fileid ior -- fileid )  THROW  DUP CLOSE-LATER DROP ;

: OPEN-PART ( addr u -- fileid )
    2DUP R/O BIN OPEN-FILE  ?DUP IF  NIP -ROT S" Unable to read %s." FORMAT THROW$  THEN
    NIP NIP  DUP CLOSE-LATER DROP ;

: OPEN-ROTATED ( addr u n -- fileid )
    >R  2DUP R@ GZIPPED FILE-EXISTS? IF  R> GZIPPED OPEN-PART  OPEN-GUNZIP OPENED  ELSE  R> ROTATED OPEN-PART  THEN ;
```

`OPEN-LOG` opens them all, oldest first, and joins them into one with `OPEN-CONCAT`, which reads each in turn, so the rest of the program reads one stream and never knows where one file ends and the next begins. They're opened with `BIN`, as bytes, since `OPEN-GUNZIP` reads bytes, so `OPEN-TEXT` puts a layer over the stream that reads the bytes as UTF-8 text:

```forth
: OPEN-LOG ( addr u -- fileid )
    {: path len :}
    path len OLDEST {: rotated :}
    rotated  BEGIN  DUP WHILE  path len 2 PICK OPEN-ROTATED  SWAP 1-  REPEAT  DROP
    path len OPEN-PART  rotated 1+ OPEN-CONCAT OPENED
    UTF8 OPEN-TEXT OPENED ;
```

Try it out by reading the whole stream with `SLURP-FID`, inside `SCOPE-EXECUTE`, so that the files are closed when it's done:

```forth
: SHOW-LOG ( addr u -- )  [: OPEN-LOG SLURP-FID  2DUP TYPE  DROP FREE THROW ;] SCOPE-EXECUTE ;
S" access.log" SHOW-LOG
\ 2026-12-12T08:15:02Z 192.0.2.9 GET / 200 1187 3ms
\ 2026-12-12T08:15:03Z 192.0.2.9 GET /readings 200 5120 14ms
\ 2026-12-12T21:40:11Z 192.0.2.40 GET /wp-login.php 404 0 1ms
\ 2026-12-13T07:02:44Z 192.0.2.17 GET /readings 200 5321 12ms
\ 2026-12-13T07:02:45Z 192.0.2.17 GET /readings/latest 200 154 4ms
\ 2026-12-13T12:30:00Z 192.0.2.9 GET /alerts 503 0 952ms
\ 2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5288 20ms
\ 2026-12-14T09:30:04Z 192.0.2.9 GET / 304 0 3ms
\ 2026-12-14T09:32:00Z 192.0.2.40 - - 400 0 0ms
\ 2026-12-14T09:35:30Z 192.0.2.21 GET /readings 200 5307 9ms
S" error.log" SHOW-LOG
\ SHOW-LOG: SCOPE-EXECUTE: OPEN-LOG: OPEN-PART: Unable to read error.log.
```

## The report

The report is a few lines of counts, and a table of the busiest paths. `MEAN` divides, rounding to the nearest whole number, by adding half the divisor first. `.CLASSES` prints only the classes that some request had, with a comma between them:

```forth
: MEAN ( n1 n2 -- n3 )  >R 2* R@ + R> 2* / ;

: .REQUESTS ( -- )  ." Requests: " REQUESTS @ 0 .R  ." , from " CLIENTS #KEYS 0 .R ."  clients" CR ;

: .CLASSES ( -- )
    ." Statuses:"  FALSE  5 0 DO
        CLASSES I CELLS + @ ?DUP IF  SWAP IF  ." ,"  THEN  I 1+ SPACE 0 .R ." xx " 0 .R  TRUE  THEN
    LOOP  DROP CR ;

: .TIMES ( -- )
    ." Times: median " 50E PERCENTILE 0 .R  ." ms, 95th percentile " 95E PERCENTILE 0 .R  ." ms, slowest " SLOWEST @ 0 .R ." ms" CR ;
```

The table lists only so many paths, the busiest first. `SORT-PATHS` puts them in order, by name first with `SORT-KEYS`, so that paths with the same number of requests always come in the same order, and then by their counts with `SORT-TABLE`. `EACH-KEY` runs `.PATH` on each one, with how many rows are left to print, and `.PATH` prints a row with a tab between the columns, while there are rows left:

```forth
: .PATH ( u1 addr u2 n -- u3 )
    {: rows key len count :}
    rows IF
        key len TYPE 9 EMIT  count 0 .R 9 EMIT  key len PATH-MS TABLE@ DROP count MEAN 0 .R CR
        rows 1-
    ELSE  0  THEN ;

: SORT-PATHS ( -- )  PATHS SORT-KEYS  PATHS ['] > SORT-TABLE ;

: .PATH-TABLE ( u -- )  ." Path" 9 EMIT ." Requests" 9 EMIT ." Mean ms" CR  PATHS ['] .PATH EACH-KEY  DROP ;
```

`.PATHS` gathers the table into a string with `>STRING-EXECUTE`, and `TABULATE` lines up its columns. `.TEXT` prints the whole report, leaving out the parts that need a request when there weren't any:

```forth
: .PATHS ( u -- )  SORT-PATHS  ." Busiest paths:" CR  ['] .PATH-TABLE >STRING-EXECUTE  OVER >R TABULATE TYPE  R> FREE THROW ;

: .OTHERS ( -- )  OTHERS @ ?DUP IF  ." Other lines: " 0 .R CR  THEN ;

: .TEXT ( u -- )  .REQUESTS  REQUESTS @ IF  .CLASSES .TIMES  DUP .PATHS  THEN  DROP  .OTHERS ;
```

`REPORT` opens the logs, counts them, and prints the report to a file id, with `OUTFILE-EXECUTE`, which sends what a word prints to a file. It does it all inside `SCOPE-EXECUTE`, so the tables are given back, and the files closed, as soon as the report is done. `PRINTER` holds the word that prints it, which is `.TEXT` for now. Try it out on the logs, with the three busiest paths:

```forth
' .TEXT VALUE PRINTER

: SUMMARIZE ( addr u u2 fileid -- )
    {: top out :}
    OPEN-LOG  START-COUNTS START-TIMES  TALLY-ALL
    top PRINTER out OUTFILE-EXECUTE ;

: REPORT ( addr u u2 fileid -- )  ['] SUMMARIZE SCOPE-EXECUTE ;
S" access.log" 3 STDOUT REPORT
\ Requests: 9, from 4 clients
\ Statuses: 2xx 6, 3xx 1, 4xx 1, 5xx 1
\ Times: median 9ms, 95th percentile 579ms, slowest 952ms
\ Busiest paths:
\ Path       Requests  Mean ms
\ /readings         4       14
\ /                 2        3
\ /alerts           1      952
\ Other lines: 1
```

## A report for a spreadsheet

A spreadsheet wants CSV, a row for each path. `.QUOTED-CSV` writes the path in double quotes, doubling any double quote in it, so that a path with a comma or a quote in it is still one field:

```forth
: .CSV-PATH ( u1 addr u2 n -- u3 )
    {: rows key len count :}
    rows IF
        key len .QUOTED-CSV  count  key len PATH-MS TABLE@ DROP count MEAN  S" ,%d,%d" FORMAT TYPE CR
        rows 1-
    ELSE  0  THEN ;

: .CSV ( u -- )  ." path,requests,mean_ms" CR  SORT-PATHS  PATHS ['] .CSV-PATH EACH-KEY  DROP ;
' .CSV TO PRINTER
S" access.log" 3 STDOUT REPORT
\ path,requests,mean_ms
\ "/readings",4,14
\ "/",2,3
\ "/alerts",1,952
```

A report often goes in a file that something else reads, such as a web server that serves it. `REPLACE-FILE-EXECUTE` writes it to a new file beside that one, and puts it in that one's place only once it's whole, so whatever reads it never finds half a report, and a report that fails partway leaves the last one as it was:

```forth
S" access.log" 3 S" paths.csv" W/O ' REPORT REPLACE-FILE-EXECUTE
S" paths.csv" SLURP-FILE  2DUP TYPE  DROP FREE THROW
\ path,requests,mean_ms
\ "/readings",4,14
\ "/",2,3
\ "/alerts",1,952
' .TEXT TO PRINTER
```

## The whole program

The program is four files. `parse.fth` reads a line, `inputs.fth` opens the logs, `summary.fth` counts and prints, and `logs.fth` is the program itself, which reads the options and the name of the log to read, and picks the printer for `--format`. Save this as `parse.fth`:

```forth parse.fth
BEGIN-STRUCTURE REQUEST
    FIELD: REQUEST.TIME
    2 CELLS +FIELD REQUEST.CLIENT
    2 CELLS +FIELD REQUEST.PATH
    FIELD: REQUEST.STATUS
    FIELD: REQUEST.MS
END-STRUCTURE

: FIELD? ( scanner addr u -- flag )  ROT SCAN? ;

: NUMBER-FIELD? ( scanner addr u -- n flag )  FIELD? IF  1 GROUP S>N? EXIT  THEN  0 FALSE ;

: TEXT-FIELD? ( addr1 u1 scanner addr2 u2 -- addr3 u3 flag )
    2 PICK SCAN-POS {: line len scanner pattern plen start :}
    scanner pattern plen FIELD? 0= IF  0 0 FALSE EXIT  THEN
    line start +  scanner SCAN-POS 1- start -  TRUE ;

: PARSE-SCANNED ( request addr u scanner -- flag )
    {: request line len scanner :}
    scanner S" (\S+) " FIELD? 0= IF  FALSE EXIT  THEN
    1 GROUP S>TIME? 0= IF  DROP FALSE EXIT  THEN  request REQUEST.TIME !
    line len scanner S" \S+ " TEXT-FIELD? 0= IF  2DROP FALSE EXIT  THEN  request REQUEST.CLIENT 2!
    scanner S" [A-Z]+ " FIELD? 0= IF  FALSE EXIT  THEN
    line len scanner S" /\S* " TEXT-FIELD? 0= IF  2DROP FALSE EXIT  THEN  request REQUEST.PATH 2!
    scanner S" ([1-5]\d\d) \d+ " NUMBER-FIELD? 0= IF  DROP FALSE EXIT  THEN  request REQUEST.STATUS !
    scanner S" (\d{1,9})ms$" NUMBER-FIELD? 0= IF  DROP FALSE EXIT  THEN  request REQUEST.MS !
    TRUE ;

: PARSE-REQUEST ( request addr u -- flag )  2DUP ['] PARSE-SCANNED SCANNER-EXECUTE ;
```

Save this as `inputs.fth`:

```forth inputs.fth
: OPENED ( fileid ior -- fileid )  THROW  DUP CLOSE-LATER DROP ;

: ROTATED ( addr1 u1 n -- addr2 u2 )  S" %s.%d" FORMAT ;
: GZIPPED ( addr1 u1 n -- addr2 u2 )  S" %s.%d.gz" FORMAT ;
: ROTATED? ( addr u n -- flag )  >R  2DUP R@ ROTATED FILE-EXISTS?  -ROT R> GZIPPED FILE-EXISTS?  OR ;
: OLDEST ( addr u -- n )  {: path len :}  0  BEGIN  path len 2 PICK 1+ ROTATED?  WHILE  1+  REPEAT ;

: OPEN-PART ( addr u -- fileid )
    2DUP R/O BIN OPEN-FILE  ?DUP IF  NIP -ROT S" Unable to read %s." FORMAT THROW$  THEN
    NIP NIP  DUP CLOSE-LATER DROP ;

: OPEN-ROTATED ( addr u n -- fileid )
    >R  2DUP R@ GZIPPED FILE-EXISTS? IF  R> GZIPPED OPEN-PART  OPEN-GUNZIP OPENED  ELSE  R> ROTATED OPEN-PART  THEN ;

: OPEN-LOG ( addr u -- fileid )
    {: path len :}
    path len OLDEST {: rotated :}
    rotated  BEGIN  DUP WHILE  path len 2 PICK OPEN-ROTATED  SWAP 1-  REPEAT  DROP
    path len OPEN-PART  rotated 1+ OPEN-CONCAT OPENED
    UTF8 OPEN-TEXT OPENED ;
```

Save this as `summary.fth`:

```forth summary.fth
REQUIRE parse.fth
REQUIRE inputs.fth

4096 CONSTANT LINE-LIMIT
60000 CONSTANT MAX-MS

VARIABLE REQUESTS
VARIABLE OTHERS
CREATE CLASSES  5 CELLS ALLOT
0 VALUE CLIENTS
0 VALUE PATHS
0 VALUE PATH-MS
VARIABLE SLOWEST
0 VALUE TIMES

: KEPT-TABLE ( -- table )  TABLE DUP FREE-LATER DROP ;

: START-COUNTS ( -- )
    0 REQUESTS !  0 OTHERS !  CLASSES 5 CELLS ERASE
    KEPT-TABLE TO CLIENTS  KEPT-TABLE TO PATHS  KEPT-TABLE TO PATH-MS ;

: COUNTED ( request -- )
    1 REQUESTS +!
    1 OVER REQUEST.STATUS @ 100 / 1- CELLS CLASSES +  +!
    1 OVER REQUEST.CLIENT 2@ CLIENTS TABLE+!
    1 OVER REQUEST.PATH 2@ PATHS TABLE+!
    DUP REQUEST.MS @  SWAP REQUEST.PATH 2@ PATH-MS TABLE+! ;

: START-TIMES ( -- )
    0 SLOWEST !
    MAX-MS 1+ CELLS ALLOCATE THROW  DUP FREE-LATER DROP  DUP MAX-MS 1+ CELLS ERASE  TO TIMES ;

: TIMED ( request -- )  REQUEST.MS @  DUP SLOWEST @ MAX SLOWEST !  MAX-MS MIN CELLS TIMES +  1 SWAP +! ;

: NTH-TIME ( u -- n )
    0  MAX-MS 1+ 0 DO
        TIMES I CELLS + @ +  2DUP < IF  2DROP I UNLOOP EXIT  THEN
    LOOP  2DROP MAX-MS ;

: PERCENTILE ( -- n ) ( F: r -- )
    REQUESTS @ 1- S>F F* 100E F/  FDUP F>S  DUP S>F F-
    DUP NTH-TIME S>F  1+ REQUESTS @ 1- MIN NTH-TIME S>F
    FOVER F-  FROT F*  F+  FROUND F>S ;

: TALLY ( request addr u -- request )  2 PICK -ROT PARSE-REQUEST IF  DUP COUNTED  DUP TIMED  ELSE  1 OTHERS +!  THEN ;

: SKIP-REST ( addr u fileid -- )
    {: buffer size fileid :}
    BEGIN  buffer size fileid READ-LINE THROW  0=  SWAP size <  OR  UNTIL ;

: READ-LINES ( request fileid buffer -- request )
    {: fileid buffer :}
    BEGIN  buffer LINE-LIMIT 1+ fileid READ-LINE THROW  WHILE
        DUP LINE-LIMIT > IF
            DROP  buffer LINE-LIMIT 1+ fileid SKIP-REST  1 OTHERS +!
        ELSE
            buffer SWAP TALLY
        THEN
    REPEAT  DROP ;

: TALLY-LINES ( fileid -- )
    REQUEST [: SWAP LINE-LIMIT 1+ ['] READ-LINES ALLOCATE-EXECUTE  DROP ;] ALLOCATE-EXECUTE ;

: TALLY-ALL ( fileid -- )
    ['] TALLY-LINES CATCH ?DUP IF
        NIP  REQUESTS @ OTHERS @ + 1+  S" Stopped reading at line %d." FORMAT THROW$
    THEN ;

: MEAN ( n1 n2 -- n3 )  >R 2* R@ + R> 2* / ;

: .REQUESTS ( -- )  ." Requests: " REQUESTS @ 0 .R  ." , from " CLIENTS #KEYS 0 .R ."  clients" CR ;

: .CLASSES ( -- )
    ." Statuses:"  FALSE  5 0 DO
        CLASSES I CELLS + @ ?DUP IF  SWAP IF  ." ,"  THEN  I 1+ SPACE 0 .R ." xx " 0 .R  TRUE  THEN
    LOOP  DROP CR ;

: .TIMES ( -- )
    ." Times: median " 50E PERCENTILE 0 .R  ." ms, 95th percentile " 95E PERCENTILE 0 .R  ." ms, slowest " SLOWEST @ 0 .R ." ms" CR ;

: .PATH ( u1 addr u2 n -- u3 )
    {: rows key len count :}
    rows IF
        key len TYPE 9 EMIT  count 0 .R 9 EMIT  key len PATH-MS TABLE@ DROP count MEAN 0 .R CR
        rows 1-
    ELSE  0  THEN ;

: SORT-PATHS ( -- )  PATHS SORT-KEYS  PATHS ['] > SORT-TABLE ;

: .PATH-TABLE ( u -- )  ." Path" 9 EMIT ." Requests" 9 EMIT ." Mean ms" CR  PATHS ['] .PATH EACH-KEY  DROP ;

: .PATHS ( u -- )  SORT-PATHS  ." Busiest paths:" CR  ['] .PATH-TABLE >STRING-EXECUTE  OVER >R TABULATE TYPE  R> FREE THROW ;

: .OTHERS ( -- )  OTHERS @ ?DUP IF  ." Other lines: " 0 .R CR  THEN ;

: .TEXT ( u -- )  .REQUESTS  REQUESTS @ IF  .CLASSES .TIMES  DUP .PATHS  THEN  DROP  .OTHERS ;

: .CSV-PATH ( u1 addr u2 n -- u3 )
    {: rows key len count :}
    rows IF
        key len .QUOTED-CSV  count  key len PATH-MS TABLE@ DROP count MEAN  S" ,%d,%d" FORMAT TYPE CR
        rows 1-
    ELSE  0  THEN ;

: .CSV ( u -- )  ." path,requests,mean_ms" CR  SORT-PATHS  PATHS ['] .CSV-PATH EACH-KEY  DROP ;

' .TEXT VALUE PRINTER

: SUMMARIZE ( addr u u2 fileid -- )
    {: top out :}
    OPEN-LOG  START-COUNTS START-TIMES  TALLY-ALL
    top PRINTER out OUTFILE-EXECUTE ;

: REPORT ( addr u u2 fileid -- )  ['] SUMMARIZE SCOPE-EXECUTE ;
```

`logs.fth` reads the options with `PARSE-OPTIONS`, and then the log's name with `NEXT-ARG`, which leaves the next argument that isn't an option, or an empty string when there are no more. It checks them all before it opens anything, and `USAGE-ERROR` says what's wrong, and leaves with exit status 2. Save this as `logs.fth`:

```forth logs.fth
REQUIRE summary.fth

S" How many of the busiest paths to list" 5 S" -t --top" NUMBER-OPTION TOP
S" How to write the report: text or csv" S" text" S" -f --format" TEXT-OPTION REPORT-FORMAT
S" Write the report to this file, replacing it once the report is whole" S" " S" -o --output" TEXT-OPTION OUTPUT-FILE
PARSE-OPTIONS

NEXT-ARG 2CONSTANT LOG-PATH
LOG-PATH NIP 0= [IF]  S" Name the log to read, such as access.log." USAGE-ERROR  [THEN]
NEXT-ARG DUP [IF]  S" Unexpected argument %s." FORMAT USAGE-ERROR  [ELSE]  2DROP  [THEN]
TOP 1 < [IF]  TOP S" --top needs a number above 0, not %d." FORMAT USAGE-ERROR  [THEN]

: PRINTER-FOR ( addr u -- xt )
    2DUP S" text" COMPARE 0= IF  2DROP ['] .TEXT EXIT  THEN
    2DUP S" csv" COMPARE 0= IF  2DROP ['] .CSV EXIT  THEN
    S" --format needs text or csv, not %s." FORMAT USAGE-ERROR ;

REPORT-FORMAT PRINTER-FOR TO PRINTER
OUTPUT-FILE NIP [IF]  LOG-PATH TOP  OUTPUT-FILE W/O ' REPORT REPLACE-FILE-EXECUTE  [ELSE]  LOG-PATH TOP STDOUT REPORT  [THEN]
```

A project file names the program's file with `MAIN`, so that `--build` knows what to build. Save this as `project.fth`:

```forth project.fth
MAIN logs.fth
```

Then, in another terminal in the same folder, run it on the logs:

```console
$ ians-forth logs.fth access.log
Requests: 9, from 4 clients
Statuses: 2xx 6, 3xx 1, 4xx 1, 5xx 1
Times: median 9ms, 95th percentile 579ms, slowest 952ms
Busiest paths:
Path              Requests  Mean ms
/readings                4       14
/                        2        3
/alerts                  1      952
/readings/latest         1        4
/wp-login.php            1        1
Other lines: 1
```

## Testing it

The tests write their logs into memory file systems from `MEMORY-SYSTEM`, and run the program's words inside `FILE-SYSTEM-EXECUTE`, so that `OPEN-LOG` finds the logs there rather than on the disk. They check that the logs are read oldest first, what a missing log says, the report and the CSV for a few requests, a log with no requests, a line that's too long, and a gzipped log that was cut short, as a full disk might leave it. `REPORTED` prints the report into a string, with `$>FILE`, so the tests can compare it. Save this as `tests/logs-test.fth`:

```forth tests/logs-test.fth
REQUIRE ../summary.fth

VARIABLE PRINTED
: WRITE-GZ ( addr1 u1 addr2 u2 -- )  W/O BIN CREATE-FILE THROW >R  GZIP R@ WRITE-FILE THROW  R> CLOSE-FILE THROW ;
: READ-LOG ( addr u -- addr2 u2 )  [: OPEN-LOG SLURP-FID  OVER >R PRINTED $!  R> FREE THROW ;] SCOPE-EXECUTE  PRINTED $@ ;
: REPORTED ( addr u u2 -- addr2 u2 )  PRINTED $FREE  [: PRINTED $>FILE  DUP CLOSE-LATER DROP  REPORT ;] SCOPE-EXECUTE  PRINTED $@ ;

TESTING OPEN-LOG

MEMORY-SYSTEM VALUE ROTATION
: ROTATE ( -- )
    S\" two\n" S" access.log.2.gz" WRITE-GZ
    S\" one\n" S" access.log.1" SPIT-FILE
    S\" now\n" S" access.log" SPIT-FILE
    S\" elsewhere\n" S" error.log" SPIT-FILE ;
ROTATION ' ROTATE FILE-SYSTEM-EXECUTE

T{ S" access.log" ROTATION ' READ-LOG FILE-SYSTEM-EXECUTE S\" two\none\nnow\n" COMPARE -> 0 }T
T{ S" error.log" ROTATION ' READ-LOG FILE-SYSTEM-EXECUTE S\" elsewhere\n" COMPARE -> 0 }T
T{ S" missing.log" ROTATION ' READ-LOG ' FILE-SYSTEM-EXECUTE CATCH NIP NIP NIP NIP -> -69 }T
T{ -69 ERROR$ S" Unable to read missing.log." COMPARE -> 0 }T

TESTING REPORT

MEMORY-SYSTEM VALUE FEW
: WRITE-FEW ( -- )
    S\" 2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5321 12ms\n2026-12-14T09:30:04Z 192.0.2.9 GET / 304 0 3ms\n2026-12-14T09:31:10Z 192.0.2.17 GET /readings 200 5288 20ms\n2026-12-14T09:32:00Z 192.0.2.40 - - 400 0 0ms\n2026-12-14T09:33:15Z 192.0.2.9 GET /alerts 503 0 952ms\n" S" access.log" SPIT-FILE ;
FEW ' WRITE-FEW FILE-SYSTEM-EXECUTE
: FEW-REPORT ( u -- addr u )  S" access.log" ROT FEW ['] REPORTED FILE-SYSTEM-EXECUTE ;

T{ 5 FEW-REPORT S\" Requests: 4, from 2 clients\nStatuses: 2xx 2, 3xx 1, 5xx 1\nTimes: median 16ms, 95th percentile 812ms, slowest 952ms\nBusiest paths:\nPath       Requests  Mean ms\n/readings         2       16\n/                 1        3\n/alerts           1      952\nOther lines: 1\n" COMPARE -> 0 }T
T{ 1 FEW-REPORT S\" Busiest paths:\nPath       Requests  Mean ms\n/readings         2       16\nOther lines: 1\n" STRING-SUFFIX? -> TRUE }T
T{ ' .CSV TO PRINTER  2 FEW-REPORT  ' .TEXT TO PRINTER  S\" path,requests,mean_ms\n\"/readings\",2,16\n\"/\",1,3\n" COMPARE -> 0 }T

MEMORY-SYSTEM VALUE NOTHING
: WRITE-NOTHING ( -- )  S\" not a request\n\n" S" access.log" SPIT-FILE ;
NOTHING ' WRITE-NOTHING FILE-SYSTEM-EXECUTE
T{ S" access.log" 5 NOTHING ' REPORTED FILE-SYSTEM-EXECUTE S\" Requests: 0, from 0 clients\nOther lines: 2\n" COMPARE -> 0 }T

TESTING a line that's too long

MEMORY-SYSTEM VALUE LONG
: WRITE-LONG ( -- )
    S" access.log" W/O CREATE-FILE THROW {: out :}
    S" 2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5321 12ms" out WRITE-LINE THROW
    5000 0 DO  S" x" out WRITE-FILE THROW  LOOP  S" " out WRITE-LINE THROW
    S" 2026-12-14T09:30:04Z 192.0.2.9 GET / 304 0 3ms" out WRITE-LINE THROW
    out CLOSE-FILE THROW ;
LONG ' WRITE-LONG FILE-SYSTEM-EXECUTE
T{ S" access.log" 5 LONG ' REPORTED FILE-SYSTEM-EXECUTE  2DUP S" Requests: 2," STRING-PREFIX?  -ROT S\" Other lines: 1\n" STRING-SUFFIX? -> TRUE TRUE }T

TESTING a damaged gzip file

MEMORY-SYSTEM VALUE DAMAGED
: DAMAGE ( -- )
    S" access.log.1.gz" W/O BIN CREATE-FILE THROW >R
    S\" 2026-12-14T00:00:10Z 192.0.2.4 GET /readings 200 5120 9ms\n" GZIP 12 - R@ WRITE-FILE THROW  R> CLOSE-FILE THROW
    S\" 2026-12-14T00:01:00Z 192.0.2.4 GET / 200 1187 2ms\n" S" access.log" SPIT-FILE ;
DAMAGED ' DAMAGE FILE-SYSTEM-EXECUTE
T{ S" access.log" 5 DAMAGED ' REPORTED ' FILE-SYSTEM-EXECUTE CATCH NIP NIP NIP NIP NIP -> -39 }T
T{ -39 ERROR$ S" Stopped reading at line 1: Unexpected end of file." COMPARE -> 0 }T

ROTATION FREE THROW  FEW FREE THROW  NOTHING FREE THROW  LONG FREE THROW  DAMAGED FREE THROW
PRINTED $FREE
```

`--test` runs them:

```console
$ ians-forth --test tests/logs-test.fth
11 tests passed.
```

## Building it

`--build` makes the program into a command called `logs`, after the file that `MAIN` names, which runs on a computer without Ian's Forth:

```console
$ ians-forth --build
$ ./logs --help
Options:
  -t, --top=N        How many of the busiest paths to list (default 5)
  -f, --format=TEXT  How to write the report: text or csv (default text)
  -o, --output=TEXT  Write the report to this file, replacing it once the report is whole
  -h, --help         Print this help
```

That's a program that reads a set of logs as one, however they were rotated, in as little memory for a year as for a day, and that counts what it can't read rather than stopping at it.

## Going further

The [log analyzer](https://github.com/IanWold/Forth/tree/main/Examples/logs) in Examples is this program grown a little further. It reads its settings from a file and environment variables too, with `PARSE-SETTINGS`, reads standard input for a log named `-`, and writes the report as JSON as well. It reports when the logs start and end, a sparkline of the requests in each hour of the day, how many of each path's requests failed with a 5xx status, and the slowest of each. It counts the bytes it read and their SHA-256 hash, through layers from `OPEN-COUNTING`, `OPEN-HASH` and `OPEN-TEE`, can stop after so many bytes with `OPEN-LIMIT`, and can stop at bytes that aren't UTF-8. It sets limits on how many different paths and clients it keeps, since a client that asks for a million different paths would otherwise make it keep a million counts.

Here are a few ways to take this one further yourself:

- Count the requests in each hour of the day, in an array of 24 cells, and print them with `SPARKLINE`.
- Keep at most 1000 different paths in the table, and count the requests for any others under `(other paths)`.
- Read standard input when the log's name is `-`, as in `zcat old.log.gz | ians-forth logs.fth -`, with `STDIN >BYTES` in place of the files that `OPEN-LOG` joins.

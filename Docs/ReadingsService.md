In this tutorial, we'll build a small service that answers questions over TCP about the readings that a weather station keeps: the latest reading from each station, and what a station read on a given day. A request is one line, and so is a JSON answer, while a text answer ends with a blank line, so a person can talk to the service with `nc`, and a program in any language can talk to it with a few lines of code. It reads the readings from the station's files, a day to a file of gzipped CSV, and answers many connections at once, each in a task of its own.

A service that anyone on the network can connect to has to expect the worst of what they send, so a lot of what we'll build is about limits: how long a request can be, how long a connection can sit idle, how many connections it answers at once, and which files a request can make it read. The service we'll end up with is a smaller version of the [readings service](https://github.com/IanWold/Forth/tree/main/Examples/service) in Examples, and the end of this tutorial says what that one does besides. It assumes you've read the [tutorial](Tutorial.md), and it helps to have read [Building a Weather Station](WeatherStation.md), which writes the files that this service reads. The [Networking](Networking.md) and [Tasks](Tasks.md) guides say more about sockets and tasks than we will here.

Make a folder for the program, and start `ians-forth` in it. You can type each piece at the prompt as you go, and try out each word once it's defined. The whole program is at the end, in the files that make it a project.

## Some readings

The station's files are read with the [readings](https://github.com/IanWold/Forth/tree/main/Examples/readings) package, which the weather station writes them with, so that the two programs agree on what's in them. A program that uses a package is a project, with a `project.fth` that names it. Save this as `project.fth`:

```forth project.fth
DEPENDS readings https://github.com/IanWold/forth-weather-readings v0.1.0
```

Then, in another terminal in the same folder, `--get` fetches the package:

```console
$ ians-forth --get
Got readings v0.1.0
```

Back at the prompt, `REQUIRE readings` loads it. We'll need some readings to answer questions about, so `APPEND-READINGS` writes a reading from late on 13 December and six from the morning of the 14th, from two stations, into the files that the weather station would have written them to. Each reading is a row with its time, its station and its humidity:

```forth
REQUIRE readings
S" readings" MAKE-DIR THROW
S\" 2026-12-13T23:59:00Z,garden,50\n" S" readings/2026-12-13.csv.gz" APPEND-READINGS
S\" 2026-12-14T09:30:00Z,garden,52\n2026-12-14T09:30:00Z,shed,63\n" S" readings/2026-12-14.csv.gz" APPEND-READINGS
S\" 2026-12-14T09:31:00Z,garden,59\n2026-12-14T09:31:00Z,shed,40\n" S" readings/2026-12-14.csv.gz" APPEND-READINGS
S\" 2026-12-14T09:32:00Z,garden,66\n2026-12-14T09:32:00Z,shed,47\n" S" readings/2026-12-14.csv.gz" APPEND-READINGS
```

## The newest day

The latest readings are in the newest day's file. A day's file is named for its date, so the newest one is the name that sorts last. `GLOB` runs a word on each file whose name matches a pattern, and `NEWER` keeps the name if it's a day's file and sorts after the newest so far:

```forth
: DEFAULT-FOLDER ( -- addr u )  S" readings" ;
DEFAULT-FOLDER 2VALUE FOLDER

1 CELLS +USER NEWEST

: DAY-FILE? ( addr u -- flag )  S" \d{4}-\d{2}-\d{2}\.csv\.gz$" MATCH? ;

: NEWER ( addr u -- )
    2DUP DAY-FILE? IF  2DUP NEWEST $@ COMPARE 0> IF  NEWEST $!  EXIT  THEN  THEN  2DROP ;
```

`NEWEST` is a user variable, made with `+USER`, rather than a `VARIABLE`. Each task has its own copy of a user variable, and the service will answer each connection in a task of its own, so two connections asking at once never share it. It holds a string, which `$!` keeps in it and `$@` fetches.

`NEWEST-DAY` leaves the newest day, as a time, and the path of its file. It reads the day from the file's name, without the `.csv.gz` on the end, and throws when there are no files yet:

```forth
: NEWEST-DAY ( -- n addr u )
    NEWEST $FREE  FOLDER S" *.csv.gz" PATH-JOIN ['] NEWER GLOB
    NEWEST $@ DUP 0= IF  -24 S" There are no readings yet." THROW$  THEN
    2DUP BASENAME 7 - S>TIME? DROP  -ROT ;
NEWEST-DAY TYPE SPACE S" %F" TIME>S TYPE  \ readings/2026-12-14.csv.gz 2026-12-14
```

## The latest readings

Finding the latest reading from each station takes a record for each one, laid out by `STATION`: the time and the humidity of its latest reading, and its name. A station's name is at most 32 characters, as the package makes sure, so it fits in the record:

```forth
BEGIN-STRUCTURE STATION
    FIELD: STATION.TIME
    FIELD: STATION.HUMIDITY
    FIELD: STATION.LENGTH
    32 CHARS +FIELD STATION.TEXT
END-STRUCTURE

: STATION.NAME ( station -- addr u )  DUP STATION.TEXT SWAP STATION.LENGTH @ ;
```

The records go in a vector, a list that grows as it needs to. `STATION-OF` finds a station's record in it, or adds one, and `NOTE` puts a reading in its station's record. A day's file is in the order the readings were taken, so the last one noted for each station is its latest:

```forth
: STATION-OF ( vector addr u -- station )
    {: stations name len :}
    stations @ 0 ?DO
        I stations NTH @  DUP STATION.NAME name len COMPARE 0= IF  UNLOOP EXIT  THEN  DROP
    LOOP
    STATION ALLOCATE THROW  len OVER STATION.LENGTH !  name OVER STATION.TEXT len CHARS MOVE
    DUP stations PUSH ;

: NOTE ( vector n1 n2 addr u -- vector )
    {: stations when humidity name len :}
    stations name len STATION-OF  when OVER STATION.TIME !  humidity SWAP STATION.HUMIDITY !
    stations ;
```

`LATEST-EXECUTE` reads the newest day into a vector with `EACH-READING`, and runs a word with the day and the vector. It registers `FREE-STATIONS` with `EXECUTE-LATER`, so the records and the vector are given back once the word has finished with them, even if it throws:

```forth
: FREE-STATIONS ( vector -- )  DUP [: FREE THROW ;] EACH  FREE THROW ;

: LATEST-EXECUTE ( i*x xt -- j*x )
    [: >R  NEWEST-DAY  VECTOR DUP ['] FREE-STATIONS EXECUTE-LATER DROP  -ROT ['] NOTE EACH-READING  R> EXECUTE ;]
    SCOPE-EXECUTE ;
```

Try it out with a word that prints each station's name and latest humidity:

```forth
: .HUMIDITIES ( n vector -- )  NIP [: DUP STATION.NAME TYPE SPACE STATION.HUMIDITY @ . ;] EACH ;
' .HUMIDITIES LATEST-EXECUTE  \ garden 66 shed 47
```

## Answers from templates

A person reading the answer wants a table, and the table is easiest to change when it's written as it will look. A template is text with Forth between `{{` and `}}`, which runs where it sits. Save this as `templates/latest.txt`, with a tab between the columns:

```text templates/latest.txt
Latest readings, on {{ SWAP .DATE }}
Station	Humidity	Time
{{ DUP @ 0 ?DO  I OVER NTH @ }}
{{ DUP STATION.NAME TYPE }}	{{ DUP STATION.HUMIDITY @ 0 .R }}%	{{ STATION.TIME @ .CLOCK }} UTC
{{ LOOP  DROP }}
```

The template takes what `LATEST-EXECUTE` gives the word it runs, the day and the vector. The first block prints the day, and the next starts a loop over the stations, which the last block ends. A line that has nothing on it but blocks doesn't print its line break, so the loop doesn't leave blank lines. `TEMPLATE-FILE` makes a template into a word, and `TEMPLATE-IN` finds the template in `TEMPLATE-FOLDER` with `PROGRAM-PATH`, which leads to the program's folder, or to the files inside the program once it's built:

```forth
: .DATE ( n -- )  S" %F" TIME>S TYPE ;
: .CLOCK ( n -- )  S" %R" TIME>S TYPE ;

: DEFAULT-TEMPLATES ( -- addr u )  S" templates" ;
DEFAULT-TEMPLATES 2VALUE TEMPLATE-FOLDER

: TEMPLATE-IN ( addr u -- xt )  TEMPLATE-FOLDER 2SWAP PATH-JOIN PROGRAM-PATH TEMPLATE-FILE ;

S" latest.txt" TEMPLATE-IN VALUE LATEST-TEMPLATE
```

The columns are separated by tabs, and `TABULATE` lines them up, so `TABULATED` runs a word, gathers what it prints into a string with `>STRING-EXECUTE`, and prints it as a table:

```forth
: TABULATED ( i*x xt -- j*x )  >STRING-EXECUTE  OVER >R TABULATE TYPE  R> FREE THROW ;
: .LATEST-TABLE ( n vector -- )  LATEST-TEMPLATE TABULATED ;
' .LATEST-TABLE LATEST-EXECUTE
\ Latest readings, on 2026-12-14
\ Station  Humidity  Time
\ garden        66%  09:32 UTC
\ shed          47%  09:32 UTC
```

## Answers in JSON

A program asking wants JSON, which the words in the `JSON` word list write into a string, a piece at a time. `BUILT` holds the string, in a user variable, as `NEWEST` does. `AS-JSON` says whether the request asked for JSON, and `.LATEST` answers in whichever it asked for:

```forth
ALSO JSON
1 CELLS +USER BUILT
1 CELLS +USER AS-JSON

: JSON-STATION ( station -- )
    BUILT JSON{
    S" name" BUILT JSON-KEY  DUP STATION.NAME BUILT JSON$
    S" humidity" BUILT JSON-KEY  DUP STATION.HUMIDITY @ BUILT JSON#
    S" time" BUILT JSON-KEY  STATION.TIME @ S" " TIME>S BUILT JSON$
    BUILT }JSON ;

: JSON-LATEST ( n vector -- )
    BUILT JSON{
    S" day" BUILT JSON-KEY  SWAP S" %F" TIME>S BUILT JSON$
    S" stations" BUILT JSON-KEY  BUILT JSON[  ['] JSON-STATION EACH  BUILT ]JSON
    BUILT }JSON  BUILT $@ TYPE CR ;

: .LATEST ( -- )  AS-JSON @ IF  ['] JSON-LATEST  ELSE  ['] .LATEST-TABLE  THEN  LATEST-EXECUTE ;
TRUE AS-JSON !  .LATEST  BUILT $FREE
\ {"day":"2026-12-14","stations":[{"name":"garden","humidity":66,"time":"2026-12-14T09:32:00Z"},{"name":"shed","humidity":47,"time":"2026-12-14T09:32:00Z"}]}
```

`JSON$` escapes what it writes, so a name with a quote in it would still make good JSON. `TIME>S` with an empty format writes the time as ISO 8601, which any language can read.

## A day's readings

The other question is what a station read on a given day: how many readings it took, the lowest and the highest, with their times, and the mean. `DAILY` holds what's needed to work those out, and `TALLY` adds a reading to it, skipping the other stations' readings:

```forth
BEGIN-STRUCTURE DAILY
    2 CELLS +FIELD DAILY.NAME
    FIELD: DAILY.TIME
    FIELD: DAILY.COUNT
    FIELD: DAILY.SUM
    FIELD: DAILY.LOWEST
    FIELD: DAILY.LOWEST-TIME
    FIELD: DAILY.HIGHEST
    FIELD: DAILY.HIGHEST-TIME
END-STRUCTURE

: DAILY.MEAN ( daily -- n )  DUP DAILY.SUM @ 2*  OVER DAILY.COUNT @ +  SWAP DAILY.COUNT @ 2* / ;

: TALLY ( daily n1 n2 addr u -- daily )
    {: stats when humidity name len :}
    name len stats DAILY.NAME 2@ COMPARE IF  stats EXIT  THEN
    1 stats DAILY.COUNT +!  humidity stats DAILY.SUM +!
    humidity stats DAILY.LOWEST @ < IF  humidity stats DAILY.LOWEST !  when stats DAILY.LOWEST-TIME !  THEN
    humidity stats DAILY.HIGHEST @ > IF  humidity stats DAILY.HIGHEST !  when stats DAILY.HIGHEST-TIME !  THEN
    stats ;
```

`DAILY.MEAN` rounds to the nearest whole percent, by adding half the count before it divides. `READ-DAY` reads a day's file with `TALLY`, and says so when there's no file for the day, or no readings in it from the station:

```forth
: READ-DAY ( addr u n daily -- daily )
    {: name len day stats :}
    stats DAILY ERASE  name len stats DAILY.NAME 2!  day stats DAILY.TIME !
    101 stats DAILY.LOWEST !  -1 stats DAILY.HIGHEST !
    day FOLDER READINGS-PATH  2DUP FILE-EXISTS? 0= IF
        2DROP  -24 day S" %F" TIME>S S" No readings on %s." FORMAT THROW$
    THEN
    stats -ROT ['] TALLY EACH-READING
    DUP DAILY.COUNT @ 0= IF  -24 name len day S" %F" TIME>S S" No readings from %s on %s." FORMAT THROW$  THEN ;
```

The text answer is another template. Save this as `templates/day.txt`:

```text templates/day.txt
{{ DUP DAILY.NAME 2@ TYPE }} on {{ DUP DAILY.TIME @ .DATE }}, {{ DUP DAILY.COUNT @ 0 .R }} readings
Lowest	{{ DUP DAILY.LOWEST @ 0 .R }}%	at {{ DUP DAILY.LOWEST-TIME @ .CLOCK }} UTC
Highest	{{ DUP DAILY.HIGHEST @ 0 .R }}%	at {{ DUP DAILY.HIGHEST-TIME @ .CLOCK }} UTC
Mean	{{ DAILY.MEAN 0 .R }}%
```

The JSON answer gives the lowest and the highest as objects of their own, with `JSON-EXTREME`, and `.DAY` answers in whichever the request asked for, with a `DAILY` from `ALLOCATE-EXECUTE`, which gives it back when `.DAY` has finished with it:

```forth
S" day.txt" TEMPLATE-IN VALUE DAY-TEMPLATE

: JSON-EXTREME ( n1 n2 addr u -- )
    BUILT JSON-KEY  BUILT JSON{
    S" humidity" BUILT JSON-KEY  BUILT JSON#
    S" time" BUILT JSON-KEY  S" " TIME>S BUILT JSON$
    BUILT }JSON ;

: JSON-DAY ( daily -- )
    {: stats :}
    BUILT JSON{
    S" station" BUILT JSON-KEY  stats DAILY.NAME 2@ BUILT JSON$
    S" day" BUILT JSON-KEY  stats DAILY.TIME @ S" %F" TIME>S BUILT JSON$
    S" readings" BUILT JSON-KEY  stats DAILY.COUNT @ BUILT JSON#
    stats DAILY.LOWEST-TIME @  stats DAILY.LOWEST @  S" lowest" JSON-EXTREME
    stats DAILY.HIGHEST-TIME @  stats DAILY.HIGHEST @  S" highest" JSON-EXTREME
    S" mean" BUILT JSON-KEY  stats DAILY.MEAN BUILT JSON#
    BUILT }JSON  BUILT $@ TYPE CR ;

: .DAY-TABLE ( daily -- )  DAY-TEMPLATE TABULATED ;
: .DAY ( addr u n -- )  DAILY [: READ-DAY  AS-JSON @ IF  JSON-DAY  ELSE  .DAY-TABLE  THEN ;] ALLOCATE-EXECUTE ;
```

Try it out for the garden on the 14th:

```forth
FALSE AS-JSON !
S" garden" S" 2026-12-14" S>TIME? DROP .DAY
\ garden on 2026-12-14, 3 readings
\ Lowest   52%  at 09:30 UTC
\ Highest  66%  at 09:32 UTC
\ Mean     59%
```

## Reading a request

A request is a line such as `day garden 2026-12-14`, or `json latest` for JSON. The station's name and the date in a `day` request go into the name of a file, so they're checked before they get there: the name with the package's `STATION-NAME?`, so that `day ../../etc/passwd 2026-12-14` can't read a file outside the folder, and the date with a pattern and `S>TIME?`, which turns it into a time. `GROUP` leaves the parts of the request that a regular expression matched, but only until the next match, so `KEPT` copies each one into `PAD`, which every task has one of, before `STATION-NAME?` matches the name:

```forth
: KEPT ( addr1 u1 addr2 u2 -- addr2 u3 )  {: from len buffer limit :}  from buffer len limit MIN  DUP >R MOVE  buffer R> ;

: DAY-REQUEST ( -- addr u n )
    1 GROUP PAD 33 KEPT  2 GROUP PAD 40 + 11 KEPT  {: name len date dlen :}
    name len STATION-NAME? 0= IF
        -24 name len S" Requires a station's name of lowercase letters, digits and hyphens, not %s." FORMAT THROW$
    THEN
    date dlen S" ^\d{4}-\d{2}-\d{2}$" MATCH? IF  date dlen S>TIME? IF  name len ROT EXIT  THEN  DROP  THEN
    -24 date dlen S" Requires a day such as 2026-12-14, not %s." FORMAT THROW$ ;
```

`KEPT` copies no more than it's told to, which is one more character than a name or a date can have, so one that's too long is still refused rather than cut short. The help is a template too. Save this as `templates/help.txt`:

```text templates/help.txt
Requests, one to a line:
latest	The latest reading from each station
day STATION DATE	What a station read on a day, as in day garden 2026-12-14
help	This list
quit	Closes the connection
Put json before latest or day for an answer in JSON.
```

`ANSWERED` answers a request, and throws for one it can't answer:

```forth
S" help.txt" TEMPLATE-IN VALUE HELP-TEMPLATE
: .HELP ( -- )  HELP-TEMPLATE TABULATED ;

: ANSWERED ( addr u -- )
    BUILT $FREE  TRIM
    2DUP S" json " STRING-PREFIX? DUP AS-JSON !  IF  5 /STRING TRIM  THEN
    2DUP S" latest" COMPARE 0= IF  2DROP .LATEST EXIT  THEN
    2DUP S" help" COMPARE 0= IF  2DROP .HELP EXIT  THEN
    2DUP S" ^day\s+(\S+)\s+(\S+)$" MATCH? IF  2DROP DAY-REQUEST .DAY EXIT  THEN
    -24 -ROT S" Unknown request: %s. Try help." FORMAT THROW$ ;
S" json day shed 2026-12-14" ANSWERED
\ {"station":"shed","day":"2026-12-14","readings":3,"lowest":{"humidity":40,"time":"2026-12-14T09:31:00Z"},"highest":{"humidity":63,"time":"2026-12-14T09:30:00Z"},"mean":50}
S" day ../secrets 2026-12-14" ANSWERED
\ ANSWERED: DAY-REQUEST: Requires a station's name of lowercase letters, digits and hyphens, not ../secrets.
```

## Errors are answers too

A request the service can't answer still needs an answer, so the client knows what went wrong, and the connection should stay open for the next one. `ANSWER` makes the whole answer into a string, with `>STRING-EXECUTE`, so that an error partway through doesn't send half an answer. When `ANSWERED` throws, `>STRING-EXECUTE` gives back the string it was gathering, and `ANSWER` makes an error answer instead, with the exception's message from `ERROR$`, as text or as JSON. Exceptions -299 and -28 aren't about the request, but mean the task is being cancelled or the program stopped, so those go on up:

```forth
: .ERROR ( n -- )
    ERROR$  AS-JSON @ 0= IF  ." error: " TYPE CR EXIT  THEN
    BUILT $FREE  BUILT JSON{  S" error" BUILT JSON-KEY  BUILT JSON$  BUILT }JSON  BUILT $@ TYPE CR ;

: ENDED ( -- )  AS-JSON @ 0= IF  CR  THEN  BUILT $FREE ;

: ANSWER ( addr u -- addr2 u2 )
    [: ANSWERED ENDED ;] ['] >STRING-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP -299 = OVER -28 = OR IF  THROW  THEN
        [: .ERROR ENDED ;] >STRING-EXECUTE
    THEN ;
PREVIOUS
```

`ENDED` ends a text answer with a blank line. `PREVIOUS` takes the `JSON` word list off the search order again, since the rest of the program doesn't need it. Try it out:

```forth
S" day porch 2026-12-14" ANSWER 2DUP TYPE  DROP FREE THROW
\ error: No readings from porch on 2026-12-14.
S" json weather" ANSWER 2DUP TYPE  DROP FREE THROW
\ {"error":"Unknown request: weather. Try help."}
```

## A conversation

A connection is a conversation: requests, one to a line, each with its answer, until the client says `quit` or goes away. The socket words are in the `NET` word list. `TALK` reads each request with `READ-LINE` into a buffer one character longer than the longest request, so it can tell a request that's too long, and answers that one with an error and ends the conversation, since there's no telling where the next request starts. `TIMEOUT-EXECUTE` gives each `READ-LINE` `IDLE` milliseconds, so a client that goes quiet can't hold the connection forever. `CLOSING` logs why a connection was closed:

```forth
ALSO NET
256 CONSTANT LONGEST
30000 VALUE IDLE

: CLOSING ( addr u -- )  S" reason" LOG-FIELD  S" Closed a connection" LOG-INFO ;

: REPLY ( addr u fileid -- )  >R ANSWER  OVER SWAP R> WRITE-FILE  SWAP FREE THROW  THROW ;

: TALK ( fileid buffer -- )
    {: socket buffer :}
    BEGIN  buffer LONGEST 1+ socket IDLE ['] READ-LINE TIMEOUT-EXECUTE THROW  WHILE
        DUP LONGEST > IF
            DROP  S\" error: Requires a request of at most 256 characters.\n\n" socket WRITE-FILE DROP
            S" too-long" CLOSING  EXIT
        THEN
        buffer SWAP TRIM  DUP 0= IF  2DROP  ELSE
            2DUP S" quit" COMPARE 0= IF  2DROP S" quit" CLOSING  EXIT  THEN
            2DUP socket REPLY  S" request" LOG-FIELD  S" Answered" LOG-INFO
        THEN
    REPEAT  DROP  S" closed" CLOSING ;
```

`CONVERSE` holds a conversation on a connection, in a buffer from `ALLOCATE-EXECUTE`, and closes the connection with `CLOSE-LATER` however the conversation ends. A client that went quiet gets logged as idle, and any other failure, such as a client that went away mid-answer, as a warning, so that one connection's trouble doesn't stop the service:

```forth
: CONVERSE ( fileid -- )
    DUP CLOSE-LATER DROP
    LONGEST 1+ ['] TALK ['] ALLOCATE-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP -299 = IF  THROW  THEN
        DUP -292 = IF  DROP S" idle" CLOSING  EXIT  THEN
        ERROR$ S" error" LOG-FIELD  S" failed" S" reason" LOG-FIELD  S" Closed a connection" LOG-WARN
    THEN ;
```

To try a conversation at the prompt, the prompt is the client, and a task holds the conversation. The task's log lines would land in the middle of what we type, so for now the log goes into a string, by pointing `LOG-FID` at a file id that writes into one, and `.LOG` prints what's in it. `HEAR` prints an answer, up to the blank line at its end, or says when the connection closed:

```forth
VARIABLE LOGGED
LOGGED $>FILE TO LOG-FID
: .LOG ( -- )  LOGGED $@ TYPE  S" " LOGGED $! ;

CREATE LINE  LONGEST 2 + ALLOT
: HEAR ( fileid -- )
    BEGIN  LINE LONGEST 2 + 2 PICK READ-LINE THROW  WHILE
        DUP 0= IF  2DROP EXIT  THEN  LINE SWAP TYPE CR
    REPEAT  2DROP ." (closed)" CR ;
```

`CREATE-SERVER` listens on a port, and `OPEN-SOCKET` connects to it from the prompt. `ACCEPT-SOCKET` takes the connection on the server's side, and `TALKER` holds the conversation on it:

```forth
8794 CREATE-SERVER VALUE SERVER
S" localhost" 8794 OPEN-SOCKET VALUE CALLER
TASK TALKER  TALKER CONSTRUCT
SERVER ACCEPT-SOCKET 1 ' CONVERSE TALKER START-TASK-WITH
S" latest" CALLER WRITE-LINE THROW  CALLER HEAR
\ Latest readings, on 2026-12-14
\ Station  Humidity  Time
\ garden        66%  09:32 UTC
\ shed          47%  09:32 UTC
S" quit" CALLER WRITE-LINE THROW  CALLER HEAR  \ (closed)
CALLER CLOSE-SOCKET
.LOG
\ 2026-12-14T09:30:00Z INFO Answered task=TALKER request=latest
\ 2026-12-14T09:30:00Z INFO Closed a connection task=TALKER reason=quit
```

## Many connections at once

Each connection gets a task, and a task is a thread, so a service that started one for every connection could be made to start thousands. Instead, we'll give the service a fixed number of tasks, its *slots*, made once with `CONSTRUCT` in memory from `ALLOCATE`, and a connection that comes when they're all busy gets an answer saying so, and is closed. A slot is free when its task isn't running or waiting:

```forth
: SLOT ( slots n -- task )  /TASK * + ;

: BUSY? ( task -- flag )  TASK-STATE  DUP TASK-RUNNING =  SWAP TASK-WAITING =  OR ;

: FREE-SLOT ( slots n -- task flag )
    0 ?DO  DUP I SLOT  DUP BUSY? 0= IF  NIP TRUE UNLOOP EXIT  THEN  DROP  LOOP
    FALSE ;

: HAND-OFF ( slots n fileid -- slots n )
    >R  2DUP FREE-SLOT IF
        R> SWAP >R  1 ['] CONVERSE R> START-TASK-WITH
    ELSE
        DROP  S\" error: Busy, so try again soon.\n\n" R@ WRITE-FILE DROP
        S" busy" CLOSING  R> CLOSE-SOCKET
    THEN ;

: OPEN-SLOTS ( n -- slots )
    DUP /TASK * ALLOCATE THROW  DUP FREE-LATER DROP
    SWAP 0 ?DO  DUP I SLOT CONSTRUCT  LOOP ;
```

`ACCEPTOR` is a task that takes each connection as it comes and hands it off, forever. `SERVING` starts it, waits for a number on the stop channel, which will be the number of the signal that stops the program, and then stops the acceptor, and the slots that are busy, with `KILL`:

```forth
: ACCEPTING ( server slots n -- )  {: server slots n :}  BEGIN  slots n  server ACCEPT-SOCKET HAND-OFF  2DROP  AGAIN ;

TASK ACCEPTOR  ACCEPTOR CONSTRUCT

: STOP-SLOTS ( slots n -- )  0 ?DO  DUP I SLOT  DUP BUSY? IF  KILL  ELSE  DROP  THEN  LOOP  DROP ;

: SERVING ( stop server slots n -- n )
    {: stop server slots n :}
    server slots n 3 ['] ACCEPTING ACCEPTOR START-TASK-WITH
    stop RECEIVE DROP
    ACCEPTOR KILL  slots n STOP-SLOTS ;
```

`LISTENING` makes the slots and serves inside `TASK-GROUP-EXECUTE`. The acceptor belongs to the group, and so do the slots' tasks, since the acceptor starts them, so the group waits for every one of them to finish before it returns, and none is left using the server or a slot's memory after it's gone. `SERVE-READINGS` logs the signal that stopped it:

```forth
: LISTENING ( server n stop -- n )
    {: server n stop :}
    n OPEN-SLOTS {: slots :}
    stop server slots n ['] SERVING TASK-GROUP-EXECUTE ;

: SERVE-READINGS ( server n stop -- )
    ['] LISTENING SCOPE-EXECUTE
    S" signal" LOG-FIELD#  S" Stopped" LOG-INFO ;
```

Try it out with a service of one slot, so the second connection finds it busy, and a stop channel that the prompt sends 15 down, as SIGTERM would:

```forth
TASK SERVICE  SERVICE CONSTRUCT
1 CHANNEL VALUE STOPS
SERVER 1 STOPS 3 ' SERVE-READINGS SERVICE START-TASK-WITH
S" localhost" 8794 OPEN-SOCKET TO CALLER
S" day shed 2026-12-14" CALLER WRITE-LINE THROW  CALLER HEAR
\ shed on 2026-12-14, 3 readings
\ Lowest   40%  at 09:31 UTC
\ Highest  63%  at 09:30 UTC
\ Mean     50%
S" localhost" 8794 OPEN-SOCKET VALUE OTHER
OTHER HEAR  OTHER CLOSE-SOCKET  \ error: Busy, so try again soon.
15 STOPS SEND  SERVICE JOIN
CALLER HEAR  CALLER CLOSE-SOCKET  \ (closed)
.LOG
\ 2026-12-14T09:30:00Z INFO Answered task=CONVERSE request="day shed 2026-12-14"
\ 2026-12-14T09:30:00Z INFO Closed a connection task=ACCEPTOR reason=busy
\ 2026-12-14T09:30:00Z INFO Stopped task=SERVICE signal=15
SERVER CLOSE-SERVER
LOG-FID CLOSE-FILE THROW  STDERR TO LOG-FID
PREVIOUS
```

`JOIN` waited until the service had stopped, and the connection that was still open was closed, since `KILL` cancelled its task and `CLOSE-LATER` closed it. The slot's task is named after the word it runs, `CONVERSE`, in the log. `CLOSE-SERVER` stops listening on the port, the log goes back to standard error, and `PREVIOUS` takes the `NET` word list off the search order again.

## The whole program

The program is three files and the templates, which are already saved. `answers.fth` answers requests, `server.fth` takes connections, and `service.fth` is the program itself, which reads the options, makes the server, and runs `SERVE-READINGS` inside `SIGNALS-EXECUTE`, whose channel brings the signal that stops it. The templates are loaded by `LOAD-TEMPLATES` when the program starts, rather than as the file is read, so the tests can point `TEMPLATE-FOLDER` at them first. Save this as `answers.fth`:

```forth answers.fth
REQUIRE readings
ALSO JSON

: DEFAULT-FOLDER ( -- addr u )  S" readings" ;
DEFAULT-FOLDER 2VALUE FOLDER
: DEFAULT-TEMPLATES ( -- addr u )  S" templates" ;
DEFAULT-TEMPLATES 2VALUE TEMPLATE-FOLDER

1 CELLS +USER NEWEST
1 CELLS +USER BUILT
1 CELLS +USER AS-JSON

: DAY-FILE? ( addr u -- flag )  S" \d{4}-\d{2}-\d{2}\.csv\.gz$" MATCH? ;

: NEWER ( addr u -- )
    2DUP DAY-FILE? IF  2DUP NEWEST $@ COMPARE 0> IF  NEWEST $!  EXIT  THEN  THEN  2DROP ;

: NEWEST-DAY ( -- n addr u )
    NEWEST $FREE  FOLDER S" *.csv.gz" PATH-JOIN ['] NEWER GLOB
    NEWEST $@ DUP 0= IF  -24 S" There are no readings yet." THROW$  THEN
    2DUP BASENAME 7 - S>TIME? DROP  -ROT ;

BEGIN-STRUCTURE STATION
    FIELD: STATION.TIME
    FIELD: STATION.HUMIDITY
    FIELD: STATION.LENGTH
    32 CHARS +FIELD STATION.TEXT
END-STRUCTURE

: STATION.NAME ( station -- addr u )  DUP STATION.TEXT SWAP STATION.LENGTH @ ;

: STATION-OF ( vector addr u -- station )
    {: stations name len :}
    stations @ 0 ?DO
        I stations NTH @  DUP STATION.NAME name len COMPARE 0= IF  UNLOOP EXIT  THEN  DROP
    LOOP
    STATION ALLOCATE THROW  len OVER STATION.LENGTH !  name OVER STATION.TEXT len CHARS MOVE
    DUP stations PUSH ;

: NOTE ( vector n1 n2 addr u -- vector )
    {: stations when humidity name len :}
    stations name len STATION-OF  when OVER STATION.TIME !  humidity SWAP STATION.HUMIDITY !
    stations ;

: FREE-STATIONS ( vector -- )  DUP [: FREE THROW ;] EACH  FREE THROW ;

: LATEST-EXECUTE ( i*x xt -- j*x )
    [: >R  NEWEST-DAY  VECTOR DUP ['] FREE-STATIONS EXECUTE-LATER DROP  -ROT ['] NOTE EACH-READING  R> EXECUTE ;]
    SCOPE-EXECUTE ;

: .DATE ( n -- )  S" %F" TIME>S TYPE ;
: .CLOCK ( n -- )  S" %R" TIME>S TYPE ;

0 VALUE LATEST-TEMPLATE
0 VALUE DAY-TEMPLATE
0 VALUE HELP-TEMPLATE

: TEMPLATE-IN ( addr u -- xt )  TEMPLATE-FOLDER 2SWAP PATH-JOIN PROGRAM-PATH TEMPLATE-FILE ;

: LOAD-TEMPLATES ( -- )
    S" latest.txt" TEMPLATE-IN TO LATEST-TEMPLATE
    S" day.txt" TEMPLATE-IN TO DAY-TEMPLATE
    S" help.txt" TEMPLATE-IN TO HELP-TEMPLATE ;

: TABULATED ( i*x xt -- j*x )  >STRING-EXECUTE  OVER >R TABULATE TYPE  R> FREE THROW ;

: JSON-STATION ( station -- )
    BUILT JSON{
    S" name" BUILT JSON-KEY  DUP STATION.NAME BUILT JSON$
    S" humidity" BUILT JSON-KEY  DUP STATION.HUMIDITY @ BUILT JSON#
    S" time" BUILT JSON-KEY  STATION.TIME @ S" " TIME>S BUILT JSON$
    BUILT }JSON ;

: JSON-LATEST ( n vector -- )
    BUILT JSON{
    S" day" BUILT JSON-KEY  SWAP S" %F" TIME>S BUILT JSON$
    S" stations" BUILT JSON-KEY  BUILT JSON[  ['] JSON-STATION EACH  BUILT ]JSON
    BUILT }JSON  BUILT $@ TYPE CR ;

: .LATEST-TABLE ( n vector -- )  LATEST-TEMPLATE TABULATED ;
: .LATEST ( -- )  AS-JSON @ IF  ['] JSON-LATEST  ELSE  ['] .LATEST-TABLE  THEN  LATEST-EXECUTE ;

BEGIN-STRUCTURE DAILY
    2 CELLS +FIELD DAILY.NAME
    FIELD: DAILY.TIME
    FIELD: DAILY.COUNT
    FIELD: DAILY.SUM
    FIELD: DAILY.LOWEST
    FIELD: DAILY.LOWEST-TIME
    FIELD: DAILY.HIGHEST
    FIELD: DAILY.HIGHEST-TIME
END-STRUCTURE

: DAILY.MEAN ( daily -- n )  DUP DAILY.SUM @ 2*  OVER DAILY.COUNT @ +  SWAP DAILY.COUNT @ 2* / ;

: TALLY ( daily n1 n2 addr u -- daily )
    {: stats when humidity name len :}
    name len stats DAILY.NAME 2@ COMPARE IF  stats EXIT  THEN
    1 stats DAILY.COUNT +!  humidity stats DAILY.SUM +!
    humidity stats DAILY.LOWEST @ < IF  humidity stats DAILY.LOWEST !  when stats DAILY.LOWEST-TIME !  THEN
    humidity stats DAILY.HIGHEST @ > IF  humidity stats DAILY.HIGHEST !  when stats DAILY.HIGHEST-TIME !  THEN
    stats ;

: READ-DAY ( addr u n daily -- daily )
    {: name len day stats :}
    stats DAILY ERASE  name len stats DAILY.NAME 2!  day stats DAILY.TIME !
    101 stats DAILY.LOWEST !  -1 stats DAILY.HIGHEST !
    day FOLDER READINGS-PATH  2DUP FILE-EXISTS? 0= IF
        2DROP  -24 day S" %F" TIME>S S" No readings on %s." FORMAT THROW$
    THEN
    stats -ROT ['] TALLY EACH-READING
    DUP DAILY.COUNT @ 0= IF  -24 name len day S" %F" TIME>S S" No readings from %s on %s." FORMAT THROW$  THEN ;

: JSON-EXTREME ( n1 n2 addr u -- )
    BUILT JSON-KEY  BUILT JSON{
    S" humidity" BUILT JSON-KEY  BUILT JSON#
    S" time" BUILT JSON-KEY  S" " TIME>S BUILT JSON$
    BUILT }JSON ;

: JSON-DAY ( daily -- )
    {: stats :}
    BUILT JSON{
    S" station" BUILT JSON-KEY  stats DAILY.NAME 2@ BUILT JSON$
    S" day" BUILT JSON-KEY  stats DAILY.TIME @ S" %F" TIME>S BUILT JSON$
    S" readings" BUILT JSON-KEY  stats DAILY.COUNT @ BUILT JSON#
    stats DAILY.LOWEST-TIME @  stats DAILY.LOWEST @  S" lowest" JSON-EXTREME
    stats DAILY.HIGHEST-TIME @  stats DAILY.HIGHEST @  S" highest" JSON-EXTREME
    S" mean" BUILT JSON-KEY  stats DAILY.MEAN BUILT JSON#
    BUILT }JSON  BUILT $@ TYPE CR ;

: .DAY-TABLE ( daily -- )  DAY-TEMPLATE TABULATED ;
: .DAY ( addr u n -- )  DAILY [: READ-DAY  AS-JSON @ IF  JSON-DAY  ELSE  .DAY-TABLE  THEN ;] ALLOCATE-EXECUTE ;

: KEPT ( addr1 u1 addr2 u2 -- addr2 u3 )  {: from len buffer limit :}  from buffer len limit MIN  DUP >R MOVE  buffer R> ;

: DAY-REQUEST ( -- addr u n )
    1 GROUP PAD 33 KEPT  2 GROUP PAD 40 + 11 KEPT  {: name len date dlen :}
    name len STATION-NAME? 0= IF
        -24 name len S" Requires a station's name of lowercase letters, digits and hyphens, not %s." FORMAT THROW$
    THEN
    date dlen S" ^\d{4}-\d{2}-\d{2}$" MATCH? IF  date dlen S>TIME? IF  name len ROT EXIT  THEN  DROP  THEN
    -24 date dlen S" Requires a day such as 2026-12-14, not %s." FORMAT THROW$ ;

: .HELP ( -- )  HELP-TEMPLATE TABULATED ;

: ANSWERED ( addr u -- )
    BUILT $FREE  TRIM
    2DUP S" json " STRING-PREFIX? DUP AS-JSON !  IF  5 /STRING TRIM  THEN
    2DUP S" latest" COMPARE 0= IF  2DROP .LATEST EXIT  THEN
    2DUP S" help" COMPARE 0= IF  2DROP .HELP EXIT  THEN
    2DUP S" ^day\s+(\S+)\s+(\S+)$" MATCH? IF  2DROP DAY-REQUEST .DAY EXIT  THEN
    -24 -ROT S" Unknown request: %s. Try help." FORMAT THROW$ ;

: .ERROR ( n -- )
    ERROR$  AS-JSON @ 0= IF  ." error: " TYPE CR EXIT  THEN
    BUILT $FREE  BUILT JSON{  S" error" BUILT JSON-KEY  BUILT JSON$  BUILT }JSON  BUILT $@ TYPE CR ;

: ENDED ( -- )  AS-JSON @ 0= IF  CR  THEN  BUILT $FREE ;

: ANSWER ( addr u -- addr2 u2 )
    [: ANSWERED ENDED ;] ['] >STRING-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP -299 = OVER -28 = OR IF  THROW  THEN
        [: .ERROR ENDED ;] >STRING-EXECUTE
    THEN ;

PREVIOUS
```

Save this as `server.fth`:

```forth server.fth
REQUIRE answers.fth
ALSO NET

256 CONSTANT LONGEST
30000 VALUE IDLE

: CLOSING ( addr u -- )  S" reason" LOG-FIELD  S" Closed a connection" LOG-INFO ;

: REPLY ( addr u fileid -- )  >R ANSWER  OVER SWAP R> WRITE-FILE  SWAP FREE THROW  THROW ;

: TALK ( fileid buffer -- )
    {: socket buffer :}
    BEGIN  buffer LONGEST 1+ socket IDLE ['] READ-LINE TIMEOUT-EXECUTE THROW  WHILE
        DUP LONGEST > IF
            DROP  S\" error: Requires a request of at most 256 characters.\n\n" socket WRITE-FILE DROP
            S" too-long" CLOSING  EXIT
        THEN
        buffer SWAP TRIM  DUP 0= IF  2DROP  ELSE
            2DUP S" quit" COMPARE 0= IF  2DROP S" quit" CLOSING  EXIT  THEN
            2DUP socket REPLY  S" request" LOG-FIELD  S" Answered" LOG-INFO
        THEN
    REPEAT  DROP  S" closed" CLOSING ;

: CONVERSE ( fileid -- )
    DUP CLOSE-LATER DROP
    LONGEST 1+ ['] TALK ['] ALLOCATE-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP -299 = IF  THROW  THEN
        DUP -292 = IF  DROP S" idle" CLOSING  EXIT  THEN
        ERROR$ S" error" LOG-FIELD  S" failed" S" reason" LOG-FIELD  S" Closed a connection" LOG-WARN
    THEN ;

: SLOT ( slots n -- task )  /TASK * + ;

: BUSY? ( task -- flag )  TASK-STATE  DUP TASK-RUNNING =  SWAP TASK-WAITING =  OR ;

: FREE-SLOT ( slots n -- task flag )
    0 ?DO  DUP I SLOT  DUP BUSY? 0= IF  NIP TRUE UNLOOP EXIT  THEN  DROP  LOOP
    FALSE ;

: HAND-OFF ( slots n fileid -- slots n )
    >R  2DUP FREE-SLOT IF
        R> SWAP >R  1 ['] CONVERSE R> START-TASK-WITH
    ELSE
        DROP  S\" error: Busy, so try again soon.\n\n" R@ WRITE-FILE DROP
        S" busy" CLOSING  R> CLOSE-SOCKET
    THEN ;

: ACCEPTING ( server slots n -- )  {: server slots n :}  BEGIN  slots n  server ACCEPT-SOCKET HAND-OFF  2DROP  AGAIN ;

TASK ACCEPTOR  ACCEPTOR CONSTRUCT

: STOP-SLOTS ( slots n -- )  0 ?DO  DUP I SLOT  DUP BUSY? IF  KILL  ELSE  DROP  THEN  LOOP  DROP ;

: SERVING ( stop server slots n -- n )
    {: stop server slots n :}
    server slots n 3 ['] ACCEPTING ACCEPTOR START-TASK-WITH
    stop RECEIVE DROP
    ACCEPTOR KILL  slots n STOP-SLOTS ;

: OPEN-SLOTS ( n -- slots )
    DUP /TASK * ALLOCATE THROW  DUP FREE-LATER DROP
    SWAP 0 ?DO  DUP I SLOT CONSTRUCT  LOOP ;

: LISTENING ( server n stop -- n )
    {: server n stop :}
    n OPEN-SLOTS {: slots :}
    stop server slots n ['] SERVING TASK-GROUP-EXECUTE ;

: SERVE-READINGS ( server n stop -- )
    ['] LISTENING SCOPE-EXECUTE
    S" signal" LOG-FIELD#  S" Stopped" LOG-INFO ;

PREVIOUS
```

Save this as `service.fth`:

```forth service.fth
REQUIRE server.fth
LOAD-TEMPLATES
ALSO NET

S" The port to listen on" 7070 S" -p --port" NUMBER-OPTION PORT
S" The folder of readings that the weather station keeps" S" readings" S" -d --data" TEXT-OPTION DATA
S" How many connections to answer at once" 16 S" -c --connections" NUMBER-OPTION MOST
S" How long a connection can wait between requests" 30000 S" --idle" DURATION-OPTION WAITING
PARSE-OPTIONS

PORT 1 65536 WITHIN 0= [IF] S" --port needs a number from 1 to 65535." USAGE-ERROR [THEN]
MOST 1 < [IF] S" --connections needs a number above 0." USAGE-ERROR [THEN]
WAITING 1 < [IF] S" --idle needs a time above 0s." USAGE-ERROR [THEN]

DATA TO FOLDER  WAITING TO IDLE
PORT CREATE-SERVER  DUP ' CLOSE-SERVER EXECUTE-LATER DROP
PORT S" port" LOG-FIELD#  MOST S" connections" LOG-FIELD#  S" Listening" LOG-INFO
MOST ' SERVE-READINGS SIGNALS-EXECUTE
PREVIOUS
```

The project file names the program's file with `MAIN`, the command that `--build` makes with `OUTPUT`, and the templates to put inside it with `EMBED`. Save this as `project.fth`, in place of the one from before:

```forth project.fth
DEPENDS readings https://github.com/IanWold/forth-weather-readings v0.1.0
MAIN service.fth
OUTPUT weather-service
EMBED templates/*.txt
```

`ians-forth service.fth` starts the service, on port 7070 unless `--port` says otherwise, and logs to standard error until you stop it with Ctrl+C:

```sh
ians-forth service.fth --data readings
```

In another terminal, `nc localhost 7070` connects to it, and each line you type is a request:

```
latest
Latest readings, on 2026-12-14
Station  Humidity  Time
garden        66%  09:32 UTC
shed          47%  09:32 UTC

quit
```

Ctrl+C in the first terminal stops the service, which logs `Stopped signal=2` as it goes, 2 being SIGINT's number.

## Testing it

The tests check the answers, and then run the service in a task and talk to it over a port, as we did at the prompt: a conversation, a request that's too long, two connections at once, a stop with connections open, a service that's busy, and a connection that sits idle. The readings go in a folder from `TEMP-DIR`, which gives a new empty folder each time, so the test calls `ANSWER` as it is. To keep them off the disk, the test could write them into a `MEMORY-SYSTEM` and run each word under `FILE-SYSTEM-EXECUTE`, and a task started under it, such as the service's, reads that file system too. Save this as `tests/service-test.fth`:

```forth tests/service-test.fth
REQUIRE ../server.fth
ALSO NET

: TEST-TEMPLATES ( -- addr u )  S" ../templates" ;
TEST-TEMPLATES TO TEMPLATE-FOLDER
LOAD-TEMPLATES

VARIABLE DATA
TEMP-DIR DATA $!
DATA $@ TO FOLDER
: TODAY ( -- addr u )  DATA $@ S" 2026-12-14.csv.gz" PATH-JOIN ;
S\" 2026-12-14T09:30:00Z,garden,52\n2026-12-14T09:30:00Z,shed,63\n2026-12-14T09:31:00Z,garden,59\n" TODAY APPEND-READINGS

VARIABLE ANSWERED-TEXT
: ASKED ( addr u -- addr2 u2 )  ANSWER  OVER >R ANSWERED-TEXT $!  R> FREE THROW  ANSWERED-TEXT $@ ;

TESTING answers

T{ S" latest" ASKED S\" Latest readings, on 2026-12-14\nStation  Humidity  Time\ngarden        59%  09:31 UTC\nshed          63%  09:30 UTC\n\n" COMPARE -> 0 }T
T{ S" json latest" ASKED S\" {\"day\":\"2026-12-14\",\"stations\":[{\"name\":\"garden\",\"humidity\":59,\"time\":\"2026-12-14T09:31:00Z\"},{\"name\":\"shed\",\"humidity\":63,\"time\":\"2026-12-14T09:30:00Z\"}]}\n" COMPARE -> 0 }T
T{ S" day garden 2026-12-14" ASKED S\" garden on 2026-12-14, 2 readings\nLowest   52%  at 09:30 UTC\nHighest  59%  at 09:31 UTC\nMean     56%\n\n" COMPARE -> 0 }T
T{ S" day porch 2026-12-14" ASKED S\" error: No readings from porch on 2026-12-14.\n\n" COMPARE -> 0 }T
T{ S" json day ../secret 2026-12-14" ASKED S\" {\"error\":\"Requires a station's name of lowercase letters, digits and hyphens, not ../secret.\"}\n" COMPARE -> 0 }T
T{ S" day garden 2026-12-15" ASKED S\" error: No readings on 2026-12-15.\n\n" COMPARE -> 0 }T
T{ S" day garden tomorrow" ASKED S\" error: Requires a day such as 2026-12-14, not tomorrow.\n\n" COMPARE -> 0 }T
T{ S" weather" ASKED S\" error: Unknown request: weather. Try help.\n\n" COMPARE -> 0 }T

TESTING the server

VARIABLE LOGGED
VARIABLE PLAIN
: UNSTAMP ( addr u -- )  21 /STRING PLAIN $+!  S\" \n" PLAIN $+! ;
: LOG-LINES ( -- addr u )  PLAIN $FREE  LOGGED $@ S>FILE DUP ['] UNSTAMP EACH-LINE CLOSE-FILE THROW  LOGGED $FREE  PLAIN $@ ;
LOGGED $>FILE TO LOG-FID

TASK SERVICE  SERVICE CONSTRUCT
1 CHANNEL VALUE STOPS
0 VALUE SERVER
: STARTED ( port n -- )  SWAP CREATE-SERVER TO SERVER  SERVER SWAP STOPS 3 ['] SERVE-READINGS SERVICE START-TASK-WITH ;
: STOPPED ( n -- )  STOPS SEND  SERVICE JOIN  SERVER CLOSE-SERVER ;

CREATE LINE  LONGEST 2 + ALLOT
VARIABLE HEARD
: HEARD-LINE ( fileid -- flag )
    LINE LONGEST 2 + ROT 2000 ['] READ-LINE TIMEOUT-EXECUTE THROW
    DUP IF  LINE ROT HEARD $+!  S\" \n" HEARD $+!  ELSE  NIP  THEN ;
: HEAR ( fileid -- addr u )
    HEARD $FREE  BEGIN  DUP HEARD-LINE WHILE  HEARD $@ S\" \n\n" STRING-SUFFIX? UNTIL  ELSE  S" (closed)" HEARD $+!  THEN
    DROP  HEARD $@ ;
: CLOSED? ( fileid -- flag )  HEARD $FREE  HEARD-LINE 0= ;

0 VALUE ALICE
0 VALUE BOB
T{ 8796 2 STARTED  S" localhost" 8796 OPEN-SOCKET TO ALICE -> }T
T{ S" latest" ALICE WRITE-LINE THROW  ALICE HEAR S\" Latest readings, on 2026-12-14\n" STRING-PREFIX? -> TRUE }T
T{ S" quit" ALICE WRITE-LINE THROW  ALICE CLOSED? -> TRUE }T
T{ ALICE CLOSE-SOCKET  LOG-LINES S\" INFO Answered task=CONVERSE request=latest\nINFO Closed a connection task=CONVERSE reason=quit\n" COMPARE -> 0 }T

CREATE LONG-REQUEST  300 ALLOT  LONG-REQUEST 300 CHAR x FILL
T{ S" localhost" 8796 OPEN-SOCKET TO ALICE  LONG-REQUEST 300 ALICE WRITE-LINE THROW  ALICE HEAR S\" error: Requires a request of at most 256 characters.\n\n" COMPARE -> 0 }T
T{ ALICE CLOSED? -> TRUE }T
T{ ALICE CLOSE-SOCKET  LOG-LINES S\" INFO Closed a connection task=CONVERSE reason=too-long\n" COMPARE -> 0 }T

T{ S" localhost" 8796 OPEN-SOCKET TO ALICE  S" help" ALICE WRITE-LINE THROW  ALICE HEAR NIP 0> -> TRUE }T
T{ S" localhost" 8796 OPEN-SOCKET TO BOB  S" help" BOB WRITE-LINE THROW  BOB HEAR NIP 0> -> TRUE }T
T{ 15 STOPPED  ALICE CLOSED?  BOB CLOSED? -> TRUE TRUE }T
T{ ALICE CLOSE-SOCKET  BOB CLOSE-SOCKET  LOG-LINES S\" INFO Stopped task=SERVICE signal=15\n" STRING-SUFFIX? -> TRUE }T

300 TO IDLE
T{ 8797 1 STARTED  S" localhost" 8797 OPEN-SOCKET TO ALICE  S" help" ALICE WRITE-LINE THROW  ALICE HEAR NIP 0> -> TRUE }T
T{ S" localhost" 8797 OPEN-SOCKET TO BOB  BOB HEAR S\" error: Busy, so try again soon.\n\n" COMPARE -> 0 }T
T{ BOB CLOSED?  ALICE CLOSED? -> TRUE TRUE }T
T{ ALICE CLOSE-SOCKET  BOB CLOSE-SOCKET  2 STOPPED -> }T
T{ LOG-LINES S\" INFO Answered task=CONVERSE request=help\nINFO Closed a connection task=ACCEPTOR reason=busy\nINFO Closed a connection task=CONVERSE reason=idle\nINFO Stopped task=SERVICE signal=2\n" COMPARE -> 0 }T

LOG-FID CLOSE-FILE THROW  STDERR TO LOG-FID
LOGGED $FREE  PLAIN $FREE  HEARD $FREE  ANSWERED-TEXT $FREE
STOPS FREE THROW
DATA $@ DELETE-TREE THROW
DATA $FREE
PREVIOUS
```

`--test` runs them, and would list anything they left allocated or open:

```console
$ ians-forth --test tests/service-test.fth
24 tests passed.
```

## Building it

`--build` makes the program into a command called `weather-service`, with the templates and the readings package inside it, which runs on a computer without Ian's Forth:

```console
$ ians-forth --build
$ ./weather-service --help
Options:
  -p, --port=N         The port to listen on (default 7070)
  -d, --data=TEXT      The folder of readings that the weather station keeps (default readings)
  -c, --connections=N  How many connections to answer at once (default 16)
  --idle=DURATION      How long a connection can wait between requests (default 30s)
  -h, --help           Print this help
```

That's a service that answers as many connections as it's allowed to, keeps each request to a line, sends an idle client on its way, and stops cleanly when it's told to. It reads the files while the weather station writes them, which is safe, since `APPEND-READINGS` puts a new file in place of the old one in one step, so the service always reads a whole file.

## Going further

The [readings service](https://github.com/IanWold/Forth/tree/main/Examples/service) in Examples is this service grown a little further. It reads its settings from a file and environment variables too, with `PARSE-SETTINGS`, answers a `stations` request with how many readings each station took on the newest day, gives the median of a day as well as the mean, and comes with `ask.fth`, a client that sends one request from the command line and prints the answer, for a computer without `nc`. Its tests check every answer and every error, in text and in JSON, and what it answers when a day's file is damaged.

Here are a few ways to take this one further yourself:

- Answer `week garden` with each day's mean for the last seven days, by reading seven files with `READ-DAY`.
- Count the requests that each connection asks, in `TALK`, and log the count when the connection closes.
- Answer `day garden yesterday` as well as a date, by working out yesterday's date from the clock.

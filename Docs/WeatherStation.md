This tutorial builds a weather station: a program that reads the humidity from a few stations every so often, logs each reading, keeps the readings in files, a day to a file, and stops in order when it's asked to. A station is a board with a humidity sensor on a serial port, or a simulated one, so the program runs on any computer, and every step here runs without a board. It's the kind of program that runs for months under a service manager, so much of what we'll build is about what happens when something goes wrong: a station that's slow to answer, one that answers with nonsense, one that stops answering, and a signal to stop.

The program we'll end up with is a smaller version of the [weather station](https://github.com/IanWold/Forth/tree/main/Examples/weather) in Examples, and the end of this tutorial says what that one does besides. It assumes you've read the [tutorial](Tutorial.md), and it uses interfaces and tasks, which the [Interfaces](Interfaces.md) and [Tasks](Tasks.md) guides explain in more depth than we will here.

Make a folder for the program, and start `ians-forth` in it. You can type each piece at the prompt as you go, and try out each word once it's defined. The whole program is at the end, in the files that make it a project.

## A station

Each kind of station reads the humidity in its own way, so `STATION` is an interface, with a selector that reads the humidity in percent and one that closes the station once the program has finished with it:

```forth
INTERFACE
    SELECTOR HUMIDITY ( station -- percent )
    SELECTOR CLOSE-STATION ( station -- )
END-INTERFACE STATION
```

The first kind is a simulation, which makes up its readings from a seed, so that each simulated station reads differently, but the same way every time. It keeps its seed, and how many readings it has taken, in a structure that `SIMULATE` allocates:

```forth
BEGIN-STRUCTURE SIMULATION
    FIELD: SIMULATION.SEED
    FIELD: SIMULATION.TAKEN
END-STRUCTURE

BEGIN-IMPLEMENTATION SIMULATED-STATION
    STATION IMPLEMENTATION
    : HUMIDITY ( simulation -- percent )
        DUP SIMULATION.SEED @  OVER SIMULATION.TAKEN @ 7 * +  30 MOD 40 +
        1 ROT SIMULATION.TAKEN +! ;
    : CLOSE-STATION ( simulation -- )  FREE THROW ;
END-IMPLEMENTATION

: SIMULATE ( seed -- station )
    SIMULATION ALLOCATE THROW  TUCK SIMULATION.SEED !  0 OVER SIMULATION.TAKEN !
    SIMULATED-STATION ;
```

Try it out on a station with a seed of 12:

```forth
12 SIMULATE VALUE GARDEN
GARDEN HUMIDITY .  GARDEN HUMIDITY .  GARDEN HUMIDITY .  \ 52 59 66
```

A station is a value that `SIMULATED-STATION` made, as well as the structure inside it, so giving one back takes two steps. `DISCONNECT` closes the station, which frees the structure, and then frees the value:

```forth
: DISCONNECT ( station -- )  DUP CLOSE-STATION  FREE THROW ;
GARDEN DISCONNECT
```

## A board on a serial port

The real station is a board that answers each line saying `humidity` with a line holding the humidity. `ASK` sends a question to a file id and reads the answer as a number. The board is far away, at the end of a cable, so `ASK` doesn't trust what comes back: an end of file means the board stopped answering, and an answer that isn't a number isn't a reading. Each gets an exception of its own, from `EXCEPTION`, so the program can tell them apart later:

```forth
S" The station stopped answering." EXCEPTION CONSTANT SILENT
S" The station's answer isn't a reading." EXCEPTION CONSTANT GARBLED

: ASK ( addr u fileid -- n )
    {: port :}
    port WRITE-LINE THROW
    PAD 80 port READ-LINE THROW  0= IF  SILENT THROW  THEN
    PAD SWAP S>N? 0= IF  GARBLED THROW  THEN ;
```

`PAD` is a buffer that each task has its own of, which matters, since each station will soon be read in a task of its own. The board's implementation of `STATION` holds the file id of its port:

```forth
BEGIN-IMPLEMENTATION SERIAL-STATION
    STATION IMPLEMENTATION
    : HUMIDITY ( fileid -- percent )  S" humidity" ROT ASK ;
    : CLOSE-STATION ( fileid -- )  CLOSE-FILE THROW ;
END-IMPLEMENTATION
```

`OPEN-SERIAL` opens the port, and it's in the `serial` package, which comes with Ian's Forth. `CONNECT` makes a simulated station when there's no port, and a board's station when there is one:

```forth
REQUIRE serial
: CONNECT ( addr u baud seed -- station )
    2 PICK 0= IF  NIP NIP NIP SIMULATE  ELSE  DROP OPEN-SERIAL SERIAL-STATION  THEN ;
```

With a board plugged in, `S" /dev/ttyACM0" 9600 12 CONNECT` would leave its station, and that's the one thing in this tutorial that needs a board to try. Without one, we can still try `SERIAL-STATION` on a stand-in for the port. Any file id will do, since the file words are selectors too, so `PLAYBACK` makes one that answers from a string of answers and ignores what it's sent. `S>FILE` makes a file id that reads a string, and the stand-in's methods read from that:

```forth
BEGIN-IMPLEMENTATION PLAYBACK
    READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u1 answers -- u2 ior )  READ-FILE ;
    : WRITE-FILE ( addr u answers -- ior )  DROP 2DROP 0 ;
    : FLUSH-FILE ( answers -- ior )  DROP 0 ;
    : CLOSE-FILE ( answers -- ior )  CLOSE-FILE ;
END-IMPLEMENTATION
```

Try it out with a board that answers twice and then stops:

```forth
S\" 81\n86\n" S>FILE PLAYBACK SERIAL-STATION VALUE PORCH
PORCH HUMIDITY .  PORCH HUMIDITY .  \ 81 86
PORCH HUMIDITY  \ HUMIDITY: ASK: The station stopped answering.
PORCH DISCONNECT
```

## Giving up on a station

A board that has lost its power, or whose cable is loose, may never answer at all, and a program that waits for it forever has stopped working. `TIMEOUT-EXECUTE` runs a word with a time limit, and throws exception -292 when the limit is up. `READ-STATION` gives a station `PATIENCE` milliseconds to answer, and leaves the humidity, or the exception's number when it's a reading the program can do without, a timeout or a garbled answer. Any other exception, such as `SILENT`, goes on up:

```forth
5000 VALUE PATIENCE

: MISSED? ( n -- flag )  DUP -292 =  SWAP GARBLED =  OR ;

: READ-STATION ( station -- n )
    PATIENCE ['] HUMIDITY ['] TIMEOUT-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP MISSED? 0= IF  THROW  THEN
    THEN ;
```

`CATCH` leaves the stack as it was before `TIMEOUT-EXECUTE`, the station, the limit and the execution token, under the exception's number, so `NIP NIP NIP` drops those three. A humidity is never negative, and the exceptions' numbers always are, so the number that `READ-STATION` leaves says which it is.

To try it out, we need a station that's slow, which `SLUGGISH` makes: it waits for as many milliseconds as it's given before it answers 70. Waiting is the dull part of trying out a program like this one, though, so `IN-THE-MORNING` runs a word on a fake clock with `FAKE-CLOCK-EXECUTE`, which starts at 09:30 one morning and jumps ahead whenever the program waits:

```forth
BEGIN-IMPLEMENTATION SLUGGISH
    STATION IMPLEMENTATION
    : HUMIDITY ( ms -- percent )  MS 70 ;
    : CLOSE-STATION ( ms -- )  DROP ;
END-IMPLEMENTATION

S" 2026-12-14T09:30:00Z" S>TIME? DROP CONSTANT MORNING
: IN-THE-MORNING ( i*x xt -- j*x )  MORNING SWAP FAKE-CLOCK-EXECUTE ;
```

A station that takes two seconds is answered, and one that takes nine isn't:

```forth
2000 SLUGGISH VALUE SLOW
SLOW ' READ-STATION IN-THE-MORNING .  \ 70
SLOW DISCONNECT
9000 SLUGGISH TO SLOW
SLOW ' READ-STATION IN-THE-MORNING .  \ -292
SLOW DISCONNECT
```

Both of those came back at once, since the fake clock didn't wait.

## Sites

The program reads several stations, and each of them needs a name for its readings, a channel to send them down, and a task to read it in. A *site* keeps all of that together in one structure, with a flag for when its readings have finished. `SITES` has room for eight of them, and `#SITES` says how many there are:

```forth
BEGIN-STRUCTURE SITE
    2 CELLS +FIELD SITE.NAME
    FIELD: SITE.STATION
    FIELD: SITE.READINGS
    FIELD: SITE.DONE
    /TASK +FIELD SITE.TASK
END-STRUCTURE

8 CONSTANT MOST-SITES
CREATE SITES  MOST-SITES SITE * ALLOT
VARIABLE #SITES

: SITE# ( n -- site )  SITE * SITES + ;
: EACH-SITE ( i*x xt -- j*x )  {: xt :}  #SITES @ 0 ?DO  I SITE# xt EXECUTE  LOOP ;
```

`/TASK` is the size of a task, so each site has room for its task's memory inside it. `CONSTRUCT` makes the memory into a task, once, before the task first runs:

```forth
: CONSTRUCT-SITES ( -- )  MOST-SITES 0 DO  I SITE# SITE.TASK CONSTRUCT  LOOP ;
CONSTRUCT-SITES
```

`ADD-SITE` adds a station with its name, keeping a copy of the name with `SAVE-MEM`, since the string it's given may not last. `CLOSE-SITES` closes every site from the nth on, so that only the first n are left, and `0 CLOSE-SITES` closes them all:

```forth
: ADD-SITE ( station addr u -- )
    #SITES @ MOST-SITES = IF  -24 S" Requires at most 8 stations." THROW$  THEN
    #SITES @ SITE# {: station name len site :}
    station site SITE.STATION !  name len SAVE-MEM site SITE.NAME 2!
    1 #SITES +! ;

: CLOSE-SITE ( site -- )  DUP SITE.STATION @ DISCONNECT  SITE.NAME 2@ DROP FREE THROW ;
: CLOSE-SITES ( n -- )  #SITES @ OVER ?DO  I SITE# CLOSE-SITE  LOOP  #SITES ! ;
```

Try it out with the garden:

```forth
12 SIMULATE S" garden" ADD-SITE
0 SITE# SITE.NAME 2@ TYPE  \ garden
```

## Readings on a schedule

`TAKE-READINGS` reads a site's station and sends each reading down the site's channel, and then waits for the next tick of a ticker, until it has taken `QUOTA` readings, or forever when `QUOTA` is 0. Then it closes the channel, which tells whoever is reading the channel that there's nothing more to come:

```forth
60000 VALUE INTERVAL
0 VALUE QUOTA

: TAKE-READINGS ( site ticks -- )
    {: site ticks :}
    0 BEGIN
        site SITE.STATION @ READ-STATION  site SITE.READINGS @ SEND  1+
    DUP QUOTA <> WHILE
        ticks RECEIVE 2DROP
    REPEAT  DROP
    site SITE.READINGS @ CLOSE-CHANNEL ;
```

A ticker is a channel that a tick comes down every so often. `TICKER-EXECUTE` makes one that ticks every `INTERVAL` milliseconds, from when it was made, so the readings keep to the minute however long a station takes to answer, rather than drifting later each time. `SAMPLE` runs `TAKE-READINGS` with one, and when the station fails, it says which station it was. Exception -299 is the one that cancels a task, and that one it leaves as it is:

```forth
: SAMPLE ( site -- )
    DUP INTERVAL ['] TAKE-READINGS ['] TICKER-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP -299 = IF  THROW  THEN
        SWAP SITE.NAME 2@ S" Unable to read the %s station" FORMAT THROW$
    THEN  DROP ;
```

`START-SAMPLER` makes the site a channel that holds four readings, and starts the site's task on `SAMPLE`, with the site on the task's stack. `FREE-LATER` gives the channel back when the scope around it ends, which will be once the readings are over. `STOP-SAMPLERS` cancels every site's task with `KILL`:

```forth
: START-SAMPLER ( site -- )
    4 CHANNEL  DUP FREE-LATER DROP  OVER SITE.READINGS !  FALSE OVER SITE.DONE !
    DUP 1 ['] SAMPLE ROT SITE.TASK START-TASK-WITH ;

: STOP-SAMPLERS ( -- )  [: SITE.TASK KILL ;] EACH-SITE ;
```

To try it, `.TAKEN` prints each reading that comes down a site's channel, with the time it came, until the channel closes. Three readings, a minute apart, on the fake clock:

```forth
: .TAKEN ( site -- )
    SITE.READINGS @  BEGIN  DUP RECEIVE  WHILE  NOW S" %R" TIME>S TYPE SPACE .  REPEAT  2DROP ;
: TRY-SAMPLER ( -- )  [: 0 SITE# DUP START-SAMPLER .TAKEN ;] SCOPE-EXECUTE ;
3 TO QUOTA
' TRY-SAMPLER IN-THE-MORNING  \ 09:30 52 09:31 59 09:32 66
```

## Keeping the readings

The readings go in files, a day to a file, as gzipped CSV. Reading and writing them is the job of the [readings](https://github.com/IanWold/Forth/tree/main/Examples/readings) package, which the weather station shares with the [readings service](ReadingsService.md), so that the two programs agree on the files. A program that uses a package is a project, with a `project.fth` that names the package and where to get it. Save this as `project.fth`:

```forth project.fth
DEPENDS readings https://github.com/IanWold/forth-weather-readings v0.1.0
```

Then, in another terminal in the same folder, `--get` fetches the package:

```console
$ ians-forth --get
Got readings v0.1.0
```

Back at the prompt, `REQUIRE readings` loads it:

```forth
REQUIRE readings
```

The program keeps the readings it hasn't saved yet in a string, `BATCH`, with how many there are and the day they're from. `KEEP` adds one with the package's `WRITE-READING`, through a file id that `$>FILE` makes to write into the string, and `SAVE` adds the batch to the day's file with `APPEND-READINGS`, logs how many it saved, and starts a new batch. `READINGS-PATH` names the day's file in `FOLDER`:

```forth
: DEFAULT-FOLDER ( -- addr u )  S" readings" ;
DEFAULT-FOLDER 2VALUE FOLDER
VARIABLE BATCH
VARIABLE BATCHED
VARIABLE BATCH-DAY

: KEEP ( n1 n2 addr u -- )
    [: BATCH $>FILE  DUP CLOSE-LATER DROP  WRITE-READING THROW ;] SCOPE-EXECUTE
    1 BATCHED +! ;

: SAVE ( -- )
    BATCHED @ 0= IF  EXIT  THEN
    BATCH $@  BATCH-DAY @ FOLDER READINGS-PATH  APPEND-READINGS
    BATCHED @ S" readings" LOG-FIELD#  S" Saved" LOG-INFO
    BATCH $FREE  0 BATCHED ! ;
```

Each save rewrites the day's file, so saving every reading as it came would make a long day slow. Keeping a batch and saving it every few minutes keeps the cost down, and the most a power cut can lose is a few minutes of readings.

Try it out with two readings a minute apart. `LOG-INFO` writes a line to the log, which goes to standard error, with the time on the fake clock, and `EACH-READING` reads the file back:

```forth
FOLDER MAKE-DIR THROW
MORNING BATCH-DAY !  MORNING 52 S" garden" KEEP  MORNING 60 + 59 S" garden" KEEP
' SAVE IN-THE-MORNING  \ 2026-12-14T09:30:00Z INFO Saved readings=2
: .READING ( n1 n2 addr u -- )  2SWAP SWAP S" %T" TIME>S TYPE SPACE  -ROT TYPE SPACE . CR ;
MORNING FOLDER READINGS-PATH ' .READING EACH-READING
\ 09:30:00 garden 52
\ 09:31:00 garden 59
```

## Logging each reading

`NOTED` keeps a reading that came from a site, and logs it, with the station's name and the humidity as fields of the log line. When a reading comes from a different day from the batch, it saves the batch first, so each batch goes in its own day's file. `MISSED` logs a warning for a reading the station missed, and why:

```forth
VARIABLE TAKEN

: DAY ( n1 -- n2 )  86400 / ;

: NOTED ( n site -- )
    {: humidity site | when :}
    NOW TO when
    BATCHED @ IF  BATCH-DAY @ DAY  when DAY <> IF  SAVE  THEN  THEN
    BATCHED @ 0= IF  when BATCH-DAY !  THEN
    when humidity site SITE.NAME 2@ KEEP  1 TAKEN +!
    site SITE.NAME 2@ S" station" LOG-FIELD  humidity S" humidity" LOG-FIELD#  S" Reading" LOG-INFO ;

: MISSED ( n site -- )
    SITE.NAME 2@ S" station" LOG-FIELD
    -292 = IF  S" timeout"  ELSE  S" garbled"  THEN  S" reason" LOG-FIELD
    S" Missed a reading" LOG-WARN ;
```

`TAKE` takes what's waiting on a site's channel. A closed channel means the site has finished, a negative number is a missed reading, and anything else is a reading:

```forth
: TAKE ( site -- )
    DUP SITE.READINGS @ RECEIVE 0= IF  DROP TRUE SWAP SITE.DONE !  EXIT  THEN
    DUP 0< IF  SWAP MISSED  ELSE  SWAP NOTED  THEN ;
```

## Waiting on every station at once

The program can't wait on one station's channel while another station's readings pile up, so it waits on all of them at once with `WAIT-CHANNELS`, which takes any number of channels, and leaves the first one that has something waiting. It waits on two more besides: one that tells the program to stop, and a ticker that tells it to save. `WAIT-FOR` puts the stop and the ticker first, so that they win when everything is waiting at once, and then the channel of each site that hasn't finished:

```forth
: PENDING ( n1 site -- channel n2 | n1 )  DUP SITE.DONE @ IF  DROP EXIT  THEN  SITE.READINGS @ SWAP 1+ ;
: WAIT-FOR ( stop saving -- channel )  2 ['] PENDING EACH-SITE  -1 WAIT-CHANNELS ;
```

The `-1` says to wait as long as it takes. `RECORD` is the loop at the heart of the program. It waits, and then stops the samplers when the stop channel brings a number, saves when the ticker ticks, and otherwise takes what came from the site whose channel it was, until every site has finished. It leaves the number that stopped it, or 0 when the sites finished on their own:

```forth
: DONE? ( -- flag )  TRUE [: SITE.DONE @ AND ;] EACH-SITE ;

: SITE-OF ( channel -- site )
    #SITES @ 0 ?DO  I SITE#  2DUP SITE.READINGS @ = IF  NIP UNLOOP EXIT  THEN  DROP  LOOP  DROP 0 ;

: RECORD ( stop saving -- n )
    {: stop saving :}
    BEGIN  DONE? 0= WHILE
        stop saving WAIT-FOR
        DUP stop = IF  RECEIVE DROP  STOP-SAMPLERS  EXIT  THEN
        DUP saving = IF  RECEIVE 2DROP  SAVE  ELSE  SITE-OF TAKE  THEN
    REPEAT  0 ;
```

## Watching the stations

`SUPERVISE` starts a sampler for each site and records their readings, with a ticker for saving every five minutes. It does it inside `TASK-GROUP-EXECUTE`, which makes the samplers a group: when a sampler fails, the group cancels the others and throws the sampler's exception, and however the group ends, it waits for every task in it to finish, so no sampler is left running:

```forth
300000 VALUE SAVE-EVERY

: SUPERVISED ( stop saving -- n )  ['] START-SAMPLER EACH-SITE  RECORD ;
: SUPERVISE ( stop -- n )  SAVE-EVERY [: ['] SUPERVISED TASK-GROUP-EXECUTE ;] TICKER-EXECUTE ;
```

However the readings end, the program should save the batch and log why it stopped. `STOPPED` logs it, from the number that `RECORD` left, which is -1 when a station failed, since then `RECORD` never got to leave one:

```forth
: STOPPED ( n -- )
    TAKEN @ S" readings" LOG-FIELD#
    DUP 0< IF  DROP  S" failed" S" reason" LOG-FIELD  S" Stopped" LOG-ERROR  EXIT  THEN
    ?DUP IF  S" signal" S" reason" LOG-FIELD  S" signal" LOG-FIELD#  ELSE  S" done" S" reason" LOG-FIELD  THEN
    S" Stopped" LOG-INFO ;
```

`WATCH` starts with `OUTCOME` at -1, and registers `FINISH` with `EXECUTE-LATER`, which runs it when the scope ends, whether `SUPERVISE` returns or throws. So when `SUPERVISE` returns, `FINISH` logs the number it left, and when it throws, `FINISH` still saves and logs the failure, and then the exception carries on:

```forth
VARIABLE OUTCOME

: FINISH ( addr -- )  SAVE  @ STOPPED ;

: WATCH ( stop -- )
    0 TAKEN !  0 BATCHED !  BATCH $FREE  -1 OUTCOME !
    FOLDER MAKE-DIR ?DUP IF  FOLDER S" Unable to make the folder %s." FORMAT THROW$  THEN
    [: OUTCOME ['] FINISH EXECUTE-LATER DROP  SUPERVISE OUTCOME ! ;] SCOPE-EXECUTE ;
```

Try it out with the garden and a shed, three readings each, a second apart. The garden is a new station, so that it starts again from its first reading, and `STOPS` is the channel to stop on:

```forth
0 CLOSE-SITES
12 SIMULATE S" garden" ADD-SITE  23 SIMULATE S" shed" ADD-SITE
1000 TO INTERVAL
1 CHANNEL VALUE STOPS
STOPS ' WATCH IN-THE-MORNING
\ 2026-12-14T09:30:00Z INFO Reading station=garden humidity=52
\ 2026-12-14T09:30:00Z INFO Reading station=shed humidity=63
\ 2026-12-14T09:30:01Z INFO Reading station=garden humidity=59
\ 2026-12-14T09:30:01Z INFO Reading station=shed humidity=40
\ 2026-12-14T09:30:02Z INFO Reading station=garden humidity=66
\ 2026-12-14T09:30:02Z INFO Reading station=shed humidity=47
\ 2026-12-14T09:30:02Z INFO Saved readings=6
\ 2026-12-14T09:30:02Z INFO Stopped readings=6 reason=done
```

## Stopping when asked

A program that runs under a service manager is stopped with a signal, such as the SIGTERM that `kill`, docker and systemd send, or the SIGINT of Ctrl+C. `SIGNALS-EXECUTE` gives a word a channel that those signals come down as their numbers, 15 for SIGTERM, and `WATCH` can take that channel as its stop channel. To try it without a real signal, a task sends 15 down `STOPS` after two and a half seconds, while the stations keep reading, with `QUOTA` at 0 so they'd go on forever:

```forth
TASK SIGNALLER  SIGNALLER CONSTRUCT
: SIGNAL ( ms n -- )  SWAP MS STOPS SEND ;
: WATCH-UNTIL-SIGNAL ( -- )  2500 15 2 ['] SIGNAL SIGNALLER START-TASK-WITH  STOPS WATCH ;
0 TO QUOTA
' WATCH-UNTIL-SIGNAL IN-THE-MORNING
\ 2026-12-14T09:30:00Z INFO Reading station=garden humidity=43
\ 2026-12-14T09:30:00Z INFO Reading station=shed humidity=54
\ 2026-12-14T09:30:01Z INFO Reading station=garden humidity=50
\ 2026-12-14T09:30:01Z INFO Reading station=shed humidity=61
\ 2026-12-14T09:30:02Z INFO Reading station=garden humidity=57
\ 2026-12-14T09:30:02Z INFO Reading station=shed humidity=68
\ 2026-12-14T09:30:02Z INFO Saved readings=6
\ 2026-12-14T09:30:02Z INFO Stopped readings=6 reason=signal signal=15
```

The stations carried on from where they'd got to, since they're the same stations as before. The signal came halfway between two readings, and `KILL` stopped the samplers where they were waiting.

## When a station fails

A board that stops answering partway through stops the whole program. That might seem harsh, but a program that carries on with the stations that still work hides the failure, and one that stops is restarted by its service manager, which tries the board again and tells someone if it keeps failing. Try it with the board from before, which answers twice and then stops:

```forth
0 CLOSE-SITES
S\" 81\n86\n" S>FILE PLAYBACK SERIAL-STATION S" porch" ADD-SITE
STOPS ' WATCH IN-THE-MORNING
\ 2026-12-14T09:30:00Z INFO Reading station=porch humidity=81
\ 2026-12-14T09:30:01Z INFO Reading station=porch humidity=86
\ 2026-12-14T09:30:02Z INFO Saved readings=2
\ 2026-12-14T09:30:02Z ERROR Stopped readings=2 reason=failed
\ ... SAMPLE: SAMPLE: Unable to read the porch station: TICKER-EXECUTE: TAKE-READINGS: READ-STATION: TIMEOUT-EXECUTE: HUMIDITY: ASK: The station stopped answering.
0 CLOSE-SITES
```

The two readings it took were saved before the error came out of `WATCH`. The error says which station it was, and lists the words it came out through, starting from the task it happened in, which is named after its word, `SAMPLE`.

## The program

The program takes its stations on the command line as a list, such as `garden,shed=/dev/ttyACM0`, where a name on its own is a simulated station and `name=port` is a board. `ENTRY` splits one entry at the `=`, leaving the name and the port, which is empty when there isn't one. `SEED-OF` makes a seed from the name with `CRC32`, so each simulated station reads differently. `ADD-STATION` checks the name with the package's `STATION-NAME?`, since it goes in every row of the files, connects to the station and adds its site, and `OPEN-STATIONS` does that for each entry in the list with `SPLIT`:

```forth
: ENTRY ( addr1 u1 -- addr2 u2 addr3 u3 )
    TRIM  2DUP [CHAR] = SCAN  {: addr u rest len :}
    addr u len - TRIM  rest len DUP IF  1 /STRING TRIM  THEN ;

: SEED-OF ( addr u -- n )  CRC32 30 MOD ;

: ADD-STATION ( baud addr u -- baud )
    ENTRY {: baud name len port plen :}
    name len STATION-NAME? 0= IF
        -24 name len S" Requires stations named with lowercase letters, digits and hyphens, not %s." FORMAT THROW$
    THEN
    port plen baud name len SEED-OF CONNECT  name len ADD-SITE  baud ;

: OPEN-STATIONS ( addr u baud -- )  -ROT [CHAR] , ['] ADD-STATION SPLIT  DROP ;
```

`WATCH-STATIONS` opens the stations and watches them, in a scope that closes them again however it ends:

```forth
: WATCHING ( addr u baud stop -- )  >R  #SITES @ ['] CLOSE-SITES EXECUTE-LATER DROP  OPEN-STATIONS  R> WATCH ;
: WATCH-STATIONS ( addr u baud stop -- )  ['] WATCHING SCOPE-EXECUTE ;
```

Try it out with two readings from each of two stations named on the command line:

```forth
2 TO QUOTA
S" garden, shed" 9600 STOPS ' WATCH-STATIONS IN-THE-MORNING
\ 2026-12-14T09:30:00Z INFO Reading station=garden humidity=52
\ 2026-12-14T09:30:00Z INFO Reading station=shed humidity=63
\ 2026-12-14T09:30:01Z INFO Reading station=garden humidity=59
\ 2026-12-14T09:30:01Z INFO Reading station=shed humidity=40
\ 2026-12-14T09:30:01Z INFO Saved readings=4
\ 2026-12-14T09:30:01Z INFO Stopped readings=4 reason=done
S" Garden" 9600 STOPS WATCH-STATIONS
\ WATCH-STATIONS: SCOPE-EXECUTE: WATCHING: OPEN-STATIONS: SPLIT: ADD-STATION: Requires stations named with lowercase letters, digits and hyphens, not Garden.
```

That's every word the program needs. What's left is a file that reads the options and starts it, which comes next, along with the files that the words we've typed go into.

## The whole program

The program is three files and a test. `watch.fth` has the words, except for the stand-ins and the words for trying things out, which belong to the tests. `weather.fth` is the program itself, which reads the options, checks them, and runs `WATCH-STATIONS` inside `SIGNALS-EXECUTE`. Save this as `watch.fth`:

```forth watch.fth
REQUIRE serial
REQUIRE readings

INTERFACE
    SELECTOR HUMIDITY ( station -- percent )
    SELECTOR CLOSE-STATION ( station -- )
END-INTERFACE STATION

BEGIN-STRUCTURE SIMULATION
    FIELD: SIMULATION.SEED
    FIELD: SIMULATION.TAKEN
END-STRUCTURE

BEGIN-IMPLEMENTATION SIMULATED-STATION
    STATION IMPLEMENTATION
    : HUMIDITY ( simulation -- percent )
        DUP SIMULATION.SEED @  OVER SIMULATION.TAKEN @ 7 * +  30 MOD 40 +
        1 ROT SIMULATION.TAKEN +! ;
    : CLOSE-STATION ( simulation -- )  FREE THROW ;
END-IMPLEMENTATION

: SIMULATE ( seed -- station )
    SIMULATION ALLOCATE THROW  TUCK SIMULATION.SEED !  0 OVER SIMULATION.TAKEN !
    SIMULATED-STATION ;

: DISCONNECT ( station -- )  DUP CLOSE-STATION  FREE THROW ;

S" The station stopped answering." EXCEPTION CONSTANT SILENT
S" The station's answer isn't a reading." EXCEPTION CONSTANT GARBLED

: ASK ( addr u fileid -- n )
    {: port :}
    port WRITE-LINE THROW
    PAD 80 port READ-LINE THROW  0= IF  SILENT THROW  THEN
    PAD SWAP S>N? 0= IF  GARBLED THROW  THEN ;

BEGIN-IMPLEMENTATION SERIAL-STATION
    STATION IMPLEMENTATION
    : HUMIDITY ( fileid -- percent )  S" humidity" ROT ASK ;
    : CLOSE-STATION ( fileid -- )  CLOSE-FILE THROW ;
END-IMPLEMENTATION

: CONNECT ( addr u baud seed -- station )
    2 PICK 0= IF  NIP NIP NIP SIMULATE  ELSE  DROP OPEN-SERIAL SERIAL-STATION  THEN ;

5000 VALUE PATIENCE

: MISSED? ( n -- flag )  DUP -292 =  SWAP GARBLED =  OR ;

: READ-STATION ( station -- n )
    PATIENCE ['] HUMIDITY ['] TIMEOUT-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP MISSED? 0= IF  THROW  THEN
    THEN ;

BEGIN-STRUCTURE SITE
    2 CELLS +FIELD SITE.NAME
    FIELD: SITE.STATION
    FIELD: SITE.READINGS
    FIELD: SITE.DONE
    /TASK +FIELD SITE.TASK
END-STRUCTURE

8 CONSTANT MOST-SITES
CREATE SITES  MOST-SITES SITE * ALLOT
VARIABLE #SITES

: SITE# ( n -- site )  SITE * SITES + ;
: EACH-SITE ( i*x xt -- j*x )  {: xt :}  #SITES @ 0 ?DO  I SITE# xt EXECUTE  LOOP ;
: CONSTRUCT-SITES ( -- )  MOST-SITES 0 DO  I SITE# SITE.TASK CONSTRUCT  LOOP ;
CONSTRUCT-SITES

: ADD-SITE ( station addr u -- )
    #SITES @ MOST-SITES = IF  -24 S" Requires at most 8 stations." THROW$  THEN
    #SITES @ SITE# {: station name len site :}
    station site SITE.STATION !  name len SAVE-MEM site SITE.NAME 2!
    1 #SITES +! ;

: CLOSE-SITE ( site -- )  DUP SITE.STATION @ DISCONNECT  SITE.NAME 2@ DROP FREE THROW ;
: CLOSE-SITES ( n -- )  #SITES @ OVER ?DO  I SITE# CLOSE-SITE  LOOP  #SITES ! ;

60000 VALUE INTERVAL
0 VALUE QUOTA

: TAKE-READINGS ( site ticks -- )
    {: site ticks :}
    0 BEGIN
        site SITE.STATION @ READ-STATION  site SITE.READINGS @ SEND  1+
    DUP QUOTA <> WHILE
        ticks RECEIVE 2DROP
    REPEAT  DROP
    site SITE.READINGS @ CLOSE-CHANNEL ;

: SAMPLE ( site -- )
    DUP INTERVAL ['] TAKE-READINGS ['] TICKER-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP -299 = IF  THROW  THEN
        SWAP SITE.NAME 2@ S" Unable to read the %s station" FORMAT THROW$
    THEN  DROP ;

: START-SAMPLER ( site -- )
    4 CHANNEL  DUP FREE-LATER DROP  OVER SITE.READINGS !  FALSE OVER SITE.DONE !
    DUP 1 ['] SAMPLE ROT SITE.TASK START-TASK-WITH ;

: STOP-SAMPLERS ( -- )  [: SITE.TASK KILL ;] EACH-SITE ;

: DEFAULT-FOLDER ( -- addr u )  S" readings" ;
DEFAULT-FOLDER 2VALUE FOLDER
VARIABLE BATCH
VARIABLE BATCHED
VARIABLE BATCH-DAY

: KEEP ( n1 n2 addr u -- )
    [: BATCH $>FILE  DUP CLOSE-LATER DROP  WRITE-READING THROW ;] SCOPE-EXECUTE
    1 BATCHED +! ;

: SAVE ( -- )
    BATCHED @ 0= IF  EXIT  THEN
    BATCH $@  BATCH-DAY @ FOLDER READINGS-PATH  APPEND-READINGS
    BATCHED @ S" readings" LOG-FIELD#  S" Saved" LOG-INFO
    BATCH $FREE  0 BATCHED ! ;

VARIABLE TAKEN

: DAY ( n1 -- n2 )  86400 / ;

: NOTED ( n site -- )
    {: humidity site | when :}
    NOW TO when
    BATCHED @ IF  BATCH-DAY @ DAY  when DAY <> IF  SAVE  THEN  THEN
    BATCHED @ 0= IF  when BATCH-DAY !  THEN
    when humidity site SITE.NAME 2@ KEEP  1 TAKEN +!
    site SITE.NAME 2@ S" station" LOG-FIELD  humidity S" humidity" LOG-FIELD#  S" Reading" LOG-INFO ;

: MISSED ( n site -- )
    SITE.NAME 2@ S" station" LOG-FIELD
    -292 = IF  S" timeout"  ELSE  S" garbled"  THEN  S" reason" LOG-FIELD
    S" Missed a reading" LOG-WARN ;

: TAKE ( site -- )
    DUP SITE.READINGS @ RECEIVE 0= IF  DROP TRUE SWAP SITE.DONE !  EXIT  THEN
    DUP 0< IF  SWAP MISSED  ELSE  SWAP NOTED  THEN ;

: PENDING ( n1 site -- channel n2 | n1 )  DUP SITE.DONE @ IF  DROP EXIT  THEN  SITE.READINGS @ SWAP 1+ ;
: WAIT-FOR ( stop saving -- channel )  2 ['] PENDING EACH-SITE  -1 WAIT-CHANNELS ;

: DONE? ( -- flag )  TRUE [: SITE.DONE @ AND ;] EACH-SITE ;

: SITE-OF ( channel -- site )
    #SITES @ 0 ?DO  I SITE#  2DUP SITE.READINGS @ = IF  NIP UNLOOP EXIT  THEN  DROP  LOOP  DROP 0 ;

: RECORD ( stop saving -- n )
    {: stop saving :}
    BEGIN  DONE? 0= WHILE
        stop saving WAIT-FOR
        DUP stop = IF  RECEIVE DROP  STOP-SAMPLERS  EXIT  THEN
        DUP saving = IF  RECEIVE 2DROP  SAVE  ELSE  SITE-OF TAKE  THEN
    REPEAT  0 ;

300000 VALUE SAVE-EVERY

: SUPERVISED ( stop saving -- n )  ['] START-SAMPLER EACH-SITE  RECORD ;
: SUPERVISE ( stop -- n )  SAVE-EVERY [: ['] SUPERVISED TASK-GROUP-EXECUTE ;] TICKER-EXECUTE ;

: STOPPED ( n -- )
    TAKEN @ S" readings" LOG-FIELD#
    DUP 0< IF  DROP  S" failed" S" reason" LOG-FIELD  S" Stopped" LOG-ERROR  EXIT  THEN
    ?DUP IF  S" signal" S" reason" LOG-FIELD  S" signal" LOG-FIELD#  ELSE  S" done" S" reason" LOG-FIELD  THEN
    S" Stopped" LOG-INFO ;

VARIABLE OUTCOME

: FINISH ( addr -- )  SAVE  @ STOPPED ;

: WATCH ( stop -- )
    0 TAKEN !  0 BATCHED !  BATCH $FREE  -1 OUTCOME !
    FOLDER MAKE-DIR ?DUP IF  FOLDER S" Unable to make the folder %s." FORMAT THROW$  THEN
    [: OUTCOME ['] FINISH EXECUTE-LATER DROP  SUPERVISE OUTCOME ! ;] SCOPE-EXECUTE ;

: ENTRY ( addr1 u1 -- addr2 u2 addr3 u3 )
    TRIM  2DUP [CHAR] = SCAN  {: addr u rest len :}
    addr u len - TRIM  rest len DUP IF  1 /STRING TRIM  THEN ;

: SEED-OF ( addr u -- n )  CRC32 30 MOD ;

: ADD-STATION ( baud addr u -- baud )
    ENTRY {: baud name len port plen :}
    name len STATION-NAME? 0= IF
        -24 name len S" Requires stations named with lowercase letters, digits and hyphens, not %s." FORMAT THROW$
    THEN
    port plen baud name len SEED-OF CONNECT  name len ADD-SITE  baud ;

: OPEN-STATIONS ( addr u baud -- )  -ROT [CHAR] , ['] ADD-STATION SPLIT  DROP ;

: WATCHING ( addr u baud stop -- )  >R  #SITES @ ['] CLOSE-SITES EXECUTE-LATER DROP  OPEN-STATIONS  R> WATCH ;
: WATCH-STATIONS ( addr u baud stop -- )  ['] WATCHING SCOPE-EXECUTE ;
```

The options are declared with `TEXT-OPTION`, `NUMBER-OPTION` and `DURATION-OPTION`, which take a time such as `5m`, and read with `PARSE-OPTIONS`, as the [scripting guide](Scripting.md) explains. Save this as `weather.fth`:

```forth weather.fth
REQUIRE watch.fth

S" The stations to read, separated by commas: a name for a simulated station, or name=port for a board" S" garden" S" -s --stations" TEXT-OPTION STATIONS
S" The serial ports' speed in baud" 9600 S" -b --baud" NUMBER-OPTION BAUD
S" How long to wait between readings" 60000 S" --every" DURATION-OPTION EVERY
S" How many readings to take from each station, or 0 to keep going" 0 S" -n --count" NUMBER-OPTION WANTED
S" The folder to keep the readings in" S" readings" S" -d --data" TEXT-OPTION DATA
PARSE-OPTIONS

EVERY 1 < [IF] S" --every needs a time above 0s." USAGE-ERROR [THEN]
WANTED 0< [IF] S" --count needs a number of 0 or more." USAGE-ERROR [THEN]

EVERY TO INTERVAL  WANTED TO QUOTA  DATA TO FOLDER
STATIONS BAUD ' WATCH-STATIONS SIGNALS-EXECUTE
```

`MAIN` in the project file names the program's file, so that `--build` knows what to build. Save this as `project.fth`, in place of the one from before:

```forth project.fth
DEPENDS readings https://github.com/IanWold/forth-weather-readings v0.1.0
MAIN weather.fth
```

Run it for one reading from the garden:

```console
$ ians-forth weather.fth --count 1
2026-12-14T09:30:00Z INFO Reading station=garden humidity=52
2026-12-14T09:30:00Z INFO Saved readings=1
2026-12-14T09:30:00Z INFO Stopped readings=1 reason=done
```

Without `--count`, it reads the garden once a minute until you press Ctrl+C, and then saves and logs `Stopped readings=… reason=signal signal=2`.

## Testing it

The tests are what we tried at the prompt, written down so they can run after every change. They run `WATCH` on the fake clock, with a memory file system from `MEMORY-SYSTEM` in place of the disk, through `FILE-SYSTEM-EXECUTE`, so that the readings they save never touch a real folder. They write the log into a string, by pointing `LOG-FID` at a file id that writes into one, so they can check it line by line, times and all. The stand-ins go here, since only the tests use them. Save this as `tests/watch-test.fth`:

```forth tests/watch-test.fth
REQUIRE ../watch.fth

BEGIN-IMPLEMENTATION PLAYBACK
    READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u1 answers -- u2 ior )  READ-FILE ;
    : WRITE-FILE ( addr u answers -- ior )  DROP 2DROP 0 ;
    : FLUSH-FILE ( answers -- ior )  DROP 0 ;
    : CLOSE-FILE ( answers -- ior )  CLOSE-FILE ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION SLUGGISH
    STATION IMPLEMENTATION
    : HUMIDITY ( ms -- percent )  MS 70 ;
    : CLOSE-STATION ( ms -- )  DROP ;
END-IMPLEMENTATION

S" 2026-12-14T09:30:00Z" S>TIME? DROP CONSTANT MORNING
MEMORY-SYSTEM VALUE SCRATCH
VARIABLE LOGGED
: QUIETLY ( i*x xt -- j*x )
    LOGGED $FREE  LOGGED $>FILE TO LOG-FID
    CATCH  LOG-FID CLOSE-FILE THROW  STDERR TO LOG-FID  THROW ;
: ON-SCRATCH ( i*x xt -- j*x )  SCRATCH SWAP FILE-SYSTEM-EXECUTE ;
: IN-THE-MORNING ( i*x xt -- j*x )  MORNING SWAP FAKE-CLOCK-EXECUTE ;
: WATCHED ( i*x xt -- j*x )
    SCRATCH FREE THROW  MEMORY-SYSTEM TO SCRATCH
    [: ['] ON-SCRATCH IN-THE-MORNING ;] QUIETLY ;

VARIABLE SEEN
: NOTE-ROW ( n1 n2 addr u -- )  {: when humidity name len :}  when S" %T" TIME>S name len humidity S" %s %s %d|" FORMAT SEEN $+! ;
: SAVED ( -- addr u )  SEEN $FREE  [: MORNING FOLDER READINGS-PATH ['] NOTE-ROW EACH-READING ;] ON-SCRATCH  SEEN $@ ;

1 CHANNEL VALUE STOPS
: WATCH-ONCE ( -- )  STOPS WATCH ;
1000 TO INTERVAL

TESTING readings from a station

3 TO QUOTA
12 SIMULATE S" garden" ADD-SITE
T{ ' WATCH-ONCE WATCHED -> }T
T{ LOGGED $@ S\" 2026-12-14T09:30:00Z INFO Reading station=garden humidity=52\n2026-12-14T09:30:01Z INFO Reading station=garden humidity=59\n2026-12-14T09:30:02Z INFO Reading station=garden humidity=66\n2026-12-14T09:30:02Z INFO Saved readings=3\n2026-12-14T09:30:02Z INFO Stopped readings=3 reason=done\n" COMPARE -> 0 }T
T{ SAVED S" 09:30:00 garden 52|09:30:01 garden 59|09:30:02 garden 66|" COMPARE -> 0 }T
0 CLOSE-SITES

TESTING a station that's too slow

1 TO QUOTA
9000 SLUGGISH S" cellar" ADD-SITE
T{ ' WATCH-ONCE WATCHED -> }T
T{ LOGGED $@ S\" 2026-12-14T09:30:05Z WARN Missed a reading station=cellar reason=timeout\n2026-12-14T09:30:05Z INFO Stopped readings=0 reason=done\n" COMPARE -> 0 }T
0 CLOSE-SITES

TESTING stopping when asked

TASK SIGNALLER  SIGNALLER CONSTRUCT
: SIGNAL ( ms n -- )  SWAP MS STOPS SEND ;
: WATCH-UNTIL-SIGNAL ( -- )  2500 15 2 ['] SIGNAL SIGNALLER START-TASK-WITH  STOPS WATCH ;
0 TO QUOTA
12 SIMULATE S" garden" ADD-SITE
T{ ' WATCH-UNTIL-SIGNAL WATCHED -> }T
T{ LOGGED $@ S\" 2026-12-14T09:30:02Z INFO Saved readings=3\n2026-12-14T09:30:02Z INFO Stopped readings=3 reason=signal signal=15\n" STRING-SUFFIX? -> TRUE }T
T{ SAVED S" 09:30:00 garden 52|09:30:01 garden 59|09:30:02 garden 66|" COMPARE -> 0 }T
0 CLOSE-SITES

TESTING a station that stops answering

S\" 81\n86\n" S>FILE PLAYBACK SERIAL-STATION S" porch" ADD-SITE
T{ ' WATCH-ONCE ' WATCHED CATCH NIP -> SILENT }T
T{ LOGGED $@ S\" 2026-12-14T09:30:02Z INFO Saved readings=2\n2026-12-14T09:30:02Z ERROR Stopped readings=2 reason=failed\n" STRING-SUFFIX? -> TRUE }T
T{ SAVED S" 09:30:00 porch 81|09:30:01 porch 86|" COMPARE -> 0 }T
0 CLOSE-SITES

LOGGED $FREE  SEEN $FREE
SCRATCH FREE THROW  STOPS FREE THROW
```

`--test` runs them, and checks that they leave nothing allocated or open:

```console
$ ians-forth --test tests/watch-test.fth
11 tests passed.
```

The test of a station that's too slow waits nine seconds on the fake clock, and the test of the signal waits two and a half, but the tests take no time at all.

## Building it

`--build` makes the program into a command of its own, called `weather` after its main file, which runs on a computer without Ian's Forth, and carries the readings package inside it:

```console
$ ians-forth --build
$ ./weather --help
Options:
  -s, --stations=TEXT  The stations to read, separated by commas: a name for a simulated station, or name=port for a board (default garden)
  -b, --baud=N         The serial ports' speed in baud (default 9600)
  --every=DURATION     How long to wait between readings (default 1m)
  -n, --count=N        How many readings to take from each station, or 0 to keep going
  -d, --data=TEXT      The folder to keep the readings in (default readings)
  -h, --help           Print this help
```

That's a weather station that reads its stations on time, gives up on the slow ones, saves what it has whatever happens, and stops when it's told to. Under systemd, a unit with `ExecStart=/usr/local/bin/weather --stations garden=/dev/ttyACM0 --data /var/lib/weather` and `Restart=on-failure` runs it for as long as the computer is on, and restarts it when a station fails.

## Going further

The [weather station](https://github.com/IanWold/Forth/tree/main/Examples/weather) in Examples is this program grown a little further. It reads its settings from a file and environment variables too, with `PARSE-SETTINGS`, checks every option before it opens anything, keeps each station's last day of readings for a dashboard that it writes as JSON and as a web page from a template, and reads and drops an answer that a board sent too late, so it isn't taken for the answer to the next question. Its tests cover each of those, and a day of readings across midnight.

Here are a few ways to take this one further yourself:

- Log a warning when a station has missed several readings in a row, by counting them in its site.
- Keep a station's last reading in its site, and log them all together every hour, with another ticker for `WAIT-FOR` to wait on.
- Answer questions about the readings over TCP, as the [readings service tutorial](ReadingsService.md) does.

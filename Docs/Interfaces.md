An interface is a set of words that different kinds of value can each do in their own way. A program written with an interface's words works with any of them, so it can choose one while it runs, and its tests can give it a stand-in. This is how Go's interfaces work, and Ian's Forth's words for them come from Gforth's objects.fs, without the classes that go with them there. This guide assumes you've read the [tutorial](Tutorial.md), or know some Forth already.

The guide builds a program for a weather station: a board with a humidity sensor, which the program reads over a serial port. The same program can run on a laptop with a simulated station instead, and its tests use readings recorded earlier.

## Declaring an interface

`INTERFACE` starts an interface, `SELECTOR` declares each of its words, and `END-INTERFACE` gives it a name:

```forth
INTERFACE
  SELECTOR HUMIDITY ( station -- n )
  SELECTOR EACH-READING ( station xt -- )
END-INTERFACE STATION
```

An interface's words are called selectors. `HUMIDITY` leaves the humidity, in percent, and `EACH-READING` runs `xt` on each reading that the station has taken, oldest first.

A selector has to have a stack comment, because the comment says where the value goes. The value is the top item, as in `HUMIDITY`, unless the last item before the dashes is an xt. Then the value is the item below it, as in `EACH-READING`, so the xt goes last, as it does in `EACH-LINE` and the other words of Ian's Forth that run one.

## Implementing it

An implementation says what the selectors do for one kind of station. This one simulates a station, so the program can run without a board. Its readings come from a seed, so the same seed always gives the same ones:

```forth
: SIMULATED ( seed n -- humidity )  7 * + 30 MOD 40 + ;

BEGIN-IMPLEMENTATION SIMULATED-STATION
  STATION IMPLEMENTATION
  : HUMIDITY ( seed -- n )  4 SIMULATED ;
  : EACH-READING ( seed xt -- )  5 0 DO  OVER I SIMULATED OVER EXECUTE  LOOP 2DROP ;
END-IMPLEMENTATION
```

`BEGIN-IMPLEMENTATION` names the implementation, and `STATION IMPLEMENTATION` says that it implements `STATION`. The definitions up to `END-IMPLEMENTATION` with the names of `STATION`'s selectors are its methods. They don't replace the selectors outside the implementation, so `HUMIDITY` is still the selector afterwards.

`SIMULATED-STATION` takes the simulation's seed and leaves a station:

```forth
42 SIMULATED-STATION VALUE WEATHER
WEATHER HUMIDITY .  \ 50
WEATHER ' . EACH-READING  \ 52 59 66 43 50
```

The selectors run the simulation's methods, which get the seed in place of the station. An implementation keeps one item, so one that needs more keeps the address of a structure instead.

The station is a handle, as tables and channels are. `FREE` gives it back, and doesn't change the item it was made from.

## Words for any station

Words that use only the selectors work on any station. `PEAK` leaves the highest reading, and `REPORT` prints a line about a station:

```forth
VARIABLE HIGHEST
: NOTE ( n -- )  HIGHEST @ MAX HIGHEST ! ;
: PEAK ( station -- n )  0 HIGHEST !  ['] NOTE EACH-READING  HIGHEST @ ;
: REPORT ( station -- )  ." Now " DUP HUMIDITY .  ." peak " PEAK . ;
WEATHER REPORT  \ Now 50 peak 66
```

The stack-effect checker knows what each selector does from its comment, so it checks these words as it checks any other.

## A station on a serial port

The real station is a board on a serial port. It answers `humidity` with the humidity, and `log` with each reading it has taken, one to a line, and then an empty line. It runs on a battery, and answers `battery` with how full it is, in percent.

The battery is something that only some stations have, so it goes in an interface of its own, rather than in `STATION`:

```forth
INTERFACE
  SELECTOR BATTERY ( powered -- percent )
END-INTERFACE POWERED
```

The board's implementation implements both interfaces. Its item is the number that `OPEN-SERIAL` leaves for the port, and its methods send the board a line and read what it answers. Save this as `serial-station.fth`:

```forth serial-station.fth
CREATE REPLY 80 CHARS ALLOT

: ASK ( addr u fid -- )  WRITE-LINE THROW ;
: ANSWER ( fid -- n flag )  REPLY 80 ROT READ-LINE THROW DROP  REPLY SWAP S>N? ;

BEGIN-IMPLEMENTATION SERIAL-STATION
  STATION IMPLEMENTATION
  POWERED IMPLEMENTATION
  : HUMIDITY ( fid -- n )  S" humidity" 2 PICK ASK  ANSWER DROP ;
  : BATTERY ( fid -- percent )  S" battery" 2 PICK ASK  ANSWER DROP ;
  : EACH-READING ( fid xt -- )
    S" log" 3 PICK ASK
    BEGIN  OVER ANSWER  WHILE  OVER EXECUTE  REPEAT
    DROP 2DROP ;
END-IMPLEMENTATION
```

`ASK` and `ANSWER` aren't selectors, so they're ordinary words, which any part of the program can use. `EACH-READING` stops at the first line that isn't a number, which is the empty line at the end of the log.

Now the program can choose a station as it starts. `CONNECT` uses the board when the environment variable `STATION_PORT` names its port, and the simulation when it doesn't:

```forth
REQUIRE serial-station.fth

: CONNECT ( -- station )
  S" STATION_PORT" GETENV DUP IF  9600 OPEN-SERIAL SERIAL-STATION  ELSE  2DROP 42 SIMULATED-STATION  THEN ;
CONNECT REPORT  \ Now 50 peak 66
```

`REPORT` doesn't change at all. On the station, with `STATION_PORT` set to `/dev/ttyACM0`, the same program talks to the board.

## Recorded readings for tests

A test shouldn't depend on a board being plugged in, and the simulation's readings aren't the ones a test wants to try. A third implementation reads recordings, which hold the number of readings, the readings, and then the battery. It stands in for the board, so it implements `POWERED` too:

```forth
CREATE RAINY  4 , 81 , 86 , 90 , 88 ,  76 ,
CREATE DRY  3 , 31 , 35 , 33 ,  12 ,

BEGIN-IMPLEMENTATION RECORDED-STATION
  STATION IMPLEMENTATION
  POWERED IMPLEMENTATION
  : HUMIDITY ( addr -- n )  DUP @ CELLS + @ ;
  : BATTERY ( addr -- percent )  DUP @ 1+ CELLS + @ ;
  : EACH-READING ( addr xt -- )  SWAP DUP @ 0 ?DO  CELL+ DUP @ 2 PICK EXECUTE  LOOP 2DROP ;
END-IMPLEMENTATION
```

Then the tests give the program's words a recording:

```forth
: DAMP? ( station -- flag )  HUMIDITY 80 > ;
T{ RAINY RECORDED-STATION PEAK -> 90 }T
T{ RAINY RECORDED-STATION DAMP? -> TRUE }T
T{ DRY RECORDED-STATION DAMP? -> FALSE }T
```

The [testing guide](Testing.md) explains `T{` and `}T`, and how to keep tests in a file of their own.

## Doing more when a value can

`IMPLEMENTS?` checks whether a value implements an interface, as a type assertion does in Go. This `REPORT` prints the battery for the stations that have one, and leaves it out for the rest:

```forth
: REPORT ( station -- )
  ." Now " DUP HUMIDITY .  ." peak " DUP PEAK .
  DUP POWERED IMPLEMENTS? IF  ." battery " BATTERY .  ELSE  DROP  THEN ;
DRY RECORDED-STATION REPORT  \ Now 33 peak 35 battery 12
WEATHER REPORT  \ Now 50 peak 66
```

`IMPLEMENTS?` leaves false for anything that isn't a value of an implementation at all, such as a number, so a word can check before it uses a selector.

## When something's wrong

An implementation has to define every selector of the interfaces it implements, and `END-IMPLEMENTATION` names any that it doesn't. While `WARNINGS` is on, it also warns about a method whose stack comment doesn't match its selector's:

```forth
BEGIN-IMPLEMENTATION BROKEN-STATION
  STATION IMPLEMENTATION
  : HUMIDITY ( n -- n n )  DUP ;
END-IMPLEMENTATION
\ Warning: HUMIDITY in BROKEN-STATION takes 1 item and leaves 2, but its selector says ( station -- n ).
\ END-IMPLEMENTATION: BROKEN-STATION is missing EACH-READING.
```

A selector throws exception -269 when it's given something that isn't a value of its interface, such as a number, a value of another interface, or a value that's been given back with `FREE`:

```forth
42 HUMIDITY  \ HUMIDITY: Requires a value of STATION.
```

A selector whose stack comment ends in an ior is different: it leaves zeros and an ior of -269 instead, as the file words do for a file that isn't open.

`HELP` on an interface shows its selectors and the implementations that have been defined, and `HELP` on a selector shows its stack comment and its interface. `MARKER` forgets interfaces and implementations along with everything else, and a value of an implementation that's been forgotten throws -269 too.

## File ids are values too

Ian's Forth's own file ids are values of four interfaces, `READER`, `WRITER`, `CLOSER` and `SEEKER`, whose selectors are the standard file words, such as `READ-FILE` and `WRITE-FILE`. A program can make a file id of its own by implementing them, and every word that takes a file id works on it, as [Making a file id in Forth](Scripting.md#making-a-file-id-in-forth) shows.

File systems are values of another, `FILE-SYSTEM`, whose selectors `FS-OPEN`, `FS-DIR` and `FS-STATUS` open, list and look up files. `FILE-SYSTEM-EXECUTE` runs a word with one in place of the disk, so a file system made in Forth is where `OPEN-FILE`, `SLURP-FILE`, `GLOB` and the other words that read files by name look, as [File systems](Scripting.md#file-systems) shows.

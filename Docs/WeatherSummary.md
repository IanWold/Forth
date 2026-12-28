This is the eighth part of Learning Forth. Each part so far taught a piece of Forth on small examples, and this one puts the pieces together into the kind of program you'd write to use: a command that reads a CSV file of weather readings, and prints a table with a row for each station. It takes options, says what's wrong with a file it can't read, has tests, and builds into a command of its own, which runs where Ian's Forth isn't installed. We'll write it in three files, and try each one at the prompt before the next one uses it.

## The readings

Make a folder for the program, and save these readings in it as `readings.csv`. Each row is a station's reading for a day: the station's name, the date, the temperature in whole degrees Celsius, and the rain in millimeters:

```csv readings.csv
station,date,temperature,rain
harbor,2026-12-01,7,0
meadow,2026-12-01,5,0
ridge,2026-12-01,3,4
harbor,2026-12-02,9,12
meadow,2026-12-02,4,2
ridge,2026-12-02,-1,9
harbor,2026-12-03,6,3
meadow,2026-12-03,2,0
ridge,2026-12-03,-4,6
```

The program reads the file once, from top to bottom, keeps totals for each station as it goes, and prints them at the end. A program in more than one file is a project, as [the sixth part](Organizing.md#a-project) said, so save this beside the readings as `project.fth`:

```forth project.fth
\ Summarizes a CSV file of weather readings, a row for each station
MAIN summary.fth
```

`summary.fth` will be the file that reads the command line and runs the program. The words it uses go in two other files that only define words, so the prompt and the tests can load them without running the program.

## A station's totals

Each station needs five numbers: how many days it has readings for, its temperatures added up, the lowest and the highest, and its rain added up. In C they'd be a struct, and in Forth they're a structure. `BEGIN-STRUCTURE` starts one, each `FIELD:` adds a field a cell wide, and `END-STRUCTURE` ends it. Each field's name becomes a word that turns the address of the structure into the address of the field, so `TOTALS.RAIN @` fetches the rain, and the structure's own name, `TOTALS`, leaves its size.

The stations are kept by name in a table, which is Ian's Forth's hash map: `TABLE!` stores a value under a string, and `TABLE@` finds it again. Save this as `stations.fth`:

```forth stations.fth
BEGIN-STRUCTURE TOTALS
    FIELD: TOTALS.DAYS
    FIELD: TOTALS.DEGREES
    FIELD: TOTALS.LOW
    FIELD: TOTALS.HIGH
    FIELD: TOTALS.RAIN
END-STRUCTURE

TABLE DUP FREE-LATER DROP VALUE STATIONS

: NEW-TOTALS ( addr u -- totals )
    HERE TOTALS ALLOT  DUP TOTALS ERASE
    DUP 2SWAP STATIONS TABLE! ;

: TOTALS-FOR ( addr u -- totals )
    2DUP STATIONS TABLE@ IF  NIP NIP  ELSE  DROP NEW-TOTALS  THEN ;

: ADD-READING ( temperature rain totals -- )
    {: temperature rain station :}
    station TOTALS.DAYS @ 0= IF  temperature station TOTALS.LOW !  temperature station TOTALS.HIGH !  THEN
    1 station TOTALS.DAYS +!
    temperature station TOTALS.DEGREES +!
    station TOTALS.LOW @ temperature MIN station TOTALS.LOW !
    station TOTALS.HIGH @ temperature MAX station TOTALS.HIGH !
    rain station TOTALS.RAIN +! ;

: MEAN ( totals -- ) ( F: -- r )  DUP TOTALS.DEGREES @ S>F  TOTALS.DAYS @ S>F  F/ ;

: WETTER? ( totals1 totals2 -- flag )  TOTALS.RAIN @  SWAP TOTALS.RAIN @  < ;
```

`TOTALS-FOR` leaves a station's totals: the ones in the table if the station is there already, or new ones that `NEW-TOTALS` makes and stores if it isn't. `TABLE@` leaves what it found and a flag that says whether it found anything, as `S>N?` did in [the seventh part](CatchingErrors.md#flags-iors-and-exceptions). `HERE TOTALS ALLOT` reserves room for the totals in the dictionary's memory, as `CREATE` and `ALLOT` did in [the second part](Values.md#memory), but without a name, since the table keeps the address.

That memory lasts as long as the program does, and so does the table, which is ours to give back. `FREE-LATER` outside any `SCOPE-EXECUTE` registers it with the whole program, which gives it back when it ends, as [Memory and Resources](Memory.md#scopes) explains. Without it, the program would work just as well, but its tests would list the table as something they left allocated.

`ADD-READING` takes its three inputs into locals, since it uses each of them several times. The first reading sets the lowest and the highest, and each reading after that can only lower one or raise the other. `MEAN` has a stack comment for each stack, since it takes the totals from the data stack and leaves the mean on the float stack. `WETTER?` compares two stations' totals, so that the program can sort them by their rain.

Try them at the prompt, from the program's folder:

```forth
INCLUDE stations.fth
S" harbor" TOTALS-FOR CONSTANT HARBOR
7 0 HARBOR ADD-READING  9 12 HARBOR ADD-READING
HARBOR TOTALS.DAYS ?  HARBOR TOTALS.HIGH ?  \ 2 9
HARBOR MEAN F.  \ 8.
S" harbor" TOTALS-FOR HARBOR = .  \ -1
```

## Tests

What we just tried by hand can be tests, which can run again whenever the program changes. They go in the project's `tests` folder, and `T{` and `}T` around a line make one: the words before `->` run, and the test passes if they leave what comes after it. Save this as `tests/stations-test.fth`:

```forth tests/stations-test.fth
REQUIRE ../stations.fth

TESTING TOTALS-FOR ADD-READING MEAN WETTER?

S" harbor" TOTALS-FOR CONSTANT HARBOR
S" ridge" TOTALS-FOR CONSTANT RIDGE

T{ 7 0 HARBOR ADD-READING  9 12 HARBOR ADD-READING -> }T
T{ HARBOR TOTALS.DAYS @ -> 2 }T
T{ HARBOR TOTALS.LOW @  HARBOR TOTALS.HIGH @ -> 7 9 }T
T{ HARBOR TOTALS.RAIN @ -> 12 }T
T{ HARBOR MEAN -> 8E }T
T{ S" harbor" TOTALS-FOR -> HARBOR }T
T{ -1 4 RIDGE ADD-READING -> }T
T{ HARBOR RIDGE WETTER?  RIDGE HARBOR WETTER? -> TRUE FALSE }T
```

`REQUIRE` finds `../stations.fth` from the test file's own folder, and `TESTING` says what the tests after it are about. Run them from the program's folder:

```console
$ ians-forth --test tests/*.fth
8 tests passed.
```

Each file of tests runs in a fresh Ian's Forth, and `--test` lists anything that a file left allocated or open, which is why the table needed its `FREE-LATER`. A test that fails prints its line, and what the words left instead. [Testing](Testing.md) has the rest, such as running one test at a time, and finding the words that no test runs.

## The table

The second file prints the totals as a table. Save this as `report.fth`:

```forth report.fth
REQUIRE stations.fth

: .HEADINGS ( -- )  S\" Station\tDays\tLow\tHigh\tMean\tRain" TYPE CR ;

: .STATION ( addr u totals -- )
    {: station :}
    station TOTALS.DAYS @  station TOTALS.LOW @  station TOTALS.HIGH @  station MEAN  station TOTALS.RAIN @
    S\" %s\t%d\t%d\t%d\t%.1f\t%d" FORMAT TYPE CR ;

: .STATIONS ( -- )  .HEADINGS  STATIONS ['] .STATION EACH-KEY ;

: .SUMMARY ( -- )  ['] .STATIONS >STRING-EXECUTE  2DUP TABULATE TYPE  DROP FREE THROW ;
```

`S\"` is `S"` with escapes in the string, such as `\t` for a tab. `FORMAT` fills in a string's placeholders much as `printf` does, the first one from the deepest item: `%s` takes a string, `%d` a number, and `%.1f` a number from the float stack, with one digit after the point. `EACH-KEY` runs `.STATION` on each station's name and the totals stored under it, and `.STATION` takes the totals into a local, which leaves the name on the stack for `%s`.

`.STATIONS` prints a line for each station with tabs between its cells, and `.SUMMARY` lines them up. `>STRING-EXECUTE` runs a word, and leaves what it printed as a string that's ours, rather than printing it. `TABULATE` lines up the cells in columns, as Go's `text/tabwriter` does, with numbers on the right. Its result is short-lived, so `.SUMMARY` prints it straight away, and then gives back the string from `>STRING-EXECUTE`.

The harbor's totals are still in the table from before, since the `REQUIRE` in `report.fth` doesn't load `stations.fth` again once it's loaded, so try the table at the prompt:

```forth
INCLUDE report.fth
.SUMMARY  \ Station  Days  Low  High  Mean  Rain
\ harbor      2    7     9   8.0    12
```

## The command

The last file reads the command line and the readings, and runs the rest. Save this as `summary.fth`:

```forth summary.fth
REQUIRE report.fth

S" Only this station's readings" S" " S" -s --station" TEXT-OPTION STATION
S" List the wettest stations first" S" -w --wettest" SWITCH WETTEST
PARSE-OPTIONS

S" Requires a file of readings, starting with the line station,date,temperature,rain." EXCEPTION CONSTANT NOT-READINGS
S" Requires a reading: a station, a date, a temperature and the rain." EXCEPTION CONSTANT NOT-A-READING

: SKIP-HEADER ( fileid -- )
    PAD 80 ROT READ-LINE THROW DROP
    PAD SWAP S" station,date,temperature,rain" COMPARE IF  NOT-READINGS THROW  THEN ;

: NUMBER ( addr u -- n )
    2DUP S>N? IF  NIP NIP EXIT  THEN
    DROP NOT-A-READING -ROT S" Requires a whole number, not %s." FORMAT THROW$ ;

: WANTED? ( addr u -- flag )  STATION DUP IF  COMPARE 0=  ELSE  2DROP 2DROP TRUE  THEN ;

: READING ( addr1 u1 addr2 u2 addr3 u3 addr4 u4 n -- )
    4 <> IF  NOT-A-READING THROW  THEN
    {: station slen date dlen temperature tlen rain rlen :}
    station slen WANTED? IF
        temperature tlen NUMBER  rain rlen NUMBER  station slen TOTALS-FOR  ADD-READING
    THEN ;

: SORT-STATIONS ( -- )
    STATIONS SORT-KEYS
    WETTEST IF  STATIONS ['] WETTER? SORT-TABLE  THEN ;

: SUMMARIZE ( fileid -- )  DUP SKIP-HEADER  ['] READING EACH-ROW  SORT-STATIONS .SUMMARY ;

: READINGS-FILE ( -- addr u )
    NEXT-ARG DUP 0= IF  S" Requires a file of readings." USAGE-ERROR  THEN ;

READINGS-FILE R/O ' SUMMARIZE OPEN-FILE-EXECUTE
```

The options come first. `TEXT-OPTION` declares `--station`, with what it's for, its default, which here is an empty string, and its forms, and makes `STATION`, a word that leaves the option's text. `SWITCH` declares `--wettest`, and makes `WETTEST`, which leaves true when it's given. `PARSE-OPTIONS` reads them from the command line, and leaves the other arguments, which here is the file's name, for `NEXT-ARG`. [Options and settings](Scripting.md#options-and-settings) has the other kinds of option, and settings that come from a file or the environment.

The file starts with a header line, which `SKIP-HEADER` reads with `READ-LINE` into `PAD`, which is memory that any word can use for a moment, and checks before any reading counts. `COMPARE` leaves 0 for two strings that are the same, so `IF` throws when they differ. An empty file reads as an empty line, which isn't the header either.

`EACH-ROW` reads the rest of the file as CSV, a row at a time, and runs `READING` on each row, with each field as a string and then how many fields there are. `READING` throws for a row that doesn't have four, and takes the four into locals, so that each field has a name even if it isn't used, as the date isn't. `NUMBER` reads a field as a number, and throws with the field in its message when it isn't one. `WANTED?` says whether a station counts: every station does when there's no `--station`, and only the one it names when there is.

`SORT-STATIONS` puts the stations in alphabetical order, and then, for `--wettest`, in order of their rain, with `SORT-TABLE` and `WETTER?`. `SORT-TABLE` keeps stations with the same rain in the order they were in, so they stay alphabetical.

`READINGS-FILE` takes the file's name from the command line, and `USAGE-ERROR` stops the program when there isn't one. The last line is the only one that does anything when the file loads: it opens the file and runs `SUMMARIZE` with it, and `OPEN-FILE-EXECUTE` closes the file however `SUMMARIZE` ends, as in [the seventh part](CatchingErrors.md#scopes). Run it:

```console
$ ians-forth summary.fth readings.csv
Station  Days  Low  High  Mean  Rain
harbor      3    6     9   7.3    15
meadow      3    2     5   3.7     2
ridge       3   -4     3  -0.7    19
$ ians-forth summary.fth readings.csv --wettest
Station  Days  Low  High  Mean  Rain
ridge       3   -4     3  -0.7    19
harbor      3    6     9   7.3    15
meadow      3    2     5   3.7     2
$ ians-forth summary.fth --station meadow readings.csv
Station  Days  Low  High  Mean  Rain
meadow      3    2     5   3.7     2
```

## When something's wrong

`PARSE-OPTIONS` gives the program a `--help` of its own, which prints what each option is for:

```console
$ ians-forth summary.fth --help
Options:
  -s, --station=TEXT  Only this station's readings
  -w, --wettest       List the wettest stations first
  -h, --help          Print this help
```

Without a file, `USAGE-ERROR` says so, and prints the same list, on standard error. The program leaves with exit status 2, which is what other commands do when they're given the wrong arguments:

```console
$ ians-forth summary.fth
Requires a file of readings.

Options:
  -s, --station=TEXT  Only this station's readings
  -w, --wettest       List the wettest stations first
  -h, --help          Print this help
```

A file that isn't there is `OPEN-FILE-EXECUTE`'s error, which says where the program was when it threw, and its number:

```console
$ ians-forth summary.fth missing.csv
summary.fth:36:31: error: OPEN-FILE-EXECUTE: File not found: missing.csv [-69]
```

A reading that isn't a number is ours. Save this as `bad.csv`:

```csv bad.csv
station,date,temperature,rain
harbor,2026-12-01,warm,0
```

```console
$ ians-forth summary.fth bad.csv
summary.fth:36:31: error: Requires a whole number, not warm. [-2049]
  at NUMBER (summary.fth:16:73)
  at READING (summary.fth:24:26)
  at EACH-ROW (built in)
  at SUMMARIZE (summary.fth:31:57)
  at OPEN-FILE-EXECUTE (built in)
```

The first line has the message that `THROW$` gave, and the exception's number, which is the second that this program made. The lines after it say which words it was thrown through, with the innermost first, and the line and column in each that called the next. Either way, an exception that nothing catches ends the program with exit status 1.

## Building it

`--build` makes the project's program into a command, called after the file that `MAIN` names:

```console
$ ians-forth --build
$ ./summary readings.csv --station ridge
Station  Days  Low  High  Mean  Rain
ridge       3   -4     3  -0.7    19
```

The command is a copy of `ians-forth` with the program's files inside it, so it's about the same size, and it runs on any computer that `ians-forth` itself would run on, without Ian's Forth installed. All of its arguments go to the program, so `./summary --help` is the program's help. [Building a program to share](Scripting.md#building-a-program-to-share) has more, such as putting files that the program reads inside it too, and [Projects and Packages](Projects.md#what-a-built-program-carries) says what a built program carries.

That's a whole program, in the shape most of them take in Ian's Forth: words that only define in some files, a main file that reads the command line and runs them, tests beside them, and a project file that the tools read.

## Exercises

Write a test for `.SUMMARY`, with `PRINTS?`, which runs a word and leaves true if it printed exactly a string.

<details>
<summary>A solution</summary>

The test gives a station one reading, and compares the table with what it should be. Save it as `tests/report-test.fth`:

```forth tests/report-test.fth
REQUIRE ../report.fth

TESTING .SUMMARY

: ONE-READING ( -- addr u )  S\" Station  Days  Low  High  Mean  Rain\nharbor      1    7     7   7.0     0\n" ;

T{ 7 0 S" harbor" TOTALS-FOR ADD-READING -> }T
T{ ONE-READING ' .SUMMARY PRINTS? -> TRUE }T
```

```console
$ ians-forth --test tests/*.fth
10 tests passed.
```

</details>

Make the error for a row that isn't a reading say which row it was, counting the header as row 1.

<details>
<summary>A solution</summary>

A variable counts the rows, from the header on, and both of the errors that a row can have put its number in their messages:

```forth summary.fth
REQUIRE report.fth

S" Only this station's readings" S" " S" -s --station" TEXT-OPTION STATION
S" List the wettest stations first" S" -w --wettest" SWITCH WETTEST
PARSE-OPTIONS

S" Requires a file of readings, starting with the line station,date,temperature,rain." EXCEPTION CONSTANT NOT-READINGS
S" Requires a reading: a station, a date, a temperature and the rain." EXCEPTION CONSTANT NOT-A-READING

VARIABLE ROW

: SKIP-HEADER ( fileid -- )
    PAD 80 ROT READ-LINE THROW DROP
    PAD SWAP S" station,date,temperature,rain" COMPARE IF  NOT-READINGS THROW  THEN
    1 ROW ! ;

: NUMBER ( addr u -- n )
    2DUP S>N? IF  NIP NIP EXIT  THEN
    DROP NOT-A-READING ROW @ 2SWAP S" Row %d isn't a reading, since %s isn't a whole number." FORMAT THROW$ ;

: WANTED? ( addr u -- flag )  STATION DUP IF  COMPARE 0=  ELSE  2DROP 2DROP TRUE  THEN ;

: READING ( addr1 u1 addr2 u2 addr3 u3 addr4 u4 n -- )
    1 ROW +!
    4 <> IF  NOT-A-READING ROW @ S" Row %d isn't a reading." FORMAT THROW$  THEN
    {: station slen date dlen temperature tlen rain rlen :}
    station slen WANTED? IF
        temperature tlen NUMBER  rain rlen NUMBER  station slen TOTALS-FOR  ADD-READING
    THEN ;

: SORT-STATIONS ( -- )
    STATIONS SORT-KEYS
    WETTEST IF  STATIONS ['] WETTER? SORT-TABLE  THEN ;

: SUMMARIZE ( fileid -- )  DUP SKIP-HEADER  ['] READING EACH-ROW  SORT-STATIONS .SUMMARY ;

: READINGS-FILE ( -- addr u )
    NEXT-ARG DUP 0= IF  S" Requires a file of readings." USAGE-ERROR  THEN ;

READINGS-FILE R/O ' SUMMARIZE OPEN-FILE-EXECUTE
```

```console
$ ians-forth summary.fth bad.csv
summary.fth:40:31: error: Row 2 isn't a reading, since warm isn't a whole number. [-2049]
  at NUMBER (summary.fth:19:102)
  at READING (summary.fth:28:26)
  at EACH-ROW (built in)
  at SUMMARIZE (summary.fth:35:57)
  at OPEN-FILE-EXECUTE (built in)
```

</details>

The last part, [Where to Go Next](NextSteps.md), says what's left to learn, and where each of the rest of Ian's Forth's guides comes in.

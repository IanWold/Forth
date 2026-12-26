# readings

These are the words in the readings package for Ian's Forth, with the help that `ians-forth --help` prints for each one.

A program whose project.fth depends on the package types `REQUIRE readings` before using them.

## `BAD-READING ( -- n )`

The exception that EACH-READING throws for a row of a file that isn't a reading, such as one with a time it can't read, a humidity that isn't a whole number from 0 to 100, or the wrong number of fields.
Its message says which row of which file it was.

See also: `EACH-READING`

## `STATION-NAME? ( addr u -- flag )`

Leaves -1 if the string is a station's name that WRITE-READING takes, or 0 if it isn't.
A name has from 1 to 32 lowercase letters, digits and hyphens, and starts with a letter or a digit, so it never needs quotes in CSV, and it can go in a file's name or a web address as it is.

```forth
S" back-garden" STATION-NAME? .  \ -1
S" Back Garden" STATION-NAME? .  \ 0
```

See also: `WRITE-READING`

## `READINGS-PATH ( n addr1 u1 -- addr2 u2 )`

Leaves the path of the file in the folder addr1 u1 that keeps the readings of the day, in UTC, that the Unix time n falls on.
The string is short-lived, and lasts until this task runs another word that may make a short-lived string, or ends.

```forth
S" 2026-12-14T09:30:00Z" S>TIME? DROP  S" readings" READINGS-PATH TYPE  \ readings/2026-12-14.csv.gz
```

A day's file is named for its date, so a folder of them lists in order, and a program can find a day's readings without reading any others.

See also: `APPEND-READINGS`, `EACH-READING`

## `WRITE-READING ( n1 n2 addr u fileid -- ior )`

Writes a reading to the open file fileid as a row of CSV: the time n1, the station's name addr u, and the humidity n2 in percent.
The ior is WRITE-LINE's, 0 if it worked.

```forth
VARIABLE BATCH
BATCH $>FILE VALUE ROWS
S" 2026-12-14T09:30:00Z" S>TIME? DROP  52 S" garden" ROWS WRITE-READING THROW
ROWS CLOSE-FILE THROW  BATCH $@ TYPE  \ 2026-12-14T09:30:00Z,garden,52
BATCH $FREE
```

A program collects the rows of several readings this way, in a string, and APPEND-READINGS adds them to the day's file in one go.
It throws exception -24 for a name that STATION-NAME? refuses, or for a humidity that isn't from 0 to 100, and EACH-READING refuses them too.

See also: `APPEND-READINGS`, `EACH-READING`

## `APPEND-READINGS ( addr1 u1 addr2 u2 -- )`

Adds the rows of CSV in addr1 u1, as WRITE-READING writes them, to the file of readings named by addr2 u2, compressed with gzip, and starts the file with a header row if it's new.
Each call adds a gzip member of its own after the ones already in the file, which gunzip, zcat and EACH-READING read as one stream.

```forth
S\" 2026-12-14T09:30:00Z,garden,52\n" S" today.csv.gz" APPEND-READINGS
S\" 2026-12-14T09:31:00Z,garden,54\n" S" today.csv.gz" APPEND-READINGS
S" zcat today.csv.gz" SYSTEM
\ time,station,humidity
\ 2026-12-14T09:30:00Z,garden,52
\ 2026-12-14T09:31:00Z,garden,54
```

It writes a new file beside the old one and renames it over the old one, as REPLACE-FILE-EXECUTE does, so a program reading the day's readings at the same time finds them all as they were before or all as they are after, never a member cut short, and a station stopped partway leaves the file as it was.
Copying the old file's bytes takes time that grows through the day, so a station gathers its readings and appends them every few minutes rather than one at a time.
It does nothing when addr1 u1 is empty.
It throws the exceptions of REPLACE-FILE-EXECUTE when it can't write the file.

See also: `WRITE-READING`, `EACH-READING`, `READINGS-PATH`

## `EACH-READING ( addr u xt -- )`

Reads the file of readings named by addr u, and runs the word with the execution token xt on each reading in it, oldest first.
The word gets the time n1 as Unix time, the humidity n2 in percent, and the station's name, so it takes ( n1 n2 addr u -- ).
The name is EACH-READING's, and lasts until the word finishes.

```forth
S\" 2026-12-14T09:30:00Z,garden,52\n" S" today.csv.gz" APPEND-READINGS
: .READING ( n1 n2 addr u -- )  TYPE SPACE . ." % at " S" %R" TIME>S TYPE ;
S" today.csv.gz" ' .READING EACH-READING  \ garden 52 % at 09:30
```

The word can use what's under the time on the stack, as EACH-LINE's can, so this counts the readings:

```forth
: COUNTED ( u1 n1 n2 addr u -- u2 )  2DROP 2DROP 1+ ;
0 S" today.csv.gz" ' COUNTED EACH-READING .  \ 1
```

It reads the file a row at a time through OPEN-GUNZIP, so a day's readings never have to fit in memory at once.
It throws BAD-READING for a row that isn't a reading, with the row's number and the file's name in the message, -37 for a file that isn't gzip, and -39 for one that ends partway through, as OPEN-GUNZIP explains.
When the file isn't there, it throws the ior of OPEN-FILE, with a message that names the file.

See also: `APPEND-READINGS`, `READINGS-PATH`, `BAD-READING`

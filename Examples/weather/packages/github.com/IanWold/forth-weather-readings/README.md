# readings

A weather station's readings, kept a day to a file as gzipped CSV, as a package for [Ian's Forth](https://ian.wold.guru/Forth/).

It's split out of Ian's Forth's [weather station](https://github.com/IanWold/Forth/tree/main/Examples/weather), which writes the files, and its [readings service](https://github.com/IanWold/Forth/tree/main/Examples/service), which answers questions about them, so the two agree on the format by using the same words. Its source is kept in Ian's Forth's repository, in `Examples/readings`, and published from there to this repository.

## What it does

Each day's readings go in a file of their own, named for the date in UTC, such as `readings/2026-12-14.csv.gz`. The file is CSV compressed with gzip, with a header row and then a row for each reading: the time, the station's name, and the humidity in percent.

```text
time,station,humidity
2026-12-14T09:30:00Z,garden,52
2026-12-14T09:30:00Z,shed,47
2026-12-14T09:31:00Z,garden,54
```

`gunzip`, `zcat` and any spreadsheet that reads CSV can read the files as they are. A station adds its readings to the day's file every few minutes, each time as a gzip member of its own after the ones already there, and it writes the new file beside the old one and renames it over the old one. So a program reading the file at the same time finds the readings as they were before or as they are after, never a member cut short, and a station stopped partway leaves the file as it was.

## Using it

Add it to your program's `project.fth`, with the version you want:

```forth
DEPENDS readings https://github.com/IanWold/forth-weather-readings v0.1.0
```

Then `ians-forth --get` fetches it into your project's `packages` folder, and `REQUIRE readings` loads it. `WRITE-READING` writes a reading as a row, a program collects the rows of a few minutes in a string, and `APPEND-READINGS` adds them to the day's file that `READINGS-PATH` names, in a folder that's already there:

```forth
REQUIRE readings
S" readings" MAKE-DIR THROW
VARIABLE BATCH
: NOTE ( n -- )  NOW SWAP S" garden" BATCH $>FILE  DUP >R WRITE-READING THROW  R> CLOSE-FILE THROW ;
52 NOTE  54 NOTE
BATCH $@  NOW S" readings" READINGS-PATH  APPEND-READINGS
```

`EACH-READING` reads a day's file back, a row at a time, and runs a word on each reading, which gets the time, the humidity and the station's name:

```forth
: .READING ( n1 n2 addr u -- )  TYPE SPACE . ." % at " S" %R" TIME>S TYPE CR ;
NOW S" readings" READINGS-PATH ' .READING EACH-READING
```

It throws `BAD-READING`, with the row's number and the file's name in its message, for a row that isn't a reading, and `STATION-NAME?` says whether a name is one that `WRITE-READING` takes: from 1 to 32 lowercase letters, digits and hyphens, starting with a letter or a digit. Once it's loaded, `HELP EACH-READING` explains a word, and [REFERENCE.md](REFERENCE.md) has them all. The [Packages guide](https://ian.wold.guru/Forth/packages.html) says more about getting packages and choosing their versions.

## Developing it

You'll need [Ian's Forth](https://ian.wold.guru/Forth/install.html) 0.12.0 or later. From this folder, these run the tests, check the tests and the files they load without running anything, and check that the files are laid out by Ian's Forth's conventions:

```sh
ians-forth --test tests/*.fth
ians-forth --check tests/*.fth
ians-forth --format --check
```

The workflow in `.github/workflows/test.yml` runs them on Linux, macOS and Windows with the latest release of Ian's Forth, on every push to main and every pull request, and once a week.

Change the package in Ian's Forth's repository, where the weather station and the readings service test it along with themselves, and publish it here with a new tag. `ians-forth --words readings --markdown > REFERENCE.md` writes the reference again whenever the help changes.

## License

`readings` is released under the MIT license, which is in `LICENSE`.

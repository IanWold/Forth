Ian's Forth reads and writes gzip, tar and zip files with words of its own, so your program needs no other tools to unpack a download or pack up a folder. Each format works on a whole string in memory or on a file id as it goes, so a compressed log or an archive can be bigger than memory.

## Gzip and deflate

`GZIP` compresses bytes in the format that the `gzip` command uses, and `GUNZIP` unpacks them, checking their CRC32 on the way. Both leave a short-lived string, as `FORMAT` does, so write it out or copy it with `SAVE-MEM` before your task runs another word that might make one. Write the bytes to a file opened with `BIN`, so that they go into it as they are:

```forth
VARIABLE LOG
: STATUS ( n -- code )  37 MOD 0= IF 500 ELSE 200 THEN ;
: LOG-LINE ( n -- )  DUP STATUS S" GET /page/%d %d" FORMAT LOG $+!  S\" \n" LOG $+! ;
: MAKE-LOG ( -- )  1000 0 DO  I LOG-LINE  LOOP ;
MAKE-LOG  LOG $@ NIP .  \ 17890
S" access.log.gz" W/O BIN CREATE-FILE THROW VALUE PACKED
LOG $@ GZIP  DUP .  PACKED WRITE-FILE THROW  \ 2249
PACKED CLOSE-FILE THROW
S" gzip -dc access.log.gz | tail -n 1" SYSTEM  \ GET /page/999 500
```

`OPEN-GZIP` compresses as it writes, so you can write a big log or report compressed without holding all of it in memory, and the bytes come out the same as the ones `GZIP` leaves for all of it. It leaves an ior, as `OPEN-FILE` does, and the file that it writes to stays open, so close that after the new file id, or let `OPEN-GZIP-EXECUTE` close the new file id when a word ends, which finishes the gzip data:

```forth
: WRITE-LOG ( fileid -- )  1000 0 DO  I DUP STATUS S" GET /page/%d %d" FORMAT  2 PICK WRITE-LINE THROW  LOOP  DROP ;
: PACK-LOG ( fileid -- )  ['] WRITE-LOG OPEN-GZIP-EXECUTE ;
S" streamed.log.gz" W/O BIN ' PACK-LOG CREATE-FILE-EXECUTE
S" cmp -s access.log.gz streamed.log.gz && echo same" SYSTEM  \ same
```

Until it's closed, the gzip data is cut off. One that's still open when the program ends, at `BYE` or the end of its file, is closed then, before the file under it, since Ian's Forth closes the files a program left open newest first, so `CLOSE-FILE` is for finishing it sooner. `FLUSH-FILE` writes out what it has so far, so that `zcat`, or `OPEN-GUNZIP` in another program, can read every line written up to then, as `tail -f` would. Each flush costs a few bytes and some of the compression, so flush when a reader needs the lines, rather than after each one.

`DEFLATE` and `INFLATE` do the same for deflate data without gzip's header, which is how zip files and PNG pictures keep it. `INFLATE` also reads the zlib format, which Python's `zlib.compress` writes:

```forth
LOG $@ DEFLATE INFLATE NIP .  \ 17890
```

## Reading a gzipped log a line at a time

A log that's been rotated is often gzipped, and `OPEN-GUNZIP` unpacks it as it's read, so `EACH-LINE` goes through it a line at a time without unpacking all of it into memory first. `OPEN-GUNZIP` leaves an ior, as `OPEN-FILE` does. The file that it reads from stays open, as it does for Go's `gzip.NewReader`, so close it after the file that `OPEN-GUNZIP` leaves, or let `OPEN-GUNZIP-EXECUTE` and `OPEN-FILE-EXECUTE` close both. This counts the failed requests in the log that [Gzip and deflate](#gzip-and-deflate) made:

```forth
VARIABLE FAILURES
: FAILED ( addr u -- )  S"  500" STRING-SUFFIX? IF 1 FAILURES +! THEN ;
: COUNT-FAILURES ( fileid -- )  ['] FAILED EACH-LINE ;
: UNPACKED ( fileid -- )  ['] COUNT-FAILURES OPEN-GUNZIP-EXECUTE ;
S" access.log.gz" R/O ' UNPACKED OPEN-FILE-EXECUTE
FAILURES @ .  \ 28
```

`OPEN-GUNZIP` gives the bytes it unpacks, each one a character from 0 to 255, which is all that a log of ASCII needs. A log with names in it is usually UTF-8, though, where é is two bytes, and each of them comes out as a character of its own:

```forth
S\" Zoë signed in\nJosé signed out\n" S" visits.log" SPIT-FILE
S" gzip -f visits.log" SYSTEM
: .LINE ( addr u -- )  TYPE CR ;
: .LINES ( fileid -- )  ['] .LINE EACH-LINE ;
: .BYTES ( fileid -- )  ['] .LINES OPEN-GUNZIP-EXECUTE ;
S" visits.log.gz" R/O ' .BYTES OPEN-FILE-EXECUTE  \ ZoÃ« signed in
\ JosÃ© signed out
```

`OPEN-TEXT` puts a layer over the unpacked bytes that reads them as UTF-8 text, as [Text and bytes](Streams.md#text-and-bytes) explains, so it goes between `OPEN-GUNZIP` and `EACH-LINE`, and `OPEN-TEXT-EXECUTE` closes it when its word ends:

```forth
: AS-TEXT ( fileid -- )  UTF8 ['] .LINES OPEN-TEXT-EXECUTE ;
: .VISITS ( fileid -- )  ['] AS-TEXT OPEN-GUNZIP-EXECUTE ;
S" visits.log.gz" R/O ' .VISITS OPEN-FILE-EXECUTE  \ Zoë signed in
\ José signed out
```

A gzipped log that was cut short, such as one copied while it was still being written, throws once the reading reaches the cut, and says where the data ends, rather than quietly ending early. The words it went through are in the message, from the outside in:

```forth
S" head -c 30 visits.log.gz > cut.log.gz" SYSTEM
S" cut.log.gz" R/O ' .VISITS OPEN-FILE-EXECUTE
\ OPEN-FILE-EXECUTE: .VISITS: OPEN-GUNZIP-EXECUTE: AS-TEXT: OPEN-TEXT-EXECUTE: .LINES: EACH-LINE: Unable to read line 1: Requires the rest of the compressed data, but it ends at byte 30.
```

A file that isn't gzip data at all throws as soon as it's read, with a message that says so:

```forth
S\" Zoë signed in\n" S" plain.log" SPIT-FILE
S" plain.log" R/O ' .VISITS OPEN-FILE-EXECUTE
\ OPEN-FILE-EXECUTE: .VISITS: OPEN-GUNZIP-EXECUTE: AS-TEXT: OPEN-TEXT-EXECUTE: .LINES: EACH-LINE: Unable to read line 1: Requires gzip data, which starts with the bytes 31 and 139, at byte 0.
```

[Analyzing Logs](LogReader.md) builds a whole program on these words, which reads today's log and the rotated ones beside it, some gzipped and some not, as one stream, and counts the lines it can't make sense of rather than stopping at them.

## Tar and zip files

`EACH-TAR-FILE` runs a word on the name of each file in a tar file, and `UNTAR-FILE` leaves what's in one of them. A tar file compressed with gzip, such as a `.tar.gz`, works too:

```forth
S" site/css" MAKE-DIR THROW
S" <h1>Hello</h1>" S" site/index.html" SPIT-FILE
S" h1 { color: teal }" S" site/css/style.css" SPIT-FILE
S" tar" S" czf" S" site.tar.gz" S" site/index.html" S" site/css/style.css" 5 RUN  DROP FREE THROW
: .NAME ( addr u -- )  TYPE CR ;
S" site.tar.gz" ' .NAME EACH-TAR-FILE  \ site/index.html
\ site/css/style.css
S" site/index.html" S" site.tar.gz" UNTAR-FILE  2DUP TYPE  DROP FREE THROW  \ <h1>Hello</h1>
```

`TAR-SYSTEM` reads an open tar file as a [file system](FileSystems.md), so `FILE-SYSTEM-EXECUTE` runs a word that reads files by name on what's inside it, without unpacking it to the disk. The tar file has to stay open while the file system is in use:

```forth
S" site.tar.gz" R/O BIN OPEN-FILE THROW VALUE SITE-TAR
SITE-TAR TAR-SYSTEM VALUE SITE
: .STYLES ( -- )  S" **/*.css" ['] .NAME GLOB ;
SITE ' .STYLES FILE-SYSTEM-EXECUTE  \ site/css/style.css
: .PAGE ( -- )  S" site/index.html" SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
SITE ' .PAGE FILE-SYSTEM-EXECUTE  \ <h1>Hello</h1>
SITE FREE THROW  SITE-TAR CLOSE-FILE THROW
```

`ZIP-SYSTEM` does the same for a zip file, and `TAR-SYSTEM-EXECUTE` and `ZIP-SYSTEM-EXECUTE` run a word with the file system on top of the stack and give it back when the word ends, even if it throws, so there's no `FREE` to forget. A file opened in either is read from the archive as the program reads it, so it can be bigger than memory, and two can be open at once. Reaching a file in a `.tar.gz` means unpacking the tar file from its start, though, so for every file in turn, `EACH-TAR-ENTRY` is quicker. It reads the tar file once, from start to end, and runs a word on each file with its name and a file id that reads what's in it:

```forth
: .SIZE ( addr u fileid -- )  SLURP-FID  DUP .  DROP FREE THROW  TYPE CR ;
S" site.tar.gz" R/O BIN OPEN-FILE THROW VALUE SITE-ENTRIES
SITE-ENTRIES ' .SIZE EACH-TAR-ENTRY  \ 14 site/index.html
\ 18 site/css/style.css
SITE-ENTRIES CLOSE-FILE THROW
```

`EACH-TAR-ENTRY` closes the file id when the word returns, and skips whatever the word didn't read. It never goes back, so the tar file can come from a pipe, a socket or `STDIN >BYTES`, as [Streams](Streams.md#text-and-bytes) shows.

Here it reads a tar file that's piped in, compressed with gzip, which `TAR-SYSTEM` couldn't, since it needs a file it can seek in. It takes `STDIN >BYTES` rather than `STDIN`, so it reads the bytes that are piped in, though `OPEN-GUNZIP` takes either. Save this as `sizes.fth`:

```forth sizes.fth
: .SIZE ( addr u fileid -- )  SLURP-FID  DUP 6 .R SPACE  DROP FREE THROW  TYPE CR ;
STDIN >BYTES ' .SIZE EACH-TAR-ENTRY
```

```console
$ mkdir -p readings && printf 'temp,12\n' > readings/monday.csv && printf 'temp,14\ntemp,9\n' > readings/tuesday.csv
$ tar czf - readings/monday.csv readings/tuesday.csv | ians-forth sizes.fth
     8 readings/monday.csv
    15 readings/tuesday.csv
```

`EACH-ZIP-FILE` and `UNZIP-FILE` work the same way for zip files. A spreadsheet saved as `.xlsx` is a zip file of XML, and the text in its cells is in the file `xl/sharedStrings.xml`, so this word runs a word on each piece of text in a spreadsheet:

```forth
ALSO XML
: EACH-STRING ( xt sheet -- )
    {: xt sheet :}
    S" si" sheet XML-COUNT 0 ?DO
        I S" si[%d].t" FORMAT sheet XML$@ xt EXECUTE
    LOOP ;
: SHEET-STRINGS ( addr u xt -- )
    >R  S" xl/sharedStrings.xml" 2SWAP UNZIP-FILE  OVER >R  UTF8>  R> FREE THROW
    R> -ROT ['] EACH-STRING S>XML-EXECUTE ;
PREVIOUS
```

`S>XML-EXECUTE` reads the XML, runs `EACH-STRING` with the document on top of the stack, and gives the document back when `EACH-STRING` ends, even if the word that it runs on each string throws. A spreadsheet has more files than `xl/sharedStrings.xml`, but that one is enough for `SHEET-STRINGS`, so [Writing an archive](#writing-an-archive) makes one to try it on.

## Writing an archive

`CREATE-ZIP-SYSTEM` goes the other way. It leaves a file system that puts the files made in it into a new zip file, so a word that `FILE-SYSTEM-EXECUTE` runs writes the archive's files with `SPIT-FILE`, `CREATE-FILE` and `WRITE-LINE`, or `COPY-FID` and `HTTP-SAVE`, just as it would write them on the disk. The zip file goes to an open file id as it's written, and `FREE` finishes it with the list of files that ends a zip file. Under `REPLACE-FILE-EXECUTE`, other programs read the old archive until the new one is whole:

```forth
: WRITE-STATIONS ( -- )
    S\" station,celsius\nws-07,21.5\n" S" stations/ws-07.csv" SPIT-FILE
    S\" station,celsius\nws-12,-3.0\n" S" stations/ws-12.csv" SPIT-FILE ;
: WRITE-ARCHIVE ( fileid -- )  CREATE-ZIP-SYSTEM  DUP ['] WRITE-STATIONS FILE-SYSTEM-EXECUTE  FREE THROW ;
S" stations.zip" W/O BIN ' WRITE-ARCHIVE REPLACE-FILE-EXECUTE
S" stations.zip" ' .NAME EACH-ZIP-FILE  \ stations/ws-07.csv
\ stations/ws-12.csv
```

An archive is written one file at a time, so `CREATE-FILE` gives -63 until the file before it is closed, and nothing in it can be read back until `FREE` has finished it. Folders come from the `/` in the names, as they do in zip files, so `stations/` needs no `MAKE-DIR`. Each file has the time from the task's clock when it was made, so under `FAKE-CLOCK-EXECUTE` the same files make the same archive byte for byte, and a build that checks its archives in only changes them when what's in them changes.

A zip file made this way can be a spreadsheet for `SHEET-STRINGS`, from [Tar and zip files](#tar-and-zip-files), with only the file of text in it:

```forth
: WRITE-SHEET ( -- )  S" <sst><si><t>Rent</t></si><si><t>Bus fares</t></si></sst>" S" xl/sharedStrings.xml" SPIT-FILE ;
: WRITE-BUDGET ( fileid -- )  CREATE-ZIP-SYSTEM  DUP ['] WRITE-SHEET FILE-SYSTEM-EXECUTE  FREE THROW ;
S" budget.xlsx" W/O BIN ' WRITE-BUDGET CREATE-FILE-EXECUTE
S" budget.xlsx" ' .NAME SHEET-STRINGS  \ Rent
\ Bus fares
```

`CREATE-TAR-SYSTEM` does the same for a tar file, and `OPEN-GZIP` under it makes a `.tar.gz`. A tar file has each file's size ahead of what's in it, so the file system holds each file in memory, or in a temporary file once it passes 16 MiB, until `CLOSE-FILE`. `RESIZE-FILE` on a new file gives its size first, and then a big file goes straight through instead:

```forth
: WRITE-TAR ( fileid -- )  CREATE-TAR-SYSTEM  DUP ['] WRITE-STATIONS FILE-SYSTEM-EXECUTE  FREE THROW ;
: WRITE-PACKED ( fileid -- )  ['] WRITE-TAR OPEN-GZIP-EXECUTE ;
S" stations.tar.gz" W/O BIN ' WRITE-PACKED REPLACE-FILE-EXECUTE
: .SIZES ( fileid -- )  ['] .SIZE EACH-TAR-ENTRY ;
S" stations.tar.gz" R/O BIN ' .SIZES OPEN-FILE-EXECUTE  \ 27 stations/ws-07.csv
\ 27 stations/ws-12.csv
```

## Archives that someone else made

Archives keep each file's name as it was written, and the person who made one can write any name, such as `../../.profile`. `EACH-ZIP-FILE` and `EACH-TAR-FILE` give you those names as they are, so check one before you write a file by it on the disk. `ZIP-SYSTEM`, `TAR-SYSTEM` and `EACH-TAR-ENTRY` leave out names that start with `/` or have `..` in them, so a word that reads through them can't reach outside the archive. `EACH-TAR-FILE` and `EACH-TAR-ENTRY` read a tar file as they go, so they run your word on the files before any damage further on, and if your program should only act on a whole, sound archive, run one once to check, then again to act. `CREATE-ZIP-SYSTEM` and `CREATE-TAR-SYSTEM` won't write those names, or ones with a `\`, which programs on Windows take for a folder, or a drive letter such as `C:`, and they make no links, so an archive made with them unpacks the same everywhere.

The words that unpack data throw an exception rather than fill memory when the result would be more than a string can hold, so a small file that unpacks to something huge does no harm.

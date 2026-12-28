Most programs keep something in a file, whether it's the settings they start with, a report they write, or a list they add to from one run to the next. This guide shows you how to read and write files by name: whole or a line at a time, copied, replaced so that whatever reads one finds it whole, or made for a while and deleted afterwards. [Files and Streams](FilesAndStreams.md) says how the file ids it uses work, and who closes them.

## Reading and writing a file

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
SHOPPING ' ITEM EACH-LINE  \ - milk
\ - eggs
SHOPPING CLOSE-FILE THROW
```

The word comes last, so inside a definition a quotation can take its place:

```forth
: SHOUT ( n -- )  [: ." - " TYPE ." !" CR ;] EACH-LINE ;
S" shopping.txt" R/O OPEN-FILE THROW TO SHOPPING
SHOPPING SHOUT  \ - milk!
\ - eggs!
SHOPPING CLOSE-FILE THROW
```

A line can be as long as a string can, which is more than you want to keep for a file that came from somewhere else, such as a log or an upload. `EACH-LINE-UP-TO` keeps at most so many characters of each line, and gives its word a flag that's true for a line that was longer, whose rest it reads and leaves out:

```forth
: SHORT-ITEM ( addr u flag -- )  >R  ." - " TYPE  R> IF ." ..." THEN CR ;
S" shopping.txt" R/O OPEN-FILE THROW TO SHOPPING
SHOPPING 3 ' SHORT-ITEM EACH-LINE-UP-TO  \ - mil...
\ - egg...
SHOPPING CLOSE-FILE THROW
```

If reading a line fails, as it can for a file that isn't UTF-8 under `UTF8 STRICT`, both words say which line it was, as [Text and bytes](Streams.md#text-and-bytes) shows.

`OPEN-FILE-EXECUTE` opens a file, runs a word with the file id on top of the stack, and closes the file when the word ends, even if it throws an exception, so a word can't leave it open:

```forth
S" shopping.txt" R/O ' SHOUT OPEN-FILE-EXECUTE  \ - milk!
\ - eggs!
```

[Memory and Resources](Memory.md) has more words like it, for memory, tables and the other things that a program gives back.

The standard file words, such as `OPEN-FILE`, `READ-LINE`, and `WRITE-LINE`, work too. Files are UTF-8 text, unless they're opened with `BIN`, which reads and writes one byte at a time, and [Streams](Streams.md) shows how sockets, serial ports and other programs carry bytes.

A file that isn't there stops `SLURP-FILE` with exception -38, and the message names the file. `OPEN-FILE` leaves an ior instead, -69, which `THROW` reports in the same words, so when your program can do without the file, check the ior, or ask `FILE-EXISTS?` first:

```forth
S" groceries.txt" SLURP-FILE  \ SLURP-FILE: File not found: groceries.txt
S" groceries.txt" R/O OPEN-FILE NIP .  \ -69
S" groceries.txt" FILE-EXISTS? .  \ 0
```

A file that's there but can't be read or written, such as one that only another user may read, or one in a folder that doesn't exist, gives -37, with the system's reason after the file's name, such as "SLURP-FILE: Unable to read /etc/shadow: Access to the path '/etc/shadow' is denied."

## Copying, and files in memory

`COPY-FILE` copies a file, and `COPY-FID` copies the rest of an open file into another, which could be `STDOUT`, a socket or a pipe:

```forth
S" shopping.txt" S" shopping-copy.txt" COPY-FILE THROW
S" shopping-copy.txt" R/O OPEN-FILE THROW TO SHOPPING
SHOPPING STDOUT COPY-FID THROW  \ milk
\ eggs
SHOPPING CLOSE-FILE THROW
```

`S>FILE` turns a string into a file that the file words read, so `EACH-LINE` works through text that's already in memory, such as what `SH-GET` leaves. `$>FILE` turns a variable into a file that adds whatever's written to it to the string in the variable:

```forth
VARIABLE GROCERIES
GROCERIES $>FILE VALUE GROCERY-FILE
S" bread" GROCERY-FILE WRITE-LINE THROW
S" jam" GROCERY-FILE WRITE-LINE THROW
GROCERY-FILE CLOSE-FILE THROW
GROCERIES $@ S>FILE TO SHOPPING
SHOPPING ' ITEM EACH-LINE  \ - bread
\ - jam
SHOPPING CLOSE-FILE THROW
GROCERIES $FREE
```

`S>FILE-EXECUTE` and `$>FILE-EXECUTE` make the same file ids for a word, and close them when the word ends, whether it returns or throws, as `OPEN-FILE-EXECUTE` does for a file on the disk. Closing a `$>FILE` file id leaves the string in the variable, so it's still yours to give back with `$FREE`.

## When a file changed, and who may run it

`FILE-MODIFIED` leaves when a file was last changed, as Unix time that the [date words](Time.md) read. `FILE-MODE` and `SET-FILE-MODE` read and change who may read, write and run a file, written in octal as `chmod` writes it, so a program can make a script that it writes runnable:

```forth
S\" #!/bin/sh\necho Hi\n" S" hi.sh" SPIT-FILE
8 BASE !  755 S" hi.sh" SET-FILE-MODE THROW  DECIMAL
S" ./hi.sh" 1 RUN  2DUP TYPE  DROP FREE THROW  \ Hi
```

## Replacing a file safely

`SPIT-FILE` writes over a file as it goes, so a program stopped partway leaves only part of the new text in it, and another program that reads the file at the wrong moment, such as one reading its settings, finds it half-written. `REPLACE-FILE-EXECUTE` writes a new file beside the old one instead and runs a word with its file id, and when the word returns, it renames the new file over the old one, so whatever reads it finds the old file or the new one, whole. If the word throws, it deletes the new file and leaves the old one as it was:

```forth
: SAVE-UNITS ( fileid -- )  S" units=metric" ROT WRITE-LINE THROW ;
S" settings.txt" W/O ' SAVE-UNITS REPLACE-FILE-EXECUTE
S" settings.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ units=metric
```

The rename is one step on Linux and macOS, while Windows doesn't promise that, and refuses while another program has either file open. A power cut can still lose what the system hasn't written to the disk yet, so `SYNC-FILE` waits until the disk has it, and calling it before the word returns means even a power cut leaves the old file or the new one:

```forth
: SAVE-UNITS-SAFELY ( fileid -- )  DUP SAVE-UNITS  SYNC-FILE THROW ;
S" settings.txt" W/O ' SAVE-UNITS-SAFELY REPLACE-FILE-EXECUTE
```

`REPLACE-FILE` renames one file over another in the same way, where `RENAME-FILE` refuses when there's already a file with the new name.

## Temporary files and folders

`TEMP-FILE` makes a new, empty file that only you can read, and leaves its name, for a file you only need for a while. `TEMP-FILE-EXECUTE` makes one, runs a word with its name, and deletes the file when the word ends, even if it throws:

```forth
: DRAFT ( addr u -- )  2DUP S" Halfway there" 2SWAP SPIT-FILE  SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
' DRAFT TEMP-FILE-EXECUTE  \ Halfway there
```

`DELETE-TREE` deletes a folder with everything in it, so use it with care. `TEMP-DIR` makes a new, empty folder that only you can read, which suits files that a program makes while it works and deletes afterwards. Its name is short-lived, as the other names that Ian's Forth reads from outside are, so copy it with `SAVE-MEM` to use it more than once:

```forth
TEMP-DIR SAVE-MEM 2CONSTANT WORKSPACE
S" Working" WORKSPACE S" scratch.txt" PATH-JOIN SPIT-FILE
WORKSPACE DELETE-TREE THROW  WORKSPACE DROP FREE THROW
```

`TEMP-DIR-EXECUTE` makes one for a word, runs the word with its name, and deletes the folder with everything in it when the word ends, even if it throws, so nothing needs copying or deleting by hand:

```forth
: SCRATCH-WORK ( addr u -- )  S" scratch.txt" PATH-JOIN  S" Working" 2SWAP SPIT-FILE ;
' SCRATCH-WORK TEMP-DIR-EXECUTE
```

When a file has to last longer than the word that made it, `DELETE-LATER` registers it to be deleted as the scope around it ends, as `FREE-LATER` does for memory, so it can be handed over or given to a task in the same ways, as [Memory and Resources](Memory.md) shows. Nothing can delete a file when a program is killed with SIGKILL, so the names that `TEMP-FILE` and `TEMP-DIR` make start with `ians-forth-`, which makes what's left behind easy to find.

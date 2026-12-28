When you test a word that reads files, you'd rather not make real files on the disk for it and clean them up after, and when the files are in a zip, you'd rather not unpack them first. The words that read files by name, from `OPEN-FILE` and `SLURP-FILE` to `GLOB` and `INCLUDED`, read them from the disk, but `FILE-SYSTEM-EXECUTE` runs a word with another file system in its place, so the same word reads files in memory, in a zip or tar file, or somewhere a program decides for itself.

The examples here use the files from [Files](Files.md) and [Paths and Folders](Folders.md), a shopping list and two notes, and the words that print them:

```forth
S\" milk\neggs\n" S" shopping.txt" SPIT-FILE
: ITEM ( addr u -- )  ." - " TYPE CR ;
S" notes/2026" MAKE-DIR THROW
S" Hello" S" notes/2026/first.txt" SPIT-FILE
S" Again" S" notes/2026/second.txt" SPIT-FILE
: .NAME ( addr u -- )  TYPE SPACE ;
```

## A file system in memory

`MEMORY-SYSTEM` makes a file system that keeps its files in memory. A test can put in it the files that a word reads, and run the word there, without touching the disk:

```forth
: LIST-SHOPPING ( -- )  S" shopping.txt" R/O OPEN-FILE THROW  DUP ['] ITEM EACH-LINE  CLOSE-FILE THROW ;
MEMORY-SYSTEM VALUE TEST-FILES
: SETUP ( -- )  S\" apples\npears\n" S" shopping.txt" SPIT-FILE ;
TEST-FILES ' SETUP FILE-SYSTEM-EXECUTE
TEST-FILES ' LIST-SHOPPING FILE-SYSTEM-EXECUTE  \ - apples
\ - pears
LIST-SHOPPING  \ - milk
\ - eggs
```

`SPIT-FILE`, `MAKE-DIR`, `DELETE-FILE` and the other words that change files change a memory file system's files as they would the disk's, so the test can look at what the word wrote too. `FILE-MODIFIED` and `FILE-MODE` work on them as well, with times from the clock of the task that wrote each file, so a test under `FAKE-CLOCK-EXECUTE` sees the fake time. Its files last until `FREE` gives it back, and after that the words that would read it throw -269 or give an ior, rather than read files that are gone. A file that the test didn't put there is missing, with the message it would have on the disk:

```forth
MEMORY-SYSTEM VALUE NO-FILES
NO-FILES ' LIST-SHOPPING FILE-SYSTEM-EXECUTE  \ FILE-SYSTEM-EXECUTE: LIST-SHOPPING: File not found: shopping.txt
NO-FILES FREE THROW
NO-FILES ' LIST-SHOPPING FILE-SYSTEM-EXECUTE  \ FILE-SYSTEM-EXECUTE: Requires a value of FILE-SYSTEM.
```

`MEMORY-SYSTEM-EXECUTE` makes one for a word, and gives it back when the word ends, so each test can have one of its own, as [Testing with files](Testing.md#testing-with-files) shows.

Afterwards, the words go back to the file system they used before, even if the word throws an exception. A task that the word starts uses the same file system, as a task started under `FAKE-CLOCK-EXECUTE` uses the fake clock, so a test can run a server on a memory file system, while tasks that were already running keep theirs. `DISK` leaves the disk, so a word can still reach it with another `FILE-SYSTEM-EXECUTE`. `ZIP-SYSTEM` and `TAR-SYSTEM` read an open zip or tar file as a file system, and `CREATE-ZIP-SYSTEM` and `CREATE-TAR-SYSTEM` write one, as [Compressed files and archives](Archives.md) shows.

## A file system of your own

A file system is a value of the [interface](Interfaces.md) `FILE-SYSTEM`, whose selectors are `FS-OPEN`, `FS-DIR` and `FS-STATUS`, so you can make one of your own. This one shows only the `notes` folder, with paths inside it, by passing each path on to the disk with `notes/` in front of it:

```forth
: IN-NOTES ( addr u -- addr2 u2 )  S" notes/%s" FORMAT ;
BEGIN-IMPLEMENTATION NOTES-ONLY
    FILE-SYSTEM IMPLEMENTATION
    : FS-OPEN ( addr u fam fs -- fileid ior )  DROP >R IN-NOTES R> DISK FS-OPEN ;
    : FS-DIR ( addr u fs xt -- ior )  NIP >R IN-NOTES DISK R> FS-DIR ;
    : FS-STATUS ( addr u fs -- flag ior )  DROP IN-NOTES DISK FS-STATUS ;
END-IMPLEMENTATION
0 NOTES-ONLY VALUE NOTES-VIEW
: .TEXT ( -- )  S" **/*.txt" ['] .NAME GLOB ;
NOTES-VIEW ' .TEXT FILE-SYSTEM-EXECUTE  \ 2026/first.txt 2026/second.txt
```

Each method gets a path with `/` between folders and `.` for the top folder, and never one that starts with `/` or has `..` in it, so a word can't use it to reach a file outside `notes`. A file system made in Forth only reads, so the words that change files leave their ior or throw, and a word given `NOTES-VIEW` can't change the notes either:

```forth
: TIDY ( -- ior )  S" 2026/first.txt" DELETE-FILE ;
NOTES-VIEW ' TIDY FILE-SYSTEM-EXECUTE .  \ -64
```

`FS-OPEN` opens a file in one file system without making it the one that the other words use, as the methods above do with `DISK`, and `FS-OPEN-EXECUTE` closes the file when its word ends, as `OPEN-FILE-EXECUTE` does.

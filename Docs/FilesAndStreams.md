A program reads and writes more than files: what's piped into it, the output of the commands it runs, sockets, serial ports, and text that's already in memory. Ian's Forth gives them all one shape, the file id, which is what `OPEN-FILE` leaves, so the words that read and write a file work on the rest too. `S>FILE` makes a file id that reads a string, and `EACH-LINE` goes through it as it would a file:

```forth
: ITEM ( addr u -- )  ." - " TYPE CR ;
S\" milk\neggs\n" S>FILE  DUP ' ITEM EACH-LINE  CLOSE-FILE THROW  \ - milk
\ - eggs
```

A file id is a value of a few [interfaces](Interfaces.md), whose selectors are the standard file words. One that you can read has `READ-FILE`, one that you can write has `WRITE-FILE`, and a file, which you can move about in, has `FILE-POSITION` and `REPOSITION-FILE` as well. So a word written for one kind of file id works on every kind that has what it uses, and a program can make a file id of its own.

Files are UTF-8 text unless you open them with `BIN`, while sockets, serial ports and programs' pipes carry bytes, one to a character, since only your program knows whether what they carry is text. ASCII reads the same either way, and for anything else, `OPEN-TEXT` puts a layer of UTF-8 over a stream. [Bytes](Bytes.md) says more about the difference.

Whoever opens a file id closes it, as with the rest of what [Memory and Resources](Memory.md) covers, and whatever is still open when a program ends is closed then. The words that end in `-EXECUTE`, such as `OPEN-FILE-EXECUTE`, open a file id for one word and close it when the word ends, even if it throws, so the word can't leave it open. A layer, such as the one `OPEN-TEXT` leaves, doesn't own the stream under it, so closing the layer leaves the stream open, and you close it afterwards.

A file name that doesn't start from the root is looked for in the current folder, and on the current file system, which is the disk unless a word runs under `FILE-SYSTEM-EXECUTE`. That's how a test runs a word on files in memory without touching the disk.

The four guides in this area each take one part of this. [Files](Files.md) reads and writes whole files and lines, copies them, replaces one safely, and makes temporary files and folders that delete themselves. [Paths and Folders](Folders.md) takes paths apart and puts them together, makes and walks folders, and finds the files that match a pattern. [File Systems](FileSystems.md) runs a word on files in memory, in an archive or in a file system of your own. [Streams](Streams.md) reads text and bytes from sockets, pipes and serial ports, puts layers over a stream, joins two tasks with a pipe, and makes file ids in Forth.

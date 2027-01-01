A stream is a file id that's read or written in order, such as a socket, a pipe, a serial port or standard input, rather than a file that you can move about in. This guide shows you how to read text and bytes from streams, even when they arrive in pieces, put layers over them that join, limit, count and hash what passes through, write to several at once, join two tasks with a pipe, and make a file id of your own in Forth. [Files and Streams](FilesAndStreams.md) says how file ids work, and who closes them.

## Text and bytes

Files, sockets, serial ports and programs all carry bytes, and it's up to your program to say when they're text. A file opened without `BIN` is text already, as [Files](Files.md) shows, but a socket, a serial port and a program's pipe give each byte as a character from 0 to 255, and take one byte for each character, so a binary protocol or a compressed download reads exactly what was sent. Text that only has ASCII characters is the same as its bytes, so a program that sends and reads ASCII lines, as most devices and many protocols do, reads them as lines either way:

```forth
S" printf" S" humidity 52\n" 2 R/O OPEN-PROGRAM THROW VALUE READING
PAD 80 READING READ-LINE THROW DROP  PAD SWAP TYPE  \ humidity 52
READING CLOSE-PIPE THROW DROP
```

`OPEN-TEXT` puts a layer of text over any file id. It decodes UTF-8 as it reads and encodes it as it writes, so é is two bytes in the stream and one character to the program. `UTF8` puts U+FFFD in place of bytes that aren't UTF-8, as a file opened without `BIN` does, and `OPEN-TEXT-EXECUTE` closes the layer when its word ends:

```forth
: FIRST-LINE ( fileid -- )  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE ;
: AS-TEXT ( fileid -- )  UTF8 ['] FIRST-LINE OPEN-TEXT-EXECUTE ;
S" printf" S" caf\303\251\n" 2 R/O ' AS-TEXT OPEN-PROGRAM-EXECUTE  \ café
```

Without the layer, `FIRST-LINE` would leave the five bytes of café, and `TYPE` would show the last two as Ã©. Writing without one sends each character as a byte, so é goes as the single byte 233, which isn't UTF-8, and ☕, which is above 255, throws exception -12 before anything is written, as it does for a file opened with `BIN`:

```forth
S" bytes.bin" W/O BIN CREATE-FILE THROW VALUE RAW
S" ☕" RAW WRITE-FILE THROW  \ WRITE-FILE: Requires bytes from 0 to 255, not 9749 at index 0, so use >utf8 first, or open-text, for text.
RAW CLOSE-FILE THROW
```

`UTF8 STRICT` checks the text instead of replacing it: `READ-FILE` leaves the text before the first bad byte, and the next read leaves 0 and -273, with the bad bytes still in the stream, and `EACH-LINE` throws -273 with the number of the line. Here the second line has é as the one byte e9, which isn't UTF-8:

```forth
: .LINE ( addr u -- )  TYPE CR ;
S" 7465610a636166e90a" HEX> S>FILE VALUE GARBLED
GARBLED UTF8 STRICT OPEN-TEXT THROW VALUE CHECKED
CHECKED ' .LINE EACH-LINE  \ tea
\ EACH-LINE: Unable to read line 2: Requires UTF-8 under utf8 strict, not a malformed character.
CHECKED CLOSE-FILE THROW  GARBLED CLOSE-FILE THROW
```

The layer reads from the stream's own buffer and never ahead of what it gives, so you can read a header as text and the rest from the stream itself as bytes, as an HTTP response or a file format with a text header needs. Closing the layer closes only the layer, so close the stream afterwards, or open both with `-EXECUTE` words, as above, or register both with `CLOSE-LATER` in a scope, which closes the newest first. `OPEN-GUNZIP` works the same way, and always gives bytes, so a compressed text file needs `OPEN-TEXT` over it too, as [Reading a gzipped log a line at a time](Archives.md#reading-a-gzipped-log-a-line-at-a-time) shows.

Standard input, output and error stay text, since that's what a pipeline passes along, and `>BYTES` leaves the bytes beneath them, or beneath any text file id, so a script can hash or unpack what's piped into it. Save this as `hash.fth`:

```forth hash.fth
STDIN >BYTES SLURP-FID  2DUP SHA256 >HEX TYPE CR  DROP FREE THROW
```

```console
$ printf 'hello' | ians-forth hash.fth
2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824
```

The file id that `>BYTES` leaves belongs to the one it was given, so close only that one, when you've finished with both.

## Reads that arrive in pieces

A read from a socket, a pipe or a serial port leaves what has arrived, which can be less than was asked for, and the next read leaves more. `READ-LINE`, `EACH-LINE` and `SLURP-FID` put the pieces together, and `READ-LINE` ends a line at a carriage return without waiting to see whether a line feed follows, so a device that ends its lines with a carriage return is answered at once. `READ-EXACTLY` waits for as many characters as it's asked for, which a protocol with a length in front of each message needs, and leaves -39 if the stream ends first. The iotest package's `OPEN-TRICKLE`, which [Testing with streams](Testing.md#testing-with-streams) uses, gives a string a few characters at a time, as a stream would. It shows both:

```forth
REQUIRE iotest
S" abcdef" S>FILE VALUE SENT
SENT 2 OPEN-TRICKLE THROW VALUE ARRIVING
PAD 6 ARRIVING READ-FILE THROW .  \ 2
PAD 4 ARRIVING READ-EXACTLY THROW .  \ 4
ARRIVING CLOSE-FILE THROW  SENT CLOSE-FILE THROW
```

A file, a string or a file in a file system has the rest of its data already, so `READ-FILE` on one leaves as much as it's asked for until the end, as the standard says.

## Layers

A stream can pass through other file ids on its way, each a layer over the one beneath it, as `OPEN-TEXT` is. The simplest is `OPEN-LIMIT`, which ends after so many characters and never asks the stream beneath it for more. A word that reads to the end reads only that part, and the rest is still there for the next read:

```forth
S\" north 12\nsouth 9\n" S>FILE VALUE READINGS
READINGS 9 OPEN-LIMIT THROW VALUE FIRST-READING
FIRST-READING SLURP-FID  2DUP TYPE  DROP FREE THROW  \ north 12
READINGS SLURP-FID  2DUP TYPE  DROP FREE THROW  \ south 9
FIRST-READING CLOSE-FILE THROW  READINGS CLOSE-FILE THROW
```

Layers stack, so one pass over a stream can do several things to it. `READ-BOTH` reads two readings as one stream, and counts and hashes them as it goes:

```forth
: LATER ( fileid -- fileid )  DUP CLOSE-LATER DROP ;
VARIABLE PASSED
' SHA256 OPEN-HASH VALUE HASHED
: .WORD ( addr u -- )  TYPE SPACE ;
: READ-BOTH ( -- )
    S\" north 12\n" S>FILE LATER  S\" south 9\n" S>FILE LATER  2 OPEN-CONCAT THROW LATER
    PASSED OPEN-COUNTING THROW LATER  HASHED OPEN-TEE THROW LATER
    ['] .WORD EACH-LINE ;
' READ-BOTH SCOPE-EXECUTE  \ north 12 south 9
PASSED ?  \ 17
HASHED DIGEST >HEX TYPE  \ 1a0b7de547064d70de13e4f884a1856e07079ff3b71003783a23b860f385871e
HASHED CLOSE-FILE THROW
```

From the inside out, `OPEN-CONCAT` reads the two strings one after another, and `OPEN-COUNTING` adds what passes through it to a cell, here `PASSED`. `OPEN-TEE` writes what it reads into another file id as well, as Go's `io.TeeReader` does. That file id, `HASHED`, is from `OPEN-HASH`, which hashes what's written to it, and `DIGEST` leaves the hash so far. So the tee hashes the stream while the program reads it, rather than reading it twice.

Each layer leaves the stream beneath it open, as `OPEN-TEXT` does. So `READ-BOTH` registers each file id it opens with `CLOSE-LATER`, through `LATER`, which drops the registration that `CLOSE-LATER` leaves, and `SCOPE-EXECUTE` closes them all when `READ-BOTH` ends. `CLOSE-LATER` in a scope suits layers, since it closes the newest first, each layer before what it reads, even when reading fails partway. The files that a program leaves open are closed newest first when it ends, too, so a layer that writes, such as `OPEN-GZIP`, finishes before the file under it.

Each layer has an `-EXECUTE` form too, `OPEN-CONCAT-EXECUTE`, `OPEN-LIMIT-EXECUTE`, `OPEN-COUNTING-EXECUTE` and `OPEN-TEE-EXECUTE`, which closes the layer when its word ends. `OPEN-SLICE` reads part of a file that seeks, so many characters from a position, and seeks within that part, so a word that reads a whole file reads one record of a bigger one, and `OPEN-SLICE-EXECUTE` closes the slice when its word ends. The [access logs example](https://github.com/IanWold/Forth/tree/main/Examples/logs) reads a set of rotated logs, some of them gzipped, as one stream this way, with a limit, a count and a hash.

The layers read what they're asked for and no more, so a tee or a count holds what the program has read. A word that reads lines reads a block ahead to find where each line ends, so beneath `READ-LINE` and `EACH-LINE` they run ahead by up to a block, as they would under any reader.

## Writing to several places, and buffering

`OPEN-FANOUT` is the writer's side of `OPEN-TEE`: what's written to it goes to each file id it was given, as `TEE` in [Making a file id in Forth](#making-a-file-id-in-forth) does for two. A write stops at the first file id that fails and leaves its ior, and `FLUSH-FILE` flushes every one and leaves the first ior that isn't 0:

```forth
S" copy.txt" W/O CREATE-FILE THROW VALUE KEPT-COPY
STDOUT KEPT-COPY 2 OPEN-FANOUT THROW VALUE BOTH-WAYS
: ANNOUNCE ( -- )  ." 3 files copied" ;
' ANNOUNCE BOTH-WAYS OUTFILE-EXECUTE  \ 3 files copied
BOTH-WAYS CLOSE-FILE THROW  KEPT-COPY CLOSE-FILE THROW
S" copy.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ 3 files copied
```

A write to a socket or a program's pipe goes out as it's made, one call to the system each, so a program that prints into one a number or a character at a time spends most of its time making calls. `OPEN-BUFFERED` keeps up to 4,096 characters and writes them together, when it's full, at `FLUSH-FILE` and when it's closed, so many short writes take few calls. A file has a buffer of its own already, and a second one only slows it down, so `OPEN-BUFFERED` refuses a file id that seeks with -21, as the last line shows:

```forth
VARIABLE NUMBERS
NUMBERS $>FILE VALUE INTO-NUMBERS
INTO-NUMBERS OPEN-BUFFERED THROW VALUE GATHERED
: COUNT-TO ( n -- )  1+ 1 DO  I .  LOOP ;
5 ' COUNT-TO GATHERED OUTFILE-EXECUTE
NUMBERS $@ NIP .  \ 0
GATHERED CLOSE-FILE THROW  NUMBERS $@ TYPE  \ 1 2 3 4 5
INTO-NUMBERS CLOSE-FILE THROW  NUMBERS $FREE
S" copy.txt" W/O OPEN-FILE THROW  DUP OPEN-BUFFERED NIP .  CLOSE-FILE THROW  \ -21
```

`OPEN-FANOUT-EXECUTE` and `OPEN-BUFFERED-EXECUTE` close the layer when a word ends, as the other layers' `-EXECUTE` forms do, so what `OPEN-BUFFERED` kept is written even if the word throws.

## A pipe between tasks

`MEMORY-PIPE` joins two tasks as a pipe joins two programs. It leaves two file ids, the end to read and the end to write, with room for so many characters between them, so a writer waits while it's full and a reader waits while it's empty, and neither task gets far ahead of the other. Closing the writing end lets the reader read what's left and then the end, and closing the reading end makes the next write leave -76, as a socket whose other end has closed does. The two ends usually belong to two tasks, so each closes its own:

```forth
TASK PRODUCER  PRODUCER CONSTRUCT
: PRODUCE ( fileid -- )  DUP CLOSE-LATER DROP  4 1 DO  I N>S 2 PICK WRITE-LINE THROW  LOOP  DROP ;
64 MEMORY-PIPE  1 ' PRODUCE PRODUCER START-TASK-WITH  VALUE FROM-PRODUCER
FROM-PRODUCER ' .WORD EACH-LINE  \ 1 2 3
FROM-PRODUCER CLOSE-FILE THROW  PRODUCER JOIN
```

The waits are those of channels, so `TIMEOUT-EXECUTE`, `KILL` and the fake clock work on them, and a task that fills a pipe that no other task reads throws -261 rather than waiting forever.

## Copying part of a stream

`COPY-FID` copies to the end, so copying from an `OPEN-LIMIT`, as in [Layers](#layers), copies at most so many characters. `COPY-EXACTLY` copies exactly so many and leaves -39 if the stream ends first, as `READ-EXACTLY` does, so a protocol that sends a length and then that many bytes can pass them on:

```forth
S" abcdefgh" S>FILE VALUE LETTERS
VARIABLE FIRST-FIVE
FIRST-FIVE $>FILE VALUE INTO-FIVE
LETTERS INTO-FIVE 5 COPY-EXACTLY . .  \ 0 5
FIRST-FIVE $@ TYPE  \ abcde
LETTERS INTO-FIVE 5 COPY-EXACTLY . .  \ -39 3
INTO-FIVE CLOSE-FILE THROW  LETTERS CLOSE-FILE THROW  FIRST-FIVE $FREE
```

## Making a file id in Forth

Files, pipes, sockets and strings are all file ids because each is a value of four interfaces whose selectors are the standard file words: `READER` has `READ-FILE`, `WRITER` has `WRITE-FILE` and `FLUSH-FILE`, `CLOSER` has `CLOSE-FILE`, and `SEEKER` has `FILE-POSITION`, `REPOSITION-FILE`, `FILE-SIZE` and `RESIZE-FILE`. You can implement them as you would any [interface](Interfaces.md), and every word that takes a file id then works on its values, from `READ-LINE` and `EACH-LINE` to `OUTFILE-EXECUTE` and `LOG-FID`.

This writer sends what's written to it on to two other files, as `tee` does. Its value is made from the address of the two file ids, and each method leaves a nonzero ior if either file fails:

```forth
BEGIN-IMPLEMENTATION TEE
    WRITER IMPLEMENTATION
    : WRITE-FILE ( addr u pair -- ior )
        >R  2DUP R@ @ WRITE-FILE  -ROT  R> CELL+ @ WRITE-FILE  OR ;
    : FLUSH-FILE ( pair -- ior )  DUP @ FLUSH-FILE  SWAP CELL+ @ FLUSH-FILE  OR ;
END-IMPLEMENTATION
CREATE SCREEN-AND-LOG  STDOUT ,  S" run.log" W/O CREATE-FILE THROW ,
: REPORT ( -- )  ." 3 files copied" CR ;
' REPORT  SCREEN-AND-LOG TEE  OUTFILE-EXECUTE  \ 3 files copied
SCREEN-AND-LOG CELL+ @ CLOSE-FILE THROW
S" run.log" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ 3 files copied
```

Inside a method, the file word's own name still means the built-in word, since a definition can't find itself until it's finished, so `TEE`'s `WRITE-FILE` writes to the files it was given. A definition that comes after it in the implementation finds the method instead.

`TEE` is here to show how a file id is made: Ian's Forth has this writer already, as `OPEN-FANOUT`, which takes any number of file ids, as [Writing to several places](#writing-to-several-places-and-buffering) shows.

The examples from here on read the shopping list from [Files](Files.md) through a value, `SHOPPING`, with `ITEM` to print each line:

```forth
S\" milk\neggs\n" S" shopping.txt" SPIT-FILE
: ITEM ( addr u -- )  ." - " TYPE CR ;
0 VALUE SHOPPING
```

A `READ-FILE` method stores up to u1 characters at addr and leaves how many it stored, with 0 for the end of the file. It can store fewer than u1 and more the next time, as text arriving over a network does, and the words that read lines put the pieces back together. This reader gives another file's text four characters at a time, which makes a good test for a word that reads lines, and the iotest package's `OPEN-TRICKLE`, from [Reads that arrive in pieces](#reads-that-arrive-in-pieces), gives as few as you ask:

```forth
BEGIN-IMPLEMENTATION TRICKLE
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u1 fileid -- u2 ior )  >R 4 MIN R> READ-FILE ;
    : CLOSE-FILE ( fileid -- ior )  CLOSE-FILE ;
END-IMPLEMENTATION
S\" milk\neggs\nbread\n" S>FILE TRICKLE TO SHOPPING
SHOPPING ' ITEM EACH-LINE  \ - milk
\ - eggs
\ - bread
SHOPPING CLOSE-FILE THROW
```

`CLOSE-FILE` runs the `CLOSE-FILE` method, which closes the string it reads, and then gives back the value, so closing a file id made in Forth takes one step, as it does for any other file id.

A nonzero ior from a method comes out of `READ-FILE`, `READ-LINE` and the other words that leave an ior, and words that don't, such as `EACH-LINE` and `OUTFILE-EXECUTE`, throw it. A word given a value without the interface it needs leaves or throws -269, so `FILE-POSITION` fails on a `TRICKLE` value, which isn't a `SEEKER`. `IMPLEMENTS?` tells which interfaces a file id has, so a word can check first:

```forth
S" abc" S>FILE TRICKLE TO SHOPPING
SHOPPING FILE-POSITION THROW  \ Requires a value of seeker.
SHOPPING SEEKER IMPLEMENTS? .  SHOPPING CLOSE-FILE THROW  \ 0
STDIN SEEKER IMPLEMENTS? .  \ 0
S" shopping.txt" R/O OPEN-FILE THROW  DUP SEEKER IMPLEMENTS? .  CLOSE-FILE THROW  \ -1
```

Ian's Forth has no separate type for bytes. A byte is a character from 0 to 255, kept in a cell like any other character, so the same words slice, compare and store text and bytes alike. Hashes, base64, compression and the numbers inside a file format all work on bytes, so the thing to keep straight is where your text becomes bytes, and where bytes become text again.

That happens only where you say so. `>UTF8` turns text into the bytes that UTF-8 writes it as, and `UTF8>` turns them back, so é is one character to your program and two bytes once it's UTF-8:

```forth
S" café" NIP .  \ 4
S" café" >UTF8 NIP .  \ 5
```

A word that takes bytes throws exception -12 for a character above 255, rather than keep part of it, so a string such as ☕ that was never turned into bytes fails straight away. A character from 128 to 255, such as é, is a byte already, though, so without `>UTF8` it goes as that one byte, which a program reading UTF-8 won't take for é:

```forth
S" café" >HEX TYPE  \ 636166e9
S" café" >UTF8 >HEX TYPE  \ 636166c3a9
S" ☕" >HEX  \ >HEX: Requires bytes from 0 to 255, not 9749 at index 0, so use >UTF8 first for text.
```

So turn text into bytes with `>UTF8` wherever another program will read them. Streams work the same way: a file opened with `BIN`, a socket, a serial port and a program's pipe carry bytes, and `OPEN-TEXT` puts a layer of text over one, as [Streams](Streams.md#text-and-bytes) shows.

Bytes from outside the program can be cut short, or wrong, and the words that decode them tell the two apart: -39 for bytes that end partway, which more bytes might finish, and -273 for bytes that can never be right, so a program knows whether to wait for the rest or give up.

The three guides in this area each take one part of this. [Encodings and Hashes](Encodings.md) turns text into UTF-8 and UTF-16, writes bytes as hexadecimal and base64, hashes and signs them, reads the numbers in a file format, and works out checksums. [Compressed Files and Archives](Archives.md) reads and writes gzip, tar and zip files, and deals with archives that someone else made. [Secrets](Secrets.md) makes random bytes that are hard to guess, keys from passwords and two-factor codes, and encrypts and signs with the `crypto` package.

Bytes that pass between your program and another have to be in a form that both understand, whether that's base64 in a JSON document, a signature that a web service checks, or a number in a file format's header. This guide shows you how to turn text into bytes and back, write bytes as hexadecimal, base64 and base32, hash and sign them, read and write the numbers inside a file format, and work out checksums. [Bytes](Bytes.md) says how text and bytes differ in Ian's Forth, and what the errors mean when bytes from outside are wrong.

## Bytes, base64 and hashes

Ian's Forth keeps one character in each cell, whatever the character, so a string can hold text or bytes, and bytes are simply characters from 0 to 255. A file opened with `BIN` reads and writes bytes. `>UTF8` turns text into the bytes that UTF-8 uses for it, and `UTF8>` turns them back. The words for hexadecimal, base64 and hashes work on bytes:

```forth
S" café" >UTF8 >HEX TYPE  \ 636166c3a9
S" café" >UTF8 >BASE64 TYPE  \ Y2Fmw6k=
S" Y2Fmw6k=" BASE64> UTF8> TYPE  \ café
S" café" >UTF8 SHA256 >HEX TYPE  \ 850f7dc43910ff890f8879c0ed26fe697c93a067ad93a7d50f466a7028a9bf4e
```

Text that only has ASCII characters is the same as its bytes, so it doesn't need `>UTF8`. A character above 255 isn't a byte, so these words throw exception -12 for it rather than guess, and so does `WRITE-FILE` to a file opened with `BIN`, before it writes anything.

Windows, and some file formats, keep text as UTF-16 instead, with two bytes to most characters. `>UTF16` and `UTF16>` convert it, lowest byte first, as Windows has it:

```forth
S" Hi" >UTF16 >HEX TYPE  \ 48006900
S" 48006900" HEX> UTF16> TYPE  \ Hi
```

Text that a C function leaves in its own memory comes out as bytes with `NATIVE>BYTES`, ready for `UTF8>` or `UTF16>`, as [Calling C](CallingC.md) shows.

Bytes that come from outside the program can be damaged or cut short, so the words that decode them check as they go. `UTF8>`, `UTF16>`, `HEX>`, `BASE64>` and the others throw exception -273 for bytes that aren't what they should be, and -39 for bytes that end partway through, as a message arriving over a socket can, so your program can tell "wait for the rest" from "give up". Either way, the message says where the trouble starts:

```forth
S" 636166c3" HEX> ' UTF8> CATCH .  2DROP  \ -39
S" 636166c328" HEX> UTF8>  \ UTF8>: Requires UTF-8, not the malformed character at index 3.
```

Reading text is more forgiving. A file opened without `BIN`, or a `UTF8` layer from `OPEN-TEXT` over a socket or a program's output, puts the replacement character, `�`, in place of each broken sequence, so one bad byte in a log doesn't stop a program reading the rest. To find out whether the bytes are good instead, read them through `UTF8 STRICT`, which leaves -273 at the first bad one, or open the file with `BIN` and use `UTF8>`.

`SHA256` leaves the hash as 32 bytes, so `>HEX` shows it as the digits that `sha256sum` prints, and `SHA256` of a file opened with `BIN` gives the same hash. `>BASE64URL` writes the kind of base64 that goes in URLs and JSON Web Tokens, and `BASE64>` reads either kind. `HMAC-SHA256` signs a message with a secret key, as many web services ask you to, and leaves bytes too, so the signature can be written however the service wants it:

```forth
S" GET /orders" S" secret" HMAC-SHA256 >HEX TYPE  \ 6437ed8bb9899709b3d01886ef60e4f7acbf8a8bf5817b12a3b1df41c737a890
S" GET /orders" S" secret" HMAC-SHA256 >BASE64URL TYPE  \ ZDfti7mJlwmz0BiG72Dk96y_iov1gXsSo7HfQcc3qJA
```

`SHA512` and `HMAC-SHA512` work the same way, with a longer hash. `SHA1` and `MD5` are broken for security, since people can make two strings with the same hash, but they're still fine for finding damaged data and for the protocols that ask for them. A WebSocket server answers each new connection with the SHA-1 of the key that the browser sent, in base64:

```forth
S" dGhlIHNhbXBsZSBub25jZQ==258EAFA5-E914-47DA-95CA-C5AB0DC85B11" SHA1 >BASE64 TYPE  \ s3pPLMBiTxaQ9kYGzzhZRbK+xOo=
```

`>BASE32` and `BASE32>` work like the base64 words, with only capital letters and the digits 2 to 7, so that people can read the text out and type it in.

The words so far take a whole string at once. For a file that's too big to hold in one string, or bytes that arrive a piece at a time, `OPEN-BASE64` and `OPEN-HEX` leave a file id that writes what's written to it as base64 or hexadecimal to the file under it, as it goes. That file stays open, and yours, so close it after the new one, or let `OPEN-BASE64-EXECUTE` or `OPEN-HEX-EXECUTE` close the new one when a word ends and `CREATE-FILE-EXECUTE` close the file under it. `COPY-FID` copies a whole file through, a block at a time:

```forth
S\" station,celsius\nws-07,21.5\n" S" readings.csv" SPIT-FILE
: COPY-READINGS ( fileid -- )  S" readings.csv" R/O BIN OPEN-FILE THROW  DUP ROT COPY-FID THROW  CLOSE-FILE THROW ;
: ENCODE-READINGS ( fileid -- )  ['] COPY-READINGS OPEN-BASE64-EXECUTE ;
S" readings.b64" W/O ' ENCODE-READINGS CREATE-FILE-EXECUTE
S" readings.b64" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ c3RhdGlvbixjZWxzaXVzCndzLTA3LDIxLjUK
```

`OPEN-HMAC` signs bytes as they're written in the same way, with a key and `' HMAC-SHA256`, `' HMAC-SHA1` or `' HMAC-SHA512`, and `DIGEST` leaves the signature so far. However the message is split, the signature is the one that `HMAC-SHA256` gives for all of it at once:

```forth
S" secret" ' HMAC-SHA256 OPEN-HMAC VALUE SIGNER
S" GET " SIGNER WRITE-FILE THROW  S" /orders" SIGNER WRITE-FILE THROW
SIGNER DIGEST >HEX TYPE  \ 6437ed8bb9899709b3d01886ef60e4f7acbf8a8bf5817b12a3b1df41c737a890
SIGNER CLOSE-FILE THROW
```

`OPEN-HASH` does the same for `SHA256` and the other hashes, without a key, as [Streams](Streams.md#layers) shows. `OPEN-HMAC-EXECUTE` and `OPEN-HASH-EXECUTE` make one for a word and close it when the word ends, so the word takes the `DIGEST` before it returns.

## Numbers in bytes

File formats and network protocols keep each number in a few bytes. `BE@` reads a number from the bytes most significant first, as most of them write it, and `LE@` reads one least significant first, as zip files and WAV sounds do. `SLICE` takes the bytes that a number is in, by where they start and how many there are, and throws exception -39 if they'd go past the end, so a short or damaged file can't make a program read what isn't there. A PNG picture has its width and height in 4 bytes each, 16 bytes into the file, and `SAVE-MEM` keeps the short-lived bytes that `HEX>` leaves for the lines after:

```forth
S" 89504e470d0a1a0a0000000d494844520000012c000000c8" HEX> SAVE-MEM 2CONSTANT PNG
PNG 16 4 SLICE BE@ .  \ 300
PNG 20 4 SLICE BE@ .  \ 200
PNG 24 4 ' SLICE CATCH .  2DROP 2DROP  \ -39
```

A file opened with `BIN` has its bytes in the same form, one to a character, so `SLURP-FID` leaves bytes that these words read.

The numbers come out unsigned, and `SIGN-EXTEND` makes one negative when its top bit is set. `BE!` and `LE!` write a number into bytes, ready for `WRITE-FILE`:

```forth
S" ff38" HEX> BE@ 2 SIGN-EXTEND .  \ -200
CREATE FRAME 4 CHARS ALLOT
1000 FRAME 4 LE!  FRAME 4 >HEX TYPE  \ e8030000
```

Protocol Buffers, WebAssembly and Go write numbers as varints, which take fewer bytes for smaller numbers. `>VARINT` writes one, and `VARINT@` reads one and leaves how many bytes it took, so you know where the next thing starts:

```forth
300 >VARINT >HEX TYPE  \ ac02
S" ac0205" HEX> VARINT@ . .  \ 2 300
```

`FBE@` and `FLE@` read a floating-point number from 4 or 8 bytes, C's `float` and `double`, or from the 2 bytes of a half-size one, and `FBE!` and `FLE!` write one. A sensor that sends its temperature as a 4-byte float, most significant byte first, can be read like this:

```forth
S" 41bc0000" HEX> FBE@ F.  \ 23.5
CREATE READING 4 CHARS ALLOT
-4.25E0 READING 4 FLE!  READING 4 >HEX TYPE  \ 000088c0
```

## Checksums

A checksum is a small number worked out from some bytes, which changes when any of them are damaged. `CRC32` is the one that zip, gzip and PNG files use, and `ADLER32` is the one that zlib uses:

```forth
S" 123456789" CRC32 HEX.  \ $CBF43926
```

`OPEN-HASH` works out a checksum as bytes are written to it, with `' CRC32` or `' ADLER32`, and `CHECKSUM` leaves it so far. However the bytes are split, it's the number that `CRC32` or `ADLER32` gives for all of them, so `COPY-FID` into it checks a file of any size without reading all of it into memory:

```forth
' CRC32 OPEN-HASH VALUE CHECKED
S" 1234" CHECKED WRITE-FILE THROW  S" 56789" CHECKED WRITE-FILE THROW
CHECKED CHECKSUM HEX.  \ $CBF43926
CHECKED CLOSE-FILE THROW
```

Devices on serial lines usually use a CRC-16, of which there are many kinds. `CRC16-MODBUS` is the one that Modbus puts at the end of each message, low byte first:

```forth
CREATE REQUEST 8 CHARS ALLOT
S" 010300000001" HEX> REQUEST SWAP MOVE
REQUEST 6 CRC16-MODBUS  REQUEST 6 CHARS + 2 LE!
REQUEST 8 >HEX TYPE  \ 010300000001840a
```

A serial port carries bytes as they are, so `REQUEST 8 PORT WRITE-FILE THROW` sends the message, CRC and all, to a device on the port that `OPEN-SERIAL` left in `PORT`.

`CRC16-XMODEM` is the one that XMODEM and YMODEM file transfers use.

`FNV1A` is a quick hash that spreads strings evenly over its 64 bits. That suits sharing things out, such as choosing which of 8 servers keeps someone's data:

```forth
S" user-42" FNV1A 0 8 UM/MOD DROP .  \ 3
```

It's easy to make strings that have the same `FNV1A`, so use `SHA256` wherever someone might try.

Ian's Forth is a modern, general-purpose Forth for everyday programming.
This page sets out the principles that decide what goes into it and how its words behave, so that whether and how something is added doesn't depend on the day.
It's written for two readers: a programmer deciding whether Ian's Forth suits their work, and whoever adds a word to it.
How to write a program in Ian's Forth, rather than what goes into it, is the subject of the guides that start with [Laying Out Source](Layout.md).
Most of it describes how Ian's Forth already works, and the last section lists the places where it doesn't yet.

## What it's for

Ian's Forth is for Forth programmers who want modern tools, and for anyone who wants an interactive, extensible language for practical work.
That work is command-line tools and automation, talking to hardware, text and data, small network services, little languages, and teaching.

It aims to stay recognizably Forth, and to make real programs easy to write, test, debug and ship.
It tries to get far with few ideas.
It tries to be predictable in its stack effects, its errors, its resources, how its tasks take turns, and its dependencies.

## Complete applications

You should be able to write a complete, useful application with only what comes with Ian's Forth, and reach for someone else's package mainly when you work in a specialized domain.
So what most applications need ships with it, whether it's built in, written in Forth or a first-party package.
That covers files and data formats, the network, tasks, a database, testing, and building a program into a command.

## What it isn't

Ian's Forth isn't a statically typed language or an object system.
Its tasks take turns rather than running preemptively or on several cores.
It isn't a framework, a central package registry, or every library rewritten in Forth.

Go's standard library is the model for what a standard library covers, and for how its parts share a few abstractions, but it isn't a list of packages to copy.
GUI toolkits, scientific computing and specialized protocols are left to packages.

Ian's Forth never changes standard Forth to make an extension easier, and it doesn't add features before the ones it has are shown to work together.

## Standard Forth underneath

Every standard program runs unchanged, and the standard's test suite passes on every commit.
An extension never changes what a standard word does.

A new word takes its name from the next standard if it has one, and keeps it as it is.
Otherwise it starts from Gforth's name, then SwiftForth's, and may adjust it to the naming rules below, as FILENAME-MATCH? adds the `?` of a word that leaves a flag, as long as someone who knows the original would recognize it, and its help gives the original name.
It gets a new name only after that.
A borrowed word keeps its stack effect, even where that breaks a rule further down this page.
That's why START-TASK takes its xt below the task, OUTFILE-EXECUTE takes its xt below the file id, and READ-SOCKET takes the socket first, as Gforth has them.
It's also why OPEN-SOCKET, CREATE-SERVER, CLOSE-SOCKET, CLOSE-SERVER and OPEN-SERIAL throw when they fail, and OPEN-LIB leaves 0, rather than leaving an ior as OPEN-FILE does.

## A few ideas that multiply

A new facility builds on the ideas Ian's Forth already has:
- a stream of bytes is a file id;
- a tree of files is a file system;
- a choice of behavior is an interface;
- code to run later is an xt;
- a namespace is a word list;
- concurrent work is tasks and channels.

Each facility says which of these it builds on, and which existing words then work with it.
A string read as a file, for example, works with every word that reads files:

```forth
: SHOW-LINES ( addr u -- )
    S>FILE DUP [: TYPE ." ! " ;] EACH-LINE CLOSE-FILE DROP ;
S\" red\ngreen" SHOW-LINES  \ red! green!
```

A new idea needs a case that none of these fit.

## Explicit over generic

One word for each kind of thing beats one word that does different things with what it's given.
EACH-LINE, EACH-KEY and EACH-ROW are three words rather than one EACH, since a reader and the checker can then see what each one takes.

## Interactive throughout

Everything works at the prompt as it does in a file.
Words can be redefined, looked at, explained and tried one at a time.
A new facility keeps it that way, with no build step, and no state that only a whole program can set up.

## Simple things stay simple

A short script stays short.
Streaming and fine control are there for the programs that need them, beside the words that read a whole file or string at once.
Optional settings have defaults, rather than taking an argument on every call.

## The shape of a word

A word's inputs go data first, then the thing the word works on, then an xt.
The thing it works on goes on top, below any xt, as it does for the standard's file words and `!`, so a quotation comes last and reads like a block, as in SHOW-LINES above.

Strings are addr u, and binary data is a string of bytes.

A word that can fail says so with its last result, a flag or an ior, and leaves the same number of items whether it fails or not.

## How words fail

How a word fails depends on what went wrong.

The outside world can fail at any time, whether it's files, sockets, programs or devices.
A word that reaches it leaves an ior, as the standard's file words do, and a word that opens or closes something works like OPEN-FILE and CLOSE-FILE:

```forth
S" missing.txt" R/O OPEN-FILE NIP 0<> .  \ -1
```

Something that may simply not be there, such as a key, a match or a date in a string, gives a flag:

```forth
S" tomorrow" S>TIME? . .  \ 0 0
```

A mistake in the program, such as a wrong handle or an argument out of range, throws.

A convenience word built over one that leaves an ior throws the ior, so a short script doesn't have to check every step:

```forth
S" missing.txt" SLURP-FILE  \ SLURP-FILE: File not found: missing.txt
```

An error carries its message, its number and where it happened, and a program adds to it rather than replacing it.
THROW$ throws a message made as the program runs, and given the number of the error just caught, it puts what the program was doing in front and keeps the reason.
ERROR$ and ERROR-LOCATION give a caught error's message and place, to log or show.
An error a task passes on through JOIN keeps the task's trace, and an error in a package's words starts with the package's name and leaves out its private words, so it reads like a built-in word's.

## How a program takes its settings

A program takes its settings as other command-line programs do, so it runs the same by hand, from a script, from cron or as a service.
Each setting is an option declared with its default, and the same declaration reads it from a JSON file, then environment variables, then the command line, each overriding the one before, as PARSE-SETTINGS does.
A setting's name comes from its long option, so --days is "days" in the file and TIDES_DAYS in the environment.
The file the program names may be missing, but one the user names has to be there, and keys the program doesn't know are left alone, so a newer file works with an older program.
Every problem is printed at once, then the usage, on standard error, and the program leaves with exit status 2, which tells a mistake in how it was run from a failure.
A check that the options can't make, such as a range, is the program's own, with USAGE-ERROR.
Once a program has read its options, the arguments that are left are its own, and Ian's Forth doesn't run them as programs.
A program's tests run it as its users do, through EXECUTABLE-PATH, so its settings are tested with the rest of it.

## Names

Prefixes and suffixes mean the same thing everywhere:
- a word ending in `?` leaves a flag;
- `>` converts, as in `>UTF8`;
- `-EXECUTE` runs an xt with something set up around it, as in OUTFILE-EXECUTE;
- `EACH-` runs an xt once for each item;
- a leading `F` or `B` works on the float or big-integer stack;
- a leading `$` is a string variable;
- a family's prefix, such as `JSON-`, marks a word list of its own;
- a noun, such as VECTOR or CHANNEL, makes one.

`S` means a string in N>S and B>S, but a single cell in the standard's D>S and F>S, whose names can't change.

## Who owns what

A word that leaves something says how long it lasts, in one standard sentence of its help that's made from a property of the word, so it can't be left out.
Every resource has one owner at a time, and something handed over to a new owner is no longer released for the old one.

There are three lifetimes.
The caller's lasts until the word that the sentence names releases it.
The owner's lasts as long as the scanner, string variable, collection or run of an xt that it came from, and ends when that owner changes or ends, so the key that EACH-KEY gives its xt lasts until the xt returns.
Short-lived lasts until this task runs another word that may make a short-lived string, or ends.
A view, such as what /STRING, TRIM and SLICE leave, is part of what it was given and lasts as long as that does, and a few strings, such as ARG's, last as long as the program.
Two more words say what happens to a resource: it's handed over when it moves to a new owner, who releases it from then on, and shared when several users hold it under a rule that its help states, as the file id from >BYTES shares a text file's bytes and closes with it.

The words that may make a short-lived string are those whose help says they leave one, the words that run an xt or interpret text, such as EXECUTE, EVALUATE and EACH-LINE, and any definition that uses one of these.
A word given a short-lived string uses it before it makes one of its own, so a short-lived string can always be passed to the next word, as `S" abc" UPPER >HEX` passes UPPER's to >HEX.
A definition that makes a string before it's done with one it was given copies that one first, and a word that needs two at once copies the first with SAVE-MEM:

```forth
: SAME-HASH? ( addr1 u1 addr2 u2 -- flag )
    2SWAP SHA256 SAVE-MEM  OVER FREE-LATER DROP
    2SWAP SHA256 COMPARE 0= ;
S" one" S" one" SAME-HASH? .  \ -1
```

A wait doesn't end a short-lived string, since each task has its own, but another task never gets one: a string goes to another task as a copy, as SEND$ sends it, or in memory from SAVE-MEM whose registration GIVE moves to that task.
Ian's Forth may keep a short-lived string for longer than this, but `ians-forth --test` doesn't, so a test that uses one too late fails there with -9.

A string that S" or S\" leaves outside a definition has places of its own, and lasts until this task has interpreted eight more of them, or ends, which is more than the two that the standard promises.
One compiled into a definition lasts as long as the definition does.
A string that a .NET program pushes between calls lasts until the next call returns, however many it pushes.

Whatever a word reads from outside the program, from a file, the network, another program or a channel, is the caller's, since it can be any size. A short name or setting read from outside, such as GETENV's, HOSTNAME's or a directory's names, is short-lived instead, since its size is bounded.
Whatever a word computes from strings it was given is short-lived, so FORMAT, >BASE64, GZIP and TABULATE leave nothing to free.
What a word keeps, it copies, as TEMPLATE, $! and LOG-FIELD do, so Ian's Forth never keeps a short-lived string across a wait, a callback or a library's first load, and a package keeps what it makes as it loads in data space, a string variable or memory from SAVE-MEM.
Each thing has one owner, so a word that wraps a file id, as OPEN-GUNZIP and ZIP-SYSTEM do, leaves it open for its owner to close, and closing a file id made in Forth gives back its value too.

A word that throws releases what it took, and a word that sets something up around an xt releases it on the way out, even when the xt throws, so the xt borrows what it's given and mustn't keep it.
A channel carries cells, so sending an address or a handle shares the value, not the responsibility for releasing it.
A handle passed to another task, through a channel or otherwise, is the receiving task's to release from then on, and GIVE moves the release that a scope registered for it to that task at once, so it can't be lost on the way.
Strings cross from one task to another as copies.

Each word's lifetime lives in its metadata in Forth/Words/Lifetime.cs, which its help is made from.
The checker counts stack items and doesn't track who owns what.

## Memory and resources

A program releases what it opens or allocates, with the word whose help names it, and Ian's Forth gives it a place to say so as soon as it has the thing.
SCOPE-EXECUTE runs an xt, and when the xt ends, whether it returns or throws, it runs what FREE-LATER, CLOSE-LATER, DELETE-LATER and EXECUTE-LATER registered inside it, newest first, as Go's defer does:

```forth
: FIRST-LINE ( addr u -- )  S>FILE DUP CLOSE-LATER DROP  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE ;
S\" one\ntwo" ' FIRST-LINE SCOPE-EXECUTE  \ one
```

Each task's word is a scope of its own, and the whole program is the main task's, so what's registered outside any SCOPE-EXECUTE is released when the program ends.
Each opening that one word closes or frees has a form that opens it, runs an xt with it on top of the stack, and releases it as the xt ends, such as OPEN-FILE-EXECUTE, ALLOCATE-EXECUTE and TABLE-EXECUTE.
A temporary file or folder is released by deleting it, so TEMP-FILE-EXECUTE and TEMP-DIR-EXECUTE delete theirs as the xt ends, and DELETE-LATER registers one that has to last longer.
No release runs when a program is killed with SIGKILL, so what TEMP-FILE and TEMP-DIR make has a name that starts with ians-forth-, to be found and deleted afterwards.

FREE-LATER, CLOSE-LATER, DELETE-LATER and EXECUTE-LATER each leave a registration, a number for what they registered, which a word drops when it has no other use for it.
HAND-OVER gives a registration to the scope around the current one when the current one returns, so a word can open something inside a scope of its own, to have it released if the word fails, and still return it:

```forth
: OPEN-NOTES ( -- fileid )  S" notes.txt" W/O CREATE-FILE THROW  DUP CLOSE-LATER HAND-OVER  S" Notes" 2 PICK WRITE-LINE THROW ;
: NOTE-TWICE ( -- )  ['] OPEN-NOTES SCOPE-EXECUTE  S" More" ROT WRITE-LINE THROW ;
' NOTE-TWICE SCOPE-EXECUTE
S" notes.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW
\ Notes
\ More
```

If the scope throws instead, what was handed over is released there with the rest, so a hand-over never half happens, and two in a row, such as a text layer's and then its file's, move together and keep their order.
DISMISS cancels a registration, for something the program releases itself or keeps for good, and GIVE moves one to another task at once, which releases it when its word ends.
Registrations are numbered from one counter that never goes back, so a live one is told apart from one that was released, dismissed or given away, which HAND-OVER, DISMISS and GIVE refuse with -300, and from one that isn't this scope's or this task's, or was never a registration, which they refuse with -301.
GIVE throws -302 for a task that isn't running, and leaves the registration where it was.

When the xt and a release both fail, the xt's exception is the one thrown, since it's usually the cause, and the release's is printed as a warning.
A release that fails after the xt returned is thrown, so a file that couldn't be closed doesn't go unnoticed.

FREE gives back only what the program was given to give back: memory from ALLOCATE, and what a word whose help says to FREE it left.
For anything else, such as PAD, a string that S" left, or memory that was already given back, it gives -60 rather than freeing memory that something else still uses:

```forth
PAD FREE .  \ -60
```

An address that FREE has given back never becomes valid again in the same run, whatever is allocated after it, so a word that uses an old address throws rather than reading someone else's data.
That holds because ALLOCATE never hands out an address twice: each of the 16 million places where a block can live has its own range of addresses, and each block there takes the next addresses along, as many as it has cells and one more, rather than the ones the last block had.
RESIZE grows a block in place, so its address never changes.
A place whose addresses run out is retired, letting go of its memory and any handle in it, and when no place is left, ALLOCATE gives -59, as it does when the system has no memory to give.
That's far off: at the fastest a program can allocate and free, it takes about 8,000 years of nothing but 1-cell blocks, or about 60 years of 256-cell ones.
The promise covers the memory from ALLOCATE and the words whose help says to FREE it, and the handles in it, such as tables and channels.
It doesn't cover C's memory from NATIVE-ALLOCATE, whose addresses C reuses as soon as they're freed and Ian's Forth can't check, numbers made up to look like addresses, or data space, which follows the standard's rules.

A word that MARKER forgets stays forgotten in the same way: any xt of it that's still held throws -305 when it's used, however it was kept and whatever reuses its name and its data space afterwards.
That covers EXECUTE and CATCH of an xt kept in a VALUE, a variable or a channel, a deferred word whose action was forgotten, a registration from EXECUTE-LATER, a C callback made from the xt, and a .NET program's Xt, as well as words such as >BODY and DEFER! that use the word without running it.
The error names the word and the marker, as in "LEVEL was forgotten by FORGET-RULES.", and CATCH catches it like any other.
COMPILE, of a forgotten xt throws when it compiles, rather than leaving a definition that throws when it runs.
MARKER puts a word that throws in place of each word it forgets, so neither EXECUTE nor a compiled call checks anything, and a program that never forgets a word pays nothing for the rule.
It cancels a task that's still running a word it forgets, as it cancels the tasks it forgets, before it gives back the word's data space.

`ians-forth --test` lists the memory and files each test file left allocated or open, with the word that made each, as `--cover` lists the definitions that didn't run.
The guide to [memory and resources](Memory.md) shows all of this at work.

## Going through a collection

A vector is memory that holds how many items it has and then the items, and a table is a handle to keys kept in the order they were stored.
The words that go through one, such as EACH, MAP and EACH-KEY, give each item straight to a word, so they take the collection and then the word's xt, as [the shape of a word](#the-shape-of-a-word) has it.
The word gets the item on top of whatever was under the collection, so it can keep a running total there, as `0 SIZES ' + EACH` does.
EACH goes through every item, and a loop that should stop early is one of the words that look for something: ANY?, ALL? and FIND-NTH take a word ( x -- flag ) and stop at the first item that settles the answer, while COUNT-IF takes the same word and goes through them all.
GROUP-BY's word leaves a key for each item instead, ( x -- addr u ).

The words that compare items take one kind of word, the one SORT takes: ( x1 x2 -- flag ), true when x1 goes before x2, so `' <` and `' >` work as they are.
Two items are the same when neither goes before the other, which is how SORT keeps ties in the order they were in, BINARY-SEARCH finds the first of several, and UNIQUE tells which cells to remove.

MAP and FILTER make a new vector, and GROUP-BY a new table of new vectors, and they leave the one they were given alone; what they make is the caller's to give back with FREE.
SORT, REVERSE, UNIQUE and the heap words change what they're given, in place, and so do TABLE+! and the words that combine two tables, COPY-KEYS, KEEP-KEYS and REMOVE-KEYS, which change the second table and leave the first as it was.
When the word they run throws, they pass the exception on, leave the collection as it was, and give back anything they made.

The word mustn't change the collection it's going through, since the words read the collection itself as they go rather than a copy of it.
After each call, a vector word checks that the vector is still the same memory with the same number of items, so a PUSH, POP, RESIZE or FREE in the word makes it throw -21 rather than go on.
EACH-KEY and SORT-TABLE check that nothing was stored in the table or removed from it, and that it wasn't sorted or given back.
That covers another task too, if it changes the collection while the word waits.
A store over an item that hasn't been reached yet isn't caught, since telling it from any other store would take a check on every `!`, so that item may hold the old value or the new one.
SORT, BINARY-SEARCH and UNIQUE take cells rather than a vector, so all they can check is that the cells are still there, and they throw -9 if the word gives them back.
A program that needs to change a collection as it goes through it collects the changes and makes them afterwards, as EACH-KEY's help does by collecting the keys to remove in a second table and removing them all with REMOVE-KEYS.
The check costs under a nanosecond an item, and reading the vector itself saves a copy of it on every call, 8 MB for a million items.
.NET's List and Python's dictionaries throw for the same reason: a collection that changes under a loop otherwise gives a wrong answer without saying so.

## Text and bytes

A character is a Unicode code point in a cell, and a string's u counts characters, so C@ reads a whole character wherever it is in a string, and a string of emoji is as easy to slice as one of ASCII.
Bytes are characters from 0 to 255, so binary data is a string too, and a word that needs bytes, such as SHA256, >BASE64 or BE@, throws exception -12 for a character above 255 rather than keep part of it.
A file opened with BIN takes and gives bytes in the same way, so WRITE-FILE to one throws -12 and writes nothing when a character isn't a byte.

Text becomes bytes only where the program says so, with >UTF8 or >UTF16, and bytes become text with UTF8> or UTF16>:

```forth
S" café" >UTF8 >HEX TYPE  \ 636166c3a9
S" 636166c3a9" HEX> UTF8> TYPE  \ café
```

Streams carry bytes as they are.
A socket, a serial port, a program's pipe, a file opened with BIN and what OPEN-GUNZIP unpacks give each byte as a character from 0 to 255, and take characters from 0 to 255, so a framed protocol, a compressed download or a hash reads exactly what was sent.
On them every length and position counts bytes, and writing a character above 255 throws -12 before anything is written, as it does for a file opened with BIN.

Text is a layer over a stream, chosen on purpose.
OPEN-TEXT puts one over any READER or WRITER, which decodes UTF-8 as it reads and encodes it as it writes, so its READ-FILE and READ-LINE count characters:

```forth
S" 636166c3a9" HEX> S>FILE VALUE PRINTED
PRINTED UTF8 OPEN-TEXT THROW VALUE CAFE
PAD 80 CAFE READ-FILE THROW  PAD SWAP TYPE  \ café
CAFE CLOSE-FILE THROW  PRINTED CLOSE-FILE THROW
```

UTF8 puts U+FFFD, the replacement character, in place of each malformed sequence, as Unicode recommends, so one bad byte in a log doesn't stop a program reading the rest of it.
UTF8 STRICT checks the text as the decoders do: READ-FILE leaves the characters before the first bad byte, and the next read leaves -273 with the bad bytes still in the stream, or -39 when the stream ends partway through a character.
A character cut off by a short read waits for the rest of it, under either rule.
The layer decodes from the stream's own buffer and never reads ahead of what it gives, so its positions are the stream's, in bytes, it's a SEEKER only when the stream is, and a program can read a header as text and go on reading the stream itself as bytes:

```forth
S\" size 3\nabc" S>FILE VALUE MESSAGE
MESSAGE UTF8 OPEN-TEXT THROW VALUE HEADER
PAD 80 HEADER READ-LINE THROW DROP  PAD SWAP TYPE  \ size 3
PAD 3 MESSAGE READ-EXACTLY THROW  PAD SWAP TYPE  \ abc
HEADER CLOSE-FILE THROW  MESSAGE CLOSE-FILE THROW
```

A file opened without BIN is the same layer over the file's bytes, which closing it closes too, and so are SLURP-FILE and SPIT-FILE, so text files read as they always have, counting characters as they read and bytes in their positions.
Standard input, output and error are text over bytes too, since pipelines and the terminal expect text, and >BYTES leaves the bytes beneath any text file id, so `STDIN >BYTES SLURP-FID SHA256` hashes what's piped in, as Python's `sys.stdin.buffer` would.
The file id that >BYTES leaves is fileid1's, and lasts until fileid1 is closed, so a program closes only fileid1.
S>FILE and $>FILE carry a string's characters as they are, so they're bytes when the string holds bytes and text that's already decoded when it doesn't, and their positions count characters.
A layer over a stream that gives a character above 255, such as S>FILE of text, throws -12 when it comes to it.
C's `s` type is UTF-8, `ws` is the platform's wide characters, and `b` passes bytes as they are.
>UTF8, >UTF16 and >URL throw -12 for a cell that isn't a character, such as a surrogate or a number above $10FFFF, while TYPE, a UTF8 layer and an HTTP request's body write U+FFFD for one, since output shouldn't fail over a character it can't show, and a UTF8 STRICT layer throws -12 as >UTF8 does.

Data that a program decodes is checked, and text that it reads is checked only when it asks.
A decoder, such as UTF8>, UTF16>, HEX>, BASE64> or URL>, throws -273 for input that's malformed and -39 for input that ends partway through, and its message gives the index where the bad part starts:

```forth
S" 636166c328" HEX> ' UTF8> CATCH . 2DROP  \ -273
S" 636166c3" HEX> ' UTF8> CATCH . 2DROP  \ -39
S" 636166c328" HEX> UTF8>  \ UTF8>: Requires UTF-8, not the malformed character at index 3.
```

-39 means that more data could make the input whole, so a program reading a protocol from a socket waits for more bytes on -39 and gives up on -273.
SLICE, VARINT@ and the words that read numbers from bytes throw -39 too, rather than read past the end of what they were given.
Text read through UTF8 never fails over bad bytes, and text read through UTF8 STRICT fails as the decoders do.

Case and normalization follow Unicode 16, from tables in the binary, so they're the same on every system.
UPPER, LOWER and CASEFOLD use the full mappings, in which one character can become two, as ß becomes SS, and CAPSCOMPARE compares text as CASEFOLD leaves it.
Greek's final sigma, which depends on the letters around it, is left to the program.
>NFC and >NFD put text in Unicode's composed and decomposed forms, so two strings that look the same compare the same.
Ian's Forth leaves out what needs a locale or much larger tables: Turkish and Lithuanian casing, sorting by language, grapheme clusters, and the compatibility forms NFKC and NFKD.

A string holds at most 16,777,216 characters, about 16 MB of ASCII text, and a word that would make a longer one, such as SLURP-FILE, EACH-LINE or $+!, throws -59 with a message that gives the limit.
A string variable holds one character fewer, since it keeps its length in its first cell.
Bigger data is read a line or a block at a time, with EACH-LINE or READ-FILE.

## Every stream reads alike

Every file id keeps the same contract for reading and writing, whatever it carries.
READ-FILE waits until something has arrived, and then leaves what's there, up to u1, so a read of 0 is the end and nothing else is.
A file, a string or a file in a file system has all its data already, so READ-FILE leaves u1 unless it reaches the end, as the standard says, while a socket, a pipe, a serial port, standard input and a file id made in Forth can leave fewer.
READ-EXACTLY waits for all u1, or leaves -39 if the stream ends first, which is what a protocol with a length before each message needs.
READ-LINE ends a line at a line feed, a carriage return or both, and doesn't wait for the character after a carriage return, so a device that ends its lines with one is answered at once.
WRITE-FILE and WRITE-LINE write everything or leave an ior, after which part of it may have gone, and WRITE-LINE writes the line and its end together.
A read or write that waits lets other tasks run, and is where Ctrl+C, TIMEOUT-EXECUTE and KILL stop it.
A READ-LINE or READ-EXACTLY stopped halfway leaves what it had read in the stream for the next read, except on a program's pipe, since stopping a wait for a program kills the program, as [Stopping a wait stops its program](#stopping-a-wait-stops-its-program) says.
A failure keeps the ior of the stream it came from, through every layer above it.
READER, WRITER and CLOSER are what streams share, so a word that moves about in one checks for SEEKER with IMPLEMENTS? first.
READ-WITHIN is READ-FILE with a time limit for the streams that wait on a network, the values of TIMED-READER, and it leaves -292 having used nothing, so a read that runs out of time loses nothing and the next read goes on where it would have.
A file id made in Forth joins them by implementing TIMED-READER, and then READ-SOCKET reads it within SET-SOCKET-TIMEOUT's limit, which is how the net package's TLS sockets and WebSockets get the timeout that sockets have.
One task reads a stream and one writes it at a time, which can be two tasks, as with a socket that one task listens to while another sends.

A layer doesn't take over what it wraps, so closing OPEN-TEXT's or OPEN-GUNZIP's file id closes only the layer, and the stream beneath stays its owner's to close afterwards.
A scope closes them in the right order, since it releases the newest first:

```forth
: DECODED-LINE ( addr u -- )  S>FILE DUP CLOSE-LATER DROP  UTF8 OPEN-TEXT THROW DUP CLOSE-LATER DROP  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE ;
S" 636166c3a90a" HEX> ' DECODED-LINE SCOPE-EXECUTE  \ café
```

FLUSH-FILE on a layer flushes the stream beneath it too, and closing a layer leaves the stream open.
The file ids that a program leaves open are closed newest first when it ends, as a scope's are, whether they're made in C# or in Forth, so a layer that writes, such as OPEN-GZIP or OPEN-BASE64, finishes before the stream beneath it.
The file id of a pipe or a program is only flushed then, since a program that's still open when Ian's Forth ends keeps running on its own.
OPEN-GUNZIP reads the bytes beneath any layer and always gives bytes, so a compressed text file is read through OPEN-TEXT over it.
COPY-FID copies the bytes exactly as they are when both of its file ids carry bytes beneath their text, unless one is a UTF8 STRICT layer, which checks what it copies, and it decodes or encodes only where one end is a string from S>FILE or $>FILE.

The stream adapters are layers too, written in Forth over READER, WRITER, CLOSER and SEEKER, so they work over a file id made in Forth as over a file.
OPEN-LIMIT, OPEN-SLICE, OPEN-CONCAT, OPEN-TEE, OPEN-FANOUT, OPEN-COUNTING and OPEN-BUFFERED each leave a new file id over the ones they're given, which stay open and their owner's, as OPEN-TEXT's does, and each has an -EXECUTE form.
They read only what they're asked for, so a tee or a count holds exactly what its reader has had, while READ-LINE, EACH-LINE and OPEN-TEXT above them read up to a block ahead to find where a line or a character ends, as they do over any stream.
The words that read lines take a file id made in Forth a block at a time, in C# that all of them share, so a chain of adapters costs a call to each method for each block rather than for each character.
OPEN-BUFFERED is the one buffer a program adds, and only where it chooses: a socket or a program's pipe writes each WRITE-FILE as it comes, so that its ior covers what it wrote, and OPEN-BUFFERED refuses a file id that seeks with -21, since a file has a buffer already and a second one only slows it down.
OPEN-HASH is a writer over one of the hashes, in C# beside them, and DIGEST leaves the hash of what it has been given so far.
MEMORY-PIPE joins two tasks through room for u characters, as they are, and its waits are a channel's, so TIMEOUT-EXECUTE, KILL, the fake clock and deadlock detection work on it.
It has no -EXECUTE form, since its two ends usually belong to two tasks, and each closes its own: closing the writing end lets the reader finish, and closing the reading end makes the next write leave -76, as a socket's peer closing does.

A file that other programs read, such as settings, is replaced whole rather than written over.
REPLACE-FILE-EXECUTE writes a new file beside the old one, renames it over the old one when the xt returns, and deletes it if the xt throws, so a reader finds the old file or the new one, never part of either, and a program killed halfway leaves the old one as it was.
REPLACE-FILE is that rename on its own.
On Linux and macOS the rename is a single call to rename(2), which the system carries out in one step, while Windows' MoveFileEx doesn't promise that, and fails while another program has either file open.
Neither copies, so a file on another file system gives -307 rather than a copy that could stop halfway.
A power cut can lose what the system hadn't yet written to the disk, which SYNC-FILE waits for, so the xt syncs the new file before it returns when the file has to survive one.
RENAME-FILE still refuses to replace a file, and SPIT-FILE still writes over one as it goes.

## Paths are text to the file words

The file words take a path as text, and clean it as PATH-CLEAN does before the system sees it, as .NET and Go's filepath.Clean do, so `notes/drafts/..` is `notes` to them whatever drafts is.
A program that RUN starts gets its arguments as they are, and the system follows a link before the `..` after it, so when drafts is a link to a folder elsewhere, the program's `notes/drafts/..` is that folder's parent.
REAL-PATH asks the system instead, link by link, so a path that goes both to the file words and to a program names one place for both once it has been through REAL-PATH.
FULL-PATH, RELATIVE-PATH and PATH-CLEAN work on the text alone, as the file words do, so they never touch the disk and the files don't need to exist.
EACH-PATH doesn't follow links and gives each one as PATH-LINK, so a walk can't loop, or leave the folder it was given.
The other file systems have no links, and refuse a path that starts with / or has .. in it, so a path can't lead out of them.

## Stopping a wait stops its program

A program that RUN, SYSTEM, OPEN-PROGRAM or OPEN-PIPE starts runs beside the task that started it, which waits for it in RUN and SYSTEM, in CLOSE-PIPE, and in the reads and writes on its pipe.
Stopping one of those waits, with Ctrl+C, TIMEOUT-EXECUTE or KILL, kills the program and every program that it started, as SIGKILL does, so a script that a timeout stops leaves nothing running behind it.
RUN and SYSTEM then leave 137 in $?, which is what a shell gives for SIGKILL.
There's no SIGTERM first and a kill after a grace period, as Go's exec.Cmd can do with Cancel and WaitDelay.
STOP-PROGRAM is the polite way instead: it sends SIGTERM to the program alone and doesn't wait, so the program can tidy up while the task waits for it in CLOSE-PIPE, under a TIMEOUT-EXECUTE if the script won't wait long.
A scope or an -EXECUTE word that closes a program after an exception stops it the same way rather than waiting for it, while one that closes it after its word returns waits.
A program that's still open when Ian's Forth ends keeps running on its own.

A pipe reads what its program prints as it comes, into a buffer of about 64 KB for each of its outputs, and the program waits once one is full and unread, as it would writing to a shell's pipe.
So a program that prints more than is read can't fill the memory, and one that prints a lot to both outputs needs each read by a task of its own, as PROGRAM-ERRORS shows.
The limit is lifted while a WRITE-FILE to the program waits, so a script that writes everything before reading anything, as OPEN-PROGRAM's help says it may, can't deadlock with a program that waits for what it printed to be read.
RUN gathers everything the program prints into one string, and kills it once that's more than a string can hold, with exception -59.

A program's standard error is the process's, unless RUN-ERRORS or PIPE-ERRORS keeps it.
Its standard output is the process's too, unless a pipe reads it or the task's output is redirected, as it is under OUTFILE-EXECUTE or >STRING-EXECUTE.
Then Ian's Forth reads what the program prints and passes it on, as text, to the task's output, at each WRITE-FILE to the program and when it's closed, or as SYSTEM waits.
Passing the bytes straight on when nothing is redirected keeps them exactly as the program wrote them, and keeps them in order with what Ian's Forth prints, since Ian's Forth flushes its own output before each write to the program.

## Comments and contracts

A stack comment on your definition documents it.
The checker warns when the comment disagrees with the code, but nothing else acts on it:

```forth
: TWICE ( n -- n )  DUP ;  \ Warning: TWICE says ( n -- n ) but leaves 2 items.
```

Each definition keeps what the checker found, and HELP shows it after the definition, so a stack effect isn't taken for proved:

```forth
HELP TWICE
\ : TWICE ( n -- n )  DUP ;
\ Its stack comment says it leaves 1 item, but its code leaves 2.
```

The checker only counts items, so a comment that agrees with its code has the right number of them, not necessarily the right ones.
The other answers are that a comment agrees, that it couldn't be checked, as when the code uses EXECUTE or the comment uses `i*x`, or that there's no stack comment.
It counts items on the data and floating-point stacks only, so when a comment has a group for another stack, such as `R:`, the answer says that the group couldn't be checked.
Words the checker doesn't look at, such as built-in words, constants and DEFERs, get no answer.

A declaration is different.
The first line of a built-in word's help, a selector's comment, and the types in a C function's declaration are contracts.
They're written in a defined notation, and the interpreter acts on them and checks them.

A contract lists the items a word takes, then `--`, then the items it leaves, with the top of the stack last on each side.
Each item is a kind, or a kind followed by a digit, such as `u1` or `xt2`, when a word takes or leaves more than one of a kind.
Any other name is a plain cell.
Your own comments can use any names, but a built-in word's help uses only kinds, so the same thing always has the same name.

Most kinds are the standard's.
A cell that could be anything is `x`, and two cells that could be anything are `xd`.
A signed number is `n`, a number that's never negative is `+n`, and an unsigned number, such as a count or a length, is `u`.
A double-cell number takes two cells, and it's `d` if it's signed or `ud` if it isn't.
A flag, which is true or false, is `flag`, and a flag that's always true or always false is `true` or `false`.
An `ior` is 0 if something worked, or an exception number if it didn't.
An execution token is `xt`, a name token is `nt`, and a word list is `wid`.
A file id, which reads or writes a stream of bytes, or text over one, is `fileid`, and how to open a file, from R/O, W/O or R/W, is `fam`.
A connection over the network, a pipe and a serial port are all file ids, since they're streams of bytes.

Memory and text have kinds from the standard too.
An address is `addr`, an aligned address is `a-addr`, and a string is `addr u`.
A character is `char`, and a Unicode character, which can take more than one byte in memory, is `xchar`.
Gforth adds `$addr`, the address of a string variable, and the C interface adds `a`, a native address outside Forth's memory.
A task is the `a-addr` that TASK makes, as in the proposal that the task words follow.

The rest are Ian's Forth's own, and most of them are handles for things the interpreter keeps.
A folder that OPEN-DIR opened is a `dirid`, a file system is an `fs`, and a server from CREATE-SERVER or CREATE-UDP-SERVER is a `server`.
A `vector`, a `table`, a `channel` and a `scanner` are what VECTOR, TABLE, CHANNEL and SCANNER make.
JSON read by S>JSON is `json`, and XML read by S>XML is `xml`.
An `interface` is an interface, and a `value` is a value of an implementation of one.
A C library from OPEN-LIB is a `lib`, a color for the terminal is a `color`, and how OPEN-TEXT turns bytes into text, from UTF8, is an `encoding`.
A database that OPEN-DB opened is a `db`, and a statement that PREPARE made from it is a `stmt`.
A registration from FREE-LATER, CLOSE-LATER, DELETE-LATER or EXECUTE-LATER, which HAND-OVER, GIVE and DISMISS take, is a `reg`.

Items on other stacks go in a group of their own after the data stack's.
A floating-point number is `r`, in a group after `F:`, as in `( addr -- ) ( F: -- r )`.
A big integer is `b`, in a group after `B:`, and items on the return stack go in a group after `R:`.
An item in quotes, such as `"name"`, isn't on any stack: it's text that the word reads after it.

A borrowed word whose results depend on whether it succeeded writes them as the standard does, as alternatives separated by `|` that the item on top tells apart, as in DIGIT?'s `( char -- u true | false )` and ?DUP's `( x -- 0 | x x )`.
When the difference is on another stack, the alternatives line up, as in >FLOAT's `( addr u -- true | false ) ( F: -- r | )`.
An IF, WHILE or UNTIL just after one of these words tests the item on top, and the checker follows each alternative from there.
Ian's Forth's own words always leave the same number of items, as the shape of a word above says.

An effect that can't be known from the word alone is written with `i*x` and `j*x`, which stand for any number of items, as in EXECUTE's `( i*x xt -- j*x )`, and the checker doesn't check a definition that uses one.
Neither does it check one that uses a word whose items are counted by a number on the stack, written as a sequence such as GET-ORDER's `( -- widn ... wid1 n )`.

A selector's comment is a contract too, and only its kinds carry meaning.
The selector's value is the last item before the dashes, unless that item is an `xt`, such as `xt` or `xt2`, and then the value is the item below it.
So a selector's comment can call its value station or sensor and nothing changes, while a name such as action is a plain cell.
When the last item after the dashes is an `ior`, the selector leaves an ior rather than throwing when it isn't given a value of its interface.
END-IMPLEMENTATION throws when a method takes or leaves a different number of items from what its selector says, as far as the checker can tell, and each selector checks as it runs that its method left what the contract says.

Interfaces are for what Go's are for, but they differ from Go's in two ways.
An implementation says which interfaces it implements, with IMPLEMENTATION, rather than implementing every interface whose selectors it happens to define.
And Ian's Forth checks them as a program loads and runs, at END-IMPLEMENTATION and in each selector, where Go checks them when it compiles, before a program runs.

## State has an owner

State that two tasks could need different values of at the same time belongs to the task, and the rest belongs to the interpreter.
Only what the system keeps per process belongs to the process: the terminal, the standard streams, the signals, the working directory and the environment variables, which all tasks share.
A task gives the programs that it starts a folder and environment variables of their own with PROGRAM-DIR-EXECUTE and PROGRAM-ENV-EXECUTE, which are set on each program as it starts rather than on the process, so neither Ian's Forth nor another task sees them.

The interpreter holds memory and the dictionary, word lists, the scheduler, interfaces and implementations, packages and the project, the disk and blocks, exception messages and options.
Its subsystems hold the rest of what its tasks share: Testing's counts and coverage, the C interface's callbacks and the last library error, and the net package's cookies.

A task holds what running code needs for itself: its stacks, loops and locals, BASE and its other user variables, PAD and pictured numeric output, and its text interpreter.
It has its own surroundings too, which are its file system and redirected output, its programs' folder and environment, and the socket and connect timeouts.
What a feature is partway through is also the task's: the test it's running, the HTTP headers and form fields it's adding, the HTTP request it's answering, and its log fields.
So is what it last did: what it caught, the last regex match, the last chart it drew, and the last command's status and errno.

A running word holds nothing of its own, since its place, its loops and its locals are on its task's stacks.

A new feature's state goes on the task when two tasks could each be partway through using it, as two tasks can each be building a pictured number, adding log fields, or running a word under OUTFILE-EXECUTE.
Otherwise it belongs to the interpreter, in its feature's subsystem if it has one.
A package's state for each task is in user variables, and CATCH-RESTORES has CATCH put one back when a word fails partway, as the net package has it drop the HTTP headers that a failed word added, and as CATCH drops log fields.
In the code, a task's state is on its Job, in Forth/Tasks/Job.cs, and State.Job is the task that's running, so switching tasks changes that one reference rather than copying the state across.
The stacks, loops and locals, which nearly every word uses, are the exception: they stay on State and are swapped when tasks switch.

A program that a task starts gets the process's working directory and environment, with the task's PROGRAM-DIR-EXECUTE folders and PROGRAM-ENV-EXECUTE variables over them, the innermost last.
It gets the process's standard input and standard error, and its standard output goes where the task's does, as [Stopping a wait stops its program](#stopping-a-wait-stops-its-program) says.
.NET keeps its own copy of the environment, which SETENV and GETENV use and which programs are started with, so C code in the process, whose getenv reads the environment the process started with, doesn't see what SETENV sets.

Each task has a text interpreter of its own, so tasks can interpret text and define words at the same time.
It holds STATE, the input source with >IN and BLK, the search order and the compilation word list, the latest word, and whatever the task is partway through defining or declaring, whether a word, an interface, an implementation or a C library.
STATE, >IN and BLK keep their addresses, and each task's values are put there when it runs, as BASE's are.
A task starts with an empty input source, and a copy of the search order, the compilation word list and the latest word of the task that started it.
A task whose word returns with a definition still open fails with exception -22, as a file that ends inside one does, and a task that fails drops whatever it was defining.

The dictionary and data space stay the interpreter's, since a word that one task defines is there for every task to use.
A definition goes into its word list when its ; runs, so when two tasks define the same name, the one that finished last is the one that's found.
HERE is one pointer, as in other Forths with tasks, so a task shouldn't PAUSE partway through building data with , or ALLOT that another task also builds.
A colon definition is compiled apart from data space, so it isn't affected.

A file or package loads in one task at a time.
A task that REQUIREs or INCLUDEs one that another task is still loading waits, as GET waits for a mutex, so it loads once and both tasks see it, while different files and packages load side by side.

## Tasks take turns

Tasks are cooperative, so nothing else runs between two PAUSEs, and memory they share needs no locks there.
A word that can wait says so in its help, and that's where other tasks run, and where cancelling a task takes effect.
A word that reads a socket or a pipe gives the others a turn even when what it reads has already arrived, once its task has had the turn for 10 milliseconds, so a program that writes without stopping, or a client that sends request after request, can't hold up the rest or keep Ctrl+C, TIMEOUT-EXECUTE and KILL from landing.
It counts time rather than reads or bytes, since a read can be one byte or 64 KB, and 10 milliseconds, the interval at which Go's scheduler takes the turn from a goroutine, is too short for a person to notice and long enough that the switches cost nothing measurable, even for a server answering requests as fast as one connection sends them.
A write that has room lets Ctrl+C, TIMEOUT-EXECUTE and KILL land but keeps the turn, since a task that gave the turn away as it wrote to a socket made the task reading the other end, in the same program, stall for 200 milliseconds or more at a time on Linux.
A task that computes for a long time PAUSEs in its loop, since Ian's Forth never switches tasks partway through a word: switching each time a loop goes round would be cheap, as TIMEOUT-EXECUTE already checks there, but it would end the guarantee that shared memory relies on.

A task started inside TASK-GROUP-EXECUTE belongs to the group, and so do the tasks it starts in turn, and the group doesn't return until they've all ended, as in Go's errgroup and structured concurrency.
When one of them fails, the group cancels the rest and its own word, waits for them, and throws the first exception, so a failure reaches the word that started the work.
A task started outside any group belongs to the program, which waits for it when its file ends, and its failure reaches whoever JOINs it, or else is printed and sets the exit status.
Cancelling a task is an exception, so its cleanup runs.

A task that CONSTRUCT has made hasn't started, and START-TASK makes it running, which it stays while it has the turn or is ready for it.
It's waiting while it waits for something other than its turn, such as MS, a channel, a mutex or JOIN.
Its word then ends in one of three ways: it returns and the task has ended, it throws an exception it doesn't catch and the task has failed and keeps the exception for JOIN, or KILL or MARKER cancels it.
START-TASK can start it again from any of the three, TASK-STATE says which state it's in, and its PAD, pictured numeric output and short-lived strings are given back as each run ends.
What GIVE gave it is released then too, after what its word registered, however the word ended.
A task in memory from ALLOCATE, as EXECUTE-TASK makes, is forgotten when FREE gives the memory back, which FREE refuses while the task is running.

Cancelling throws -299 once, at the task's next wait, or before its word starts if it hasn't had a turn, so a CATCH that keeps going after -299 keeps the task going.
A C function declared BLOCKING can't be stopped partway, so the exception lands when it returns.

Closing a channel wakes every task that waits on it: the ones that receive get what's left and then the end, and the ones that send throw -293.
WAIT-CHANNELS takes the first ready channel in the order it was given, which keeps it predictable at the cost of fairness, since a busy channel listed first can keep the others waiting.

When a program's file ends, Ian's Forth waits for its tasks to end, so a task that never ends, such as a forgotten server, holds the program open.
If every task left is stuck for good, Ian's Forth says what each one waits for and fails, and if the file stops with an exception, it cancels the tasks and waits for their cleanup.
BYE leaves at once from any task, running the main task's scopes but not the other tasks', and a failure that nothing joined makes the exit status 1 unless (BYE) gives one.

Each task is a thread of the operating system, with a baton that lets one of them run at a time, so tasks cost what threads cost, and they use one core between them.
They're for waiting on several things at once, not for computing faster.
On the machine and the one core that Benchmarks/README.md was measured on, starting 1,000 tasks that all wait at once and then waking them takes about 60 milliseconds and 40 MB, and 10,000 take about 3 seconds and 250 MB, since each thread takes longer to make than the one before.
Past that, the operating system's limit on threads decides, which on Linux is the limit on a user's processes and the one that systemd puts on each session, about 37,000 there, and START-TASK throws -59 when it's reached.
So a program can count on thousands of tasks at once, but not tens of thousands, which would need tasks that aren't threads.

## Stopping in order

Ctrl+C, SIGTERM and SIGHUP ask a program to stop, and Ian's Forth turns each of them into exception -28 in the main task, as Ctrl+C has always been at the prompt, at its next loop or wait, or when the C function it's in returns.
So a program that's asked to stop stops as it does for any exception that nothing catches: its tasks are cancelled and their CATCHes and scopes run, then the main task's scopes run, open files are saved, and Ian's Forth leaves.
Being asked to stop isn't an error, so nothing is printed, and once the cleanup is done, Ian's Forth restores the signal's default and raises it again, so the process ends as killed by the signal, as a C program that didn't handle it would.
A shell then shows 128 plus the signal's number, 130, 143 or 129, and one that runs the program in a loop stops at Ctrl+C, which it wouldn't for a program that merely exited with 130.
Windows has no signals to end with, so there the exit status is 130 or 143.
Using -28 means that a program needs nothing new to stop in order, since the scopes that tidy up after an error tidy up after a signal, and CATCH can still tell it from -292 and -299.
At the prompt, Ctrl+C stops what's running and the prompt carries on, and SIGTERM and SIGHUP end the session as BYE does.
A signal that was ignored when Ian's Forth started stays ignored, as nohup and a shell's background jobs expect.

A program that stops in a way of its own takes the signals on a channel from SIGNALS, which gets each signal as its number in place of the exception, so it can stop taking work, tell its tasks, and wait for them with a time limit.
The channel holds one signal, and one that comes while it's full stops the process at once, with the system's default, as a second signal does that comes before the first -28 has landed or while the program is stopping from it, so a program that's stuck can always be stopped from outside.
A -28 that CATCH catches means the program carries on, so the next signal throws -28 again.
A word that takes the channel it stops on, as the weather station's WATCH does, is tested with a CHANNEL that a task sends a number down, rather than with real signals.

A standard output that's a pipe someone has closed, as head closes it, stops a program the same way: printing throws -308, and a program that doesn't catch it, in whichever task, ends without a message by raising SIGPIPE with its default restored, as SIGPIPE ends a program written in C, so a shell shows 141, and on Windows it leaves with 141.
.NET ignores SIGPIPE and its console stream ignores the error, so a program that printed for ever would otherwise never stop.
A closed standard error is still ignored, since there's nowhere left to say anything.

Some cleanups can't run, however a program is written:

- SIGKILL ends the process at once, and the out-of-memory killer, docker and systemd send it once their grace period is over, so they don't wait for cleanup that takes longer.
- A power cut, or a crash in C code, ends the process too.
- A second signal before the first lands, or while the program is stopping from the first, or one while SIGNALS's channel is full, ends it with the system's default, so the releases that haven't run yet don't run.
- BYE and (BYE) leave from any task at once, so the main task's scopes run and files are saved, but the other tasks stop where they are, without their CATCHes or releases.
- A C function takes -28 or a cancel only when it returns, and a task that computes takes them only at its next wait.
- A signal while the main task reads standard input stops the program at once, since that read can't be stopped.
- On Windows, closing the console window gives a program about 5 seconds before Windows ends it.
- A program that a script started and left open keeps running after the script ends.

## Three kinds of time

Ian's Forth keeps three kinds of time apart.
An instant is a moment, the same everywhere, which NOW leaves as Unix time in seconds and UTIME in microseconds, and which S>TIME? and TIME>S read and write as ISO 8601.
A duration is a length of time, which every word that waits or limits takes in milliseconds, as MS, TIMEOUT-EXECUTE, WAIT-CHANNELS, TICKER and ALARM do, and which S>DURATION? and DURATION>S read and write as text such as `5m`.
A date and time in a zone is what a clock on the wall shows, which TIME&DATE leaves and TIME>ZONE-DATE takes an instant apart into, and which ZONE-DATE>TIME turns back into an instant.
Adding seconds to an instant is exact, but adding a day to a date in a zone isn't the same as adding 86,400 seconds when the clocks change, which is why the three are kept apart.
So a day or a month is added to the date in its zone, with a part past its range carried over into the next, as Go's time.Date does, and the date is turned back into an instant afterwards.
A time that the clocks skip moves forward by as much as they went forward, and a time that they repeat is the earlier of the two, as Java's ZonedDateTime and JavaScript's Temporal choose by default, so every date and time in a zone means exactly one instant, and no word fails or asks which one is meant.

Instants read the wall clock, which the system can set back or forward, and measuring and waiting read a monotonic clock, which only goes forward, so changing the system's clock doesn't upset a timer.
NOW, UTIME, TIME&DATE, the time at the start of a log line and the time inside UUID7 read the wall clock, and COUNTER, TIMER, MS, TIMEOUT-EXECUTE, WAIT-CHANNELS's limit, TICKER and ALARM read the monotonic one.
A ticker keeps to the schedule it started with, so its ticks don't drift, and it drops a tick that its task wasn't ready for, as Go's time.Ticker does.
Tickers and alarms are channels whose due ticks are worked out whenever a task looks at them, so they cost what a channel costs, with no thread of their own.

FAKE-CLOCK-EXECUTE gives a word, and every task under it, a clock of their own, which all of those readings go through, so a test controls time without the code it tests taking a clock as an argument.
The fake clock stands still while they compute, and jumps to the next time one of them waits for once they all wait, none of them on the outside world, and every other task has had a turn, as Go's testing/synctest does.
Waits on the outside world, such as sockets, programs, serial ports, keys and BLOCKING C functions, take their real time, since a fake clock can't make the world answer sooner, and so do file times, BENCH, PROFILE and the timings of --test.
REAL-COUNTER reads the real clock under it, and the limits on network waits count real time, from SET-SOCKET-TIMEOUT, SET-CONNECT-TIMEOUT and READ-WITHIN to the net package's HTTP-TIMEOUT, so they still run out while the fake clock stands still.
A TIMEOUT-EXECUTE around FAKE-CLOCK-EXECUTE keeps to the real clock, so it still stops a test that never ends.

A deadline belongs to the task, so a TIMEOUT-EXECUTE inside another ends at the earlier of the two.
Around a task group, a deadline that passes cancels the group's tasks, but a task only stops at a wait, so one that computes without ever waiting keeps the group, and the deadline, waiting until it does, which is the cost of tasks that take turns.
A task started inside TIMEOUT-EXECUTE but outside any group belongs to the program, so the deadline doesn't reach it.
A scope's releases run with the deadline lifted, so one that loops, waits or calls C to close a port or give back memory finishes even once the time is up, and the -292 goes on after it, while one that never finishes holds the deadline up, as a group's task that never waits does.

## Packages load the same everywhere

The same Ian's Forth, project file, lock file and package contents give the same definitions, whatever the program did before it loaded them.
A package compiles against the built-in words and the packages it requires, not against what the program has defined, even when other tasks define words while it loads, and its words go in a word list of its own, so a clash between two packages is a warning rather than a quiet change of meaning.

A name means a package only through the project file that uses it: a program can REQUIRE only what its project file names with DEPENDS, a package only what its own names, and a name never finds a file in a package's place.
Only REQUIRE and REQUIRED know about packages: REQUIRE with a plain name means a package, while INCLUDE and INCLUDED always mean a file, as the standard has them.
A package's identity is its repository's URL, so it lands in a folder named for the repository, and two packages can each give the same short name to a different one.
project.lock records a hash of each package's files, which REQUIRE checks the first time it loads a package, and --build and `--get --check` check for every package, so an edited or incomplete packages folder is noticed, with no network needed.
Outside a project, your own packages folder works the same way.

A package is code you trust, as a library is in any language.
Loading one isn't a sandbox.

## Layers

Every word set belongs to one of four layers, which say what a program can count on.

The **core language** is the standard's word sets, with quotations, interfaces and tasks: Stack, Arithmetic, Memory, Output, Compiler, Input source, Strings, Double-cell numbers, Floating point, Structures, Interfaces, Word lists, Tools, Files, Blocks, Keyboard and Tasks.

The **standard library** is what most applications need beyond the language.
Its sets are Directories and paths, File systems, Terminal, System, Options, Logging, Project files, Text, Regular expressions, Scanner, Collections, Statistics, Random numbers, Dates and times, JSON, XML, Data formats, Hashes and checksums, Compression and archives, Big integers, Pictures, Templates, Testing, C libraries, Networking and Databases.

The **official packages** ship with Ian's Forth for work that fewer programs do, such as Turtle graphics, HTTP requests, Serial ports, SQLite and the stream test kit.
Each is Forth source in Packages/, written as anyone's package is, which the binary carries and REQUIRE loads with no DEPENDS line, and only these need REQUIRE.
A set that binds a device or a C library of the system's, as Serial ports, HTTP requests and SQLite do, is a package over the C interface, and an official one binds only what the system has, so it needs nothing installed.
HTTP requests and SQLite are the exceptions, since libcurl and libsqlite3 aren't on Debian's and Ubuntu's container images, so there REQUIRE net and REQUIRE sqlite say how to install them rather than the binary carrying its own.
The common statistics words stay in the standard library, and anything more advanced would be a package.

**Everyone else's packages** are for specialized domains, such as a binding for one web service's API or one instrument's protocol.

All but the last layer ship in the one binary.
Since everyone else's packages are for specialized domains, a facility that most applications need belongs in one of the first three.
A database is one, which is why Databases is in the standard library, with SQLite's driver an official package.

Ian's Forth implements its standard library in Forth wherever Forth can express it simply, correctly and efficiently.
A word is written in C# when it reaches the system or a .NET library, when it's part of the core language, or when measurements show that it gains materially from it, as tight loops over every item do.
When something is hard to write in Forth, that's a reason to look for a missing word that would help everyone's libraries, before it's a reason to write C#.
`?REGION` and FORMAT's `%r` came from moving the statistics words.

The language that a built-in word is written in is an internal detail.
Changing it doesn't change the word's contract, errors, resource lifetimes, behavior among tasks, effect on the program's own memory, or help.
HELP, LOCATE, the reference and packages see a word written in Forth as they see any other built-in word, and SEE shows its Forth.

The libraries load when the interpreter starts, before any of the program's code, in an order that's written down in one place.
Each one has a private word list and sees only the built-in words and the libraries before it, so nothing that a program or a package defines changes what a library does.
What they reserve in memory lies below the program's, where neither ALLOT nor MARKER can give it back, so HERE moves only when the program moves it.
A library that fails to load, or that leaves something behind such as an item on a stack or a changed BASE, stops the interpreter from starting.

Whether a word is fast enough in Forth is judged by measuring it in realistic programs.
More than 2× slower than its C#, or a large difference in time whatever the ratio, is a reason to look closer, but a cheap word that runs rarely can stay in Forth.
Statistics is written that way: FMEAN, FMEDIAN and FPERCENTILE are Forth, over FSUM and FSORT, which stay C#.

Each set that stays C# has a reason.
The core language is what the rest is written in.
Directories and paths, File systems, Terminal, System, Dates and times, C libraries and Networking reach the system.
Databases declares DATABASE and STATEMENT, which are built-in interfaces so that the language server and `--check` know their selectors, and a library written in Forth can't declare those.
TIMED-READER is built in for the same reason, and because the built-in sockets are values of it.
Regular expressions and Scanner use .NET's regex engine, Big integers uses .NET's BigInteger, and Text uses Unicode's tables for case, normalization and widths.
JSON, XML, Data formats, Hashes and checksums, and Compression and archives loop over every byte or character, as FSUM, FSTDDEV and FSORT loop over every number and most of Collections over every item.
Project files and Testing serve parts of `ians-forth` that are C#, since REQUIRE and `--get` read project files and `--test` counts the tests.
RANDOM and FRANDOM are the generator that the other random words build on.
Pictures' charts were measured as a package written in Forth, and most of their words were about 3× to 22× slower a call than their C#, since drawing a graph and counting a histogram's parts loop over every number.
Making them fast enough would have taken three or four primitives made only for charts, so they stay C#.
Collections' words that run a word on each item were measured in Forth too: a Forth loop that runs a word on each item of a vector was about 3× to 4× slower a call than the same loop in C#, and grouping a vector into a table, or combining two tables' keys, 1.6× to 7.6× slower, so they stay C#.

Nothing needs the rest to be C#, so they're candidates for Forth: Options, Logging and Templates, the other random words, and Collections' REVERSE, BINARY-SEARCH, INSERT-NTH, REMOVE-NTH and heap words.
Turtle graphics is written that way, as a package over Pictures' BRAILLE-LINES and STROKE, which stay C# since they loop over every dot and every pixel.
Serial ports moved from C# to a package over the C interface, with one binding of libc's termios and poll for Linux and macOS, whose constants ENVIRONMENT? PLATFORM chooses, and one of kernel32's comm functions for Windows.
Over a pair of pseudo-terminals, a line there and back takes as long as it did in C#, and a stream of lines or bytes takes 1.4× to 2.5× as long, which still moves megabytes a second, far more than a serial line carries.
HTTP moved from C# to a package too, over libcurl on Linux and macOS and WinHTTP on Windows, which took .NET's HTTP client and TLS out of the binary, about 3.2 MB of it, while the sockets and servers stayed built in.
The HTTP words kept their names, stack effects and throw codes, and stay in the NET word list beside the sockets, so a program that used them adds only REQUIRE net.
HTTP-SERVE, the HTTP server, is built in over the sockets, since it needs nothing from the system, so it speaks plain HTTP, and a site that needs HTTPS runs behind a server such as Caddy, which gets and renews its certificate.
TLS for the connections a program makes is in the net package with HTTP, since it needs the same system libraries: OPEN-TLS-SOCKET goes through libcurl on Linux and macOS and Schannel on Windows, and servers have none.
WebSockets are the package's own framing in Forth, over OPEN-SOCKET and OPEN-TLS-SOCKET, so they work the same on every platform and with whichever libcurl the system has.

## Code runs with your authority

A program runs with your authority, and so does every package it loads.
It can read and write your files, run other programs, use the network and read the environment, as any program you run can.

Forth's memory words reach only Ian's Forth's own memory, and an address outside it throws.
The C interface reaches the whole process, so a wrong declaration or a bad pointer there can crash it.

What isn't trusted is data from outside, such as files, sockets, web pages and archives.
The words that read it limit how much a document can make them do, and they're tested with random and damaged input.

Inspecting a program isn't running it, and an incomplete answer is better than one that runs your code.
Tools read a program without running any of it: the editor's language server, `ians-forth --check`, the formatter, the site's highlighter, `ians-forth --get`, and the MCP server's tools other than `run_tests` and `run_code`.
To learn what a program declares, the language server and `--check` run some of Ian's Forth's own words: the declaring words, such as CONSTANT, VARIABLE, CREATE, BEGIN-STRUCTURE, VOCABULARY and C-FUNCTION, and the stack, arithmetic, comparison and string words that work out the numbers they're given.
They decide by which word it is, never by its name or its source, so a word of your own named CONSTANT, or a synonym for one, gains nothing.
Your definitions, your immediate words, DOES> actions, deferred words, callbacks and C functions never run, and C-FUNCTION records a function's name and types without looking for it.
What only running would tell, such as a constant made from one of your words, they show as unknown rather than guess.
A flag they can work out chooses one branch of an `[IF]`, as loading would, and a flag that only running would tell, or that depends on the platform, has each of its branches checked, and laid out by the formatter, as if it were taken.
In a branch for another platform, a word they can't find isn't reported, since that platform might have it, and the definition it's in goes unchecked from there.

The language server and `--check` read only the files in the project's folder, which holds its packages, or for a file outside a project, its own folder and your own packages folder, and an INCLUDE of a file anywhere else is a warning rather than read.
A check has a budget, so a huge file or one nested without end stops with a note rather than keeping the editor busy, and the editor can cancel one.
Inside these tools, the words that write files, run programs, use the network, load or call C libraries, or start tasks refuse as well, as a second fence in case one of Ian's Forth's own words reaches them.
`--get` reads project files with only the project words, so a project file can't run code, and it fetches packages without loading them.
Running code is always something you ask for.

Code that a coding agent wrote is code you run with your authority, like any other, and so is code that it runs with the MCP server's `run_tests` and `run_code`, which tell its client that they can change anything.
Nothing in Ian's Forth limits what a program can do, so run code you haven't read where a mistake can't reach what matters, such as in a container or as another user.

There's no sandbox, no restricted mode for running a program, and no set of words that's safe to hand to code you don't trust.
The second fence in the tools isn't one, since they never run your code in the first place, and leaving words out wouldn't make one while the memory words and the C interface are there.

Each release has a file named SHA256SUMS that lists the SHA-256 checksum of every other file in it, and the install scripts check what they download against it before installing anything.
A checksum shows that a download is whole but not who built it, so GitHub also attests where each release's files, and the binaries inside its archives, were built, and `gh attestation verify` shows the commit and the workflow.
The [install page](Install.md) shows how to check both, and [SECURITY.md](https://github.com/IanWold/Forth/blob/main/SECURITY.md) says how to report a problem privately and which releases get fixes.

## Interpreters in a .NET program

Ian's Forth is a .NET library as well as a program, so a program written in C#, its host, can run Forth inside it, as the [guide to embedding](Embedding.md) shows.
The host's API is the seven types in the Forth.Embedding namespace: Interpreter, InterpreterOptions, Stacks, Xt, ForthError, ForthException and ErrorCodes.
Every other type is internal, and a test checks that nothing else is public, so a host, the weather alerts in Examples included, can use only what the API offers.
The API's types and members have XML doc comments, which a host's editor shows, and they're the reference for each member.
A host refers to the project in this repository, and the ians-forth binary is the same whether or not anything embeds it.

Interpreters share nothing.
Each has every built-in word, and its own dictionary, memory, stacks, files, tasks and exception codes, so two in one process behave as two runs of ians-forth would.
What they share is what the process holds, as [State has an owner](#state-has-an-owner) says: the terminal, the working directory and the environment variables, along with the C libraries that the C interface has loaded and the slots that its callbacks take.
An xt belongs to the interpreter it came from, and another one refuses it with ArgumentException.
Numbers, case and comparisons don't depend on the host's culture.
An interpreter writes and reads where its InterpreterOptions say, which is the console unless the host gives it writers and a reader of its own.

A call runs on the thread that makes it, one call at a time.
Evaluate, Include, Execute and AwaitTasks run the main task on the calling thread, and return when it's done.
There's no asynchronous form of a call, by design, so a host with a user interface, or a server, makes its calls from a worker thread.
Any thread may make a call, but a call while another is running throws InvalidOperationException, and so do Stacks, Find, Define and Exception from another thread meanwhile.
Inside a call, a word written in C# runs on the thread of the task that runs it, with that task's stacks.
It can run another word on them with Stacks.Execute, and it can call another interpreter, but a call into its own throws InvalidOperationException, which fails the word with -21.
Between calls, the stacks are the main task's, so a host pushes a word's arguments, runs it and pops its results.

A program's tasks take turns only during a call, when the main task waits or PAUSEs, and in AwaitTasks.
Between calls they're paused, and AwaitTasks lets them run until every one has ended, as the end of a file does for ians-forth, or returns -261 when each is waiting for another.
A task's failure that nothing joins is written to InterpreterOptions.Errors and then passed to TaskFailed, which runs on the failing task's thread while the other tasks wait, so it mustn't call back into the interpreter.

A call returns what the program did, and throws only for a mistake in the host.
Evaluate, Include, Execute and AwaitTasks return null when the Forth succeeds, and a ForthError when it fails, which holds what ians-forth would print for the same error: its code, its message and its lines, the file, line and column of an error in a file the program included, and the task's name for a task's failure.
After an error, the stacks are emptied and the user variables that CATCH-RESTORES registered go back to what they were before the call, as they are at the prompt.
A wrong argument, a call at the wrong time or from the wrong thread, and any use after Dispose throw ArgumentException, InvalidOperationException or ObjectDisposedException.
A failing program is an ordinary result for its host, not an exceptional one, so it's returned rather than thrown, and a host that wants to stop checks the error and throws.
A word written in C# fails by throwing ForthException, which works as THROW does, so CATCH catches it with its code, from Interpreter.Exception or ErrorCodes.
Any other .NET exception from one fails the word with -21 and keeps the exception in ForthError.Exception, apart from OutOfMemoryException, which is -59.
Stacks throws ForthException when a value is missing or isn't what was asked for, so a C# word can let it through as its own error.

Cancelling lands once.
Cancel, from any thread, and a call's CancellationToken make the running call fail with -28 at its next loop or wait, as Ctrl+C does for ians-forth, and CATCH can catch it.
Cancel does nothing when no call is running, each call starts without an interrupt left over from before, and a call given a token that's already cancelled returns -28 without running.
A C# word defined with waits set can wait with Stacks.Wait while other tasks take turns, and a cancel ends the wait with its error and cancels the token that the work was given.
Stacks.Wait from any other C# word throws InvalidOperationException.
A C# word that computes, or a C function, can't be stopped partway, so a cancel lands when it returns.

Dispose is the hard stop.
From any thread, it ends the running call, which returns -28 with the message "The interpreter was disposed.", and cancels the program's tasks as KILL does, so their cleanup runs.
A task still running after half of InterpreterOptions.DisposeTimeout ends without its CATCHes running.
Then Dispose runs the main task's releases, such as what FREE-LATER registered, and closes every file the program opened.
It gives back the program's C callbacks too, as the end of a program does in ians-forth, and a C function that calls one of them later gets 0 back and throws -305 in whichever interpreter called it, as it does for a callback whose word MARKER forgot.
It returns within DisposeTimeout, five seconds unless the host sets another, and a task inside a C# word or a C function ends when that returns.
After Dispose, every call throws ObjectDisposedException.
An interpreter has no finalizer, and each task is a thread, so one that's dropped without Dispose keeps the threads of its paused tasks and the slots of its C callbacks, and a host disposes every interpreter it makes.
BYE ends the program from any task: the call that ran it returns null, ExitStatus holds its status, and the interpreter takes no more calls.

Values cross between C# and Forth as copies, and each says how long it lasts, by the rules of [Who owns what](#who-owns-what).
A number or a flag is copied.
A string that the host pushes between calls is copied into the interpreter's memory and lasts until the next call returns, however many the host pushes, and using it after that throws -9.
A string that a C# word pushes is that word's short-lived result, and Define writes the lifetime sentence into the help of a C# word whose stack effect leaves a string.
PopString copies the text out, so the .NET string is the host's.
An xt lasts until MARKER forgets its word or the interpreter is disposed, and it keeps the word it was found as, so a later definition of the same name doesn't change what it runs.
Running one whose word MARKER has forgotten returns -305, as using it in Forth throws.
A ForthError is a copy, which the host may keep after the interpreter is gone.
An address on a stack means something only in its own interpreter's memory, and follows that memory's rules.

An embedded interpreter runs with its host's authority, as the section before says, so it's for code the host trusts, and it's no sandbox for code it doesn't.

## Data from outside can be wrong

The standard library treats data from outside the program as possibly malformed, whether it comes from a file, a socket, a download or an archive, since it can be damaged, cut short, or made to cause trouble.
Each format states its limits and its failures in its words' help: how deep it nests, how much it reads and makes, how many entries it holds, and which exception each failure throws, with where the trouble starts.
Input that ends partway through is told apart from input that's malformed, as -39 is from -273 for the decoders, so a program reading from a socket knows whether to wait for more.
Neither leaves an unhandled .NET error, a hang, memory still allocated, or half a result.

A length, an offset or a count that the input gives is checked against what's really there, and against the format's limit, before anything is allocated or sliced, so a header can't make a word allocate gigabytes or read past the end.
Anything that would reach outside the input does nothing unless the program asks for it.
XML skips a DOCTYPE, so it expands no entities and fetches nothing, and nothing extracts an archive to disk by its entries' names.
If a word ever does, it will keep each entry inside the folder it's given.
The limits that a program might need to change are settings, and the rest are fixed.

The limits are these, and each is in the help of the words it applies to.
JSON nests up to 1,000 deep, and JSON@ and JSONF@ refuse a number written with more than 4,300 digits, as Python does, since working out what it stands for takes seconds.
XML nests up to 1,000 deep, with up to 10,000 attributes on an element, EACH-XML-ELEMENT keeps an element of up to 16,777,216 characters, as much as a string holds, and a CSV row holds up to 65,536 fields.
A zip file lists up to 1,000,000 files in up to 64 MiB, a tar file read as a file system holds up to 1,000,000 entries, and the names in either, with the folders they lead through, come to at most 67,108,864 characters.
A gzip header's name or comment and a tar file's long name or extended header are up to 1 MiB each.
B**MOD takes numbers of up to 65,536 bits, PARSE-SETTINGS reads a settings file of up to 1 MiB, and SLURP-FILE refuses a file of more than 64 MiB before reading any of it, since it could never fit in a string.
PBKDF2-SHA256 takes from 1 to 10,000,000 rounds, which is about four seconds at most.
The language server and the MCP server read a message of up to 64 MiB, and skip a bigger one without keeping it.
HTTP-SERVE reads a request's line and headers of up to 1 MB together, answering 431 past that, and closes a connection that waits 5 seconds for its next request, or whose client takes nothing of an answer for 10 seconds.
It answers 408 to a request whose line and headers haven't all arrived 10 seconds after their first byte, or whose body goes 5 seconds without a byte, so a client can't hold a connection, and the task that answers it, by sending slowly or by not reading.
It answers up to 256 connections at once, and 503 to one more, or to one that the system won't make a thread for, so a crowd can't stop it serving.
Its lines have to end with CR LF, and a folded header, a space before a header's colon, a control character, two Content-Lengths, or a Content-Length with a Transfer-Encoding get 400, so a proxy in front of it can't read a request as a different one.
A request whose path has . or .. segments or repeated slashes once it's decoded gets 301 to the cleaned path, and one with a NUL, a backslash, or a .. that climbs above the top gets 400, so REQUEST-PATH never has them, and a \ can't act as a folder's separator on Windows.
A multipart form has a boundary of up to 70 characters, up to 1,000 parts and up to 16 KB of headers in each, with 400 or 413 past them.
The net package's HTTP words take an answer's headers of up to 307,200 bytes in all, in up to 5,000 lines of less than 102,400 bytes each, which are libcurl's own limits, and follow up to 50 redirects, throwing -274 past any of them on every platform.
A redirect to another server, port or scheme leaves behind the Authorization, Proxy-Authorization, Cookie and Host headers that HTTP-HEADER added, and one from https:// has to go to https://, so the package follows redirects itself rather than leave it to libcurl or WinHTTP, which differ.
The words that keep the answer in a string refuse one of more than HTTP-LIMIT bytes after decompression, 16 MiB unless the program changes it, with -59, and before reading any of it when its Content-Length says so, while HTTP-SAVE writes through a new file that it renames over the old one only once the whole answer has arrived.
A regex stops after REGEX-TIMEOUT milliseconds of matching, 5,000 unless the program changes it, and HTTP-SERVE answers 413 to a request body of more than REQUEST-LIMIT bytes, 1 MiB unless the program changes it, which with HTTP-LIMIT makes those the three limits here that are settings.
A word that can run long within its limits, as B**MOD can above 8,192 bits, PBKDF2-SHA256 can with many rounds and the tar readers can on a big file, stops for TIMEOUT-EXECUTE and Ctrl+C partway through.
So does a word that reads a stream with no end, which needs no limit of its own: OPEN-GUNZIP's file, COPY-FID and the words that read JSON, XML, CSV, lines and tar entries as they go, even when the stream always has more ready and never makes them wait.

Each format has a corpus in Forth.Tests/Programs/untrusted, of valid files, malformed ones and ones at the limits, and untrustedtest.fth checks the code and the place each one gives.
HTTP answers are in its http folder, which a task in untrustedtest.fth serves byte for byte, along with the answers at each limit, which it makes as it goes, so the corpus checks libcurl and WinHTTP alike on every platform that CI runs.
HTTP requests are in its requests folder, which untrustedtest.fth sends to HTTP-SERVE whole, split in two at every byte and cut short at every byte, along with the requests at each limit, and damaged copies of the valid ones may get only 400, 413, 431, 501 and 505 besides the answers that valid requests get.
It also cuts every valid file short at every length, and runs thousands of damaged copies of them, and only the format's own codes may come back, with nothing left allocated or open.
A reader that streams gets the same damaged copies a few characters at a time, and has to give the code that the format's whole-string reader gives, with -39 for input that ends early where that reader can't tell, and each one reads a stream that never ends until TIMEOUT-EXECUTE stops it, and one that never ends and is slow until KILL ends its task.
FUZZ_SEED and FUZZ_ROUNDS change how it damages them, and an input that the run catches doing something else is kept in the format's found folder once it's fixed.

## Security code is checked as if someone else maintained it

Code whose mistakes are security problems is either maintained elsewhere, by people who specialize in it, or verified as rigorously as if it were.
Encryption and signatures come from libsodium, through the crypto package, and HTTPS and OPEN-TLS-SOCKET use the system's TLS through the net package, over libcurl on Linux and macOS and WinHTTP and Schannel on Windows, which trust the certificates the system does.
The WebSocket framing above them is the package's own, and its tests send it frames that break the protocol, which it refuses.

The hashes, HMAC and PBKDF2 are Ian's Forth's own code, and the tests check them on every platform that Ian's Forth ships for, against NIST's and Wycheproof's published vectors, the RFCs' examples, and .NET's results for random inputs.
They stay Ian's Forth's own, as Go, Java and Zig keep theirs, for three reasons.
They're fixed algorithms with no parsing in them, so a system library's stream of fixes rarely touches them, and the code is short, memory-safe, and takes the same time whatever the data.
.NET's would add about a millisecond to every run that hashes, which includes every project with packages, since REQUIRE checks the lock file's hashes.
And on Linux, .NET's would make libssl something a built-in word needs from the system, and without it the process ends before any CATCH sees why.

The cost is speed on large inputs on x64, where OpenSSL uses the processor's SHA instructions and runs up to seven times faster, though below a few hundred kilobytes in a run, Ian's Forth's code finishes before OpenSSL would have loaded.
PBKDF2 is where speed is part of security, since slower code affords fewer rounds in the same time, so PBKDF2-SHA256 is for the formats that already use it, and new passwords go to the crypto package's Argon2id.
As .NET exposes the processor's SHA instructions, Ian's Forth's own code uses them, with the plain code kept and tested beside each one.
So far .NET has them only on Arm64, for SHA-1 and SHA-256, which use them whenever the processor has them, as every Apple silicon Mac does, and HMAC and PBKDF2 use them through those two.

## Everything explains itself

Every word has help, with examples that the tests run, and HELP, `ians-forth --help` and the [reference](https://ian.wold.guru/Forth/reference.html) show the same text.
An error says what went wrong and what to do about it, and warnings catch likely mistakes.
Every feature has a guide whose examples run too.
How the guides, the tutorials and the help are written, so that they keep doing this, is in the Docs section of [CONTRIBUTING.md](https://github.com/IanWold/Forth/blob/main/CONTRIBUTING.md#docs).

A word is done when its contract, its help, its examples and its tests agree.

## One binary, plain C#, measured

Ian's Forth is one file, with nothing else to install.
It's built with Native AOT from straightforward C#, with few dependencies.
It's tested only through Forth programs, the prompt and the binary.

Every change is measured for size and speed, and nothing is optimized without a measurement that says it's worth it.

## Compatibility

Before version 1.0, a change that breaks programs is allowed when it makes the language more consistent.
The release notes list each one, with what to write instead.

From 1.0, the core language and the standard library follow [semantic versioning](https://semver.org).
A word's name, stack effect and meaning hold within a major version.
A word on its way out warns for one minor version before it goes.

A program or package says which version it needs with IANS-FORTH in its project file, and REQUIRE stops with an error when the running Ian's Forth is older.

## Adding a word

Before a word or a facility goes in, it should answer these questions:
- What problem does it solve for a program?
- What do the standard, Gforth and Ian's Forth already have for it?
- Why won't composing existing words, or a package, do?
- Which layer is it in? That follows from whether most applications need it, or it serves a specialized domain.
- What's its stack effect, who owns what it leaves, how does it fail, and does it wait?
- What are its limits, how does it behave on each operating system, and does it work on text or on bytes?
- What are its help, its guide and its tests?
- What's an example of it working with another facility?

## Where Ian's Forth doesn't follow these yet

These principles are how Ian's Forth will work by version 1.0, and the work towards it shortens this list:
- Most of the words that could be written in Forth are still C#, and every word set is in the binary whatever its layer.
- A callback that MARKER or the end of its interpreter gave back keeps its slot only until every slot of its kind is in use, so a C function that still holds one after that runs whichever callback took the slot instead.

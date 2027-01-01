This page describes the language as Ian's Forth has it: how text is read and compiled, what a number looks like, characters and strings, memory, the stacks, word lists, defining words, control structures, execution tokens, quotations, locals and exceptions, the notation of stack effects, and the limits. It's for checking how something works rather than for learning it, which the [tutorial](Tutorial.md) is for. Ian's Forth follows the [2012 Forth Standard](https://forth-standard.org/standard/usage), and [Standard Conformance](Conformance.md) lists every choice that the standard leaves to each system.

## Text interpretation

The text interpreter reads its input a word at a time. A word is any run of characters other than spaces, and a tab, a line break, or any other control character counts as a space. It looks each word up in the search order, the first word list first, and runs the definition it finds, or adds it to the definition being compiled.

A word that isn't found is read as a number, as [Numbers](#numbers) describes, and left on the stack, or compiled as a literal. One that isn't a number either throws -13, as [Errors](Errors.md#-13-undefined-word) explains. Since the search comes first, a definition whose name looks like a number is found in place of the number.

Names ignore case, with Unicode's simple case folding, which turns one character into one character, so `dup` is `DUP` and `café` is `CAFÉ`, while `straße` and `STRASSE` stay different. Ian's Forth's own words are stored in lowercase, so `words`, `see`, the help and messages show them that way, however a program writes them. A word of the program's own is shown as it was defined:

```forth
: GREET ( -- )  ." Hello" ;
greet  \ Hello
s" greet" find-name name>string type  \ GREET
s" DUP" find-name name>string type  \ dup
```

`:` starts compiling a definition, and `;` ends it. Inside a definition, `[` goes back to interpreting and `]` carries on compiling, and an immediate word runs even while compiling, which is how `IF` and `."` do their work. `STATE` holds 0 while interpreting and -1 while compiling. A definition is found only once its `;` has run, so a word can use an older word with the same name, and `RECURSE` calls the definition being compiled. Defining a word with the name of a built-in word warns that it replaces it, words compiled before keep the old one, and the built-in immediate words, such as `IF` and `;`, can't be redefined at all.

## The input source

The text interpreter reads from one input source at a time: a line typed at the prompt, a line of a file, a string that `EVALUATE` runs, or a block that `LOAD` runs. `SOURCE` leaves the text being read, and `>IN` how far through it the interpreter is. `SOURCE-ID` is 0 for the prompt and standard input, -1 for `EVALUATE`, and the file id for a file, and `BLK` is the block's number while a block is being loaded, and 0 otherwise.

A file is read a line at a time, as UTF-8 text, and a line ends at a line feed, a carriage return and a line feed, or a carriage return on its own. A line has no length limit of its own. A first line that starts with `#!` is skipped, so a file can start with `#!/usr/bin/env ians-forth` and run as a command.

`INCLUDE` and `INCLUDED` run a file each time they're used, and `REQUIRE` and `REQUIRED` run it only the first time. A path that isn't full is looked for beside the file that's loading, and then in the current folder, so a program can load its own files from wherever it's run. `REQUIRE` with the name of a package loads the package instead, as [Where REQUIRE looks](Projects.md#where-require-looks) says. An error in a file closes it, and reading carries on from the source that included it, where the error goes on.

`\` makes the rest of the line a comment, and `(` makes a comment that ends at the next `)`, which in a file can be on a later line. A file that ends before the `)` throws -39. `\G` makes the rest of the line part of the help of the definition just before it, which `HELP` shows, as [Projects and packages](Projects.md#help-for-a-packages-words) describes.

## Numbers

A number is digits in the base that `BASE` holds, which is 10 at the start, with a `-` in front for a negative one. Digits past 9 are letters, `A` for 10 up to `Z` for 35, in either case, and `BASE` can be from 2 to 36. In any other base, no number is read, and printing one throws -24. `HEX`, `DECIMAL` and `BASE !` change it:

```forth
HEX FF .  DECIMAL  \ FF
```

A prefix reads one number in a base of its own, whatever `BASE` holds: `#` for decimal, `$` for hexadecimal and `%` for binary, with a `-` after the prefix for a negative number, as in `$-FF`. A character between two `'`s is that character's code, which is a Unicode character's number:

```forth
$FF .  #10 .  %101 .  'a' .  \ 255 10 5 97
'é' .  #-12 .  \ 233 -12
```

Other languages' forms aren't numbers here, so `0x10`, `+5`, `1,000` and `1_000` all throw -13.

A number with a point in it is a double-cell number, which takes two cells on the stack. The points are left out wherever they are, so `1.5` is fifteen and `1.` is one:

```forth
1.5 .S 2DROP  \ <2> 15 0
```

A number with an exponent, after an `E` or an `e`, is a floating-point number, which goes on the floating-point stack. It needs a digit before the point or the exponent, and it's read only while `BASE` is decimal, since in another base `1E` is a number in that base:

```forth
1.5E F.  1E3 F.  -2.5e-3 F.  \ 1.5 1000. -0.0025
```

A number up to 18,446,744,073,709,551,615 fits in a cell, and one above 9,223,372,036,854,775,807 is read as the unsigned number, which prints as a negative one. A bigger number isn't read, so it throws -13, and a double-cell number can be up to 128 bits.

## Arithmetic

A cell is 64 bits, and a number in one is two's complement, so a signed number is from -9,223,372,036,854,775,808 to 9,223,372,036,854,775,807, and an unsigned one from 0 to 18,446,744,073,709,551,615. A double-cell number is 128 bits, in two cells with the more significant one on top. Arithmetic that goes past the largest number wraps around to the smallest rather than failing:

```forth
9223372036854775807 1+ .  \ -9223372036854775808
```

Division rounds toward zero, so the remainder has the sign of the number divided. `FM/MOD` rounds down instead, and `SM/REM` toward zero:

```forth
-7 2 / .  -7 2 MOD .  \ -3 -1
```

Dividing by zero throws -10, and a quotient of `UM/MOD`, `FM/MOD` or `SM/REM` that doesn't fit in a cell throws -11. A flag is -1 for true, which is every bit set, and 0 for false, and a word that takes a flag takes any number other than 0 as true.

Floating-point numbers are IEEE 754's 64-bit ones, with 15 or 16 significant digits, kept on a stack of their own. Results are rounded to the nearest, a result too big is infinity, and one too small becomes a denormal number, and then 0. Nothing throws: dividing by zero leaves infinity, and an argument outside a function's domain leaves NaN:

```forth
1E 0E F/ F.  -1E FSQRT F.  \ Inf NaN
```

`F>S` and `F>D` drop the fraction, and throw -11 for a number too big for a cell or a double cell. `S>F` and `D>F` round to the nearest. Big integers, of up to 16,777,215 bits, are on a stack of their own too, as [Big integers](Numbers.md#big-integers) shows.

## Characters and strings

A character is a Unicode character, by its number, from 0 to 1,114,111, apart from the surrogates, and it takes one cell in memory, so `1 CHARS` is 1, `C@` leaves a whole character, and a string's length counts characters:

```forth
S" café" NIP .  \ 4
```

A string is an address and a length, `addr u`. `S"` makes one from the text after it, `S\"` from text with escapes such as `\n` and `\"`, which its help lists, and `."` prints the text. Outside a definition, the string that `S"` or `S\"` leaves lasts until the task has interpreted eight more of them. A counted string, from `C"` or `WORD`, has its length in the cell in front, and is up to 255 characters long.

Files, standard input and standard output are UTF-8 text, which Ian's Forth turns into characters as it reads and back as it writes, and bytes that aren't UTF-8 become U+FFFD, the replacement character. A file opened with `BIN`, a socket, a pipe and a serial port read and write bytes, one to a character, and so do the hashes, the encoders and the compressors, which throw -12 for a character above 255. `>UTF8` turns text into bytes and `UTF8>` turns bytes into text, as [Text and bytes](Design.md#text-and-bytes) explains.

`COMPARE`, `SEARCH` and the other string words compare characters exactly, so case matters to them, though it doesn't to names.

## Memory and addresses

An address is a number, and each address holds a whole cell, so `ADDRESS-UNIT-BITS` is 64, and `1 CELLS`, `1 CHARS` and `1 FLOATS` are all 1. Every address is aligned, so `ALIGN` and `ALIGNED` change nothing, and no memory is read-only, so even a string literal can be changed.

Data space is 16,777,216 cells, where `HERE`, `ALLOT`, `,` and `CREATE` take room, and `UNUSED` says how much is left. Its first 1,200 cells or so hold Ian's Forth's own buffers and variables: `PAD` at address 0, with 256 cells, `WORD`'s buffer, the 256 characters of pictured output between `<#` and `#>`, and variables such as `BASE`. Definitions take no data space, so a colon definition's code is never in the way of `ALLOT`, though what `CREATE` makes is.

`ALLOCATE` takes memory from a heap of its own, up to 16,777,216 cells at a time, and `FREE` gives it back. An address that's been given back stays invalid, even once the memory is used again, so using it throws -9, as an address outside the program's memory does. Memory that a C library gives is outside the program's memory, and the `NATIVE` words read and write it, as [Calling C](CallingC.md#native-memory-and-structs) explains.

Each task has its own copy of 255 cells for user variables, which `+USER` takes room in, and its own `STATE`, at the same address in every task.

## The stacks

The data stack holds cells, and the floating-point stack and the big-integer stack hold their own kinds of number. The return stack holds only what a program puts there with `>R`, `2>R` and `N>R`, since Ian's Forth keeps the places to return to elsewhere. So a definition can leave items on the return stack for a later `R>`, and the items aren't in the way of a call. `DO` keeps a loop's index and limit elsewhere too, so `>R` and `R>` work inside a loop, while `R@` there doesn't leave the index, which `I` does.

Each stack grows as it needs to, as memory allows, and each task has its own. `ENVIRONMENT?` says 1,048,576 for `STACK-CELLS`, `RETURN-STACK-CELLS` and `FLOATING-STACK`, which is how many a program can count on. Calls nest tens of thousands deep, depending on the system, and deeper throws -5.

The control-flow stack, which `IF`, `BEGIN` and `DO` use while a definition is compiled, is separate from the data stack, so a definition can use the data stack while it compiles, as between `[` and `]`. `CS-PICK` and `CS-ROLL` work on it.

`.S` prints the data stack, with its depth, and `CLEARSTACK` empties it:

```forth
1 2 3 .S CLEARSTACK  \ <3> 1 2 3
```

## Word lists and the search order

Every definition goes in a word list, and the search order is the word lists that the text interpreter searches, in order. The built-in words and a program's own definitions are in `FORTH-WORDLIST` at the start, which is the whole search order then, and the word list new definitions go into:

```forth
ORDER
\ Search order: forth
\ Compilation: forth
```

`ALSO` and a word list's name put that word list first in the order, as `ALSO JSON` does for the JSON words, and `PREVIOUS` takes the first one away again. `ONLY` leaves `FORTH-WORDLIST` alone, which is the smallest search order, and `GET-ORDER` and `SET-ORDER` read and set the whole order. `VOCABULARY` makes a word list with a name, and `WORDLIST` one without. The order holds as many word lists as memory allows.

`DEFINITIONS` makes new definitions go into the first word list of the order, and `GET-CURRENT` and `SET-CURRENT` read and set that word list directly. A definition goes into the one that's current when its `;` runs. A package's words go into a word list of the package's own, which `REQUIRE` puts in the search order just after `FORTH`, as [Using packages](Packages.md#using-packages) shows. [Word Lists](WordLists.md) is the guide to them.

## Defining words

`:` and `;` define a word, and `:NONAME` defines one without a name, leaving its execution token. `VARIABLE`, `2VARIABLE` and `FVARIABLE` make a variable, `CONSTANT`, `2CONSTANT` and `FCONSTANT` a constant, and `VALUE`, `2VALUE` and `FVALUE` a value that `TO` changes. `DEFER` makes a word whose action `IS` sets. `CREATE` makes a word that leaves the address of the data space after it, and `DOES>` gives a defining word's words an action of their own:

```forth
CREATE SCORES  3 , 5 , 8 ,
SCORES 2 CELLS + @ .  \ 8
```

`BUFFER:` makes a word that leaves the address of room it reserved, `BEGIN-STRUCTURE`, `FIELD:` and `END-STRUCTURE` name the offsets in a structure, and `SYNONYM` gives a word a second name. `MARKER` makes a word that forgets every definition made after it, and an execution token of a forgotten word throws -305. `INTERFACE` and `IMPLEMENTATION` define interfaces, as [Interfaces](Interfaces.md) shows.

`IMMEDIATE` makes the latest definition immediate, so it runs while a definition that uses it is compiled. A word made with `:NONAME` has no name, so it's never found while compiling, and `IMMEDIATE` straight after one throws -260, as it does when nothing has been defined yet:

```forth
:NONAME ( -- )  ." Hello" ;  DROP  IMMEDIATE  \ IMMEDIATE: Requires a definition with a name.
```

## Control structures

The control structures are only valid inside a definition, and throw -14 outside one:

- `IF`, `ELSE` and `THEN` choose by a flag.
- `BEGIN` with `UNTIL`, with `WHILE` and `REPEAT`, or with `AGAIN` loops.
- `DO` or `?DO`, with `LOOP` or `+LOOP`, counts, with `I` and `J` for the indexes, `LEAVE` to leave early, and `UNLOOP` before an `EXIT` from inside one.
- `CASE`, `OF`, `ENDOF` and `ENDCASE` choose by a number.
- `EXIT` leaves the definition, and `AHEAD` jumps to the next `THEN`.

`;` throws -22 when a structure isn't closed. `[IF]`, `[ELSE]` and `[THEN]` choose which code is read at all, inside a definition or outside one, and `[DEFINED]` and `[UNDEFINED]` say whether a name is a word, so a file can work on several platforms or Forths. A file that ends inside an `[IF]` throws -58.

## Execution tokens

An execution token, or xt, is a number that stands for a word. `'` and `[']` leave a word's, `EXECUTE` runs it, and `COMPILE,` compiles it into the definition being compiled. A number that isn't an xt throws -256 when it's run, and the xt of a word that a marker has forgotten throws -305. A name token, or nt, stands for a word's entry in its word list, and `FIND-NAME`, `NAME>STRING`, `NAME>INTERPRET` and `TRAVERSE-WORDLIST` work with them.

Ian's Forth's own words that take an xt take it last, after the items it works on, while words borrowed from other Forths keep their order, as [Standard Forth underneath](Design.md#standard-forth-underneath) explains.

## Quotations

`[:` and `;]` inside a definition make a definition without a name, and leave its xt when the outer one runs, as the next standard has them:

```forth
: SQUARES ( -- )  [: DUP * ;] 3 OVER EXECUTE .  4 SWAP EXECUTE . ;
SQUARES  \ 9 16
```

A quotation can't see the locals of the definition around it, so pass it what it needs on the stack. It shares the return stack with the definition that runs it.

## Locals

`{:` and `:}` give a definition named locals, on one line:

```forth
: AREA ( width height -- area )  {: w h :}  w h * ;
3 4 AREA .  \ 12
```

The names before `|` take their values from the stack, the last name from the top. Names after `|` start at 0, and the names after `--` are a comment. A local leaves its value when its name is used, `TO` changes it, and it lasts until the definition ends. `{:` can be used more than once in a definition, and `LOCALS|`, the older form, takes the names in the other order. Locals hold cells, so a floating-point number goes in a `VALUE` or on its own stack instead. A local's name is found only in its own definition, so outside it the name throws -13. `#LOCALS` says 65,536, which is how many a definition can count on.

## Exceptions

`THROW` throws an exception, which is a number other than 0, and `CATCH` runs a word and leaves 0, or the exception that it threw with the stack as deep as it was before. When the word throws, the floating-point, big-integer and return stacks go back to their depths too. `0 THROW` does nothing. An exception that nothing catches prints an error, and ends a program with exit status 1, or goes back to the prompt.

`ABORT` throws -1, `ABORT"` throws -2 with its message, and `QUIT` throws -56. `EXCEPTION` makes a code of a program's own, with a message, and `ERROR$` leaves any code's message. [Errors](Errors.md) lists every code and what to do about it, and [How words fail](Design.md#how-words-fail) says when a word throws and when it leaves an ior.

## Stack effects

A stack effect lists the items a word takes, then `--`, then the items it leaves, with the top of the stack last on each side. The first line of a built-in word's help, a selector's comment, and the types in a C function's declaration are contracts, which the interpreter acts on and checks, while a stack comment on your own definition documents it, and the checker warns when it disagrees with the code, as [Comments and contracts](Design.md#comments-and-contracts) explains.

Each item is a kind, or a kind followed by a digit, such as `u1` or `xt2`, when a word takes or leaves more than one of a kind. Any other name is a plain cell. Your own comments can use any names, but a built-in word's help uses only kinds, so the same thing always has the same name.

Most kinds are the standard's. A cell that could be anything is `x`, and two cells that could be anything are `xd`. A signed number is `n`, a number that's never negative is `+n`, and an unsigned number, such as a count or a length, is `u`. A double-cell number takes two cells, and it's `d` if it's signed or `ud` if it isn't. A flag, which is true or false, is `flag`, and a flag that's always true or always false is `true` or `false`. An `ior` is 0 if something worked, or an exception number if it didn't. An execution token is `xt`, a name token is `nt`, and a word list is `wid`. A file id, which reads or writes a stream of bytes, or text over one, is `fileid`, and how to open a file, from `R/O`, `W/O` or `R/W`, is `fam`. A connection over the network, a pipe and a serial port are all file ids, since they're streams of bytes.

Memory and text have kinds from the standard too. An address is `addr`, an aligned address is `a-addr`, and a string is `addr u`. A character is `char`, and a Unicode character, which can take more than one byte in memory, is `xchar`. Gforth adds `$addr`, the address of a string variable, and the C interface adds `a`, a native address outside Forth's memory. A task is the `a-addr` that `TASK` makes, as in the proposal that the task words follow.

The rest are Ian's Forth's own, and most of them are handles for things the interpreter keeps. A folder that `OPEN-DIR` opened is a `dirid`, a file system is an `fs`, and a server from `CREATE-SERVER` or `CREATE-UDP-SERVER` is a `server`. A `vector`, a `table`, a `channel` and a `scanner` are what `VECTOR`, `TABLE`, `CHANNEL` and `SCANNER` make. JSON read by `S>JSON` is `json`, and XML read by `S>XML` is `xml`. An `interface` is an interface, and a `value` is a value of an implementation of one. A C library from `OPEN-LIB` is a `lib`, a color for the terminal is a `color`, and how `OPEN-TEXT` turns bytes into text, from `UTF8`, is an `encoding`. A database that `OPEN-DB` opened is a `db`, and a statement that `PREPARE` made from it is a `stmt`. A registration from `FREE-LATER`, `CLOSE-LATER`, `DELETE-LATER` or `EXECUTE-LATER`, which `HAND-OVER`, `GIVE` and `DISMISS` take, is a `reg`.

Items on other stacks go in a group of their own after the data stack's. A floating-point number is `r`, in a group after `F:`, as in `( addr -- ) ( F: -- r )`. A big integer is `b`, in a group after `B:`, and items on the return stack go in a group after `R:`. An item in quotes, such as `"name"`, isn't on any stack: it's text that the word reads after it.

A borrowed word whose results depend on whether it succeeded writes them as the standard does, as alternatives separated by `|` that the item on top tells apart, as in `DIGIT?`'s `( char -- u true | false )` and `?DUP`'s `( x -- 0 | x x )`. When the difference is on another stack, the alternatives line up, as in `>FLOAT`'s `( addr u -- true | false ) ( F: -- r | )`. An `IF`, `WHILE` or `UNTIL` just after one of these words tests the item on top, and the checker follows each alternative from there. Ian's Forth's own words always leave the same number of items, as [The shape of a word](Design.md#the-shape-of-a-word) says.

An effect that can't be known from the word alone is written with `i*x` and `j*x`, which stand for any number of items, as in `EXECUTE`'s `( i*x xt -- j*x )`, and the checker doesn't check a definition that uses one. Neither does it check one that uses a word whose items are counted by a number on the stack, written as a sequence such as `GET-ORDER`'s `( -- widn ... wid1 n )`.

## Limits

These are the limits of the language itself:

- Data space is 16,777,216 cells, and so is the most that one `ALLOCATE` gives.
- A string is up to 16,777,216 characters, and a name or a line has no limit of its own.
- A counted string, and so what `WORD` reads, is up to 255 characters.
- `PAD` has 256 cells, and pictured output, between `<#` and `#>`, holds 256 characters.
- A task has 255 cells for user variables.
- The stacks and the search order grow as memory allows, and calls nest tens of thousands deep.
- A big integer has up to 16,777,215 bits, and a vector up to 16,777,215 items.
- `C-CALLBACK` has 16 callbacks for each kind of result in a process, or 4 for some on Windows. A slot is used again only after `FREE-CALLBACK`.

The standard library treats data from outside the program as possibly malformed, so each format has limits too, as [Data from outside can be wrong](Design.md#data-from-outside-can-be-wrong) explains. Each is in the help of the words it applies to:

- JSON nests up to 1,000 deep, and `JSON@` and `JSONF@` refuse a number written with more than 4,300 digits, as Python does, since working out what it stands for takes seconds.
- XML nests up to 1,000 deep, with up to 10,000 attributes on an element, `EACH-XML-ELEMENT` keeps an element of up to 16,777,216 characters, as much as a string holds, and a CSV row holds up to 65,536 fields.
- A zip file lists up to 1,000,000 files in up to 64 MiB, a tar file read as a file system holds up to 1,000,000 entries, and the names in either, with the folders they lead through, come to at most 67,108,864 characters. A gzip header's name or comment and a tar file's long name or extended header are up to 1 MiB each.
- `B**MOD` takes numbers of up to 65,536 bits, `PARSE-SETTINGS` reads a settings file of up to 1 MiB, and `SLURP-FILE` refuses a file of more than 64 MiB before reading any of it, since it could never fit in a string.
- `PBKDF2-SHA256` takes from 1 to 10,000,000 rounds, which is about four seconds at most.
- The language server and the MCP server read a message of up to 64 MiB, and skip a bigger one without keeping it.
- `HTTP-SERVE` reads a request's line and headers of up to 1 MB together, answering 431 past that, and closes a connection that waits 5 seconds for its next request, or whose client takes nothing of an answer for 10 seconds. It answers 408 to a request whose line and headers haven't all arrived 10 seconds after their first byte, or whose body goes 5 seconds without a byte, so a client can't hold a connection, and the task that answers it, by sending slowly or by not reading.
- `HTTP-SERVE` answers up to 256 connections at once, and 503 to one more, or to one that the system won't make a thread for, so a crowd can't stop it serving.
- `HTTP-SERVE`'s requests have lines that end with CR LF, and a folded header, a space before a header's colon, a control character, two Content-Lengths, or a Content-Length with a Transfer-Encoding get 400, so a proxy in front of it can't read a request as a different one. A request whose path has . or .. segments or repeated slashes once it's decoded gets 301 to the cleaned path, and one with a NUL, a backslash, or a .. that climbs above the top gets 400, so `REQUEST-PATH` never has them, and a \ can't act as a folder's separator on Windows.
- A multipart form has a boundary of up to 70 characters, up to 1,000 parts and up to 16 KB of headers in each, with 400 or 413 past them.
- The `net` package's HTTP words take an answer's headers of up to 307,200 bytes in all, in up to 5,000 lines of less than 102,400 bytes each, which are libcurl's own limits, and follow up to 50 redirects, throwing -274 past any of them on every platform. A redirect to another server, port or scheme leaves behind the Authorization, Proxy-Authorization, Cookie and Host headers that `HTTP-HEADER` added, and one from https:// has to go to https://.
- The words that keep an HTTP answer in a string refuse one of more than `HTTP-LIMIT` bytes after decompression, 16 MiB unless the program changes it, with -59, and before reading any of it when its Content-Length says so, while `HTTP-SAVE` writes through a new file that it renames over the old one only once the whole answer has arrived.
- A regular expression stops after `REGEX-TIMEOUT` milliseconds of matching, 5,000 unless the program changes it, and `HTTP-SERVE` answers 413 to a request body of more than `REQUEST-LIMIT` bytes, 1 MiB unless the program changes it, which with `HTTP-LIMIT` makes those the three limits here that are settings.

A word that can run long within its limits, as `B**MOD` can above 8,192 bits, `PBKDF2-SHA256` can with many rounds and the tar readers can on a big file, stops for `TIMEOUT-EXECUTE` and Ctrl+C partway through. So does a word that reads a stream with no end, which needs no limit of its own: `OPEN-GUNZIP`'s file, `COPY-FID` and the words that read JSON, XML, CSV, lines and tar entries as they go, even when the stream always has more ready and never makes them wait.

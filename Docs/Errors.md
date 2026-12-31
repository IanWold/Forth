An exception is a number that `THROW` throws and `CATCH` catches. When nothing catches one, Ian's Forth prints an error, and a program leaves with exit status 1. This page has every exception that Ian's Forth has a message for, in order of its code: the standard's, from -1 to -79, and then Ian's Forth's own, from -256 to -310. Each entry says what usually causes it and what to do about it.

## Reading an error

An error in a file says where Ian's Forth was reading, which word threw, the message and the code. Save this as `share.fth`:

```forth share.fth
: SHARE ( total people -- each )  / ;
: EVEN-SHARES ( -- )  100 0 SHARE . ;
EVEN-SHARES
```

```console
$ ians-forth share.fth; echo "Exit status $?"
share.fth:3:1: error: /: Division by zero. [-10]
  at SHARE (share.fth:1:35)
  at EVEN-SHARES (share.fth:2:29)
Exit status 1
```

The first line has the file, line and column, `error:`, the word that threw, the message, and the code in brackets. Each line under it is a word defined in a file that the error passed through, innermost first, with where in that word it was, and `, 3 times` on the end for a word that called itself 3 times in a row. A line such as `in task WAITER` says that the error happened in a task other than the main one, as [Finding Bugs](Debugging.md#tasks) shows. At the prompt and with `-e`, only the word and the message are printed, as in the examples on this page. With `--json`, the same parts are the members of a diagnostic, which [JSON output of the command line](JsonCliOutput.md#diagnostics) lists.

The message is the one that `ERROR$` gives for the code, unless the word that threw gave a more exact one. -4's is `Stack underflow.`, for example, but `.` says how many items it needed:

```forth
-4 ERROR$ TYPE  \ Stack underflow.
.  \ .: Requires 1 value on the stack.
```

A word that leaves an ior, such as `OPEN-FILE`, keeps its reason too. `THROW` with the ior gives that reason in place of the code's message:

```forth
S" missing.txt" R/O OPEN-FILE THROW  \ File not found: missing.txt
```

A warning isn't an exception, and nothing catches it. It's printed with `warning:` in place of `error:`, and a name in brackets in place of the code, such as `[stack-comment]` for a definition whose code disagrees with its stack comment, and the program carries on.

## Catching an exception

`CATCH` runs a word and leaves 0 if it worked, or the code if it threw, with the stack as deep as it was before:

```forth
7 0 ' / CATCH .  2DROP  \ -10
```

A program makes codes of its own with `EXCEPTION`, which takes the message and leaves a code from -2048 down, so it never clashes with the codes here:

```forth
S" Out of paper" EXCEPTION CONSTANT OUT-OF-PAPER
OUT-OF-PAPER .  \ -2048
OUT-OF-PAPER THROW  \ Out of paper
```

A code that has no message, such as a positive one, prints as `Uncaught exception 42.` [How words fail](Design.md#how-words-fail) says when a word throws and when it leaves an ior instead, and [Reporting Errors](ReportingErrors.md) catches them in a program.

## The standard's codes

These are the codes in table 9.1 of the [standard](https://forth-standard.org/standard/exception). Each message is the table's name for the code, and words often throw with a more exact one. A code that Ian's Forth never throws keeps its place here, with why.

### -1 Aborted

`ABORT` throws -1 to stop the program. Nothing is printed when nothing catches it, so a program leaves with exit status 1 without a message, and the prompt carries on. A program that wants to carry on afterwards catches it.

### -2 Aborted

`ABORT"` throws -2 when the flag before it is true, and its message is the text after it:

```forth
: CHECK-READING ( n -- )  0< ABORT" Negative reading" ;
-5 CHECK-READING  \ CHECK-READING: Negative reading
```

Change what it checks, or catch -2 where the program can carry on. A code of the program's own from `EXCEPTION` is easier to tell apart from other failures than -2.

### -3 Stack overflow

Ian's Forth never throws -3. The stack grows as it needs to, so it holds as many items as memory allows.

### -4 Stack underflow

A word needed more items than the stack had, and the message says how many, and on which stack, such as `Requires 2 values on the big-integer stack.` The cause is usually a word before it that left one item fewer than you thought, or items in the wrong order. `.S` or `~~` just before the word shows what's there, and `ians-forth --check` warns about a definition whose code takes or leaves a different number of items from its stack comment.

### -5 Return stack overflow

Words called each other more deeply than the thread's stack allows, which is tens of thousands of calls deep. It's almost always a word that calls itself, with `RECURSE` or through a deferred word, without reaching the case that ends it. `EVALUATE`, `INCLUDE` and `LOAD` nested too deeply throw it too. Check the condition that ends the recursion, or write the word as a loop.

### -6 Return stack underflow

`R>`, `R@`, `2R>`, `2R@` or `NR>` found fewer items on the return stack than it takes:

```forth
R>  \ R>: Requires 1 value on the return stack.
```

The return stack holds only what a program puts there, since Ian's Forth keeps the places to return to elsewhere, so each `R>` needs a `>R` that ran before it. [The stacks](Language.md#the-stacks) says more.

### -7 Do-loops nested too deeply during execution

Ian's Forth never throws -7. Loops nest as deeply as the definitions that hold them.

### -8 Dictionary overflow

Data space is full, so `ALLOT`, `,`, `CREATE` or another word that takes data space couldn't have what it asked for:

```forth
UNUSED 1+ ALLOT  \ ALLOT: Not enough memory.
```

Data space is 16,777,216 cells, and `UNUSED` says how much is left. Take big or changing amounts from `ALLOCATE` instead, which has room of its own. `+USER` throws -8 too, with `Not enough room for another user variable.`, once a task's 255 cells of user variables are taken.

### -9 Invalid memory address

A word was given an address outside the program's memory, or in memory that has been given back with `FREE`:

```forth
-1 @  \ @: Invalid address.
```

Words that take an address and a length say `Invalid address range.` when part of the range is outside. The cause is usually a number taken for an address, from items in the wrong order, or an address kept after `FREE`, which stays invalid even once the memory is used again. Memory from a C library is outside the program's memory, so the `NATIVE` words read and write it instead, as [Calling C](CallingC.md#native-memory-and-structs) explains.

### -10 Division by zero

The number to divide by was 0:

```forth
7 0 /  \ /: Division by zero.
```

`/`, `MOD`, `/MOD`, `*/`, `*/MOD`, `FM/MOD`, `SM/REM`, `UM/MOD` and `M*/` throw it, and so do the big-integer words `B/` and `BMOD`. Floating-point division doesn't: `F/` by zero leaves infinity or NaN, as IEEE 754 has it. Check the number before dividing, or catch -10 where a share of nothing makes sense.

### -11 Result out of range

A result doesn't fit where it has to go:

```forth
1E30 F>S  \ F>S: Requires a value in the range of a cell.
```

The quotient of `UM/MOD`, `FM/MOD` or `SM/REM` that doesn't fit in a cell throws it, as do `F>S` and `F>D` for a number too big for a cell or a double cell, `JSON@` for a number too big for a cell, and `BIG>` for a big integer too big for one. Ordinary arithmetic doesn't: `+`, `*` and the others wrap around, as [Numbers](Language.md#arithmetic) says. A double-cell number, a big integer or a floating-point number holds more.

### -12 Argument type mismatch

A word was given an item of the wrong kind, usually text where it needs bytes, or a JSON or XML value of the wrong type:

```forth
S" λ" MD5  \ MD5: Requires bytes from 0 to 255, not 955 at index 0, so use >UTF8 first for text.
```

The hashes, the encoders, the compressors and files opened with `BIN` take bytes, each from 0 to 255, while a string's characters are Unicode characters, so `>UTF8` turns text into bytes first. `JSON@` throws it for a value that isn't a number, so `JSON-TYPE` checks first when it might not be. [Text and bytes](Design.md#text-and-bytes) explains the difference.

### -13 Undefined word

Ian's Forth found the name in none of the word lists in the search order, and couldn't read it as a number either:

```forth
FROB  \ FROB: Unable to recognize word.
0x10  \ 0x10: Unable to recognize word.
```

It's usually a misspelled name, a word used before the line that defines it, a word from a package that hasn't been loaded, or one in a word list that isn't in the search order, and the message says which when Ian's Forth knows, as in `S>JSON is in the JSON word list, so ALSO JSON first.` At the prompt, it also suggests the names that are spelled most like it. A number written in a form that Ian's Forth doesn't read throws it too, such as `0x10` for `$10`, and [Numbers](Language.md#numbers) lists the forms. `'`, `[']`, `POSTPONE` and `[COMPILE]` throw it for a name they can't find, as in `': Unable to recognize FROB.`

Check the spelling, `REQUIRE` the package, or add the word list with `ALSO`. When you know what the word does but not its name, `ians-forth --search` finds it.

### -14 Interpreting a compile-only word

A word that only works inside a definition was run outside one:

```forth
5 0 DO  \ DO: Only valid inside a definition.
```

The control structures, such as `IF`, `DO` and `BEGIN`, and `I`, `RECURSE`, `DOES>`, `[CHAR]`, `[']` and `[:`, are only valid inside a definition, and so is running one of them by its execution token. Put the code in a definition, even one without a name from `:NONAME`, and outside one, use `CHAR` for `[CHAR]` and `'` for `[']`.

### -15 Invalid FORGET

Ian's Forth never throws -15, since it has no `FORGET`. `MARKER` does that job.

### -16 Attempt to use zero-length string as a name

A word that reads a name after it found the end of the line instead:

```forth
CREATE  \ CREATE: Requires a name.
```

`CHAR` and `[CHAR]` say `Requires a character.` Words read their names from the same line, so put the name after the word that defines it.

### -17 Pictured numeric output string overflow

More than 256 characters went between `<#` and `#>`, which is what `/HOLD` says fits: `Pictured output is too long.` Build longer text with the string words instead, such as `$+!`, or print it in pieces.

### -18 Parsed string overflow

`WORD` read more than 255 characters, the most that a counted string holds: `WORD: Parsed text is too long.` `PARSE` and `PARSE-NAME` have no such limit.

### -19 Definition name too long

Ian's Forth never throws -19. A name can be as long as a string.

### -20 Write to a read-only location

Ian's Forth never throws -20. No memory is read-only, so even a string literal can be changed, and the change stays.

### -21 Unsupported operation

A word can't do what it was asked here, or with this kind of item, and the message says what's wrong. `PACKAGE-PATH` throws it outside a package's files, `RESPOND` outside the word that `HTTP-SERVE` runs, and `HOME-DIR` when the environment doesn't say where your home folder is, and `OPEN-GZIP` leaves it as an ior for `STDOUT`, which it can't put a layer over. An error that Ian's Forth didn't expect is -21 too, with `Internal error:` and .NET's message, which is a bug worth [reporting](https://github.com/IanWold/Forth/issues).

### -22 Control structure mismatch

A control structure isn't closed, or is closed without being opened:

```forth
: SHOW ( -- )  THEN ;  \ THEN: THEN without IF.
```

`;` throws it for an `IF` without a `THEN`, a `BEGIN` without its `UNTIL` or `REPEAT`, or a `DO` without its `LOOP`, as `;: Unclosed IF.` Words that end something throw it without their start, such as `END-INTERFACE` without `INTERFACE` and `}T` without `T{`, and `{:` throws it without its `:}` on the same line. `REQUIRE` throws it for a package that leaves anything on one of its stacks, which usually means a `PACKAGE` without its `END-PACKAGE`. It throws it for a package that ends inside a definition too. Laying the definition out with `ians-forth --format` indents each structure, so the one that isn't closed shows.

### -23 Address alignment exception

Ian's Forth never throws -23. Every address is aligned, since each one holds a whole cell.

### -24 Invalid numeric argument

A number is outside the range that a word takes, and the message gives the range:

```forth
1 64 LSHIFT  \ LSHIFT: Requires a shift from 0 to 63.
```

Others are a negative number for `PICK`, a code that isn't a character for `EMIT`, as in `Requires a valid character code.`, giving back more data space with `ALLOT` than was taken, and printing a number while `BASE` isn't from 2 to 36, as in `Invalid BASE.`

### -25 Return stack imbalance

Ian's Forth never throws -25. The return stack doesn't hold the places to return to, so a definition that leaves items there returns as usual, and the items stay for the next `R>`.

### -26 Loop parameters unavailable

`I`, `J`, `LEAVE` or `UNLOOP` is in a definition outside a `DO` loop, or `J` outside two of them, which Ian's Forth finds as it compiles the definition:

```forth
: SHOW ( -- )  I . ;  \ I: Only valid inside DO ... LOOP.
```

A word that a loop calls can't use the loop's `I`, so pass it the number instead.

### -27 Invalid recursion

Ian's Forth never throws -27. `RECURSE` works anywhere inside a definition, and after `DOES>` it calls the word being defined, the one with `CREATE` in it.

### -28 User interrupt

Ctrl+C, SIGTERM or SIGHUP asked the program to stop, and -28 is thrown in the main task at its next loop or wait. When nothing catches it, the program cleans up and stops without printing anything, and leaves as killed by the signal, so the shell shows exit status 130, 143 or 129. At the prompt, Ctrl+C stops what's running and the prompt carries on. A .NET program that runs Ian's Forth gets -28 for a call it cancelled, and `The interpreter was disposed.` for one made after `Dispose`.

Clean up in a scope, which runs either way, or take the signals on a channel from `SIGNALS` to stop in a way of the program's own, as [Tasks and Channels](Tasks.md#ctrlc-and-other-signals-stop-a-program-cleanly) shows.

### -29 Compiler nesting

A definition started while another was still being compiled, such as `:` run inside `[` and `]`: `Cannot be used inside a definition.` `:` and `:NONAME` throw it inside a definition, and inside an interface or an implementation, as `Cannot be used inside an interface.`, and `C-LIBRARY` throws it inside another. Finish the first with `;`, or its `END-` word, before starting the next.

### -30 Obsolescent feature

Ian's Forth never throws -30. The words that the standard calls obsolescent and Ian's Forth has, such as `[COMPILE]`, work as the standard describes them.

### -31 >BODY used on non-CREATEd definition

`>BODY` was given a word that `CREATE` didn't make, or `DOES>` ran after one:

```forth
' DUP >BODY  \ >BODY: Requires a word made with CREATE.
```

Only a word made with `CREATE`, or a defining word that uses it, has a body. A `VALUE`'s or a `DEFER`'s contents are reached with `TO` and `IS` instead.

### -32 Invalid name argument

A word that works on one kind of word was given another, and the message says what it needed:

```forth
5 CONSTANT LIMIT
6 TO LIMIT  \ TO: LIMIT is not a VALUE.
```

`TO` takes a `VALUE` or a local, and `IS`, `ACTION-OF`, `DEFER@` and `DEFER!` take a word made with `DEFER`. `LOCATE` and `EDIT` say `Requires a word that was loaded from a file.`, and `DBG` says `Requires a word defined with :.` Make a number that changes a `VALUE` rather than a `CONSTANT`.

### -33 Block read exception

`BLOCK`, `LIST` or `LOAD` couldn't read `blocks.blk`, and the message says why, as in `Unable to read block 3:` and the system's reason. Check that the folder where Ian's Forth started can be read, since that's where `blocks.blk` is.

### -34 Block write exception

`FLUSH`, `SAVE-BUFFERS`, or a block buffer being used for another block, couldn't write a changed block to `blocks.blk`, as in `Unable to write block 3:` and the system's reason. Check that the folder can be written and the disk isn't full.

### -35 Invalid block number

Blocks are numbered from 1, so 0 and negative numbers aren't blocks:

```forth
0 BLOCK  \ BLOCK: Requires a block number from 1 to 2147483647, not 0.
```

`BLOCK`, `BUFFER`, `LIST`, `LOAD` and `THRU` throw it, and `UPDATE` throws it with `Requires a current block buffer.` before any block has been read.

### -36 Invalid file position

Ian's Forth never throws -36. `REPOSITION-FILE` leaves the ior -73 instead.

### -37 File I/O exception

A word that throws rather than leaving an ior couldn't read or write a file, or was given a file id that isn't open or can't do what it asked:

```forth
999 INCLUDE-FILE  \ INCLUDE-FILE: Requires an open file id, not file id 999.
```

`SLURP-FILE`, `SPIT-FILE`, `EACH-LINE` and the other words that read or write a whole file throw it with the system's reason, as in `Unable to read the file:`, and `REQUIRE` throws it for a package whose files don't match `project.lock`. Messages such as `Requires a file that can be read.` mean a file id opened the wrong way, such as with `W/O` for reading.

### -38 Non-existent file

There's no file with that name:

```forth
INCLUDE missing.fth  \ INCLUDE: File not found: missing.fth
```

`INCLUDE`, `INCLUDED`, `REQUIRE`, `REQUIRED`, `SLURP-FILE` and `TEMPLATE-FILE` throw it, among others. `INCLUDE` and `REQUIRE` look beside the file that's loading first, and then in the current folder, as [The input source](Language.md#the-input-source) says, and `REQUIRE` with a package's name looks in the project's packages, as [Where REQUIRE looks](Projects.md#where-require-looks) says. Words that leave an ior leave their own code instead, such as -69 from `OPEN-FILE`.

`ians-forth --check` gives -38 at a program's `REQUIRE` when a package that the program loads is missing one of its own files, as in `REQUIRE: Package gauges could not load calibration.fth.` The fix belongs in the package. Use a version of it that has the file, or tell its author.

### -39 Unexpected end of file

The input ended before what was being read did. `KEY`, `EKEY` and `ACCEPT` throw it with `End of input.` when standard input has ended, `(` with `Unclosed comment.` when a file ends before its `)`, and the decoders and readers when data is cut short, such as JSON, UTF-8, base64 or a quoted CSV field, with where it ends. A decoder tells data that ends early, -39, from data that's malformed, -273, so a program that reads from a socket knows to wait for more.

### -40 Invalid BASE for floating point conversion

Ian's Forth never throws -40. The text interpreter reads floating-point numbers only while `BASE` is decimal, and in another base, text such as `1E` is a number in that base. `>FLOAT` and the words that print floating-point numbers work in decimal whatever `BASE` is.

### -41 Loss of precision

Ian's Forth never throws -41. A number that a floating-point number can't hold exactly is rounded to the nearest, and `F>S` and `F>D` drop the fraction.

### -42 Floating-point divide by zero

Ian's Forth never throws -42. Floating-point division by zero leaves infinity, or NaN for zero divided by zero, as IEEE 754 has it:

```forth
1E 0E F/ F.  \ Inf
```

### -43 Floating-point result out of range

Ian's Forth never throws -43. A floating-point result too big to hold is infinity, and one too big for a cell throws -11 when `F>S` takes it.

### -44 Floating-point stack overflow

Ian's Forth never throws -44. The floating-point stack grows as it needs to, as the data stack does.

### -45 Floating-point stack underflow

A word needed more floating-point numbers than the floating-point stack had:

```forth
F.  \ F.: Requires 1 value on the float stack.
```

It's often a number typed without an exponent, since `1.5` is a double-cell integer on the data stack, and `1.5E` is the floating-point number. [Numbers](Language.md#numbers) has the forms.

### -46 Floating-point invalid argument

Ian's Forth never throws -46. A floating-point word whose answer isn't a number leaves NaN, as IEEE 754 has it:

```forth
-1E FSQRT F.  \ NaN
```

### -47 Compilation word list deleted

Ian's Forth never throws -47. A marker that forgets the word list that new definitions go into puts `FORTH` back as that word list.

### -48 Invalid POSTPONE

Ian's Forth never throws -48. `POSTPONE` works on every word, `TO` and `IS` included, and a name that isn't a word throws -13.

### -49 Search-order overflow

Ian's Forth never throws -49. The search order holds as many word lists as memory allows.

### -50 Search-order underflow

`PREVIOUS`, `ALSO` or a word list's name, such as `JSON`, ran with the search order empty: `The search order is empty.` The order is empty once `PREVIOUS` has taken away its last word list, or after `0 SET-ORDER`, and then the text interpreter finds nothing, so it's a word compiled before then that throws -50, usually a definition that runs `PREVIOUS` once too often. Set the whole order with `ONLY` or `SET-ORDER` instead.

### -51 Compilation word list changed

Ian's Forth never throws -51. A definition goes into the word list that new definitions go into when its `;` runs, even when `SET-CURRENT` changed it partway through.

### -52 Control-flow stack overflow

Ian's Forth never throws -52. The control-flow stack grows as it needs to, so control structures nest as deeply as memory allows.

### -53 Exception stack overflow

Ian's Forth never throws -53. `CATCH` nests as deeply as calls do, and past that throws -5.

### -54 Floating-point underflow

Ian's Forth never throws -54. A result too small to hold becomes a denormal number, and then 0, as IEEE 754 has it.

### -55 Floating-point unidentified fault

Ian's Forth never throws -55.

### -56 QUIT

`QUIT` throws -56 to go back to the outermost text interpreter. When nothing catches it, a program run from a file stops there and leaves with exit status 0, as if it had reached its end, and at the prompt the prompt carries on.

### -57 Exception in sending or receiving a character

Ian's Forth never throws -57. Reading a character past the end of the input throws -39, and printing to a closed standard output throws -308.

### -58 [IF], [ELSE], or [THEN] exception

A file ended inside an `[IF]` or an `[ELSE]`, before its `[THEN]`: `[IF]: Unclosed [IF].` In a string that `EVALUATE` runs, and in code from `-e`, the rest is skipped without an error. Add the `[THEN]`, in the same file as its `[IF]`.

### -59 ALLOCATE failed

`ALLOCATE` or `RESIZE` was asked for more than it can give, and leaves -59 as its ior:

```forth
-1 ALLOCATE . DROP  \ -59
```

Words that make a string or a buffer throw it with what was too big, such as `Requires a string of at most 16777216 characters.`, which is the most a string holds, or `Out of memory.` `SLURP-FILE` throws it for a file that can't fit in a string, the HTTP words for an answer longer than `HTTP-LIMIT`, and `RUN` when a program prints more than a string holds. Read a big file a piece at a time instead, with `READ-FILE`, `READ-LINE` or `EACH-LINE`.

### -60 FREE failed

`FREE` leaves -60 as its ior for memory that `ALLOCATE` didn't give, such as `PAD` or a string that `S"` left, for memory already given back, and for a task that's still running. `FREE-LATER` throws it when its scope ends.

### -61 RESIZE failed

`RESIZE` leaves -61 as its ior for memory that it can't resize, which is anything `FREE` wouldn't give back, and the handles that `TABLE`, `S>JSON` and other words leave. `PUSH` and `FPUSH` throw it once a vector has 16,777,215 items.

### -62 CLOSE-FILE failed

`CLOSE-FILE` leaves -62 as its ior for a file id that isn't open, such as one already closed. `CLOSE-INPUT`, `CLOSE-PIPE` and `STOP-PROGRAM` leave it for a file id that isn't a program's, and `CLOSE-SOCKET` throws it for a socket that isn't open.

### -63 CREATE-FILE failed

`CREATE-FILE` leaves -63 as its ior when it can't make the file, usually because its folder doesn't exist or isn't yours to write in. `MAKE-DIR` makes the folder first.

### -64 DELETE-FILE failed

`DELETE-FILE` leaves -64 as its ior when there's no such file, or it can't be deleted. A folder needs `DELETE-DIR` or `DELETE-TREE`.

### -65 FILE-POSITION failed

`FILE-POSITION` leaves -65 as its ior for a file id that has no position, such as standard input, a pipe or a socket.

### -66 FILE-SIZE failed

`FILE-SIZE` leaves -66 as its ior for a file id that has no size, such as standard input, a pipe or a socket.

### -67 FILE-STATUS failed

`FILE-STATUS` leaves -67 as its ior when there's no file or folder with that name, which is how it says so. `FILE-EXISTS?` and `DIR-EXISTS?` leave a flag instead.

### -68 FLUSH-FILE failed

`FLUSH-FILE` leaves -68 as its ior when what it wrote couldn't reach the file, such as on a full disk. `SYNC-FILE` leaves it too.

### -69 OPEN-FILE failed

`OPEN-FILE` leaves -69 as its ior when it can't open the file, usually because there's no such file, or it isn't yours to read or write:

```forth
S" missing.txt" R/O OPEN-FILE . DROP  \ -69
```

The ior carries the system's reason, so `THROW` after it prints `File not found: missing.txt`, with -69 in brackets. `OPEN-PIPE` and `OPEN-PROGRAM` leave it too.

### -70 READ-FILE failed

`READ-FILE` leaves -70 as its ior when the read fails, such as a connection that breaks, or a file in a zip or gzip that turns out to be damaged. Reaching the end isn't a failure, so it leaves 0 characters and an ior of 0 there.

### -71 READ-LINE failed

`READ-LINE` leaves -71 as its ior when the read fails, as `READ-FILE` leaves -70.

### -72 RENAME-FILE failed

`RENAME-FILE` leaves -72 as its ior when there's no file with the old name, or a file already has the new one, since it never replaces a file. `REPLACE-FILE` does.

### -73 REPOSITION-FILE failed

`REPOSITION-FILE` leaves -73 as its ior for a negative position, or a file id that has no position, such as a pipe. A position past the end is allowed, and reads there leave 0 characters.

### -74 RESIZE-FILE failed

`RESIZE-FILE` leaves -74 as its ior when the file can't change size, such as one opened with `R/O`, or a slice from `OPEN-SLICE`, which only reads.

### -75 WRITE-FILE failed

`WRITE-FILE` leaves -75 as its ior when the write fails, such as a file opened with `R/O`, a full disk, or a connection that the other end has closed. `WRITE-JSON` and `WRITE-ROW` leave it too.

### -76 WRITE-LINE failed

`WRITE-LINE` leaves -76 as its ior when the write fails, as `WRITE-FILE` leaves -75, and so does a write to a `MEMORY-PIPE` whose reading end is closed.

### -77 Malformed xchar

Ian's Forth never throws -77. Each character is a whole Unicode character in one cell, so memory can't hold part of one. Bytes that aren't UTF-8 are read as U+FFFD, the replacement character, or leave -273 under `UTF8 STRICT`.

### -78 SUBSTITUTE failed

`SUBSTITUTE` leaves -78 in place of a count when the result doesn't fit in the buffer it was given:

```forth
S" a %x% b" PAD 3 SUBSTITUTE . 2DROP  \ -78
```

Give it a bigger buffer.

### -79 REPLACES failed

Ian's Forth never throws -79. `REPLACES` always keeps the substitution.

## Ian's Forth's codes

These are Ian's Forth's own codes, from -256 down. -303 and -304 aren't used.

### -256 Invalid execution token

A word that runs an execution token was given a number that isn't one:

```forth
0 EXECUTE  \ EXECUTE: Invalid execution token.
```

`EXECUTE`, `COMPILE,` and the other words that take an xt throw it. The cause is usually items in the wrong order, or a variable that was never set. An xt comes from `'`, `[']`, `:NONAME` or a quotation.

### -257 Cannot redefine that word

A definition can't take the name of a built-in immediate word, such as `IF` or `;`, since every definition after it would compile differently:

```forth
: IF ( -- )  ;  \ :: Cannot redefine IF.
```

Choose another name.

### -258 Requires an action set with IS

A word made with `DEFER` ran before anything set what it does:

```forth
DEFER GREET
GREET  \ GREET: Requires an action set with IS.
```

Set it with `IS`, as in `' HELLO IS GREET`, before it runs.

### -259 Invalid escape

`S\"` found a backslash that isn't followed by one of the escapes it knows, which its help lists:

```forth
S\" \y"  \ S\": Unknown escape \y.
```

`\x` needs two hexadecimal digits after it, and a backslash at the end of the string says `Incomplete escape.` Write `\\` for a backslash.

### -260 Requires a definition

`IMMEDIATE` had nothing to apply to, because nothing had been defined yet:

```console
$ ians-forth -e 'IMMEDIATE'
IMMEDIATE: Requires a definition.
```

It also throws -260 straight after a word made with `:NONAME`, which has no name, so it's never found while compiling and can't be immediate:

```forth
:NONAME ( -- )  ." Hello" ;  DROP  IMMEDIATE  \ IMMEDIATE: Requires a definition with a name.
```

Put `IMMEDIATE` straight after the `;` of the word that's meant to be immediate.

### -261 No other task can run

Every task is waiting for another, so none can go on, and the message says what each was waiting for, as in `SEND: No task can run: OPERATOR waits to send.` It's usually a task that failed while others waited for it, or two tasks that each wait for the other. [Finding Bugs](Debugging.md#tasks) shows one.

### -262 SET-DIR failed

`SET-DIR` leaves -262 as its ior when there's no such folder, or it can't be entered.

### -263 OPEN-DIR failed

`OPEN-DIR`, `FS-DIR` and `EACH-PATH` leave -263 as their ior when there's no folder with that name. `FULL-PATH` and `RELATIVE-PATH` throw it when the current folder has been deleted.

### -264 READ-DIR failed

`READ-DIR` leaves -264 as its ior when it can't read the next entry.

### -265 CLOSE-DIR failed

`CLOSE-DIR` leaves -265 as its ior for a folder id that isn't open.

### -266 MAKE-DIR failed

`MAKE-DIR` leaves -266 as its ior when it can't make the folder, such as when a file has that name, or the folder it goes in doesn't exist. A folder that's already there isn't a failure.

### -267 DELETE-DIR failed

`DELETE-DIR` leaves -267 as its ior when there's no such folder, or it isn't empty. `DELETE-TREE` deletes a folder and everything in it.

### -268 Invalid pattern

A regular expression can't be read, and the message says what's wrong with it. `MATCH?`, `EACH-MATCH`, `REPLACE-ALL`, `SPLIT-MATCHES` and `SCAN?` throw it. [Matching text](Text.md#matching-text) shows the patterns they take.

### -269 Invalid handle

A word was given a number that isn't the kind of handle it takes, or one already given back, and the message says which it needs, as in `Requires JSON from S>JSON.` Selectors throw it for an item that isn't a value of their interface, and the stream words leave it as an ior for a file id that can't do what they need, such as a writer where they read. Check the order of the items, and that nothing gave the handle back first.

### -270 Invalid JSON

`S>JSON` or `READ-JSON` was given text that isn't JSON, and the message says where:

```forth
ALSO JSON
S" {" S>JSON  \ S>JSON: Invalid JSON at line 1, column 2: expected a key in double quotes.
PREVIOUS
```

The words that write JSON throw it for something that can't go where it's put, such as a value in an object without a key, and `JSONF#` for NaN or infinity, which JSON doesn't have.

### -271 Invalid JSON path

A path given to `JSON@`, `JSON$@`, `JSON?` or another word that reads JSON isn't written as `S>JSON` explains, as in `Requires a path like users[0].name, not a..b.`

### -272 JSON value not found

There's no value at the path, as in `JSON$@: Requires name to exist.` `JSON?` checks whether there is one first.

### -273 Invalid encoding

Data isn't written in the encoding it should be, and the message gives the index where it goes wrong. `UTF8>` and a `UTF8 STRICT` layer throw it for bytes that aren't UTF-8, and `HEX>`, `BASE64>`, `PEM>`, `URL>`, `UTF16>` and `VARINT@` for data they can't decode. Data that's only cut short throws -39 instead.

### -274 Network failure

A connection couldn't be made or broke, and the message has the system's reason. `OPEN-SOCKET` throws it when nothing listens on the port, `LOOKUP-HOST` when a name has no addresses, `CREATE-SERVER` when another program already listens on the port, and the `net` package's HTTP words when they can't reach the server or its answer is wrong. `OPEN-TLS-SOCKET` throws it for a certificate that isn't right too.

### -275 Invalid request

An HTTP request can't be made as asked: its URL isn't right, its method isn't letters, or a header isn't written as `Name: value`. `HTTP-HEADER` and `RESPONSE-HEADER` throw it for a header without a name and a colon, or with a line break in it.

### -276 Serial port failure

`OPEN-SERIAL` couldn't open the port, as when the port isn't there, another program is using it, or you aren't allowed to use it. `EACH-SERIAL-PORT` lists the ports, and [Platforms](Platforms.md#serial-ports) says what they're called on each system.

### -277 Requires a newer Ian's Forth

A package or a project needs a newer version of Ian's Forth than the one running it, as its `IANS-FORTH` line says, and the message names both, as in `hello needs Ian's Forth 0.14.0 or newer, and this is 0.12.0.` Install a newer release, as the [Install](Install.md) page shows.

### -278 Unknown time zone

The time zone isn't one that the system knows, as in `Unable to find the time zone Mars/Olympus.` Zones have IANA names, such as `Europe/Paris` or `America/Chicago`.

### -279 Assertion failed

The code in an `ASSERT(` left false, or `CHECK-READER`, `CHECK-WRITER` or `CHECK-FILE-SYSTEM` found a file id or a file system that breaks its contract, and the message says what's wrong.

### -280 Invalid XML

`S>XML`, `EACH-XML-EVENT` or `EACH-XML-ELEMENT` was given text that isn't well-formed XML, or goes past the limits in their help, and the message gives the line and column.

### -281 Invalid XML path

A path given to `XML$@`, `XML?` or another word that reads XML isn't written as `S>XML` explains, as in `Requires a path like channel.item[0].title or link.@href, not .title.`

### -282 XML value not found

There's nothing at the path. `XML?` checks whether there's something there first.

### -283 COPY-FILE failed

`COPY-FILE` leaves -283 as its ior when it can't read the file or write the copy.

### -284 DELETE-TREE failed

`DELETE-TREE` leaves -284 as its ior when something in the folder can't be deleted, and the files that it had already deleted are gone. `TEMP-DIR-EXECUTE` throws it.

### -285 FILE-MODIFIED failed

`FILE-MODIFIED` leaves -285 as its ior when there's no such file, or the file system doesn't keep the time.

### -286 FILE-MODE failed

`FILE-MODE` leaves -286 as its ior when there's no such file, or the file system has no permissions.

### -287 SET-FILE-MODE failed

`SET-FILE-MODE` leaves -287 as its ior when it can't change the permissions, such as on a file that isn't yours, or for a number that isn't from 0 to 7777 in octal.

### -288 Invalid compressed data

`GUNZIP` or `INFLATE` was given data that isn't gzip or deflate, or is damaged, or has more after its end. Data that's only cut short throws -39 instead.

### -289 Invalid archive

A zip or tar file is damaged, isn't a zip or tar file, or goes past the limits in the help of the word that reads it, and the message gives the byte where the trouble starts. `ZIP-SYSTEM`, `TAR-SYSTEM`, `UNZIP-FILE`, `UNTAR-FILE` and the words that go through an archive throw it.

### -290 COPY-FID failed

`COPY-FID` leaves -290 as its ior when it couldn't copy, unless reading or writing failed with an ior of its own, which it leaves instead.

### -291 Unable to start a program

`RUN` couldn't find or start the program, and the message has the system's reason. `OPEN-PROGRAM` and `OPEN-PIPE` leave it as their ior, and all of them give it for a folder from `PROGRAM-DIR-EXECUTE` that isn't there. A program's name without a folder is looked for in the folders that `PATH` lists, as [Platforms](Platforms.md#running-programs) says.

### -292 Time limit reached

A word took longer than it was allowed. `TIMEOUT-EXECUTE` throws it when its time is up, `MATCH?` when a match takes longer than `REGEX-TIMEOUT`, and the network words when they run out of the time that `SET-CONNECT-TIMEOUT`, `READ-WITHIN` or `HTTP-TIMEOUT` gives them. Allow more time, or catch it and try again later.

### -293 Channel closed

`SEND` or `SEND$` sent down a channel that's closed, or closed while it waited, and closing a channel twice throws it too. Close a channel from the task that sends down it, once it has sent everything.

### -294 Missing method

`END-IMPLEMENTATION` found selectors of its interfaces that the implementation doesn't define, and names them, as in `CIRCLE is missing AREA.` A selector throws it too, for a value whose implementation is missing its method. Define a method for each selector.

### -295 C function not found

None of the libraries that `ADD-LIB` named has the function that `C-FUNCTION`, `C-VALUE` or `C-VARIABLE` declares, and the message names where it looked. `REQUIRE sqlite` throws it on a system with no SQLite, and says how to install it, as [Platforms](Platforms.md#linux-without-sqlite) says. `OPTIONAL` before a declaration leaves the -295 until the word runs.

### -296 No callbacks left

The callbacks that `C-CALLBACK` makes come from a pool compiled into Ian's Forth, with 16 for each kind of result, or 4 for some on Windows, and this one's are all in use, as in `No callbacks left for COMPARISON.` Making one for the same xt again gives the same callback. So make one for each word rather than one each time. `MARKER` and the end of an interpreter retire their callbacks. A retired one's slot is never used again. Once C has let go of a callback, free it with `FREE-CALLBACK`. Its slot can then go to another.

### -297 Library loaded twice

Two libraries with the same file name were loaded from different folders, and the message names both, since two copies of the same code in one program can do harm. Load each library from one place.

### -298 Method disagrees with its selector

A method takes or leaves a different number of items from what its selector's stack comment says. `END-IMPLEMENTATION` throws it as far as the checker can count, and the selector as the method runs, and the message names the method. Change the method, or the selector's comment.

### -299 Task cancelled

`KILL`, or a group whose task failed, cancelled the task, which throws -299 at its next wait so that its scopes run. A task that catches it carries on, so a `CATCH` that catches everything should throw -299 again.

### -300 Registration already released

`HAND-OVER`, `GIVE` or `DISMISS` was given a registration that was already released or dismissed.

### -301 Registration not in this scope

`HAND-OVER`, `GIVE` or `DISMISS` was given a registration that the current scope can't hand on: one from a scope around it or another task's, or one with no scope around it to go to. The message says which.

### -302 Task isn't running

`GIVE` was given a task that hasn't started or has already ended, so the registration stays where it was.

### -305 Word forgotten

A marker forgot the word, and an execution token of it that was kept is still being used:

```forth
MARKER UNDO
: HELLO ( -- )  ." Hi" ;
' HELLO  UNDO  EXECUTE  \ EXECUTE: HELLO was forgotten by UNDO.
```

Find the word again after the marker runs, rather than keeping its xt in a `VALUE` or a deferred word.

### -306 Unable to read a folder

`OPEN-DIR`, `FS-DIR` and `EACH-PATH` leave -306 as their ior for a folder that's there but can't be read, such as one that only another user may read.

### -307 REPLACE-FILE failed

`REPLACE-FILE` couldn't rename the new file over the old one, and `REPLACE-FILE-EXECUTE` throws it with the system's reason. It fails when the two are on different file systems, and on Windows while another program has either file open, as [Platforms](Platforms.md#files) says.

### -308 Standard output closed

Standard output is a pipe that the program reading it has closed, as `head` closes it once it has its lines. When nothing catches it, the program stops without a message and leaves with exit status 141.

### -309 Database failure

The database refused, and the message is the database's own, as in `no such table: readings` or `database is locked`. `PREPARE` throws it for SQL that's wrong, `STEP` and `EXEC-SQL` for a statement that fails, and `OPEN-DB` for a database it can't open. [Databases](Databases.md) has more.

### -310 Unknown database driver

`OPEN-DB` was given the name of a driver that hasn't been loaded. `REQUIRE sqlite` loads the one that comes with Ian's Forth.

When what you need is already in a C library, such as a database engine or a library that talks to a device, you don't have to write it again in Forth. Ian's Forth can call the functions in a C library, the shared libraries that end in `.so` on Linux, `.dylib` on macOS and `.dll` on Windows, from a Forth file, with nothing to compile. A package can then bind a library such as SQLite, and the people who use it need only Ian's Forth and the library. The words come from Gforth's C interface. This guide assumes you've read [Learning Forth](Tutorial.md) and can read a little C.

Its examples call C's standard library, which Ian's Forth has already loaded, so you can run them as they are. A few of them use functions that Linux and macOS have and Windows doesn't, and the guide says which.

## Declaring a function

`C-LIBRARY` starts a set of declarations, and `END-C-LIBRARY` ends it. In between, `C-FUNCTION` declares a word that calls a C function:

```forth
C-LIBRARY math
C-FUNCTION HYPOTENUSE hypot r r -- r
END-C-LIBRARY
3e 4e HYPOTENUSE F.  \ 5.
```

After `C-FUNCTION` come the Forth word's name, the C function's name, the types of its arguments, two dashes, and the type of its result, all on one line. C's `double hypot(double x, double y)` takes two doubles and gives one back, and `r` is a double, which Forth keeps on the floating-point stack.

The new word is an ordinary definition, so `HELP` shows what it does to the stacks:

```forth
HELP HYPOTENUSE
\ HYPOTENUSE ( -- ) ( F: r r -- r )
\ c-function HYPOTENUSE hypot r r -- r
\ Calls hypot in C.
```

C's integers have sizes, and the declaration has to give them, since nothing reads the C header. `int` is 32 bits, `int64` is 64, and `n` and `u` are as big as a pointer, which is what C's `size_t` is. An argument is cut to its type's size, as C cuts it, and a result is sign- or zero-extended by its type, so an `int` of -1 comes back as -1.

`C-FUNCTION`'s help lists every type. The rest of this guide meets the ones you'll use most.

## Strings

`s` takes a string from the stack, and C gets a copy of it in UTF-8, ending in a zero byte as C expects. `strlen` counts the bytes in one:

```forth
C-LIBRARY text
C-FUNCTION STRING-LENGTH strlen s -- u
END-C-LIBRARY
S" héllo" STRING-LENGTH .  \ 6
```

The `é` takes two bytes in UTF-8, so there are six. C mustn't keep the copy's pointer after it returns, since the copy is freed then.

As a result, `s` copies the string C gives back into a short-lived string, as `FORMAT` leaves, which lasts until your task runs another word that might make one. `strerror` gives the message for an error number:

```forth
C-LIBRARY errors
C-FUNCTION ERROR-MESSAGE strerror int -- s
END-C-LIBRARY
2 ERROR-MESSAGE TYPE  \ No such file or directory
```

If C gives back NULL, it leaves `0 0`, which is an empty string. For Windows' own functions, which take UTF-16, `ws` does the same in wide characters, and `b` is for bytes rather than text.

## Out-parameters

A C function that gives back more than one value takes pointers to where it should put the others. `*` in front of a type makes it an out-parameter: C gets the address of a place for one, and the word leaves its value after the call, before the result.

`frexp` splits a double into a fraction and a power of two, giving the power through an `int *`:

```forth
C-LIBRARY floats
C-FUNCTION SPLIT-FLOAT frexp r *int -- r
END-C-LIBRARY
8e SPLIT-FLOAT . F.  \ 4 0.5
```

8 is 0.5 times 2 to the 4th, so `SPLIT-FLOAT` leaves 4 on the stack and 0.5 on the floating-point stack.

## Native memory and structs

Memory in Ian's Forth is cells, one character to a cell, rather than the bytes C sees, so C can't use a Forth address. When it needs memory of its own, `NATIVE-ALLOCATE` allocates some, and words such as `NATIVE-L@` and `NATIVE-X!` read and write it in C's sizes: 8, 16, 32 and 64 bits for `C`, `W`, `L` and `X`, and `NATIVE@` for a pointer.

`gmtime`, on Linux and macOS, takes a pointer to a time in seconds, which is 64 bits, and gives back a pointer to a struct of ints with the time's parts. `a` is an address, as a number:

```forth
C-LIBRARY clock
C-FUNCTION UTC gmtime a -- a
END-C-LIBRARY
8 NATIVE-ALLOCATE THROW CONSTANT SECONDS
1000000000 SECONDS NATIVE-X!
SECONDS UTC CONSTANT PARTS
```

The struct starts with the seconds, minutes and hours, then the day of the month, the month counting from 0, and the year after 1900, each an int, so each is 4 bytes after the one before. `NATIVE-L@` reads 32 bits, and `L>S` makes them signed, as an int is:

```forth
: PART ( i -- n )  4 * PARTS + NATIVE-L@ L>S ;
5 PART 1900 + .  4 PART 1+ .  3 PART .  \ 2001 9 9
2 PART .  1 PART .  0 PART .  \ 1 46 40
```

A billion seconds after 1970 was 01:46:40 on the 9th of September, 2001. `gmtime`'s struct belongs to C, so it isn't freed, but the seconds came from `NATIVE-ALLOCATE`, so `NATIVE-FREE` gives them back:

```forth
SECONDS NATIVE-FREE .  \ 0
```

The native words throw exception -9 for an address that no memory can be at, so a NULL pointer, or a field of one, throws rather than crashing, and so does a number that was never an address, which is usually past the highest address a program can have. Any other bad address still crashes, as it would in C:

```forth
0 NATIVE-L@  \ NATIVE-L@: Invalid address.
```

A pointer is 8 bytes, or 4 on 32-bit Windows, while Forth's cells are 8 bytes everywhere, so `NATIVE-CELLS` and `NATIVE-CELL+` give a pointer's size as `CELLS` and `CELL+` give a cell's, for an array of pointers. Here one holds where the seconds and the minutes of `gmtime`'s struct are:

```forth
2 NATIVE-CELLS NATIVE-ALLOCATE THROW CONSTANT PLACES
PARTS PLACES NATIVE!  PARTS 4 + PLACES NATIVE-CELL+ NATIVE!
PLACES NATIVE-CELL+ NATIVE@ NATIVE-L@ L>S .  \ 46
PLACES NATIVE-FREE .  \ 0
```

The other sizes work the same way. `NATIVE-C@`, `NATIVE-W@` and `NATIVE-X@` read 8, 16 and 64 bits, as `NATIVE-L@` reads 32, and `NATIVE-C!` and `NATIVE-W!` store the low 8 or 16 bits of a number. What they read is unsigned, so `C>S` and `W>S` make a signed char or short negative, as `L>S` does for an int. `NATIVE-SF@` and `NATIVE-DF@` read C's `float` and `double` onto the floating-point stack, and `NATIVE-SF!` and `NATIVE-DF!` store them, a `float` keeping only about 7 digits. `>NATIVE` and `NATIVE>` copy between Forth's memory and native memory, a byte for each cell, as `MOVE` copies, for a buffer of bytes that C fills or reads:

```forth
8 NATIVE-ALLOCATE THROW CONSTANT SAMPLE
-2 SAMPLE NATIVE-W!  SAMPLE NATIVE-W@ .  SAMPLE NATIVE-W@ W>S .  \ 65534 -2
0.1E SAMPLE NATIVE-SF!  SAMPLE NATIVE-SF@ F.  \ 0.100000001490116
S" hi" SAMPLE SWAP >NATIVE  SAMPLE PAD 2 NATIVE>  PAD 2 TYPE  \ hi
SAMPLE NATIVE-FREE .  \ 0
```

## Native memory for a word

Memory from `NATIVE-ALLOCATE` stays until `NATIVE-FREE` gives it back, so a word that allocates some for one call, and then throws before it frees it, leaves it allocated. `NATIVE-ALLOCATE-EXECUTE` allocates the memory for a word, runs the word with its address on the stack, and frees it when the word ends, whether it returns or throws. `YEAR-OF` asks `gmtime` for the year of a time, with the seconds in 8 bytes that only last as long as the call:

```forth
: SECONDS-YEAR ( n a -- year )  TUCK NATIVE-X!  UTC 20 + NATIVE-L@ L>S 1900 + ;
: YEAR-OF ( n -- year )  8 ['] SECONDS-YEAR NATIVE-ALLOCATE-EXECUTE ;
1000000000 YEAR-OF .  \ 2001
```

The memory is gone once the word ends, so neither the word nor C may keep its address, and a function that does, such as one that registers a buffer to write into later, needs memory from `NATIVE-ALLOCATE` that the program frees when the library is done with it.

## C's global variables

Some libraries keep a setting or a result in a global variable rather than handing it over through a function. `C-VALUE` declares a word that leaves the variable's value, with a type as `C-FUNCTION` takes, and reads it each time, so it sees what C has changed since. `C-VARIABLE` leaves the variable's native address instead, for the native words to read and write. On Linux and macOS, C's `environ` points to the program's environment variables, an array of strings that ends with NULL, and `opterr` stops `getopt` printing its own messages when it's 0:

```forth
C-LIBRARY globals
C-VALUE ENVIRONMENT environ -- a
C-VARIABLE GETOPT-ERRORS opterr
END-C-LIBRARY
: ENTRY ( n -- a )  NATIVE-CELLS ENVIRONMENT + NATIVE@ ;
: COUNT-ENTRIES ( -- n )  0 BEGIN  DUP ENTRY WHILE  1+  REPEAT ;
COUNT-ENTRIES 0> .  0 ENTRY NATIVE>STRING S" =" SEARCH NIP NIP .  \ -1 -1
GETOPT-ERRORS NATIVE-L@ .  0 GETOPT-ERRORS NATIVE-L!  GETOPT-ERRORS NATIVE-L@ .  \ 1 0
```

`opterr` is an int, so `NATIVE-L@` and `NATIVE-L!` read and write it. Both words look the variable up as they're declared, so a name that none of the libraries has throws -295 straight away, rather than when the word runs. `OPTIONAL` before the declaration puts that off until the word is used, for a variable that only some versions of a library have:

```forth
C-LIBRARY newer
OPTIONAL C-VALUE NEWER-SETTING no_such_setting -- int
END-C-LIBRARY
NEWER-SETTING  \ NEWER-SETTING: C function not found: no_such_setting isn't in C's standard library.
```

## Callbacks

Some C functions take a pointer to a function that they call. `C-CALLBACK` defines a word that turns an xt into one. `qsort` sorts an array, calling a function to compare two of its items:

```forth
C-LIBRARY sorting
C-FUNCTION QSORT qsort a u u func -- void
END-C-LIBRARY
C-CALLBACK COMPARISON a a -- int
```

`COMPARISON` takes an xt and leaves a function pointer, which C calls with two addresses, expecting an int back. Here's a word to compare two ints, and one to print an array of them from native memory:

```forth
: BY-SIZE ( a1 a2 -- n )  SWAP NATIVE-L@ L>S  SWAP NATIVE-L@ L>S  - ;
: .INTS ( a n -- )  0 ?DO  DUP I 4 * + NATIVE-L@ .  LOOP  DROP ;
```

`qsort` takes the array, how many items it has, how big each is, and the function. `SORT-THREE` fills an array of three in the memory that `NATIVE-ALLOCATE-EXECUTE` gives it, and sorts them. `qsort` is done with the callback when it returns. So `SORT-THREE` then frees it with `FREE-CALLBACK`:

```forth
: SORT-THREE ( a -- )
    ['] BY-SIZE COMPARISON {: numbers sorter :}
    30 numbers NATIVE-L!  10 numbers 4 + NATIVE-L!  20 numbers 8 + NATIVE-L!
    numbers 3 4 sorter QSORT  sorter FREE-CALLBACK  numbers 3 .INTS ;
12 ' SORT-THREE NATIVE-ALLOCATE-EXECUTE  \ 10 20 30
```

The function pointers come from a pool that's compiled into Ian's Forth. It has 16 for each kind of result. Making one for the same xt again gives the same pointer. So a word can make one each time it runs. Ian's Forth never gives that pointer to another callback while C might still call it. `MARKER` retires the callbacks made since it. An interpreter retires all of its own when its program ends. C can still call a retired callback. It gives C 0, as one whose word was forgotten does. The call into C then throws -305. The slot is never used again. A program that runs out gets -296.

Once a library has let go of a callback, `FREE-CALLBACK` frees its slot for another. A library that keeps one lets go when you close what holds it. SQLite keeps its progress handler until you close the database. Each time you made the pointer needs its own `FREE-CALLBACK`. Freeing one that C still holds is like freeing memory that's still in use. C may then run whichever callback takes the slot.

The packages that come with Ian's Forth free theirs. So one process can run program after program if the programs free theirs too. `ians-forth --test` runs each file in an interpreter of its own. A [.NET program](Embedding.md) can make and dispose of as many interpreters as it likes.

A `THROW` out of the xt can't pass through C. Instead the callback puts the stacks back as `CATCH` does and gives back 0. Those are the data, floating-point, big-integer and return stacks. The `THROW` happens when the C function returns to Forth. A callback that `MARKER` retired throws its -305 the same way. A library that kept a callback from a program that has ended gets the same -305 if it calls it while a later program is calling into C. A callback has to come from the thread that called into C, which is where Forth is waiting. Some libraries call their callbacks from threads of their own, and Forth can't run there, so that ends the program with a message. Those libraries usually have other ways in, as audio libraries have blocking reads and writes beside the callback they run on their audio thread.

Many libraries take a value that a callback gives back as a request to stop, and it isn't always 0, so `ON-THROW` after `C-CALLBACK` sets the value that the callback gives back when its word throws. `ftw`, on Linux and macOS, walks a folder, calling a function for each file, and stops as soon as the function gives back anything but 0:

```forth
C-LIBRARY walking
C-FUNCTION WALK ftw s func int -- int
END-C-LIBRARY
C-CALLBACK VISITOR s a int -- int
-1 ON-THROW
VARIABLE VISITS
: VISIT ( addr u a n -- n )  2DROP 2DROP  1 VISITS +!  100 THROW ;
' VISIT VISITOR CONSTANT VISITING
: WALK-HERE ( -- n )  S" ." VISITING 4 WALK ;
' WALK-HERE CATCH .  VISITS ?  \ 100 1
VISITING FREE-CALLBACK
```

Without `ON-THROW`, `VISIT` would give back 0, which tells `ftw` to go on, so it would run for every file in the folder before the `THROW` happened. The value differs from library to library: libcurl's read callback gives back `CURL_READFUNC_ABORT`, which is `$10000000`, so that a failed read stops an upload rather than ending it as though the file were done. If C calls the callback again before it returns, the word runs again, and the first `THROW` is the one that happens.

## Handles

Most of the pointers that a library gives back are only ever passed back to it, such as SQLite's database or C's open file. `C-HANDLE` makes a type for them, and the words that use it leave a handle where C gave a pointer, as tables and JSON values are handles:

```forth
C-LIBRARY stdio
C-HANDLE stream
C-FUNCTION OPEN-STREAM fopen s s -- stream
C-FUNCTION PUT-STRING fputs s stream -- int
C-FUNCTION CLOSE-STREAM fclose ~stream -- int
END-C-LIBRARY
```

A word that takes a `stream` takes a handle, and passes its pointer. `~stream` does the same, and also releases the handle when the function returns, since `fclose` frees what it points to:

```forth
S" note.txt" S" w" OPEN-STREAM CONSTANT NOTE
S" Hello" NOTE PUT-STRING DROP
NOTE CLOSE-STREAM .  \ 0
S" note.txt" SLURP-FILE TYPE  \ Hello
```

Passing a released handle, a handle of another type or another `C-LIBRARY`'s, or a number that was never a handle throws exception -269, rather than handing C a bad pointer:

```forth
NOTE CLOSE-STREAM  \ CLOSE-STREAM: Requires a stream from stdio.
```

Use `a` instead for the pointers that you read and write yourself with the native words, as with `gmtime`.

## Errors

C functions say they failed in their results, and many leave the reason in `errno`, or on Windows in `GetLastError`. Ian's Forth reads it as soon as each function returns, and `ERRNO` leaves it:

```forth
C-LIBRARY files
C-FUNCTION OPEN-FILE-C fopen s s -- a
END-C-LIBRARY
S" missing.txt" S" r" OPEN-FILE-C .  \ 0
ERRNO .  \ 2
ERRNO ERROR-MESSAGE TYPE  \ No such file or directory
```

## Functions like printf

A variadic function, such as `printf`, takes arguments that its declaration doesn't type, and C passes those differently. `va` marks where they start, and the types after it are the ones you'll pass:

```forth
C-LIBRARY printing
C-FUNCTION SNPRINTF snprintf a u s va int r -- int
END-C-LIBRARY
32 NATIVE-ALLOCATE THROW CONSTANT SCRATCH
SCRATCH 32 S" %d items at %.2f" 3 1.5e SNPRINTF .  \ 15
SCRATCH NATIVE>STRING TYPE  \ 3 items at 1.50
```

`NATIVE>STRING` reads up to the zero that ends the text. `NATIVE>BYTES` copies as many bytes as you say instead, for text that a function gives the length of, or for data that isn't text, and `UTF8>` turns the bytes into text:

```forth
SCRATCH 15 NATIVE>BYTES UTF8> TYPE  \ 3 items at 1.50
```

`NATIVE>TEXT` does both at once, and reads the bytes as a file opened without `BIN` does, so a character that isn't UTF-8 becomes the replacement character rather than throwing, since text from a library isn't always valid:

```forth
SCRATCH 15 NATIVE>TEXT TYPE  \ 3 items at 1.50
SCRATCH NATIVE-FREE .  \ 0
```

A declaration gives one set of types, so a function called with different ones needs a declaration for each. On Windows, `snprintf` and the rest of the `printf` family are inline functions that the C library doesn't export, but the older `msvcrt` has `sprintf`.

## Functions that wait

Only one task runs at a time, so a C function that waits, such as one that reads from the network, stops every task until it returns, as a word in a tight loop would. `BLOCKING` after a declaration lets the other tasks run while the function is in C. `usleep`, on Linux and macOS, waits for a number of microseconds:

```forth
C-LIBRARY clock
C-FUNCTION NAP usleep uint -- int
BLOCKING
END-C-LIBRARY
VARIABLE TICKS
TASK COUNTING  COUNTING CONSTRUCT
:NONAME ( -- )  100 0 DO  1 TICKS +!  PAUSE  LOOP ; COUNTING START-TASK
200000 NAP DROP  TICKS @ .  \ 100
```

The other task counted to 100 while `NAP` waited. Without `BLOCKING`, it wouldn't have counted at all.

Another task can then call into C while the function is still in it, so use `BLOCKING` only for libraries that allow calls from several threads at once. It isn't the default, because taking the turn back means waiting for whichever task has it to `PAUSE`, which would slow down a loop of short calls.

Nothing can stop a C function partway, so Ctrl+C, a `TIMEOUT-EXECUTE` whose time runs out, and `KILL` wait for a `BLOCKING` function to return, and then throw exception -28, -292 or -299 as it does. The other tasks keep running until then. Here the time runs out after 50 milliseconds, and `NAP` still sleeps for all 200 before the -292:

```forth
: LONG-NAP ( -- )  200000 NAP DROP ;
: TRY-NAP ( -- )  50 ['] LONG-NAP TIMEOUT-EXECUTE ;
' TRY-NAP CATCH .  \ -292
```

A function that isn't `BLOCKING` keeps the turn until it returns, so the other tasks wait for it too, but Ctrl+C and the time limit still land as it returns.

A function that calls a callback over and over can stop sooner. `STOP-POINT` throws the -28, -292 or -299 that's waiting, and does nothing otherwise, so in a callback it makes the callback give back its `ON-THROW` value, which tells a library that stops at that value to return. SQLite calls a progress handler every few hundred steps of a query, and interrupts the query when the handler gives back anything but 0:

```forth
C-CALLBACK PROGRESS a -- int
1 ON-THROW
: CHECK-IN ( a -- n )  DROP STOP-POINT 0 ;
```

`STOP-POINT` doesn't give other tasks a turn, as `PAUSE` does, so it's safe in a callback of a function that isn't `BLOCKING`, whose library might not allow another task to call it before the function returns.

When Ctrl+C has come and its -28 hasn't been thrown yet, or the time is up, a `BLOCKING` function isn't called at all, and the exception is thrown instead, so a program that's stopping doesn't start a wait that might never end. A `CATCH` inside `TIMEOUT-EXECUTE` doesn't change that, since the time stays up until `TIMEOUT-EXECUTE` finishes. The releases of a scope are the exception: they run with the limit lifted, so a release that closes a port or frees memory through C, as `CLOSE-LATER` on a serial port does, still makes its C calls. So a C call that has to happen after the time is up, such as one that frees what a library made, belongs in a release that `EXECUTE-LATER` registers, rather than after a `CATCH`, where it would throw -292 again.

On Linux and macOS, a signal can make a function that waits return early instead. `usleep` returns -1 when Ctrl+C comes while it sleeps, with `ERRNO` at 4, which is `EINTR`, and so do `poll` and `select`. Ian's Forth throws -28 as such a function returns, `BLOCKING` or not, so a program doesn't carry on as though the function had finished, and the same goes for SIGTERM and SIGHUP. A program that takes its signals from `SIGNALS` gets the early return and the signal on its channel instead, and its own code decides what to do.

Each task has its own thread, so a library that has to be called from the same thread every time, as some GUI toolkits do, can be used from one task only.

## Libraries

`ADD-LIB` names a library for the declarations after it to look in, in the order they were named, before C's standard library. A bare name such as `sqlite3` means `libsqlite3.so` on Linux, `libsqlite3.dylib` on macOS, or `sqlite3.dll` on Windows. A name with a dot or a slash is used as it is, which is how you'd name the versioned files that Linux keeps, such as `libsqlite3.so.0`.

A library that isn't there is skipped, so a binding names each platform's:

```forth sqlite.fth
C-LIBRARY sqlite
S" libsqlite3.so.0" ADD-LIB
S" sqlite3" ADD-LIB
S" winsqlite3" ADD-LIB
C-HANDLE db
C-FUNCTION SQLITE3-OPEN sqlite3_open_v2 s *db int 0 -- int
C-FUNCTION SQLITE3-ERRMSG sqlite3_errmsg db -- s
C-FUNCTION SQLITE3-CLOSE sqlite3_close_v2 ~db -- int
END-C-LIBRARY
```

`0` passes NULL without taking anything from the stack, as `sqlite3_open_v2` takes for its last argument here. `C-FUNCTION` looks its function up at once, so a misspelled name stops the file from loading, with exception -295 naming the libraries it looked in:

```forth
C-LIBRARY counting
C-FUNCTION STRING-LENGTH strlenn s -- u  \ C-FUNCTION: C function not found: strlenn isn't in C's standard library.
END-C-LIBRARY
```

A library that can't be found doesn't stop the file, so a package can name each platform's library and the ones that aren't there are skipped. `LIB-ERROR` leaves why the last one wasn't found, such as "Library not found: libweather.so.9 (libweather.so.9 can't be loaded).", where what's in the brackets comes from the system's loader and differs from one system to another:

```forth
C-LIBRARY weather
S" libweather.so.9" ADD-LIB
END-C-LIBRARY
LIB-ERROR NIP 0> .  \ -1
```

A function that only newer versions of a library have, such as SQLite's `sqlite3_error_offset`, which came in version 3.38, would stop the file from loading with an older one. `OPTIONAL` before the declaration defines the word anyway, and the word throws -295 when it runs instead:

```forth
C-LIBRARY newer
OPTIONAL C-FUNCTION NEWER-LENGTH no_such_strlen s -- u
END-C-LIBRARY
S" hello" ' NEWER-LENGTH CATCH . 2DROP  \ -295
```

A package can then load with either version, and only the words that need the newer function fail. `CATCH` tells a program whether the library has it, and so does `LIB-SYM` in the library that `OPEN-LIB` loads.

A bare name is looked for in `lib/linux-x64/` beside the file that's loading, or the folder named for the platform you're on, then wherever the system looks for libraries, and on macOS in Homebrew's `/opt/homebrew/lib`, where the system doesn't look. Libraries stay loaded until the program ends, since C might still hold a callback into Forth. Loading a library again gives the one that's loaded, and loading one with the same file name from another folder throws exception -297, since two copies of the same code in one program can do harm. SQLite's own list of ways to corrupt a database includes two copies of SQLite in one program, for example.

When a function has another name on some systems, or its constants differ, `S" PLATFORM" ENVIRONMENT?` leaves the name of the platform you're on, as the folders in `lib/` name it, and `[IF]` chooses the declarations. C's standard library on Windows names `getpid` `_getpid`, for example, so this file declares whichever the platform has:

```forth process.fth
S" PLATFORM" ENVIRONMENT? DROP  S" win-" STRING-PREFIX? CONSTANT WINDOWS?
C-LIBRARY process
WINDOWS? [IF]
    C-FUNCTION PROCESS-ID _getpid -- int
[ELSE]
    C-FUNCTION PROCESS-ID getpid -- int
[THEN]
END-C-LIBRARY
```

```forth
REQUIRE process.fth
PROCESS-ID 0> .  \ -1
```

The `serial` package that comes with Ian's Forth works this way, with one binding of the C library's terminal functions for Linux and macOS, whose constants differ between the two, and one of kernel32's for Windows. `ians-forth --check` and the editor check every platform's branch wherever they run, so a definition in the Windows branch whose stack comment disagrees with its code is reported on Linux too. On 32-bit Windows, Windows' own functions use the stdcall convention rather than C's, so `STDCALL` after a declaration marks one, and it changes nothing on the other platforms, so the declaration needs no branch of its own.

`OPEN-LIB` and `LIB-SYM` load a library and look up a function in it without declaring anything, and `C-FUNPTR` declares a word that calls the function at an address on the stack, such as one `LIB-SYM` gave or one in a struct.

A library runs in the program's process, so it shares the current folder that `SET-DIR` changes, but not the environment that `SETENV` changes. Ian's Forth keeps its own copy of the environment, which `GETENV` reads and the programs it runs are given, while `getenv` in C reads the one the program started with. A variable that a library reads, such as one that names its settings file, is set before Ian's Forth starts, or the value is passed to the library as an argument.

## Shims

Some of C can't be called from a declaration. Macros don't exist once the library is compiled, structs passed by value aren't one of the types, and inline functions aren't exported. A shim is a small C file of plain functions that do those things, compiled into a library of its own:

```c
#include <sqlite3.h>

int shim_sqlite_transient_text(sqlite3_stmt *statement, int column, const char *text) {
    return sqlite3_bind_text(statement, column, text, -1, SQLITE_TRANSIENT);
}
```

`SQLITE_TRANSIENT` is a macro, and it asks SQLite to copy the text, which an `s` argument needs, since its copy is freed when the function returns. Compile it into a library with the platform's C compiler:

```sh
cc -shared -fPIC -o lib/linux-x64/libsqlite-shim.so shim.c -lsqlite3
```

Then `S" sqlite-shim" ADD-LIB` finds it beside the file that declares it. A shim is worth writing when there's no other way, but each one has to be compiled for every platform, so try the library's own functions first.

## Packages that bind a library

A package that binds a library is ordinary Forth, and the [package tutorial](WritePackage.md#binding-a-c-library) writes one. Keep the words `C-FUNCTION` defines private, and make public only words that check their arguments first, as C#'s classes for SQLite sit over the raw calls. Nothing checks a declaration against the library's header, so a wrong one crashes rather than throwing, and a package should have a test for every declaration.

A package carries a library only for the platforms that don't have it, in a folder for each named as Ian's Forth's own downloads are, such as `lib/linux-x64/` and `lib/win-x64/`, with the library's license beside it. `--get` fetches them with the rest of the package, and `--build` puts the running platform's into the program it builds, which writes each to your cache folder the first time it loads it.

A carried library can need only system libraries or others in the same folder. Windows looks in that folder for them, but on Linux and macOS the library has to be built to look there, with `-Wl,-rpath,'$ORIGIN'` on Linux and `-Wl,-rpath,@loader_path` on macOS.

A C library should belong to one package, and other packages that need it should `REQUIRE` that package rather than carrying a copy of their own, which would throw exception -297.

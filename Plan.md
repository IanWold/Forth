# Extensions plan

This plan adds words to Ian's Forth so it's useful for everyday programming: shell scripts, text and data processing, networking, pictures in the terminal, and better tools for writing Forth.
None of it changes standard behavior, so the standard's test suite must keep passing throughout.
Each iteration ends with working, tested code that you review and commit before asking for the next one.

## Status

| # | Iteration | Needs | Status | Binary size |
|---|---|---|---|---|
| 1 | Streams and binary files | | Committed | 3,829,544 bytes |
| 2 | Scripting I/O | 1 | Committed | 3,866,696 bytes |
| 3 | Files and folders | | Committed | 3,932,936 bytes |
| 4 | Command-line modes | 1 | Committed | 3,999,016 bytes |
| 5 | Strings and sorting | | Committed | 4,040,152 bytes |
| 6 | Regular expressions | 5 | Committed | 4,493,048 bytes |
| 7 | Numbers and big integers | | Committed | 4,649,352 bytes |
| 8 | Collections | 5 | Committed | 4,686,408 bytes |
| 9 | Extension word lists and JSON | 5, 8 | Committed | 4,777,064 bytes |
| 10 | CSV and encodings | 1, 9 | Committed | 4,842,936 bytes |
| 11 | Networking | 1, 9 | Committed | 8,753,416 bytes |
| 12 | Terminal styles | | Committed | 8,786,264 bytes |
| 13 | Pictures in the terminal | 9, 12 | Committed | 8,848,120 bytes |
| 14 | Developer tools | | Committed | 8,906,344 bytes |
| 15 | Stack-effect checking | 1 | Committed | 8,931,176 bytes |
| 16 | Serial ports | 1 | Done, awaiting review | 8,985,480 bytes |
| 17 | More networking | 11 | Not started | |

Before iteration 1, the binary was 3,833,640 bytes (linux-x64).
Iterations 16 and 17 each start with a spike whose result gets reported before the rest is built.
Cooperative tasks were dropped, because the Tasks word set (Words.Tasks.cs and Scheduler.cs) already adds cooperative multitasking.

## How each iteration runs

1. Check that `git status` is clean apart from Plan.md, which stays uncommitted, so the previous iteration was committed. Mark it Committed in the table. If it isn't clean, ask.
2. Read the iteration's section. Decisions marked **Recommended** go ahead as written unless you've changed them in this file. Decisions marked **Open** get asked about before any code is written.
3. Check every name marked (Gforth) against Gforth's manual, and match its stack effect. They were written from memory.
4. Write the words, their help text and their tests, then run `dotnet test` until it passes.
5. Take the measurements below.
6. Mention the new words in Docs/Extensions.md (Beyond the standard), in prose rather than a list, and show them at work in the guide in Docs that covers them. Update this file's status table and memory.
7. Report what changed, any decision made along the way, and the measurements. Don't commit.

### Conventions for new words

- **Names:** use Gforth's name and stack effect when Gforth has the word, then SwiftForth's. Otherwise pick a name that reads well in Forth and doesn't clash with a standard word.
- **Help text:** the stack effect on the first line, then plain text with one sentence per line. Examples are indented four spaces, with output after `  \ `, and HelpTests runs them. Include "X isn't part of the Forth 2012 standard, so other Forths may not have it." and a See also line.
- **Code:** each word's logic goes inline in its dictionary entry, with helpers only when several words share them. No comments. Use `[Inline]` on helpers that hot words use.
- **Strings a word leaves:** short derived strings are transient, like GETENV's. Whole files, command output and HTTP bodies are ALLOCATEd and freed by the caller, like Gforth's SLURP-FILE.
- **Failures:** words that work like the file words return an ior. Everything else THROWs. New throw codes continue the -256-and-down range in Errors.cs.
- **Word sets:** each iteration names the WordSet its words go in. A new WordSet gets its own reference page on the site automatically.

### Tests

- Behavior goes in a `Forth.Tests/Programs/<area>test.fth` written in tester.fth style, listed in runtests.fth.
- Command lines, standard input and exit codes go in `Programs/scripts/`. Iteration 1 extends ScriptTests to support them.
- REPL behavior goes in `Programs/prompt/`.
- HelpTests runs every help example.

### Measurements

- Record the binary size of the native AOT build (`dotnet publish -c Release`) in the status table after each iteration.
- If anything adds more than about 0.5 MB, report it before finishing the iteration, so you can decide whether it's worth it.
- Measure speed only when an iteration touches a hot path: Run, Stack, Memory, file I/O or the compiler. Use the classic benchmarks and the 100k-definition load, side by side with the previous commit, on AC power, pinned to one core. Differences under 10% are noise.

## Iterations

### 1. Streams and binary files

Any stream can be a file id, and binary files can be read and written byte by byte.
STDIN, STDOUT and STDERR go in System; the BIN change is in Files.

Words:
- `STDIN`, `STDOUT`, `STDERR` ( -- fileid ) (Gforth)

Changes:
- The file table in State.cs holds a small channel type instead of FileStream. A channel wraps a stream and knows whether it's binary and whether it can seek. Every file word goes through it, and the words that seek return their ior on a stream that can't.
- ReadCode backs up with `stream.Position` when it meets invalid UTF-8, which a pipe or socket can't do. The channel keeps its own small read buffer instead.
- STDIN reads through Input's TextReader, so KEY, ACCEPT and READ-LINE on STDIN don't steal each other's buffered input.
- STDOUT writes through Output, so the ok line still knows where the cursor is.
- STDERR flushes Output before writing.
- BIN now means one byte per character, with no UTF-8 decoding or encoding. BIN's meaning is up to each system, so the change is standard-safe.

Decisions:
- **Recommended:** writing a character above 255 to a BIN file writes its low 8 bits instead of failing.
- **Recommended:** CLOSE-FILE on STDIN, STDOUT or STDERR returns 0 and does nothing.

Tests:
- Extend ScriptTests so a script can give its standard input (`\ Input:` lines), its expected exit code (`\ Exit code:`), and its expected standard error. Today ScriptTests requires standard error to be empty.
- filetest round-trips all 256 byte values through a BIN file.

Measure: read speed for READ-FILE and READ-LINE, since both now go through the channel.

### 2. Scripting I/O

Words (System):
- `(BYE)` ( n -- ) (Gforth): leaves Ian's Forth with exit status n.
- `SH-GET` ( addr u -- addr2 u2 ) (Gforth): runs a command and leaves its output. It also sets `$?`.
- `OPEN-PIPE` ( addr u fam -- fileid ior ) and `CLOSE-PIPE` ( fileid -- n ior ) (Gforth): give a command's output (R/O) or input (W/O) as a file id. CLOSE-PIPE leaves the command's exit status.
- `SLURP-FILE` ( addr u -- addr2 u2 ) and `SLURP-FID` ( fileid -- addr u ) (Gforth): leave a whole file, or the rest of a file id such as STDIN.
- `SPIT-FILE` ( addr1 u1 addr2 u2 -- ): writes string 1 to the file named by string 2, replacing it.
- `EACH-LINE` ( xt fileid -- ): runs xt ( addr u -- ) on each remaining line.

Decisions:
- **Recommended:** SLURP-FILE and SPIT-FILE throw on failure, as Gforth's SLURP-FILE does.
- **Recommended:** the line EACH-LINE passes is only valid during that call, because the buffer is reused. That way reading a line costs no allocation.
- **Recommended:** (BYE) also leaves the REPL. Uncaught errors still exit with 1.
- **Decided:** SPIT-FILE. Gforth has no word that writes a whole file.
- **Decided:** the caller FREEs SH-GET's output, like SLURP-FILE's. Gforth keeps it until the next SH-GET instead, and the help text says so.

Notes: SYSTEM, SH-GET and OPEN-PIPE share the shell setup (`cmd` or `sh`), so it becomes a shared helper. Check that Ctrl+C during SH-GET leaves the REPL usable.

Done: Gforth has no EACH-LINE either. When output isn't the console, a W/O pipe's command output is collected on a thread and printed at CLOSE-PIPE; ReadToEndAsync cost 223 KB of binary. Open files are flushed when Ian's Forth ends, which fixed lost writes in scripts that never close a file. Pipes aren't closed at exit, so a command like `tail -f` can't hang it.

### 3. Files and folders

Words (System):
- `GET-DIR` ( addr1 u1 -- addr2 u2 ) and `SET-DIR` ( addr u -- ior ) (Gforth)
- `OPEN-DIR` ( addr u -- dirid ior ), `READ-DIR` ( addr u1 dirid -- u2 flag ior ) and `CLOSE-DIR` ( dirid -- ior ) (Gforth)
- `MAKE-DIR` ( addr u -- ior ): creates the folder, including any missing parent folders.
- `DELETE-DIR` ( addr u -- ior )
- `FILE-EXISTS?` and `DIR-EXISTS?` ( addr u -- flag )
- `FILENAME-MATCH` ( addr1 u1 addr2 u2 -- flag ) (Gforth): checks a name against a glob pattern.
- `GLOB` ( xt addr u -- ): runs xt ( addr u -- ) on every path matching a pattern such as `src/**/*.fth`.

Decisions:
- **Recommended:** GLOB supports `*`, `?`, and `**` across folders, and gives paths in sorted order so output is reproducible.
- **Recommended:** SET-DIR changes the process's working directory, which also changes where INCLUDE looks. Check whether blocks.blk is opened before or after SET-DIR could move it.

Tests: build a folder tree in the test workspace.

Done: Gforth's manual has no word to delete a folder or test whether one exists, so DELETE-DIR, FILE-EXISTS? and DIR-EXISTS? keep this plan's names. Gforth's MKDIR-PARENTS also takes permissions, so MAKE-DIR keeps its name, and its help text mentions MKDIR-PARENTS. DELETE-DIR only deletes empty folders. OPEN-DIR reads a sorted snapshot, and READ-DIR leaves out . and .., and reads a name that didn't fit again next time. FILENAME-MATCH and GLOB are case-sensitive. GLOB's * and ? skip names that start with a dot, as shells do, and ** doesn't follow links to folders. The folder words' iors are -262 to -267, and THROW now has messages for -256 to -267. blocks.blk was opened lazily from the current folder, so a SET-DIR before the first block moved it: it now always stays in the folder where Ian's Forth started. INCLUDE resolved a relative file's folder again after SET-DIR, so it looked in the wrong place: each file now remembers its folder when it's opened.

### 4. Command-line modes

These change Program.cs and its usage text:
- `-e CODE` runs code. It can be given several times and mixed with files, which run in order, as in Gforth. `ians-forth -e "2 3 + ."` prints 5.
- `-n CODE` runs code once for each line of standard input, with the line on the stack as addr u. A `-e` before `-n` runs first, and a `-e` after it runs at the end of input, like awk's BEGIN and END. The stack carries over between lines, so this works like `wc -l`: `ians-forth -e 0 -n '2DROP 1+' -e .`
- `--watch FILE` runs FILE, then runs it again in a fresh interpreter each time a `.fth` file in its folder changes, until Ctrl+C.
- `--build FILE -o OUT` writes OUT, a copy of ians-forth with the program attached at the end. OUT runs FILE when started, its arguments go to NEXT-ARG, and `0 ARG` is OUT's name. At startup, every binary reads its last few bytes to look for an attached program.

Decisions:
- **Recommended:** `--build` bundles every `.fth` file under FILE's folder, and INCLUDE and REQUIRE look in the bundle before the disk. Finding the INCLUDEs by scanning the source wouldn't be reliable.
- **Decided:** on macOS, OUT gets `codesign --sign - --force` and nothing more. It isn't tested on macOS. On Windows, appended data doesn't stop an unsigned binary from running.
- **Decided:** a Scripting page on the site (Docs/Scripting.md) covering iterations 1 to 4. DocsTests runs the examples on every page in Docs. The nav has one Tutorials link, to Docs/Tutorials.md, which links to the basics tutorial (tutorial.html) and to Scripting.

Tests:
- ScriptTests splits `\ Command line:` on spaces, so it needs quoting to handle `-e "2 3 + ."`.
- A test that builds a binary into the workspace and runs it.
- A `--watch` test that edits a file and sees the second run.

Measure: startup time, since every start now reads the end of the binary.

Done: -e and -n are read in order with the other arguments, so NEXT-ARG in a file or in -e code can still use up what follows. -n compiles its code once, as a :NONAME definition, so it can use IF and loops, and runs it on each line read through Input. Its errors say which line of standard input they were on, as in stdin:3:. An unclosed definition after -e is an error, as it is at the end of a file. --watch checks the modification time and size of FILE and every file it INCLUDEd every 200 ms, rather than every .fth file in its folder, so a program that writes .fth files doesn't keep restarting itself. FileSystemWatcher would have cost 290 KB. A change stops a run that's still going, the screen is cleared before each run when output is the terminal, and Ctrl+C ends it. --build bundles every .fth file under FILE's folder apart from dot folders, plus FILE itself, and refuses to write over FILE or ians-forth. INCLUDE in a bundled file looks in the bundle next to that file, then at the bundle's top, then on the disk. Startup went from 1.26 ms to 1.28 ms. -n counts a million lines in 0.21 s, against 0.87 s for EACH-LINE on STDIN. Errors in files that another file INCLUDEs show the full path, which was already the case before iteration 3.

### 5. Strings and sorting

Words go in a new "Text" set (Words.Text.cs), except SORT, which starts a new "Collections" set (Words.Collections.cs).

Words:
- `N>S` ( n -- addr u ): the number as text in BASE.
- `S>N?` ( addr u -- n flag ): reads a single-cell number in BASE, accepting the same prefixes (`#`, `$`, `%`, `'`) and sign as the interpreter.
- `STRING-PREFIX?` and `STRING-SUFFIX?` ( addr1 u1 addr2 u2 -- flag ) (Gforth)
- `TRIM` ( addr1 u1 -- addr2 u2 ): drops spaces at both ends.
- `UPPER` and `LOWER` ( addr1 u1 -- addr2 u2 )
- `SPLIT` ( addr u char xt -- ): runs xt ( addr u -- ) on each piece between the separators.
- `FORMAT` ( i*x addr u -- addr2 u2 ): fills in placeholders, so `3 10 S" %d of %d done" FORMAT` gives "3 of 10 done".
- `$!` ( addr u $addr -- ), `$@` ( $addr -- addr u ), `$+!` ( addr u $addr -- ) and `$FREE` ( $addr -- ) (Gforth): growable strings kept in a variable.
- `SORT` ( addr n xt -- ): sorts n cells in place. xt ( x1 x2 -- flag ) returns true when x1 goes before x2.

Decisions:
- **Recommended:** UPPER and LOWER leave a transient copy rather than changing the string in place, so `S" hi" UPPER TYPE` works on literals.
- **Recommended:** FORMAT's placeholders are `%d` (decimal), `%x` (hex), `%s` (addr u), `%f` (from the float stack, using PRECISION) and `%%`. Arguments are taken in reading order, deepest first.
- **Recommended:** SORT is stable. An error thrown inside xt passes through SORT unchanged.

Done: the names Gforth has (STRING-PREFIX?, STRING-SUFFIX?, $!, $@, $+!, $FREE) match Gforth's source, which was checked instead of its manual because the manual's pages returned 404. N>S, UPPER, LOWER and FORMAT share the eight temporary strings that S" and GETENV use. S>N? uses the interpreter's own number parser and fails on doubles and floats. TRIM removes all white space, such as tabs and the \r of Windows line endings, not only spaces. SPLIT always gives one more piece than there are separators, so an empty string gives one empty piece and a trailing separator gives an empty last piece; Gforth's $ITER, which takes a string variable, skips both. FORMAT's %x is unsigned, with capital digits, %d and %x ignore BASE, %f prints as F. does, and any other letter after % throws -24. The $ words keep the length in the first cell of an ALLOCATEd block and grow it by doubling, and they throw -9 if the variable holds anything other than 0 or one of their blocks. SORT is a bottom-up merge sort of a copy, so the cells are untouched if xt throws. A million cells sort in 0.17 s with ' <, including startup. The binary grew by 41 KB.

### 6. Regular expressions

Words (Text):
- `MATCH?` ( addr1 u1 addr2 u2 -- flag ): tells whether text 1 contains a match for pattern 2, and remembers the match.
- `GROUP` ( n -- addr u ): capture n of the last match, or the whole match for 0. It's empty if there's no such capture.
- `EACH-MATCH` ( addr1 u1 addr2 u2 xt -- ): runs xt ( -- ) for every match. GROUP gives that match's captures.
- `REPLACE-ALL` ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 ): replaces every match of pattern 2 in text 1 with text 3. Text 3 can refer to captures with `$1`.

Decisions:
- **Recommended:** use .NET's regex syntax. Patterns are cached in Regex's own cache, raised to 64 entries. An invalid pattern throws a new code with .NET's message.
- **Recommended:** GROUP leaves a transient copy. .NET reports positions in UTF-16 units, while Forth strings here hold one code point per character, so a copy avoids converting positions.

Measure: binary size before anything else, and report it.

Done: plain Regex added 436 KB before any word was written, and the finished iteration adds 453 KB, under the 0.5 MB limit. SPLIT-MATCHES ( addr1 u1 addr2 u2 xt -- ) was added beyond the plan: it runs xt ( addr u -- ) on each piece between matches, as SPLIT does between characters, and its pieces are part of the same string, with .NET's UTF-16 positions converted to cells. Each task has its own remembered match, kept with CATCH's state in Job, and EACH-MATCH puts back the match from before it started, so EACH-MATCH can run inside another one. A failed MATCH? still replaces the remembered match, so GROUP then leaves empty strings, but an invalid pattern doesn't replace it. The new throw code is -268, "Invalid pattern.", with .NET's own message, such as "Invalid pattern '(' at offset 1. Not enough )'s.". .NET sees characters above U+FFFF as two, so . matches half an emoji, and MATCH?'s help says so. Regex.CacheSize is set in State's constructor, which made no difference to startup. A pattern that backtracks catastrophically, such as ^(a+)+$ on 29 a's and a !, runs until a second Ctrl+C ends Ian's Forth, like any other long-running built-in word. RegexOptions.NonBacktracking finishes it at once, but adds another 474 KB and can't handle backreferences or lookarounds, so it wasn't used. Considered and left out: REPLACE-FIRST, a word that escapes text for use in a pattern, match positions, and named groups by name (.NET numbers them after the unnamed ones, so GROUP still reaches them). Docs/Scripting.md has a new "Matching text" section. A million MATCH? calls on a 40-character line take 0.24 s. EACH-MATCH and SPLIT-MATCHES go through 300,000 matches in a 2.1-million-character string in 30 ms, and REPLACE-ALL in 70 ms.

### 7. Numbers and big integers

The bit and printing words go in Core, next to the other non-standard ones such as CLAMP. Big integers go in a new "Big integers" set (Words.Big.cs).

Words:
- `POPCOUNT`, `CLZ`, `CTZ` and `BYTE-SWAP` ( x -- n ), `ROL` and `ROR` ( x u -- x2 ), and `ARSHIFT` ( n u -- n2 ) (Gforth), built on BitOperations.
- `HEX.` and `DEC.` (Gforth), and `BIN.` ( n -- ): print in base 16, 10 or 2 without changing BASE.
- Big integers live on a third stack, shown in the ok line as `B: <1> ...`, like the float stack:
  - `BIG` ( "digits" -- ) ( B: -- b ): reads a big number. Inside a definition it compiles it as a literal.
  - `>BIG` ( n -- ) ( B: -- b ) and `BIG>` ( -- n ) ( B: b -- ). BIG> throws -11 if the number doesn't fit in a cell.
  - `B+ B- B* B/ BMOD BNEGATE BABS BGCD BSQRT`, plus `B**` ( u -- ) ( B: b -- b^u )
  - `B= B< B0=` ( -- flag )
  - `BDUP BDROP BSWAP BOVER BDEPTH`
  - `B.` ( B: b -- ) prints in BASE. `B>S` ( B: b -- ) ( -- addr u ) leaves the same text.

Decisions:
- **Recommended:** BIG reads its digits in BASE, and B/ rounds toward zero like /.
- **Recommended:** CLEAR, ABORT and QUIT reset the big-integer stack the same way they reset the others.

Done: Gforth's source has ROL, ROR and ARSHIFT as primitives and CTZ in stuff.fs, with the stack effects above, and CTZ of 0 is 64 there too. Gforth's HEX. prints an unsigned number with a $ in front, so HEX. does the same here, and BIN. follows it, printing an unsigned number with a % in front. Gforth has no POPCOUNT, CLZ or byte swap apart from X><, which it marks as internal. The plan used BSWAP for both the byte swap and the big-integer swap. After seeing both versions, you chose to keep BSWAP for big integers, to match FSWAP, and the byte swap is BYTE-SWAP. Added beyond the plan: BROT, because FROT has no match otherwise, and S>B? ( addr u -- flag ) ( B: -- b ), the reverse of B>S, because BIG can only read numbers from the source. Big integers are capped at 16777215 bits, about 5 million decimal digits, so any of them fits in memory as text even in binary. Without a cap, 3 1000000000 B** used over 23 GB before it was killed. B** estimates the size before it starts, and every result over the cap throws -11. Errors leave the big-integer stack as it was. Each task has its own big-integer stack. CLEAR leaves it alone, as it does the float stack, and an error at the prompt empties it with the others. The ok line shortens numbers over 20 digits to their first 10 and a digit count, and shows numbers over 2^20 bits as a bit count, because decimal formatting of the biggest ones takes about 3 s. Bases 10, 16 and 2 use .NET's own parsing and formatting, and the other bases convert 18 or so digits at a time. A pre-existing bug was fixed: a temporary string longer than 16777216 characters, such as a big REPLACE-ALL or FORMAT result, wrote over memory from address 0, including BASE. Transient now returns an error, so those words throw -59 instead. The binary grew by 153 KB. Startup didn't change, and no hot path changed, so the benchmarks weren't run.

### 8. Collections

Words (Collections):
- **Handles:** a handle is an ALLOCATEd address with a C# object attached in State, so FREE releases both. Words that take a handle check it's the right kind and throw a new code if not.
- **Vectors** are plain ALLOCATEd memory. Cell 0 holds the length and the items follow, so `v @` is the length and `v CELL+ v @ ['] < SORT` sorts a vector. They grow with RESIZE, which keeps the same address in this Memory. Anything that changes Memory.TryResize must keep that true.
  - `VECTOR` ( -- v ), `PUSH` ( x v -- ), `POP` ( v -- x ) and `NTH` ( n v -- addr ). NTH checks n against the length.
  - `EACH` ( v xt -- ) with xt ( x -- )
  - `MAP` ( v xt -- v2 ) with xt ( x -- y )
  - `FILTER` ( v xt -- v2 ) with xt ( x -- flag )
  - `REDUCE` ( v x xt -- x2 ) with xt ( acc x -- acc2 )
- **Tables** map strings to cells, using a C# OrderedDictionary attached to a handle.
  - `TABLE` ( -- t ), `TABLE!` ( x addr u t -- ), `TABLE@` ( addr u t -- x flag ), `HAS?` ( addr u t -- flag ), `REMOVE` ( addr u t -- ) and `#KEYS` ( t -- n )
  - `EACH-KEY` ( t xt -- ) with xt ( addr u x -- )

Decisions:
- **Recommended:** tables copy their keys, compare them case-sensitively, and keep insertion order. TABLE@ leaves 0 and false for a missing key.
- **Decided:** these words go in FORTH.
- **Recommended:** TABLE! and TABLE@ instead of PUT and GET, because the Tasks word set already has GET ( a-addr -- ) for mutexes. The names also match ! and @.

Done: none of these names are in Gforth's source with another meaning, except TABLE, which makes a case-sensitive word list there, so TABLE's help says so. Gforth's >STACK and STACK> work on a string variable rather than a block, so PUSH and POP don't follow them, though POP throws -4 on an empty vector as STACK> does. Tables don't use OrderedDictionary after all: its Remove shifts every key stored after the one removed, and removing 100,000 keys from the front took 29 s. Table.cs keeps a Dictionary from key to slot and lists of keys and values in the order they were stored. A removed slot is left empty until more than half are empty, then they're closed up, so the same removals take 15 ms, and lookups use the string's characters without making a C# string. Handles are kept in Memory, next to the segments, so FREE releases both, and an ALLOCATE that reuses the address doesn't see the old table. A table's block has 0 cells, so @ on it throws -9 and it can't pass for a vector or a $ string. Table words given anything else throw the new code -269, "Invalid handle.", with the message "Requires a table.". Vector words throw -9, "Requires a vector.", as the $ words do, since a vector is plain memory. NTH throws -24 for an index outside the vector, and PUSH throws -61 past 16777215 items. A vector made with CREATE works with every vector word except PUSH, which needs ALLOCATEd memory to grow. EACH, MAP, FILTER, REDUCE and EACH-KEY work on a copy of the items or keys taken when they start, so the word they run can change the vector or table. MAP and FILTER give back their new vector if the word throws, and FILTER shrinks its result to fit. EACH-KEY's keys are temporary strings, like GETENV's. outputtest.fth and facilitytest.fth defined their own TABLE and #KEYS, which hid the new words from collectiontest.fth when the suite ran, so they're now SHELF and #FKEYS. Redefining a word that isn't immediate is silent, so programs that already use these names keep working. Docs/Scripting.md has a new "Lists and tables" section, and README's SORT moved from Text to the new Collections bullet. In a Release build, a million PUSHes take 60 ms, EACH, MAP, FILTER and REDUCE each go through a million items in 10 to 20 ms, a million TABLE@ and TABLE! pairs on 1,000 keys take about 260 ms on top of formatting the keys, and storing a million new keys takes 200 ms. The binary grew by 37 KB. ALLOCATE and FREE in a loop and startup time didn't change.

### 9. Extension word lists and JSON

First, word lists for extension sets:
- A WordSet can name a word list. Its words go into that list instead of FORTH, and a word of the same name works like one made by VOCABULARY: it puts the list first in the search order, as in `ALSO JSON`.
- HELP, `--help` and the site still find these words. Their site page says to type `ALSO JSON` first, and Tab completion offers only words in the search order.
- Domain sets get their own lists: JSON here, NET in iteration 11, TURTLE in 13. General-purpose words stay in FORTH.

JSON words (JSON word list), read with paths like `users[0].name`, where an empty path is the root:
- `JSON` ( addr u -- j ): parses text into a handle, using JsonDocument, which works under AOT. It throws on invalid JSON.
- `JSON@` ( j addr u -- n ), `JSONF@` ( j addr u -- ) ( F: -- r ) and `JSON$@` ( j addr u -- addr2 u2 )
- `JSON?` ( j addr u -- flag ): tells whether the path exists.
- `JSON-COUNT` ( j addr u -- n ): how many items an array or object holds.
- `JSON-TYPE` ( j addr u -- n ): the value's type, compared with constants.
- Combined with FORMAT, a program can loop over an array: `i S" users[%d].name" FORMAT`.

Decisions:
- **Decided:** the writer streams into a $-string and keeps track of commas and nesting, so a program never writes a comma itself. Editing a parsed document by path was the other choice.
- **Decided:** the parser is `S>JSON`, like S>N? and S>B?, because `JSON` names the word list, and after `ALSO JSON` a parser of the same name would hide it.
- **Decided:** Ian's Forth parses JSON itself, in Json.cs. JsonDocument measured +197 KB and walks an array from its start for each index, and JsonNode measured +366 KB.

Measure: binary size.

Done: Gforth's source has no JSON words, so none of these names clash. The JSON list holds 25 words, and JSON itself is in FORTH. Added beyond the plan, to round out reading: JSON-KEY@ ( n j addr u -- addr2 u2 ), the nth key of an object, so a program can go through an object's keys as it goes through an array with JSON-COUNT, the constants JSON-NULL to JSON-OBJECT for JSON-TYPE, and JSON>S ( j addr u -- addr2 u2 ), the compact text of any value, which keeps numbers too big for JSON@ whole for S>B?. The writer words are JSON{, }JSON, JSON[, ]JSON, JSON-KEY, JSON$, JSON#, JSONF#, JSON-FLAG and JSON-TEXT, which adds JSON text such as JSON>S gives after checking it's valid. There's no word for null: `S" null" OUT JSON-TEXT` writes one. The writer keeps its state with the $-string's block and reads only the cells added since its last word, so text added with $+! in between counts, such as a "Result: " prefix, and $! starts it afresh. It puts in commas itself, throws the new code -270 when words come in the wrong order, such as a value without a key in an object, and allows a new top-level value after white space, which gives JSON Lines. JSON# writes decimal whatever BASE is, JSONF# writes the shortest form that reads back as the same float, and NaN and infinity throw -270. JSON@ converts numbers exactly, so 9223372036854775808 throws -11 rather than rounding to MAX-INT, and a fraction throws -12, the standard's code for a type mismatch, as reading the wrong type does. Invalid JSON throws -270 with the line and column, a path that isn't written right throws -271, and a missing value -272. JSON? gives false only for a missing value, so a mistyped path still throws. Handles are kept in Memory, as tables are, and FREE releases them; other handles throw -269, "Requires JSON from S>JSON.". Arrays and objects nest up to 1000 deep, and a duplicate key replaces the value in place. Built-in word lists get negative ids, so lists made with WORDLIST still start at 2, as before. HELP and --help find words in lists that aren't in the search order, but ', FIND, POSTPONE and SEE don't, and WORDS and Tab completion show only the search order. collectiontest.fth's `VECTOR VALUE ORDER` hid ORDER from jsontest.fth when the suite ran, so it's now NOTED. Left out: indented output, and editing a parsed document, which the writer replaced. Docs/Scripting.md has a new "JSON" section. In a Release build, writing 100,000 objects (6 million characters) takes 138 ms, S>JSON reads them in 76 ms, reading 100,000 numbers by path takes 32 ms, floats 41 ms and strings 36 ms, and JSON>S of the whole document takes 103 ms. The binary grew by 89 KB, about 39 KB of it help text. $! and $+! in a loop and startup time didn't change.

### 10. CSV and encodings

Words go in a new "Data formats" set, in FORTH:
- `EACH-ROW` ( xt fileid -- ): runs xt ( addr1 u1 ... addrn un n -- ) on each row, following RFC 4180 quoting. Fields are valid only during the call.
- `>HEX` and `HEX>`, `>BASE64` and `BASE64>` ( addr1 u1 -- addr2 u2 )
- `SHA256` ( addr1 u1 -- addr2 u2 ): the hex digest.

Decisions:
- **Recommended:** a `CSV-SEPARATOR` value, a comma by default, so tab-separated files work too.
- **Decided:** encodings treat a string as bytes, one per character, as BIN reads them, and `>UTF8` and `UTF8>` ( addr1 u1 -- addr2 u2 ) convert text to bytes and back. A character above 255 throws. UTF-8 text throughout was the other choice, but it can't hash or encode binary files.
- **Decided:** Gforth's `READ-CSV` ( c-addr u xt -- ), with xt ( c-addr2 u2 field line -- ), goes in as well as EACH-ROW, along with Gforth's `CSV-QUOTE` and `.QUOTED-CSV` ( c-addr u -- ).
- **Decided:** Ian's Forth has its own SHA-256. .NET's measured +96 KB and loads OpenSSL on Linux when first used.
- **Decided:** `>BASE64URL` ( addr1 u1 -- addr2 u2 ), with BASE64> reading either alphabet and missing padding, and `HMAC-SHA256` ( addr1 u1 addr2 u2 -- addr3 u3 ).

Done: Gforth's csv.fs has CSV-SEPARATOR, CSV-QUOTE, READ-CSV and .QUOTED-CSV, and they have its names and stack effects here. Gforth has no hex, base64, UTF-8 or SHA-256 words. Reading csv.fs, Gforth doesn't pass a trailing empty field to xt, as in a,b, so READ-CSV here gives three fields for that line, as RFC 4180 does. A blank line is a row with one empty field in both. EACH-ROW and READ-CSV share one reader, which gave the same rows as Python's csv module for 3,000 random inputs, apart from blank lines, which Python gives as empty rows. It's lenient: text after a closing quote joins the field, a quote inside an unquoted field is kept, and an unclosed quote runs to the end of the file. Line breaks inside quotes are kept as they are, \r\n included, and a byte order mark at the start of the file is skipped. READ-CSV counts rows from 1, and a row with a line break in quotes counts once, as in Gforth. CSV-SEPARATOR and CSV-QUOTE are VALUEs in two new reserved cells, read when EACH-ROW or READ-CSV starts. The encoding words throw -12 for a character outside 0 to 255, with a message that points to >UTF8. >UTF8 and UTF8> run a StreamChannel over a MemoryStream, so they make the bytes WRITE-FILE writes and read them as READ-FILE does, and a byte that isn't valid UTF-8 comes through as it is, which the tests check against SLURP-FILE. >HEX writes lowercase, like sha256sum, and HEX> takes either case. HEX> and BASE64> skip white space. BASE64> reads both alphabets, with or without padding, and >BASE64URL leaves the padding out, as JSON Web Tokens do. Bad hex or base64 throws the new code -273, "Invalid encoding.". Sha256.cs is about 100 lines, checked against the FIPS 180 vectors, a million a's, and Python's hashlib for every length from 0 to 200 bytes. HMAC-SHA256 was checked against RFC 4231, including its 131-byte keys, and 60 random cases. It takes the message, then the key, as SPIT-FILE takes the text, then the name. Both leave hex, so HEX> gives the bytes, for >BASE64 or for the next HMAC's key. State.Transient has an overload that takes cells, so decoded bytes go into memory without a round trip through a C# string. Docs/Scripting.md has new "CSV" and "Bytes, base64 and hashes" sections. Left out: reading CSV from a string rather than a file, writing CSV into a string, and other hashes. In a Release build, EACH-ROW reads 100,000 rows (2.7 MB) and sums a column in 20 ms, startup included, and READ-CSV takes the same. SHA256 hashes 10 MB in about 40 ms, and >BASE64 and BASE64> of 10 MB take about 150 ms together. The binary grew by 64 KB, about 21 KB of it help text. Startup didn't change.

### 11. Networking

Words (NET word list):
- `OPEN-SOCKET` ( addr u port -- fileid ) (Gforth): connects over TCP. The socket works with READ-LINE, WRITE-LINE and CLOSE-FILE.
- `CREATE-SERVER` ( port -- server ) and `ACCEPT-SOCKET` ( server -- fileid ) (Gforth)
- `SERVE` ( xt port -- ): accepts connections one at a time, runs xt ( fileid -- ) on each, and closes it afterwards. It runs until Ctrl+C.
- `HTTP-GET` ( addr u -- addr2 u2 n ): leaves the body and the status.
- `HTTP-POST` ( addr1 u1 addr2 u2 -- addr3 u3 n ): takes the body, then the URL.
- `HTTP-HEADER` ( addr1 u1 addr2 u2 -- ): adds a header to the next request.

Decisions:
- **Recommended:** blocking calls stop on Ctrl+C, through a cancellation token tied to Interrupt, and throw -28.
- **Recommended:** while a network word waits for data, other tasks get a turn, as they do while KEY waits. That way a task can run a server while the program does something else.
- **Recommended:** an HTTP status of 400 or above isn't an exception, since the status says it. Network failures throw new codes.
- **Decided:** HTTP help examples talk to a small server on localhost, which the tests start before HelpTests runs.
- **Recommended:** SERVE stops when xt throws. Its example starts a task that connects to it, and the xt throws once that connection is served.
- Socket examples can stay runnable without the test server. A connection to a server in the same program completes before ACCEPT-SOCKET, because of the kernel's backlog.
- **Decided:** HttpClient, for HTTPS on every platform without another program. It measured +3.8 MB (4.8 to 8.6 MB). Sockets alone measured +153 KB, but SslStream costs as much as HttpClient, because .NET's certificate code pulls in most of System.Net.Http. Running curl and plain HTTP only were the other choices.
- **Decided:** HTTP-GET leaves text, and `HTTP-SAVE` ( addr1 u1 addr2 u2 -- n ) writes a body to a file byte for byte. Bytes for binary content types and text only were the other choices.
- **Decided:** HTTP-HEADER ( addr u -- ) takes one line, as curl -H does, such as `S" Accept: text/csv"`, rather than a value and a name.
- **Decided:** the extras `HTTP-HEADER@` ( addr1 u1 -- addr2 u2 ) for a header of the last answer, `>URL` and `URL>` in Data formats, and an `HTTP-TIMEOUT` value, along with HTTP-PUT, HTTP-PATCH, HTTP-DELETE and HTTP-REQUEST.

Measure: HttpClient's binary size, before anything else.

Done: Gforth's unix/socket.fs has OPEN-SOCKET, CREATE-SERVER, LISTEN, ACCEPT-SOCKET, CLOSE-SERVER, CLOSE-SOCKET, READ-SOCKET, WRITE-SOCKET and HOSTNAME, and they have its names and stack effects here, READ-SOCKET's ( socket c-addr maxlen -- c-addr u ) order included. Gforth has no HTTP words, so none of those names clash. The NET list holds 20 words, NET itself is in FORTH, and >URL and URL> are in Data formats. Gforth's CREATE-SERVER doesn't listen until LISTEN; here it listens at once, on every address for IPv4 and IPv6, and LISTEN only changes the queue, so Gforth programs work and new ones don't need it. Gforth's READ-SOCKET gives up after a timeout and leaves 0, but this one waits until something arrives. Connections are file ids, so READ-LINE, READ-FILE, WRITE-LINE, EACH-LINE, SLURP-FID and EACH-ROW work on them, as UTF-8 text like a file opened without BIN. Servers are file ids too, so CLOSE-FILE closes them, and ACCEPT-SOCKET, LISTEN and CLOSE-SERVER throw -269 for anything else. Ports must be 1 to 65535, or -24. Connecting, accepting, reading, writing and every HTTP request go through Scheduler.Await: with no other tasks it waits on the .NET task and checks for Ctrl+C every 10 ms, and with tasks it marks the job as waiting for the network and yields, and Doze wakes as soon as a pending operation finishes. Writes wait too, so a program can flood a socket that one of its own tasks reads, which deadlocked when writes blocked. Ctrl+C throws -28 from the waiting word, READ-LINE and EACH-LINE included, through an Interruption exception that the reading words turn into -28, and the connection still works afterwards. The plan's cancellation token tied to Interrupt became this polling, which can't race with the flag being reset. SERVE closes each connection after xt, stops when xt throws, and checks for Ctrl+C between connections. HTTP words share one HttpClient without cookies, send User-Agent: ians-forth unless HTTP-HEADER gives one, follow redirects, send an empty body only with POST, PUT and PATCH, and decode the answer as UTF-8 into ALLOCATEd memory. HTTP-HEADER validates the name and refuses line breaks, and content headers such as Content-Type go on the body. Headers are forgotten after each request, whether it worked or not. HTTP-HEADER@ joins repeated headers with a comma and a space. HTTP-TIMEOUT is a VALUE in a new reserved cell, 100000 ms at first, covering the whole request including HTTP-SAVE's download, and 0 means no limit. New codes: -274 "Network failure." for unreachable servers, refused connections, timeouts and ports in use, and -275 "Invalid request." for a URL without http:// or https://, a method with anything but letters, or a bad header. >URL percent-encodes UTF-8 with uppercase digits and leaves letters, digits and -._~, and URL> decodes, leaves + as it is, and throws -273 for a bad %. Tests start a small HttpListener server on port 8765 (Forth.Tests/Utilities/WebServer.cs) for HelpTests, DocsTests, ScriptTests, ReplTests and the suites. nettest.fth covers the sockets, SERVE with tasks on both ends, and every HTTP word, and ReplTests checks Ctrl+C during ACCEPT-SOCKET, READ-LINE on a socket and HTTP-GET, with and without other tasks, and a task serving while the prompt waits. Docs/Scripting.md has a new "The web and sockets" section. Left out, and planned as iteration 17: UDP, TLS for raw sockets, binary sockets, request bodies from files, cookies, and response compression, since gzip measured +1.26 MB more. In a Release build, 1000 GETs to a local server take 66 ms in all, startup included, HTTP-GET of 10 MB takes 111 ms and HTTP-SAVE of it 16 ms, and over a socket EACH-LINE reads 10 MB in 50 ms and SLURP-FID in 115 ms. The binary grew by 3.9 MB: 3.8 MB is HttpClient and TLS, and the rest is about 38 KB of help text and the new code. Startup went from 1.9 to 2.2 ms, as it did for a build that only references HttpClient, so it comes from the bigger image, not the new words.

### 12. Terminal styles

Words go in a new "Terminal" set:
- `FG` and `BG` ( color -- ), with `BLACK RED GREEN YELLOW BLUE MAGENTA CYAN WHITE` ( -- color ), `BRIGHT` ( color1 -- color2 ) and `RGB` ( r g b -- color )
- `BOLD DIM ITALIC UNDERLINE RESET-STYLE` ( -- )
- `FORM` ( -- rows cols ) (Gforth)
- `CURSOR-HIDE` and `CURSOR-SHOW` ( -- )

Decisions:
- **Recommended:** styles do nothing when output isn't a terminal or NO_COLOR is set, like `ls --color=auto`. That keeps piped output and help examples plain.
- **Recommended:** turn on escape handling on Windows for scripts too, not only the REPL.
- **Recommended:** before printing ok, the REPL resets styles and shows the cursor, so a forgotten RESET-STYLE doesn't color the prompt.
- **Decided:** no game for now. An examples folder and a tutorial page were the other choices.
- **Decided:** styles act at once, as planned. Gforth's ansi.fs has BOLD, DIM, ITALIC, UNDERLINE, BLINK and STRIKETHROUGH as constants ( -- attr ) that OR combines with colors from >FG and >BG and ATTR! sends, but they aren't in Gforth's manual.
- **Decided:** `DEFAULT-COLOR` ( -- ), Gforth's documented name, and `RESET-STYLE` as a second name for it.
- **Decided:** the extras `INVERSE`, `STRIKETHROUGH` and `BLINK` ( -- ), which act like BOLD, and Gforth's `AT-DELTAXY` ( dx dy -- ), `SAVE-CURSOR-POSITION` and `RESTORE-CURSOR-POSITION` ( -- ). Gforth's semantic colors, such as ERROR-COLOR, were offered and not chosen.

Done: Gforth's manual has FORM ( -- nlines ncols ), AT-DELTAXY ( dx dy -- ) and DEFAULT-COLOR ( -- ), and they have its names and stack effects here. SAVE-CURSOR-POSITION and RESTORE-CURSOR-POSITION come from Gforth's ansi.fs, which also has BLACK to WHITE as constants, with other numbers than here, and nothing to hide the cursor. Colors are numbers: BLACK to WHITE are 0 to 7, BRIGHT adds 8, any number up to 255 is a color from the terminal's palette of 256, and RGB sets bit 24 above the red, green and blue bytes, so FG and BG send the shortest escape for each and throw -24 for anything else, as BRIGHT does for anything above 15 and RGB for a part outside 0 to 255. Styles reach the output only when it's the program's own standard output, that's a terminal, and NO_COLOR is unset or empty, so piped output, files, help examples, and what tasks print while the prompt waits stay plain. NO_COLOR turns off colors and styles but not the cursor words. Output.cs remembers whether a style or a hidden cursor is in effect, and RestoreTerminal sends the reset and shows the cursor only then. The REPL calls it after each line, before ok or an error, and programs call it when they end, BYE included. Added beyond the plan: Ctrl+C that ends a program restores the terminal too, through a CancelKeyPress handler that Output adds the first time it styles or hides the cursor, so programs that never do don't pay for it. Windows escape handling is turned on the first time a word writes an escape, so it works in scripts as well as the REPL. FORM gives the terminal's size, or LINES and COLUMNS when the output isn't a terminal, or 24 and 80 without them. AT-DELTAXY sends relative cursor moves, which stop at the edges of the screen. Escapes don't change Output's idea of where the line is, so a style at the start of a line doesn't add a blank line before ok or at exit, but cursor moves do, since the column is then unknown. termtest.fth covers the colors, BRIGHT, RGB, their errors, and that nothing but text reaches output that isn't a terminal, through outputtest.fth's PRINTS. TerminalTests.cs checks every escape with an Output made to act as a terminal, along with NO_COLOR, diverted output, the restore, and FORM's environment variables. Under util-linux's script on Linux, it also checks that the prompt restores the terminal before ok and that Ctrl+C restores it for a program, and that test fails without the handler. Docs/Scripting.md has a new "Colors" section. The binary grew by 33 KB, most of it the 27 words' help text, and startup stayed within noise.

### 13. Pictures in the terminal

Words go in a new "Pictures" set. The turtle words go in a TURTLE word list.
- `PLOT` ( xt -- ) ( F: x1 x2 -- ): draws y = xt(x) for x from x1 to x2, where xt is ( F: x -- y ). It uses braille dots (2×4 per character) and labels the range of y.
- `SPARKLINE` ( addr n -- ): one line of ▁▂▃▄▅▆▇█ for n cells.
- Turtle graphics:
  - `FORWARD` and `BACK` ( n -- ), `LEFT` and `RIGHT` ( degrees -- ), `PEN-UP`, `PEN-DOWN` and `HOME` ( -- )
  - `DRAW` ( -- ): shows the drawing in braille.
  - `SAVE-SVG` ( addr u -- ): writes the drawing as SVG.
  - `ERASE-DRAWING` ( -- )

Decisions:
- **Recommended:** pictures size themselves to FORM in a terminal. Otherwise they're a fixed 60×16 characters, so help examples are reproducible.
- **Recommended:** turtle distances and angles are integers, as in Logo.

Done: Gforth has none of these words, so the names are the plan's, and none of them clashed with a word in FORTH. A WordSet puts all its words in one list, so the words are in two sets, each with its own reference page: "Pictures" (PLOT and SPARKLINE, in FORTH) and "Turtle graphics" (the turtle words, in TURTLE, which ALSO TURTLE adds to the search order, like JSON and NET). Canvas.cs holds braille dots, 2 by 4 to a character, and draws lines between them with Bresenham's algorithm; empty cells are spaces and each row is trimmed at the end. In a terminal, PLOT is as wide as the screen less one column and less 12 kept for labels, and PLOT and DRAW are 2 lines shorter than it, so the command stays in view; otherwise both are 60 by 16, which help examples, tests and files get. PLOT calls the word once for each column of dots, joins the points with lines so steep curves stay unbroken, leaves gaps where y isn't finite, labels the top and bottom rows with the largest and smallest y to 3 significant digits, draws a constant as a flat line across the middle with one label, and throws -24 if no y is finite. Errors from the word pass through, and a word that leaves no number throws -45. SPARKLINE scales from the smallest to the largest of the cells, rounding to the nearest of the 8 bars, gives all the lowest bar when they're equal, as the spark shell tool does, and doesn't start a new line, so a label can go on either side. The turtle (Turtle.cs, one per program in State, shared by tasks) starts at 0 0 facing up with its pen down, keeps its position in doubles and its heading in whole degrees from 0 to 359, and records a line for each move with the pen down. Choices made along the way: HOME draws a line on the way when the pen is down, as Logo's HOME does, and the help shows PEN-UP HOME PEN-DOWN for going back without one. ERASE-DRAWING starts over like Logo's CLEARSCREEN: it erases the lines and also puts the turtle home, facing up, with its pen down. DRAW scales the drawing to fit the picture with the same scale across and down, which keeps shapes true because braille dots are about square, then trims the picture to the drawing, so a square comes out 32 characters by 16 lines. SAVE-SVG makes each step a pixel, as in Logo, with y flipped, black 2-pixel round-capped lines on a white background so the picture shows in dark mode, a 2-pixel margin, numbers rounded to 2 decimals, and one path that moves only where the pen was lifted; it throws -37 if it can't write the file. picturetest.fth covers SPARKLINE's bars, PLOT's labels, gaps, errors and fresh line, the turtle words through the SVG they save, and DRAW's pictures. TerminalTests.cs checks under util-linux's script that PLOT and DRAW fit a 50 by 12 terminal, and that test fails when the margin changes. Docs/Scripting.md has a new "Pictures" section. The binary grew by 62 KB, about 22 KB of it the help text, whose examples include a sine wave, a star and an SVG; a Line record instead of tuples and standard number formats instead of custom ones each saved nothing. Startup wasn't on a path this touched and was too noisy to compare on a busy machine.

### 14. Developer tools

Words (Tools):
- `LOCATE` ( "name" -- ) (Gforth): shows a definition's file, line and source, or says it was typed at the prompt.
- `EDIT` ( "name" -- ) (Gforth): opens $VISUAL or $EDITOR at the definition's line.
- `WHERE` ( "name" -- ) (Gforth): lists every definition that uses a word, with file and line. It walks the kept bodies, including quotations.
- `BENCH` ( xt n -- ): runs xt n times and prints the average and fastest time.
- `PROFILE` ( xt -- ): runs xt and prints the calls and time for each colon definition, slowest first.

Changes: each Word gets a location (file and line), set by `:` and `:NONAME`.

Decisions:
- **Recommended:** EDIT doesn't reload. You INCLUDE again, as in Gforth. It passes `+LINE FILE` (which vi, nano and emacs understand), or `-g FILE:LINE` for `code`.
- **Recommended:** PROFILE wraps the Action of every user definition for the run and restores it afterwards, so normal runs pay nothing. Built-ins aren't counted, because they're shared between interpreters. Recursive calls count toward time only at the outermost call.

Measure: the 100k-definition load. Source positions cost 7% before, and locations must stay within noise.

Done: Gforth's manual has LOCATE, EDIT and WHERE, each ( "name" -- ), and they have its names here; the plan doesn't mark BENCH or PROFILE as Gforth's, and Gforth's timing words are UTIME, NTIME and CPUTIME, so those names are the plan's. All five are in the Tools set, after SEE. Each Word has a File (the full path) and a Line. : and :NONAME set them when the definition starts, and, beyond the plan, every other defining word (VARIABLE, CONSTANT, VALUE, CREATE, SYNONYM and the rest) sets them when it defines its word, so LOCATE and EDIT work on those too. The location is the nearest file being loaded, so a definition made by EVALUATE in a file gets the line of the EVALUATE; definitions typed at the prompt, given with -e, piped in or loaded from a block have none. LOCATE prints the path, relative to the current folder when the file is inside it and in full otherwise, and the line, then as many lines of the file as the definition has, as they are now, falling back to the kept definition when the file is gone or shorter. For words that weren't loaded from a file it says "X wasn't loaded from a file." and shows the definition, and for built-ins "X is built in.". EDIT runs $VISUAL, else $EDITOR, else vi (Notepad on Windows) through the shell, as SYSTEM does, so an editor with arguments such as code --wait works. It passes +LINE FILE, or -g FILE:LINE when the program is code, code-insiders or codium, or only the file to Notepad, waits for the editor, and doesn't reload. It throws -32 for a word that wasn't loaded from a file, built-ins included, and -38 if the file is gone. SYSTEM's body became a Command helper that EDIT shares. WHERE walks the kept bodies of every user definition, older shadowed ones included, plus :NONAME words and quotations, and shows each line that uses the word once, with file:line: in front for definitions from files. Files come first, ordered by path and line, then typed definitions in the order they were made, and it says "No definition uses X." when nothing does. ['] X, POSTPONE X, TO X, IS X and ACTION-OF X compiled a literal or an action rather than X itself, so they now compile a Reference (a Word with a Target, in Word.cs) that runs the same way and lets WHERE find them. BENCH runs xt n times and prints "Average …, fastest …", each to 3 significant digits in ns, µs, ms or s. It throws -24 for n below 1, passes on the word's exceptions at once, and checks for Ctrl+C between runs. PROFILE wraps the Action of every user definition for the run and restores them in a finally, so other runs pay nothing. It counts calls and inclusive time, with recursive calls counting toward time only at the outermost call, and prints Calls, Time and Word columns for every word that was called, slowest first, with :NONAME words as :NONAME and quotations as "[: in NAME". The table is printed even when the word throws, and the exception is passed on afterwards. Counting costs two timestamps a call, so short words look several times slower than BENCH shows (SQUARES took 131 µs under PROFILE and 35 µs under BENCH), which the help says. devtest.fth writes a small program into the workspace and INCLUDEs it, so its paths print short. It covers LOCATE (a definition over two lines, VARIABLE, VALUE, SYNONYM, EVALUATE, built-ins, a deleted file), WHERE (each way of naming a word, quotations, :NONAME, RECURSE, a SYNONYM sharing a body, no uses), EDIT's errors, BENCH's runs, output and errors, and PROFILE's rows through MATCH?, and it fails when Define stops recording locations or ['] stops compiling a Reference. ScriptTests runs EDIT with stand-in editors (echo, and a script named code) to check +LINE, -g, VISUAL over EDITOR and an editor with arguments, and scripts/locate.fth checks the relative path for a program run from its folder. README's Debugging bullet became "Debugging and developer tools", and Docs/Tutorial.md's debugging section has a paragraph on LOCATE, WHERE and EDIT and one on PROFILE and BENCH. The binary grew by 57 KB. LINQ sorts and Distinct over value tuples had cost 66 KB more in WHERE and PROFILE, so WHERE sorts with one comparer and PROFILE sorts a list of row numbers. Loading 100k definitions measured 2–3% slower (best 87.6 against 90.2 ms over three interleaved rounds of 30 runs, pinned to one core), within the 10% noise floor, but the laptop was on battery power.

### 15. Stack-effect checking

When a definition's stack comment doesn't match its code, it gets a warning, for example: `: SQUARE ( n -- n*n )  DUP DUP * ;` warns that SQUARE says ( n -- n*n ) but leaves 2 items.

Words (Tools):
- `WARNINGS` ( -- addr ) (Gforth): a variable that is on by default. `0 WARNINGS !` turns warnings off.

Changes:
- The checker takes built-ins' effects from the first line of their help, counting items on each side of `--`, and counts the float stack separately. A word whose effect depends on its data, such as PICK, ROLL, EXECUTE or anything with `i*x`, makes the definition that uses it unchecked.
- Compiling words record the effect of what they compile (literals, strings, locals, DO setup), since those cells have no help text.
- A user definition's effect comes from its own stack comment, or from the checker's inference if it has none, so its callers can be checked too.
- Both sides of IF and ELSE must agree, a loop body must leave the depth unchanged, and every EXIT must agree. Anything else, such as CS-PICK or unbalanced code, skips the check.
- Warnings go to standard error after the ok or compiled line. In files, they give the file and line.

Decisions:
- **Recommended:** always a warning, never an error, so standard programs still load.
- **Recommended:** check only the number of items, not their kinds.

Tests: run the standard suite with warnings on and look at every warning. Each one is either a checker bug or a real mismatch in the suite.

Measure: the 100k-definition load.

Done: Gforth's WARNINGS is ( -- addr ), from gforth-0.2, and its manual lists it under exception handling, with 0 for none, -1 for normal, and -2 to -4 for more warnings or for errors; here any nonzero value turns them on, and the help says so. WARNINGS is in the Tools set, after PROFILE, and its cell is in the State's memory, so each interpreter and the tasks in it share one. Checker.cs holds an Effect class (items taken and left on each stack) and the Checker. Each Word has an Effect, worked out the first time it's needed and kept: a built-in's comes from the first line of its help, VALUEs, VARIABLEs and CREATEd words push one item, and deferred words, EXECUTE, CATCH, EVALUATE, the include and LOAD words and anything with i*x or .. in its help are unchecked. ABORT, QUIT and BYE end the path, so nothing after them counts, and, beyond the plan, so does THROW right after a nonzero literal, since `13 THROW` always throws; this was needed for test words that end in one. Compiling words give what they compile an Effect: literals, strings, locals, TO, IS, ACTION-OF, ['], POSTPONE, DO, I, J, UNLOOP, ENDCASE, structures, +USER, ~~ and BIG, and MARKER words. A stack comment is the first comment with a separate -- in it before any code is compiled. `(` records where it is in the definition's kept text rather than copying it, and each interpreter parses each distinct comment once and keeps the result. Parsing follows the help's notation: one -- per group, an optional leading S: or F:, and beyond the plan S: and F: anywhere on either side, so ( F: x y -- S: flag ) works. Alternatives split by | must agree, quoted text is skipped, d, ud and xd (with digits or primes) count as two cells, and .., ... or i*x makes the definition unchecked. Inference walks the compiled code once, keeping the depth of both stacks at each cell: a forward jump records the depth at its target and every path there must agree, a backward jump must find the depth it left, EXIT jumps to the end, and anything that doesn't line up leaves the definition unchecked. RECURSE uses the definition's own comment. A definition without a comment gets the effect inferred from its code, so its callers can be checked. Beyond the plan: a word made by a DOES> definition gets one item plus the effect of the code after DOES> (two DOES> in one definition give unknown), and a quotation with a stack comment is checked, as "The quotation in NAME". Gforth writes floats in comments without F:, as in ( r1 r2 -- r3 ), so when a definition uses floats and its comment has no F:, the comment is compared with the items on both stacks together, and the definition gets the inferred effect when they match. Locals declarations with -- aren't used as stack comments, because the standard's localstest.fth puts free text after the -- in them. The warning reads "Warning: SQUARE says ( n -- n*n ) but leaves 2 items.", or "takes 3 items and leaves 1", with "on the floating-point stack" for floats, and ":NONAME" for nameless words. In files it starts with the path and the line where the definition starts, and in blocks with "Block 3: "; both print at once, after the current line. Typed code queues its warnings and prints them after the ok or compiled line, after the error message when there is one, and -e and -n print theirs when the code has run. The standard suite with warnings on gives five warnings, each a real mismatch: filetest.fth:107 DEQ says ( d -- f ) but takes 4 items, toolstest.fth:254 (PART-OF-WL) leaves 3 items and :257 PART-OF-WL leaves 1, fpio-test.4th:102 !r says it takes an address it never uses, and paranoia.4th:1798 part6 has a stray `R =` in a `0 IF` branch that never runs. Two of our own test words (FAILS in prompt/debugger.fth and BROKEN in tasktest.fth) said ( -- ) but left an item, and now say ( -- n ). The suite's interpreter writes warnings into output.txt, so tests can check them. checktest.fth has about 80 tests: WARNINGS on, off and other values, the file and line, every message, floats with and without F:, switches, doubles, quotes, alternatives, which comments count, :NONAME, quotations, each control structure, RECURSE, THROW, ABORT, unknown words, callers, defining words, DOES>, structures, SYNONYM, POSTPONE, literals, strings, locals and TO. Breaking OF's depth, the THROW rule or the S: and F: switches each failed it. scripts/warnings.fth checks warnings from a file and from -e on standard error, TerminalTests checks that a warning comes after the ok at the prompt, and HelpTests and DocsTests show warnings in examples' output. README's developer tools bullet and Docs/Tutorial.md's section on definitions have a paragraph with an example. The binary grew by 24 KB. Startup didn't change, but loading 100k definitions is 17–21% slower (about 90 against 106 ms, best of interleaved runs), above the 10% noise floor. The first version was 47% slower; comparing Words by reference instead of record equality, keeping comments as offsets, caching parsed comments and marking branches with an Effect took it to here. Splitting the cost gave the Effect on Word about 3%, the check itself about 9%, and the rest in between, including 6% for four unused Definition properties, which can't be real work. All of this was measured on battery in energy-saver mode, so it needs measuring again on mains power, and the load path is left to a later performance pass.

### 16. Serial ports

Talk to a microcontroller from the REPL.

The spike comes first: does System.IO.Ports keep ians-forth a single file under native AOT?
If not, there's a fallback. On Linux and macOS a serial port is a file, so after iteration 1 it opens with `OPEN-FILE` and BIN, and only the speed needs setting through `stty`. On Windows, CreateFile and SetCommState through LibraryImport, as Terminal.cs does.

Words:
- `OPEN-SERIAL` ( addr u baud -- fileid ior ), after which the file words work on the port.
- `SERIAL-PORTS` ( xt -- ): runs xt ( addr u -- ) on each port's name.

Tests: a pseudo-terminal pair on Linux. Elsewhere, only failures are tested.

Decisions:
- **Decided:** Ian's Forth calls libc (Linux and macOS) and kernel32 (Windows) itself. System.IO.Ports worked in the spike, but only with libSystem.IO.Ports.Native.so (15 KB) next to the binary, so ians-forth would no longer be one file. The plan's OPEN-FILE and stty fallback was the third choice, but Ctrl+C couldn't stop a read that waits, and opening a port with nothing attached can hang.
- **Decided:** OPEN-SERIAL has Gforth's stack effect ( addr u baud -- fileid ) and throws, as OPEN-SOCKET does, rather than leaving an ior.

Done: the spike found that System.IO.Ports 11.0.1 adds 63 KB and puts libSystem.IO.Ports.Native.so beside ians-forth, and that opening a port without that file throws DllNotFoundException, while calling libc directly worked on a pseudo-terminal for 17 KB. Gforth's unix/serial.fs has OPEN-SERIAL ( addr u baud -- port ), which takes a Linux constant such as B115200; here the speed is the number itself. Neither it nor Gforth's socket words are in Gforth's manual. Gforth has no word that lists ports, so SERIAL-PORTS keeps the plan's name. Both words are in a new "Serial ports" set (Words.Serial.cs) in FORTH. Serial.cs has a SerialStream under the same StreamChannel that files and sockets use, so the file words, EACH-LINE, READ-SOCKET and WRITE-SOCKET all work on a port, as UTF-8 text like a socket. On Linux and macOS it opens the port with O_NOCTTY and O_NONBLOCK, so a port without a carrier can't hang the open, makes it raw with cfmakeraw, sets CREAD and CLOCAL and clears hardware flow control and the second stop bit, and sets the speed with cfsetspeed, which takes the number on glibc and macOS. It sets TIOCEXCL, so a second open of the same port fails as busy, and clears it on close. On Windows it opens \\.\COM3 with CreateFile, sets 8N1 with DTR and RTS on through SetCommState, and sets timeouts that make ReadFile return at once; this code hasn't been run. A read or write that can't go ahead waits for a task that polls the port (poll every 50 ms, or ClearCommError every 10 ms on Windows) through Scheduler.Await, as sockets do, so other tasks run meanwhile and Ctrl+C throws -28; the polling task never reads, so nothing is lost when it's interrupted. An unplugged port reads as the end of the file, and writing to it gives an ior. SERIAL-PORTS uses System.IO.Ports' rules over /sys/class/tty on Linux, /dev/cu.* on macOS and the SERIALCOMM registry key on Windows, sorted by name, and passes each name as a temporary string. OPEN-SERIAL throws the new code -276, "Serial port failure.", with the system's reason, such as "Unable to open /dev/ttyS0: Permission denied.", or "serial.txt isn't a serial port.", and -24 for a speed below 1. LibraryImport("libc") alone pulled in .NET's native library loader and cost 72 KB, so the csproj links libc directly with DirectPInvoke on every platform but Windows, which brought it to 12 KB. The tests use SerialPair (Forth.Tests/Utilities), two pseudo-terminals bridged like a null-modem cable and left in cooked mode, so serialtest.fth fails when OPEN-SERIAL doesn't make a port raw, which was checked. serialtest.fth runs the failures everywhere and, when TEST_SERIAL_A is set, lines both ways, UTF-8, raw bytes, \r\n line ends, READ-SOCKET, reads that wait for a task to write, a task reading while the program writes, 20,000 characters through the 4 KB buffer, a busy port, closing and opening again. SerialTests.cs checks Ctrl+C on a read, with and without other tasks, that the port still works afterwards, an unplugged port, and the messages. Docs/Networking.md has a new "Serial ports" section, and Extensions.md, Guides.md and README mention them. The binary grew by 12 KB (8,973,144 to 8,985,480 bytes, measured against main at ed8762b, which had grown since iteration 15). No hot path changed, so speed wasn't measured.

### 17. More networking

This adds the networking that iteration 11 left out: UDP, TLS on sockets, sockets that carry bytes, uploads from files, cookies and compressed answers.

The spike comes first, because iteration 11 measured gzip and Brotli decompression at 1.26 MB.
It measures OPEN-TLS-SOCKET's SslStream, which should cost little now that HttpClient brings it in, then gzip alone, then gzip with Brotli.

Words (NET word list):
- UDP:
  - `OPEN-UDP-SOCKET` ( addr u port -- fileid ) (Gforth): a UDP socket that sends to one address, so WRITE-SOCKET sends a datagram and READ-SOCKET reads one.
  - `CREATE-UDP-SERVER` ( port -- server ) (Gforth): a UDP socket that receives on a port.
  - `READ-SOCKET-FROM` ( server addr u -- addr u2 ) (Gforth): reads one datagram and remembers who sent it, so WRITE-SOCKET on the server answers them.
- `SOCKET-PEER` ( fileid -- addr u port ): the address at the other end of a connection, or of the last datagram's sender.
- `SET-SOCKET-TIMEOUT` ( u -- ) and `GET-SOCKET-TIMEOUT` ( -- u ) (Gforth): READ-SOCKET and READ-SOCKET-FROM leave 0 characters when nothing arrives within u milliseconds, so a lost datagram doesn't wait forever.
- `OPEN-TLS-SOCKET` ( addr u port -- fileid ): OPEN-SOCKET over TLS, checking the server's certificate against the host name as HTTPS does.
- `BIN-SOCKET` ( fileid -- ): the connection carries bytes from then on, one per cell from 0 to 255, like a file opened with BIN.
- `HTTP-UPLOAD` ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n ): sends the file addr1 u1 byte for byte as the body of a request to the URL addr2 u2 with the method addr3 u3, and leaves the answer's body and status like HTTP-REQUEST.
- `HTTP-COOKIES` ( -- flag ): a value, FALSE at first. While it's TRUE, cookies that answers set are kept and sent back to the same site until the program ends.
- `CLEAR-COOKIES` ( -- ): forgets the kept cookies.

Decisions:
- **Recommended:** every socket starts as text, as in iteration 11, and BIN-SOCKET switches it, so the open words keep Gforth's stack effects and one word covers TCP, UDP, TLS and accepted connections. A BIN argument to each open word was the other choice.
- **Recommended:** CREATE-UDP-SERVER receives on IPv4 and IPv6 at once, as CREATE-SERVER listens on both, so Gforth's CREATE-UDP-SERVER6 and CREATE-UDP-SERVER46 aren't needed.
- **Recommended:** a datagram longer than u is cut to u, as recv does.
- **Recommended:** socket timeouts count milliseconds, like HTTP-TIMEOUT, and 0, the default, waits forever as iteration 11's sockets do. Gforth counts microseconds and starts at 2 ms. As in Gforth, the timeout covers READ-SOCKET and READ-SOCKET-FROM only.
- **Recommended:** OPEN-TLS-SOCKET has no way to turn off certificate checks.
- **Open:** a TLS server, `CREATE-TLS-SERVER` ( addr u port -- server ), taking a PEM file that holds the certificate and its key.
- **Open:** `START-TLS` ( fileid addr u -- ), which turns a plain connection into TLS partway through, as SMTP and IMAP do.
- **Recommended:** HTTP-UPLOAD streams the file rather than reading it into memory, sends Content-Type: application/octet-stream unless HTTP-HEADER gives one, and HTTP-TIMEOUT covers the whole upload. A file that can't be read throws -37, as it does for HTTP-SAVE.
- **Open:** multipart forms, which browsers use to upload files and many web APIs ask for. Words would add fields and files to the next request, as HTTP-HEADER adds headers.
- **Recommended:** cookies are off until HTTP-COOKIES is TRUE, as in curl, so iteration 11's requests don't change. Kept cookies follow the usual rules for domain, path, expiry and Secure.
- **Open:** saving cookies between runs, with `SAVE-COOKIES` and `LOAD-COOKIES` ( addr u -- ) in curl's cookies.txt format, so a script logs in once.
- **Open:** compressed answers, where the HTTP words ask for compression and unpack the body before leaving it. That saves time on big JSON and CSV. .NET's gzip and Brotli cost 1.26 MB, and the spike measures gzip alone. Ian's Forth's own inflate, as Sha256.cs is its own SHA-256, would cover gzip and deflate for much less. Leaving it out is the third choice.

Tests:
- UDP, BIN-SOCKET, SOCKET-PEER and the timeouts talk to the program itself on localhost, like nettest.fth's sockets.
- The test server gains an HTTPS port and a TLS echo port with a self-signed certificate made at startup, which the tests trust through SSL_CERT_FILE on Linux. Elsewhere, TLS tests only check failures.
- The test server gains endpoints that set and check cookies, answer in gzip, and report what an upload sent.

Measure: the spike's sizes, before anything else, then the binary size.

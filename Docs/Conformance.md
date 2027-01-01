Ian's Forth follows the [2012 Forth Standard](https://forth-standard.org/standard/index). It has the Core word set and its extensions, and all twelve of the optional word sets: Block, Double-Number, Exception, Facility, File-Access, Floating-Point, Locals, Memory-Allocation, Programming-Tools, Search-Order, String, and Extended-Character.

Of the Programming-Tools extensions, it leaves out five words: `;CODE`, `ASSEMBLER` and `CODE`, which write words in machine code, `EDITOR`, which reaches an editor's words, and `FORGET`, which the standard keeps only for older programs, since `MARKER` does the same job.

A standard program runs here unchanged unless it has an environmental dependency that Ian's Forth doesn't meet. That's the standard's name for counting on something it leaves to each system, such as an address unit of 8 bits. [Differences that catch code out](#differences-that-catch-code-out) has the ones that most often matter. The standard's test suite passes as well, except for one file with such a dependency. Its tests pass in an adapted copy, as [Testing](#testing) explains.

The standard leaves some things to each system, and asks each one to say what it does. This page says, in the standard's order: first the [system documentation](https://forth-standard.org/standard/doc) that section 4.1 asks for, and then what each optional word set asks for on top. Each item starts with the standard's own words, and then says what Ian's Forth does.

## Differences that catch code out

Most of the choices below never matter to a program, but a few differ from other Forths often enough to catch code out when you move it from one to another. If your code has to run on other Forths too, don't count on any one answer to these.

Memory is counted in cells in Ian's Forth, where a cell and a character each take one address, and a character is a whole Unicode character, so a string's length counts characters rather than bytes. In many Forths a cell takes eight addresses and a character one byte. Portable code writes `CELLS`, `CELL+`, `CHARS` and `CHAR+` rather than numbers, and doesn't count on a string's length being its size in bytes:

```forth
1 CELLS . 1 CHARS .  \ 1 1
S" café" NIP .  \ 4
```

In a text file, `READ-FILE`, `READ-LINE` and `WRITE-FILE` count characters, while `FILE-POSITION`, `REPOSITION-FILE`, `FILE-SIZE` and `RESIZE-FILE` count bytes, so `FILE-SIZE` is the size in characters that the standard describes only for a file opened with `BIN` or one of ASCII text.

Division rounds toward zero here, so -7 divided by 2 is -3, where some Forths round down and give -4. Code that needs one or the other says so with `SM/REM`, which rounds toward zero, or `FM/MOD`, which rounds down:

```forth
-7 2 / .  \ -3
-7 S>D 2 FM/MOD NIP .  \ -4
```

Cells are 64 bits, so a portable word doesn't count on a number above 2,147,483,647 fitting in one, since on some Forths a cell is 32 bits. Arithmetic that goes past the largest number wraps around to the smallest rather than failing:

```forth
9223372036854775807 1+ .  \ -9223372036854775808
```

A floating-point number needs an exponent, as in `1.5E` or `2E`, and goes on a stack of its own. Without one, the standard says that `1.5` is a double-cell integer, which takes up two places on the ordinary stack. Floating-point numbers follow IEEE 754, so dividing by zero gives infinity rather than an error:

```forth
1E 0E F/ F.  \ Inf
1.5 .S 2DROP  \ <2> 15 0
```

Names ignore case here, so `dup` and `DUP` are the same word. The standard only promises that standard words are found when they're written in capitals, so code in lowercase, as Ian's Forth writes its own words and as `--format` lays code out, depends on a Forth whose names ignore case. Gforth, SwiftForth and VFX Forth ignore case too, so `--portability` doesn't report a word for being in lowercase.

The return stack holds only what a program puts there, since Ian's Forth keeps the places to return to elsewhere, and a `DO` loop's index and limit are elsewhere too. So code that changes where a word returns to, as `R> DROP` and `RDROP` do in some Forths, doesn't work here, and `R@` inside a loop doesn't leave the index, which `I` does. Definitions take no data space, so `,` never compiles code, and `HERE` doesn't move while a colon definition compiles.

Ian's Forth's own words take an execution token last, and words borrowed from another Forth keep the order they had there, as [Design Principles](Design.md#standard-forth-underneath) explains, so code moved from Gforth that uses a borrowed word still works. Quotations, `[:` and `;]`, are in the next standard, and Gforth and others already have them, so a portable file can use them, as it can use locals with `{:` and `:}`, which are in the 2012 standard.

`REQUIRE` with a name that has only lowercase letters, digits and hyphens loads a package rather than a file, where other Forths would look for a file with that name, so a file named like that needs `./` in front, as in `REQUIRE ./hello`. Words that other Forths have under other names, such as NUMBER, CELL, SPAWN and NEEDS, are under different names here, as [Words that aren't here](CodingAgents.md#words-that-arent-here) lists.

## Testing

The standard comes with its own [test suite](https://github.com/Forth-Standard/forth-standard-test-suite). Ian's Forth's repository includes it unchanged, and `dotnet test` runs it, floating-point tests included. Every file passes except one, `fpio-test.4th`.

That file checks how numbers are read. It stores each one with `SF!` and `DF!`, and compares the bits with the IEEE 754 patterns it expects. It reads those bits a byte at a time, so it depends on an address unit of 8 bits. Its notes don't mention that dependency. Here an address unit is a whole 64-bit cell, so the file sees only the lowest byte of each pattern. Run as it is, it fails 67 of its 69 checks of the bits.

So `dotnet test` runs [a copy](https://github.com/IanWold/Forth/tree/main/Forth.Tests/Supplemental) in its place, which reads each pattern from a whole cell. The copy keeps the original's numbers and expected patterns, and another test checks that they still match. All of the copy's tests pass.

The standard's tests don't cover everything, though, so a second suite of Forth programs, in [Forth.Tests/Programs](https://github.com/IanWold/Forth/tree/main/Forth.Tests/Programs), fills the gaps. It tests error messages, the prompt, Unicode text, and the corners of the word sets that the standard's tests skip.

## 4.1.1 Implementation-defined options

- Aligned address requirements: none. Each address holds a whole cell, so every address is aligned, and `ALIGN` and `ALIGNED` change nothing.
- Behavior of `EMIT` for non-graphic characters: it writes a control character as it is, so the terminal acts on it, as 7 rings the bell and 9 moves to the next tab stop. A number that isn't a character's, such as a negative one, one above 1,114,111 or a surrogate, throws -24.
- Character editing of `ACCEPT`: it reads a line as the terminal gives it, so the terminal's own editing works while the line is typed, such as Backspace, and the prompt's line editor isn't used. From a file or a pipe, it reads the next line, with no editing.
- Character set: Unicode. A character is a Unicode character, by its number, from 0 to 1,114,111 apart from the surrogates, which is what `KEY` leaves and `EMIT` takes, and `MAX-CHAR` says 1,114,111. Files, standard input and standard output are UTF-8 text.
- Character-aligned address requirements: none, since every address is aligned.
- Character-set-extensions matching characteristics: names match with Unicode's simple case folding, which turns one character into one character, so `café` is `CAFÉ`, while `straße` and `STRASSE` stay different.
- Conditions under which control characters match a space delimiter: always, for the text interpreter, `PARSE-NAME` and `WORD` with `BL`, so a tab, a line break or any other control character separates words as a space does. `PARSE` with `BL` stops only at a space.
- Format of the control-flow stack: a stack of its own, apart from the data stack, so a definition can use the data stack while it compiles. Its items stand for the places that `IF`, `BEGIN`, `WHILE` and `AHEAD` left, and `CS-PICK` and `CS-ROLL` move them.
- Conversion of digits larger than thirty-five: none. `BASE` can be from 2 to 36, and in any other base no number is read, and printing one throws -24.
- Display after input terminates in `ACCEPT`: the terminal shows the line as it was typed, and the Enter that ends it moves to the start of the next line.
- Exception abort sequence (as in `ABORT"`): `ABORT"` throws -2 when its flag is true. When nothing catches it, its message is printed as an error, with where it happened, as in `ab.fth:2:4: error: Out of seeds [-2]`, and then a program ends with exit status 1, while the prompt empties the stacks and waits for the next line.
- Input line terminator: Enter, at a terminal. From a file or a pipe, a line ends at a line feed, a carriage return and a line feed, or a carriage return alone.
- Maximum size of a counted string, in characters: 255.
- Maximum size of a parsed string: no limit of its own, since a line has none. `WORD` is the exception, and throws -18 past 255 characters.
- Maximum size of a definition name, in characters: no limit.
- Maximum string length for `ENVIRONMENT?`, in characters: no limit, and a string that it doesn't know leaves false.
- Method of selecting the user input device: it's standard input, which is the terminal unless the input comes from a file or another program, and `KEY`, `ACCEPT` and the prompt read it.
- Method of selecting the user output device: it's standard output. `OUTFILE-EXECUTE` sends what a word prints to a file instead, and `>STRING-EXECUTE` collects it in a string.
- Methods of dictionary compilation: `:` compiles a definition into Ian's Forth's own code, outside data space, so `HERE` doesn't move, and the definition can be found once its `;` has run. `CREATE`, `VARIABLE`, `,` and `ALLOT` take data space, as [Memory and addresses](Language.md#memory-and-addresses) describes.
- Number of bits in one address unit: 64, which `ADDRESS-UNIT-BITS` says.
- Number representation and arithmetic: binary, in two's complement.
- Ranges for n, +n, u, d, +d and ud: n is from -9,223,372,036,854,775,808 to 9,223,372,036,854,775,807, +n from 0 to 9,223,372,036,854,775,807, and u from 0 to 18,446,744,073,709,551,615. d is 128 bits, from -170,141,183,460,469,231,731,687,303,715,884,105,728 to 170,141,183,460,469,231,731,687,303,715,884,105,727, +d from 0 to the same, and ud from 0 to 340,282,366,920,938,463,463,374,607,431,768,211,455.
- Read-only data-space regions: none, so even a string literal can be changed, and the change stays.
- Size of buffer at `WORD`: 256 cells, for the count and 255 characters.
- Size of one cell in address units: 1.
- Size of one character in address units: 1.
- Size of the keyboard terminal input buffer: no fixed size, so a line can be as long as it needs to be.
- Size of the pictured numeric output string buffer: 256 characters, which `/HOLD` says, and more throws -17.
- Size of the scratch area whose address is returned by `PAD`: 256 characters, which `/PAD` says, and each task has its own.
- System case-sensitivity characteristics: names ignore case, as above. Ian's Forth's own words are stored in lowercase, and a program's words as they were defined, which is how listings, the help and messages show them. `compare`, `search` and the other string words compare characters exactly.
- System prompt: `||>`, before each line that you type, and after each line the prompt shows the stack as `.S` does. [The prompt](Tutorial.md#the-prompt) shows it.
- Type of division rounding: symmetric, toward zero, for `/`, `MOD`, `/MOD`, `*/` and `*/MOD`. `FM/MOD` rounds down instead.
- Values of `STATE` when true: -1.
- Values returned after arithmetic overflow: the result wraps around, keeping its lowest 64 bits, or 128 for a double-cell result.
- Whether the current definition can be found after `DOES>`: no, it's found only once its `;` has run.

## 4.1.2 Ambiguous conditions

When the standard leaves a condition ambiguous, Ian's Forth throws an exception for it wherever it can, and [Errors](Errors.md) says what each one means. These are the general ambiguous conditions:

- A name is neither a valid definition name nor a valid number during text interpretation: -13, as [Text interpretation](Language.md#text-interpretation) says.
- A definition name exceeded the maximum length allowed: it can't, since there's no maximum.
- Addressing a region not listed in 3.3.3 Data space: data space, the memory that `ALLOCATE` gives, and Ian's Forth's buffers can all be read and written. An address outside them throws -9, and so does one that `FREE` has given back.
- Argument type incompatible with specified input parameter: Ian's Forth doesn't check, so a word works on the cell it's given, and a flag passed to a word expecting an n is -1 or 0.
- Attempting to obtain the execution token of a definition with undefined interpretation semantics: `'` and `FIND` give one, and running it outside a definition throws -14, as `' IF EXECUTE` does.
- Dividing by zero: -10, from `*/`, `*/MOD`, `/`, `/MOD`, `FM/MOD`, `MOD`, `SM/REM`, `UM/MOD` and `M*/`.
- Insufficient data-stack space or return-stack space: the stacks grow as memory allows. Calls that nest too deep, tens of thousands of them, throw -5.
- Insufficient space for loop-control parameters: they're kept apart from the return stack, and have as much room as memory allows.
- Insufficient space in the dictionary: -8, when data space runs out. Definitions take none of it.
- Interpreting a word with undefined interpretation semantics: -14.
- Modifying the contents of the input buffer or a string literal: a change to a string literal stays. A change to the input buffer stays in the buffer, but the text interpreter goes on reading the text as it was.
- Overflow of a pictured numeric output string: -17.
- Parsed string overflow: only `WORD` has a limit, and it throws -18.
- Producing a result out of range: `*`, `*/`, `*/MOD`, `M*/` and `>NUMBER` wrap around. `FM/MOD`, `SM/REM` and `UM/MOD` throw -11 when the quotient doesn't fit in a cell.
- Reading from an empty data stack or return stack: -4 for the data stack, and -6 for the return stack, with a message that says how many items the word needs.
- Unexpected end of input buffer, resulting in an attempt to use a zero-length string as a name: -16.

These are the specific ones that the glossary notes for particular words:

- `>IN` greater than size of input buffer: the input counts as read to its end.
- `RECURSE` appears after `DOES>`: it calls the defining word that holds it, not the word that the defining word made.
- Argument input source different than current input source for `RESTORE-INPUT`: it leaves true, for failure, and the input stays where it was.
- Data space containing definitions is de-allocated: it can't be, since definitions take no data space. `ALLOT` with a negative number gives data space back, and throws -24 for more than was allotted.
- Data space read/write with incorrect alignment: it can't happen, since every address is aligned.
- Data-space pointer not properly aligned (`,`, `C,`): it can't happen either.
- Less than u+2 stack items (`PICK`, `ROLL`): -4, and a negative u throws -24.
- Loop-control parameters not available (`+LOOP`, `I`, `J`, `LEAVE`, `LOOP`, `UNLOOP`): `I`, `J`, `LEAVE` and `UNLOOP` in a definition outside a loop throw -26 as it compiles, and `LOOP` or `+LOOP` without a `DO` throws -22.
- Most recent definition does not have a name (`IMMEDIATE`): -260, as [its entry](Errors.md#-260-requires-a-definition) shows for a word made with `:NONAME`.
- `TO` not followed directly by a name defined by a word with "TO name runtime" semantics (`VALUE` and `(LOCAL)`): -32.
- Name not found (`'`, `POSTPONE`, `[']`, `[COMPILE]`): -13.
- Parameters are not of the same type (`DO`, `?DO`, `WITHIN`): Ian's Forth doesn't check, and works on the cells as numbers that wrap around, so `WITHIN` gives the same answer for signed and unsigned numbers.
- `POSTPONE`, `[COMPILE]`, `'` or `[']` applied to `TO`: they work, so the word compiled or executed acts as `TO` does, reading the name after it when it runs.
- String longer than a counted string returned by `WORD`: -18.
- u greater than or equal to the number of bits in a cell (`LSHIFT`, `RSHIFT`): -24.
- Word not defined via `CREATE` (`>BODY`, `DOES>`): -31.
- Words improperly used outside `<#` and `#>` (`#`, `#S`, `HOLD`, `HOLDS`, `SIGN`): nothing is thrown, and what they add is lost at the next `<#`.
- Access to a deferred word, a word defined by `DEFER`, which has yet to be assigned to an xt: -258.
- Access to a deferred word, a word defined by `DEFER`, which was not defined by `DEFER`: `DEFER@`, `DEFER!`, `IS` and `ACTION-OF` throw -32 for a word that `DEFER` didn't make.
- `POSTPONE`, `[COMPILE]`, `[']` or `'` applied to `ACTION-OF` or `IS`: they work, as they do for `TO`.
- `\x` is not followed by two hexadecimal characters (`S\"`): -259.
- A `\` is placed before any character, other than those defined in `S\"`: -259.

## 4.1.3 Other system documentation

- List of non-standard words using `PAD`: there are none, so `PAD` is all the program's.
- Operator's terminal facilities available: the prompt, with its line editor, completion and colors, and the words that read keys and draw on the screen, such as `KEY`, `EKEY`, `AT-XY` and `PAGE`, which [Terminal](Terminal.md) shows.
- Program data space available, in address units: 16,777,216, of which Ian's Forth's own buffers and variables take the first 1,194, so `UNUSED` says 16,776,022 at the start. `ALLOCATE` takes memory from a heap of its own besides.
- Return stack space available, in cells: it grows as memory allows, and `ENVIRONMENT?` says 1,048,576 for `RETURN-STACK-CELLS`, which is how many a program can count on.
- Stack space available, in cells: the same, which `STACK-CELLS` says.
- System dictionary space required, in address units: the 1,194 cells at the start of data space, since definitions take none.

## The Block word set

[Section 7.4](https://forth-standard.org/standard/block) asks for these. The implementation-defined options:

- The format used for display by `LIST`: a line that says `Screen` and the block's number, and then the block's 16 lines of 64 characters, each after its number from 0 to 15.
- The length of a line affected by `\`: 64 characters, so in a block, `\` makes a comment up to the next multiple of 64.

The ambiguous conditions:

- Correct block read was not possible: -33, with the system's reason.
- I/O exception in block transfer: -34 when a block can't be written, and -33 when one can't be read.
- Invalid block number (`BLOCK`, `BUFFER`, `LOAD`): -35. Blocks are numbered from 1 to 2,147,483,647.
- A program directly alters the contents of `BLK`: nothing changes, since `LOAD` keeps the number of the block it's loading for itself.
- No current block buffer for `UPDATE`: -35.

The other documentation:

- Any restrictions a multiprogramming system places on the use of buffer addresses: every task shares the same eight buffers, so once a task waits, another can use other blocks and reuse the buffer, and the address isn't valid after that.
- The number of blocks available for source text and data: 2,147,483,647, as much as the disk holds. They're kept in `blocks.blk`, in the folder where Ian's Forth was started, with block u at byte (u-1)×8,192, since each character is stored as a whole cell of 8 bytes. A block that hasn't been written reads as spaces.

## The Double-Number word set

[Section 8.4](https://forth-standard.org/standard/double) asks for one thing:

- d outside range of n in `D>S`: it keeps the lower cell, so the number wraps around.

## The Exception word set

[Section 9.4](https://forth-standard.org/standard/exception) asks for one thing:

- Values used in the system by `CATCH` and `THROW`: the standard's codes, from -1 to -79, Ian's Forth's own, from -256 to -310, and the codes that `EXCEPTION` makes, from -2048 down. [Errors](Errors.md) lists them all, with what each means.

## The Facility word set

[Section 10.4](https://forth-standard.org/standard/facility) asks for these. The implementation-defined options:

- Encoding of keyboard events (`EKEY`): a key that's a character leaves its code, as `KEY` would. Any other key leaves hex 100000000 plus its number, which is Windows' virtual-key code for it on every system, so `K-UP` is hex 100000026, and holding Shift, Ctrl or Alt adds `K-SHIFT-MASK`, `K-CTRL-MASK` or `K-ALT-MASK`. `EKEY>CHAR` and `EKEY>FKEY` tell them apart.
- Duration of a system clock tick: a millisecond, for `MS` and `COUNTER`, and a microsecond for `UTIME`, though the system's own clock can be coarser.
- Repeatability to be expected from execution of `MS`: it waits at least as long as it's asked, and longer when the system or other tasks keep it waiting.

The ambiguous conditions:

- `AT-XY` operation can't be performed on user output device: nothing happens when standard output isn't a terminal. A negative row or column throws -24.
- A name defined by `BEGIN-STRUCTURE` is executed before the corresponding `END-STRUCTURE` has been executed: it leaves 0, since the structure's size isn't known until then.

## The File-Access word set

[Section 11.4](https://forth-standard.org/standard/file) asks for these. The implementation-defined options:

- File access methods used by `BIN`, `CREATE-FILE`, `OPEN-FILE`, `R/O`, `R/W` and `W/O`: `R/O`, `W/O` and `R/W` open a file to read, to write, or both, and `CREATE-FILE` makes the file, or empties one that's there. A file is UTF-8 text unless `BIN` opens it as bytes, one to each character, and in a text file the words that read and write count characters while the ones for positions and sizes count bytes, as [Differences that catch code out](#differences-that-catch-code-out) says.
- File exceptions: an ior is the exception code that the standard gives the word, such as -70 for `READ-FILE`, or a more exact one, such as -69 when `OPEN-FILE` finds no file, or -273 for text that a `UTF8 STRICT` layer finds malformed. [Errors](Errors.md) has them all.
- File line terminator (`READ-LINE`): a line feed, a carriage return and a line feed, or a carriage return alone. `WRITE-LINE` writes a line feed alone, on every system.
- File name format: a path as the system takes it, relative to the current folder unless it's full, and `/` separates folders on every system, as [Paths](Platforms.md#paths) says.
- Information returned by `FILE-STATUS`: x is always 0, and the ior is 0 when there's a file or folder with the name, and -67 when there isn't.
- Input file state after an exception (`INCLUDE-FILE`, `INCLUDED`): the file is closed, and the exception goes on to the source that included it.
- Maximum depth of file input nesting: files nest as deep as calls do, which is thousands deep, and deeper throws -5.
- Maximum size of input line: no limit.
- Methods for mapping block ranges to files: every block is in `blocks.blk`, as [the Block word set](#the-block-word-set) says.
- Number of string buffers provided: eight, for each task, so the string that `S"` or `S\"` leaves outside a definition lasts until the task has interpreted eight more.
- Size of string buffer used: as long as the string, with no limit of its own.

The ambiguous conditions:

- Attempting to position a file outside its boundaries (`REPOSITION-FILE`): a position past the end is allowed, and reading there gives nothing. A negative one leaves -73.
- Attempting to read from file positions not yet written (`READ-FILE`, `READ-LINE`): there's nothing to read past the end. The bytes that `RESIZE-FILE` adds are zeros.
- fileid is invalid (`INCLUDE-FILE`): -37.
- I/O exception reading or closing fileid (`INCLUDE-FILE`, `INCLUDED`): -37, with the system's reason.
- Named file cannot be opened (`INCLUDED`): -38.
- Requesting an unmapped block number: -35, as for any invalid block.
- Using `SOURCE-ID` when `BLK` is not zero: it leaves 0.
- A file is required while it is being `REQUIRED` or `INCLUDED`: `REQUIRED` counts it as loaded already and does nothing. `INCLUDED` loads it again, as deep as files nest. When another task is loading the file, `REQUIRED` waits until it's done.
- A marker is defined outside and executed inside a file or vice versa, and the file is `REQUIRED` again: a marker puts the list of files that have been required back as it was when the marker was made, so `REQUIRED` loads the file again only if the marker was made before the file was first required.
- The same file is required twice using different names, or different files with the same name are provided to `REQUIRED`: `REQUIRED` goes by the file's full path, without following links, so a file reached through a link loads again, and a new file with the full path of one that was loaded doesn't.
- The stack effect of including with `REQUIRED` the file is not ( i * x -- i * x ): what the file leaves stays on the stack. A package has to leave the stack as it was, and `REQUIRE` throws -22 otherwise.

## The Floating-Point word set

[Section 12.4](https://forth-standard.org/standard/float) asks for these. The implementation-defined options:

- Format and range of floating-point numbers: IEEE 754's 64-bit binary numbers, with 15 or 16 significant digits, from about 4.9E-324, as denormal numbers, up to about 1.8E308, with infinities and NaN.
- Results of `REPRESENT` when float is out of range: for an infinity or a NaN, the digits are `Inf` or `NaN`, n is 0, and the second flag is false.
- Rounding or truncation of floating-point numbers: rounded to the nearest, with ties to even.
- Size of floating-point stack: it grows as memory allows, and `ENVIRONMENT?` says 1,048,576 for `FLOATING-STACK`, which is how many a program can count on.
- Width of floating-point stack: 64 bits, one number to each item.

The ambiguous conditions:

- `DF@` or `DF!` is used with an address that is not double-float aligned: it can't happen, since every address is aligned. The same goes for `F@` and `F!`, and for `SF@` and `SF!`.
- Floating point result out of range: a result too big is an infinity, and one too small is a denormal number, and then 0.
- `BASE` is not decimal (`REPRESENT`, `F.`, `FE.`, `FS.`): they work in decimal whatever `BASE` holds. A floating-point number is read only while `BASE` is decimal.
- Both arguments equal zero (`FATAN2`): it leaves 0.
- Cosine of argument is zero for `FTAN`: no argument has a cosine of exactly 0, so `FTAN` of the nearest number to π/2 is about 1.6E16.
- d can't be precisely represented as float in `D>F`: it's rounded to the nearest.
- Dividing by zero (`F/`): an infinity with the sign of the result, or NaN for 0 divided by 0.
- Exponent too big for conversion (`DF!`, `DF@`, `SF!`, `SF@`): `DF!` and `DF@` store and fetch the number exactly, and `SF!` stores an infinity for a number too big for 32 bits.
- Float less than one (`FACOSH`): NaN.
- Float less than or equal to minus-one (`FLNP1`): minus infinity for -1, and NaN below it.
- Float less than or equal to zero (`FLN`, `FLOG`): minus infinity for 0, and NaN below it.
- Float less than zero (`FSQRT`): NaN.
- Float magnitude greater than one (`FACOS`, `FASIN`, `FATANH`): NaN.
- Integer part of float can't be represented by d in `F>D`: -11.
- String larger than pictured-numeric output area (`F.`, `FE.`, `FS.`): they don't use the pictured output area, and print a number of any length.
- n can't be precisely represented as float in `S>F`: it's rounded to the nearest.
- Integer part of float can't be represented by n in `F>S`: -11.

The environmental restriction it names, keeping floating-point numbers on the data stack, doesn't apply, since they have a stack of their own.

## The Locals word set

[Section 13.4](https://forth-standard.org/standard/locals) asks for these. The implementation-defined option:

- Maximum number of locals in a definition: no limit, and `#LOCALS` says 65,536, which is how many a program can count on.

The ambiguous conditions:

- Executing a named local while in interpretation state: a local's name is found only in its own definition, so outside it the name throws -13.
- A local name ends in ":", "[", "^": it's a name like any other.
- A local name is a single non-alphabetic character: that's a name like any other too.
- The text between `{:` and `:}` extends over more than one line: -22, at the end of the line.
- `{: ... :}` is used more than once in a word: each one adds its locals.

## The Memory-Allocation word set

[Section 14.4](https://forth-standard.org/standard/memory) asks for nothing more. `ALLOCATE`, `RESIZE` and `FREE` leave -59, -61 and -60 as their iors when they fail.

## The Programming-Tools word set

[Section 15.4](https://forth-standard.org/standard/tools) asks for these. The implementation-defined options:

- Ending sequence for input following `;CODE` and `CODE`, and manner of processing it: Ian's Forth has neither word.
- Search-order capability for `EDITOR` and `ASSEMBLER`: Ian's Forth has neither word.
- Source and format of display by `SEE`: a colon definition loaded from text is shown as it was written, and a built-in word as a line that says it's built in.

The ambiguous conditions:

- Deleting the compilation word-list (`FORGET`): Ian's Forth has no `FORGET`. A marker that forgets the compilation word list makes `FORTH-WORDLIST` the compilation word list again.
- Fewer than u+1 items on control-flow stack (`CS-PICK`, `CS-ROLL`): -22.
- Name can't be found (`FORGET`, `SYNONYM`): -13 for `SYNONYM`.
- Name not defined via `CREATE` (`;CODE`): Ian's Forth has no `;CODE`.
- `POSTPONE` applied to `[IF]`: it compiles `[IF]`, so the word acts as `[IF]` does when it runs, taking a flag and skipping text.
- Reaching the end of the input source before matching `[ELSE]` or `[THEN]` (`[IF]`): -58 at the end of a file. The text that `EVALUATE` and `-e` run ends the skipping at its end without an error.
- Removing a needed definition (`FORGET`): Ian's Forth has no `FORGET`.
- `IMMEDIATE` is applied to a word defined by `SYNONYM`: the synonym becomes immediate, and the word it names doesn't.
- `NR>` is used with data not stored by `N>R`: it takes the item on top of the return stack as the count, and throws -6 when there aren't that many items.
- Adding to or deleting from the wordlist during the execution of `TRAVERSE-WORDLIST`: it goes through the words that were in the list when it started.

## The Search-Order word set

[Section 16.4](https://forth-standard.org/standard/search) asks for these. The implementation-defined options:

- Maximum number of word lists in the search order: no limit, and `WORDLISTS` says 65,536, which is how many a program can count on.
- Minimum search order: `FORTH-WORDLIST` alone, which `ONLY` leaves.

The ambiguous conditions:

- Changing the compilation word list: a definition goes into the word list that's current when its `;` runs.
- Search order empty (`PREVIOUS`): -50.
- Too many word lists in search order (`ALSO`): it can't happen, since the order has no limit.

## The String word set

[Section 17.4](https://forth-standard.org/standard/string) asks for these. The ambiguous conditions:

- The substitution cannot be created (`REPLACES`): it always can, as memory allows.
- The name of a substitution contains the `%` delimiter character (`REPLACES`): the name is kept, but `SUBSTITUTE` can't reach it, since it reads `%%` as one `%`.
- Result of a substitution is too long to fit into the given buffer (`SUBSTITUTE` and `UNESCAPE`): `SUBSTITUTE` leaves -78 as its n. `UNESCAPE` doesn't know the buffer's size, so the buffer needs room for twice the string's length.
- Source and destination buffers for `SUBSTITUTE` are the same: it works, since it makes the whole result before storing it.

## The Extended-Character word set

[Section 18.4](https://forth-standard.org/standard/xchar) asks each system to say what it can do with Unicode. Every character is a whole Unicode character in one cell, so the extended-character words work as the character words do, and `X-SIZE` is always 1. Files and standard input and output are UTF-8 text, as are the names of files, and what the terminal can show, such as text written right to left or characters that its font lacks, is up to the terminal. The ambiguous conditions:

- The data in memory does not encode a valid xchar (`X-SIZE`): every cell is one character, so `X-SIZE` leaves 1, and printing a number that isn't a character's throws -24.
- The xchars value is outside the range of allowed code points of the current character set used: `XEMIT` and `EMIT` throw -24, and `XC!+` stores the cell as it is.
- Words improperly used outside `<#` and `#>` (`XHOLD`): nothing is thrown, as for `HOLD`.

## More than the standard

A few words that the standard doesn't have come with Ian's Forth anyway, such as Gforth's `CLEARSTACK`, which empties the stack. Many more are for everyday programming, such as scripting, JSON and networking, and [Ian's Forth for Forth Programmers](Extensions.md#whats-worth-using) introduces them.

To find which of them your program uses, `ians-forth --portability` reads it and lists each word that isn't in the 2012 standard, with where it's used and whether Gforth has it too, as [Standard Forth and Ian's Forth](Portability.md) shows.

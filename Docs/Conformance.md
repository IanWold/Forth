Ian's Forth follows the [2012 Forth Standard](https://forth-standard.org/standard/index). It has the Core word set and its extensions, and all twelve of the optional word sets: Block, Double-Number, Exception, Facility, File-Access, Floating-Point, Locals, Memory-Allocation, Programming-Tools, Search-Order, String, and Extended-Character.

Of the Programming-Tools extensions, it leaves out five words: `;CODE`, `ASSEMBLER` and `CODE`, which write words in machine code, `EDITOR`, which reaches an editor's words, and `FORGET`, which the standard keeps only for older programs, since `MARKER` does the same job.

## Testing

The standard comes with its own [test suite](https://github.com/Forth-Standard/forth-standard-test-suite). Ian's Forth's repository includes it, and `dotnet test` runs all of it, floating-point tests included.

The standard's tests don't cover everything, though, so a second suite of Forth programs, in [Forth.Tests/Programs](https://github.com/IanWold/Forth/tree/main/Forth.Tests/Programs), fills the gaps. It tests error messages, the prompt, Unicode text, and the corners of the word sets that the standard's tests skip.

## Choices left to each system

The standard leaves some decisions up to each system. These are the ones you're most likely to run into.

### Numbers

Cells are 64 bits, and arithmetic that goes past the largest number wraps around to the smallest rather than failing:

```forth
9223372036854775807 1+ .  \ -9223372036854775808
```

Division rounds toward zero, so -7 divided by 2 gives -3, where some Forths give -4:

```forth
-7 2 / .  \ -3
```

Floating-point numbers live on a stack of their own, and they follow IEEE 754, so dividing by zero gives infinity rather than an error. To type one, give it an exponent, as in `1.5E` or `2E`. Without one, the standard says that `1.5` is a double-cell integer, which takes up two places on the ordinary stack:

```forth
1E 0E F/ F.  \ Inf
1.5 .S 2DROP  \ <2> 15 0
```

### Words and files

Words are case-insensitive, so `dup` and `DUP` are the same word.

`INCLUDE` looks for a file next to the file that includes it, and then in the current folder, so a program can include its own files from wherever it's run.

Files are UTF-8 text, unless they're opened with `BIN`, which reads and writes one byte for each character. The Block word set keeps its blocks in `blocks.blk`, in the folder where Ian's Forth was started.

In a text file, `READ-FILE`, `READ-LINE` and `WRITE-FILE` count characters, while `FILE-POSITION`, `REPOSITION-FILE`, `FILE-SIZE` and `RESIZE-FILE` count bytes, so `FILE-SIZE` is the size in characters that the standard describes only for a file opened with `BIN` or one of ASCII text. `READ-FILE` leaves fewer than u1 characters before the end only on a file id that the standard doesn't describe, such as a socket, a pipe or standard input. An ior is the exception code that the standard gives the word, such as -70 for `READ-FILE`, or a more exact one, such as -273 for text that a `UTF8 STRICT` layer finds malformed.

## More than the standard

A few words that the standard doesn't have come with Ian's Forth anyway, such as `CLEAR`, which empties the stack. Many more are for everyday programming, such as scripting, JSON and networking, and [Beyond the Standard](Extensions.md) describes them.

To find which of them a program uses, `ians-forth --portability` reads it and lists each word that isn't in the 2012 standard, with where it's used, as [Standard Forth and Ian's Forth](Portability.md) shows.

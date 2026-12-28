Ian's Forth's pages use one word for each idea, so that a term you learn once means the same thing everywhere. Here are the terms that differ most between Forths, and between Forth and other languages, each with the words that other places use for it and a link to where it's described.

## Cell

One item on the stack, 64 bits wide, and what each address in memory holds. Other languages might call it a machine word. [Memory and addresses](Language.md#memory-and-addresses) says how they're laid out.

## Channel

What tasks pass items to each other through, which other languages might call a queue. [Channels](Tasks.md#channels) shows them.

## Character

A Unicode character, by its number, which takes a whole cell in memory, so `1 CHARS` is 1. It's never a byte or a char of a fixed size: bytes are what files opened with `BIN`, `>UTF8` and the hashes work with. [Characters and strings](Language.md#characters-and-strings) has the details.

## The checker

What warns when a definition disagrees with its stack comment, and what `ians-forth --check` runs without running the program, rather than a linter. [Checking a program without running it](Scripting.md#checking-a-program-without-running-it) shows it.

## Definition

A word made with `:`, or the text that makes it. [Defining words](Language.md#defining-words) lists the other ways to make one.

## Exception

What `THROW` throws, by its number, as in "throws exception -38", rather than an error code or a throw code. An error is what's printed when nothing catches one. [Errors](Errors.md) lists every exception and what it means.

## Exit status

The number that a program leaves with, rather than its exit code or return code. [Exit statuses](CommandLine.md#exit-statuses) lists the ones Ian's Forth leaves.

## File id

What `OPEN-FILE` leaves, and anything else that the file words read and write: a pipe, a socket, a serial port, or a layer such as `OPEN-GUNZIP`'s. It's never a file handle or a file descriptor. One that's read or written in order is also called a stream, as [Streams](Scripting.md#streams) shows.

## Flag

True, which is -1, or false, which is 0, rather than a boolean. A word that takes a flag takes any number other than 0 as true, as [Arithmetic](Language.md#arithmetic) says.

## Folder

As in "the current folder", rather than a directory, though the words' names say DIR, as other systems' do. [Folders](Scripting.md#folders) shows the words for them.

## Give back and close

What you do with something that's yours, rather than releasing or disposing of it: `FREE` gives memory back, and `CLOSE-FILE` closes a file id. [Memory and Resources](Memory.md) shows how.

## Handle

A number that stands for something other than a file id, such as a table, a JSON document or a database connection, rather than an object or a reference. [Stack effects](Language.md#stack-effects) names each kind.

## Ian's Forth

The name in text, rather than IansForth or Ian's FORTH. On the command line, it's `ians-forth`.

## Interface, implementation, selector and method

An interface declares selectors, and an implementation gives each one a method, rather than classes and objects. [Interfaces](Interfaces.md) shows them.

## ior

What a file word leaves to say how it went: 0, or the number of the exception to throw, rather than an error code or a status. [How words fail](Design.md#how-words-fail) says which words leave one and which throw.

## Library

A C library, which the C interface calls, as [Libraries](CallingC.md#libraries) shows. A package is never called a library.

## Package

A folder of Forth that `REQUIRE` loads by its name, either one that comes with Ian's Forth or one that `--get` fetched, rather than a module or a library. [Using packages](Packages.md#using-packages) shows them, and [Where REQUIRE looks](Projects.md#where-require-looks) has the rules.

## Project

A folder with a `project.fth`, which names its packages, its main file and how to build it. [The project file](Projects.md#the-project-file) says what it can hold.

## The prompt

Where `ians-forth` reads lines when it isn't given a file, showing the stack as you type, rather than a REPL or a console. [The prompt](Tutorial.md#the-prompt) shows it.

## Quotation

A definition without a name, written inside another between `[:` and `;]`, rather than a lambda or an anonymous function. [Quotations](Language.md#quotations) shows one.

## Scope

What `SCOPE-EXECUTE` runs a word in: what's registered in it is given back when the word ends, even when it throws. [Scopes](Memory.md#scopes) shows them.

## Stack effect

What a word takes and leaves, written as `( n1 n2 -- n3 )`, which is the first line of its help, rather than its signature or its stack picture. Written in a program's source, it's a stack comment. [Stack effects](Language.md#stack-effects) explains the notation.

## String

An address and a length, `addr u`. A counted string is the standard's older form, with its length in front. [Characters and strings](Language.md#characters-and-strings) has both.

## Task

A word running alongside others, which take turns rather than running at the same time, rather than a thread, a process or a coroutine. [Tasks](Tasks.md) shows them at work.

## Word

A named entry in the dictionary, built in or defined by a program, rather than a function, a command or a procedure. Function is kept for C's. [Text interpretation](Language.md#text-interpretation) says how the text interpreter finds one.

## Word list

A list that definitions go into, which the search order searches, rather than a vocabulary or a namespace. `VOCABULARY` makes one with a name. [Word lists and the search order](Language.md#word-lists-and-the-search-order) has the rules, and [Word Lists](WordLists.md) is the guide.

## Word set

One of the groups that the [reference](https://ian.wold.guru/Forth/reference.html) lists words in, such as Stack or Files, rather than a module. Each is in a layer: the core language, the standard library, or a package that comes with Ian's Forth.

## xt

An execution token, which is what `'` leaves and `EXECUTE` runs, rather than a function pointer. [Execution tokens](Language.md#execution-tokens) has the details.

## Yours, short-lived, part of, borrowed and permanent

Who owns what a word leaves, and how long it lasts, in the words of the help's sentences about lifetimes, rather than the caller's, owned or transient. [How long things last](Memory.md#how-long-things-last) explains each one.

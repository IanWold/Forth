## Tutorials

Each tutorial builds something a step at a time. The first two are ways in, for someone new to Forth and for someone who already knows it, and the rest each build a whole program.

### [The Basics](Tutorial.md)

Starts at the prompt and ends with a program in a file, introducing Forth along the way. Start here if you haven't used Forth before.

### [Beyond the Standard](Extensions.md)

A tour of the words that Ian's Forth adds to the standard's, and where to read more about them.

### [Implementing the Game Snake](Snake.md)

Builds a snake game that you steer with the arrow keys, and shows how to draw on the screen, print in color, and read keys as they're pressed.

### [Writing a Parser](Parser.md)

Writes a calculator for expressions such as `2 + 3 * (4 - 1)`, reading them a token at a time with a scanner, and turning a grammar into Forth words that call each other.

### [Building a Web App](WebApp.md)

Builds a small web app that keeps count of the birds that visit a garden, with a page, a form, a JSON API and photo uploads, serving it with `HTTP-SERVE` and growing it one route at a time while it runs.

### [Writing a Package](WritePackage.md)

Writes a small package, publishes it on GitHub, and uses it from another program, updating it to a new version along the way.

### [Building a Weather Station](WeatherStation.md)

Builds a program that reads the humidity from a few stations on a schedule, logs each reading, keeps them in gzipped files a day to a file, and stops in order when it's asked to, with tasks, a ticker and signals, and a simulated station so it runs without a board.

### [Writing a Network Service](ReadingsService.md)

Builds a service that answers questions about the weather station's readings over TCP, in text from templates or in JSON, with a task for each connection and limits on what a client can make it do.

### [Analyzing Logs](LogReader.md)

Builds a program that reads a web server's rotated and gzipped access logs as one stream, a line at a time, and reports on the requests in them, in text or in CSV.

## Topics

### [Scripting](Scripting.md)

Programs that run as commands: arguments, standard input, files, paths and folders, running other commands, and building a program into a command of its own that takes options as other commands do.

### [Text and Data](Data.md)

Strings, regular expressions, lists and tables, reading and writing JSON and CSV, reading XML, statistics and charts of data, dates and times, bytes, hashes, checksums and secrets, compressed files and archives, and big integers.

### [Memory and Resources](Memory.md)

How long the strings, memory, files and handles that words leave last, which ones you give back, and scopes, which give them back for you when a word ends, even when it throws.

### [Tasks](Tasks.md)

Running words side by side in tasks, passing work between them through channels, groups that wait for the tasks they start, what happens when a task fails or is cancelled, and a pool of workers.

### [Networking](Networking.md)

Fetching web pages, talking to web services, serving HTTP, making connections and servers of your own, and talking to boards over serial ports.

### [Databases](Databases.md)

Keeping data in SQLite, in a file or in memory: running SQL, reading rows, binding parameters, transactions, tasks that share a database, and writing a driver of your own, and then talking to Redis over a socket.

### [The Terminal](Terminal.md)

Printing in color, drawing on the screen, graphs and charts that can be saved as pictures, and turtle graphics.

### [Packages](Packages.md)

Using packages that other people wrote, getting them with `--get`, choosing their versions, and writing packages of your own.

### [Testing](Testing.md)

Writing tests, running files of them with `--test`, finding the definitions that they miss, testing with random inputs, and assertions.

### [Finding Bugs](Debugging.md)

Reading an error, watching the stack with `~~`, stopping where a program failed with `--debug`, stepping through words with `DBG` and `BREAK:`, seeing what tasks are doing with `.TASKS`, and finding what's slow with `--profile`.

### [Editing Ian's Forth](Editing.md)

Setting up VS Code, Neovim and Helix with Ian's Forth's language server, for colors, help on hover, completion, warnings as you type and formatting, and checking programs and their layout in CI with `--check` and `--format --check`.

### [Programming with Coding Agents](CodingAgents.md)

Writing Ian's Forth with a coding agent: finding out what's installed, the MCP server, looking words up rather than guessing, a loop of small definitions, the checker and tests, the mistakes agents make, and where to run the code they write.

### [Interfaces](Interfaces.md)

Declaring words that different kinds of value each do in their own way, implementing them more than once, choosing an implementation while a program runs, and standing in for one in tests.

### [Calling C](CallingC.md)

Declaring the functions of a C library and calling them, strings, structs and other memory that C uses, callbacks, handles, functions that wait, and packages that bind a library.

### [Embedding in .NET](Embedding.md)

Running Ian's Forth inside a program written in C#: making an interpreter, running Forth from a string or a file and reading its errors, words written in C#, handing Forth's words to C#, cancelling and waiting, tasks and threads, and disposing of an interpreter.

## Idiomatic Ian's Forth

How to write a program that reads like other Ian's Forth programs, in nine pages that are best read in order.

### [Laying Out Source](Layout.md)

Where to break a definition into lines, indenting control structures, stack comments, comments that say why, the order of definitions, names, the files of a project, and having `--format` lay out a file for you.

### [Small Words](Factoring.md)

Words that do one thing, the order of a word's inputs, and what to do when the stack gets crowded: a helper word, a local, or a variable.

### [Word Lists and Packages](WordLists.md)

Where a program's words go, names that the built-in words have, what a package makes public, warnings that one word hides another, and word lists of a program's own.

### [Choosing an Abstraction](Abstraction.md)

When a word is enough, and when to reach for a quotation, a deferred word, an interface, a defining word, or code that runs while compiling.

### [Errors and Resources](Failure.md)

How a word fails, errors of your own, catching an error and rewording it, failing partway without leaving things half done, and who gives back what was opened.

### [Concurrent Programs](Concurrency.md)

What tasks are for, groups and channels, a task's own memory, long computations, cancelling and deadlines, and testing words that wait.

### [The Shape of a Program](Programs.md)

Keeping what a program computes apart from its input and output, and how a command-line tool, a data tool, a service for a device and a network service are each laid out.

### [Standard Forth and Ian's Forth](Portability.md)

Telling the standard words from Ian's Forth's own, keeping the portable part of a program apart, filling a gap on another Forth, and the differences that catch code out.

### [Reviewing a Program](Review.md)

A checklist for reviewing a program or a package, with a link to the guide that says why for each item.

## About Ian's Forth

### [Design Principles](Design.md)

What Ian's Forth is for and what it isn't, how its words are shaped, named and fail, and what a version number promises.

### [Standard Conformance](Conformance.md)

What Ian's Forth has from the standard, how that's tested, and the choices the standard leaves to each system.

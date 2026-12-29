## Tutorials

Each tutorial builds something a step at a time. The first nine are the parts of Learning Forth, for someone who programs in another language and hasn't used Forth, and are best read in order, a part at a sitting. The one after them is a way in for someone who already knows Forth, and the rest each build a whole program.

* [**Forth's Model**](Tutorial.md): Starts where Get Started leaves off, with words that run in order, the stack, stack effects, getting help, the dictionary and reading an error. Start here if you program but haven't used Forth.
* [**Values and Memory**](Values.md): What an item on the stack can stand for, variables, constants and values, memory of your own, numbers with fractions on a stack of their own, and text as an address and a length.
* [**Definitions That Read Well**](Definitions.md): Turns a word that works but is hard to follow into small words with good names, stack comments that Ian's Forth checks, locals where they help, and a short stack.
* [**Control Flow and xts**](ControlFlow.md): Decisions, counted loops and loops that test, passing words to other words as execution tokens, and quotations.
* [**Interpreting and Compiling**](Compiling.md): What `:` does, immediate words, words that define words, word lists, and telling the standard words from Ian's Forth's own.
* [**Organizing a Program**](Organizing.md): Programs in files, loading one file from another with `INCLUDE` and `REQUIRE`, keeping a file's helpers to itself, projects, and packages.
* [**Catching Errors and Closing What You Open**](CatchingErrors.md): Throwing and catching exceptions, errors of your own, flags and iors, who owns what a word leaves, and scopes, which give it back however a word ends.
* [**A Real Program**](WeatherSummary.md): Builds a command that summarizes a CSV file of weather readings, with options, messages for a file it can't read, tests, and `--build`.
* [**Where to Go Next**](NextSteps.md): Interfaces, tasks, calling C, the rest of the guides, and Forth outside Ian's Forth.
* [**Ian's Forth for Forth Programmers**](Extensions.md): For someone who knows Forth already: the choices Ian's Forth makes where the standard leaves one open, its tools, the extensions worth learning first, and a program brought over from Gforth.
* [**Implementing the Game Snake**](Snake.md): Builds a snake game that you steer with the arrow keys, and shows how to draw on the screen, print in color, and read keys as they're pressed.
* [**Writing a Parser**](Parser.md): Writes a calculator for expressions such as `2 + 3 * (4 - 1)`, reading them a token at a time with a scanner, and turning a grammar into Forth words that call each other.
* [**Building a Web App**](WebApp.md): Builds a small web app that keeps count of the birds that visit a garden, with a page, a form, a JSON API and photo uploads, serving it with `HTTP-SERVE` and growing it one route at a time while it runs.
* [**Writing a Package**](WritePackage.md): Writes a small package, publishes it on GitHub, and uses it from another program, updating it to a new version along the way.
* [**Building a Weather Station**](WeatherStation.md): Builds a program that reads the humidity from a few stations on a schedule, logs each reading, keeps them in gzipped files a day to a file, and stops in order when it's asked to, with tasks, a ticker and signals, and a simulated station so it runs without a board.
* [**Writing a Network Service**](ReadingsService.md): Builds a service that answers questions about the weather station's readings over TCP, in text from templates or in JSON, with a task for each connection and limits on what a client can make it do.
* [**Analyzing Logs**](LogReader.md): Builds a program that reads a web server's rotated and gzipped access logs as one stream, a line at a time, and reports on the requests in them, in text or in CSV.

## Topics

Each area starts with how that part of Ian's Forth works, and then has a guide for each task.

* [**Command-Line Programs**](Scripting.md): Running a program as a command and what its exit status says, code on the command line with `-e` and `-n`, arguments and the environment, standard input and output in a pipeline, building a program into a command of its own, options and settings from a file or the environment, and logging.
* [**Files and Streams**](FilesAndStreams.md): How one file id stands for a file, a pipe, a socket or a string, so the same words read and write all of them, and who closes it.
    * [**Files**](Files.md): Writing a file and reading it back, whole or a line at a time, copying files, replacing a file so that whatever reads it finds it whole, and temporary files and folders that delete themselves.
    * [**Paths and Folders**](Folders.md): Taking paths apart and putting them together, making and walking folders, finding the files that match a pattern, and the current folder.
    * [**File Systems**](FileSystems.md): Running a word on files in memory, in an archive, or in a file system of your own in place of the disk, such as for a test.
    * [**Streams**](Streams.md): Text and bytes over sockets, pipes and serial ports, layers that join, limit, count and hash a stream as it's read, writing to several places at once, pipes between tasks, and file ids made in Forth.
* [**Running Other Programs**](RunningPrograms.md): Running a command and capturing its output, quoting what goes into it, passing it input, reading and writing a program as it runs, giving it a folder and variables of its own, and stopping one that takes too long.
* [**Text**](Text.md): Strings and Unicode, numbers as text and back, keeping a string, regular expressions, reading text a piece at a time with a scanner, and lining text up in columns.
* [**Data Formats**](Data.md): Reading and writing JSON and CSV, reading XML, whole or a value at a time, summing a column of a CSV file, filling in templates for pages and reports, and data from outside that's damaged or made to cause trouble.
* [**Collections**](Collections.md): Tables that keep a value under a string, vectors that grow, sorting and searching, priority queues, grouping, and summing data up with statistics and a bar chart.
* [**Numbers**](Numbers.md): Whole numbers, floating-point numbers and big integers, each on a stack of its own, how floating-point numbers print and compare, bits, random numbers that repeat for a test, and the arithmetic that cryptography does with big integers, shown by encrypting a message with RSA.
* [**Bytes**](Bytes.md): How text becomes bytes and back, and why a character above 255 isn't a byte.
    * [**Encodings and Hashes**](Encodings.md): UTF-8, UTF-16, hexadecimal and base64, SHA-256 and HMAC, the numbers in a file format's bytes, and checksums such as CRC32.
    * [**Compressed Files and Archives**](Archives.md): Gzip and deflate, reading a gzipped log a line at a time, reading and writing tar and zip files, and archives that someone else made.
    * [**Secrets**](Secrets.md): Secure random bytes, UUIDs, keys made from passwords, two-factor codes, and encryption and signatures.
* [**Dates and Times**](Time.md): Reading and writing dates, time zones and summer time, adding a month on the calendar, durations, and measuring how long something takes.
* [**Memory and Resources**](Memory.md): How long the strings, memory, files and handles that words leave last, which ones you give back, and scopes, which give them back for you when a word ends, even when it throws.
* [**Reporting Errors**](ReportingErrors.md): Making an error of your own with a message that says what was wrong, rewording an error you caught without losing its reason, logging an error and carrying on, and what errors from tasks and packages say.
* [**Interfaces**](Interfaces.md): Declaring words that different kinds of value each do in their own way, implementing them more than once, choosing an implementation while a program runs, and standing in for one in tests.
* [**Tasks and Channels**](Tasks.md): Running words side by side in tasks, passing work between them through channels, sharing state across a wait, groups that wait for the tasks they start, what happens when a task fails or is cancelled, tickers and alarms, stopping cleanly on Ctrl+C or a signal, and a pool of workers.
* [**Networking**](Networking.md): Fetching web pages, talking to web services, serving HTTP, making connections and servers of your own, TLS, WebSockets, the limits a server needs, datagrams and addresses, and retrying a request until a deadline.
* [**Serial Ports and Devices**](SerialPorts.md): Talking to a board such as an Arduino over a serial port, finding which port it's on, and reading what it sends in a task while you go on typing.
* [**Databases**](Databases.md): Keeping data in SQLite, in a file or in memory: running SQL, reading rows, binding parameters, transactions, tasks that share a database, and writing a driver of your own, and then talking to Redis over a socket.
* [**Calling C**](CallingC.md): Declaring the functions of a C library and calling them, strings, structs and other memory that C uses, callbacks, handles, functions that wait, and packages that bind a library.
* [**Packages**](Packages.md): Using packages that other people wrote, getting them with `--get`, choosing their versions, and writing packages of your own.
* [**The Terminal**](Terminal.md): Printing in color, drawing on the screen, reading keys as they're pressed, graphs and charts that can be saved as pictures, and turtle graphics.
* [**Testing and Finding Bugs**](TestingAndFindingBugs.md): How tests and the tools for finding bugs fit together, from a test that fails to the word that made it fail.
    * [**Testing**](Testing.md): Writing tests, running files of them with `--test`, finding the definitions that they miss, testing with random inputs, and assertions.
    * [**Finding Bugs**](Debugging.md): Reading an error, watching the stack with `~~`, stopping where a program failed with `--debug`, stepping through words with `DBG` and `BREAK:`, seeing what tasks are doing with `.TASKS`, and finding what's slow with `--profile`.
* [**Tools**](Tools.md): Finding a word by its name or by what it does, checking a program without running it, running it again each time you save it, and output for scripts and coding agents to read.
    * [**Editing Ian's Forth**](Editing.md): Setting up VS Code, Neovim and Helix with Ian's Forth's language server, for colors, help on hover, completion, warnings as you type and formatting, and checking programs and their layout in CI with `--check` and `--format --check`.
    * [**Programming with Coding Agents**](CodingAgents.md): Writing Ian's Forth with a coding agent: finding out what's installed, the MCP server, looking words up rather than guessing, a loop of small definitions, the checker and tests, the mistakes agents make, and where to run the code they write.
    * [**Embedding in .NET**](Embedding.md): Running Ian's Forth inside a program written in C#: making an interpreter, running Forth from a string or a file and reading its errors, words written in C#, handing Forth's words to C#, cancelling and waiting, tasks and threads, and disposing of an interpreter.

## Idiomatic Ian's Forth

How to write a program that reads like other Ian's Forth programs, in nine pages that are best read in order.

1. [**Laying Out Source**](Layout.md): Where to break a definition into lines, indenting control structures, stack comments, comments that say why, the order of definitions, names, the files of a project, and having `--format` lay out a file for you.
2. [**Small Words**](Factoring.md): Words that do one thing, the order of a word's inputs, and what to do when the stack gets crowded: a helper word, a local, or a variable.
3. [**Word Lists and Packages**](WordLists.md): Where a program's words go, names that the built-in words have, what a package makes public, warnings that one word hides another, and word lists of a program's own.
4. [**Choosing an Abstraction**](Abstraction.md): When a word is enough, and when to reach for a quotation, a deferred word, an interface, a defining word, or code that runs while compiling.
5. [**Errors and Resources**](Failure.md): How a word fails, errors of your own, catching an error and rewording it, failing partway without leaving things half done, and who gives back what was opened.
6. [**Concurrent Programs**](Concurrency.md): What tasks are for, groups and channels, a task's own memory, long computations, cancelling and deadlines, and testing words that wait.
7. [**The Shape of a Program**](Programs.md): Keeping what a program computes apart from its input and output, and how a command-line tool, a data tool, a service for a device and a network service are each laid out.
8. [**Standard Forth and Ian's Forth**](Portability.md): Telling the standard words from Ian's Forth's own, keeping the portable part of a program apart, filling a gap on another Forth, and the differences that catch code out.
9. [**Reviewing a Program**](Review.md): A checklist for reviewing a program or a package, with a link to the guide that says why for each item.

## About Ian's Forth

* [**Design Principles**](Design.md): What Ian's Forth is for and what it isn't, how its words are shaped, named and fail, and what a version number promises.
* [**Upgrading**](Upgrading.md): The changes in each release that break programs, with the code to write instead.

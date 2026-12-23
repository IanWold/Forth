## Tutorials

### [The Basics](Tutorial.md)

Starts at the prompt and ends with a program in a file, introducing Forth along the way. Start here if you haven't used Forth before.

### [Implementing the Game Snake](Snake.md)

Builds a snake game that you steer with the arrow keys, and shows how to draw on the screen, print in color, and read keys as they're pressed.

### [Writing a Parser](Parser.md)

Writes a calculator for expressions such as `2 + 3 * (4 - 1)`, reading them a token at a time with a scanner, and turning a grammar into Forth words that call each other.

### [Writing a Package](WritePackage.md)

Writes a small package, publishes it on GitHub, and uses it from another program, updating it to a new version along the way.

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

Fetching web pages, talking to web services, making connections and servers of your own, and talking to boards over serial ports.

### [The Terminal](Terminal.md)

Printing in color, drawing on the screen, graphs and charts that can be saved as pictures, and turtle graphics.

### [Packages](Packages.md)

Using packages that other people wrote, getting them with `--get`, choosing their versions, and writing packages of your own.

### [Testing](Testing.md)

Writing tests, running files of them with `--test`, finding the definitions that they miss, testing with random inputs, and assertions.

### [Finding Bugs](Debugging.md)

Reading an error, watching the stack with `~~`, stopping where a program failed with `--debug`, stepping through words with `DBG` and `BREAK:`, seeing what tasks are doing with `.TASKS`, and finding what's slow with `--profile`.

### [Editing Ian's Forth](Editing.md)

Setting up VS Code, Neovim and Helix with Ian's Forth's language server, for colors, help on hover, completion and warnings as you type, and checking programs in CI with `--check`.

### [Programming with Coding Agents](CodingAgents.md)

Writing Ian's Forth with a coding agent: finding out what's installed, looking words up rather than guessing, a loop of small definitions, the checker and tests, the mistakes agents make, and where to run the code they write.

### [Interfaces](Interfaces.md)

Declaring words that different kinds of value each do in their own way, implementing them more than once, choosing an implementation while a program runs, and standing in for one in tests.

### [Calling C](CallingC.md)

Declaring the functions of a C library and calling them, strings, structs and other memory that C uses, callbacks, handles, functions that wait, and packages that bind a library.

## The Standard

### [Design Principles](Design.md)

What Ian's Forth is for and what it isn't, how its words are shaped, named and fail, and what a version number promises.

### [Standard Conformance](Conformance.md)

What Ian's Forth has from the standard, how that's tested, and the choices the standard leaves to each system.

### [Beyond the Standard](Extensions.md)

A tour of the words that Ian's Forth adds to the standard's, and where to read more about them.

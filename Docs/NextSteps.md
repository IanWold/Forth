This is the last part of Learning Forth. The eight parts before it went from Forth's model to a whole program, which covers most of what an everyday program uses. This one goes through what's left, with where to read about each: interfaces, tasks, calling C, the rest of the guides, and Forth outside Ian's Forth.

## Interfaces

When a program needs the same job done in more than one way, such as writing its output to a file, a string or a socket, or reading a real sensor or a stand-in for its tests, an interface lets the rest of the program be written once. An interface is a set of words that different kinds of value each do in their own way, much like an interface in Go or Java, and Ian's Forth's words for them come from Gforth's objects.fs, without its classes. [Interfaces](Interfaces.md) declares one, implements it twice, chooses an implementation while the program runs, and stands one in for another in tests. A deferred word from [the fifth part](Compiling.md#defining-words) is often enough when there's only one thing to change, and [Choosing an Abstraction](Abstraction.md) says when to reach for which.

## Tasks

A task runs a word while the rest of the program carries on, as a thread or a goroutine does, so a program can wait for two servers at once, or read a sensor while it writes a log. Tasks take turns rather than running at the same moment: each one runs until it waits, so tasks can share variables without locks, and a long loop gives the others a turn with `PAUSE`. Channels pass work from one task to another, and groups wait for every task that a word starts. At the prompt, tasks take their turns while Ian's Forth waits for you to type, and `.TASKS` lists what each one is doing. [Tasks](Tasks.md) explains the words from the start, and [Concurrent Programs](Concurrency.md) puts tasks together so that none of them is still running when the word that started them returns.

## Calling C

When what you need is in a C library already, such as a database engine or a library that talks to a device, Ian's Forth can call its functions from a Forth file, with nothing to compile, through words that come from Gforth's C interface. [Calling C](CallingC.md) declares functions and calls them, passes them strings, structs and callbacks, and makes a package that binds a library, so that the people who use it need only Ian's Forth and the library. It works the other way too: [Embedding in .NET](Embedding.md) runs Ian's Forth inside a program written in C#.

## The guides

The [Learn](Learn.md) page lists the rest. Its other tutorials each build a whole program, as [the eighth part](WeatherSummary.md) did, but bigger: a snake game, a parser, a web app, a package, a weather station that reads its sensors on a schedule, a network service, and a log reader. Its topics each cover an area, such as scripting, text and data, memory, networking or the terminal. [Testing](Testing.md) and [Finding Bugs](Debugging.md) go further with the tools that the eighth and the first parts started on.

Idiomatic Ian's Forth, on the same page, is nine pages on writing programs that read like other Ian's Forth programs. It carries on from [the third part](Definitions.md), and starts with [Laying Out Source](Layout.md).

## Outside Ian's Forth

`HELP` and `--search` find any word, and the [word reference](https://ian.wold.guru/Forth/reference.html) has them all. For more about Forth itself, [Starting FORTH](https://www.forth.com/starting-forth/) by Leo Brodie is a classic introduction to the language, and the [Forth 2012 standard](https://forth-standard.org/standard/index), which Ian's Forth follows, has the exact rules of every standard word. If you know another Forth, [Ian's Forth for Forth Programmers](Extensions.md) says what's different here, and how to bring a program over from Gforth. For a program that has to run on other Forths too, [Standard Forth and Ian's Forth](Portability.md) says how to keep it portable.

## Exercises

The program in [the eighth part](WeatherSummary.md) added up the rain at three stations: 15 millimeters at the harbor, 2 at the meadow and 19 on the ridge. Find a word that draws a bar chart of a table, without knowing its name, and chart those totals in a program, with the wettest station first.

<details>
<summary>Solution</summary>

`ians-forth --search "bar chart"` finds `BAR-CHART`, and `HELP BAR-CHART` says that it draws the keys in the order that `SORT-TABLE` puts them in. Save this as `rain.fth`:

```forth rain.fth
TABLE VALUE RAIN
15 S" harbor" RAIN TABLE!  2 S" meadow" RAIN TABLE!  19 S" ridge" RAIN TABLE!
RAIN ' > SORT-TABLE  RAIN BAR-CHART
RAIN FREE THROW
```

```console
$ ians-forth rain.fth
ridge  ██████████████████████████████████████████████████ 19
harbor ███████████████████████████████████████▌ 15
meadow █████▎ 2
```

</details>

---

Find out which of the words in your program aren't standard Forth, without looking each one up.

<details>
<summary>Solution</summary>

`--portability` lists them, with where each one is used:

```console
$ ians-forth --portability rain.fth
Words in rain.fth that aren't part of the Forth 2012 standard:

Ian's Forth's own:
  BAR-CHART   rain.fth:3:27
  SORT-TABLE  rain.fth:3:10
  TABLE       rain.fth:1:1
  TABLE!      rain.fth:2:20, rain.fth:2:46, rain.fth:2:72

Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out
```

</details>

---

That's the end of Learning Forth. The [Learn](Learn.md) page is the place to go from here.

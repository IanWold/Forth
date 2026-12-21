# Benchmarks

These programs measure how fast Ian's Forth runs, starts and loads, and how much memory it takes, so that a change can be checked against the commit before it, and Ian's Forth against Gforth and pForth.
Each one is a Forth program that checks its own answer, so a benchmark that got faster by getting the wrong answer fails instead.
`dotnet test` runs each one once at its smallest size, so a change that breaks one fails the tests.
The timings themselves aren't taken in CI, since shared machines swing too much to judge a change by.

## Running them

From the root of the repository:

```sh
dotnet run Benchmark.cs
```

It builds Ian's Forth from the working tree as a Release Native AOT binary, runs every benchmark at each of its sizes, and prints the results as a Markdown table.
What it's doing goes to standard error and the results to standard output, so `dotnet run Benchmark.cs > results.md` keeps just the results.
Before the table, it lists the machine, the operating system, the .NET SDK, the build, the commit and anything that makes the numbers less trustworthy, such as running on battery.

Names after `--` choose benchmarks by the start of their names, so `dotnet run Benchmark.cs -- fib load` runs fib and every size of load, and `startup` runs the three start-up benchmarks.
`--against COMMIT` builds that commit too, and prints the two side by side with a layout control, as the method below explains.
The commit's builds run the benchmark files as they were at that commit, SETUP included, in a folder of their own, so a benchmark that changed to keep up with a renamed word still compares.
A benchmark that the commit doesn't have shows as new, and one removed since then is left out.
`--runs N` changes how many times each benchmark is timed, which is 10 unless you say otherwise.
`--size N` runs the chosen benchmarks at that size instead of their own, as in `dotnet run Benchmark.cs -- many-tasks --size 50000`.
`--quick` runs each benchmark at its smallest size only, which shows that they all work without waiting for the large ones.

When `gforth-fast` and `pforth` are on the PATH, it runs them too, for the classic programs, start-up and loading, except when it's comparing commits.
If `gforth-fast` can't find its image, `gforth.fi`, as happens when it's unpacked rather than installed, put a script named `gforth-fast` on the PATH that runs it with `-i` and the image's path.
pForth's own dictionary has no room for 200,000 definitions, so for loading, the runner saves one with more room, as the line `\ pForth dictionary:` in load.fth says.
pForth's load time grows about four times when the file doubles, so its larger loads take minutes, and a run that takes more than 10 seconds is timed once rather than ten times.

Pinning to a core needs `taskset`, and the peak memory needs GNU time at `/usr/bin/time`, so both are only on Linux.
Anywhere else, the runner says what it couldn't do and goes on without it.

## The benchmarks

The classic programs are sieve, bubble, matrix, fib and mandelbrot.
They were written for this repository, rather than copied from Gforth's, which are GPL.
sieve counts the 1,899 primes in the classic sieve of 8,190 flags, bubble sorts 1,000 numbers from a pseudo-random sequence, matrix multiplies two 100 by 100 matrices of integers, fib finds the 25th Fibonacci number by recursion, and mandelbrot counts the points of a 64 by 64 grid that stay in the Mandelbrot set for 50 steps, in floating point.
Each one does its job as many times as its size says, and they're written in standard Forth, so that Gforth and pForth run them too.

The start-up benchmarks time Ian's Forth doing nothing.
`startup prompt` types `BYE` at the prompt, on standard input, `startup -e` runs `ians-forth -e BYE`, and `startup built` runs an empty program made with `--build`.
Gforth and pForth run the ones they have a way of doing.

load times loading a file of definitions such as `: W7 ( n -- n ) DUP 7 + SWAP DROP 1+ ;`, which its `SETUP` writes, with a check at the end that the last one works.
It loads 25,000, 50,000, 100,000 and 200,000 lines, because load time jumps where a garbage collection lands, and one size could sit on either side of a jump.

The memory benchmarks time memory from `ALLOCATE`, in standard Forth, so Gforth and pForth run them too.
allocate reserves blocks of 4, 16 and 64 cells, stores and reads a number in each, and frees them, as many times as its size says, and allocated-cells stores and adds up 1,000 cells of one block, which shows what reaching allocated memory costs next to the dictionary in the classic programs.

The next ones time the words that the guides lean on.
read-line and each-line count the lines of a file of a million lines with `READ-LINE` and `EACH-LINE`, and regex adds up a number that `MATCH?` and `GROUP` find on each of them.
json reads a file of 500,000 readings with `S>JSON`, about 14 MB, which is near the most that one string can hold.
format makes a row of a table a million times with `FORMAT`.
call-selector and call-direct do the same work through an interface's selector and through an ordinary definition, so the two can be compared, and call-c calls `labs` from C's standard library.

The task benchmarks time the multitasking words.
start-tasks starts 1,000 tasks that each add one to a count, and pause has two tasks give each other a turn with `PAUSE`.
channel-numbers and channel-strings send numbers or strings from one task to another through a channel that holds 16.
many-tasks starts 1,000 and then 10,000 tasks that all wait in `STOP` at once, and wakes them.
Tasks are threads of the operating system, which count against the limit on how many a user can run, so many-tasks doesn't look for the most it can start on its own: `--size` is the way to push it, on a machine where nothing else is running.

The waiting benchmarks have many tasks wait at once.
wait-ms has 100 tasks each wait 10 milliseconds ten times, so it can't take less than 100 milliseconds, and the rest is start-up and the cost of waiting.
wait-socket has 100 tasks each connect to a server in the same program, on port 8790, and wait for it to greet them.
write-socket sends a million lines over a socket, one `WRITE-LINE` at a time, to a task in the same program that counts them, on port 8791, which shows whether writing to a socket needs a buffer.

Every row also has the most memory the program had resident.
The ones to look at for memory are start-up, load at 100,000 lines, and many-tasks at 1,000, when they're all waiting at once.

## Writing one

A benchmark is a `.fth` file in this folder.
Its first line, as in `\ Sizes: 1000 1000000`, gives the sizes to run it at, and the test runs it at the smallest.
It defines `BENCHMARK ( n -- )`, which does its work at size n and uses `ABORT"` when the answer is wrong, and the runner runs it as `ians-forth sieve.fth -e "500 BENCHMARK"`.
If it needs a file to work on, it also defines `SETUP ( n -- )`, which the runner and the test run first, in the same temporary folder, so that writing the file isn't timed.
A line such as `\ Forths: ians-forth gforth-fast pforth` says that Gforth and pForth can run it too, which only works for standard Forth.

## Method

The binary is a Release Native AOT build, as the releases are.
The runner pins every run to one core with `taskset`, choosing the fastest core, which is a performance core on a processor that also has efficiency cores.
Each benchmark runs once first, to check its answer and measure its memory, and then ten times, with the Forths taking turns so that anything that drifts during the run affects them all alike.
The table gives the best of the ten, which is the number to compare, and the median, which shows how much they swung.
Each time is for the whole process, start-up included, so compare small numbers with the start-up rows.

Timings on a laptop swing by 30% or more on battery, or when the processor's energy preference isn't `performance`, so the runner checks both and warns.
The governor reads `powersave` either way under Linux's intel_pstate driver, so it doesn't check that.
Anything else running on the machine moves the numbers too, so close what you can, and don't trust numbers taken while something builds.

Code layout alone moves the call-heavy benchmarks, such as fib, by 10-18%, from where the compiler happens to put the code.
So `--against COMMIT` builds that commit twice: once as it is, and once with a harmless change that moves the code.
The change is a module initializer that reads an environment variable, which the runner adds to a temporary copy, and when this was written it moved `Words.Run` and most of the code for the words by 32 bytes, as the call that the earlier pass added did.
A first try, a module initializer that called `AppContext.SetData`, moved them by 256 bytes instead, which leaves the code on the same 64-byte boundaries and shows little of what layout does.
If the change is ever replaced, check how far the new one moves the code.
The change column is how much faster or slower the working tree is than the commit, and the layout column is how much the harmless change alone moved it.
A difference only counts when it's bigger than the layout column shows, and when it holds up across the benchmarks that it should affect.
Compare builds in the same run, as the runner does, rather than against numbers from another day.

## What earlier passes found

Ian's Forth was measured several times before this folder existed, with programs and scripts that lived outside the repository.

On 2026-12-11, at b86ed3c, Gforth's classic programs and a Mandelbrot loop ran about 6.4 times slower in Ian's Forth than in gforth-fast 0.7.3, with matrix furthest behind at about 13 times, and about 1.5 times slower than in pForth 2.0.1.
pForth was slower than Ian's Forth on bubble sort, since its `2@` and `2!` are written in Forth.
Loading 100,000 lines of definitions, though, Ian's Forth was 8 times faster than gforth-fast and 44 times faster than pForth.
All three started in about 4 milliseconds.

On 2026-12-13, at 36cea2c, a build with one harmless call to `TrimExcess()` at start-up ran fib 7-18% slower, which is where the layout control comes from.
The same pass found that about half of loading was garbage collection, and that load time has steps where a collection lands: 127 milliseconds at 75,000 lines, but 264 at 100,000.
Timings taken on battery, or with another energy preference, swung by 30% or more.

## Numbers

The numbers at this item's commit are to be measured on a quiet machine, on AC power, with the energy preference set to `performance` and Gforth and pForth on the PATH, by running `dotnet run Benchmark.cs` and putting its output here.

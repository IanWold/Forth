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
Gforth 0.7.3's own dictionary overflows at about 77,000 of them, so the line `\ Gforth dictionary: 64M` runs it with `-m 64M`.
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
xml-events counts the readings in a file of 500,000 with `EACH-XML-EVENT`, about 28 MB, which is more than one string can hold, so `S>XML` couldn't read it.
format makes a row of a table a million times with `FORMAT`.
statistics finds the sum, mean, median, standard deviation and 95th percentile of 1,000 readings as many times as its size says, as a program that summarizes its readings would.
collections goes through 200,000 requests as a log report would, counting the slow ones with `COUNT-IF`, finding the first stuck one with `FIND-NTH`, asking whether any failed with `ANY?` and grouping them by status with `GROUP-BY`, and then counts the weather stations, out of 50,000 with eight readings each, whose readings are all sensible, with `ALL?` inside `COUNT-IF`, as many times as its size says.
fmean, fmedian and fpercentile each time one of those words, which are written in Forth, on samples of 1 to 100,000 numbers, since on a large sample the C# words underneath hide what the Forth costs.
The smaller the sample, the more calls they make, so compare a size only with itself.
turtle-png, turtle-svg and turtle-draw draw a flower of 36 squares with the turtle package, which is written in Forth, and save it as a PNG or an SVG as many times as their size says, or show it in the terminal with `DRAW`, into a string.
charts-plot, charts-bar-chart and charts-sparkline draw a graph of `FSIN` with `PLOT`, a week of numbers with `BAR-CHART` and 24 numbers with `SPARKLINE` into a string, as many times as their size says.
charts-plot-data and charts-histogram draw samples of 10 to 100,000 readings with `PLOT-DATA` and `HISTOGRAM`, making more calls the smaller the sample, as fmean does, and charts-png and charts-svg save a graph of 1,000 readings with `SAVE-CHART`.
They were written to compare the chart words written in Forth with their C#, and the charts stayed C#, as [Design.md](../Docs/Design.md) says.
call-selector and call-direct do the same work through an interface's selector and through an ordinary definition, so the two can be compared, and call-c calls `labs` from C's standard library.

The task benchmarks time the multitasking words.
start-tasks starts 1,000 tasks that each add one to a count, and pause has two tasks give each other a turn with `PAUSE`.
channel-numbers and channel-strings send numbers or strings from one task to another through a channel that holds 16.
many-tasks starts 1,000 and then 10,000 tasks that all wait in `STOP` at once, and wakes them.
task-group starts 1,000 and then 10,000 tasks with `EXECUTE-TASK` inside `TASK-GROUP-EXECUTE`, which waits for them all, and gives their memory back with `FREE-LATER`.
Tasks are threads of the operating system, which count against the limit on how many a user can run, so many-tasks doesn't look for the most it can start on its own: `--size` is the way to push it, on a machine where nothing else is running.

The waiting benchmarks have many tasks wait at once.
wait-ms has 100 tasks each wait 10 milliseconds ten times, so it can't take less than 100 milliseconds, and the rest is start-up and the cost of waiting.
ticker has 100 tasks each take ten ticks of a `TICKER` of their own that ticks every 10 milliseconds, so it can't take less than 100 milliseconds either, and set beside wait-ms it shows what a ticker costs over `MS`.
wait-socket has 100 tasks each connect to a server in the same program, on port 8790, and wait for it to greet them.
write-socket sends a million lines over a socket, one `WRITE-LINE` at a time, to a task in the same program that counts them, on port 8804, which shows whether writing to a socket needs a buffer.
buffered-socket does the same through `OPEN-BUFFERED`, on port 8803, so the two show what the buffer saves.

The stream benchmarks time file ids made in Forth and the adapters, on the file of a million lines that read-line reads.
copy-fid copies it with `COPY-FID`, and chain-copy, chain-each-line and chain-read-line copy it or count its lines through three adapters, `OPEN-CONCAT`, `OPEN-LIMIT` and `OPEN-COUNTING`, so each sits beside copy-fid, each-line or read-line.
forth-reader counts its lines with `EACH-LINE` through a reader written in Forth that passes each `READ-FILE` on, and short-reads reads it through the same reader three characters at a time, so the two show what the words that read lines save by reading a block at a time, and what a read costs when they don't.
memory-pipe sends a million lines from one task to another through a `MEMORY-PIPE` that holds 4,096 characters.
tar-entries reads every file of a `.tar.gz` of 200 and then 2,000 files, each of 50 readings, with `EACH-TAR-ENTRY`, which unpacks the tar file once from start to end, as a program that reads a day's logs from an archive would.
gzip-writer compresses the same file through `OPEN-GZIP` with `COPY-FID`, and checks the length that gzip keeps at the end, so it sits beside copy-fid.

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

Code layout alone moves the call-heavy benchmarks, such as fib, by 10-35%, from where the compiler happens to put the code.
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

The columns for Ian's Forth were taken on 2026-12-29 at a5e4789, with the change that made `EACH-LINE` faster.
Gforth and pForth weren't installed that day.
Their columns come from 2026-12-22 at c7d2c67, when both were on the PATH.
Both runs used `dotnet run Benchmark.cs` on a quiet machine on AC power, with the energy preference set to `performance`.
Gforth's loads of 100,000 and 200,000 lines come from a second run on the afternoon of 2026-12-22, once load.fth gave it a bigger dictionary, since its own overflowed; its two smaller loads matched the first run's within 4%.

- Date: 2026-12-29 12:18 for Ian's Forth, and 2026-12-22 09:50 for Gforth and pForth
- Machine: 13th Gen Intel(R) Core(TM) i9-13900H, 20 logical cores
- System: Ubuntu 25.10, Linux 6.17.0-41-generic, and 6.17.0-40-generic on 2026-12-22
- .NET SDK: 11.0.100
- Build: Release, Native AOT, linux-x64, 10,008,392 bytes
- Commit: a5e4789 for Ian's Forth, with the change that made `EACH-LINE` faster, and c7d2c67 for Gforth and pForth
- Gforth: gforth 0.7.3, from Ubuntu 25.10's package, on 2026-12-22
- pForth: pForth 2.0.1, from Ubuntu 25.10's package, on 2026-12-22
- Pinned to core 7 with taskset
- Times: the best and the median of 10 runs, in milliseconds, except that a run over 10 seconds isn't repeated and has no median; peak: the most resident memory of one more run, in MB

| Benchmark        |       Size | ians-forth best |   median |  peak MB | gforth-fast best |   median |  peak MB | pforth best |   median |  peak MB |
| ---------------- | ---------: | --------------: | -------: | -------: | ---------------: | -------: | -------: | ----------: | -------: | -------: |
| startup prompt   |            |            3.72 |     3.83 |     14.3 |              3.4 |      3.7 |      2.8 |         1.1 |      1.3 |      1.9 |
| startup -e       |            |            3.48 |     3.72 |     13.8 |              3.4 |      3.9 |      2.8 |             |          |          |
| startup built    |            |            3.59 |     3.70 |     14.0 |                  |          |          |             |          |          |
| allocate         |      1,000 |            4.12 |     4.24 |     14.8 |              3.4 |      3.6 |      2.8 |         1.1 |      1.3 |      2.0 |
| allocate         |  1,000,000 |           218.7 |    221.0 |     28.5 |             47.4 |     48.0 |      2.8 |        89.0 |     90.5 |      2.0 |
| allocated-cells  |         10 |            3.69 |     3.76 |     14.1 |              3.2 |      3.4 |      2.8 |         1.4 |      1.4 |      2.1 |
| allocated-cells  |     10,000 |           273.4 |    279.0 |     14.2 |             34.6 |     35.0 |      2.8 |       292.9 |    295.6 |      2.1 |
| bubble           |          1 |            21.4 |     21.8 |     14.2 |              7.4 |      7.7 |      2.8 |        23.6 |     24.0 |      2.0 |
| bubble           |         20 |           359.3 |    371.6 |     14.3 |             82.4 |     83.4 |      2.8 |       446.8 |    450.2 |      1.9 |
| buffered-socket  |      1,000 |            4.46 |     4.60 |     15.1 |                  |          |          |             |          |          |
| buffered-socket  |  1,000,000 |           207.0 |    222.2 |     32.4 |                  |          |          |             |          |          |
| call-c           |      1,000 |            3.55 |     3.72 |     14.2 |                  |          |          |             |          |          |
| call-c           |  1,000,000 |            53.0 |     53.8 |     28.6 |                  |          |          |             |          |          |
| call-direct      |      1,000 |            3.56 |     4.02 |     14.2 |                  |          |          |             |          |          |
| call-direct      | 10,000,000 |           113.5 |    115.6 |     14.2 |                  |          |          |             |          |          |
| call-selector    |      1,000 |            3.53 |     3.72 |     14.2 |                  |          |          |             |          |          |
| call-selector    | 10,000,000 |           175.0 |    176.0 |     14.2 |                  |          |          |             |          |          |
| chain-copy       |      1,000 |            4.25 |     4.66 |     15.6 |                  |          |          |             |          |          |
| chain-copy       |  1,000,000 |           170.4 |    175.4 |     35.6 |                  |          |          |             |          |          |
| chain-each-line  |      1,000 |            4.45 |     4.82 |     15.4 |                  |          |          |             |          |          |
| chain-each-line  |  1,000,000 |           175.8 |    186.0 |     35.8 |                  |          |          |             |          |          |
| chain-read-line  |      1,000 |            4.33 |     4.46 |     15.6 |                  |          |          |             |          |          |
| chain-read-line  |  1,000,000 |           211.3 |    212.8 |     36.7 |                  |          |          |             |          |          |
| channel-numbers  |      1,000 |            3.51 |     3.69 |     14.5 |                  |          |          |             |          |          |
| channel-numbers  |    100,000 |            16.9 |     17.1 |     26.8 |                  |          |          |             |          |          |
| channel-strings  |      1,000 |            3.78 |     3.89 |     14.7 |                  |          |          |             |          |          |
| channel-strings  |    100,000 |            24.4 |     25.6 |     29.1 |                  |          |          |             |          |          |
| charts-bar-chart |          1 |            3.71 |     4.32 |     14.3 |                  |          |          |             |          |          |
| charts-bar-chart |      5,000 |            29.5 |     30.1 |     29.4 |                  |          |          |             |          |          |
| charts-histogram |         10 |           141.8 |    147.9 |     46.9 |                  |          |          |             |          |          |
| charts-histogram |      1,000 |            11.3 |     11.5 |     21.7 |                  |          |          |             |          |          |
| charts-histogram |    100,000 |            8.59 |     8.83 |     15.3 |                  |          |          |             |          |          |
| charts-plot-data |         10 |           172.6 |    174.0 |     46.4 |                  |          |          |             |          |          |
| charts-plot-data |      1,000 |            37.5 |     38.0 |     31.8 |                  |          |          |             |          |          |
| charts-plot-data |    100,000 |            29.2 |     29.3 |     18.4 |                  |          |          |             |          |          |
| charts-plot      |          1 |            3.88 |     4.47 |     14.4 |                  |          |          |             |          |          |
| charts-plot      |      2,000 |            30.5 |     31.4 |     29.4 |                  |          |          |             |          |          |
| charts-png       |          1 |            13.6 |     13.8 |     16.7 |                  |          |          |             |          |          |
| charts-png       |         20 |           188.0 |    190.8 |     54.3 |                  |          |          |             |          |          |
| charts-sparkline |          1 |            4.26 |     5.17 |     14.2 |                  |          |          |             |          |          |
| charts-sparkline |     20,000 |            18.6 |     19.0 |     26.9 |                  |          |          |             |          |          |
| charts-svg       |          1 |            3.92 |     4.15 |     14.4 |                  |          |          |             |          |          |
| charts-svg       |        200 |            57.1 |     58.7 |     30.9 |                  |          |          |             |          |          |
| collections      |          1 |            92.0 |     93.5 |     41.6 |                  |          |          |             |          |          |
| collections      |         20 |           434.3 |    440.3 |    118.8 |                  |          |          |             |          |          |
| copy-fid         |      1,000 |            3.55 |     3.74 |     14.2 |                  |          |          |             |          |          |
| copy-fid         |  1,000,000 |            16.4 |     16.5 |     14.4 |                  |          |          |             |          |          |
| each-line        |      1,000 |            3.65 |     4.00 |     14.2 |                  |          |          |             |          |          |
| each-line        |  1,000,000 |           102.1 |    102.9 |     14.2 |                  |          |          |             |          |          |
| fib              |          1 |            8.27 |     8.54 |     14.3 |              4.4 |      4.5 |      2.8 |         3.9 |      4.0 |      2.0 |
| fib              |        100 |           464.5 |    467.6 |     14.2 |            114.8 |    120.7 |      2.8 |       293.4 |    298.5 |      2.0 |
| fmean            |          1 |            6.06 |     6.36 |     15.0 |                  |          |          |             |          |          |
| fmean            |          8 |            5.30 |     5.52 |     15.0 |                  |          |          |             |          |          |
| fmean            |      1,000 |            4.57 |     4.65 |     14.9 |                  |          |          |             |          |          |
| fmean            |    100,000 |            7.00 |     7.23 |     15.0 |                  |          |          |             |          |          |
| fmedian          |          1 |            13.9 |     14.0 |     16.3 |                  |          |          |             |          |          |
| fmedian          |          8 |            12.6 |     13.1 |     17.8 |                  |          |          |             |          |          |
| fmedian          |      1,000 |            11.5 |     11.9 |     18.0 |                  |          |          |             |          |          |
| fmedian          |    100,000 |            23.5 |     23.7 |     17.9 |                  |          |          |             |          |          |
| format           |      1,000 |            4.23 |     4.27 |     14.7 |                  |          |          |             |          |          |
| format           |  1,000,000 |           669.7 |    672.3 |     28.7 |                  |          |          |             |          |          |
| forth-reader     |      1,000 |            3.53 |     3.75 |     14.8 |                  |          |          |             |          |          |
| forth-reader     |  1,000,000 |           105.0 |    107.6 |     31.5 |                  |          |          |             |          |          |
| fpercentile      |          1 |            14.2 |     14.6 |     16.1 |                  |          |          |             |          |          |
| fpercentile      |          8 |            14.0 |     14.3 |     17.9 |                  |          |          |             |          |          |
| fpercentile      |      1,000 |            11.8 |     12.0 |     18.1 |                  |          |          |             |          |          |
| fpercentile      |    100,000 |            23.7 |     24.0 |     18.0 |                  |          |          |             |          |          |
| gzip-writer      |      1,000 |            4.33 |     4.44 |     14.7 |                  |          |          |             |          |          |
| gzip-writer      |  1,000,000 |           460.4 |    464.8 |     14.9 |                  |          |          |             |          |          |
| json             |      1,000 |            4.06 |     4.20 |     15.2 |                  |          |          |             |          |          |
| json             |    500,000 |           238.7 |    239.9 |    451.4 |                  |          |          |             |          |          |
| load             |     25,000 |            30.4 |     30.9 |     42.4 |             99.4 |    102.0 |      5.8 |     4,462.1 |  4,530.6 |     28.4 |
| load             |     50,000 |            52.5 |     54.2 |     74.1 |            206.7 |    209.6 |      8.8 |    17,301.4 |          |     28.4 |
| load             |    100,000 |            98.5 |     99.6 |    135.6 |            398.6 |    406.5 |     14.9 |    67,796.4 |          |     28.5 |
| load             |    200,000 |           245.4 |    251.9 |    206.6 |            756.0 |    790.9 |     26.6 |   264,385.5 |          |     28.4 |
| mandelbrot       |          1 |            8.90 |     9.68 |     14.4 |              4.4 |      4.5 |      3.0 |         4.8 |      4.9 |      2.1 |
| mandelbrot       |        100 |           500.5 |    511.9 |     14.2 |            131.0 |    131.5 |      3.0 |       368.2 |    370.1 |      2.1 |
| many-tasks       |      1,000 |            61.2 |     62.7 |     40.9 |                  |          |          |             |          |          |
| many-tasks       |     10,000 |         2,981.7 |  3,027.2 |    251.6 |                  |          |          |             |          |          |
| matrix           |          1 |            44.9 |     45.7 |     14.4 |              8.4 |      9.1 |      3.0 |        36.3 |     36.7 |      2.3 |
| matrix           |         10 |           414.0 |    418.1 |     14.6 |             56.4 |     59.4 |      3.0 |       344.4 |    345.3 |      2.2 |
| memory-pipe      |      1,000 |            4.24 |     4.44 |     14.7 |                  |          |          |             |          |          |
| memory-pipe      |  1,000,000 |           384.1 |    387.3 |     32.5 |                  |          |          |             |          |          |
| pause            |      1,000 |            4.50 |     4.63 |     14.4 |                  |          |          |             |          |          |
| pause            |    100,000 |            89.5 |     90.0 |     14.4 |                  |          |          |             |          |          |
| read-line        |      1,000 |            4.20 |     4.40 |     14.2 |                  |          |          |             |          |          |
| read-line        |  1,000,000 |           102.6 |    103.5 |     14.2 |                  |          |          |             |          |          |
| regex            |      1,000 |            4.31 |     4.40 |     15.2 |                  |          |          |             |          |          |
| regex            |  1,000,000 |           408.3 |    417.4 |     29.3 |                  |          |          |             |          |          |
| short-reads      |      1,000 |            6.03 |     6.39 |     14.8 |                  |          |          |             |          |          |
| short-reads      |  1,000,000 |         1,739.1 |  1,767.9 |     29.1 |                  |          |          |             |          |          |
| sieve            |          1 |            4.11 |     4.30 |     14.4 |              3.4 |      3.5 |      2.8 |         1.6 |      1.7 |      2.0 |
| sieve            |        500 |           343.2 |    343.8 |     14.3 |             56.4 |     56.7 |      2.8 |       280.9 |    281.7 |      2.0 |
| start-tasks      |      1,000 |            54.7 |     55.9 |     40.8 |                  |          |          |             |          |          |
| statistics       |         10 |            4.42 |     4.50 |     14.7 |                  |          |          |             |          |          |
| statistics       |      5,000 |           261.5 |    264.2 |     29.1 |                  |          |          |             |          |          |
| tar-entries      |        200 |            5.42 |     5.63 |     15.4 |                  |          |          |             |          |          |
| tar-entries      |      2,000 |            21.7 |     22.2 |     23.6 |                  |          |          |             |          |          |
| task-group       |      1,000 |            59.3 |     61.9 |     41.0 |                  |          |          |             |          |          |
| task-group       |     10,000 |         2,870.4 |  3,078.9 |    272.2 |                  |          |          |             |          |          |
| ticker           |        100 |           107.9 |    108.2 |     17.8 |                  |          |          |             |          |          |
| turtle-draw      |          1 |            4.38 |     4.57 |     15.4 |                  |          |          |             |          |          |
| turtle-draw      |      2,000 |            38.3 |     38.8 |     27.1 |                  |          |          |             |          |          |
| turtle-png       |          1 |            7.98 |     8.12 |     17.7 |                  |          |          |             |          |          |
| turtle-png       |         20 |            75.9 |     76.5 |     52.6 |                  |          |          |             |          |          |
| turtle-svg       |          1 |            4.49 |     4.82 |     15.5 |                  |          |          |             |          |          |
| turtle-svg       |        200 |            29.4 |     30.1 |     36.9 |                  |          |          |             |          |          |
| wait-ms          |        100 |           107.5 |    107.7 |     19.1 |                  |          |          |             |          |          |
| wait-socket      |        100 |            12.2 |     13.0 |     21.9 |                  |          |          |             |          |          |
| write-socket     |      1,000 |            4.59 |     4.73 |     14.8 |                  |          |          |             |          |          |
| write-socket     |  1,000,000 |           356.0 |    359.4 |     31.3 |                  |          |          |             |          |          |
| xml-events       |      1,000 |            4.40 |     4.61 |     15.0 |                  |          |          |             |          |          |
| xml-events       |    500,000 |           301.1 |    301.9 |     33.1 |                  |          |          |             |          |          |


Ian's Forth runs the classic programs 3.8 to 7.3 times slower than gforth-fast, 5.1 times on average.
That's still closer than the 6.4 times of 2026-12-11.
pForth runs all of them but bubble 1.2 to 1.6 times faster.
Ian's Forth loads definitions 3 to 4 times faster than gforth-fast and over a hundred times faster than pForth, more as the file grows, and starts as fast as gforth-fast, though pForth starts in a third of the time and both take a quarter of its memory or less.
Against 2ae8751, where these benchmarks were added, a run at c7d2c67 on the morning of 2026-12-22 with the layout control found loading 9% slower up to 100,000 lines and 16% slower at 200,000, each-line 9% slower, call-selector 6% slower and start-up about 0.3 milliseconds slower, all beyond what the layout control moved, while the classic programs stayed within it or got a little faster.
On 2026-12-29, the classic programs ran 24 to 37% slower than on 2026-12-22.
A run against c7d2c67 that day found them 25 to 37% slower than c7d2c67, but the layout control alone slowed c7d2c67 by 24 to 35%.
So the difference is code layout, not slower code.

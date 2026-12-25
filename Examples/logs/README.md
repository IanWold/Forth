# Access logs

This program reads a web server's access logs and reports on the requests in them: how many there were and over what time, how many clients made them, what statuses they got, how long they took, and which paths were busiest. The server is the weather dashboard's, which shows the readings that the [weather station](../weather) takes, and its logs are invented, from clients at 192.0.2.x, the addresses set aside for examples. It reads the logs as logrotate leaves them, today's in `access.log` and older ones beside it, numbered and some of them gzipped, as one stream, without unpacking any of them first.

## Running it

From this folder, `ians-forth sample.fth` writes four days of the dashboard's logs into the `sample` folder, the same each time, and `ians-forth logs.fth sample/access.log` reports on them:

```console
$ ians-forth sample.fth
$ ians-forth logs.fth sample/access.log
Bytes: 69242, SHA-256 ee6c990d7aa7f178c756753dbf61ad7150cc38bf2d3d621b15e6e51998b617cf
Requests: 1155, from 2026-12-11T00:07:25Z to 2026-12-14T23:59:22Z
Clients: 40
Statuses: 2xx 1033, 3xx 40, 4xx 76, 5xx 6
Times: median 9ms, 95th percentile 251ms, slowest 1877ms
Busiest paths:
    482 /readings
    237 /readings/latest
    131 /
     94 /stations
     86 /alerts
Other lines: 9
```

A program writes the sample, rather than the repository keeping it, since two of its files are gzipped, and so aren't text. Each line of a log is one request, with its time, the client's address, the method, the path, the status, the bytes sent and how long it took:

```
2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5321 12ms
```

A line that isn't a request, such as the one the server writes when a client speaks TLS to it by mistake, counts under Other lines. The SHA-256 is that of the bytes the program read, once they're unpacked, so two reports with the same hash read the same logs, and `(zcat sample/access.log.3.gz sample/access.log.2.gz; cat sample/access.log.1 sample/access.log) | sha256sum` gives it too.

`--top` says how many of the busiest paths to list, and `--max-bytes` stops after that many bytes, for a quick look at the start of a big set of logs. The report says `(the limit)` after the bytes when it stopped there, and the line that the limit cut short counts under Other lines, since it's missing its end. `--strict` stops at bytes that aren't UTF-8 and says which line they're on, rather than reading them as U+FFFD, the replacement character. In place of a log's name, `-` reads standard input, as in `zcat old.log.gz | ians-forth logs.fth -`, and `--help` lists the options.

## How it works

`inputs.fth` opens the logs. `OPEN-LOG` looks for `access.log.1`, then `access.log.2` and so on, each gzipped or not, until there's no next one, and opens them oldest first, through `OPEN-GUNZIP` for the gzipped ones. `OPEN-CONCAT` joins them, so the rest of the program reads one stream. `OPEN-LINES` puts the layers over it: `OPEN-LIMIT` if there's a limit, `OPEN-COUNTING` to count the bytes, `OPEN-TEE` to pass each byte on to a hash from `OPEN-HASH` as it's read, and `OPEN-TEXT` to read the bytes as UTF-8, with `STRICT` for `--strict`. `CLOSE-LATER` closes each of them when the scope around it ends, newest first, so each layer closes before what it reads, even when reading fails partway.

`parse.fth` reads a line. `REQUEST?` matches it against one regular expression, and the words after it read the fields from the match. A line cut short never matches, since it would end partway through the time it took, before `ms`.

`summary.fth` counts and prints. `TALLY` counts a line, in tables of clients and paths and a vector of times, `EACH-LINE` runs it on each line, `FPERCENTILE` finds the median and the 95th percentile, and `SORT-TABLE` puts the busiest paths first. `REPORT` does all of it in a scope of its own, which gives back the tables and closes the layers when it ends.

`logs.fth` is the program itself: it declares the options, reads them and the log's name, and runs `REPORT`. `traffic.fth` makes up the dashboard's traffic from a seed, and `sample.fth` writes the sample with it, through `OPEN-GZIP` for the two gzipped days, so they're compressed as they're written.

## Testing it

```sh
ians-forth --test tests/*.fth
```

The tests give the program logs in strings and in memory file systems, rather than on the disk. They read them a character at a time, as a slow network gives them, through `OPEN-TRICKLE` from the iotest package that comes with Ian's Forth. They read them from a `MEMORY-PIPE` that another task writes into, as a pipe from another program gives them, and through `OPEN-SLOW` on the fake clock, where `TIMEOUT-EXECUTE` stops a report that takes too long and the layers still close. They also cut a line with the limit, damage a gzipped file, and check that the sample's report is the one above, and `--test` finds nothing left open or allocated when they finish.

## Building it

`ians-forth --build` makes the program into a command called `logs`, which runs without Ian's Forth installed:

```console
$ ians-forth --build
$ ./logs --top 3 /var/log/dashboard/access.log
```

# Readings service

This program answers questions about the readings that the [weather station](../weather) keeps, over TCP, a request to a line: the latest reading from each station, how many readings each station has, and what a station read on a given day. It reads the station's files as they are, a day to a file of gzipped CSV, through the [readings package](../readings), which the station uses to write them, so the two programs agree on the format without either of them spelling it out. It answers in text for a person at `nc` or in JSON for another program, and it answers many connections at once, a task to each.

It's a small service of its own rather than a web server, since its protocol is one line in and a short answer out, which `nc` or a few lines of any language can speak. The weather station serves its own readings over HTTP, as a page and as JSON.

## Running it

The service needs some readings to answer questions about, so first take a few with the weather station's simulated stations:

```console
$ cd ../weather
$ ians-forth weather.fth --stations garden,shed --every 1s --count 3
2026-12-14T09:30:00Z INFO Reading station=garden humidity=52
2026-12-14T09:30:00Z INFO Reading station=shed humidity=63
2026-12-14T09:30:01Z INFO Reading station=garden humidity=59
2026-12-14T09:30:01Z INFO Reading station=shed humidity=40
2026-12-14T09:30:02Z INFO Reading station=garden humidity=66
2026-12-14T09:30:02Z INFO Reading station=shed humidity=47
2026-12-14T09:30:02Z INFO Saved readings=6 file=readings/2026-12-14.csv.gz
2026-12-14T09:30:02Z INFO Stopped readings=6 reason=done
$ cd ../service
$ ians-forth service.fth --data ../weather/readings
2026-12-14T09:30:05Z INFO Listening port=7070 connections=16
```

The service listens on port 7070 until you stop it. In another terminal, `nc localhost 7070` connects to it, and each line you type is a request:

```console
$ nc localhost 7070
latest
Latest readings, on 2026-12-14
Station  Humidity  Time
garden        66%  09:30 UTC
shed          47%  09:30 UTC

day garden 2026-12-14
garden on 2026-12-14, 3 readings
Lowest   52%  at 09:30 UTC
Highest  66%  at 09:30 UTC
Mean     59%
Median   59%

json stations
{"day":"2026-12-14","stations":[{"name":"garden","readings":3},{"name":"shed","readings":3}]}
quit
```

These are the requests:

- **`latest`** gives the latest reading from each station, from the newest day's file.
- **`stations`** gives how many readings each station has on the newest day.
- **`day STATION DATE`**, as in `day garden 2026-12-14`, gives the lowest and highest readings of a station on a day, with their times, and the mean and median.
- **`help`** lists the requests, and **`quit`** closes the connection.

Putting `json` before a request, as in `json latest`, answers it with one line of JSON. A text answer ends with a blank line, so a program reading text answers knows where each one ends, and a JSON answer is always one line. A request the service can't answer gets an answer too, starting `error:` in text, or as `{"error":"…"}` in JSON, and the connection stays open:

```
day porch 2026-12-14
error: No readings from porch on 2026-12-14.

```

`ask.fth` asks one request and prints the answer, for a computer without `nc`, such as one running Windows, or for a script, since it leaves exit status 1 when the answer is an error. `--port` and `--host` say where the service is:

```console
$ ians-forth ask.fth json latest
{"day":"2026-12-14","stations":[{"name":"garden","humidity":66,"time":"2026-12-14T09:30:02Z"},{"name":"shed","humidity":47,"time":"2026-12-14T09:30:02Z"}]}
```

The service logs each request it answers, and each connection it closes and why, to standard error. Ctrl+C, or the SIGTERM that `kill`, docker or systemd sends, stops it: it stops taking connections, closes the ones it has, logs `Stopped signal=15` or whichever signal it was, and leaves with exit status 0.

`--port` sets the port and `--data` the folder of readings, which is `readings` unless you say otherwise, as the weather station's is. `--connections` says how many connections it answers at once, 16 unless you say otherwise, and a connection past that gets `error: Busy, so try again soon.` and is closed. `--idle` says how long a connection can wait between requests before the service closes it, 30 seconds unless you say otherwise. The same settings can go in `~/.config/weather-service/settings.json`, such as `{"port": 7171}`, or in environment variables such as `WEATHER_SERVICE_PORT`, and `--help` lists the options.

A request is at most 256 characters, and the service answers a longer one with an error and closes the connection, so a client can't make it keep a line of any length.

## How it works

`answers.fth` answers a request. `ANSWER` takes the request's line and leaves the whole answer in a string, which it makes with `>STRING-EXECUTE`, so that the answer is either all there or not there at all, and an error partway through can become an error answer instead. `NEWEST-DAY` finds the newest day's file with `GLOB`, and `EACH-READING`, from the readings package, reads its rows. The text answers come from templates in the `templates` folder, which `--build` embeds in the command, and `TABULATE` lines up their columns. The JSON answers are written with the `JSON` word list's words for writing JSON. `DAY-REQUEST` checks a `day` request's station name with the package's `STATION-NAME?` and its date with `S>TIME?`, so a request can't name a file outside the folder.

The service keeps what it needs for each request in `+USER` variables, which each task has its own copy of, so the tasks answering different connections never share a buffer.

`server.fth` takes the connections. `SERVE-READINGS` makes a server with `CREATE-SERVER` and a fixed number of tasks, its slots, and an `ACCEPTOR` task takes each connection with `ACCEPT-SOCKET` and hands it to a free slot with `START-TASK-WITH`. Each slot runs `CONVERSE`, which reads the connection's requests a line at a time with `READ-LINE` inside `TIMEOUT-EXECUTE`, so a connection that goes quiet is closed, and `CLOSE-LATER` closes the connection however the task ends. They all run inside `TASK-GROUP-EXECUTE`. When the stop comes, `SERVING` stops the acceptor and the slots with `KILL`, the group waits until they've all finished, and only then does the server close, so no task is left using it. A fixed number of slots means a burst of connections can't make the service start a thread for each one.

`service.fth` is the program itself: it declares the options, reads them, and runs `SERVE-READINGS` inside `SIGNALS-EXECUTE`, whose channel brings the signal that stops it.

The service's project file names the readings package in a `DEPENDS` line, and `project.lock` says which commit of it the service was tested with. The package's files are in `packages`, which `ians-forth --get` filled in, so the service builds without fetching anything.

## Testing it

```sh
ians-forth --test tests/*.fth
```

`tests/answers-test.fth` writes readings into a memory file system, with `MEMORY-SYSTEM`, and checks the whole text of each answer and each error, in text and in JSON. `tests/server-test.fth` runs the service in a task, on a port of its own on this computer, and talks to it as a client does, with `OPEN-SOCKET`: a conversation from the first request to `quit`, two connections at once, a request that's too long, a connection that goes quiet, a service that's busy, and a stop while a connection is open. It writes the readings into a memory file system too, and starts the service with `FILE-SYSTEM-EXECUTE`, so the service's task and the tasks that answer the connections read them there, and it checks the log line by line.

## Building it

`ians-forth --build` makes the program into a command called `weather-service`, which runs without Ian's Forth installed:

```console
$ ians-forth --build
$ ./weather-service --data /var/lib/weather/readings
```

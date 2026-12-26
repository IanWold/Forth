# Weather station

This program reads the humidity from weather stations every so often, logs each reading, keeps the readings in a folder, a day to a file of gzipped CSV, and serves a page with a chart of each station's recent readings, and the same readings as JSON. A station is a board with a humidity sensor that the program reads over a serial port, or a simulated station when there's no board, so it runs on any computer. It reads each station in a task of its own, so a slow station doesn't hold up the others, and it can run for months: it keeps the readings it hasn't saved yet in memory for a few minutes at most, and stops in order however it's asked to. It's the station from the [Interfaces guide](../../Docs/Interfaces.md) grown into a program.

## Running it

From this folder, `ians-forth weather.fth` reads a simulated station called garden once a minute until you stop it. `--every` sets the time between readings, and `--count` stops it after that many readings from each station:

```console
$ ians-forth weather.fth --every 1s --count 3
2026-12-14T09:30:00Z INFO Serving port=8080
2026-12-14T09:30:00Z INFO Reading station=garden humidity=52
2026-12-14T09:30:01Z INFO Reading station=garden humidity=59
2026-12-14T09:30:02Z INFO Reading station=garden humidity=66
2026-12-14T09:30:02Z INFO Saved readings=3 file=readings/2026-12-14.csv.gz
2026-12-14T09:30:02Z INFO Stopped readings=3 reason=done
```

The readings go into the `readings` folder, in a file for each day in UTC, and `zcat` shows what's in one:

```console
$ zcat readings/2026-12-14.csv.gz
time,station,humidity
2026-12-14T09:30:00Z,garden,52
2026-12-14T09:30:01Z,garden,59
2026-12-14T09:30:02Z,garden,66
```

The program saves the readings every five minutes, as `--save` says, and once more as it stops, adding to the day's file each time. The [readings service](../service) answers questions about them over TCP, and the [readings package](../readings) reads and writes them for both programs. The log goes to standard error, as Ian's Forth's logs do.

While it runs, a browser at http://localhost:8080/ shows each station's latest reading and a chart of its last day of readings, and reloads the page every minute. http://localhost:8080/readings.json has the same readings as JSON, for another program to read, as in `{"stations":[{"name":"garden","latest":{"time":"2026-12-14T09:30:02Z","humidity":66},"recent":[…]}]}`, with `"latest":null` for a station that hasn't been read yet. Each request gets a line in the log, such as `Answered task=DASHBOARD method=GET path=/ status=200`, and any other path gets 404. `--port` serves on another port, and `--port 0` on any port that's free, which the first line of the log names, as `Serving port=…` does above. If another program already has the port, the program stops before it reads anything, with exit status 1 and an error that names the port, such as `error: Unable to serve the dashboard: CREATE-SERVER: Unable to listen on port 8080: Address already in use [-274]`.

The page is served on every network the computer is on, for IPv4 and IPv6, so anyone who can reach the computer can see the readings, which is what you'd want on a home network. The program serves plain HTTP only. To add HTTPS, or to limit who can reach the page, run it behind a server such as Caddy or nginx and keep its own port behind a firewall.

`--stations` names the stations to read, separated by commas. A name on its own is a simulated station, which makes up its readings from its name, so each one reads differently, and `name=port` is a board on a serial port, such as `--stations garden,shed=/dev/ttyACM0`. `--baud` sets the serial ports' speed, which is 9600 unless you say otherwise. A board answers each line that says `humidity` with a line holding the humidity in percent, as the board in the Interfaces guide does. The port carries bytes and the board speaks ASCII, so its lines read as they are. A station's name is lowercase letters, digits and hyphens, since it goes in each row of the files.

Ctrl+C, or the SIGTERM that `kill`, docker or systemd sends, stops the program in order: it stops reading, saves what it hasn't saved yet, logs how many readings it took and the signal's number, as in `Stopped readings=3 reason=signal signal=15` after SIGTERM, stops serving, closes the stations, and leaves with exit status 0.

A station that doesn't answer within five seconds, as `--timeout` says, or that answers with something other than a number, misses that reading, and the program logs a warning, such as `Missed a reading station=shed reason=timeout`, and reads it again at the next tick. A station whose port fails stops the whole program, after it saves what it has, with `Stopped readings=… reason=failed`, the error, and exit status 1, since a program that runs under a service manager is better restarted than left reading the stations that still work. A station that can't be opened at the start stops it before it reads anything, with an error that names the station, followed by the words it happened in:

```console
$ ians-forth weather.fth --stations garden,porch=/dev/ttyUSB9
weather.fth:23:37: error: Unable to connect to the porch station: OPEN-SERIAL: serial: Unable to open /dev/ttyUSB9: No such file or directory. [-276]
```

The same settings can go in `~/.config/weather/settings.json`, such as `{"stations": "garden,shed=/dev/ttyACM0", "every": "5m", "port": 8090}`, or in environment variables such as `WEATHER_STATIONS` and `WEATHER_PORT`, and `--help` lists the options.

## How it works

`station.fth` declares the `STATION` interface, whose `HUMIDITY` reads the humidity, and implements it twice: `SIMULATED-STATION` makes up readings from a seed, and `SERIAL-STATION` asks a board. `CONNECT` chooses between them. A board that answers after the program has given up on it would leave its answer waiting on the port, to be read as the answer to the next question, so `ASK` reads and drops anything waiting before it asks again after a missed reading.

`sites.fth` keeps a *site* for each station: its name, its station, a channel for its readings, its recent readings for the dashboard, and the task that reads it, all in one structure. `CHECK-STATIONS` checks `--stations` before anything is opened. `CONNECTED` opens every station inside `SCOPE-EXECUTE`, so they're all closed when the program ends, however it ends, and so are the ones already open when a later one fails to open.

`sampler.fth` reads a station in a task of its own, which sends each reading down the site's channel. It takes the first reading straight away and the rest on the ticks of a `TICKER`, so the readings keep to the interval however long the station takes to answer, rather than drifting later each time. It gives the station `--timeout` to answer with `TIMEOUT-EXECUTE`, and sends a miss down the channel as a negative number, so that the task that logs the readings logs the misses too.

`recorder.fth` takes the readings from the channels, logs them, and keeps them in memory until it saves them. `RECORD` waits on every site's channel at once with `WAIT-CHANNELS`, along with the channel that tells it to stop and a ticker that tells it to save. It runs inside `TASK-GROUP-EXECUTE`, which the sampler tasks belong to, so when a station fails, the group cancels the other tasks and throws the station's error. `WATCH` registers the last save with `EXECUTE-LATER`, so the readings are saved, and the stop is logged, whether the program stops because it took all it was asked for, because of a signal, or because a station failed.

`dashboard.fth` writes the stations' recent readings as JSON with `WRITE-STATIONS-JSON`, and as a web page with a chart of each station's last 1440 readings, a day's worth at one a minute, with `WRITE-PAGE`, from the template in `templates/page.html`, and serves them. `DASHBOARD` is the word that `HTTP-SERVE-ON` runs for each request: it answers `/` with the page and `/readings.json` with the JSON, each written into a string that belongs to the request's task and is given back when the request ends, and logs the request. A request's word takes nothing on the stack, so the sites it shows are in the value `SHOWING`. The recorder adds to a site's readings while requests read them, which is safe because tasks take turns only where a word waits, and nothing waits between reading the readings and `RESPOND`, which takes its own copy of the answer.

`WATCH-AND-SERVE` runs `HTTP-SERVE-ON` in a task beside `WATCH`, in a task group of their own, so a failure in either one cancels the other. However `WATCH` ends, it closes the server, which makes `HTTP-SERVE-ON` return, and the group waits for that, so the page has stopped being served before the stations close. `SERVE-STATIONS` opens the stations, then the server, and watches and serves them. `WATCH-STATIONS` does the same without serving, which the tests of the readings use, since they run on a fake clock that stands still while a server waits.

`weather.fth` is the program itself: it declares the options and reads them along with the settings file, and runs `SERVE-STATIONS` inside `SIGNALS-EXECUTE`, whose channel brings the signal that stops it.

The program's project file names the readings package in a `DEPENDS` line, and `project.lock` says which commit of it the program was tested with. The package's files are in `packages`, which `ians-forth --get` filled in, so the program builds without fetching anything.

## Testing it

```sh
ians-forth --test tests/*.fth
```

The tests use simulated stations and stand-ins for a board's serial port, so they don't need a board: a station that answers, one that's slow, one that answers late, one that answers with nonsense, one that fails partway through, and one that never answers at all. They save the readings into a memory file system with `MEMORY-SYSTEM`, and stop `WATCH` with a channel of their own, as a signal would. They run on the fake clock of `FAKE-CLOCK-EXECUTE`, which starts at the same moment each time and jumps ahead whenever the program waits, so they check whole log lines, times included, and a day of readings an hour apart takes no time at all, midnight included.

The tests of serving can't use the fake clock, since it stands still while any task waits on the network, and a server always waits for its next connection. So they run on the real clock, on a server that `0 CREATE-SERVER` makes on a port that's free, and they wait for the program to take a reading before they ask for a page, rather than for some length of time. They ask with the net package's `HTTP-GET`, which needs libcurl on Linux. `dotnet test`, at the repository's root, also runs the program on a free port and stops it with SIGTERM, with a board on a pseudo-terminal, to check that it serves its page and JSON, saves the readings and leaves as it should.

## Building it

`ians-forth --build` makes the program into a command called `weather`, which runs without Ian's Forth installed:

```console
$ ians-forth --build
$ ./weather --stations garden=/dev/ttyACM0 --data /var/lib/weather/readings
```

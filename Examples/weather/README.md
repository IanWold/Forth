# Weather station

This program reads the humidity from a weather station every so often and logs each reading. The station is a board with a humidity sensor that the program reads over a serial port, or a simulated station when there's no board, so it runs on any computer. It's the station from the [Interfaces guide](../../Docs/Interfaces.md) grown into a program.

## Running it

From this folder, `ians-forth weather.fth` runs it with the simulated station until you stop it, and `--count` stops it after that many readings:

```console
$ ians-forth weather.fth --count 3
2026-12-14T09:30:00Z INFO Reading humidity=52
2026-12-14T09:30:01Z INFO Reading humidity=59
2026-12-14T09:30:02Z INFO Reading humidity=66
2026-12-14T09:30:02Z INFO Stopped readings=3
```

The log goes to standard error, as Ian's Forth's logs do. `--every` sets the time between readings, such as `--every 5m`, and `--help` lists the options.

`--port` names the serial port of a real station, such as `--port /dev/ttyACM0`, and `--baud` its speed, which is 9600 unless you say otherwise. The board answers each line that says `humidity` with a line holding the humidity in percent, as the board in the Interfaces guide does. The port carries bytes and the board speaks ASCII, so its lines read as they are.

## How it works

`station.fth` declares the `STATION` interface, whose `HUMIDITY` reads the humidity, and implements it twice: `SIMULATED-STATION` makes up readings from a seed, and `SERIAL-STATION` asks the board. `CONNECT` chooses between them.

`sampler.fth` reads the station in a task of its own, which sends each reading down a channel. It takes the first reading straight away and the rest on the ticks of a `TICKER`, which `TICKER-EXECUTE` makes and gives back, so the readings keep to the interval however long the station takes to answer, rather than drifting later each time. `WATCH` starts the task with `START-TASK-WITH`, which hands it the station, the interval and the count on its stack, and then takes the readings from the channel and logs them, until the task closes the channel once it's taken as many as it was asked for. It does this inside `TASK-GROUP-EXECUTE`, so when the station fails, the group stops `WATCH` from waiting for more readings and throws the station's error, and when `WATCH` is stopped, by Ctrl+C or a time limit, the group cancels the task and waits for it, so the next `WATCH` can start it again.

`weather.fth` is the program itself: it declares the options, reads them, and runs `WATCH`.

## Testing it

```sh
ians-forth --test tests/*.fth
```

The tests use the simulated station, a stand-in for the board's serial port, a station that's slow to answer, and a station that fails partway through, so they don't need a board. They run on the fake clock of `FAKE-CLOCK-EXECUTE`, which starts at the same moment each time and jumps ahead whenever the program waits, so they check whole log lines, times included, and three readings an hour apart take no time at all.

## Building it

`ians-forth --build` makes the program into a command called `weather`, which runs without Ian's Forth installed:

```console
$ ians-forth --build
$ ./weather --port /dev/ttyACM0
```

# Weather alerts

This is a .NET program that runs Ian's Forth inside it. It reads two weather stations, one on a roof and one in a garden, and raises alerts when their readings call for one, such as frost or a gale. The stations and the alerts are C#, and the rules that decide when to raise an alert are Forth, in `rules.fth`, so whoever looks after the stations can change the rules without building the program again.

It's the example for embedding Ian's Forth in a .NET program, and it uses only what the `Forth.Embedding` namespace makes public. It's the host from the [embedding guide](../../Docs/Embedding.md) grown into a program.

## Running it

From this folder, `dotnet run` simulates a day of readings, one every three hours, and prints the alerts:

```console
$ dotnet run
03:00  Warning  garden: Frost is likely.
06:00  Warning  garden: Frost is likely.
09:00  Problem  garden: FROST: TEMPERATURE: SENSOR-TEMPERATURE: The garden station isn't answering.
09:00  Problem  garden: GALE: WIND: SENSOR-WIND: The garden station isn't answering.
09:00  Problem  garden: MUGGY: HUMIDITY: SENSOR-HUMIDITY: The garden station isn't answering.
15:00  Danger   roof: Gale-force wind.
15:00  Notice   garden: Hot and humid.
18:00  Notice   roof: Frost is forecast for tomorrow.
18:00  Notice   garden: Frost is forecast for tomorrow.
21:00  Notice   roof: Frost is forecast for tomorrow.
21:00  Notice   garden: Frost is forecast for tomorrow.
```

`dotnet run -- my-rules.fth` runs it with rules of your own instead. A rules file that has an error stops the program before any reading, with the file, line and column of the error.

## How it works

`AlertHost.cs` makes an `Interpreter` and adds the C# words that rules are written with. `SENSOR-TEMPERATURE`, `SENSOR-HUMIDITY` and `SENSOR-WIND` read a station's latest reading, and throw the `OFFLINE` exception when the station isn't answering. `SENSOR-FORECAST` asks a forecast service for tomorrow's lowest temperature, and waits for it with `Stacks.Wait`, so a cancelled check doesn't leave it waiting. `ALERT` raises an alert, and `RULE` adds a rule.

`prelude.fth` declares the `STATION` interface that rules use, and implements it as `SENSOR` with a few lines of Forth over those C# words. A rule takes a station, so a station written in Forth meets the same rules, as the tests show.

`rules.fth` holds the rules, and `RULE` hands each one to the host as an execution token. For each reading, the host pushes each station onto the stack and runs each rule with `Execute`. A call returns a `ForthError` when the rule fails, rather than throwing, and the host prints it as a problem with that station.

## Testing it

```sh
dotnet test tests
```

The tests are in the `tests` folder, and `dotnet test` at the repository's root runs them with the rest of Ian's Forth's tests. They check the rules and the host, and how an interpreter behaves for a host: two interpreters side by side, errors from Forth and from C#, cancelling a rule that's stuck or waiting, disposing an interpreter whose tasks are still running, and the host's culture. They wait on signals from the program rather than on guessed times, and the only public types they use are the ones in `Forth.Embedding`.

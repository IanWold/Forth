Ian's Forth runs inside a .NET program as well as on its own, so a program written in C# can let whoever runs it change part of what it does in Forth, without building it again. In this guide, we'll build a small program of that kind, one step at a time: a host that reads a weather station and raises alerts, such as frost or a gale, from rules written in Forth. It's for C# developers, and it explains the Forth as it goes, though [Learning Forth](Tutorial.md) is the place to learn the language itself.

Why Forth? Forth is a very distinct language, with strong capabilities in areas that other languages don't have, and I believe any program whose embedded scripting could make use of them should use Ian's Forth. In particular, Forth is very strong at DSL-style programming, where a program builds a little language for its problem out of words, and I expect a lot of embedded scripting will find that attractive. The alert rules here are a small example: the host gives Forth a few words for its readings, and each rule is a short definition made of them.

One limit comes first. An interpreter runs with its host's authority, so the Forth in it can read and write files, run programs and use the network just as the host can, and Ian's Forth has no sandbox to stop it. It's for scripts you'd trust as you trust your own code, not for code from people you don't, as [Design Principles](Design.md#code-runs-with-your-authority) explains.

The API can change, too. Embedding is still experimental. A minor release can change the types and members that this guide uses. Its release notes then say what to write instead. The language and the command line keep what they have until a major version, as [Compatibility](Design.md#compatibility) explains.

By the end, our host will load its rules from a file and say where any mistake in them is, give the rules words written in C#, run them after every reading, carry on when a rule fails or never finishes, and wait for a slow service without holding everything up. The [weather alerts](https://github.com/IanWold/Forth/tree/main/Examples/alerts) in Examples are the same host grown into a complete program, with tests. You'll need the [.NET 11 SDK](https://dotnet.microsoft.com/download) and git.

## Adding Ian's Forth to a project

A host refers to Ian's Forth's own project, so clone the repository, and make a folder for the host beside it:

```sh
git clone https://github.com/IanWold/Forth.git
mkdir alerts
```

Then save this in `alerts` as `Alerts.csproj`:

```xml alerts/Alerts.csproj
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="../Forth/Forth/Forth.csproj" />
  </ItemGroup>

</Project>
```

It's an ordinary console program's project file, with a reference to `Forth/Forth.csproj` in the clone, which is the `ians-forth` program itself, so the first build takes a little longer while it builds that too. Everything a host uses is in one namespace, `Forth.Embedding`, and nothing outside it is public, so `using Forth.Embedding;` is the only `using` a file needs.

## A first interpreter

The smallest host makes an interpreter, gives it some Forth, and lets it print. Save this as `Program.cs` in `alerts`:

```csharp alerts/Program.cs
using Forth.Embedding;

using var forth = new Interpreter();

forth.Evaluate("""
    : FROST ( celsius -- )  1 < IF  ." Frost is likely." CR  THEN ;
    -2 FROST
    """);
```

The Forth defines a word called `FROST`. The `:` starts the definition and the `;` ends it, and `( celsius -- )` is its stack comment, which says that it takes a temperature from the stack and leaves nothing there. Inside it, `1 <` compares the temperature with 1, and `IF` and `THEN` print the alert only when it's lower, where `."` prints the text up to the next quote and `CR` ends the line. Then `-2 FROST` puts -2 on the stack and runs the word. Run it from the `alerts` folder:

```console
$ cd alerts
$ dotnet run
Frost is likely.
```

That's an interpreter running inside our program. It printed to the console because that's where an interpreter writes unless you say otherwise: `new Interpreter(new InterpreterOptions { Output = writer })` sends it to any `TextWriter`, and `Errors` and `Input` do the same for warnings and for what the Forth reads. The `using` matters, since disposing of an interpreter is what ends anything the Forth left running and closes the files it opened, as we'll see near the end.

## Rules from a file, and their mistakes

Rules written into the C# are no better than rules written in C#, since changing them still means building the program again, so we'll move them into a file that whoever looks after the station can edit. Save this as `rules.fth` in `alerts`, with a second rule for gales:

```forth alerts/rules.fth
: FROST ( celsius -- )
    1 < IF  ." Frost is likely." CR  THEN ;

: GALE ( kph -- )
    62 >= IF  ." Gale-force wind." CR  THEN ;
```

`Include` interprets a file as `INCLUDED` does, so the program only has to load the file and run the rules:

```csharp alerts/Program.cs
using Forth.Embedding;

using var forth = new Interpreter();

forth.Include("rules.fth");
forth.Evaluate("-2 FROST  70 GALE");
```

```console
$ dotnet run
Frost is likely.
Gale-force wind.
```

Whoever edits the rules will make mistakes, and the host has to tell them when they do. Here's an easy one to make, with `THEN` typed as `TEHN` in the gale rule:

```forth alerts/rules.fth
: FROST ( celsius -- )
    1 < IF  ." Frost is likely." CR  THEN ;

: GALE ( kph -- )
    62 >= IF  ." Gale-force wind." CR  TEHN ;
```

```console
$ dotnet run
Frost is likely.
```

The gale alert has gone, and nothing says why. Nothing was thrown, either: `Include` and `Evaluate` each returned an error, and the program ignored them both. Every call returns a `ForthError` when its Forth fails, and `null` when it doesn't, so the host checks each one:

```csharp alerts/Program.cs
using Forth.Embedding;

using var forth = new Interpreter();

if (forth.Include("rules.fth") is { } error) {
    Console.Error.WriteLine(error);
    return 1;
}

if (forth.Evaluate("-2 FROST  70 GALE") is { } failed) {
    Console.Error.WriteLine(failed);
}

return 0;
```

```console
$ dotnet run
rules.fth:5:40: error: TEHN: Unable to recognize word. [-13]
```

The error reads as `ians-forth` would print it, with the file, the line and the column, so whoever wrote the rule can find the mistake. A `ForthError` has the parts on their own too: `Code` is the number that `CATCH` would see, -13 for a word that isn't defined, and `Place` is `rules.fth:5:40`. An error from `Evaluate` has no place, since its text didn't come from a file. After an error, the interpreter empties the stacks, as the prompt does, so the next call starts clean.

Returning the error rather than throwing it is deliberate. I follow the practice that an exception is for something that's actually *exceptional*. When we run a Forth program, we expect some kind of result, and that can be a successful run and its output, or it can be an error. By default, neither should stop the program that's running the Forth. If you want yours to throw, it can check the error and throw. I'm not going to add throwing where it isn't needed. It's the same principle as not using exceptions for control flow.

Put `THEN` back before going on.

## Words written in C#

So far we've handed the rules their numbers, as in `-2 FROST`. Rules ought to read the station themselves, so we'll give Forth words for that, written in C#. A reading is a record, in `Reading.cs`:

```csharp alerts/Reading.cs
record Reading(int Hour, int Celsius, int Wind);
```

The station keeps its latest reading and adds the words that read it, `TEMPERATURE` and `WIND`. It stands in for a real one, with a day's readings made up. Save it as `Station.cs`:

```csharp alerts/Station.cs
using Forth.Embedding;

class Station {
    public static Reading[] Day { get; } = [new(3, -1, 20), new(9, 4, 35), new(15, 12, 70)];

    public Reading Latest { get; set; } = Day[0];

    public void AddWords(Interpreter forth) {
        forth.Define("TEMPERATURE", """
            ( -- celsius )

            Leaves the temperature that the station read last, in whole degrees Celsius.
            """,
            stacks => stacks.Push(Latest.Celsius)
        );

        forth.Define("WIND", """
            ( -- kph )

            Leaves the wind speed that the station read last, in kilometres an hour.
            """,
            stacks => stacks.Push(Latest.Wind)
        );
    }
}
```

`Define` adds a word to the interpreter that runs C#. The first line of its help is the word's stack effect, which says here that `TEMPERATURE` takes nothing and leaves a temperature, and after a blank line comes what the word does, written as a built-in word's help is. That's all Forth needs to treat the word as one of its own: `HELP TEMPERATURE` shows the help to whoever writes the rules, and the checker uses the stack effect to warn when a rule's stack comment disagrees with what the rule does. `Define` refuses help that doesn't start with a stack effect, with an `ArgumentException` that says so. The C# takes and leaves values through the `Stacks` it's given, and `Push` puts the reading's number on the data stack.

The rules can now read the station themselves, and raise an alert with a word of the host's, `ALERT`, rather than print:

```forth alerts/rules.fth
: FROST ( -- )
    TEMPERATURE 1 < IF  S" Frost is likely." ALERT  THEN ;

: GALE ( -- )
    WIND 62 >= IF  S" Gale-force wind." ALERT  THEN ;
```

`S" Frost is likely."` leaves a string as two items, its address and its length, which is how Forth passes text around. The host defines `ALERT` in `Program.cs`, which now runs the rules after each of the day's readings:

```csharp alerts/Program.cs
using Forth.Embedding;

using var forth = new Interpreter();
var station = new Station();

station.AddWords(forth);

forth.Define("ALERT", """
    ( addr u -- )

    Raises an alert with the text, about the reading that the rules are checking.
    """,
    stacks => Console.WriteLine($"{station.Latest.Hour:00}:00  {stacks.PopString()}")
);

if (forth.Include("rules.fth") is { } error) {
    Console.Error.WriteLine(error);
    return 1;
}

foreach (var reading in Station.Day) {
    station.Latest = reading;

    if (forth.Evaluate("FROST GALE") is { } failed) {
        Console.Error.WriteLine(failed);
    }
}

return 0;
```

`PopString` takes the address and the length off the stack and copies the text out, so the C# string is the host's, to keep as long as it likes. Run it, and the rules raise their alerts at the right hours:

```console
$ dotnet run
03:00  Frost is likely.
15:00  Gale-force wind.
```

Strings going the other way, from C# into Forth, are copies too. `Push` with a string copies the text into the interpreter's memory and pushes its address and length. Between calls, a string that the host pushes lasts until the next call returns, however many it pushes. One that a C# word pushes is that word's short-lived result, so Forth uses it straight away or copies it, as it would a built-in word's, and `Define` adds the sentence that says so to the help of any word whose stack effect leaves a string. [Memory and Resources](Memory.md) explains short-lived strings.

## Handing rules to the host

The host still has to name every rule, in `Evaluate("FROST GALE")`, so a new rule means changing the C# after all. We can have the rules hand themselves to the host instead. In Forth, `'` followed by a name leaves that word's execution token, or xt, a number that stands for the word, so we'll give the host a word called `RULE` that takes one and keeps it. Add `RULE` to `Program.cs`, and run each rule with `Execute`:

```csharp alerts/Program.cs
using Forth.Embedding;

using var forth = new Interpreter();
var station = new Station();
List<Xt> rules = [];

station.AddWords(forth);

forth.Define("ALERT", """
    ( addr u -- )

    Raises an alert with the text, about the reading that the rules are checking.
    """,
    stacks => Console.WriteLine($"{station.Latest.Hour:00}:00  {stacks.PopString()}")
);

forth.Define("RULE", """
    ( xt -- )

    Adds a rule, a word that the host runs after each reading.
    """,
    stacks => rules.Add(stacks.PopXt())
);

if (forth.Include("rules.fth") is { } error) {
    Console.Error.WriteLine(error);
    return 1;
}

foreach (var reading in Station.Day) {
    station.Latest = reading;

    foreach (var rule in rules) {
        if (forth.Execute(rule) is { } failed) {
            Console.WriteLine($"{reading.Hour:00}:00  Problem: {failed.Message}");
        }
    }
}

return 0;
```

`PopXt` turns the number into an `Xt`, which the host can keep and run as often as it likes. `Execute` runs a word with its arguments from `forth.Stacks`, and leaves its results there, as a word at the prompt would. A rule takes nothing and leaves nothing, so the host only has to run it, and say so when it fails. Now the rules file says which words are rules, and it can add one without anyone touching the C#, such as `CHILL`, for a reading that's cold and windy:

```forth alerts/rules.fth
: FROST ( -- )
    TEMPERATURE 1 < IF  S" Frost is likely." ALERT  THEN ;

: CHILL ( -- )
    TEMPERATURE 5 <  WIND 30 >  AND IF  S" Cold and windy." ALERT  THEN ;

: GALE ( -- )
    WIND 62 >= IF  S" Gale-force wind." ALERT  THEN ;

' FROST RULE  ' CHILL RULE  ' GALE RULE
```

```console
$ dotnet run
03:00  Frost is likely.
09:00  Cold and windy.
15:00  Gale-force wind.
```

A host can find an xt for itself too, with `forth.Find("FROST")`, which gives `null` when there's no such word. Either way, an `Xt` works only in the interpreter it came from, and giving it to another throws an `ArgumentException`. It keeps the word it was found as, so a later definition of the same name doesn't change what it runs, and it lasts until `MARKER` forgets the word or the interpreter is disposed. After `MARKER` has forgotten it, `Execute` returns -305, `ErrorCodes.Forgotten`, with a message that names the word and the marker, such as `LEVEL was forgotten by FORGET-RULES.`, even once a new definition has taken the name, so a host that reloads its rules with `MARKER` needs each rule's new xt, from `Find` or from `RULE` again.

## When a C# word fails

Stations stop answering, and when this one does, `TEMPERATURE` and `WIND` have nothing to leave. A word written in C# fails the way a Forth word does, with an exception that `CATCH` can catch, by throwing `ForthException`. First, readings need to say whether the station answered:

```csharp alerts/Reading.cs
record Reading(int Hour, int Celsius, int Wind, bool Offline = false);
```

And the station's words throw an exception of their own when it didn't:

```csharp alerts/Station.cs
using Forth.Embedding;

class Station {
    public static Reading[] Day { get; } = [new(3, -1, 20), new(9, 4, 35), new(15, 12, 70), new(21, 0, 0, Offline: true)];

    public Reading Latest { get; set; } = Day[0];

    public void AddWords(Interpreter forth) {
        var offline = forth.Exception("The station isn't answering.");

        forth.Define("OFFLINE", """
            ( -- n )

            Leaves the exception that TEMPERATURE and WIND throw when the station isn't answering.
            """,
            stacks => stacks.Push(offline)
        );

        forth.Define("TEMPERATURE", """
            ( -- celsius )

            Leaves the temperature that the station read last, in whole degrees Celsius.
            It throws OFFLINE if the station isn't answering.
            """,
            stacks => stacks.Push(Answering().Celsius)
        );

        forth.Define("WIND", """
            ( -- kph )

            Leaves the wind speed that the station read last, in kilometres an hour.
            It throws OFFLINE if the station isn't answering.
            """,
            stacks => stacks.Push(Answering().Wind)
        );

        Reading Answering() =>
            Latest.Offline ? throw new ForthException(offline) : Latest;
    }
}
```

`forth.Exception` makes a new exception code with a message, as Forth's `EXCEPTION` does, and `OFFLINE` gives the code to Forth, so a rule can tell this failure apart from any other. When nothing catches it, the error reaches the host, which prints it as a problem with the rule that failed. A rule that has something better to do catches it instead, as `SILENT` does here:

```forth alerts/rules.fth
: FROST ( -- )
    TEMPERATURE 1 < IF  S" Frost is likely." ALERT  THEN ;

: CHILL ( -- )
    TEMPERATURE 5 <  WIND 30 >  AND IF  S" Cold and windy." ALERT  THEN ;

: GALE ( -- )
    WIND 62 >= IF  S" Gale-force wind." ALERT  THEN ;

: SILENT ( -- )
    ['] TEMPERATURE CATCH  DUP OFFLINE = IF
        DROP  S" No reading from the station." ALERT  EXIT
    THEN
    THROW DROP ;

' FROST RULE  ' CHILL RULE  ' GALE RULE  ' SILENT RULE
```

```console
$ dotnet run
03:00  Frost is likely.
09:00  Cold and windy.
15:00  Gale-force wind.
21:00  Problem: FROST: TEMPERATURE: The station isn't answering.
21:00  Problem: CHILL: TEMPERATURE: The station isn't answering.
21:00  Problem: GALE: WIND: The station isn't answering.
21:00  No reading from the station.
```

Each problem's message says which words the error passed through, from the rule down to the C# word, as `ians-forth` would. `SILENT` catches the error instead. `['] TEMPERATURE` is `'` for use inside a definition, and `CATCH` runs the word it's given, leaving the temperature and 0 when it works, or only the exception's code when it doesn't. On `OFFLINE`, the rule raises an alert of its own and leaves with `EXIT`. On any other code, `THROW` throws the error on, and when `TEMPERATURE` worked, a `THROW` of 0 does nothing, so all that's left is to drop the temperature.

A `ForthException` can also carry a message of its own, as in `new ForthException(offline, "The roof station isn't answering.")`, and use any of the codes in `ErrorCodes`, such as `ErrorCodes.InvalidArgument` for an argument that's out of range. Any other exception from a C# word fails the word too, with code -21, and the `ForthError`'s `Exception` keeps the original, so the host can still see what went wrong in its own code. `Stacks` throws a `ForthException` itself when a value is missing, so a `Pop` from an empty stack fails the word with -4, the code for a stack underflow, without the word having to check.

## Stopping a rule that doesn't end

A rule can also fail by never finishing. Here's one that's easy to write by mistake, which waits after a gale for the wind to drop, so it can say so:

```forth alerts/rules.fth
: FROST ( -- )
    TEMPERATURE 1 < IF  S" Frost is likely." ALERT  THEN ;

: CHILL ( -- )
    TEMPERATURE 5 <  WIND 30 >  AND IF  S" Cold and windy." ALERT  THEN ;

: GALE ( -- )
    WIND 62 >= IF  S" Gale-force wind." ALERT  THEN ;

: SILENT ( -- )
    ['] TEMPERATURE CATCH  DUP OFFLINE = IF
        DROP  S" No reading from the station." ALERT  EXIT
    THEN
    THROW DROP ;

: CALM ( -- )
    WIND 62 >= IF
        BEGIN  WIND 40 <  UNTIL
        S" The wind has dropped." ALERT
    THEN ;

' FROST RULE  ' CHILL RULE  ' GALE RULE  ' SILENT RULE  ' CALM RULE
```

`BEGIN` and `UNTIL` go round until the wind is under 40, but the reading doesn't change while a rule runs, so at 15:00 `CALM` never ends, and neither does the host. It prints the gale alert and stops there, until you press Ctrl+C. A call runs until its Forth is done, so we'll give each rule a time limit, with a `CancellationToken`:

```csharp alerts/Program.cs
using Forth.Embedding;

using var forth = new Interpreter();
var station = new Station();
List<Xt> rules = [];

station.AddWords(forth);

forth.Define("ALERT", """
    ( addr u -- )

    Raises an alert with the text, about the reading that the rules are checking.
    """,
    stacks => Console.WriteLine($"{station.Latest.Hour:00}:00  {stacks.PopString()}")
);

forth.Define("RULE", """
    ( xt -- )

    Adds a rule, a word that the host runs after each reading.
    """,
    stacks => rules.Add(stacks.PopXt())
);

if (forth.Include("rules.fth") is { } error) {
    Console.Error.WriteLine(error);
    return 1;
}

foreach (var reading in Station.Day) {
    station.Latest = reading;

    foreach (var rule in rules) {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        if (forth.Execute(rule, limit.Token) is { } failed) {
            Console.WriteLine($"{reading.Hour:00}:00  Problem: {failed.Message}");
        }
    }
}

return 0;
```

```console
$ dotnet run
03:00  Frost is likely.
09:00  Cold and windy.
15:00  Gale-force wind.
15:00  Problem: CALM: until: User interrupt.
21:00  Problem: FROST: TEMPERATURE: The station isn't answering.
21:00  Problem: CHILL: TEMPERATURE: The station isn't answering.
21:00  Problem: GALE: WIND: The station isn't answering.
21:00  No reading from the station.
21:00  Problem: CALM: WIND: The station isn't answering.
```

When the token is cancelled, the call fails with -28, as Ctrl+C does for `ians-forth`, the next time the Forth goes round a loop or waits. It lands once, so a `CATCH` in the rule can catch it and tidy up, and the next call starts afresh. A word written in C# can't be stopped partway, though, so if it takes a long time, the cancellation lands when it returns. A host that stops its rules some other way, such as with a button, calls `forth.Cancel()` from any thread, which does the same to the call that's running, and nothing at all when no call is.

## Waiting for slow work

A word that asks a service for something, such as a forecast, has to wait for the answer. A C# word that blocks on a `Task` holds up the whole interpreter while it does, out of reach of cancelling. `Stacks.Wait` waits properly: the interpreter's other tasks take their turns, and cancelling the call ends the wait and cancels the token that the work was given. Let's add a `FORECAST` word to `Station.cs`, which waits for a made-up forecast service:

```csharp alerts/Station.cs
using Forth.Embedding;

class Station {
    public static Reading[] Day { get; } = [new(3, -1, 20), new(9, 4, 35), new(15, 12, 70), new(21, 0, 0, Offline: true)];

    public Reading Latest { get; set; } = Day[0];

    public void AddWords(Interpreter forth) {
        var offline = forth.Exception("The station isn't answering.");

        forth.Define("OFFLINE", """
            ( -- n )

            Leaves the exception that TEMPERATURE and WIND throw when the station isn't answering.
            """,
            stacks => stacks.Push(offline)
        );

        forth.Define("TEMPERATURE", """
            ( -- celsius )

            Leaves the temperature that the station read last, in whole degrees Celsius.
            It throws OFFLINE if the station isn't answering.
            """,
            stacks => stacks.Push(Answering().Celsius)
        );

        forth.Define("WIND", """
            ( -- kph )

            Leaves the wind speed that the station read last, in kilometres an hour.
            It throws OFFLINE if the station isn't answering.
            """,
            stacks => stacks.Push(Answering().Wind)
        );

        forth.Define("FORECAST", """
            ( -- celsius )

            Asks the forecast service for tomorrow's lowest temperature where the station is, in whole degrees Celsius, and waits for the answer.
            """,
            stacks => stacks.Push(stacks.Wait(AskForecast)),
            waits: true
        );

        Reading Answering() =>
            Latest.Offline ? throw new ForthException(offline) : Latest;
    }

    private async Task<int> AskForecast(CancellationToken cancellation) {
        await Task.Delay(50, cancellation);
        return Latest.Hour < 12 ? 3 : -2;
    }
}
```

A word that waits says so when it's defined, with `waits: true`, and then its help tells whoever writes the rules that other tasks take turns while it waits. Without it, `Wait` refuses, and the rule fails with "Only a C# word defined with waits set can wait." A rule for frost tomorrow goes in `rules.fth` after the others, and the line of `RULE`s gets one more:

```forth alerts/rules.fth
: FROST ( -- )
    TEMPERATURE 1 < IF  S" Frost is likely." ALERT  THEN ;

: CHILL ( -- )
    TEMPERATURE 5 <  WIND 30 >  AND IF  S" Cold and windy." ALERT  THEN ;

: GALE ( -- )
    WIND 62 >= IF  S" Gale-force wind." ALERT  THEN ;

: SILENT ( -- )
    ['] TEMPERATURE CATCH  DUP OFFLINE = IF
        DROP  S" No reading from the station." ALERT  EXIT
    THEN
    THROW DROP ;

: CALM ( -- )
    WIND 62 >= IF
        BEGIN  WIND 40 <  UNTIL
        S" The wind has dropped." ALERT
    THEN ;

: FROST-TOMORROW ( -- )
    FORECAST 1 < IF  S" Frost is forecast for tomorrow." ALERT  THEN ;

' FROST RULE  ' CHILL RULE  ' GALE RULE  ' SILENT RULE  ' CALM RULE  ' FROST-TOMORROW RULE
```

```console
$ dotnet run
03:00  Frost is likely.
09:00  Cold and windy.
15:00  Gale-force wind.
15:00  Problem: CALM: until: User interrupt.
15:00  Frost is forecast for tomorrow.
21:00  Problem: FROST: TEMPERATURE: The station isn't answering.
21:00  Problem: CHILL: TEMPERATURE: The station isn't answering.
21:00  Problem: GALE: WIND: The station isn't answering.
21:00  No reading from the station.
21:00  Problem: CALM: WIND: The station isn't answering.
21:00  Frost is forecast for tomorrow.
```

The forecast doesn't need the station, so it still comes at 21:00, and the same one-second limit covers a forecast service that never answers.

## Tasks and the end of the program

The alerts don't need tasks, but the Forth in a host can start them, as any program can, and they behave in a way that's easy to miss: they run only while a call does. Here's a program of its own to show it. Make a folder called `tasks` beside `alerts`, copy the project file into it, and save this there as `Program.cs`. To keep it short, it doesn't check what the calls return, which a real host would:

```csharp tasks/Program.cs
using Forth.Embedding;

using var forth = new Interpreter();

forth.Evaluate("""
    TASK METRONOME  METRONOME CONSTRUCT
    : TICKS ( -- )  3 0 DO  ." tick "  10 MS  LOOP  CR ;
    ' TICKS METRONOME START-TASK
    ." The task has started." CR
    """);

Console.WriteLine("Back in C#.");
forth.AwaitTasks();
```

```console
$ cd ../tasks
$ cp ../alerts/Alerts.csproj Tasks.csproj
$ dotnet run
The task has started.
Back in C#.
tick tick tick
```

`START-TASK` starts `TICKS` in a task of its own, but the task hasn't had a turn by the time `Evaluate` returns, and between calls it stays paused where it is, so the C# carries on first. The ticks come in `AwaitTasks`, which lets the program's tasks run until they've all ended, as the end of a file does for `ians-forth`. A task also gets turns whenever a call waits, as a rule does in `FORECAST`. If every task is waiting for another, `AwaitTasks` returns error -261 rather than waiting for ever. A task that fails, with nothing to `JOIN` it, writes its error to `Errors`, and then goes to `TaskFailed` in `InterpreterOptions`, if the host gave one, as a `ForthError`. That runs on the failing task's thread while the others wait, so it should be quick, and it mustn't call back into the interpreter.

`Dispose`, which `using` calls, is the hard stop. From any thread, it ends a call that's still running, which returns -28 with the message "The interpreter was disposed.", and cancels the program's tasks as `KILL` does, so their cleanup runs, though a task still going after half of `DisposeTimeout` ends without it. The timeout is five seconds unless you set another. Then it runs what the program registered to release, such as with `FREE-LATER`, and closes the files it opened, and after that every call throws `ObjectDisposedException`. It also retires the program's [C callbacks](CallingC.md#callbacks). A C library might keep one and call it later. The callback then gives back 0, as one that `MARKER` retired does. The C function that called it throws -305 in whichever interpreter called that function. A retired callback's slot is never used again. A process has only 16 for each kind of result. So a host that makes interpreters for as long as it runs needs their programs to free their callbacks. A program frees one with `FREE-CALLBACK` once C has let go of it. The packages that come with Ian's Forth free theirs. Dispose of every interpreter you make. Each task is a thread. An interpreter that's only dropped keeps the threads of its paused tasks.

`BYE` ends the program too, from any task. The call that ran it returns `null`, `ExitStatus` holds the status, which `(BYE)` can give, and the interpreter takes no more calls.

## Threads, and more than one interpreter

Calls are synchronous, by design. Each one runs on the thread that makes it, as the program's main task, and returns when its Forth is done, so a program with a user interface, or a server, makes its calls from a worker thread, such as one from `Task.Run`, rather than from the thread that draws the window or answers the request. Any thread can make a call, but an interpreter runs one at a time: a second call while one is running throws `InvalidOperationException`, and so do `Stacks`, `Find`, `Define` and `Exception` from another thread meanwhile. Inside a call, a word written in C# can't make a call into its own interpreter, and trying fails the word with -21, but it can run another word on the stacks it was given, with `stacks.Execute`. Between calls, `forth.Stacks` holds the main task's stacks, which is how a host pushes a word's arguments, runs it and pops its results.

For work that runs at the same time, make more than one interpreter. Interpreters share nothing of their own: each has its own words, memory, stacks, files and tasks, so a word that one defines, or a variable it sets, doesn't exist in another, and each can run on a thread of its own. One for each user, document or thread is reasonable, since they're cheap: in a host published with Native AOT, the first interpreter takes a millisecond or two to make, and each one after it less than a tenth of a millisecond, with about 100 KB of memory each. What they do share is the process, with its working directory, environment variables and terminal, and whatever the C interface has loaded. Their numbers and case don't depend on the culture the host runs in, either, so `1.5E0 F.` prints `1.5` under a German culture too.

[Design Principles](Design.md#interpreters-in-a-net-program) sets all of this down in one place, for when you need the exact rule.

## Where to go next

That's the host we set out to build: its rules can change without building it again, and it carries on when a rule fails, never finishes, or waits on a slow service. The [weather alerts](https://github.com/IanWold/Forth/tree/main/Examples/alerts) in Examples are this host grown into a program, with two stations, rules that take the station they check, an interface that the C# words implement with a little Forth, so that a station written in Forth meets the same rules as one written in C#, and tests of what this guide shows, through the same API. Its README says how to run it with rules of your own, and the [Interfaces](Interfaces.md) guide explains interfaces.

The API is seven types, and their XML doc comments, which your editor shows, say exactly what each member does. `Interpreter` is the one to start from: it makes an interpreter, runs Forth in it, adds words written in C#, and handles cancelling and disposing. `InterpreterOptions` says where the output, the warnings and the input go, what happens when a task fails, and how long `Dispose` waits.

A C# word works through `Stacks`, which pushes and pops numbers, flags, floats, strings and xts, and runs a word or waits inside the C# word. An `Xt` is a word that the host can run or push.

The other three are for failures. `ForthError` is what a call returns when its Forth fails, `ForthException` is what a C# word throws to fail as `THROW` does, and `ErrorCodes` has the error codes that a host meets most often.

Ian's Forth isn't the right choice for scripts you don't trust, since it has no sandbox, and its tasks take turns on one core, so work that needs several cores at once needs several interpreters. For now, only .NET programs can embed it.

# Examples

These are reference applications: programs written in Ian's Forth as they would be for real use. Each one uses several of Ian's Forth's features together, so they show how the features work with each other, and they're where problems show up that a guide, which shows one feature at a time, would miss.

Each application is a project, in a folder of its own with a `project.fth`, its tests in a `tests` folder, a README that says how to run, test and build it, and an AGENTS.md that tells a coding agent how to work on it. `ians-forth --test tests/*.fth` runs an application's tests from its folder, and `dotnet test` runs every application's tests along with Ian's Forth's own. `ians-forth --build` in its folder makes it into a command of its own.

The [weather station](weather) reads the humidity from a board over a serial port, or from a simulated station, in a task of its own, and logs each reading. It takes options for the port, the time between readings and how many to take, and it builds into a command called `weather`. It's the station from the [Interfaces guide](../Docs/Interfaces.md) grown into a program.

The [weather alerts](alerts) are a .NET program that runs Ian's Forth inside it, rather than a project: C# reads the stations and raises the alerts, and the rules that decide when to raise one are Forth. It's the example for embedding Ian's Forth, so it has a C# project and test project in place of a `project.fth`, and `dotnet test` runs its tests. It's the host from the [embedding guide](../Docs/Embedding.md) grown into a program.

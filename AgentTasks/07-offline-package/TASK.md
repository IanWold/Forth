# A package of units

This task is for Ian's Forth 0.11.0.

`station` is a project that prints a weather station's report in metric and imperial units.
Its unit conversions, `C>F` and `KMH>MPH` in `station/report.fth`, are wanted by other projects too.

Move them into a package called `units`, in a folder called `units` beside `station`, with the package's words in a word list of their own called `UNITS`.
Make `units` a git repository, and tag its first version `v1.0.0`.

Then have `station` use the package: its project file names it, the package comes into the project from the `units` folder, and `report.fth` loads it rather than defining the words itself.
The report prints the same as it does now, and `ians-forth --build` in `station` still builds it.

We're working offline, so nothing can come from the network.

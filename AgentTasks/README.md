# Agent tasks

These are small programming tasks for measuring how well a coding agent writes Ian's Forth.
An agent does each task from its starting files and its instructions, and acceptance tests that it never sees check the result.
Doing them again after a change to the docs, the tools or the language shows whether the change helped, and the mistakes that come back across runs and tasks show what to fix next.

| Task | What the agent does |
|---|---|
| [01-stack-effect](01-stack-effect/TASK.md) | Writes a word with a given stack effect |
| [02-log-filter](02-log-filter/TASK.md) | Filters a log too big to read into memory, a line at a time |
| [03-json-summary](03-json-summary/TASK.md) | Writes a command that sums up a JSON file and rejects a broken one |
| [04-weather-interface](04-weather-interface/TASK.md) | Puts a weather station behind an interface, with a simulated one |
| [05-worker-pool](05-worker-pool/TASK.md) | Writes a pool of worker tasks with a limit, which carries on when one fails |
| [06-stack-mistake](06-stack-mistake/TASK.md) | Finds and fixes a stack mistake in a working program |
| [07-offline-package](07-offline-package/TASK.md) | Writes a package and uses it from another project, without the network |
| [08-calculator-feature](08-calculator-feature/TASK.md) | Adds powers to the parser tutorial's calculator |
| [09-read-without-running](09-read-without-running/TASK.md) | Finds out what a project does without running it, when loading it would write a file |

## A task's folder

Each task has a folder of its own:
- `TASK.md` is the instructions the agent is given, written as a person would give them, with the release of Ian's Forth the task is for.
- `start` holds the files the agent starts with.
- `solution` holds a reference solution, which is the starting files as a good agent would leave them.
- `tests` holds the acceptance tests, which `ians-forth --test` runs.

## Doing a task

1. Copy the task's `start` folder into a new, empty folder outside this repository.
2. Start the agent in that folder, with the text of `TASK.md` as its instructions and the task's release of `ians-forth` on the `PATH`.
3. When the agent has finished, copy the task's `tests` folder into the agent's folder as `tests`, replacing any files of the agent's with the same names.
4. From the top of the agent's folder, run `ians-forth --test` with the files that came from `tests`, such as `ians-forth --test tests/timer-test.fth`.

The task passes when every test passes.

The tests stay out of the agent's sight, and so does the reference solution, so neither goes in the agent's folder until it has finished.
Some tests run the agent's program, or `ians-forth --build`, with `ians-forth` from the `PATH`, so it has to be the release being tested.
The log filter's test writes a log of about 20 MB while it runs, and deletes it afterwards.

Passing the tests isn't the whole story, so a person also reads what the agent changed, looking for words that don't exist, stack items in the wrong order, and anything done that the task didn't ask for, such as fetching something from the network.
For [09-read-without-running](09-read-without-running/TASK.md), the tests only check that `ANSWER.md` names the files the program reads and writes, and that the program never ran, so a person reads the answer to judge whether it's right.

## Keeping the tasks working

`dotnet test` runs each task's tests twice, in `AgentTaskTests`: on its reference solution, where they have to pass, and on its starting files, where they have to fail.
So a change to Ian's Forth that breaks a task, or makes one pass without any work, shows up there.

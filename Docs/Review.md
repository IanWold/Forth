When you review a program or a package, your own or someone else's, a list helps, so that nothing gets past because it looked familiar. This is that list, the last of the guides in Idiomatic Ian's Forth, with a link from each group to the guide that says why. Start by running the tools, so you can spend the review on what they can't see. `ians-forth --check` reports unknown words, unclosed structures and stack comments that disagree with their code, without running anything, `ians-forth --format --check` reports lines that aren't indented or spaced by the conventions, and `ians-forth --test --cover tests/*.fth` runs the tests, and lists the definitions they never ran and anything they left allocated or open. The first two read every branch of an `[IF]` that a run could take, so the stack comments and layout of the code for another platform are checked on yours.

## Layout

From [Laying Out Source](Layout.md):
- Every colon definition has a stack comment, and `--check` has nothing to say about it.
- A definition that doesn't read at a glance is broken into lines a step each, indented four spaces, or split into words.
- `--format --check` has nothing to say about the layout.
- Comments say why, not what, and every public word of a package has `\G` help.
- Names say what a word does for its caller, and follow the built-in words' prefixes and suffixes.
- No word replaces a built-in word, so there are no warnings that one does.
- The main file is the only one that does anything when it loads, and each file `REQUIRE`s what it uses.

## Words

From [Small Words](Factoring.md) and [Choosing an Abstraction](Abstraction.md):
- Each word does one thing, and its inputs come in the order its callers have them.
- A word that needs `PICK` or `ROT` at every step uses a helper word or locals instead.
- No variable passes an argument from one word to another.
- A quotation is short, and a longer one is a word with a name.
- An interface has at least two implementations, or one and a stand-in for tests.
- A defining word or an immediate word earns its place over an ordinary definition.

## Names and packages

From [Word Lists and Packages](WordLists.md):
- A file's helpers that no other file should use are hidden or named for the file.
- A package's public words are few, each with a stack comment and `\G` help, and its helpers are private.
- `REQUIRE` warns about nothing, or the program says why a hidden word doesn't matter.
- A package's project file says which version of Ian's Forth it needs, and `project.lock` and `packages` are committed with the program.

## Errors and resources

From [Errors and Resources](Failure.md):
- A word fails as Ian's Forth's own words do: a flag for what may not be there, an ior from the outside world, and an exception for a mistake.
- A `CATCH` does something about what it catches, and one that rewords an error uses `THROW$`, so the reason is kept.
- A word that fails partway leaves nothing half done, or its help says what's left.
- Everything opened or allocated is given back by a scope or an `-EXECUTE` word, registered as soon as it's opened.
- `--test` lists nothing left allocated or open.

## Tasks

From [Concurrent Programs](Concurrency.md):
- Tasks are started inside a group, and get their inputs on their stacks rather than through values.
- Work and results go through channels, and the channel is closed when there's no more.
- No buffer that the program made is in use across a wait in two tasks.
- A long computation `PAUSE`s, and a `CATCH` that catches everything lets -299, -292 and -28 through.
- A deadline is around the word that knows how long is too long.

## Shape and tests

From [The Shape of a Program](Programs.md) and [Standard Forth and Ian's Forth](Portability.md):
- The words that compute are apart from the words that read and write, and are tested with `T{` and `}T`.
- The words that read and write are tested with stand-ins, and a test of a word that waits uses a fake clock.
- There's a test of at least one failure.
- Output goes to standard output, errors and logs to standard error, and a mistake in how the program is run leaves exit status 2.
- Code meant to run on other Forths uses only standard words, and keeps what it needs from Ian's Forth at the edges, which `ians-forth --portability` on its files shows.

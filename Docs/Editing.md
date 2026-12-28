Ian's Forth has a language server built in, so an editor can give you what the prompt does: colors, the help for the word under the cursor, completion, and warnings as you type, along with formatting. `ians-forth --lsp` runs it, and any editor that speaks the Language Server Protocol can use it. This guide shows how to set it up in VS Code, Neovim and Helix, and then how to check your programs in CI with `ians-forth --check` and `ians-forth --format --check`, which report the same problems without an editor.

The language server needs Ian's Forth 0.12.0 or later. It reads your files without running any of them, following `INCLUDE`, `REQUIRE` and the project's packages within the project's folder, so opening a folder never runs its code, and running a program is always something you ask for.

## What the server does

As you type, it marks words it doesn't know, control structures such as `IF` without a `THEN`, comments and strings that aren't closed, and stack comments that disagree with their code, with the same messages that running the program would give. Hovering over a word shows its help if it's built in, or its stack comment and the comments above it if your program defines it. Completion offers the words in scope with their stack effects, including the ones your files define, and you can go to a word's definition, find everywhere it's used, and see a file's definitions in an outline.

It colors words as the prompt does: immediate words such as `IF` and `;`, words that read the name after them such as `:` and `VARIABLE`, the names they read, and numbers, strings and comments, each in a color of their own.

Its messages, help and colors are the same as Ian's Forth's own, since the server is made of the same parts: the dictionary, the help, the highlighter and the checker. I made it part of `ians-forth`, rather than a program of its own, so that nothing is written twice, and a new word shows up in your editor without a new extension.

It formats a file, or only the lines you've selected, by the conventions in [Layout](Layout.md#the-formatter), as `ians-forth --format` does: it indents each line four spaces for each structure it's inside and evens out the spaces between words, and never changes a word or where a line ends.

The server finds definitions by reading for the defining words it knows, such as `:`, `CREATE`, `VARIABLE` and `VALUE`. A word made by a defining word of your program's own, or by `EVALUATE`, is unknown to it, since finding it would mean running the program, so in a program that has such words, an unknown word is a hint rather than an error.

To learn what your files declare, the server runs Ian's Forth's own declaring words, such as `CONSTANT`, `VARIABLE`, `CREATE`, `BEGIN-STRUCTURE`, `VOCABULARY` and `C-FUNCTION`, and the stack, arithmetic, comparison and string words that work out what they're given, as in `60 60 * CONSTANT HOUR`. It never runs your own words, your immediate words, `DOES>` actions, the words that deferred words stand for, or C functions, and `C-FUNCTION` records a function's types without looking for it in the library. It goes by which word it is rather than by its name, so a word of your own named `CONSTANT` runs nothing either. Hovering over a constant shows its value when the server could work it out, and says the value isn't known when it comes from one of your words, since only running the program would tell, and that it depends on the platform when it comes from `S" PLATFORM" ENVIRONMENT?`. A flag like either could choose any branch of an `[IF]`, so the server checks them all, though in the branch for another platform, a word it can't find isn't reported, since that platform might have it.

The server reads only the files in the project's folder, which holds its `packages` folder, or for a file that isn't in a project, the files in that file's folder and your own packages folder. An `INCLUDE` of a file anywhere else, such as `INCLUDE ../shared/units.fth`, is a warning that says the file wasn't read, and the words it would define are hints rather than errors. A file that would take too long to check, such as a generated one with millions of words, is checked as far as the server got, with a note where it stopped, and the server stops checking a file as soon as you change it again.

The packages that come with Ian's Forth, such as `turtle`, are inside `ians-forth` rather than in a folder of yours, so the server reads them from there. Hovering over one of their words shows its help and the place in the package it comes from, such as `turtle/turtle.fth`, and in VS Code, going to its definition opens the package's source, which you can read but not change. Neovim and Helix only open files that are on disk, so for them a package's word has no definition to go to.

## VS Code

Install the Ian's Forth extension from the Visual Studio Marketplace, or from Open VSX for editors such as VSCodium, by searching for Ian's Forth in the Extensions view. Each release also has the extension as a `.vsix` file, which the Extensions view's menu installs with Install from VSIX. Its id is `IanWold.ians-forth`, so this installs it from the command line too:

```sh
code --install-extension IanWold.ians-forth
```

The extension opens files ending in `.fth`, `.4th` and `.forth` as Forth, and starts the server when you open one. It runs `ians-forth` from your PATH, and if it isn't there, or is older than 0.12.0, it says so and offers to open the [install page](Install.md). The `iansForth.path` setting gives it another `ians-forth` to use.

VS Code opens `.fs` files as F#, so the extension leaves them alone. To open them as Forth in one project, add this to the project's `.vscode/settings.json`:

```json
{
  "files.associations": {
    "*.fs": "forth"
  }
}
```

The extension formats a Forth file each time you save it, and sets Forth files to indent with four spaces. Format Document and Format Selection format it when you ask, and this in your settings stops it formatting on save:

```json
{
  "[forth]": {
    "editor.formatOnSave": false
  }
}
```

The extension's commands are in the Command Palette under Ian's Forth. Run File runs the file you're editing, Run Tests in File runs it with `--test`, and Build Project runs `--build` for the project the file is in, each in the terminal, where the file names and line numbers in an error are links to the place. Send Selection to Prompt, or Shift+Enter, sends the lines you've selected to a prompt in the terminal, starting one the first time, so you can try a definition as you write it.

In VS Code's Monokai theme, the colors are the prompt's, and other themes use their own colors for the same kinds of word.

## Neovim

Neovim 0.11 and later can start a language server without a plugin. Put this in your `init.lua`:

```lua
vim.filetype.add({ extension = { forth = "forth" } })

vim.lsp.config("ians_forth", {
  cmd = { "ians-forth", "--lsp" },
  filetypes = { "forth" },
  root_markers = { "project.fth", ".git" },
})

vim.lsp.enable("ians_forth")
```

Neovim already opens `.fth` and `.4th` files as Forth, and the first line adds `.forth`. It decides whether a `.fs` file is Forth or F# by what's in it.

The server starts when you open a Forth file, and its warnings appear as diagnostics. `K` shows the help for the word under the cursor, Ctrl+] goes to its definition, `grr` finds every use of it, and Ctrl+X Ctrl+O completes a word. Neovim colors words with the server's colors too, through the highlight groups such as `@lsp.type.keyword` that your color scheme sets.

`:lua vim.lsp.buf.format()` formats the file. To format it each time you save, add this to `init.lua` as well:

```lua
vim.api.nvim_create_autocmd("BufWritePre", {
  pattern = { "*.fth", "*.4th", "*.forth" },
  callback = function() vim.lsp.buf.format() end,
})
```

## Helix

Helix knows Forth files already, and this in your `languages.toml` has it use Ian's Forth's server for them:

```toml
[language-server.ians-forth]
command = "ians-forth"
args = ["--lsp"]

[[language]]
name = "forth"
language-servers = ["ians-forth"]
roots = ["project.fth"]
```

`hx --health forth` checks that Helix can find `ians-forth`. Helix colors Forth with its own grammar, and gets the rest from the server: diagnostics, help on hover with Space k, completion, going to a definition with g d, finding uses with g r, and formatting with `:format`. Adding `auto-format = true` to the `[[language]]` section formats a file each time you save it.

## Marking words outside the standard

For code you mean to run on other Forths, as [Standard Forth and Ian's Forth](Portability.md) describes, the server can also mark each word that isn't part of the 2012 standard, the same words that `ians-forth --portability` lists. It's off unless you turn it on, since most programs use Ian's Forth's words freely. Each mark is information rather than a warning, and says where the word comes from, such as Ian's Forth itself, a package, or the platform.

In VS Code, this in your settings turns it on, and turning it off again takes the marks away:

```json
{
  "iansForth.markNonStandardWords": true
}
```

In Neovim, add `init_options` to the server's configuration in `init.lua`:

```lua
vim.lsp.config("ians_forth", {
  cmd = { "ians-forth", "--lsp" },
  filetypes = { "forth" },
  root_markers = { "project.fth", ".git" },
  init_options = { iansForth = { markNonStandardWords = true } },
})
```

In Helix, add `config` to the server's section of `languages.toml`:

```toml
[language-server.ians-forth]
command = "ians-forth"
args = ["--lsp"]
config = { iansForth = { markNonStandardWords = true } }
```

## Checking programs in CI

`ians-forth --check` reports what the server would, for the files you name and the files they include, without running anything. It prints each problem with the file, line and column it's on, and exits with status 1 if one of them is an error, so it can stop a CI job, while warnings are printed but don't fail it. Save this as `station.fth`:

```forth station.fth
: CELSIUS ( f -- c )  32 - 5 9 */ ;
: AVERAGE ( t1 t2 -- t )  + 2 ;
```

```console
$ ians-forth --check station.fth; echo "Exit status $?"
station.fth:2:1: warning: AVERAGE says ( t1 t2 -- t ) but leaves 2 items. [stack-comment]
Exit status 0
```

[Checking a program without running it](Tools.md#checking-a-program-without-running-it) has an example with an error. `ians-forth --format --check` does the same for layout: it says which lines `ians-forth --format` would change, and exits with status 1 if there are any. Given a folder, it checks the Forth files in it, and given nothing, the project that the current folder is in. Here `AVERAGE`'s body is indented two spaces rather than four:

```forth average.fth
: AVERAGE ( t1 t2 -- t )
  + 2 / ;
```

```console
$ ians-forth --format --check average.fth; echo "Exit status $?"
average.fth:2:1: warning: Indented 2 spaces, not 4. [format]
Exit status 1
```

In GitHub Actions, a job can install Ian's Forth with the install script and then check a program and its layout, along with running its tests:

```yaml
- name: Install Ian's Forth
  run: |
    curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
    echo "$HOME/.local/bin" >> "$GITHUB_PATH"
- name: Check
  run: ians-forth --check station.fth
- name: Check the layout
  run: ians-forth --format --check station.fth
- name: Test
  run: ians-forth --test station-tests.fth
```

A coding agent that works in a shell rather than an editor can run `--check` in the same way, to find its mistakes before it runs anything.

# Ian's Forth for VS Code

This extension brings [Ian's Forth](https://ian.wold.guru/Forth/) to VS Code. As you type, it marks words it doesn't know, control structures that don't match, and stack comments that disagree with their code. It colors words as the prompt does, shows a word's help or stack comment when you hover over it, completes the words in scope with their stack effects, goes to a definition, finds every use of a word, lists a file's definitions in the outline, and lays a file out by Ian's Forth's conventions each time you save it. It also runs a file, runs its tests, builds the project, and sends code to a prompt.

Everything but the commands comes from `ians-forth --lsp`, the language server built into Ian's Forth, so a new word shows up in the editor as soon as Ian's Forth has it. The server reads your files without running any of them, following `INCLUDE`, `REQUIRE` and the project's packages within the project's folder, so opening a folder never runs its code.

## Requirements

The extension needs Ian's Forth 0.12.0 or later, the first release with the language server. The [install page](https://ian.wold.guru/Forth/install.html) shows how to install it. The extension runs `ians-forth --version` when it starts, and if `ians-forth` isn't on your PATH or is too old, it says so and offers to open the install page or the setting for where it is.

## Files

The extension opens files ending in `.fth`, `.4th` and `.forth` as Forth, and any file whose first line runs `ians-forth`, such as `#!/usr/bin/env ians-forth`.

Other Forth extensions open the same files as the same language, so disable them while you use this one, or the two will disagree about colors and comments.

Forth files often end in `.fs` too, but VS Code opens those as F#. To open them as Forth in one project, add this to the project's `.vscode/settings.json`:

```json
{
  "files.associations": {
    "*.fs": "forth"
  }
}
```

## Commands

These are in the Command Palette under Ian's Forth, and the first two are in the run menu at the top right of a Forth file:

- **Run File** runs the file with `ians-forth`, in the terminal, from the workspace folder.
- **Run Tests in File** runs it with `ians-forth --test`, which counts the tests that passed and shows the ones that failed.
- **Build Project** runs `ians-forth --build` in the file's folder, which makes the program that the nearest `project.fth` names.
- **Send Selection to Prompt** sends the selected lines, or the line the cursor is on, to an `ians-forth` prompt in the terminal, starting one if there isn't one. Shift+Enter does the same.
- **Restart Language Server** starts the server again, such as after updating Ian's Forth.

Run File, Run Tests in File and Build Project run as tasks, so they save your files first unless `task.saveBeforeRun` says otherwise, and the file names and line numbers in an error are links to the place. VS Code runs tasks only in a folder, so open the folder a file is in to run it.

## Settings

`iansForth.path` is the `ians-forth` command to use, or the full path to it. It's `ians-forth` unless you change it, which finds it on your PATH. A workspace's own settings can only change it once you trust the workspace, since it's a program the extension runs.

For Forth files, the extension sets `editor.tabSize` to 4, `editor.insertSpaces` to true and `editor.formatOnSave` to true, so saving a file indents it four spaces for each structure and evens out the spaces between words, as `ians-forth --format` does, without changing a word or where a line ends. Set `editor.formatOnSave` to false under `[forth]` in your settings to format only when you ask, with Format Document or Format Selection.

`iansForth.markNonStandardWords` marks each word that isn't part of the Forth 2012 standard, such as Ian's Forth's own words, a package's words and words tied to a platform, as `ians-forth --portability` lists them, for code meant to run on other Forths. It's false unless you change it.

`iansForth.trace.server` shows the messages between VS Code and the server in the Ian's Forth output, which helps when reporting a problem with the server.

## Colors

The server colors words as the prompt does: immediate words such as `IF` and `;` as keywords, words that read the name after them, such as `:` and `VARIABLE`, as functions, the names they read as types, and numbers, strings and comments as themselves. In VS Code's Monokai theme these are the prompt's colors, and other themes use their own colors for the same kinds of word. A grammar colors a file until the server has started, and when Ian's Forth isn't installed.

## More

The [guide to editing Ian's Forth](https://ian.wold.guru/Forth/editing.html) also sets up Neovim and Helix, which need no extension, and checks programs in CI with `ians-forth --check`. Report a problem with the extension or the server on [GitHub](https://github.com/IanWold/Forth/issues).

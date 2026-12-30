This page takes you from installing Ian's Forth to running a program of your own, and then helps you choose where to go next. You'll type the commands on it into a terminal: the Terminal app on macOS, PowerShell on Windows, or whichever terminal your Linux desktop has.

## Installing

On Linux or macOS, this downloads the latest release and installs it:

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
```

On Windows, in PowerShell:

```powershell
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

Ian's Forth is a single program, `ians-forth`, with nothing else to install alongside it. The script puts it in `~/.local/bin`, or in `%LOCALAPPDATA%\Programs\ians-forth` on Windows, and adds that folder to your PATH, which is the list of folders your terminal looks in for programs. A terminal reads the PATH when it opens, so open a new one, and check that it's installed:

```
$ ians-forth --version
Ian's Forth 0.12.0
```

If the terminal says it can't find `ians-forth`, the fix is in [When it doesn't work](#when-it-doesnt-work), near the end of this page. [Other ways to install](#other-ways-to-install), at the end, has the rest of the details: upgrading, a particular version, another folder, checking a download, uninstalling, and building from source.

## A first session

Run `ians-forth` on its own to start the prompt. Ian's Forth clears the terminal and waits for you to type a line after the `||>`. Type a sum and press Enter:

```prompt
||> 2 3 + .
    5
<0>
```

Forth reads a line from left to right, and keeps the numbers it's working with on a stack. The 2 and the 3 go on the stack, `+` takes them off and puts back their sum, and `.` takes the sum off and prints it. What a line prints is lined up under what you typed, and the line after that shows what's left on the stack, which is nothing here, so it's `<0>`.

`+` and `.` are words, which are what Forth calls its commands, and a program is made of them. You add a word of your own with a colon, its name, the words it runs, and a semicolon. This one turns a temperature in Celsius into Fahrenheit:

```prompt
||> : FAHRENHEIT ( celsius -- fahrenheit )  9 * 5 / 32 + ;
<0>
||> 100 FAHRENHEIT .
    212
<0>
||> -40 FAHRENHEIT .
    -40
<0>
```

The part in parentheses is a comment that says what the word takes from the stack and what it leaves there. Once it's defined, `FAHRENHEIT` works like any other word, and -40 turns out to be the one temperature that's the same on both scales.

`HELP` explains a word, whether it came with Ian's Forth or you wrote it. For one of yours, it shows how you defined it, and checks the comment against the code:

```prompt
||> HELP FAHRENHEIT
    : FAHRENHEIT ( celsius -- fahrenheit )  9 * 5 / 32 + ;
    Its stack comment agrees with its code.
<0>
```

`HELP DUP` or `HELP +` shows what the help of a built-in word looks like, with examples that you can paste back into the prompt. When you're done, `BYE` leaves, and so does Ctrl+D:

```prompt
||> BYE
```

## A program in a file

The words you define at the prompt are gone once you leave, so a program that you want to keep goes in a file. Save this as `fahrenheit.fth`, in the folder that your terminal is in, which is your home folder when it opens:

```forth fahrenheit.fth
\ Prints where water freezes and boils, in Fahrenheit.

: FAHRENHEIT ( celsius -- fahrenheit )  9 * 5 / 32 + ;

." Water freezes at " 0 FAHRENHEIT . ." degrees Fahrenheit" CR
." and boils at " 100 FAHRENHEIT . ." degrees." CR
```

`."` prints the text up to the next quote, and `CR` starts a new line. Give the file to `ians-forth` to run it:

```console
$ ians-forth fahrenheit.fth
Water freezes at 32 degrees Fahrenheit
and boils at 212 degrees.
```

Ian's Forth runs the file as if you'd typed it at the prompt, and leaves when it gets to the end. Any text editor will do for writing one, and [Editing Ian's Forth](Editing.md) sets up VS Code, Neovim or Helix to color it and explain the word under the cursor.

## A program as a command

On Linux and macOS, a file can run like any other command. Add a line to the top of `fahrenheit.fth`, so that it reads:

```forth fahrenheit.fth
#!/usr/bin/env ians-forth
\ Prints where water freezes and boils, in Fahrenheit.

: FAHRENHEIT ( celsius -- fahrenheit )  9 * 5 / 32 + ;

." Water freezes at " 0 FAHRENHEIT . ." degrees Fahrenheit" CR
." and boils at " 100 FAHRENHEIT . ." degrees." CR
```

The new line tells the system to run the file with `ians-forth`, and Ian's Forth skips it. Then make the file executable, and run it by its name:

```console
$ chmod +x fahrenheit.fth
$ ./fahrenheit.fth
Water freezes at 32 degrees Fahrenheit
and boils at 212 degrees.
```

Move the file into a folder on your PATH, such as `~/.local/bin`, and you can run it from any folder as `fahrenheit.fth`. Windows doesn't read the first line, so there you run the file with `ians-forth fahrenheit.fth` as before.

## Where to go next

If you haven't programmed before, [Learning Forth](Tutorial.md) is the next step. It's written for someone who has, so it moves quickly, but every example in it runs at the prompt, and the prompt shows you the stack after every line, so you can check each step as you go.

If you program in another language but haven't used Forth, [Learning Forth](Tutorial.md) is next, in nine parts that go from how Forth works to a whole program.

If you know Forth already, Ian's Forth implements the Forth 2012 standard, with 64-bit cells and case-insensitive names, and adds words of its own for scripts, data, the network and tasks. [Standard Conformance](Conformance.md) has the choices the standard leaves to each system, and [Ian's Forth for Forth Programmers](Extensions.md) goes through what's different, what's worth using, and bringing a program over from another Forth.

If you have something in mind to build, there's a guide for each kind of task, such as a script, reading data or talking to the network, and tutorials that build whole programs, from a game of Snake to a web app, all on the [Learn](Learn.md) page.

If you know what you're looking for, `ians-forth --search 'square root'` finds a word by what it does, and `HELP` at the prompt explains every word, as the [word reference](https://ian.wold.guru/Forth/reference.html) does.

And if you're still deciding whether Ian's Forth suits your work, [Design Principles](Design.md) says what it's for and what it isn't.

## When it doesn't work

### The terminal can't find ians-forth

If running `ians-forth` gives `command not found` on Linux or macOS, or PowerShell says `The term 'ians-forth' is not recognized`, the terminal hasn't picked up the new PATH. Close it and open a new one. On Windows, a terminal inside another program, such as VS Code, gets its PATH from that program, so close the program and open it again.

On Linux and macOS, the install script adds the folder to your PATH in your shell's startup file, `.bashrc` or `.bash_profile` for bash and `.zshrc` for zsh, and says which file it changed. With any other shell, such as fish, it says to add `~/.local/bin` to your PATH yourself instead, which each shell does in its own way. Until then, you can run Ian's Forth by its whole path, as in `~/.local/bin/ians-forth --version`.

### The install stops on an older Linux

Ian's Forth runs on Linux with glibc 2.34 or later, which Ubuntu 22.04, Debian 12, Fedora 35 and Red Hat Enterprise Linux 9 have, along with every version since. `ldd --version` shows which one a system has. On an older system, the install script tries the program before it installs it, and stops with an error, followed by the system's own reason, which mentions `GLIBC_2.34`:

```
error: the linux-x64 build of Ian's Forth does not run on this system: ...: version `GLIBC_2.34' not found ...
```

Linux systems that use musl instead of glibc, such as Alpine, stop at the same check. There's no build of Ian's Forth for either, so it needs a newer system, or a container running one.

[What a release needs](Platforms.md#what-a-release-needs) lists what Ian's Forth uses from each system, such as libcurl for HTTP and SQLite for databases, which Debian's and Ubuntu's container images have to install.

## Other ways to install

### Upgrade

Run the command in [Installing](#installing) again.

### Install a specific version

Set `IANS_FORTH_VERSION` to the release's tag, and use the install script from that release. On Linux or macOS:

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/download/0.11.0/install.sh | IANS_FORTH_VERSION=0.11.0 sh
```

On Windows:

```powershell
$env:IANS_FORTH_VERSION = '0.11.0'
irm https://github.com/IanWold/Forth/releases/download/0.11.0/install.ps1 | iex
```

### Install to another folder

Set `IANS_FORTH_INSTALL_DIR` the same way. On Linux or macOS:

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | IANS_FORTH_INSTALL_DIR=~/tools sh
```

On Windows:

```powershell
$env:IANS_FORTH_INSTALL_DIR = 'C:\Tools\ians-forth'
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

### Check a download

The install scripts check what they download against the release's SHA256SUMS file, which lists the SHA-256 checksum of every other file in the release, and they stop without installing anything if it doesn't match. Releases up to 0.11.0 have no SHA256SUMS, so the install scripts of later releases can't install them, but each one's own install script can.

To check a file you downloaded yourself, download SHA256SUMS from the same release into the same folder, and run:

```sh
sha256sum -c --ignore-missing SHA256SUMS
```

It prints `OK` beside each file that matches. On macOS, run `shasum -a 256 -c --ignore-missing SHA256SUMS` instead. On Windows, compare the hash that `Get-FileHash ians-forth-win-x64.zip` prints with that file's line in SHA256SUMS.

A checksum shows that a download is whole, but not who built it. GitHub attests that each release's files, and the binaries inside its archives, were built by this repository's publish workflow, and with the [GitHub CLI](https://cli.github.com) you can check a download, or the program you installed, and see the commit and the workflow that built it:

```sh
gh attestation verify ians-forth-linux-x64.tar.gz --repo IanWold/Forth
gh attestation verify ~/.local/bin/ians-forth --repo IanWold/Forth
```

Releases up to 0.11.0 aren't attested.

### Uninstall

Delete the program. On Linux or macOS:

```sh
rm ~/.local/bin/ians-forth
```

On Windows:

```powershell
Remove-Item -Recurse "$env:LOCALAPPDATA\Programs\ians-forth"
```

### Build from source

You'll need the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```sh
git clone https://github.com/IanWold/Forth.git
cd Forth
dotnet run --project Forth
```

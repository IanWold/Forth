This page has the details of installing Ian's Forth on each system. [Get Started](GetStarted.md) installs it, checks that it worked, and runs a first program.

## Linux and macOS

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
```

This installs `ians-forth` to `~/.local/bin` and adds that folder to your PATH if it isn't there already. Linux systems that use musl, such as Alpine, aren't supported.

## Windows

In PowerShell:

```powershell
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

This installs `ians-forth` to `%LOCALAPPDATA%\Programs\ians-forth` and adds that folder to your PATH.

## Upgrade

Run the same command again.

## Install a specific version

Set `IANS_FORTH_VERSION` to the release's tag, and use the install script from that release. On Linux or macOS:

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/download/0.11.0/install.sh | IANS_FORTH_VERSION=0.11.0 sh
```

On Windows:

```powershell
$env:IANS_FORTH_VERSION = '0.11.0'
irm https://github.com/IanWold/Forth/releases/download/0.11.0/install.ps1 | iex
```

## Install to another folder

Set `IANS_FORTH_INSTALL_DIR` the same way. On Linux or macOS:

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | IANS_FORTH_INSTALL_DIR=~/tools sh
```

On Windows:

```powershell
$env:IANS_FORTH_INSTALL_DIR = 'C:\Tools\ians-forth'
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

## Check a download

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

## Uninstall

Delete the program. On Linux or macOS:

```sh
rm ~/.local/bin/ians-forth
```

On Windows:

```powershell
Remove-Item -Recurse "$env:LOCALAPPDATA\Programs\ians-forth"
```

## What a release depends on

A release is one binary for each platform, with the .NET runtime compiled into it, so .NET doesn't have to be installed. It uses no NuGet packages, only .NET's own libraries. On Linux, it needs glibc 2.34 or later, and [Get Started](GetStarted.md#the-install-stops-on-an-older-linux) says what happens on an older one. The `serial` package, which comes with it, calls the C library on Linux and macOS, and kernel32 and advapi32 on Windows, which every system has. The `net` package, for HTTP, calls libcurl on Linux and macOS and WinHTTP on Windows. macOS and Windows have theirs, and so do Fedora, openSUSE and Arch, but Debian's and Ubuntu's container images need `apt-get install libcurl4`, as the [Networking guide](Networking.md#linux-without-libcurl) says. The `sqlite` package, for databases, calls the SQLite that the system has, which only programs that `REQUIRE sqlite` need: libsqlite3 on Linux, the one that comes with macOS, and winsqlite3 on Windows. Fedora, openSUSE, Arch and Red Hat's images have it, but Debian's and Ubuntu's container images need `apt-get install libsqlite3-0`, as the [Databases guide](Databases.md#linux-without-sqlite) says.

## Build from source

You'll need the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```sh
git clone https://github.com/IanWold/Forth.git
cd Forth
dotnet run --project Forth
```

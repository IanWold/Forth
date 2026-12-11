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

Set `IANS_FORTH_VERSION` to the release's tag. On Linux or macOS:

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | IANS_FORTH_VERSION=v1.0.0 sh
```

On Windows:

```powershell
$env:IANS_FORTH_VERSION = 'v1.0.0'
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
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

## Uninstall

Delete the program. On Linux or macOS:

```sh
rm ~/.local/bin/ians-forth
```

On Windows:

```powershell
Remove-Item -Recurse "$env:LOCALAPPDATA\Programs\ians-forth"
```

## Build from source

You'll need the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```sh
git clone https://github.com/IanWold/Forth.git
cd Forth
dotnet run --project Forth
```

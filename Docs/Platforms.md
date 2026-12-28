Ian's Forth runs on Linux, macOS and Windows, and a program that works on one works the same on the others, except where the systems themselves differ. This page lists those differences: what a release needs from each system, and how paths, files, signals, other programs, networking, serial ports and C libraries behave there. [Portability](Portability.md) is about the differences between Ian's Forth and other Forths instead.

## Releases

Each release has a binary for 64-bit Linux on x64 and ARM64, for macOS on Intel and Apple silicon, and for Windows on x64, ARM64 and 32-bit x86. Their names are `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64`, `win-x64`, `win-arm64` and `win-x86`, and `S" PLATFORM" ENVIRONMENT?` leaves the name of the one that's running, which is also the name of the folder in a package's `lib` folder that holds its C libraries for that platform:

```forth
S" PLATFORM" ENVIRONMENT? . 2DROP  \ -1
```

Forth's cells are 64 bits on every platform, 32-bit Windows included, so a program's arithmetic is the same everywhere. Only native pointers, which C functions take, are 4 bytes there, as [C libraries](#c-libraries) says.

## What a release needs

A release is one binary for each platform, with the .NET runtime compiled into it, so .NET doesn't have to be installed, and it uses no NuGet packages, only .NET's own libraries. On Linux, it needs glibc 2.34 or later, which Ubuntu 22.04, Debian 12, Fedora 35 and Red Hat Enterprise Linux 9 have, along with every version since, and [Get Started](GetStarted.md#the-install-stops-on-an-older-linux) says what happens on an older one. Linux systems that use musl instead of glibc, such as Alpine, aren't supported.

The `serial` package, which comes with Ian's Forth, calls the C library on Linux and macOS, and kernel32 and advapi32 on Windows, which every system has. The `net` package, for HTTP, calls libcurl on Linux and macOS and WinHTTP on Windows. macOS and Windows have theirs, and so do Fedora, openSUSE and Arch, but Debian's and Ubuntu's container images don't. The `sqlite` package, for databases, calls the SQLite that the system has, which only programs that `REQUIRE sqlite` need: libsqlite3.so.0 on Linux, the one that comes with macOS, and winsqlite3.dll on Windows, which comes with Windows 10 and later. Fedora, openSUSE, Arch and Red Hat's images have it, but Debian's and Ubuntu's container images don't.

### Linux without libcurl

On Linux, the `net` package needs libcurl, which Fedora, openSUSE and Arch have from the start. Debian's and Ubuntu's container images don't, and there `REQUIRE net` fails with a message that names the command for each distribution, such as `apt-get install libcurl4` on Debian and Ubuntu, or `apk add libcurl-openssl4` on Wolfi. The web server, sockets and servers are built in, so they work either way.

Images with no package manager, such as Google's distroless images and Ubuntu's chiseled .NET images, can't install it, so copy it in from a build stage of the same distribution instead, such as debian:12 for distroless's debian12 images or ubuntu:24.04 for the chiseled noble ones. Copy libcurl.so.4 and the libraries that `ldd` lists for it into the final image's /usr/lib, leaving out the C library's, which the image already has.

### Linux without SQLite

On Linux, the `sqlite` package needs libsqlite3, which Fedora, openSUSE, Arch, Amazon Linux 2023 and Red Hat's UBI images have from the start. Debian 12's and Ubuntu's container images don't, and there `REQUIRE sqlite` fails with exception -295 and a message that names the command for each distribution, such as `apt-get install libsqlite3-0` on Debian and Ubuntu, or `apk add sqlite-libs` on Wolfi. macOS comes with SQLite, and Windows 10 and later come with winsqlite3.dll, which the driver uses there.

Images with no package manager, such as Google's distroless images and Ubuntu's chiseled .NET images, can't install it, so copy it in from a build stage of the same distribution instead, such as debian:12 for distroless's debian12 images or ubuntu:24.04 for the chiseled noble ones. Copy libsqlite3.so.0 and the libraries that `ldd` lists for it into the final image's /usr/lib, leaving out the C library's, which the image already has.

The driver uses whichever SQLite the system has, and older ones lack some of the newer SQL: Red Hat Enterprise Linux 9's SQLite, 3.34, has no `->>` operator, `STRICT` tables, `RETURNING` or math functions, and Ubuntu 22.04's, 3.37, has no `->>`. A program that has to run there keeps to the rest.

## Paths

`/` separates folders on every system, Windows included, so a program that writes its paths with `/` works everywhere, and `GLOB`'s patterns always use it. On Windows, `\` separates folders too, for `BASENAME`, `DIRNAME`, `PATH-CLEAN` and the words that open files, and `FULL-PATH` gives a path that starts with the drive, such as `C:\`, with `\` between folders, as the system does. `PATH-CLEAN` and `RELATIVE-PATH` leave `/` between folders everywhere. There's no path between two drives, so `RELATIVE-PATH` throws -24 for one.

Linux's file systems count capital and small letters as different in names, and macOS's and Windows' usually don't, so `RELATIVE-PATH`, `--build`'s check that it isn't writing over the program, and `--test FILE:LINE` ignore case there. A program that has to run everywhere spells each name the same way every time. On Windows, `REAL-PATH` follows junctions as well as symbolic links.

The folders for your own files come from the environment, so they differ by system:

- `HOME-DIR` is `HOME`, such as `/home/ada` on Linux or `/Users/ada` on macOS, and `USERPROFILE` on Windows, such as `C:\Users\ada`.
- `CONFIG-DIR` is `~/.config` on Linux, or `XDG_CONFIG_HOME` when that's set, `~/Library/Application Support` on macOS, and `AppData\Roaming` on Windows.
- `CACHE-DIR` is `~/.cache` on Linux, or `XDG_CACHE_HOME` when that's set, `~/Library/Caches` on macOS, and `AppData\Local` on Windows.
- Your packages folder is `~/.local/share/ians-forth` on Linux, or in `XDG_DATA_HOME` when that's set, `~/Library/Application Support/ians-forth` on macOS, and `%LOCALAPPDATA%\ians-forth` on Windows, as [Where REQUIRE looks](Projects.md#where-require-looks) says.

## Files

Files on Linux and macOS have permissions, and on Windows only a read-only setting. `FILE-MODE` leaves 444 in octal for a read-only file on Windows and 666 for any other, and `SET-FILE-MODE` makes a file read-only there when the mode doesn't let its owner write, and lets anyone write to it otherwise. `REPLACE-FILE-EXECUTE` gives the new file the old one's permissions on Linux and macOS. `TEMP-FILE` and `TEMP-DIR` make a file and a folder that only you can read on Linux and macOS.

`REPLACE-FILE` renames one file over another, and `REPLACE-FILE-EXECUTE` writes a new file beside the old one and renames it over the old one at the end. On Linux and macOS the rename is a single call to rename(2), which the file system carries out in one step, so another program that opens the name finds the old file or the new one, whole, and never neither. Windows' MoveFileEx doesn't promise that, and fails while another program has either file open. Neither copies, so on every system the two names have to be on the same file system, and otherwise the ior is -307.

`SYNC-FILE` asks the system to write a file's changes to the disk: fsync on Linux, F_FULLFSYNC on macOS, which also asks the drive to save what it holds in its own memory, and FlushFileBuffers on Windows.

## Line endings

Ian's Forth reads and writes text as UTF-8 on every system. `WRITE-LINE` ends each line with a line feed alone, on Windows too, which every editor there reads. `CR` and Ian's Forth's own messages end lines on standard output as the system does, so on Windows they write a carriage return and a line feed, and a script there that compares what a program prints strips the carriage returns first, as `tr -d '\r'` does. `READ-LINE` takes a line feed, a carriage return and a line feed, or a carriage return alone as the end of a line, so files written on Windows read the same everywhere, and so do Forth files: a program checked out on Windows with git's line endings loads as it does on Linux.

`--get` writes a `.gitattributes` file in a project's `packages` folder that tells git to leave the line endings of the files there alone, so their hashes match `project.lock` on Windows too.

## The terminal

The prompt's line editor and colors use the terminal escape sequences that the terminals on Linux and macOS understand, and so do Windows Terminal and the console of Windows 10 and later, which Ian's Forth asks to read them. When it can't, as in an older console, or when the input or output isn't a terminal, the prompt reads plain lines, without the line editor. [Terminal](Terminal.md) shows the words, and [Environment variables](CommandLine.md#environment-variables) lists the ones that turn colors off and choose an editor for `EDIT`, which is vi when none is named, or Notepad on Windows.

## Signals

On Linux and macOS, SIGINT, which Ctrl+C sends, SIGTERM and SIGHUP throw exception -28 in a program's main task, which stops in order, so its scopes and its tasks' cleanup run first, and then ends as killed by the signal, as other programs do. A shell then shows exit status 130, 143 or 129, which is 128 plus the signal's number. A signal that was ignored when Ian's Forth started, as `nohup` ignores SIGHUP, stays ignored. A program whose standard output is a pipe that the other end has closed ends as killed by SIGPIPE, with exit status 141.

Windows has no signals, so Ctrl+C and Ctrl+Break come as signal 2, and closing the console window as 15, through `SIGNALS` as well. Windows ends a program within about 5 seconds of its console window closing, so its cleanup has to be quick. With no signal to end with, a program that a signal stopped leaves with exit status 130 or 143 instead, and one whose standard output was closed with 141, so a script sees the same numbers on every system. [Tasks and Channels](Tasks.md#ctrlc-and-other-signals-stop-a-program-cleanly) shows how a program takes the signals itself.

On Linux and macOS, a signal can make a C function that waits return early, as usleep does with EINTR, and for a function marked `BLOCKING`, Ctrl+C, SIGTERM or SIGHUP then throws -28 as it returns.

On Linux and macOS, an exit status is from 0 to 255, so `(BYE)` keeps only the lowest 8 bits of its number, and a program that means to run everywhere keeps to those.

## Running programs

`SYSTEM`, `SH-GET` and `OPEN-PIPE` run their commands in `sh` on Linux and macOS, and in `cmd` on Windows, or whatever `ComSpec` names there. The two read quotes and variables differently, so `SH-QUOTE` quotes text for whichever one runs: single quotes on Linux and macOS, which `sh` doesn't look inside, and double quotes on Windows, where it throws -24 for text with `%`, `!`, `"` or a line break, which `cmd` still reads inside quotes. A variable that `SETENV` sets is `$NAME` in an `sh` command and `%NAME%` in a `cmd` one, and on Windows the names of environment variables ignore case, as the system's do.

`RUN`, `OPEN-PROGRAM` and the other words that start a program by its name, without a shell, look for a name without a folder in the folders that `PATH` lists. On Linux and macOS, the file has to be one that's allowed to run. On Windows, a name without an extension is tried with each of the extensions in `PATHEXT`, or `.COM`, `.EXE`, `.BAT` and `.CMD` when it isn't set, and a name with `\` or `:` in it is a path, as one with `/` is everywhere.

A program that a signal ended leaves 128 plus the signal's number in `$?` on Linux and macOS, as a shell does. `STOP-PROGRAM` sends SIGTERM there, and on Windows, which has no signals, it ends the program at once, and `CLOSE-PIPE` leaves 143 for it there too. When Ian's Forth ends a program itself, because Ctrl+C, `TIMEOUT-EXECUTE` or `KILL` stopped the word that waited for it, `$?` is 137 on every system.

## Time zones

`UTC-OFFSET` gives the offset of the system's time zone, which on Linux and macOS comes from the `TZ` environment variable when it's set, and from the system's settings otherwise. `ZONE-OFFSET` takes the names in the IANA database that Linux and macOS use, such as `Europe/Paris`, `Asia/Tokyo` and `UTC`, and on Windows only Windows' own names, such as `Romance Standard Time` for Paris.

## Networking

The web server, sockets and datagrams are built in, and work the same on every system. The `net` package's HTTP words go through libcurl on Linux and macOS and WinHTTP on Windows, so HTTPS uses the system's TLS and the certificates it trusts. On Windows, WinHTTP waits in calls that can't be stopped partway, so Ctrl+C, `TIMEOUT-EXECUTE` and `KILL` stop a request once the call it's in returns, and `HTTP-TIMEOUT` limits how long that can be.

`OPEN-TLS-SOCKET` goes through libcurl on Linux and macOS, which trusts the certificates in the file that the `SSL_CERT_FILE` environment variable names, when there is one, and through Schannel on Windows 10 from version 1809 on.

## Serial ports

The `serial` package names ports as the system does: `/dev/ttyUSB0` or `/dev/ttyACM0` on Linux, `/dev/cu.usbmodem101` on macOS, and `COM3` on Windows, and `EACH-SERIAL-PORT` lists the ones that the computer has. On Linux, you usually need to be in the `dialout` group to open them. [Serial Ports and Devices](SerialPorts.md) shows them at work.

## C libraries

A bare library name, such as `sqlite3` in `ADD-LIB`, means `libsqlite3.so` on Linux, `libsqlite3.dylib` on macOS and `sqlite3.dll` on Windows, and a name with a dot or a slash is used as it is. Ian's Forth looks for a library in the folder for the running platform in `lib` beside the file that's loading, such as `lib/linux-x64`, then wherever the system looks for libraries, and on macOS in Homebrew's `/opt/homebrew/lib` too, where the system doesn't look. [Libraries](CallingC.md#libraries) shows how a binding names each platform's.

A few of C's types differ between systems. C's `long` is 32 bits on Windows and 64 bits elsewhere, which `long` and `ulong` in `C-FUNCTION` follow, and `wchar_t`, which `ws` passes, is UTF-16 on Windows. Native pointers are 8 bytes, or 4 on 32-bit Windows, which `NATIVE-CELLS` and `NATIVE@` follow, and Windows' own functions on 32-bit Windows use stdcall, which `STDCALL` marks and which changes nothing elsewhere. `ERRNO` reads errno on Linux and macOS and GetLastError on Windows. `C-CALLBACK`'s pool has 16 callbacks for each kind of result, or 4 for some kinds on Windows.

## Built programs

A program that `--build` makes is a copy of the `ians-forth` that built it, so it runs on the platform that built it, and is built on each platform that it's for. On Windows, its name needs `.exe` on the end, which `--build` adds to `OUTPUT`'s name and which `-o` needs to be given, and `0 ARG` is its name without it. On macOS, `--build` signs it with `codesign`, which macOS requires before it runs a program. It carries the C libraries for the platform it's built on from the `lib` folders, and writes one to Ian's Forth's folder in `CACHE-DIR` the first time it loads it, since the system can only load a library from a file. [What a built program carries](Projects.md#what-a-built-program-carries) lists the rest.

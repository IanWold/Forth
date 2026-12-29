Sooner or later a program needs a file's name without its folder, somewhere to put its output, or every `.txt` file under a folder. A path is text to the file words, which tidy it before the system sees it, so the words that take paths apart and put them together work on the text alone, and the files don't have to exist. The words for folders make them, walk them, and find the files in them that match a pattern. Links are where the two can disagree, as [Folders](#folders) explains.

## Paths

`BASENAME` leaves the last part of a path, and `DIRNAME` everything before it, so that the two together are the whole path. `EXTENSION` leaves the end of a name from its last dot, and `PATH-JOIN` puts two paths together with a `/` between them:

```forth
S" notes/2026/first.txt" BASENAME TYPE  \ first.txt
S" notes/2026/first.txt" DIRNAME TYPE  \ notes/2026/
S" notes/2026/first.txt" EXTENSION TYPE  \ .txt
S" notes" S" 2026/first.txt" PATH-JOIN TYPE  \ notes/2026/first.txt
```

They work on the text alone, so the files don't have to exist. A name that starts with a dot, such as `.bashrc`, has no extension, and `PATH-JOIN` leaves the second path as it is if it starts from the root.

`PATH-CLEAN` tidies a path, taking out each `.` and doubled `/`, and each `..` along with the name before it. `RELATIVE-PATH` leaves the way from a folder to a path, such as the link from a page to its style sheet, and `FULL-PATH` makes a path start from the top of the disk, from the current folder:

```forth
S" notes/./2026//../first.txt" PATH-CLEAN TYPE  \ notes/first.txt
S" site/style.css" S" site/posts" RELATIVE-PATH TYPE  \ ../style.css
S" notes" FULL-PATH BASENAME TYPE  \ notes
```

They work on the text alone too, so a `..` after a link can lead somewhere else, as [Folders](#folders) shows.

## Folders

`MAKE-DIR` makes a folder, along with any folders it's in that don't exist yet. `FILE-EXISTS?` and `DIR-EXISTS?` check whether a file or folder is there:

```forth
S" notes/2026" MAKE-DIR THROW
S" Hello" S" notes/2026/first.txt" SPIT-FILE
S" Again" S" notes/2026/second.txt" SPIT-FILE
S" notes/2026/first.txt" FILE-EXISTS? .  \ -1
```

`GLOB` runs a word on every path that matches a pattern, in order. In the pattern, `*` matches any number of characters in a name, `?` matches any one, and `**` matches any number of folders:

```forth
: .NAME ( addr u -- )  TYPE SPACE ;
S" notes/**/*.txt" ' .NAME GLOB  \ notes/2026/first.txt notes/2026/second.txt
```

`EACH-PATH` walks a folder instead, running a word on every file, folder and link inside it, each folder before what's in it. The word gets the path, what kind of path it is, and an ior for anything that went wrong with it, and leaves 0 to go on, so this one prints every path under `notes`:

```forth
: .PATH ( addr u kind ior -- n )  2DROP TYPE SPACE 0 ;
S" notes" ' .PATH EACH-PATH THROW  \ notes/2026 notes/2026/first.txt notes/2026/second.txt
```

Where `GLOB` treats a folder it can't read as empty and says nothing, `EACH-PATH` gives the word that folder with ior -306, and your word decides whether to carry on. It leaves `SKIP-DIR` to skip what's in a folder, such as a `.git` folder, `SKIP-ALL` to stop early, and any other number to stop with that number as `EACH-PATH`'s ior, so the `THROW` above reports the word's own failure as well as one reading `notes` itself.

A folder that isn't there at all is the one failure that doesn't reach the word. `EACH-PATH` leaves -263 without running it, as `OPEN-DIR` does for a missing folder. `GLOB` matches nothing instead. `THROW` says which folder wasn't there:

```forth
S" notes/2025" ' .PATH EACH-PATH .  \ -263
S" notes/2025" ' .PATH EACH-PATH THROW  \ Folder not found: notes/2025
```

The kind is `PATH-FILE`, `PATH-DIR` or `PATH-LINK`, so when you want only files, compare it with `PATH-FILE`. `EACH-PATH` doesn't follow links, so a link comes to the word as `PATH-LINK`, whether it leads to a file, a folder or nowhere. Links are also where the file words and other programs can disagree about a path. The file words read a path as `PATH-CLEAN` leaves it, from the text alone, while a program that `RUN` starts gets the path as it is, and the system follows a link before the `..` after it. `REAL-PATH` asks the system, so a path that goes both to the file words and to a program names the same place for both once it has been through `REAL-PATH`:

```forth
S" ln" S" -s" S" notes/2026" S" this-year" 4 RUN DROP FREE THROW
S" this-year/.." PATH-CLEAN TYPE  \ .
S" this-year/.." REAL-PATH THROW BASENAME TYPE  \ notes
```

`SET-DIR` changes the current folder, which is where file names that don't start from the root are looked for, and where the programs that the script runs start, and `GET-DIR` leaves it. Like the environment, it's the whole program's, so it changes for every task at once:

```forth
S" notes" SET-DIR THROW
S" 2026/f*" ' .NAME GLOB  \ 2026/first.txt
S" .." SET-DIR THROW
```

If the current folder is deleted, by your program or by anything else, names that don't start from the root lead nowhere until `SET-DIR` is given a full path, so the file words give them the ior they give a missing file. Everything else carries on as before, and an error still shows where it happened.

`OPEN-DIR`, `READ-DIR`, and `CLOSE-DIR` list a folder one name at a time, and `OPEN-DIR-EXECUTE` closes the folder when its word ends:

```forth
S" notes/2026" OPEN-DIR THROW VALUE THIS-YEAR
PAD 256 THIS-YEAR READ-DIR THROW DROP  PAD SWAP TYPE  \ first.txt
THIS-YEAR CLOSE-DIR THROW
```

`DELETE-DIR` deletes an empty folder, and leaves -267 for one with anything in it, which `DELETE-TREE`, from [Files](Files.md#temporary-files-and-folders), deletes along with everything in it. `FILENAME-MATCH?` checks a name against a pattern, as `GLOB` does for each name it finds.

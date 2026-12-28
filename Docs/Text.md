Ian's Forth keeps each character of a string in a cell of its own, as a whole Unicode character, so a string's length counts characters, and slicing one never cuts a character in half, as it can in a language that counts bytes. Capitals and comparisons follow Unicode's rules too, so the words here work on any language's text, not just English.

Many of the strings that words leave you, such as `FORMAT`'s, are short-lived, which saves you giving each one back, but means copying one that you want to keep, as the end of [Strings](#strings) shows. This guide assumes you've read [Learning Forth](Tutorial.md), and one of its examples uses `-n`, from [Code on the command line](Scripting.md#code-on-the-command-line), to work through what's piped into it.

## Strings

A string in Forth is two numbers on the stack: the address of its first character, and how many characters it has. `S"` makes one, and `TYPE` prints one. `FORMAT` fills in the placeholders in a string, such as `%d` for a number and `%s` for a string, with values that go on the stack in the same order as the placeholders:

```forth
S" Ada" 36 S" %s is %d" FORMAT TYPE  \ Ada is 36
```

Each placeholder takes a value from the stack, so a value that's missing stops `FORMAT` with -4, as it does here without the name:

```forth
36 S" %s is %d" FORMAT  \ FORMAT: Requires 5 values on the stack.
```

`N>S` turns a number into a string, and `S>N?` reads one back, with a flag that says whether the whole string was a number:

```forth
1815 N>S TYPE  \ 1815
S" 1815" S>N? . .  \ -1 1815
S" 18x5" S>N? . .  \ 0 0
```

`TRIM` removes the spaces from both ends of a string, and `UPPER` and `LOWER` change its capitals. `STRING-PREFIX?` and `STRING-SUFFIX?` check how a string starts and ends:

```forth
S"   Ada Lovelace  " TRIM UPPER TYPE  \ ADA LOVELACE
S" notes.txt" S" .txt" STRING-SUFFIX? .  \ -1
```

`COMPARE` leaves 0 when two strings are the same, and -1 or 1 to say which comes first. `CAPSCOMPARE` does the same but takes no notice of capitals, which suits commands that people type:

```forth
S" Help" S" HELP" COMPARE .  \ 1
S" Help" S" HELP" CAPSCOMPARE .  \ 0
```

`UPPER`, `LOWER` and `CAPSCOMPARE` follow Unicode's rules for every language that has capitals, so the German ß becomes SS. `CASEFOLD` leaves text in the form that `CAPSCOMPARE` compares, which suits the keys of a table that shouldn't mind capitals. Two strings can also look the same but be written differently, as é can be one character or an e followed by an accent that goes over it, and `>NFC` writes both the same way. Here `COMBINED` holds the character `'e'` and then `$301`, which is U+0301 in hexadecimal, the accent that goes over the character before it:

```forth
S" Straße" UPPER TYPE  \ STRASSE
S" Straße" CASEFOLD TYPE  \ strasse
CREATE COMBINED 'e' , $301 ,
COMBINED 2 >NFC S" é" COMPARE .  \ 0
```

`SPLIT` runs a word on each piece of a string between a character:

```forth
: .PIECE ( addr u -- )  ." [" TYPE ." ] " ;
S" red,green,blue" ',' ' .PIECE SPLIT  \ [red] [green] [blue]
```

`SCAN` leaves the rest of a string from the first place a character is, and `SKIP` skips past any of a character at the start. `LETTER?`, `SPACE?`, `UPPER?` and `LOWER?` check what kind of character something is, in any language, `XC-CATEGORY` leaves the two letters of Unicode's name for its kind, and `DIGIT?` leaves the value of a digit:

```forth
S" key=value" '=' SCAN 1 /STRING TYPE  \ value
S"    indented" BL SKIP TYPE  \ indented
CHAR é LETTER? .  \ -1
CHAR € XC-CATEGORY TYPE  \ Sc
CHAR 7 DIGIT? . .  \ -1 7
```

The strings that `S"` makes outside a definition don't last, and neither do the ones that `FORMAT`, `N>S` and `UPPER` leave, as [Memory and Resources](Memory.md) explains: one from `S"` lasts until your task has read eight more, and the others until it runs another word that might make one. To keep a string, copy it with `SAVE-MEM`, or keep it in a variable, which also builds one up a piece at a time. `$!` stores a copy of a string in a variable, `$+!` adds to the end of it, and `$@` gives it back:

```forth
VARIABLE GREETING
S" Hello" GREETING $!
S" , world" GREETING $+!
GREETING $@ TYPE  \ Hello, world
GREETING $FREE
```

The copy is in memory reserved by `ALLOCATE`, so the string can be as long as you like, and `$FREE` gives the memory back when you've finished with it.

## Matching text

`MATCH?` checks whether a string contains a match for a regular expression, and `GROUP` gives the parts of the match in brackets. This prints who logged in, and when:

```console
$ printf 'login ada 09:14\nlogout ada 17:02\nlogin grace 08:55\n' | ians-forth -n 'S" ^login (\w+) (\S+)" MATCH? IF 1 GROUP TYPE ."  at " 2 GROUP TYPE CR THEN'
ada at 09:14
grace at 08:55
```

`REPLACE-ALL` replaces every match. In the text that it puts in, `$1` stands for the first part in brackets, `$2` for the second, and so on:

```forth
S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" S" $3/$2/$1" REPLACE-ALL TYPE  \ 25/12/2026
```

`SPLIT-MATCHES` runs a word on each piece of a string between matches, so it can split a line into fields, however many spaces are between them:

```forth
: .FIELD ( addr u -- )  ." [" TYPE ." ] " ;
S" ada  09:14   ok" S" \s+" ' .FIELD SPLIT-MATCHES  \ [ada] [09:14] [ok]
```

`EACH-MATCH` runs a word on every match. Regular expressions are written the way .NET writes them, and `HELP MATCH?` lists the parts of them that you'll use most. A pattern that isn't one throws -268, with .NET's reason, such as "MATCH?: Invalid pattern '^login (\w+' at offset 11. Not enough )'s." for a bracket that isn't closed:

```forth
S" login ada" S" ^login (\w+" ' MATCH? CATCH .  2DROP 2DROP  \ -268
```

To read text a piece at a time, as a parser does, `SCANNER` makes a scanner, which keeps a position in its text. `SCAN?` reads what a pattern matches right at the position, and moves past it:

```forth
S" width=80" SCANNER VALUE SETTING
S" \w+" SETTING SCAN? DROP 0 GROUP TYPE  \ width
S" =(\d+)" SETTING SCAN? DROP 1 GROUP TYPE  \ 80
SETTING FREE THROW
```

The [parser tutorial](Parser.md) writes a calculator with one.

## Reports

A number between the `%` and the letter of one of `FORMAT`'s placeholders is a width, the fewest columns that the value takes up. Values line up on the right, or on the left with a `-` in front of the width, and a `.` and a number after it is the precision, such as how many decimal places `%f` writes. That's enough to print a table a row at a time:

```forth
: .ITEM ( addr u n -- ) ( F: r -- )  S" %-8s%4d%9.2f" FORMAT TYPE CR ;
S" Apples" 12 0.5E0 .ITEM  \ Apples    12     0.50
S" Pears" 3 1.25E0 .ITEM  \ Pears      3     1.25
```

When the widths aren't known ahead of time, print a tab between the cells and let `TABULATE` work them out. It pads each column to its widest cell, and puts a column on the right when it holds numbers, so a heading sits over its numbers. With `>STRING-EXECUTE`, it lines up anything that a word prints:

```forth
: .FRUIT ( addr u n -- )  >R TYPE 9 EMIT R> . CR ;
: .FRUITS ( -- )  ." Fruit" 9 EMIT ." Count" CR  S" Apples" 12 .FRUIT  S" Watermelons" 3 .FRUIT ;
' .FRUITS >STRING-EXECUTE  2DUP TABULATE TYPE  DROP FREE THROW  \ Fruit        Count
\ Apples          12
\ Watermelons      3
```

Both count columns on the screen, so a Chinese character, which takes two, still lines up, and `X-WIDTH` and `XC-WIDTH` count them in the same way, for a string or one character, for when you line things up yourself. The string that `>STRING-EXECUTE` leaves is in memory reserved by `ALLOCATE`, so `FREE` gives it back, but `TABULATE` works out a short-lived string from the one it's given, as `FORMAT` does.

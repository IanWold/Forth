\ Command line: ians-forth --portability portability-branches.fth
\ Output: Words in portability-branches.fth that aren't part of the Forth 2012 standard:
\ Output:
\ Output: Gforth has them too:
\ Output:   SLURP-FILE      portability-branches.fth:25:45
\ Output:   STRING-PREFIX?  portability-branches.fth:17:41
\ Output:
\ Output: Tied to the platform through the shell:
\ Output:   SYSTEM  portability-branches.fth:20:33, portability-branches.fth:22:32
\ Output:
\ Output: Not known without running the program:
\ Output:   DRIVE-LETTER  portability-branches.fth:20:46
\ Output:   OWNER-ID      portability-branches.fth:22:45
\ Output:
\ Output: Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out
\ A weather station's log listing, which runs a different command on Windows.
S" PLATFORM" ENVIRONMENT? DROP S" win-" STRING-PREFIX? CONSTANT WINDOWS?

WINDOWS? [IF]
    : LOGS ( -- )  S" dir logs" SYSTEM DROP  DRIVE-LETTER EMIT ;
[ELSE]
    : LOGS ( -- )  S" ls logs" SYSTEM DROP  OWNER-ID . ;
[THEN]

: NEWEST ( -- addr u )  S" logs/newest.txt" SLURP-FILE ;

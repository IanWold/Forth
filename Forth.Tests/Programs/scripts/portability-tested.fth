\ Command line: ians-forth --portability portability-tested.fth
\ Output: Words in portability-tested.fth that aren't part of the Forth 2012 standard:
\ Output:
\ Output: Ian's Forth's own:
\ Output:   -> (ttester.fs)              portability-tested.fth:30:19, portability-tested.fth:31:16
\ Output:   ;] (in the next standard)    portability-tested.fth:28:34
\ Output:   SQRT (the standard's FSQRT)  portability-tested.fth:27:29
\ Output:   T{ (ttester.fs)              portability-tested.fth:30:1, portability-tested.fth:31:1
\ Output:   [: (in the next standard)    portability-tested.fth:28:20
\ Output:   }T (ttester.fs)              portability-tested.fth:30:25, portability-tested.fth:31:21
\ Output:
\ Output: Tested for with [DEFINED] or [UNDEFINED], so the program may define them where they're missing:
\ Output:   SLURP-FILE  portability-tested.fth:25:31
\ Output:
\ Output: Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out
\ A rain gauge's tests, which define SLURP-FILE on a Forth that doesn't have it.
[UNDEFINED] SLURP-FILE [IF]
    : SLURP-FILE ( addr1 u1 -- addr2 u2 )
        R/O OPEN-FILE THROW >R
        R@ FILE-SIZE THROW DROP  DUP ALLOCATE THROW
        SWAP 2DUP R@ READ-FILE THROW NIP
        R> CLOSE-FILE THROW ;
[THEN]

: LOG-LENGTH ( addr u -- n )  SLURP-FILE NIP ;
: MM>IN ( F: mm -- in )  25.4E F/ ;
: SIDE ( F: area -- side )  SQRT ;
: ALARM ( -- xt )  [: ." Flood!" ;] ;

T{ 254E MM>IN F>S -> 10 }T
T{ 9E SIDE F>S -> 3 }T

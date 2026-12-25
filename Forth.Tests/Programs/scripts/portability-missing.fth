\ Command line: ians-forth --portability portability-missing.fth no-such-file.fth
\ Output: ians-forth found no words outside the Forth 2012 standard in portability-missing.fth.
\ Output:
\ Output: Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out
\ Error: File not found: no-such-file.fth
\ Exit code: 1
\ A thermometer's conversion, in standard words only.
: CELSIUS ( f -- c )  32 - 5 9 */ ;
212 CELSIUS .

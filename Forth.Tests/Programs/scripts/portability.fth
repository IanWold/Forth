\ Command line: ians-forth --portability portability.fth
\ Output: Words in portability.fth that aren't part of the Forth 2012 standard:
\ Output:
\ Output: Ian's Forth's own:
\ Output:   FREE-LATER     portability.fth:32:40
\ Output:   SCOPE-EXECUTE  portability.fth:35:25
\ Output:   SLURP-FILE     portability.fth:32:23
\ Output:
\ Output: The turtle package:
\ Output:   REQUIRE turtle  portability.fth:24:1
\ Output:   FORWARD         portability.fth:30:23
\ Output:   RIGHT           portability.fth:30:35
\ Output:
\ Output: Tied to the platform through serial ports, in the serial package:
\ Output:   REQUIRE serial  portability.fth:25:1
\ Output:   OPEN-SERIAL     portability.fth:31:48
\ Output:
\ Output: Not known without running the program:
\ Output:   NOON-RAIN  portability.fth:34:1, portability.fth:34:16
\ Output:
\ Output: Some of the program can't be followed without running it, such as the words that its own defining words or EVALUATE make, so there may be more.
\ Output: Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out
\ A weather station's logger, which reads the station over a serial port and draws the day's rain as a chart.
REQUIRE turtle
REQUIRE serial

: READING ( n "name" -- )  CREATE ,  DOES> ( -- n )  @ ;
12 READING NOON-RAIN

: BAR ( mm -- )  10 * FORWARD  90 RIGHT ;
: STATION ( -- fileid )  S" /dev/ttyACM0" 9600 OPEN-SERIAL ;
: SHOW ( addr u -- )  SLURP-FILE  OVER FREE-LATER DROP  TYPE ;

NOON-RAIN BAR  noon-rain bar
S" readings.txt" ' SHOW SCOPE-EXECUTE

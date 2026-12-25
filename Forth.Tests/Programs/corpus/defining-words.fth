TESTING a defining word with CREATE and DOES>

: SENSOR ( offset "name" -- )  CREATE 0 , ,  DOES> ( -- n )  2@ + ;
: RECORD ( n "name" -- )  ' >BODY ! ;
-2 SENSOR THERMOMETER
1 SENSOR BAROMETER
21 RECORD THERMOMETER  1012 RECORD BAROMETER
T{ THERMOMETER BAROMETER -> 19 1013 }T

TESTING a defining word that makes several names from one line

: ENUM ( n "name1" ... "namen" -- )  0 ?DO I CONSTANT LOOP ;
4 ENUM NORTH EAST SOUTH WEST
T{ NORTH EAST SOUTH WEST -> 0 1 2 3 }T

TESTING a defining word that builds names that the file never spells out

VARIABLE BUILT
: LIMITS ( low high "name" -- )
    PARSE-NAME {: low high name len :}
    S" : " BUILT $!  name len BUILT $+!  S" -LOW ( -- n )  " BUILT $+!  low N>S BUILT $+!  S"  ;" BUILT $+!
    BUILT $@ EVALUATE
    S" : " BUILT $!  name len BUILT $+!  S" -HIGH ( -- n )  " BUILT $+!  high N>S BUILT $+!  S"  ;" BUILT $+!
    BUILT $@ EVALUATE ;
-40 50 LIMITS AIR
0 100 LIMITS HUMIDITY
T{ AIR-LOW AIR-HIGH HUMIDITY-HIGH -> -40 50 100 }T
BUILT $FREE

TESTING a defining word that uses : itself

: ALIAS ( "new" "old" -- )  : ' COMPILE, POSTPONE ; ;
ALIAS CELSIUS-ABS ABS
T{ -7 CELSIUS-ABS -> 7 }T

TESTING a defining word whose words compile code

: INLINE-CONSTANT ( n "name" -- )  CREATE , IMMEDIATE  DOES> ( -- )  @ POSTPONE LITERAL ;
0 INLINE-CONSTANT FREEZING
: FROZEN? ( c -- flag )  FREEZING <= ;
T{ -1 FROZEN? 3 FROZEN? -> TRUE FALSE }T

TESTING structures and their fields

BEGIN-STRUCTURE READING
    FIELD: READING>TIME
    FIELD: READING>VALUE
    CFIELD: READING>FLAGS
END-STRUCTURE
CREATE LATEST-READING READING ALLOT
1797240600 LATEST-READING READING>TIME !
-3 LATEST-READING READING>VALUE !
T{ LATEST-READING READING>TIME @ LATEST-READING READING>VALUE @ -> 1797240600 -3 }T

TESTING deferred words, values, buffers and synonyms

DEFER CONVERT ( n -- n' )
:NONAME ( c -- f )  9 5 */ 32 + ; IS CONVERT
T{ 100 CONVERT -> 212 }T
' NEGATE IS CONVERT
T{ 5 CONVERT -> -5 }T
10 VALUE INTERVAL
2E FVALUE GAIN
5 BUFFER: HISTORY
SYNONYM MINUTES INTERVAL
30 TO INTERVAL
T{ MINUTES -> 30 }T
T{ GAIN F>S -> 2 }T
T{ 7 HISTORY 4 CELLS + ! HISTORY 4 CELLS + @ -> 7 }T

TESTING an interface, whose selectors are defined once for each kind of value

INTERFACE
    SELECTOR DESCRIBE ( sensor -- addr u )
    SELECTOR SAMPLE ( sensor -- n )
END-INTERFACE INSTRUMENT
BEGIN-IMPLEMENTATION ANEMOMETER
    INSTRUMENT IMPLEMENTATION
    : DESCRIBE ( sensor -- addr u )  DROP S" wind" ;
    : SAMPLE ( sensor -- n )  DROP 12 ;
END-IMPLEMENTATION
BEGIN-IMPLEMENTATION RAIN-GAUGE
    INSTRUMENT IMPLEMENTATION
    : DESCRIBE ( sensor -- addr u )  DROP S" rain" ;
    : SAMPLE ( sensor -- n )  DROP 4 ;
END-IMPLEMENTATION
: SUMMARY ( sensor -- n )  DUP DESCRIBE NIP SWAP SAMPLE + ;
T{ 0 ANEMOMETER SUMMARY 0 RAIN-GAUGE SUMMARY -> 16 8 }T

T{ DEPTH FDEPTH -> 0 0 }T

CR .( End of defining words corpus) CR

\ Check: defining-words.fth:8:4: note: THERMOMETER: Unable to recognize word. [-13]
\ Check: defining-words.fth:8:16: note: BAROMETER: Unable to recognize word. [-13]
\ Check: defining-words.fth:14:4: note: NORTH: Unable to recognize word. [-13]
\ Check: defining-words.fth:14:10: note: EAST: Unable to recognize word. [-13]
\ Check: defining-words.fth:14:15: note: SOUTH: Unable to recognize word. [-13]
\ Check: defining-words.fth:14:21: note: WEST: Unable to recognize word. [-13]
\ Check: defining-words.fth:27:4: note: AIR-LOW: Unable to recognize word. [-13]
\ Check: defining-words.fth:27:12: note: AIR-HIGH: Unable to recognize word. [-13]
\ Check: defining-words.fth:27:21: note: HUMIDITY-HIGH: Unable to recognize word. [-13]
\ Check: defining-words.fth:34:7: note: CELSIUS-ABS: Unable to recognize word. [-13]
\ Check: defining-words.fth:40:26: note: FREEZING: Unable to recognize word. [-13]
\ Format: defining-words.fth:5:1: note: Left as written through line 6, since it uses SENSOR, which reads the text after it. [format]
\ Format: defining-words.fth:7:1: note: Left as written, since it uses RECORD, which reads the text after it. [format]
\ Format: defining-words.fth:13:1: note: Left as written, since it uses ENUM, which reads the text after it. [format]
\ Format: defining-words.fth:25:1: note: Left as written through line 26, since it uses LIMITS, which reads the text after it. [format]
\ Format: defining-words.fth:33:1: note: Left as written, since it uses ALIAS, which reads the text after it. [format]
\ Format: defining-words.fth:39:1: note: Left as written, since it uses INLINE-CONSTANT, which reads the text after it. [format]

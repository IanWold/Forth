TESTING the same names in two vocabularies

VOCABULARY METRIC
VOCABULARY IMPERIAL

ALSO METRIC DEFINITIONS
: UNIT ( -- addr u )  S" km/h" ;
: SPEED ( kmh -- n )  ;
PREVIOUS DEFINITIONS

ALSO IMPERIAL DEFINITIONS
: UNIT ( -- addr u )  S" mph" ;
: SPEED ( kmh -- n )  5 8 */ ;
PREVIOUS DEFINITIONS

ALSO METRIC
: METRIC-WIND ( kmh -- n addr u )  SPEED UNIT ;
PREVIOUS
ALSO IMPERIAL
: IMPERIAL-WIND ( kmh -- n addr u )  SPEED UNIT ;
PREVIOUS

T{ 80 METRIC-WIND S" km/h" COMPARE -> 80 0 }T
T{ 80 IMPERIAL-WIND S" mph" COMPARE -> 50 0 }T
T{ [DEFINED] UNIT [DEFINED] SPEED -> FALSE FALSE }T

TESTING the first word list in the search order wins

ALSO METRIC ALSO IMPERIAL
T{ 80 SPEED -> 50 }T
T{ S\" Search order: IMPERIAL METRIC FORTH\nCompilation: FORTH\n" ' ORDER PRINTS? -> TRUE }T
PREVIOUS
T{ 80 SPEED -> 80 }T
ONLY FORTH
T{ [DEFINED] SPEED -> FALSE }T

TESTING a word that a vocabulary gives a new meaning

VOCABULARY CELSIUS
ALSO CELSIUS DEFINITIONS
: . ( n -- )  N>S TYPE ." °C " ;
PREVIOUS DEFINITIONS
ALSO CELSIUS
: SHOW-TEMPERATURE ( n -- )  . ;
PREVIOUS
: SHOW-NUMBER ( n -- )  . ;
T{ -3 S" -3°C " ' SHOW-TEMPERATURE PRINTS? -> TRUE }T
T{ -3 S" -3 " ' SHOW-NUMBER PRINTS? -> TRUE }T

TESTING names that are numbers in one vocabulary only

VOCABULARY STATUSES
ALSO STATUSES DEFINITIONS
: 200 ( -- addr u )  S" OK" ;
: 404 ( -- addr u )  S" Not Found" ;
: 500 ( -- addr u )  S" Server Error" ;
PREVIOUS DEFINITIONS
ALSO STATUSES
T{ 404 S" Not Found" COMPARE -> 0 }T
: SERVER-ERROR ( -- addr u )  500 ;
PREVIOUS
T{ 404 -> 404 }T
T{ SERVER-ERROR S" Server Error" COMPARE -> 0 }T

TESTING a word list that isn't in the search order at all

WORDLIST CONSTANT HIDDEN
GET-CURRENT  HIDDEN SET-CURRENT
: SECRET ( -- n )  7 ;
SET-CURRENT
T{ [DEFINED] SECRET -> FALSE }T
T{ S" SECRET" HIDDEN SEARCH-WORDLIST -> S" SECRET" HIDDEN SEARCH-WORDLIST }T
T{ S" SECRET" HIDDEN SEARCH-WORDLIST DROP EXECUTE -> 7 }T
GET-ORDER HIDDEN SWAP 1+ SET-ORDER
T{ SECRET -> 7 }T
PREVIOUS

TESTING a package's private words, with the same names as words outside it

: TALLY ( addr u -- n )  NIP ;
PACKAGE LOGGER
: TALLY ( addr u -- n )  0 -ROT OVER + SWAP ?DO I C@ + LOOP ;
: LEVEL ( addr u -- n )  S" ERROR" COMPARE 0= IF 3 ELSE 1 THEN ;
PUBLIC
: SEVERITY ( addr u -- n )  LEVEL ;
: SIGNATURE ( addr u -- n )  TALLY ;
END-PACKAGE
T{ S" ERROR" SEVERITY S" INFO" SEVERITY -> 3 1 }T
T{ S" AB" SIGNATURE S" AB" TALLY -> 131 2 }T
T{ [DEFINED] LEVEL -> FALSE }T
ALSO LOGGER
T{ S" AB" TALLY S" WARN" LEVEL -> 131 1 }T
PREVIOUS

T{ DEPTH FDEPTH -> 0 0 }T

CR .( End of word lists corpus) CR

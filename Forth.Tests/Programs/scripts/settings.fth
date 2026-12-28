\ Command line: ians-forth settings.fth
INCLUDE ../tester.fth

2VARIABLE PRINTED  2VARIABLE COMPLAINED
: RAN ( addr1 u1 addr2 u2 -- n )  COMPLAINED 2!  PRINTED 2!  $? ;
: PRINTED? ( addr u -- flag )  PRINTED 2@ STR= ;
: COMPLAINED? ( addr u -- flag )  COMPLAINED 2@ STR= ;
: COMPLAINED-FIRST? ( addr u -- flag )  COMPLAINED 2@ 2 PICK MIN STR= ;

TESTING PARSE-SETTINGS with no settings file

T{ EXECUTABLE-PATH S" settings/tides.fth" S" --station=8518750" 3 RUN-ERRORS RAN -> 0 }T
T{ S\" station=8518750 days=3 every=1h feet=0 left=0\n" PRINTED? -> TRUE }T
T{ S" " COMPLAINED? -> TRUE }T

T{ EXECUTABLE-PATH S" settings/tides.fth" 2 RUN-ERRORS RAN -> 2 }T
T{ S" " PRINTED? -> TRUE }T
T{ S\" Requires --station, TIDES_STATION, or \"station\" in tides.json.\n\nOptions:\n" COMPLAINED-FIRST? -> TRUE }T

S" settings" SET-DIR THROW

TESTING PARSE-SETTINGS layers

T{ EXECUTABLE-PATH S" tides.fth" 2 RUN-ERRORS RAN -> 0 }T
T{ S\" station=9414290 days=7 every=30m feet=0 left=0\n" PRINTED? -> TRUE }T
T{ S" " COMPLAINED? -> TRUE }T

S" 2" S" TIDES_DAYS" SETENV  S" true" S" TIDES_FEET" SETENV
T{ EXECUTABLE-PATH S" tides.fth" 2 RUN-ERRORS RAN -> 0 }T
T{ S\" station=9414290 days=2 every=30m feet=-1 left=0\n" PRINTED? -> TRUE }T

T{ EXECUTABLE-PATH S" tides.fth" S" --days=5" S" --every" S" 15m" S" -s" S" 8518750" 7 RUN-ERRORS RAN -> 0 }T
T{ S\" station=8518750 days=5 every=15m feet=-1 left=0\n" PRINTED? -> TRUE }T

TESTING arguments left after PARSE-SETTINGS

T{ EXECUTABLE-PATH S" tides.fth" S" notes.fth" S" --" S" -e" S" .( INCORRECT RESULT: ran an argument that was left )" 6 RUN-ERRORS RAN -> 0 }T
T{ S\" station=9414290 days=2 every=30m feet=-1 left=3\n" PRINTED? -> TRUE }T
T{ S" " COMPLAINED? -> TRUE }T

TESTING --config

T{ EXECUTABLE-PATH S" tides.fth" S" --config=missing.json" 3 RUN-ERRORS RAN -> 2 }T
T{ S\" File not found: missing.json.\nRequires --station, TIDES_STATION, or \"station\" in missing.json.\n\nOptions:\n" COMPLAINED-FIRST? -> TRUE }T

S" wrong.json" S" TIDES_CONFIG" SETENV
T{ EXECUTABLE-PATH S" tides.fth" S" -s" S" 8518750" 4 RUN-ERRORS RAN -> 2 }T
T{ S\" \"days\" in wrong.json needs a number, not \"seven\".\n\nOptions:\n" COMPLAINED-FIRST? -> TRUE }T
T{ EXECUTABLE-PATH S" tides.fth" S" --config" S" tides.json" 4 RUN-ERRORS RAN -> 0 }T
T{ S\" station=9414290 days=2 every=30m feet=-1 left=0\n" PRINTED? -> TRUE }T
S" " S" TIDES_CONFIG" SETENV

TESTING a settings file over 1 MiB

: BIG-SETTINGS ( -- )
    1048578 DUP CHARS ALLOCATE THROW  2DUP SWAP BLANK
    [CHAR] { OVER C!  [CHAR] } OVER 1048577 CHARS + C!
    SWAP 2DUP S" big.json" SPIT-FILE  DROP FREE THROW ;

T{ BIG-SETTINGS EXECUTABLE-PATH S" tides.fth" S" --config=big.json" 3 RUN-ERRORS RAN -> 2 }T
T{ S" " PRINTED? -> TRUE }T
T{ S\" big.json: Requires a settings file of at most 1048576 bytes, not 1048578.\n" COMPLAINED-FIRST? -> TRUE }T
T{ S" big.json" DELETE-FILE -> 0 }T

TESTING every problem at once

S" x" S" TIDES_DAYS" SETENV
T{ EXECUTABLE-PATH S" tides.fth" S" --every=-5s" S" --nope" S" --feet=1" 5 RUN-ERRORS RAN -> 2 }T
T{ S" " PRINTED? -> TRUE }T
T{ S\" TIDES_DAYS needs a number, not x.\n--every needs a duration such as 30s, not -5s.\nUnknown option --nope.\n--feet doesn't take a value.\n\nOptions:\n  -s, --station=TEXT  The tide station's id, such as 9414290 (required)\n  -d, --days=N        How many days to show, from 1 to 14 (default 3)\n  --every=DURATION    How far apart the rows are (default 1h)\n  --feet              Show heights in feet\n  --config=FILE       Where to read settings from (default tides.json)\n  -h, --help          Print this help\n\nSettings come from tides.json, then environment variables such as TIDES_STATION, then these options, each overriding the one before.\n" COMPLAINED? -> TRUE }T

T{ EXECUTABLE-PATH S" tides.fth" S" --nope" S" --help" 4 RUN-ERRORS RAN -> 0 }T
T{ S\" Options:\n  -s, --station=TEXT" PRINTED 2@ 2 PICK MIN STR= -> TRUE }T
T{ S" " COMPLAINED? -> TRUE }T
S" " S" TIDES_DAYS" SETENV

TESTING USAGE-ERROR

T{ EXECUTABLE-PATH S" tides.fth" S" --days=30" 3 RUN-ERRORS RAN -> 2 }T
T{ S" " PRINTED? -> TRUE }T
T{ S\" --days needs a number from 1 to 14, not 30.\n\nOptions:\n" COMPLAINED-FIRST? -> TRUE }T

S" " S" TIDES_FEET" SETENV
S" .." SET-DIR THROW

CR .( End of settings tests) CR

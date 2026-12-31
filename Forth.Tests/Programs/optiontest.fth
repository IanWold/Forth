REQUIRE tester.fth

TESTING SWITCH NUMBER-OPTION DURATION-OPTION TEXT-OPTION

: USAGE? ( addr u -- flag )  ['] .USAGE >STRING-EXECUTE 2DUP 2>R STR= 2R> DROP FREE THROW ;
: DECLARES ( addr1 u1 addr2 u2 -- n )  ['] SWITCH CATCH >R 2DROP 2DROP R> ;

MARKER FORGET-OPTIONS

S" Print more detail" S" -v --verbose" SWITCH VERBOSE
S" Port to listen on" 8080 S" -p --port" NUMBER-OPTION PORT
S" How long to wait" 90000 S" -w --wait" DURATION-OPTION WAIT
S" Name to greet" S" World" S" -n --name" TEXT-OPTION WHO

T{ VERBOSE PORT WAIT -> 0 8080 90000 }T
T{ WHO S" World" STR= -> TRUE }T
T{ PARSE-OPTIONS VERBOSE PORT WAIT -> 0 8080 90000 }T
T{ TRUE TO VERBOSE 9000 TO PORT 1000 TO WAIT VERBOSE PORT WAIT -> TRUE 9000 1000 }T
T{ S" Ada" TO WHO WHO S" Ada" STR= -> TRUE }T

TESTING .USAGE

T{ S\" Options:\n  -v, --verbose        Print more detail\n  -p, --port=N         Port to listen on (default 8080)\n  -w, --wait=DURATION  How long to wait (default 1m30s)\n  -n, --name=TEXT      Name to greet (default World)\n  -h, --help           Print this help\n" USAGE? -> TRUE }T

MARKER FORGET-LATER

S" " 0 S" -l" NUMBER-OPTION LEVEL
S" Host to connect to" S" " S" -h,--host" TEXT-OPTION HOST
S" Listen on this port" 80 S" --port" NUMBER-OPTION LISTEN
S" Be chatty" S" -v --verbose" SWITCH CHATTY
S" Time to give up" 0 S" --give-up" DURATION-OPTION GIVE-UP

T{ S\" Options:\n  -p N                 Port to listen on (default 8080)\n  -w, --wait=DURATION  How long to wait (default 1m30s)\n  -n, --name=TEXT      Name to greet (default World)\n  -l N\n  -h, --host=TEXT      Host to connect to\n  --port=N             Listen on this port (default 80)\n  -v, --verbose        Be chatty\n  --give-up=DURATION   Time to give up\n  --help               Print this help\n" USAGE? -> TRUE }T

FORGET-LATER

T{ S\" Options:\n  -v, --verbose        Print more detail\n  -p, --port=N         Port to listen on (default 8080)\n  -w, --wait=DURATION  How long to wait (default 1m30s)\n  -n, --name=TEXT      Name to greet (default World)\n  -h, --help           Print this help\n" USAGE? -> TRUE }T

TESTING bad option declarations

T{ S" x" S" " DECLARES BAD -> -24 }T
T{ S" x" S" , ," DECLARES BAD -> -24 }T
T{ S" x" S" v" DECLARES BAD -> -24 }T
T{ S" x" S" -" DECLARES BAD -> -24 }T
T{ S" x" S" -x --" DECLARES BAD -> -24 }T
T{ S" x" S" --port=80" DECLARES BAD -> -24 }T
T{ S" x" -1 5 DECLARES BAD -> -9 }T
T{ 1 2 3 ' SWITCH CATCH BAD NIP NIP NIP -> -4 }T
T{ 1 2 3 4 ' NUMBER-OPTION CATCH BAD NIP NIP NIP NIP -> -4 }T
T{ 1 2 3 4 5 ' TEXT-OPTION CATCH BAD >R 2DROP 2DROP DROP R> -> -4 }T
T{ [DEFINED] BAD -> FALSE }T

FORGET-OPTIONS

T{ S\" Options:\n  -h, --help  Print this help\n" USAGE? -> TRUE }T

TESTING MANDATORY

T{ ' MANDATORY CATCH -> -24 }T

MARKER FORGET-SETTINGS

S" Tide station" S" " S" -s --station" TEXT-OPTION STATION  MANDATORY
S" Days to show" 3 S" -d --days" NUMBER-OPTION DAYS  MANDATORY
S" Row spacing" 3600000 S" --every" DURATION-OPTION EVERY
S" Heights in feet" S" --feet" SWITCH FEET?

T{ ' MANDATORY CATCH -> -24 }T
T{ S\" Options:\n  -s, --station=TEXT  Tide station (required)\n  -d, --days=N        Days to show (required)\n  --every=DURATION    Row spacing (default 1h)\n  --feet              Heights in feet\n  -h, --help          Print this help\n" USAGE? -> TRUE }T

TESTING PARSE-SETTINGS

S\" {\"station\": \"9414290\", \"days\": 7, \"every\": \"30m\", \"units\": \"metric\"}" S" tides.json" SPIT-FILE
S" true" S" TIDES_FEET" SETENV

T{ S" tides.json" S" TIDES" PARSE-SETTINGS -> }T
T{ STATION S" 9414290" STR= DAYS EVERY FEET? -> TRUE 7 1800000 TRUE }T
T{ S\" Options:\n  -s, --station=TEXT  Tide station (required)\n  -d, --days=N        Days to show (required)\n  --every=DURATION    Row spacing (default 1h)\n  --feet              Heights in feet\n  --config=FILE       Where to read settings from (default tides.json)\n  -h, --help          Print this help\n\nSettings come from tides.json, then environment variables such as TIDES_STATION, then these options, each overriding the one before.\n" USAGE? -> TRUE }T

S" " S" TIDES_FEET" SETENV

T{ S" missing.json" S" " PARSE-SETTINGS STATION NIP DAYS -> 7 7 }T
T{ S\" Options:\n  -s, --station=TEXT  Tide station (required)\n  -d, --days=N        Days to show (required)\n  --every=DURATION    Row spacing (default 1h)\n  --feet              Heights in feet\n  --config=FILE       Where to read settings from (default missing.json)\n  -h, --help          Print this help\n\nSettings come from missing.json, then these options, each overriding the one before.\n" USAGE? -> TRUE }T
T{ PARSE-OPTIONS -> }T
T{ S\" Options:\n  -s, --station=TEXT  Tide station (required)\n  -d, --days=N        Days to show (required)\n  --every=DURATION    Row spacing (default 1h)\n  --feet              Heights in feet\n  -h, --help          Print this help\n" USAGE? -> TRUE }T

FORGET-SETTINGS

T{ S" tides.json" DELETE-FILE -> 0 }T

TESTING EXECUTABLE-PATH

T{ EXECUTABLE-PATH NIP 0> -> TRUE }T

CR .( End of option tests) CR

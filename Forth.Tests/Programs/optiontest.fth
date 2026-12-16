TESTING SWITCH NUMBER-OPTION DURATION-OPTION TEXT-OPTION

: USAGE? ( addr u -- flag )  ['] .USAGE >STRING-EXECUTE 2DUP 2>R S= 2R> DROP FREE THROW ;
: DECLARES ( addr1 u1 addr2 u2 -- n )  ['] SWITCH CATCH >R 2DROP 2DROP R> ;

MARKER FORGET-OPTIONS

S" Print more detail" S" -v --verbose" SWITCH VERBOSE
S" Port to listen on" 8080 S" -p --port" NUMBER-OPTION PORT
S" How long to wait" 90000 S" -w --wait" DURATION-OPTION WAIT
S" Name to greet" S" World" S" -n --name" TEXT-OPTION WHO

T{ VERBOSE PORT WAIT -> 0 8080 90000 }T
T{ WHO S" World" S= -> TRUE }T
T{ PARSE-OPTIONS VERBOSE PORT WAIT -> 0 8080 90000 }T
T{ TRUE TO VERBOSE 9000 TO PORT 1000 TO WAIT VERBOSE PORT WAIT -> TRUE 9000 1000 }T
T{ S" Ada" TO WHO WHO S" Ada" S= -> TRUE }T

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

CR .( End of option tests) CR

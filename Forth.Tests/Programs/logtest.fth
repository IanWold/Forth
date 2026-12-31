REQUIRE tester.fth

TESTING LOG-LEVEL LOG-JSON LOG-FID AT FIRST

T{ LOG-LEVEL -> 1 }T
T{ LOG-JSON -> FALSE }T
T{ LOG-FID -> STDERR }T

VARIABLE LOGGED$
VARIABLE PLAIN$
: STAMPED? ( addr u -- flag )
    SAVE-MEM OVER FREE-LATER DROP
    20 < IF DROP FALSE EXIT THEN
    DUP 20 S>TIME? 0= IF 2DROP FALSE EXIT THEN
    DUP NOW - ABS 5 < >R  S" " TIME>S ROT 20 STR= R> AND ;
: UNSTAMP ( addr u -- )  2DUP STAMPED? IF 21 /STRING ELSE 2DROP S" unstamped" THEN  PLAIN$ $+!  S\" \n" PLAIN$ $+! ;
: UNSTAMPED ( addr u -- addr2 u2 )  S" " PLAIN$ $!  S>FILE DUP ['] UNSTAMP EACH-LINE CLOSE-FILE THROW  PLAIN$ $@ ;
: LOGGED ( -- addr u )  LOGGED$ $@ UNSTAMPED  S" " LOGGED$ $! ;
LOGGED$ $>FILE VALUE LOGGING
LOGGING TO LOG-FID

TESTING LOG-INFO LOG-DEBUG LOG-WARN LOG-ERROR

T{ S" Server started" LOG-INFO LOGGED S\" INFO Server started\n" STR= -> TRUE }T
T{ S" Reading settings" LOG-DEBUG LOGGED NIP -> 0 }T
T{ S" Disk almost full" LOG-WARN LOGGED S\" WARN Disk almost full\n" STR= -> TRUE }T
T{ S" Unable to read" LOG-ERROR LOGGED S\" ERROR Unable to read\n" STR= -> TRUE }T
T{ S" " LOG-INFO LOGGED S\" INFO\n" STR= -> TRUE }T
T{ S" one" LOG-INFO S" two" LOG-WARN LOGGED S\" INFO one\nWARN two\n" STR= -> TRUE }T
T{ S\" said \"hi\" = caf\xE9" LOG-INFO LOGGED S\" INFO said \"hi\" = caf\xE9\n" STR= -> TRUE }T
T{ S" whole" LOG-INFO LOGGED$ $@ NIP -> 32 }T
T{ LOGGED$ $@ STAMPED? LOGGED$ $@ + 1- C@ S" " LOGGED$ $! -> TRUE 10 }T
T{ 1 ' LOG-INFO CATCH -> 1 -4 }T

TESTING LOG-LEVEL

T{ 0 TO LOG-LEVEL S" a" LOG-DEBUG S" b" LOG-INFO LOGGED S\" DEBUG a\nINFO b\n" STR= -> TRUE }T
T{ 2 TO LOG-LEVEL S" a" LOG-DEBUG S" b" LOG-INFO S" c" LOG-WARN S" d" LOG-ERROR LOGGED S\" WARN c\nERROR d\n" STR= -> TRUE }T
T{ 3 TO LOG-LEVEL S" c" LOG-WARN S" d" LOG-ERROR LOGGED S\" ERROR d\n" STR= -> TRUE }T
T{ 4 TO LOG-LEVEL S" d" LOG-ERROR LOGGED NIP -> 0 }T
T{ -5 TO LOG-LEVEL S" a" LOG-DEBUG LOGGED S\" DEBUG a\n" STR= -> TRUE }T
T{ 1 TO LOG-LEVEL LOG-LEVEL -> 1 }T

TESTING LOG-FIELD LOG-FIELD#

T{ 8080 S" port" LOG-FIELD# S" Server started" LOG-INFO LOGGED S\" INFO Server started port=8080\n" STR= -> TRUE }T
T{ S" Ada" S" user" LOG-FIELD 3 S" tries" LOG-FIELD# S" Signed in" LOG-INFO LOGGED S\" INFO Signed in user=Ada tries=3\n" STR= -> TRUE }T
T{ S" again" LOG-INFO LOGGED S\" INFO again\n" STR= -> TRUE }T
T{ S" v" S" k" LOG-FIELD S" hidden" LOG-DEBUG S" shown" LOG-INFO LOGGED S\" INFO shown\n" STR= -> TRUE }T
T{ S" v" S" k" LOG-FIELD S" w" S" k" LOG-FIELD S" twice" LOG-INFO LOGGED S\" INFO twice k=v k=w\n" STR= -> TRUE }T
T{ HEX FF S" n" LOG-FIELD# DECIMAL -5 S" m" LOG-FIELD# S" numbers" LOG-INFO LOGGED S\" INFO numbers n=255 m=-5\n" STR= -> TRUE }T
T{ 1 63 LSHIFT S" n" LOG-FIELD# S" least" LOG-INFO LOGGED S\" INFO least n=-9223372036854775808\n" STR= -> TRUE }T
T{ S" v" S" k" LOG-FIELD S" " LOG-INFO LOGGED S\" INFO k=v\n" STR= -> TRUE }T
T{ 1 2 ' LOG-FIELD# CATCH -> 1 2 -4 }T
T{ 1 2 3 ' LOG-FIELD CATCH -> 1 2 3 -4 }T
T{ S" after" LOG-INFO LOGGED S\" INFO after\n" STR= -> TRUE }T

: FIELD-THEN-FAIL ( -- )  S" v" S" k" LOG-FIELD  7 THROW ;
: LOG-THEN-FAIL ( -- )  S" inner" LOG-INFO  S" v" S" k" LOG-FIELD  7 THROW ;
T{ ' FIELD-THEN-FAIL CATCH S" next" LOG-INFO LOGGED S\" INFO next\n" STR= -> 7 TRUE }T
T{ S" a" S" outer" LOG-FIELD ' FIELD-THEN-FAIL CATCH S" kept" LOG-INFO LOGGED S\" INFO kept outer=a\n" STR= -> 7 TRUE }T
T{ S" a" S" outer" LOG-FIELD ' LOG-THEN-FAIL CATCH S" after" LOG-INFO LOGGED S\" INFO inner outer=a\nINFO after\n" STR= -> 7 TRUE }T

TESTING LOG-FIELD QUOTING

: QUOTED ( addr u -- addr2 u2 )  S" k" LOG-FIELD S" m" LOG-INFO LOGGED ;

T{ S" plain" QUOTED S\" INFO m k=plain\n" STR= -> TRUE }T
T{ S" a b" QUOTED S\" INFO m k=\"a b\"\n" STR= -> TRUE }T
T{ S" " QUOTED S\" INFO m k=\"\"\n" STR= -> TRUE }T
T{ S\" x\"y" QUOTED S\" INFO m k=\"x\\\"y\"\n" STR= -> TRUE }T
T{ S" a=b" QUOTED S\" INFO m k=\"a=b\"\n" STR= -> TRUE }T
T{ S\" a\\b" QUOTED S\" INFO m k=a\\b\n" STR= -> TRUE }T
T{ S\" a \\ b" QUOTED S\" INFO m k=\"a \\\\ b\"\n" STR= -> TRUE }T
T{ S\" a\tb" QUOTED S\" INFO m k=\"a\\tb\"\n" STR= -> TRUE }T
T{ S\" a\nb" QUOTED S\" INFO m k=\"a\\nb\"\n" STR= -> TRUE }T
T{ S\" a\x01b" QUOTED S\" INFO m k=\"a\\u0001b\"\n" STR= -> TRUE }T
T{ S\" caf\xE9" QUOTED S\" INFO m k=caf\xE9\n" STR= -> TRUE }T
T{ S\" a\xA0b" QUOTED S\" INFO m k=\"a\xA0b\"\n" STR= -> TRUE }T
T{ S" v" S" two words" LOG-FIELD S" m" LOG-INFO LOGGED S\" INFO m \"two words\"=v\n" STR= -> TRUE }T
T{ S" v" S" " LOG-FIELD S" m" LOG-INFO LOGGED S\" INFO m \"\"=v\n" STR= -> TRUE }T

TESTING LOG-JSON

ALSO JSON

T{ TRUE TO LOG-JSON LOG-JSON -> TRUE }T
8080 S" port" LOG-FIELD#  S" Ada Lovelace" S" user" LOG-FIELD  S\" said \"hi\"\tthen left" LOG-WARN
LOGGED$ $@ S>JSON VALUE LOGGED-JSON

T{ S" " LOGGED-JSON JSON-COUNT -> 5 }T
T{ S" time" LOGGED-JSON JSON$@ STAMPED? -> TRUE }T
T{ S" level" LOGGED-JSON JSON$@ S" WARN" STR= -> TRUE }T
T{ S" msg" LOGGED-JSON JSON$@ S\" said \"hi\"\tthen left" STR= -> TRUE }T
T{ S" port" LOGGED-JSON JSON@ -> 8080 }T
T{ S" port" LOGGED-JSON JSON-TYPE -> JSON-NUMBER }T
T{ S" user" LOGGED-JSON JSON$@ S" Ada Lovelace" STR= -> TRUE }T
T{ LOGGED-JSON FREE -> 0 }T
T{ LOGGED$ $@ DROP 9 S\" {\"time\":\"" STR= -> TRUE }T
T{ LOGGED$ $@ 31 /STRING S\" \"level\":\"WARN\",\"msg\":\"said \\\"hi\\\"\\tthen left\",\"port\":8080,\"user\":\"Ada Lovelace\"}\n" STR= -> TRUE }T
T{ S" " LOGGED$ $! S" " LOG-DEBUG LOGGED$ $@ NIP -> 0 }T
T{ -1 S" n" LOG-FIELD# S" " S" e" LOG-FIELD S" " LOG-ERROR LOGGED$ $@ 31 /STRING S\" \"level\":\"ERROR\",\"msg\":\"\",\"n\":-1,\"e\":\"\"}\n" STR= -> TRUE }T
T{ S" " LOGGED$ $! S" plain" LOG-INFO LOGGED$ $@ 31 /STRING S\" \"level\":\"INFO\",\"msg\":\"plain\"}\n" STR= -> TRUE }T
T{ S" " LOGGED$ $! 1 TO LOG-JSON S\" caf\xE9" LOG-INFO LOGGED$ $@ 31 /STRING S\" \"level\":\"INFO\",\"msg\":\"caf\xE9\"}\n" STR= -> TRUE }T
T{ FALSE TO LOG-JSON S" " LOGGED$ $! -> }T

PREVIOUS

TESTING LOG-FID

: LOGTEST-FILE ( -- addr u )  S" logtest.log" ;
: LOGTEST-WRITTEN ( -- addr u )  LOGTEST-FILE SLURP-FILE OVER >R UNSTAMPED R> FREE THROW ;

T{ LOGTEST-FILE W/O CREATE-FILE THROW TO LOG-FID S" one" LOG-INFO S" two" LOG-WARN -> }T
T{ LOGTEST-WRITTEN S\" INFO one\nWARN two\n" STR= -> TRUE }T
T{ LOG-FID CLOSE-FILE LOGGING TO LOG-FID -> 0 }T
T{ LOGTEST-FILE R/O OPEN-FILE THROW TO LOG-FID S" x" ' LOG-INFO CATCH NIP NIP LOG-FID CLOSE-FILE -> -37 0 }T
T{ S" x" ' LOG-INFO CATCH NIP NIP -> -37 }T
T{ STDIN TO LOG-FID S" x" ' LOG-INFO CATCH NIP NIP -> -37 }T
T{ S" x" LOG-DEBUG -> }T
T{ S" v" S" k" LOG-FIELD S" x" ' LOG-INFO CATCH NIP NIP LOGGING TO LOG-FID S" y" LOG-INFO LOGGED S\" INFO y\n" STR= -> -37 TRUE }T
T{ LOGTEST-WRITTEN S\" INFO one\nWARN two\n" STR= -> TRUE }T
T{ LOGTEST-FILE DELETE-FILE -> 0 }T

TESTING LOGGING IN TASKS

TASK SCRIBE  SCRIBE CONSTRUCT
TASK SCRIBE2  SCRIBE2 CONSTRUCT
: SCRIBBLE ( -- )  S" scribe" S" by" LOG-FIELD  PAUSE  S" from the task" LOG-INFO ;
: SCRIBBLES ( addr u -- )  3 1 DO  2DUP S" by" LOG-FIELD  I S" line" LOG-FIELD#  PAUSE  S" note" LOG-INFO  LOOP 2DROP ;
: SCRIBBLES-A ( -- )  S" a" SCRIBBLES ;
: SCRIBBLES-B ( -- )  S" b" SCRIBBLES ;
: LEAVE-FIELD ( -- )  S" stale" S" k" LOG-FIELD ;
: LOG-FRESH ( -- )  S" fresh" LOG-INFO ;

T{ ' SCRIBBLE SCRIBE START-TASK PAUSE  S" operator" S" by" LOG-FIELD  S" from the operator" LOG-INFO  PAUSE  LOGGED S\" INFO from the operator by=operator\nINFO from the task task=SCRIBE by=scribe\n" STR= -> TRUE }T
T{ ' SCRIBBLES-A SCRIBE START-TASK ' SCRIBBLES-B SCRIBE2 START-TASK PAUSE PAUSE PAUSE PAUSE  LOGGED S\" INFO note task=SCRIBE by=a line=1\nINFO note task=SCRIBE2 by=b line=1\nINFO note task=SCRIBE by=a line=2\nINFO note task=SCRIBE2 by=b line=2\n" STR= -> TRUE }T
T{ ' LEAVE-FIELD SCRIBE START-TASK PAUSE ' LOG-FRESH SCRIBE START-TASK PAUSE  LOGGED S\" INFO fresh task=SCRIBE\n" STR= -> TRUE }T
T{ S" mine" LOG-INFO LOGGED S\" INFO mine\n" STR= -> TRUE }T
CREATE SCRIBES  2 /TASK * ALLOT
SCRIBES CONSTRUCT  SCRIBES /TASK + CONSTRUCT
T{ ' LOG-FRESH SCRIBES START-TASK PAUSE  ' SCRIBBLE SCRIBES /TASK + START-TASK PAUSE PAUSE  LOGGED S\" INFO fresh task=LOG-FRESH\nINFO from the task task=SCRIBBLE by=scribe\n" STR= -> TRUE }T
T{ ' SCRIBBLE SCRIBES START-TASK PAUSE PAUSE  LOGGED S\" INFO from the task task=SCRIBBLE by=scribe\n" STR= -> TRUE }T
T{ TRUE TO LOG-JSON ' LOG-FRESH SCRIBE START-TASK PAUSE FALSE TO LOG-JSON  LOGGED$ $@ 31 /STRING S\" \"level\":\"INFO\",\"msg\":\"fresh\",\"task\":\"SCRIBE\"}\n" STR= S" " LOGGED$ $! -> TRUE }T

TESTING LOGFILE-EXECUTE

VARIABLE CAPTURED$
: CAPTURED ( -- addr u )  CAPTURED$ $@ UNSTAMPED  S" " CAPTURED$ $! ;
CAPTURED$ $>FILE VALUE CAPTURING
: GAUGES ( -- )  S" gauges read" LOG-INFO ;
: NESTED-GAUGES ( -- )  S" outer" LOG-INFO  LOGGING ['] GAUGES LOGFILE-EXECUTE  S" outer again" LOG-INFO ;
: GAUGES-THEN-FAIL ( -- )  GAUGES  7 THROW ;
: GAUGES-IN-TASK ( -- )  S" before" LOG-INFO  ['] LOG-FRESH SCRIBE START-TASK  SCRIBE JOIN  S" after" LOG-INFO ;

T{ CAPTURING ' GAUGES LOGFILE-EXECUTE  CAPTURED S\" INFO gauges read\n" STR=  LOGGED NIP -> TRUE 0 }T
T{ CAPTURING ' NESTED-GAUGES LOGFILE-EXECUTE  CAPTURED S\" INFO outer\nINFO outer again\n" STR=  LOGGED S\" INFO gauges read\n" STR= -> TRUE TRUE }T
T{ CAPTURING ' GAUGES-THEN-FAIL ' LOGFILE-EXECUTE CATCH NIP NIP  S" next" LOG-INFO  CAPTURED S\" INFO gauges read\n" STR=  LOGGED S\" INFO next\n" STR= -> 7 TRUE TRUE }T
T{ CAPTURING ' GAUGES-IN-TASK LOGFILE-EXECUTE  CAPTURED S\" INFO before\nINFO after\n" STR=  LOGGED S\" INFO fresh task=SCRIBE\n" STR= -> TRUE TRUE }T
T{ STDIN ' GAUGES ' LOGFILE-EXECUTE CATCH NIP NIP  LOGGED NIP -> -37 0 }T
T{ 12345 ' GAUGES ' LOGFILE-EXECUTE CATCH NIP NIP -> -37 }T
T{ CAPTURING 0 ' LOGFILE-EXECUTE CATCH NIP NIP -> -256 }T
T{ 1 ' LOGFILE-EXECUTE CATCH -> 1 -4 }T

STDERR TO LOG-FID
LOGGING CLOSE-FILE DROP
CAPTURING CLOSE-FILE DROP
LOGGED$ $FREE
CAPTURED$ $FREE
PLAIN$ $FREE

CR .( End of logging tests) CR

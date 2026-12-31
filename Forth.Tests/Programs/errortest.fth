REQUIRE tester.fth

TESTING STACK UNDERFLOW

T{ S" DROP" THROWN -> -4 }T
T{ S" DUP" THROWN -> -4 }T
T{ S" ?DUP" THROWN -> -4 }T
T{ S" >R" THROWN -> -4 }T
T{ S" ." THROWN -> -4 }T
T{ S" NEGATE" THROWN -> -4 }T
T{ S" 0=" THROWN -> -4 }T
T{ S" @" THROWN -> -4 }T
T{ S" EMIT" THROWN -> -4 }T
T{ S" ALLOT" THROWN -> -4 }T
T{ S" EXECUTE" THROWN -> -4 }T
T{ S" THROW" THROWN -> -4 }T
T{ S" CONSTANT X" THROWN -> -4 }T
T{ S" VALUE X" THROWN -> -4 }T
T{ S" BUFFER: X" THROWN -> -4 }T
T{ S" +FIELD X" THROWN -> -4 }T
T{ S" [IF]" THROWN -> -4 }T
T{ S" S>F" THROWN -> -4 }T
T{ S" #" THROWN -> -4 }T
T{ S" SET-ORDER" THROWN -> -4 }T
T{ : SETS-LOCAL 0 {: A :} TO A ; S" SETS-LOCAL" THROWN -> -4 }T
T{ 0 VALUE SOME-VALUE S" TO SOME-VALUE" THROWN -> -4 }T
T{ 0. 2VALUE SOME-PAIR S" TO SOME-PAIR" THROWN -> -4 }T
T{ DEFER SOME-DEFER S" IS SOME-DEFER" THROWN -> -4 }T
T{ : IF-ONLY IF THEN ; S" IF-ONLY" THROWN -> -4 }T
T{ : UNTIL-ONLY BEGIN UNTIL ; S" UNTIL-ONLY" THROWN -> -4 }T
T{ : CASE-ONLY CASE ENDCASE ; S" CASE-ONLY" THROWN -> -4 }T
T{ : ABORTS-ONLY ABORT" no" ; S" ABORTS-ONLY" THROWN -> -4 }T

T{ : OF-ONLY CASE OF ENDOF ENDCASE ; S" 1 OF-ONLY" THROWN -> -4 }T
T{ : TWO-LOCALS {: A B :} ; S" 1 TWO-LOCALS" THROWN -> -4 }T
T{ S" FIELD: X" THROWN -> -4 }T
T{ S" ' DROP FORTH-WORDLIST TRAVERSE-WORDLIST" THROWN -> -4 }T
T{ S" ARG" THROWN -> -4 }T
T{ S" RANDOM" THROWN -> -4 }T
T{ S" TIMER" THROWN -> -4 }T

T{ S" 1 +" THROWN -> -4 }T
T{ S" 1 SWAP" THROWN -> -4 }T
T{ S" 1 =" THROWN -> -4 }T
T{ S" 1 /" THROWN -> -4 }T
T{ S" 1 !" THROWN -> -4 }T
T{ S" 1 TYPE" THROWN -> -4 }T
T{ S" 1 .R" THROWN -> -4 }T
T{ S" 1 2>R" THROWN -> -4 }T
T{ S" 1 #>" THROWN -> -4 }T
T{ S" 1 D." THROWN -> -4 }T
T{ S" 1 D+" THROWN -> -4 }T
T{ S" 1 2CONSTANT X" THROWN -> -4 }T
T{ S" 1 2VALUE X" THROWN -> -4 }T
T{ S" 1 PAD 2!" THROWN -> -4 }T
T{ S" 1 THRU" THROWN -> -4 }T
T{ S" 1E 1 REPRESENT" THROWN -> -4 }T
T{ S" 1 D>F" THROWN -> -4 }T
T{ S" 1 AT-XY" THROWN -> -4 }T
T{ S" 1 RESIZE" THROWN -> -4 }T
T{ S" 1 END-STRUCTURE" THROWN -> -4 }T
T{ S" 1 TRAVERSE-WORDLIST" THROWN -> -4 }T
T{ S" 1 FIND-NAME" THROWN -> -4 }T
T{ S" 1 GETENV" THROWN -> -4 }T
T{ S" 1 SYSTEM" THROWN -> -4 }T
T{ S" 1 SH-GET" THROWN -> -4 }T
T{ S" 1 2 OPEN-PIPE" THROWN -> -4 }T
T{ S" CLOSE-PIPE" THROWN -> -4 }T
T{ S" (BYE)" THROWN -> -4 }T
T{ S" 1 SLURP-FILE" THROWN -> -4 }T
T{ S" 1 2 3 SPIT-FILE" THROWN -> -4 }T
T{ S" SLURP-FID" THROWN -> -4 }T
T{ S" 1 EACH-LINE" THROWN -> -4 }T
T{ S" 1 GET-DIR" THROWN -> -4 }T
T{ S" 1 SET-DIR" THROWN -> -4 }T
T{ S" 1 OPEN-DIR" THROWN -> -4 }T
T{ S" 1 2 READ-DIR" THROWN -> -4 }T
T{ S" CLOSE-DIR" THROWN -> -4 }T
T{ S" 1 MAKE-DIR" THROWN -> -4 }T
T{ S" 1 DELETE-DIR" THROWN -> -4 }T
T{ S" 1 FILE-EXISTS?" THROWN -> -4 }T
T{ S" 1 DIR-EXISTS?" THROWN -> -4 }T
T{ S" 1 2 3 FILENAME-MATCH?" THROWN -> -4 }T
T{ S" 1 2 GLOB" THROWN -> -4 }T
T{ : DO-ONLY DO LOOP ; S" 1 DO-ONLY" THROWN -> -4 }T
T{ : ?DO-ONLY ?DO LOOP ; S" 1 ?DO-ONLY" THROWN -> -4 }T
T{ : +LOOP-ONLY 1 0 DO +LOOP ; S" +LOOP-ONLY" THROWN -> -4 }T
T{ S" 1 2 WITHIN" THROWN -> -4 }T
T{ S" 1 2 ROT" THROWN -> -4 }T
T{ S" 1 2 D.R" THROWN -> -4 }T
T{ S" 1 2 MOVE" THROWN -> -4 }T
T{ S" 1 2 FILL" THROWN -> -4 }T
T{ S" 1 2 */" THROWN -> -4 }T
T{ S" 1 2 CLAMP" THROWN -> -4 }T
T{ S" 1 2 UNESCAPE" THROWN -> -4 }T
T{ S" 1 2 SEARCH-WORDLIST" THROWN -> -4 }T
T{ S" 1 2 FIND-NAME-IN" THROWN -> -4 }T
T{ S" 1 2 OPEN-FILE" THROWN -> -4 }T
T{ S" 1 2 READ-FILE" THROWN -> -4 }T
T{ S" 1 2 REPOSITION-FILE" THROWN -> -4 }T
T{ S" 1 2 XC!+?" THROWN -> -4 }T
T{ S" 1 2 3 2SWAP" THROWN -> -4 }T
T{ S" 1 2 3 COMPARE" THROWN -> -4 }T
T{ S" 1 2 3 >NUMBER" THROWN -> -4 }T
T{ S" 1 2 3 4 5 2ROT" THROWN -> -4 }T
T{ S" 1 2 5 PICK" THROWN -> -4 }T
T{ S" 1 2 5 ROLL" THROWN -> -4 }T
T{ S" 1 2 5 N>R" THROWN -> -4 }T
T{ S" 1 2 5 SET-ORDER" THROWN -> -4 }T
T{ S" 1 2 5 RESTORE-INPUT" THROWN -> -4 }T

TESTING FLOAT STACK UNDERFLOW

T{ S" FDROP" THROWN S" F." THROWN S" FNEGATE" THROWN S" F>S" THROWN -> -45 -45 -45 -45 }T
T{ S" F0=" THROWN S" PAD F!" THROWN S" FCONSTANT X" THROWN S" FVALUE X" THROWN -> -45 -45 -45 -45 }T
T{ S" PAD 5 REPRESENT" THROWN -> -45 }T
T{ 0E FVALUE SOME-FLOAT S" TO SOME-FLOAT" THROWN -> -45 }T
T{ S" 1E F+" THROWN S" 1E FSWAP" THROWN S" 1E F<" THROWN -> -45 -45 -45 }T
T{ S" 1E 2E FROT" THROWN S" 1E 2E F~" THROWN -> -45 -45 }T

TESTING RETURN STACK UNDERFLOW

T{ : POPS R> ; S" POPS" THROWN -> -6 }T
T{ : POPS-2 2R> ; S" POPS-2" THROWN -> -6 }T
T{ : POPS-N NR> ; S" POPS-N" THROWN -> -6 }T

TESTING INVALID ADDRESSES

T{ S" -1 @" THROWN S" 1 -1 !" THROWN S" -1 COUNT" THROWN S" -1 F@" THROWN -> -9 -9 -9 -9 }T
T{ S" HERE 1 CELLS + @" THROWN -> -9 }T
T{ S" 1. -1 2!" THROWN S" -1 2@" THROWN -> -9 -9 }T
T{ S" -1 5 TYPE" THROWN S" PAD -1 TYPE" THROWN S" HERE 5 TYPE" THROWN -> -9 -9 -9 }T
T{ S" -1 PAD 5 MOVE" THROWN S" PAD -1 5 MOVE" THROWN -> -9 -9 }T
T{ S" -1 5 0 FILL" THROWN S" -1 5 DUMP" THROWN -> -9 -9 }T
T{ S" PAD 5 -1 5 COMPARE" THROWN S" -1 5 PAD 5 COMPARE" THROWN -> -9 -9 }T
T{ S" 1E -1 5 REPRESENT" THROWN S" -1 5 ACCEPT" THROWN -> -9 -9 }T
T{ S" -1 5 R/O OPEN-FILE" THROWN S" -1 5 1 READ-FILE" THROWN -> -9 -9 }T
T{ S" -1 5 PAD UNESCAPE" THROWN S" PAD 5 -1 UNESCAPE" THROWN -> -9 -9 }T
T{ S" -1 5 FORTH-WORDLIST SEARCH-WORDLIST" THROWN S" -1 5 END-STRUCTURE" THROWN -> -9 -9 }T
T{ -5 PAD ! S" PAD FIND" THROWN -> -9 }T
T{ S" 0. -1 5 >NUMBER" THROWN S" 1 -1 5 XC!+?" THROWN -> -9 -9 }T
T{ 10 ALLOCATE THROW CONSTANT FREED FREED FREE -> 0 }T
T{ S" FREED @" THROWN -> -9 }T
T{ 10 ALLOCATE THROW CONSTANT SMALL S" SMALL 10 + @" THROWN -> -9 }T

TESTING DIVISION BY ZERO

T{ S" 1 0 /" THROWN S" 1 0 MOD" THROWN S" 1 0 /MOD" THROWN -> -10 -10 -10 }T
T{ S" 1 1 0 */" THROWN S" 1 1 0 */MOD" THROWN -> -10 -10 }T
T{ S" 1. 0 FM/MOD" THROWN S" 1. 0 SM/REM" THROWN S" 1. 0 UM/MOD" THROWN S" 1. 1 0 M*/" THROWN -> -10 -10 -10 -10 }T

TESTING RESULTS OUT OF RANGE

T{ S" 0 1 1 UM/MOD" THROWN S" 0 1 1 SM/REM" THROWN S" 0 1 1 FM/MOD" THROWN -> -11 -11 -11 }T
T{ S" -1 9223372036854775807 2 1 M*/" THROWN -> -11 }T

TESTING UNDEFINED WORDS

T{ S" NO-SUCH-WORD" THROWN S" ' NO-SUCH-WORD" THROWN S" 5 TO NO-SUCH-WORD" THROWN -> -13 -13 -13 }T
T{ S" SEE NO-SUCH-WORD" THROWN S" SYNONYM X NO-SUCH-WORD" THROWN -> -13 -13 }T
T{ S" DBG NO-SUCH-WORD" THROWN -> -13 }T
T{ S" 12X" THROWN S" 1.5X" THROWN S" 2 BASE ! 12" THROWN DECIMAL -> -13 -13 -13 }T

TESTING COMPILE-ONLY WORDS

T{ S" IF" THROWN S" ;" THROWN S" DO" THROWN S" [CHAR] A" THROWN -> -14 -14 -14 -14 }T
T{ S" ['] DUP" THROWN S" POSTPONE DUP" THROWN S" 1 LITERAL" THROWN S" RECURSE" THROWN -> -14 -14 -14 -14 }T
T{ S" LOCALS| A |" THROWN S" {: A :}" THROWN S" EXIT" THROWN S" DOES>" THROWN -> -14 -14 -14 -14 }T
T{ S" ' DUP COMPILE," THROWN S" 0 CS-PICK" THROWN S" 0 CS-ROLL" THROWN -> -14 -14 -14 }T
T{ S" [:" THROWN S" ;]" THROWN -> -14 -14 }T

TESTING MISSING NAMES

T{ S" :" THROWN S" CREATE" THROWN S" VARIABLE" THROWN S" '" THROWN -> -16 -16 -16 -16 }T
T{ S" CHAR" THROWN S" TO" THROWN S" [DEFINED]" THROWN S" INCLUDE" THROWN S" REQUIRE" THROWN -> -16 -16 -16 -16 -16 }T
T{ S" DBG" THROWN -> -16 }T

TESTING STRINGS THAT ARE TOO LONG

: 300-HOLDS ( -- )  300 0 DO BL HOLD LOOP ;
CREATE LONG-TEXT 300 ALLOT
LONG-TEXT 300 CHAR x FILL
S" BL WORD " LONG-TEXT SWAP MOVE

T{ S" <# 300-HOLDS #>" THROWN -> -17 }T
T{ LONG-TEXT 300 THROWN -> -18 }T

TESTING INVALID ARGUMENTS

T{ S" -1 PICK" THROWN S" -1 ROLL" THROWN -> -24 -24 }T
T{ S" 1 64 LSHIFT" THROWN S" 1 -1 RSHIFT" THROWN -> -24 -24 }T
T{ S" -1 EMIT" THROWN S" 55296 EMIT" THROWN S" 1114112 EMIT" THROWN -> -24 -24 -24 }T
T{ S" 1 2 0 CLAMP" THROWN -> -24 }T
T{ S" -1 0 AT-XY" THROWN S" 0 -1 AT-XY" THROWN -> -24 -24 }T
T{ S" -1 PARSE" THROWN S" -1 WORD" THROWN -> -24 -24 }T
T{ S" 99999 SET-CURRENT" THROWN S" 99999 1 SET-ORDER" THROWN S" PAD 1 99999 SEARCH-WORDLIST" THROWN -> -24 -24 -24 }T
T{ -1 PAD ! S" PAD 1 TYPE" THROWN -> -24 }T

T{ S" ' DROP 99999 TRAVERSE-WORDLIST" THROWN S" PAD 1 99999 FIND-NAME-IN" THROWN -> -24 -24 }T
T{ S" <# -1 HOLD" THROWN S" <# PAD 1 HOLDS" THROWN -> -24 -24 }T

TESTING INVALID BASE

: BASED ( i*x xt base -- j*x n )  BASE ! CATCH DECIMAL ;

T{ 5 ' . 1 BASED NIP -> -24 }T
T{ 5 ' . 37 BASED NIP -> -24 }T
T{ 5 ' . -1 BASED NIP -> -24 }T
T{ 0. ' # 99 BASED NIP NIP -> -24 }T
T{ 0. ' D. 99 BASED NIP NIP -> -24 }T
T{ 0. PAD 1 ' >NUMBER 99 BASED >R 2DROP 2DROP R> -> -24 }T
T{ PAD 1 ' DUMP 99 BASED NIP NIP -> -24 }T
T{ ' .S 99 BASED -> -24 }T

TESTING WORDS OF THE WRONG KIND

T{ S" ' DUP >BODY" THROWN -> -31 }T
T{ S" DBG DUP" THROWN S" DBG BASE" THROWN -> -32 -32 }T
T{ S" 5 TO DUP" THROWN S" ' DUP IS DUP" THROWN S" ACTION-OF DUP" THROWN -> -32 -32 -32 }T
T{ S" ' DUP ' DUP DEFER!" THROWN S" ' DUP DEFER@" THROWN -> -32 -32 }T
T{ DEFER NOTHING-YET S" NOTHING-YET" THROWN -> -258 }T
T{ S" 0 EXECUTE" THROWN S" -1 EXECUTE" THROWN S" 999999 EXECUTE" THROWN -> -256 -256 -256 }T
T{ S" : IF ;" THROWN S" VARIABLE ;" THROWN -> -257 -257 }T

T{ S" 999999 FORTH-WORDLIST TRAVERSE-WORDLIST" THROWN -> -256 }T
T{ : DOES-CONSTANT CONSTANT DOES> @ ; S" 5 DOES-CONSTANT X" THROWN -> -31 }T

TESTING MISSING LOOPS

T{ : NO-LOOP 2 0 DO UNLOOP LOOP ; S" NO-LOOP" THROWN -> -26 }T
T{ : NO-+LOOP 2 0 DO UNLOOP 1 +LOOP ; S" NO-+LOOP" THROWN -> -26 }T
T{ : NO-LEAVE 2 0 DO UNLOOP LEAVE LOOP ; S" NO-LEAVE" THROWN -> -26 }T
T{ : NO-UNLOOP 2 0 DO UNLOOP UNLOOP LOOP ; S" NO-UNLOOP" THROWN -> -26 }T
T{ : NO-I 2 0 DO UNLOOP I LOOP ; S" NO-I" THROWN -> -26 }T
T{ : NO-J 2 0 DO 2 0 DO UNLOOP J LOOP LOOP ; S" NO-J" THROWN -> -26 }T

TESTING EMPTY SEARCH ORDER

: SEARCHLESS 0 SET-ORDER ['] ALSO CATCH ONLY ;
: UNSEARCHED 0 SET-ORDER ['] PREVIOUS CATCH ONLY ;

T{ SEARCHLESS -> -50 }T
T{ UNSEARCHED -> -50 }T

TESTING INVALID ESCAPES

T{ S\" S\\\q \\j\q" THROWN -> -259 }T
T{ S\" S\\\q \\x4\q" THROWN -> -259 }T
T{ S\" S\\\q \\xZZ\q" THROWN -> -259 }T

TESTING CATCH

: LEAVES-MORE 1 2 3 4 THROW ;
: LEAVES-LESS 2DROP 4 THROW ;
: LEAVES-FLOATS 1E 2E 4 THROW ;
: LEAVES-RETURNS 1 >R 2 >R 4 THROW ;
: LEAVES-LOOP 10 0 DO 4 THROW LOOP ;
: IN-LOOP 3 0 DO ['] LEAVES-LOOP CATCH DROP I LOOP ;
: KEEPS-RETURNS 9 >R ['] LEAVES-RETURNS CATCH R> ;

T{ ' LEAVES-MORE CATCH -> 4 }T
T{ 1 2 ' LEAVES-LESS CATCH NIP NIP DEPTH -> 4 1 }T
T{ 5E ' LEAVES-FLOATS CATCH -> 4 5E }T
T{ KEEPS-RETURNS -> 4 9 }T
T{ IN-LOOP -> 0 1 2 }T

TESTING THROW

: RETHROWS ['] LEAVES-MORE CATCH 1+ THROW ;
: THROWS-NOTHING 0 THROW 7 ;

T{ ' RETHROWS CATCH -> 5 }T
T{ ' THROWS-NOTHING CATCH -> 7 0 }T
T{ S" 1234 THROW" THROWN -> 1234 }T
T{ S" ABORT" THROWN -> -1 }T
T{ : STOPS ABORT" Stopped" ; S" TRUE STOPS" THROWN -> -2 }T
T{ S" FALSE STOPS" THROWN -> 0 }T

TESTING EXCEPTION

S" First problem." EXCEPTION CONSTANT FIRST-PROBLEM
S" Second problem." EXCEPTION CONSTANT SECOND-PROBLEM
: PROBLEM ( n -- )  THROW ;

T{ FIRST-PROBLEM -2048 > SECOND-PROBLEM FIRST-PROBLEM - -> FALSE -1 }T
T{ FIRST-PROBLEM ' PROBLEM CATCH NIP SECOND-PROBLEM ' PROBLEM CATCH NIP -> FIRST-PROBLEM SECOND-PROBLEM }T
T{ S" " EXCEPTION SECOND-PROBLEM - -> -1 }T
T{ ' EXCEPTION CATCH -> -4 }T

TESTING ERROR$ ERROR-LOCATION THROW$

: WIND-ERROR ( -- )  -24 S" Requires a wind speed." THROW$ ;
: GAUGE ( -- )  WIND-ERROR ;
: READ-GAUGE ( -- )  S" no-such-gauge.json" SLURP-FILE 2DROP ;
: CALIBRATE ( -- )  ['] READ-GAUGE CATCH ?DUP IF S" Unable to calibrate." THROW$ THEN ;
: RECALIBRATE ( -- )  ['] CALIBRATE CATCH ?DUP IF S" Unable to start" THROW$ THEN ;
: KEEPS-MESSAGE ( -- )  ['] READ-GAUGE CATCH ?DUP IF S" " THROW$ THEN ;
: NEW-CODE ( -- )  ['] READ-GAUGE CATCH IF 7 S" Gauge seven failed." THROW$ THEN ;
: REWORDS-LATER ( -- )  ['] READ-GAUGE CATCH DROP  -38 S" Too late." THROW$ ;
S" Too windy." EXCEPTION CONSTANT TOO-WINDY
: PLACED? ( addr1 u1 addr2 u2 addr3 u3 -- flag )  2>R  2OVER 2SWAP STRING-PREFIX?  -ROT 2R> STRING-SUFFIX? AND ;

T{ ' GAUGE CATCH -> -24 }T
T{ -24 ERROR$ S" Requires a wind speed." STR= -> TRUE }T
T{ -24 ERROR-LOCATION S" WIND-ERROR (" S" errortest.fth:292:53)" PLACED? -> TRUE }T
T{ ' CALIBRATE CATCH -> -38 }T
T{ -38 ERROR$ S" Unable to calibrate: File not found: no-such-gauge.json" STR= -> TRUE }T
T{ -38 ERROR-LOCATION S" READ-GAUGE (" S" errortest.fth:294:45)" PLACED? -> TRUE }T
T{ ' RECALIBRATE CATCH -38 ERROR$ S" Unable to start: Unable to calibrate: File not found: no-such-gauge.json" STR= -> -38 TRUE }T
T{ ' KEEPS-MESSAGE CATCH -38 ERROR$ S" File not found: no-such-gauge.json" STR= -> -38 TRUE }T
T{ ' NEW-CODE CATCH 7 ERROR$ S" Gauge seven failed." STR= -> 7 TRUE }T
T{ 7 ERROR-LOCATION S" NEW-CODE (" S" errortest.fth:298:70)" PLACED? -> TRUE }T
T{ ' REWORDS-LATER CATCH -38 ERROR$ S" Too late: File not found: no-such-gauge.json" STR= -> -38 TRUE }T
T{ 5 0 S" Unused" THROW$ -> 5 }T
T{ 0 ERROR$ NIP -> 0 }T
T{ 12345 ERROR$ S" Uncaught exception 12345." STR= -> TRUE }T
T{ 12345 ERROR-LOCATION NIP -> 0 }T
T{ TOO-WINDY ERROR$ S" Too windy." STR= -> TRUE }T
T{ TOO-WINDY S" " ' THROW$ CATCH NIP NIP NIP TOO-WINDY ERROR$ S" Too windy." STR= -> TOO-WINDY TRUE }T
T{ S\" 99 S\" Thrown outside a definition.\" THROW$" THROWN 99 ERROR$ S" Thrown outside a definition." STR= -> 99 TRUE }T
T{ S" no-such-gauge.json" ' SLURP-FILE CATCH NIP NIP -38 ERROR-LOCATION S" " S" errortest.fth:321:40" PLACED? -> -38 TRUE }T
T{ 1 -1 3 ' THROW$ CATCH NIP NIP NIP -> -9 }T
T{ 1 ' THROW$ CATCH -> 1 -4 }T

TASK GAUGE-TASK  GAUGE-TASK CONSTRUCT

T{ ' GAUGE GAUGE-TASK START-TASK  GAUGE-TASK ' JOIN CATCH NIP -> -24 }T
T{ -24 ERROR$ S" Requires a wind speed." STR= -> TRUE }T
T{ -24 ERROR-LOCATION S" WIND-ERROR (" S" errortest.fth:292:53) in task GAUGE-TASK" PLACED? -> TRUE }T

TESTING THROW and THROW$ again in the definition that caught the error

: NO-BIRD ( -- )  -24 S" Requires a bird's name." THROW$ ;
: NO-NUMBER ( -- )  -24 THROW ;
: NO-WING ( -- )  -24 S" Requires a wingspan." THROW$ ;
: ANSWERS? ( xt addr u -- flag )  2>R CATCH ?DUP IF ERROR$ ELSE S" " THEN 2R> STR= ;
: SIGHTINGS ( -- flag1 flag2 flag3 )
    ['] NO-BIRD S" Requires a bird's name." ANSWERS?
    ['] NO-NUMBER S" Invalid numeric argument." ANSWERS?
    ['] NO-WING S" Requires a wingspan." ANSWERS? ;
: HUSHED ( -- )  ['] NO-BIRD CATCH DROP ;
: HUSHED-THEN-NAMED ( -- )  HUSHED  NO-NUMBER ;
: HUSHED-THEN-THROWN ( -- )  HUSHED  -24 THROW ;
: HUSHED-THEN-REWORDED ( -- )  HUSHED  -24 S" Requires a wingspan." THROW$ ;
: PASSES-ON ( -- )  ['] NO-BIRD CATCH ?DUP IF THROW THEN ;
: RELAYS ( -- )  ['] PASSES-ON CATCH ?DUP IF S" Unable to log the sighting." THROW$ THEN ;
: TIDY ( -- )  ;
: TIDIES ( -- )  ['] TIDY CATCH DROP ;
: TIDIES-BADLY ( -- )  ['] NO-WING CATCH DROP ;
: TIDIED ( -- )  ['] NO-BIRD CATCH ?DUP IF  TIDIES  S" Unable to log the sighting." THROW$  THEN ;
: TIDIED-BADLY ( -- )  ['] NO-BIRD CATCH ?DUP IF  TIDIES-BADLY  S" Unable to log the sighting." THROW$  THEN ;
: CATCHES-AGAIN ( -- )  ['] NO-BIRD CATCH DROP  ['] TIDY CATCH DROP  -24 S" Requires a wingspan." THROW$ ;
: TRY ( xt -- n )  CATCH ;
: TRIES ( -- )  ['] NO-BIRD TRY ?DUP IF S" Unable to log the sighting." THROW$ THEN ;
: TRIES-QUOTED ( -- )  [: ['] NO-BIRD CATCH ;] EXECUTE ?DUP IF S" Unable to log the sighting." THROW$ THEN ;
: QUOTED-CAUSE ( -- addr u )  [: ['] NO-BIRD CATCH ;] EXECUTE ERROR$ ;
: RECORD ( -- )  ['] NO-WING CATCH ?DUP IF S" Unable to record" THROW$ THEN ;
: RECORDS ( n -- )  0 ?DO  ['] RECORD CATCH DROP  LOOP ;
CREATE SPANS  3 FLOATS ALLOT  1E SPANS F!  2E SPANS FLOAT+ F!  3E SPANS 2 FLOATS + F!
: MEASURED ( -- )  ['] NO-BIRD CATCH DROP  SPANS 3 100.5E FPERCENTILE FDROP ;
: EXECUTES-THROW ( -- )  ['] NO-BIRD CATCH ['] THROW EXECUTE ;

T{ SIGHTINGS -> TRUE TRUE TRUE }T
T{ ' HUSHED-THEN-NAMED CATCH -24 ERROR$ S" Invalid numeric argument." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" NO-NUMBER (" S" errortest.fth:334:25)" PLACED? -> TRUE }T
T{ ' HUSHED-THEN-THROWN CATCH -24 ERROR$ S" Invalid numeric argument." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" HUSHED-THEN-THROWN (" S" errortest.fth:343:42)" PLACED? -> TRUE }T
T{ ' HUSHED-THEN-REWORDED CATCH -24 ERROR$ S" Requires a wingspan." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" HUSHED-THEN-REWORDED (" S" errortest.fth:344:69)" PLACED? -> TRUE }T
T{ ' PASSES-ON CATCH -24 ERROR$ S" Requires a bird's name." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" NO-BIRD (" S" errortest.fth:333:51)" PLACED? -> TRUE }T
T{ ' RELAYS CATCH -24 ERROR$ S" Unable to log the sighting: Requires a bird's name." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" NO-BIRD (" S" errortest.fth:333:51)" PLACED? -> TRUE }T
T{ ' TIDIED CATCH -24 ERROR$ S" Unable to log the sighting: Requires a bird's name." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" NO-BIRD (" S" errortest.fth:333:51)" PLACED? -> TRUE }T
T{ ' TIDIED-BADLY CATCH -24 ERROR$ S" Unable to log the sighting: Requires a bird's name." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" NO-BIRD (" S" errortest.fth:333:51)" PLACED? -> TRUE }T
T{ ' CATCHES-AGAIN CATCH -24 ERROR$ S" Requires a wingspan." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" CATCHES-AGAIN (" S" errortest.fth:352:99)" PLACED? -> TRUE }T
T{ ' TRIES CATCH -24 ERROR$ S" Unable to log the sighting." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" TRIES (" S" errortest.fth:354:73)" PLACED? -> TRUE }T
T{ ' TRIES-QUOTED CATCH -24 ERROR$ S" Unable to log the sighting." STR= -> -24 TRUE }T
T{ -24 ERROR-LOCATION S" TRIES-QUOTED (" S" errortest.fth:355:96)" PLACED? -> TRUE }T
T{ QUOTED-CAUSE S" Requires a bird's name." STR= -> TRUE }T
T{ 1000 RECORDS -24 ERROR$ S" Unable to record: Requires a wingspan." STR= -> TRUE }T
T{ -24 ERROR-LOCATION S" NO-WING (" S" errortest.fth:335:48)" PLACED? -> TRUE }T
T{ ' MEASURED CATCH -24 ERROR$ S" Requires a percentage from 0 to 100, not 100.5." STR= -> -24 TRUE }T
T{ ' NO-BIRD CATCH ' NO-NUMBER CATCH -24 ERROR$ S" Invalid numeric argument." STR= -> -24 -24 TRUE }T
T{ ' EXECUTES-THROW CATCH -24 ERROR$ S" Requires a bird's name." STR= -> -24 TRUE }T

TESTING THROW with the ior of a word that failed in the definition or in one it called, and THROW$ without it

: OPENS ( -- )  S" no-such-bird.txt" R/O OPEN-FILE THROW  DROP ;
: OPENS-REWORDED ( -- )  S" no-such-bird.txt" R/O OPEN-FILE  S" Unable to open the list." THROW$  DROP ;
: OPEN-MISSING ( -- fileid ior )  S" no-such-bird.txt" R/O OPEN-FILE ;
: OPENS-ELSEWHERE ( -- )  OPEN-MISSING NIP THROW ;
: OPENS-THEN-CATCHES ( -- )  S" no-such-bird.txt" R/O OPEN-FILE NIP  ['] TIDY CATCH DROP  THROW ;
: OPENS-TWICE ( -- )  S" no-such-bird.txt" R/O OPEN-FILE 2DROP  S" no-such-nest.txt" R/O OPEN-FILE NIP THROW ;
: CAUGHT-THEN-OPENS ( -- )  ['] NO-BIRD CATCH  S" no-such-bird.txt" R/O OPEN-FILE 2DROP  THROW ;
: OPENS-THEN-CAUGHT ( -- )  S" no-such-bird.txt" R/O OPEN-FILE NIP  ['] NO-NUMBER CATCH  THROW  THROW ;
: MISSES-THEN-REWORDS ( -- )  ['] OPENS CATCH  S" no-such-nest.txt" R/O OPEN-FILE 2DROP  S" Unable to find the birds." THROW$ ;
: READS-BADLY ( -- )
    S" 6f6b0a636166e90a" HEX> S>FILE UTF8 STRICT OPEN-TEXT THROW >R
    PAD 80 R@ READ-LINE THROW 2DROP  PAD 80 R@ READ-LINE THROW 2DROP  RDROP ;
: READS-CLOSED ( -- )  S" x" S>FILE DUP CLOSE-FILE THROW  PAD 1 ROT READ-FILE THROW DROP ;
MEMORY-SYSTEM VALUE BIRD-FILES
: DELETES ( -- )  S" no-such-bird.txt" DELETE-FILE THROW ;

T{ ' OPENS CATCH -69 ERROR$ S" File not found: no-such-bird.txt" STR= -> -69 TRUE }T
T{ ' OPENS-REWORDED CATCH -69 ERROR$ S" Unable to open the list." STR= -> -69 TRUE }T
T{ ' OPENS-ELSEWHERE CATCH -69 ERROR$ S" File not found: no-such-bird.txt" STR= -> -69 TRUE }T
T{ ' OPENS-THEN-CATCHES CATCH -69 ERROR$ S" OPEN-FILE failed." STR= -> -69 TRUE }T
T{ ' OPENS-TWICE CATCH -69 ERROR$ S" File not found: no-such-nest.txt" STR= -> -69 TRUE }T
T{ ' CAUGHT-THEN-OPENS CATCH -24 ERROR$ S" Requires a bird's name." STR= -> -24 TRUE }T
T{ ' OPENS-THEN-CAUGHT CATCH -24 ERROR$ S" Invalid numeric argument." STR= -> -24 TRUE }T
T{ ' MISSES-THEN-REWORDS CATCH -69 ERROR$ S" Unable to find the birds: File not found: no-such-bird.txt" STR= -> -69 TRUE }T
T{ ' READS-BADLY CATCH -273 ERROR$ S" Requires UTF-8 under UTF8 STRICT, not a malformed character." STR= -> -273 TRUE }T
T{ ' READS-CLOSED CATCH -70 ERROR$ S" Requires an open file id, but file id " STRING-PREFIX? -> -70 TRUE }T
T{ BIRD-FILES ' DELETES ' FILE-SYSTEM-EXECUTE CATCH NIP NIP -64 ERROR$ S" File not found: no-such-bird.txt" STR= -> -64 TRUE }T
T{ BIRD-FILES FREE -> 0 }T

TESTING the reasons that iors keep, for THROW and ERROR$

MEMORY-SYSTEM VALUE NESTS
: STOCK ( -- )  S" Robin" S" robin.txt" SPIT-FILE  S" eggs" MAKE-DIR THROW  S" Blue" S" eggs/blue.txt" SPIT-FILE ;
NESTS ' STOCK FILE-SYSTEM-EXECUTE
: IN-NESTS ( xt -- n )  NESTS SWAP ['] FILE-SYSTEM-EXECUTE CATCH  DUP IF  NIP NIP  THEN ;
: SAYS? ( n addr u -- n flag )  2>R DUP ERROR$ 2R> STR= ;
: BEGINS? ( n addr u -- n flag )  2>R DUP ERROR$ 2R> STRING-PREFIX? ;
: CLOSED-FILE ( -- fileid )  S" x" S>FILE DUP CLOSE-FILE THROW ;
: WRITER-ONLY ( -- fileid )  S" robin.txt" W/O OPEN-FILE THROW ;
: READER-ONLY ( -- fileid )  S" robin.txt" R/O OPEN-FILE THROW ;

: DELETES-MISSING ( -- )  S" no-such-nest.txt" DELETE-FILE THROW ;
: DELETES-FOLDER ( -- )  S" eggs" DELETE-FILE THROW ;
: RENAMES-MISSING ( -- )  S" no-such-nest.txt" S" new.txt" RENAME-FILE THROW ;
: RENAMES-ONTO ( -- )  S" robin.txt" S" eggs" RENAME-FILE THROW ;
: REPLACES-MISSING ( -- )  S" no-such-nest.txt" S" robin.txt" REPLACE-FILE THROW ;
: STATUS-MISSING ( -- )  S" no-such-nest.txt" FILE-STATUS NIP THROW ;
: COPIES-MISSING ( -- )  S" no-such-nest.txt" S" copy.txt" COPY-FILE THROW ;
: MODIFIED-MISSING ( -- )  S" no-such-nest.txt" FILE-MODIFIED NIP THROW ;
: MODE-MISSING ( -- )  S" no-such-nest.txt" FILE-MODE NIP THROW ;
: SETS-MODE-MISSING ( -- )  420 S" no-such-nest.txt" SET-FILE-MODE THROW ;
: SETS-MODE-TOO-BIG ( -- )  99999 S" robin.txt" SET-FILE-MODE THROW ;
: OPENS-DIR-MISSING ( -- )  S" no-such-nest" OPEN-DIR NIP THROW ;
: OPENS-DIR-FILE ( -- )  S" robin.txt" OPEN-DIR NIP THROW ;
: MAKES-DIR-ON-FILE ( -- )  S" robin.txt" MAKE-DIR THROW ;
: DELETES-DIR-MISSING ( -- )  S" no-such-nest" DELETE-DIR THROW ;
: DELETES-DIR-FULL ( -- )  S" eggs" DELETE-DIR THROW ;
: DELETES-DIR-FILE ( -- )  S" robin.txt" DELETE-DIR THROW ;
: DELETES-TREE-MISSING ( -- )  S" no-such-nest" DELETE-TREE THROW ;
: VISITS ( addr u kind ior -- n )  NIP NIP NIP ;
: WALKS-MISSING ( -- )  S" no-such-nest" ['] VISITS EACH-PATH THROW ;
: WRITES-READER ( -- )  S" x" READER-ONLY WRITE-FILE THROW ;
: READS-WRITER ( -- )  PAD 1 WRITER-ONLY READ-FILE NIP THROW ;
: RESIZES-READER ( -- )  0. READER-ONLY RESIZE-FILE THROW ;
: WRITES-ROW-READER ( -- )  S" a" 1 READER-ONLY WRITE-ROW THROW ;
: COPIES-INTO-READER ( -- )  S" x" S>FILE READER-ONLY COPY-FID THROW ;

T{ ' DELETES-MISSING IN-NESTS S" File not found: no-such-nest.txt" SAYS? -> -64 TRUE }T
T{ ' DELETES-FOLDER IN-NESTS S" Requires a file, but eggs is a folder." SAYS? -> -64 TRUE }T
T{ ' RENAMES-MISSING IN-NESTS S" File not found: no-such-nest.txt" SAYS? -> -72 TRUE }T
T{ ' RENAMES-ONTO IN-NESTS S" Requires a new name, but there's already eggs." SAYS? -> -72 TRUE }T
T{ ' REPLACES-MISSING IN-NESTS S" File not found: no-such-nest.txt" SAYS? -> -307 TRUE }T
T{ ' STATUS-MISSING IN-NESTS S" File or folder not found: no-such-nest.txt" SAYS? -> -67 TRUE }T
T{ ' COPIES-MISSING IN-NESTS S" File not found: no-such-nest.txt" SAYS? -> -283 TRUE }T
T{ ' MODIFIED-MISSING IN-NESTS S" File not found: no-such-nest.txt" SAYS? -> -285 TRUE }T
T{ ' MODE-MISSING IN-NESTS S" File not found: no-such-nest.txt" SAYS? -> -286 TRUE }T
T{ ' SETS-MODE-MISSING IN-NESTS S" File not found: no-such-nest.txt" SAYS? -> -287 TRUE }T
T{ ' SETS-MODE-TOO-BIG IN-NESTS S" Requires permissions from 0 to 7777 in octal, not 99999." SAYS? -> -287 TRUE }T
T{ ' OPENS-DIR-MISSING IN-NESTS S" Folder not found: no-such-nest" SAYS? -> -263 TRUE }T
T{ ' OPENS-DIR-FILE IN-NESTS S" Requires a folder, but robin.txt is a file." SAYS? -> -263 TRUE }T
T{ ' MAKES-DIR-ON-FILE IN-NESTS S" Requires a folder, but robin.txt is a file." SAYS? -> -266 TRUE }T
T{ ' DELETES-DIR-MISSING IN-NESTS S" Folder not found: no-such-nest" SAYS? -> -267 TRUE }T
T{ ' DELETES-DIR-FULL IN-NESTS S" Requires an empty folder, but eggs has files or folders in it." SAYS? -> -267 TRUE }T
T{ ' DELETES-DIR-FILE IN-NESTS S" Requires a folder, but robin.txt is a file." SAYS? -> -267 TRUE }T
T{ ' DELETES-TREE-MISSING IN-NESTS S" Folder not found: no-such-nest" SAYS? -> -284 TRUE }T
T{ ' WALKS-MISSING IN-NESTS S" Folder not found: no-such-nest" SAYS? -> -263 TRUE }T
T{ ' WRITES-READER IN-NESTS S" Requires a file id that writes, but file id " BEGINS? -> -75 TRUE }T
T{ ' READS-WRITER IN-NESTS S" Requires a file id that reads, but file id " BEGINS? -> -70 TRUE }T
T{ ' RESIZES-READER IN-NESTS S" Requires a file id that writes, but file id " BEGINS? -> -74 TRUE }T
T{ ' WRITES-ROW-READER IN-NESTS S" Requires a file id that writes, but file id " BEGINS? -> -75 TRUE }T
T{ ' COPIES-INTO-READER IN-NESTS S" Requires a file id that writes, but file id " BEGINS? -> -290 TRUE }T

: CLOSES-TWICE ( -- )  CLOSED-FILE CLOSE-FILE THROW ;
: CLOSES-UNOPENED ( -- )  99999999 CLOSE-FILE THROW ;
: POSITION-UNOPENED ( -- )  99999999 FILE-POSITION NIP NIP THROW ;
: POSITION-OF-STDIN ( -- )  STDIN FILE-POSITION NIP NIP THROW ;
: SIZE-OF-STDIN ( -- )  STDIN FILE-SIZE NIP NIP THROW ;
: FLUSHES-UNOPENED ( -- )  99999999 FLUSH-FILE THROW ;
: SYNCS-UNOPENED ( -- )  99999999 SYNC-FILE THROW ;
: REPOSITIONS-NEGATIVE ( -- )  -1 S>D  S" x" S>FILE REPOSITION-FILE THROW ;
: REPOSITIONS-STDIN ( -- )  0. STDIN REPOSITION-FILE THROW ;
: READS-UNOPENED ( -- )  PAD 1 99999999 READ-FILE NIP THROW ;
: READS-STDOUT ( -- )  PAD 1 STDOUT READ-LINE NIP NIP THROW ;
: READS-TOO-FAR ( -- )  PAD 10 S" abc" S>FILE READ-EXACTLY NIP THROW ;
: WRITES-STDIN ( -- )  S" x" STDIN WRITE-LINE THROW ;
: COPIES-UNOPENED ( -- )  S" x" S>FILE 99999999 COPY-FID THROW ;
: INCLUDES-UNOPENED ( -- )  99999999 INCLUDE-FILE ;
: TEXT-OVER-STDIN ( -- )  STDIN UTF8 OPEN-TEXT NIP THROW ;
: TEXT-OVER-UNOPENED ( -- )  99999999 UTF8 OPEN-TEXT NIP THROW ;
: GUNZIPS-STDOUT ( -- )  STDOUT OPEN-GUNZIP NIP THROW ;
: GZIPS-STDOUT ( -- )  STDOUT OPEN-GZIP NIP THROW ;
: GZIPS-UNOPENED ( -- )  99999999 OPEN-GZIP NIP THROW ;
: SLURPS-UNOPENED ( -- addr u )  99999999 SLURP-FID ;
: READS-DIR-UNOPENED ( -- )  PAD 80 99999999 READ-DIR NIP NIP THROW ;
: CLOSES-DIR-UNOPENED ( -- )  99999999 CLOSE-DIR THROW ;
: SETS-DIR-MISSING ( -- )  S" no-such-nest" SET-DIR THROW ;
: REAL-PATH-MISSING ( -- )  S" no-such-nest.txt" REAL-PATH NIP NIP THROW ;
: FS-OPENS-NOTHING ( -- )  S" robin.txt" R/O 99999999 FS-OPEN NIP THROW ;
: FS-OPENS-WRITING ( -- )  S" robin.txt" W/O NESTS FS-OPEN NIP THROW ;
: FS-OPENS-MISSING ( -- )  S" no-such-nest.txt" R/O NESTS FS-OPEN NIP THROW ;
: FS-STATUS-MISSING ( -- )  S" no-such-nest.txt" NESTS FS-STATUS NIP THROW ;
: FS-DIR-MISSING ( -- )  S" no-such-nest" NESTS ['] 2DROP FS-DIR THROW ;

T{ ' CLOSES-TWICE CATCH S" Requires an open file id, but file id " BEGINS? -> -62 TRUE }T
T{ ' CLOSES-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -62 TRUE }T
T{ ' POSITION-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -65 TRUE }T
T{ ' POSITION-OF-STDIN CATCH S" Requires a file id with a position, but STDIN has none." SAYS? -> -65 TRUE }T
T{ ' SIZE-OF-STDIN CATCH S" Requires a file id with a size, but STDIN has none." SAYS? -> -66 TRUE }T
T{ ' FLUSHES-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -68 TRUE }T
T{ ' SYNCS-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -68 TRUE }T
T{ ' REPOSITIONS-NEGATIVE CATCH S" Requires a position from 0 to 9223372036854775807, not -1." SAYS? -> -73 TRUE }T
T{ ' REPOSITIONS-STDIN CATCH S" Requires a file id with a position, but STDIN has none." SAYS? -> -73 TRUE }T
T{ ' READS-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -70 TRUE }T
T{ ' READS-STDOUT CATCH S" Requires a file id that reads, but STDOUT only writes." SAYS? -> -71 TRUE }T
T{ ' READS-TOO-FAR CATCH S" Requires 10 characters, but the file ended after 3." SAYS? -> -39 TRUE }T
T{ ' WRITES-STDIN CATCH S" Requires a file id that writes, but STDIN only reads." SAYS? -> -76 TRUE }T
T{ ' COPIES-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -290 TRUE }T
T{ ' INCLUDES-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -37 TRUE }T
T{ ' TEXT-OVER-STDIN CATCH S" Requires a file id other than STDIN, STDOUT or STDERR, not STDIN." SAYS? -> -21 TRUE }T
T{ ' TEXT-OVER-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -37 TRUE }T
T{ ' GUNZIPS-STDOUT CATCH S" Requires a file id that reads, but STDOUT only writes." SAYS? -> -269 TRUE }T
T{ ' GZIPS-STDOUT CATCH S" Requires a file id other than STDIN, STDOUT or STDERR, not STDOUT." SAYS? -> -21 TRUE }T
T{ ' GZIPS-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -37 TRUE }T
T{ ' SLURPS-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -37 TRUE }T
T{ ' READS-DIR-UNOPENED CATCH S" Requires an open folder id, not folder id 99999999." SAYS? -> -264 TRUE }T
T{ ' CLOSES-DIR-UNOPENED CATCH S" Requires an open folder id, not folder id 99999999." SAYS? -> -265 TRUE }T
T{ ' SETS-DIR-MISSING CATCH S" Folder not found: no-such-nest" SAYS? -> -262 TRUE }T
T{ ' REAL-PATH-MISSING CATCH S" File or folder not found: no-such-nest.txt" SAYS? -> -67 TRUE }T
T{ ' FS-OPENS-NOTHING CATCH S" Requires a value of FILE-SYSTEM, not 99999999." SAYS? -> -269 TRUE }T
T{ ' FS-OPENS-WRITING CATCH S" Requires R/O, not " BEGINS? -> -69 TRUE }T
T{ ' FS-OPENS-MISSING CATCH S" File not found: no-such-nest.txt" SAYS? -> -69 TRUE }T
T{ ' FS-STATUS-MISSING CATCH S" File or folder not found: no-such-nest.txt" SAYS? -> -67 TRUE }T
T{ ' FS-DIR-MISSING CATCH S" Folder not found: no-such-nest" SAYS? -> -263 TRUE }T

: PIPES-BADLY ( -- )  S" true" 99 OPEN-PIPE NIP THROW ;
: STARTS-NOTHING ( -- )  S" no-such-nest-program" 1 R/O OPEN-PROGRAM NIP THROW ;
: STARTS-BADLY ( -- )  S" true" 1 99 OPEN-PROGRAM NIP THROW ;
: CLOSES-PIPE-OF-FILE ( -- )  S" x" S>FILE CLOSE-PIPE NIP THROW ;
: CLOSES-INPUT-OF-FILE ( -- )  S" x" S>FILE CLOSE-INPUT THROW ;
: STOPS-FILE ( -- )  S" x" S>FILE STOP-PROGRAM THROW ;
: ALLOCATES-TOO-MUCH ( -- )  -1 ALLOCATE NIP THROW ;
: FREES-PAD ( -- )  PAD FREE THROW ;
: FREES-STRING ( -- )  42 N>S DROP FREE THROW ;
: FREES-INSIDE-STRING ( -- )  42 N>S DROP 1+ FREE THROW ;
: FREES-TWICE ( -- )  10 ALLOCATE THROW  DUP FREE THROW  FREE THROW ;
: FREES-INSIDE ( -- )  10 ALLOCATE THROW >R  R@ 1+ FREE  R> FREE THROW  THROW ;
: FREES-LATER-PAD ( -- )  PAD FREE-LATER DROP ;
: SCOPES-FREE ( -- )  ['] FREES-LATER-PAD SCOPE-EXECUTE ;
: RESIZES-PAD ( -- )  PAD 10 RESIZE NIP THROW ;
: RESIZES-STRING ( -- )  42 N>S DROP 10 RESIZE NIP THROW ;
: RESIZES-NEGATIVE ( -- )  10 ALLOCATE THROW >R  R@ -1 RESIZE NIP  R> FREE THROW  THROW ;
: NATIVE-NEGATIVE ( -- )  -1 NATIVE-ALLOCATE NIP THROW ;
: BLOCK-ZERO ( -- )  0 BLOCK DROP ;
ALSO NET
: CLOSES-SOCKET-UNOPENED ( -- )  99999999 CLOSE-SOCKET ;
: READS-WITHIN-FILE ( -- )  PAD 1 100 S" x" S>FILE READ-WITHIN NIP THROW ;
PREVIOUS

T{ ' PIPES-BADLY CATCH S" Requires R/O or W/O, not 99." SAYS? -> -69 TRUE }T
T{ ' STARTS-NOTHING CATCH S" Unable to find no-such-nest-program in the folders that PATH names." SAYS? -> -291 TRUE }T
T{ ' STARTS-BADLY CATCH S" Requires R/O, W/O or R/W, not 99." SAYS? -> -69 TRUE }T
T{ ' CLOSES-PIPE-OF-FILE CATCH S" Requires a pipe from OPEN-PIPE or OPEN-PROGRAM, not file id " BEGINS? -> -62 TRUE }T
T{ ' CLOSES-INPUT-OF-FILE CATCH S" Requires a program's file id from OPEN-PROGRAM, not file id " BEGINS? -> -62 TRUE }T
T{ ' STOPS-FILE CATCH S" Requires a program's file id from OPEN-PROGRAM or OPEN-PIPE, not file id " BEGINS? -> -62 TRUE }T
T{ ' ALLOCATES-TOO-MUCH CATCH S" Requires a size from 0 to 16777216 cells, not -1." SAYS? -> -59 TRUE }T
T{ ' FREES-PAD CATCH S" Requires memory from ALLOCATE, not data space." SAYS? -> -60 TRUE }T
T{ ' FREES-STRING CATCH S" Requires memory from ALLOCATE, not memory from another word." SAYS? -> -60 TRUE }T
T{ ' FREES-INSIDE-STRING CATCH S" Requires memory from ALLOCATE, not memory from another word." SAYS? -> -60 TRUE }T
T{ ' FREES-TWICE CATCH S" Requires memory from ALLOCATE, but this was given back already." SAYS? -> -60 TRUE }T
T{ ' FREES-INSIDE CATCH S" Requires the address that ALLOCATE left, not one inside its memory." SAYS? -> -60 TRUE }T
T{ ' SCOPES-FREE CATCH S" Requires memory from ALLOCATE, not data space." SAYS? -> -60 TRUE }T
T{ ' RESIZES-PAD CATCH S" Requires memory from ALLOCATE, not data space." SAYS? -> -61 TRUE }T
T{ ' RESIZES-STRING CATCH S" Requires memory from ALLOCATE, not memory from another word." SAYS? -> -61 TRUE }T
T{ ' RESIZES-NEGATIVE CATCH S" Requires a size from 0 to 16777216 cells, not -1." SAYS? -> -61 TRUE }T
T{ ' NATIVE-NEGATIVE CATCH S" Requires a size of at least 0 bytes, not -1." SAYS? -> -59 TRUE }T
T{ ' BLOCK-ZERO CATCH S" Requires a block number from 1 to 2147483647, not 0." SAYS? -> -35 TRUE }T
T{ ' CLOSES-SOCKET-UNOPENED CATCH S" Requires an open file id, not file id 99999999." SAYS? -> -62 TRUE }T
T{ ' READS-WITHIN-FILE CATCH S" Requires a value of TIMED-READER, not file id " BEGINS? -> -269 TRUE }T

: LIMITS-WRITER ( -- )  STDOUT 5 OPEN-LIMIT NIP THROW ;
: LIMITS-WRITER-IN-SCOPE ( -- )  STDOUT 5 ['] DROP OPEN-LIMIT-EXECUTE ;
: SLICES-STDIN ( -- )  STDIN 0 3 OPEN-SLICE NIP THROW ;
: SLICES-TOO-FAR ( -- )  S" abc" S>FILE 2 10 OPEN-SLICE NIP THROW ;
: JOINS-WRITER ( -- )  STDIN STDOUT 2 OPEN-CONCAT NIP THROW ;
: TEES-BADLY ( -- )  STDIN STDIN OPEN-TEE NIP THROW ;
: FANS-TO-READER ( -- )  STDOUT STDIN 2 OPEN-FANOUT NIP THROW ;
: COUNTS-NOTHING ( -- )  99999999 PAD OPEN-COUNTING NIP THROW ;
: BUFFERS-READER ( -- )  STDIN OPEN-BUFFERED NIP THROW ;
: BUFFERS-FILE ( -- )  S" robin.txt" R/W OPEN-FILE THROW OPEN-BUFFERED NIP THROW ;
: COPIES-SHORT ( -- )  S" abc" S>FILE  S" copy.txt" W/O CREATE-FILE THROW  10 COPY-EXACTLY NIP THROW ;
: PIPES-TO-NOBODY ( -- )  16 MEMORY-PIPE SWAP CLOSE-FILE THROW  S" hi" ROT WRITE-FILE THROW ;
: BASE64-TO-READER ( -- )  STDIN OPEN-BASE64 NIP THROW ;
: HEX-TO-READER ( -- )  STDIN OPEN-HEX NIP THROW ;
: DAMAGED-GZIP ( -- fileid )  S" Robins and wrens" GZIP 12 - S>FILE OPEN-GUNZIP THROW ;
: READS-TWICE ( fileid -- )  >R  PAD 80 R@ READ-FILE THROW DROP  PAD 80 R> READ-FILE NIP THROW ;
: READS-DAMAGED ( -- )  DAMAGED-GZIP READS-TWICE ;
: READS-DAMAGED-JOINED ( -- )  DAMAGED-GZIP 1 OPEN-CONCAT THROW READS-TWICE ;
: READS-DAMAGED-JOINED-AGAIN ( -- )  DAMAGED-GZIP 1 OPEN-CONCAT THROW  1 OPEN-CONCAT THROW READS-TWICE ;

T{ ' LIMITS-WRITER CATCH S" Requires a value of READER, not STDOUT." SAYS? -> -269 TRUE }T
T{ ' LIMITS-WRITER-IN-SCOPE CATCH S" Requires a value of READER, not STDOUT." SAYS? -> -269 TRUE }T
T{ ' SLICES-STDIN CATCH S" Requires a value of READER and SEEKER, not STDIN." SAYS? -> -269 TRUE }T
T{ ' SLICES-TOO-FAR CATCH S" Requires 10 characters from position 2, but the file has 3." SAYS? -> -39 TRUE }T
T{ ' JOINS-WRITER CATCH S" Requires values of READER, not STDOUT." SAYS? -> -269 TRUE }T
T{ ' TEES-BADLY CATCH S" Requires a value of WRITER as fileid2, not STDIN." SAYS? -> -269 TRUE }T
T{ ' FANS-TO-READER CATCH S" Requires values of WRITER, not STDIN." SAYS? -> -269 TRUE }T
T{ ' COUNTS-NOTHING CATCH S" Requires a value of READER or WRITER, not file id 99999999." SAYS? -> -269 TRUE }T
T{ ' BUFFERS-READER CATCH S" Requires a value of WRITER, not STDIN." SAYS? -> -269 TRUE }T
T{ ' BUFFERS-FILE IN-NESTS S" Requires a file id that isn't a SEEKER, not file id " BEGINS? -> -21 TRUE }T
T{ ' COPIES-SHORT IN-NESTS S" Requires 10 characters, but the file ended after 3." SAYS? -> -39 TRUE }T
T{ ' PIPES-TO-NOBODY CATCH S" Requires the MEMORY-PIPE's reading end, but it's closed." SAYS? -> -76 TRUE }T
T{ ' BASE64-TO-READER CATCH S" Requires a value of WRITER, not STDIN." SAYS? -> -269 TRUE }T
T{ ' HEX-TO-READER CATCH S" Requires a value of WRITER, not STDIN." SAYS? -> -269 TRUE }T
T{ ' READS-DAMAGED CATCH S" Requires the rest of the compressed data, but it ends at byte " BEGINS? -> -39 TRUE }T
T{ ' READS-DAMAGED-JOINED CATCH S" Requires the rest of the compressed data, but it ends at byte " BEGINS? -> -39 TRUE }T
T{ ' READS-DAMAGED-JOINED-AGAIN CATCH S" Requires the rest of the compressed data, but it ends at byte " BEGINS? -> -39 TRUE }T

: OPEN-NEST ( -- fileid ior )  S" no-such-nest.txt" R/O OPEN-FILE ;
: OPEN-NEST-AGAIN ( -- fileid ior )  OPEN-NEST ;
: OPENS-TWO-DOWN ( -- )  OPEN-NEST-AGAIN THROW DROP ;
: OPEN-NEST-THEN-COUNT ( -- ior n )  OPEN-NEST NIP 1 ;
: OPENS-UNDER-A-COUNT ( -- )  OPEN-NEST-THEN-COUNT DROP THROW ;
: OPEN-SPOT ( n -- fileid ior )  S" Requires a spot from 1 to 9, not %d." FORMAT  0 -24 2SWAP IOR$ ;
: OPENS-SPOT ( -- )  12 OPEN-SPOT THROW DROP ;
: OPEN-QUIET ( -- fileid ior )  0 0 S" Never seen." IOR$ ;
: OPEN-PLAIN ( -- fileid ior )  0 -38 S" " IOR$ ;
: LEFT-REASON ( -- addr u )  OPEN-NEST NIP ERROR$ ;

T{ ' OPENS-TWO-DOWN CATCH S" File not found: no-such-nest.txt" SAYS? -> -69 TRUE }T
T{ ' OPENS-UNDER-A-COUNT CATCH S" OPEN-FILE failed." SAYS? -> -69 TRUE }T
T{ ' OPENS-SPOT CATCH S" Requires a spot from 1 to 9, not 12." SAYS? -> -24 TRUE }T
T{ OPEN-QUIET -> 0 0 }T
T{ OPEN-PLAIN NIP ERROR$ S" Non-existent file." STR= -> TRUE }T
T{ LEFT-REASON S" File not found: no-such-nest.txt" STR= -> TRUE }T

TASK SPOTTER  SPOTTER CONSTRUCT
TASK RINGER  RINGER CONSTRUCT
: SPOT ( -- )  ['] NO-BIRD CATCH  PAUSE  THROW ;
: WATCHES ( -- n1 flag1 n2 flag2 )
    ['] SPOT SPOTTER START-TASK  PAUSE
    ['] NO-NUMBER CATCH  -24 ERROR$ S" Invalid numeric argument." STR=
    SPOTTER ['] JOIN CATCH NIP  -24 ERROR$ S" Requires a bird's name." STR= ;
: RINGS ( -- )  PAUSE ;
: HANDS-OVER ( -- )  ['] NO-BIRD CATCH DROP  ['] RINGS RINGER START-TASK  RINGER JOIN ;
: AFTER-RINGING ( -- )  HANDS-OVER  NO-NUMBER ;

T{ WATCHES -> -24 TRUE -24 TRUE }T
T{ ' AFTER-RINGING CATCH -24 ERROR$ S" Invalid numeric argument." STR= -> -24 TRUE }T

CR .( End of error tests) CR

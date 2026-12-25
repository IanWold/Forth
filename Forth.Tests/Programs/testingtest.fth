TESTING T{ -> }T that pass

T{ -> }T
T{ 1 2 + -> 3 }T
T{ 1 2 3 -> 1 2 3 }T
T{ 1 2 SWAP -> 2 1 }T
T{ -1 -> TRUE }T
5 T{ DROP -> }T
T{ DEPTH -> 0 }T
7 T{ 1 -> 1 }T T{ DUP -> 7 }T DROP
T{ 2.5E -> 2.5E }T
T{ 1 2.5E 2 3.5E -> 1 2.5E 2 3.5E }T
T{ 0E 0E F/ -> 0E 0E F/ }T
1.5E T{ FDROP -> }T
T{ DEPTH FDEPTH -> 0 0 }T

TESTING failures, which these tests run in EVALUATE and capture

2VARIABLE CAPTURED-OUTPUT  0 0 CAPTURED-OUTPUT 2!
: OUTPUT-OF ( i*x xt -- j*x )  CAPTURED-OUTPUT 2@ DROP ?DUP IF FREE THROW 0 0 CAPTURED-OUTPUT 2! THEN  >STRING-EXECUTE CAPTURED-OUTPUT 2! ;
: EVALUATED ( addr u -- )  ['] EVALUATE OUTPUT-OF ;
: PRINTED ( -- addr u )  CAPTURED-OUTPUT 2@ ;
: PRINTED? ( addr u -- flag )  PRINTED 2SWAP SEARCH NIP NIP ;
: SAME? ( addr1 u1 addr2 u2 -- flag )  COMPARE 0= ;
: THROWN-BY ( addr u -- n )  ['] EVALUATE CATCH DUP IF NIP NIP THEN ;

S" T{ 1 2 + -> 4 }T" EVALUATED
T{ S\" : INCORRECT RESULT: T{ 1 2 + -> 4 }T\n  Actual: 3\n" PRINTED? -> TRUE }T
T{ S" testingtest.fth:27:22: error: INCORRECT RESULT: T{ 1 2 + -> 4 }T" PRINTED? -> TRUE }T
T{ DEPTH FDEPTH #ERRORS @ -> 0 0 1 }T

S" 1 T{ 2 -> 3 }T DROP" EVALUATED
T{ S\" : INCORRECT RESULT: T{ 2 -> 3 }T\n  Actual: 2\n" PRINTED? -> TRUE }T
T{ DEPTH #ERRORS @ -> 0 2 }T

S" T{ 1 2 -> 1 }T" EVALUATED
T{ S\" : WRONG NUMBER OF RESULTS: T{ 1 2 -> 1 }T\n  Actual: 1 2\n" PRINTED? -> TRUE }T
S" T{ 1 -> 1 2 }T" EVALUATED
T{ S\" : WRONG NUMBER OF RESULTS: T{ 1 -> 1 2 }T\n  Actual: 1\n" PRINTED? -> TRUE }T
S" T{ -> -1 }T" EVALUATED
T{ S\" : WRONG NUMBER OF RESULTS: T{ -> -1 }T\n  Actual: nothing\n" PRINTED? -> TRUE }T
T{ DEPTH -> 0 }T

9 S" T{ 1 2 -> 3 }T" EVALUATED
T{ DUP -> 9 }T DROP
1 2 S" T{ DROP DROP -> 5 }T" EVALUATED
T{ 2DUP -> 5 0 }T 2DROP
T{ #ERRORS @ -> 7 }T

S" T{ 1.5E -> 2.5E }T" EVALUATED
T{ S\" : INCORRECT FP RESULT: T{ 1.5E -> 2.5E }T\n  Actual: F: 1.5\n" PRINTED? -> TRUE }T
S" T{ 1.5E 2.5E -> 1.5E }T" EVALUATED
T{ S\" : WRONG NUMBER OF FP RESULTS: T{ 1.5E 2.5E -> 1.5E }T\n  Actual: F: 1.5 2.5\n" PRINTED? -> TRUE }T
S" T{ 1 1.5E -> 2 1.5E }T" EVALUATED
T{ S\" : INCORRECT RESULT: T{ 1 1.5E -> 2 1.5E }T\n  Actual: 1 F: 1.5\n" PRINTED? -> TRUE }T
S" T{ 1.5E -> }T" EVALUATED
T{ DEPTH FDEPTH S\" Actual: F: 1.5\n" PRINTED? -> 0 0 TRUE }T
S" T{ 3E -1E -> 3E 1E }T" EVALUATED
T{ S\" Actual: F: 3. -1.\n" PRINTED? -> TRUE }T
S" T{ 0.1E 0.2E F+ -> 0.3E }T" EVALUATED
T{ S\" Actual: F: 0.30000000000000004\n" PRINTED? -> TRUE }T
S" T{ 0E -> 0E FNEGATE }T" EVALUATED
T{ S" INCORRECT FP RESULT" PRINTED? -> TRUE }T
2.5E S" T{ 1.5E -> 2.5E }T" EVALUATED
T{ FDUP -> 2.5E }T FDROP
T{ #ERRORS @ FDEPTH -> 15 0 }T

HEX S" T{ 10 -> 11 }T" EVALUATED DECIMAL
T{ S\" Actual: 10\n" PRINTED? -> TRUE }T

S\" T{ 1\n2 -> 1 3 }T\n" S" multiline-test.fth" SPIT-FILE
S" multiline-test.fth" ' INCLUDED OUTPUT-OF
T{ PRINTED S\" multiline-test.fth:2:1: error: INCORRECT RESULT: 2 -> 1 3 }T\n  Actual: 1 2\n" SAME? -> TRUE }T

: FAILS-INSIDE ( -- )  T{ 1 -> 2 }T ;
' FAILS-INSIDE OUTPUT-OF
T{ S\" : INCORRECT RESULT: OUTPUT-OF\n" PRINTED? -> TRUE }T
T{ #ERRORS @ -> 18 }T
#ERRORS @ 18 <> [IF] CR .( INCORRECT RESULT: }T didn't count each failing test once.) CR [THEN]

TESTING -> and }T without T{

S" ->" THROWN-BY CONSTANT ARROW-ALONE
S" }T" THROWN-BY CONSTANT CLOSE-ALONE
S" T{ }T" THROWN-BY CONSTANT CLOSE-WITHOUT-ARROW
T{ ARROW-ALONE CLOSE-ALONE CLOSE-WITHOUT-ARROW -> -22 -22 -22 }T

TESTING TESTING

T{ S" TESTING 1 0 / everything after it" EVALUATE -> }T

TESTING SET-NEAR SET-EXACT REL-NEAR ABS-NEAR

T{ REL-NEAR F@ ABS-NEAR F@ -> 1E-12 0E }T
S" T{ 0.1E 0.2E F+ -> 0.3E }T" EVALUATED
T{ #ERRORS @ -> 19 }T
SET-NEAR
T{ 0.1E 0.2E F+ -> 0.3E }T
T{ 1E 3E F/ 3E F* -> 1E }T
S" T{ 1000.1E -> 1000E }T" EVALUATED
T{ #ERRORS @ -> 20 }T
1E-3 REL-NEAR F!
T{ 1000.1E -> 1000E }T
T{ -1000.1E -> -1000E }T
1E-12 REL-NEAR F!
S" T{ 1E-10 -> 0E }T" EVALUATED
T{ #ERRORS @ -> 21 }T
1E-9 ABS-NEAR F!
T{ 1E-10 -> 0E }T
T{ 1E-10 -> -1E-10 }T
S" T{ 1E-8 -> 0E }T" EVALUATED
T{ #ERRORS @ -> 22 }T
0E ABS-NEAR F!
SET-EXACT
S" T{ 0.1E 0.2E F+ -> 0.3E }T" EVALUATED
T{ #ERRORS @ -> 23 }T

TESTING PRINTS?

: GREETING ( -- )  ." Hello!" ;
: TWO-LINES ( -- )  ." one" CR ." two" CR ;
: SILENT ( -- )  ;
: UMLAUTS ( -- )  ." Grüße" ;
T{ S" Hello!" ' GREETING PRINTS? -> TRUE }T
T{ S" Hello" ' GREETING PRINTS? -> FALSE }T
T{ S" Hello!!" ' GREETING PRINTS? -> FALSE }T
T{ S" hello!" ' GREETING PRINTS? -> FALSE }T
T{ S\" one\ntwo\n" ' TWO-LINES PRINTS? -> TRUE }T
T{ S" " ' SILENT PRINTS? -> TRUE }T
T{ S" " ' GREETING PRINTS? -> FALSE }T
T{ 42 S" 42 " ' . PRINTS? -> TRUE }T
T{ S" Grüße" ' UMLAUTS PRINTS? -> TRUE }T
T{ S" Gruße" ' UMLAUTS PRINTS? -> FALSE }T
: GREETED? ( -- flag )  S" Hello!" ['] GREETING PRINTS? ;
T{ ' GREETED? OUTPUT-OF PRINTED NIP -> TRUE 0 }T
T{ 1 0 S" x" ' / ' PRINTS? CATCH >R 2DROP 2DROP DROP R> -> -10 }T
T{ S" x" 0 ' PRINTS? CATCH >R 2DROP DROP R> -> -256 }T
T{ 1 2 ' PRINTS? CATCH NIP NIP -> -4 }T

TESTING FOR-ALL

: TWO-NUMBERS ( -- n1 n2 )  1000 CHOOSE 1000 CHOOSE ;
: ADDS-BOTH-WAYS ( n1 n2 -- flag )  2DUP + -ROT SWAP + = ;
: SMALL ( n1 n2 -- flag )  + 1500 < ;
: TRUTHFUL ( -- flag )  TRUE ;
: NOTHING ( -- )  ;
: DIVIDES ( n1 n2 -- flag )  / DROP TRUE ;
: ZERO-AND ( -- n 0 )  1000 CHOOSE 0 ;
: BROKEN ( -- )  -7 THROW ;
VARIABLE RUNS
: COUNTED ( -- flag )  1 RUNS +! TRUE ;
: HALF-FLOAT ( F: -- r )  100 CHOOSE S>F 2E F/ ;
: WHOLE? ( F: r -- S: flag )  FDUP FLOOR F= ;

0 RUNS !
T{ 25 ' NOTHING ' COUNTED FOR-ALL RUNS @ -> 25 }T
T{ 100 ' TWO-NUMBERS ' ADDS-BOTH-WAYS FOR-ALL DEPTH FDEPTH -> 0 0 }T
T{ 1 ' NOTHING ' TRUTHFUL FOR-ALL -> }T
T{ #ERRORS @ -> 23 }T

42 TO SEED
S" 100 ' TWO-NUMBERS ' SMALL FOR-ALL" EVALUATED
T{ S\" testingtest.fth:162:39: error: FOR-ALL FAILED: 100 ' TWO-NUMBERS ' SMALL FOR-ALL\n  Run 14 of 100 failed with 741 785.\n  Set SEED to 1270680123050334796 to run it first.\n" PRINTED? -> TRUE }T
T{ DEPTH #ERRORS @ -> 0 24 }T
1270680123050334796 TO SEED
S" 100 ' TWO-NUMBERS ' SMALL FOR-ALL" EVALUATED
T{ S" Run 1 of 100 failed with 741 785." PRINTED? -> TRUE }T

S" 5 ' ZERO-AND ' DIVIDES FOR-ALL" EVALUATED
T{ S" Run 1 of 5 threw an exception with " PRINTED? -> TRUE }T
T{ S" 0: DIVIDES: /: Division by zero." PRINTED? -> TRUE }T
S" 5 ' BROKEN ' TRUTHFUL FOR-ALL" EVALUATED
T{ S" Run 1 of 5 threw an exception: BROKEN: " PRINTED? -> TRUE }T
S" 3 ' NOTHING ' NOTHING FOR-ALL" EVALUATED
T{ S\" Run 1 of 3 failed.\n" PRINTED? -> TRUE }T
T{ DEPTH FDEPTH #ERRORS @ -> 0 0 28 }T

S" 100 ' HALF-FLOAT ' WHOLE? FOR-ALL" EVALUATED
T{ S\" .5.\n" PRINTED? S" failed with F: " PRINTED? FDEPTH -> TRUE TRUE 0 }T

T{ 0 ' NOTHING ' TRUTHFUL ' FOR-ALL CATCH >R 2DROP DROP R> -> -24 }T
T{ 1 0 ' TRUTHFUL ' FOR-ALL CATCH >R 2DROP DROP R> -> -256 }T
T{ 1 ' NOTHING ' FOR-ALL CATCH NIP NIP -> -4 }T
T{ #ERRORS @ -> 29 }T
#ERRORS @ 29 <> [IF] CR .( INCORRECT RESULT: FOR-ALL didn't count each failing property once.) CR [THEN]

TESTING ASSERT( ASSERT0( ASSERT1( ASSERT2( ASSERT3( ) ASSERT-LEVEL

T{ ASSERT-LEVEL @ -> 1 }T
: HALF ( n -- n/2 )  ASSERT( DUP 2 MOD 0= )  2/ ;
T{ 10 HALF -> 5 }T
T{ 7 ' HALF CATCH -> 7 -279 }T
: HALF-AGAIN ( n -- n/2 )
    ASSERT( DUP 2 MOD
        0= )  2/ ;
T{ 10 HALF-AGAIN -> 5 }T
T{ 7 ' HALF-AGAIN CATCH -> 7 -279 }T

: CLAMPED ( n -- n )  ASSERT( DUP 0< IF FALSE ELSE DUP 100 > 0= THEN ) ;
T{ 50 CLAMPED -> 50 }T
T{ -1 ' CLAMPED CATCH -> -1 -279 }T
T{ 101 ' CLAMPED CATCH -> 101 -279 }T

: LEVEL-0 ( n -- n )  ASSERT0( DUP 0> ) ;
: LEVEL-1 ( n -- n )  ASSERT1( DUP 0> ) ;
: LEVEL-2 ( n -- n )  ASSERT2( DUP 0> ) ;
: LEVEL-3 ( n -- n )  ASSERT3( DUP 0> ) ;
T{ 0 ' LEVEL-0 CATCH -> 0 -279 }T
T{ 0 ' LEVEL-1 CATCH -> 0 -279 }T
T{ 0 LEVEL-2 -> 0 }T
T{ 0 LEVEL-3 -> 0 }T
T{ 1 LEVEL-0 LEVEL-1 -> 1 }T

0 ASSERT-LEVEL !
: LEVEL-0 ( n -- n )  ASSERT0( DUP 0> ) ;
: LEVEL-1 ( n -- n )  ASSERT1( DUP 0> ) ;
: LEVEL-ANY ( n -- n )  ASSERT( DUP 0> ) ;
T{ 0 ' LEVEL-0 CATCH -> 0 -279 }T
T{ 0 LEVEL-1 -> 0 }T
T{ 0 LEVEL-ANY -> 0 }T

2 ASSERT-LEVEL !
: LEVEL-2 ( n -- n )  ASSERT2( DUP 0> ) ;
: LEVEL-3 ( n -- n )  ASSERT3( DUP 0> ) ;
: SKIPPED ( n -- n )
    ASSERT3( this isn't code
        1 0 / ) ;
T{ 0 ' LEVEL-2 CATCH -> 0 -279 }T
T{ 0 LEVEL-3 -> 0 }T
T{ 0 SKIPPED -> 0 }T

3 ASSERT-LEVEL !
: LEVEL-3 ( n -- n )  ASSERT3( DUP 0> ) ;
T{ 0 ' LEVEL-3 CATCH -> 0 -279 }T
1 ASSERT-LEVEL !

T{ S" ASSERT( 1 )" THROWN-BY -> -14 }T
T{ S" )" THROWN-BY -> -14 }T
: UNDERFLOWS  ASSERT( ) ;
T{ ' UNDERFLOWS CATCH -> -4 }T

TESTING COVERAGE

S\" : COVER-ONLY ( -- ) ;\n" S" cover-one.fth" SPIT-FILE
: RUN-COVER-ONE ( -- )  S" cover-one.fth" INCLUDED ;
' RUN-COVER-ONE ' COVERAGE OUTPUT-OF
T{ PRINTED S\" There are no definitions to check.\n" SAME? -> TRUE }T
: USE-COVER-ONLY ( -- )  COVER-ONLY ;
' USE-COVER-ONLY ' COVERAGE OUTPUT-OF
T{ PRINTED S\" The one definition ran.\n" SAME? -> TRUE }T

S\" : COVER-SQUARE ( n -- n*n )  DUP * ;\n: COVER-CUBE ( n -- n*n*n )  DUP COVER-SQUARE * ;\n: COVER-BOTH ( -- )\n    [: 1 ;] DROP [: 2 ;] EXECUTE DROP ;\n" S" cover-lib.fth" SPIT-FILE
S\" INCLUDE cover-lib.fth\n: COVER-HELPER ( -- ) ;\nT{ 3 COVER-SQUARE -> 9 }T\nCOVER-BOTH\n" S" cover-test.fth" SPIT-FILE
: RUN-COVER-TEST ( -- )  S" cover-test.fth" INCLUDED ;
' RUN-COVER-TEST ' COVERAGE OUTPUT-OF
T{ PRINTED S\" 3 of 6 definitions ran. These didn't:\ncover-lib.fth:2: COVER-CUBE\ncover-lib.fth:4: [: in COVER-BOTH\ncover-one.fth:1: COVER-ONLY\n" SAME? -> TRUE }T
T{ 2 COVER-CUBE -> 8 }T

: EVERYTHING ( -- )  2 COVER-CUBE DROP COVER-BOTH COVER-ONLY COVER-HELPER ;
' EVERYTHING ' COVERAGE OUTPUT-OF
T{ PRINTED S\" 6 of 7 definitions ran. This one didn't:\ncover-lib.fth:4: [: in COVER-BOTH\n" SAME? -> TRUE }T

: THROWS-AFTER ( -- )  2 COVER-CUBE DROP 5 THROW ;
VARIABLE COVER-CODE
: COVER-THROWING ( -- )  ['] THROWS-AFTER ['] COVERAGE CATCH COVER-CODE ! DROP ;
' COVER-THROWING OUTPUT-OF
T{ COVER-CODE @ -> 5 }T
T{ PRINTED S\" 2 of 7 definitions ran. These didn't:\n" SEARCH NIP NIP -> TRUE }T

T{ 3 COVER-SQUARE 2 COVER-CUBE -> 9 8 }T
: SQUARES ( -- )  4 COVER-SQUARE DROP ;
' SQUARES ' PROFILE OUTPUT-OF
T{ S" COVER-SQUARE" PRINTED? -> TRUE }T

S" multiline-test.fth" DELETE-FILE THROW
S" cover-one.fth" DELETE-FILE THROW
S" cover-lib.fth" DELETE-FILE THROW
S" cover-test.fth" DELETE-FILE THROW

CR .( End of testing tests) CR

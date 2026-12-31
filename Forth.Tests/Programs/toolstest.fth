REQUIRE tester.fth

TESTING ENVIRONMENT?

: KNOWN? ( addr u -- flag )  ENVIRONMENT? DUP IF NIP THEN ;

T{ S" /COUNTED-STRING" ENVIRONMENT? -> 255 TRUE }T
T{ S" ADDRESS-UNIT-BITS" ENVIRONMENT? -> 64 TRUE }T
T{ S" FLOORED" ENVIRONMENT? -> FALSE TRUE }T
T{ S" MAX-CHAR" ENVIRONMENT? -> 1114111 TRUE }T
T{ S" MAX-N" ENVIRONMENT? -> -1 1 RSHIFT TRUE }T
T{ S" MAX-U" ENVIRONMENT? -> -1 TRUE }T
T{ S" MAX-D" ENVIRONMENT? -> -1 -1 1 RSHIFT TRUE }T
T{ S" MAX-UD" ENVIRONMENT? -> -1 -1 TRUE }T
T{ S" MAX-FLOAT" ENVIRONMENT? -> 1.7976931348623157E308 TRUE }T
T{ S" /HOLD" ENVIRONMENT? SWAP 130 < -> TRUE FALSE }T
T{ S" /PAD" ENVIRONMENT? SWAP 84 < -> TRUE FALSE }T
T{ S" STACK-CELLS" ENVIRONMENT? SWAP 32 < -> TRUE FALSE }T
T{ S" RETURN-STACK-CELLS" ENVIRONMENT? SWAP 24 < -> TRUE FALSE }T
T{ S" FLOATING-STACK" ENVIRONMENT? SWAP 6 < -> TRUE FALSE }T
T{ S" #LOCALS" ENVIRONMENT? SWAP 16 < -> TRUE FALSE }T
T{ S" WORDLISTS" ENVIRONMENT? SWAP 8 < -> TRUE FALSE }T
T{ S" core" ENVIRONMENT? -> TRUE TRUE }T
T{ S" XCHAR" ENVIRONMENT? -> TRUE TRUE }T
T{ S" PLATFORM" ENVIRONMENT? NIP NIP -> TRUE }T
: PLATFORM$ ( -- addr u )  S" PLATFORM" ENVIRONMENT? DROP ;
: KNOWN-SYSTEM? ( addr u -- flag )  2DUP S" linux-" STRING-PREFIX? >R  2DUP S" osx-" STRING-PREFIX? >R  S" win-" STRING-PREFIX?  R> R> OR OR ;
T{ PLATFORM$ KNOWN-SYSTEM? -> TRUE }T
T{ S" platform" ENVIRONMENT? DROP PLATFORM$ STR= -> TRUE }T
T{ PLATFORM$ DROP PLATFORM$ DROP = -> TRUE }T
T{ S" NO-SUCH-QUERY" ENVIRONMENT? -> FALSE }T
T{ S" " ENVIRONMENT? -> FALSE }T

TESTING NUMBER LIMITS

T{ 9223372036854775807 1+ -> -9223372036854775808 }T
T{ 18446744073709551615 -> -1 }T
T{ -9223372036854775808 NEGATE -> -9223372036854775808 }T
T{ -9223372036854775808 -1 / -> -9223372036854775808 }T
T{ S" 18446744073709551616" THROWN -> -13 }T

TESTING HEX DIGITS

T{ HEX A B C D E F DECIMAL -> 10 11 12 13 14 15 }T

TESTING [COMPILE]

: COMPILED [COMPILE] DUP * ;
: CONDITIONAL [COMPILE] IF ; IMMEDIATE
: RANDOM CONDITIONAL 1 ELSE 2 THEN ;

T{ 5 COMPILED -> 25 }T
T{ TRUE RANDOM FALSE RANDOM -> 1 2 }T

TESTING MARKER

MARKER RESTORE-POINT
HERE CONSTANT BEFORE
: TEMPORARY 1 ;
WORDLIST CONSTANT TEMPORARY-LIST
100 CELLS ALLOT

T{ RESTORE-POINT [DEFINED] TEMPORARY [DEFINED] RESTORE-POINT -> FALSE FALSE }T

TESTING FORGOTTEN WORDS STAY FORGOTTEN

0 VALUE KEPT-RULE
0 VALUE KEPT-LEVEL
0 VALUE KEPT-DEFER
0 VALUE KEPT-NONAME
0 VALUE KEPT-QUOTATION
VARIABLE HELD-RULE
VARIABLE LEVEL-PLACE
DEFER LATER-RULE
2 CHANNEL CONSTANT RULE-FEED
TASK RULE-TASK  RULE-TASK CONSTRUCT
: RUN-HELD ( -- n )  HELD-RULE @ EXECUTE ;
: RUN-SENT ( -- n )  RULE-FEED RECEIVE DROP EXECUTE ;
: FORGOTTEN? ( addr u -- flag )  -305 ERROR$ STR= ;

MARKER FORGET-RULES
VARIABLE LEVEL  5 LEVEL !
LEVEL LEVEL-PLACE !
: READ-LEVEL ( -- n )  LEVEL @ ;
DEFER LEVEL-ACTION
: QUOTED-RULE ( -- xt )  [: ( -- n )  6 ;] ;
' READ-LEVEL TO KEPT-RULE
' LEVEL TO KEPT-LEVEL
' LEVEL-ACTION TO KEPT-DEFER
:NONAME ( -- n )  7 ; TO KEPT-NONAME
QUOTED-RULE TO KEPT-QUOTATION
' READ-LEVEL HELD-RULE !
' READ-LEVEL IS LATER-RULE
' READ-LEVEL RULE-FEED SEND

T{ KEPT-RULE EXECUTE RUN-HELD LATER-RULE KEPT-NONAME EXECUTE KEPT-QUOTATION EXECUTE -> 5 5 5 7 6 }T

FORGET-RULES
VARIABLE RIVAL  99 RIVAL !

T{ RIVAL LEVEL-PLACE @ = [DEFINED] READ-LEVEL -> TRUE FALSE }T
T{ 1 2 KEPT-RULE CATCH -> 1 2 -305 }T
T{ S" READ-LEVEL was forgotten by FORGET-RULES." FORGOTTEN? -> TRUE }T
T{ 1 2 ' RUN-HELD CATCH -> 1 2 -305 }T
T{ 1 2 ' LATER-RULE CATCH -> 1 2 -305 }T
T{ 1 2 ' RUN-SENT CATCH -> 1 2 -305 }T
T{ 1 2 KEPT-NONAME CATCH -> 1 2 -305 }T
T{ S" A word made by :NONAME was forgotten by FORGET-RULES." FORGOTTEN? -> TRUE }T
T{ 1 2 KEPT-QUOTATION CATCH -> 1 2 -305 }T
T{ S" A quotation in QUOTED-RULE was forgotten by FORGET-RULES." FORGOTTEN? -> TRUE }T
T{ KEPT-LEVEL ' EXECUTE CATCH NIP -> -305 }T
T{ KEPT-LEVEL ' >BODY CATCH NIP -> -305 }T
T{ ' DUP KEPT-DEFER ' DEFER! CATCH NIP NIP -> -305 }T
T{ KEPT-DEFER ' DEFER@ CATCH NIP -> -305 }T
T{ KEPT-RULE ' NAME>STRING CATCH NIP -> -305 }T
T{ KEPT-RULE ' NAME>INTERPRET CATCH NIP -> -305 }T
T{ 8 KEPT-RULE ' EXECUTE-LATER CATCH NIP NIP -> -305 }T
T{ KEPT-RULE RULE-TASK ' START-TASK CATCH NIP NIP RULE-TASK TASK-STATE -> -305 TASK-MADE }T
T{ KEPT-RULE ' EXECUTE-TASK CATCH NIP -> -305 }T
T{ :NONAME ( -- n )  [ KEPT-RULE ' COMPILE, CATCH NIP ] LITERAL ; EXECUTE -> -305 }T
T{ ' RIVAL HELD-RULE ! RUN-HELD @ -> 99 }T

: READ-LEVEL ( -- n )  RIVAL @ ;
' READ-LEVEL IS LATER-RULE

T{ READ-LEVEL LATER-RULE KEPT-RULE CATCH -> 99 99 -305 }T
T{ KEPT-RULE ' READ-LEVEL = -> FALSE }T

0 VALUE KEPT-CLOSER
0 VALUE KEPT-MARKER
VARIABLE CLOSED-RULE
: FORGET-INSIDE ( -- )  7 KEPT-CLOSER EXECUTE-LATER DROP  KEPT-MARKER EXECUTE ;

MARKER FORGET-CLOSER
' FORGET-CLOSER TO KEPT-MARKER
: CLOSE-RULE ( n -- )  CLOSED-RULE ! ;
' CLOSE-RULE TO KEPT-CLOSER

T{ 0 CLOSED-RULE ! 1 2 ' FORGET-INSIDE ' SCOPE-EXECUTE CATCH NIP CLOSED-RULE @ -> 1 2 -305 0 }T
T{ S" CLOSE-RULE was forgotten by FORGET-CLOSER." FORGOTTEN? [DEFINED] CLOSE-RULE -> TRUE FALSE }T
T{ HERE KEPT-MARKER CATCH HERE ROT - -> -305 0 }T
T{ S" FORGET-CLOSER was forgotten by FORGET-CLOSER." FORGOTTEN? -> TRUE }T

MARKER FORGET-RESTART
: INNER-RULE ( -- n )  1 ;
: RESTART ( -- n )  FORGET-RESTART INNER-RULE ;

T{ 1 2 ' RESTART CATCH -> 1 2 -305 }T
T{ S" INNER-RULE was forgotten by FORGET-RESTART." FORGOTTEN? [DEFINED] RESTART -> TRUE FALSE }T

TESTING REDEFINITION

: VERSION 1 ;
: USES-VERSION VERSION ;
: VERSION 2 ;

T{ VERSION USES-VERSION -> 2 1 }T

TESTING WORDS ARE CASE INSENSITIVE

: MiXeD 7 ;

T{ mixed MIXED mIxEd -> 7 7 7 }T
T{ 5 dup -> 5 5 }T

TESTING TRAVERSE-WORDLIST NAME>STRING

WORDLIST CONSTANT COLORS
GET-CURRENT COLORS SET-CURRENT
: RED ;
: GREEN ;
: BLUE ;
SET-CURRENT

: COUNT-ONE ( n1 nt -- n2 flag )  DROP 1+ TRUE ;
: FIRST-ONLY ( x nt -- addr u flag )  NAME>STRING ROT DROP FALSE ;

T{ 0 ' COUNT-ONE COLORS TRAVERSE-WORDLIST -> 3 }T
T{ 0 ' FIRST-ONLY COLORS TRAVERSE-WORDLIST S" BLUE" STR= -> TRUE }T

: STOP-EARLY ( nt -- )  DROP 5 THROW ;

T{ S" ' STOP-EARLY COLORS TRAVERSE-WORDLIST" THROWN -> 5 }T

TESTING WORD >IN

T{ CHAR x WORD xxabx COUNT S" ab" STR= -> TRUE }T
T{ S" 9999 >IN ! NONSENSE" EVALUATE -> }T

TESTING AHEAD CS-PICK CS-ROLL

: SKIPPED 1 AHEAD 2 THEN 3 ;
: TWO-EXITS BEGIN DUP WHILE 1- DUP 5 <> WHILE REPEAT 50 ELSE 60 THEN ;

T{ SKIPPED -> 1 3 }T
T{ 9 TWO-EXITS -> 5 50 }T
T{ 4 TWO-EXITS -> 0 60 }T

TESTING CS-DROP

: ?REPEAT POSTPONE 0= 0 CS-PICK POSTPONE UNTIL ; IMMEDIATE
: END-REPEAT CS-DROP ; IMMEDIATE
: HALVINGS 0 SWAP BEGIN 1 UNDER+ 2/ DUP ?REPEAT DROP END-REPEAT ;
: SKIP-TO-END IF 1 [ 0 CS-PICK ] THEN 2 [ CS-DROP ] ;

T{ 20 HALVINGS -> 5 }T
T{ 1 HALVINGS -> 1 }T
T{ TRUE SKIP-TO-END -> 1 2 }T
T{ FALSE SKIP-TO-END -> 2 }T
T{ : NOT-A-STRUCTURE [ ' CS-DROP CATCH ] LITERAL ; NOT-A-STRUCTURE -> -22 }T
T{ ' CS-DROP CATCH -> -14 }T

TESTING FIND-NAME FIND-NAME-IN

WORDLIST CONSTANT HIDDEN
GET-CURRENT HIDDEN SET-CURRENT
: SECRET 42 ;
SET-CURRENT

T{ S" DUP" FIND-NAME NAME>INTERPRET ' DUP = -> TRUE }T
T{ S" dup" FIND-NAME NAME>STRING S" DUP" STR= -> TRUE }T
T{ S" IF" FIND-NAME NAME>COMPILE NIP ' EXECUTE = -> TRUE }T
T{ S" NO-SUCH-WORD" FIND-NAME -> 0 }T
T{ S" " FIND-NAME -> 0 }T
T{ S" SECRET" FIND-NAME -> 0 }T
T{ S" SECRET" HIDDEN FIND-NAME-IN NAME>INTERPRET EXECUTE -> 42 }T
T{ S" SECRET" FORTH-WORDLIST FIND-NAME-IN -> 0 }T
T{ S" DUP" HIDDEN FIND-NAME-IN -> 0 }T
T{ S" DUP" FORTH-WORDLIST FIND-NAME-IN S" DUP" FIND-NAME = -> TRUE }T
T{ HIDDEN FORTH-WORDLIST 2 SET-ORDER S" SECRET" FIND-NAME NAME>INTERPRET EXECUTE ONLY FORTH -> 42 }T

TESTING VOCABULARY

VOCABULARY SHAPES
: EMPTY-ORDER ( -- n )  GET-ORDER 0 SET-ORDER ['] SHAPES CATCH >R SET-ORDER R> ;

T{ ALSO SHAPES DEFINITIONS : SIDES 4 ; PREVIOUS DEFINITIONS -> }T
T{ S" SIDES" FIND-NAME -> 0 }T
T{ ALSO SHAPES SIDES PREVIOUS -> 4 }T
T{ ALSO SHAPES ORDER PREVIOUS S" Search order: SHAPES FORTH" MENTIONS -> TRUE }T
T{ ALSO SHAPES FORTH GET-ORDER PREVIOUS -> FORTH-WORDLIST FORTH-WORDLIST 2 }T
T{ ALSO SHAPES GET-ORDER NIP NIP FORTH-WORDLIST <> PREVIOUS -> TRUE }T
T{ EMPTY-ORDER -> -50 }T
T{ GET-ORDER NIP -> 1 }T

TESTING \G

: GT-SQUARE ( n -- n*n )  DUP * ;
\G Multiplies n by itself.
\G It's the same as DUP *.
: GT-CUBE ( n -- n*n*n )  DUP DUP * * ;
T{ HELP GT-SQUARE S" GT-SQUARE ( n -- n*n )" MENTIONS -> TRUE }T
T{ HELP GT-SQUARE S\" Multiplies n by itself.\nIt's the same as DUP *." MENTIONS -> TRUE }T
T{ HELP GT-SQUARE S" DUP * ;" MENTIONS -> FALSE }T
T{ HELP GT-CUBE S" : GT-CUBE ( n -- n*n*n )  DUP DUP * * ;" MENTIONS -> TRUE }T
T{ 5 GT-SQUARE -> 25 }T

DEFER GT-HOOK ( n -- m )
\G Runs whatever the hook is set to.
5 VALUE GT-LIMIT ( -- n )
\G The most there can be.
T{ HELP GT-HOOK S\" GT-HOOK ( n -- m )\n\nRuns whatever the hook is set to." MENTIONS -> TRUE }T
T{ HELP GT-LIMIT S\" GT-LIMIT ( -- n )\n\nThe most there can be." MENTIONS -> TRUE }T
T{ SEE GT-HOOK S" DEFER GT-HOOK ( n -- m )" MENTIONS -> TRUE }T

12 CONSTANT GT-DOZEN ( -- n )
\G How many are in a dozen.
VARIABLE GT-TALLY ( -- a-addr )
\G Holds a running count.
7 CONSTANT GT-WEEK
T{ HELP GT-DOZEN S\" GT-DOZEN ( -- n )\n\nHow many are in a dozen." MENTIONS -> TRUE }T
T{ HELP GT-TALLY S\" GT-TALLY ( -- a-addr )\n\nHolds a running count." MENTIONS -> TRUE }T
T{ SEE GT-DOZEN S" 12 CONSTANT GT-DOZEN ( -- n )" MENTIONS -> TRUE }T
T{ HELP GT-WEEK S" 7 CONSTANT GT-WEEK" MENTIONS -> TRUE }T
T{ GT-DOZEN -> 12 }T

TESTING EXIT and DOES> in definitions that use them and definitions that don't

: EX-PLAIN ( n -- n )  2* 1+ ;
: EX-EMPTY ( -- )  ;
: EX-CLAMP ( n -- n )  DUP 0< IF DROP 0 EXIT THEN  DUP 100 > IF DROP 100 EXIT THEN ;
: EX-LAST ( -- n )  7 EXIT ;
: EX-LARGER ( a b -- c )  {: a b :} a b > IF a EXIT THEN b ;
: EX-FIRST-SQUARE-OVER ( n -- i )  10 0 DO  I I * OVER > IF DROP I UNLOOP EXIT THEN  LOOP  DROP -1 ;
: EX-LEAVE-NOW ( -- )  POSTPONE EXIT ; IMMEDIATE
: EX-EARLY ( -- n )  1 EX-LEAVE-NOW 2 ;

T{ 4 EX-PLAIN EX-EMPTY -> 9 }T
T{ -5 EX-CLAMP 50 EX-CLAMP 500 EX-CLAMP -> 0 50 100 }T
T{ EX-LAST -> 7 }T
T{ 3 9 EX-LARGER 9 3 EX-LARGER -> 9 9 }T
T{ 20 EX-FIRST-SQUARE-OVER 200 EX-FIRST-SQUARE-OVER -> 5 -1 }T
T{ EX-EARLY -> 1 }T
T{ SEE EX-LAST S\" : EX-LAST ( -- n )  7 EXIT ;\n" PRINTS -> TRUE }T
T{ HELP EX-CLAMP S" Its stack comment agrees with its code." MENTIONS -> TRUE }T

: EX-FACTORIAL ( n -- n! )  DUP 1 > IF DUP 1- RECURSE * THEN ;
: EX-COUNTDOWN ( n -- i*x )  DUP 0= IF EXIT THEN  DUP 1- RECURSE ;
: EX-LEADING-DIGIT ( -- xt )  [: DUP 10 < IF EXIT THEN  10 / RECURSE ;] ;

T{ 5 EX-FACTORIAL -> 120 }T
T{ 3 EX-COUNTDOWN -> 3 2 1 0 }T
T{ 4821 EX-LEADING-DIGIT EXECUTE 7 EX-LEADING-DIGIT EXECUTE -> 4 7 }T

: EX-INNER ( -- n n )  [: 1 EXIT 2 ;] EXECUTE 3 ;
: EX-OUTER ( -- n n )  [: 4 ;] EXECUTE 5 EXIT 6 ;
: EX-BOTH ( flag -- n )  [: IF 7 EXIT THEN 8 ;] EXECUTE  DUP 7 = IF EXIT THEN 1+ ;
: EX-NESTED ( -- n n n )  [: [: 1 EXIT 2 ;] EXECUTE 3 EXIT 4 ;] EXECUTE 5 ;
:NONAME ( -- n )  [: 6 EXIT ;] EXECUTE 1+ EXIT 0 ; CONSTANT EX-NAMELESS

T{ EX-INNER EX-OUTER -> 1 3 4 5 }T
T{ TRUE EX-BOTH FALSE EX-BOTH -> 7 9 }T
T{ EX-NESTED -> 1 3 5 }T
T{ EX-NAMELESS EXECUTE -> 7 }T

: EX-SAFE/ ( n1 n2 -- n3 )  [: DUP 0= IF 2DROP 0 EXIT THEN / ;] CATCH DROP ;
: EX-CHECKED ( n -- n )  DUP 0< IF -24 THROW THEN  DUP 0= IF EXIT THEN 1- ;
: EX-SUM ( -- n )  [: 1 2 + ;] CATCH DROP ;

T{ 10 2 EX-SAFE/ 10 0 EX-SAFE/ -> 5 0 }T
T{ 150 ' EX-CLAMP CATCH -> 100 0 }T
T{ 0 ' EX-CHECKED CATCH 5 ' EX-CHECKED CATCH -> 0 0 4 0 }T
T{ -1 ' EX-CHECKED CATCH NIP -> -24 }T
T{ EX-SUM -> 3 }T

: EX-COUNTER ( n "name" -- )  CREATE , DOES> ( -- n )  @ ;
: EX-CAPPED ( n "name" -- )  CREATE , DOES> ( n -- n' )  @ 2DUP > IF NIP EXIT THEN DROP ;
: EX-MAYBE ( n "name" -- )  CREATE DUP , 0< IF EXIT THEN DOES> ( -- n )  @ 2* ;
: EX-PICKY ( n "name" -- )  CREATE , DOES> ( n -- n' )  @ [: OVER 0< IF DROP EXIT THEN + ;] EXECUTE ;
:NONAME ( n "name" -- )  CREATE , DOES> ( -- n )  @ 3 * ; CONSTANT EX-TRIPLER
5 EX-COUNTER EX-FIVE
10 EX-CAPPED EX-TEN
-4 EX-MAYBE EX-NEGATIVE
4 EX-MAYBE EX-POSITIVE
100 EX-PICKY EX-HUNDRED

T{ EX-FIVE -> 5 }T
T{ 3 EX-TEN 30 EX-TEN -> 3 10 }T
T{ EX-NEGATIVE @ EX-POSITIVE -> -4 8 }T
T{ -1 EX-HUNDRED 1 EX-HUNDRED -> -1 101 }T
T{ 4 EX-TRIPLER EXECUTE EX-TWELVE EX-TWELVE -> 12 }T

TESTING HELP with every stack group

: SG-SCALE ( n1 -- n2 ) ( F: r1 -- r2 )  2* FDUP F+ ;
\G Doubles a reading and its float.
: SG-OFFSET ( F: r1 -- r2 ) ( n -- )  DROP 1E F+ ;
\G Drops a count and adds one to a reading.
: SG-NOTED ( n1 -- n2 ) ( doubled )
    ( F: r1 -- r2 )  2* FDUP F+ ;
\G Doubles a reading and its float, with a note between its stack comments.
: SG-LATE  DUP ( the reading ) * ;
\G Squares a reading, with a note after some of its code.
: SG-RETURN ( n -- n ) ( R: -- )  DUP >R DROP R> ;
: SG-OTHERS ( n -- n n ) ( r: -- ) ( B: -- )  DUP ;
: SG-LEFT-OUT ( n -- n n ) ( R: -- )  ;
: SG-FLOAT-GROUP ( n1 -- n2 ) ( F: r1 -- r2 r3 )  2* FDUP F+ ;

T{ HELP SG-SCALE S\" SG-SCALE ( n1 -- n2 ) ( F: r1 -- r2 )\n\nDoubles" MENTIONS -> TRUE }T
T{ HELP SG-OFFSET S\" SG-OFFSET ( F: r1 -- r2 ) ( n -- )\n\nDrops" MENTIONS -> TRUE }T
T{ HELP SG-NOTED S\" SG-NOTED ( n1 -- n2 ) ( F: r1 -- r2 )\n\nDoubles" MENTIONS -> TRUE }T
T{ HELP SG-LATE S\" SG-LATE\n\nSquares a reading" MENTIONS -> TRUE }T
T{ HELP SG-LATE S" ( the reading )" MENTIONS -> FALSE }T
T{ HELP SG-LATE S" It has no stack comment." MENTIONS -> TRUE }T
T{ HELP SG-RETURN S" Its stack comment agrees with its code, but its R: group couldn't be checked." MENTIONS -> TRUE }T
T{ HELP SG-OTHERS S" Its stack comment agrees with its code, but its R: and B: groups couldn't be checked." MENTIONS -> TRUE }T
T{ HELP SG-LEFT-OUT S" Its stack comment says it leaves 2 items, but its code leaves 1, and its R: group couldn't be checked." MENTIONS -> TRUE }T
T{ HELP SG-FLOAT-GROUP S" Its stack comment says it leaves 2 items on the floating-point stack, but its code leaves 1." MENTIONS -> TRUE }T
T{ 3 2E SG-SCALE F>S -> 6 4 }T

TESTING what HELP says the stack-effect checker found

: HV-AGREES ( n -- n*n )  DUP * ;
: HV-LEAVES ( n -- n )  DUP ;
: HV-TAKES ( n -- n )  + ;
: HV-BOTH ( n -- n )  2DROP ;
: HV-FLOATS ( n -- F: r )  S>F FDUP ;
: HV-STACKS ( n -- n ) ( F: -- r )  DUP ;
: HV-RUNS ( xt -- )  EXECUTE ;
: HV-ANY ( i*x xt -- j*x )  EXECUTE ;
: HV-BARE  DUP * ;
: HV-DOCUMENTED ( n -- n )  DUP ;
\G Copies n, though its stack comment says otherwise.
\G
\G See also: DUP
5 CONSTANT HV-FIVE
5 VALUE HV-SET
DEFER HV-LATER

T{ HELP HV-AGREES S\" : HV-AGREES ( n -- n*n )  DUP * ;\nIts stack comment agrees with its code." MENTIONS -> TRUE }T
T{ HELP HV-LEAVES S" Its stack comment says it leaves 1 item, but its code leaves 2." MENTIONS -> TRUE }T
T{ HELP HV-TAKES S" Its stack comment says it takes 1 item, but its code takes 2." MENTIONS -> TRUE }T
T{ HELP HV-BOTH S" Its stack comment says it takes 1 item and leaves 1, but its code takes 2 and leaves none." MENTIONS -> TRUE }T
T{ HELP HV-FLOATS S" Its stack comment says it leaves 1 item on the floating-point stack, but its code leaves 2." MENTIONS -> TRUE }T
T{ HELP HV-STACKS S" Its stack comment says it leaves 1 item, but its code leaves 2, and says it leaves 1 item on the floating-point stack, but its code leaves none." MENTIONS -> TRUE }T
T{ HELP HV-RUNS S" Its stack comment couldn't be checked." MENTIONS -> TRUE }T
T{ HELP HV-ANY S" Its stack comment couldn't be checked." MENTIONS -> TRUE }T
T{ HELP HV-BARE S\" : HV-BARE  DUP * ;\nIt has no stack comment." MENTIONS -> TRUE }T
T{ HELP GT-SQUARE S\" It's the same as DUP *.\n\nIts stack comment agrees with its code." MENTIONS -> TRUE }T
T{ HELP HV-DOCUMENTED S\" says otherwise.\n\nIts stack comment says it leaves 1 item, but its code leaves 2.\n\nSee also: DUP" MENTIONS -> TRUE }T
T{ HELP HV-FIVE S" stack comment" MENTIONS -> FALSE }T
T{ HELP HV-SET S" stack comment" MENTIONS -> FALSE }T
T{ HELP HV-LATER S" stack comment" MENTIONS -> FALSE }T
T{ HELP DUP S" Its stack comment" MENTIONS -> FALSE }T

TESTING the lifetime and waiting notes in HELP

SYNONYM LW-NAP MS
SYNONYM LW-SLURP SLURP-FID
: LW-PLAIN ( n -- n )  1+ ;

T{ HELP SLURP-FILE S\" as a string.\nThe string is yours, and lasts until you give it back with FREE.\n" MENTIONS -> TRUE }T
T{ HELP ERROR$ S\" to someone using the program.\nThe string is short-lived, and lasts until this task runs another word that may make a short-lived string, or ends.\n" MENTIONS -> TRUE }T
T{ HELP MS S\" in a second.\nOther tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.\n" MENTIONS -> TRUE }T
T{ HELP SLURP-FID S\" or is STDIN.\nThe string is yours, and lasts until you give it back with FREE.\nWhen fileid is a socket, a pipe or a serial port, it waits for the other end.\nOther tasks take turns while it waits" MENTIONS -> TRUE }T
T{ HELP OPEN-LIMIT S\" as Go's io.LimitReader does.\nThe new file id is yours, and stays open until you close it with CLOSE-FILE.\n" MENTIONS -> TRUE }T
T{ HELP COPY-EXACTLY S\" it waits for the other end.\nOther tasks take turns while it waits" MENTIONS -> TRUE }T
T{ HELP LW-NAP S" Other tasks take turns while it waits" MENTIONS -> TRUE }T
T{ HELP LW-SLURP S\" The string is yours, and lasts until you give it back with FREE.\nWhen fileid is a socket" MENTIONS -> TRUE }T
T{ HELP DUP S" lasts until" MENTIONS -> FALSE }T
T{ HELP DUP S" take turns" MENTIONS -> FALSE }T
T{ HELP LW-PLAIN S" lasts until" MENTIONS -> FALSE }T
T{ HELP LW-PLAIN S" take turns" MENTIONS -> FALSE }T

CR .( End of tools tests) CR

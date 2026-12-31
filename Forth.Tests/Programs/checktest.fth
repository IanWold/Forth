REQUIRE tester.fth

TESTING WARNINGS

T{ WARNINGS @ -> -1 }T
T{ : CHK-SQUARE ( n -- n*n )  DUP DUP * ; S" checktest.fth:6:4: warning: CHK-SQUARE says ( n -- n*n ) but leaves 2 items. [stack-comment]" MENTIONS -> TRUE }T
T{ : CHK-SQUARE ( n -- n*n )  DUP * ; S" " PRINTS -> TRUE }T
T{ 0 WARNINGS ! : CHK-QUIET ( -- )  1 ; -1 WARNINGS ! S" " PRINTS -> TRUE }T
T{ 5 WARNINGS ! : CHK-LOUD ( -- )  1 ; 0 WARNINGS ! S" CHK-LOUD says ( -- ) but leaves 1 item." MENTIONS -1 WARNINGS ! -> TRUE }T

TESTING the counts in warnings

T{ : CHK-SUM ( a -- b )  + ; S" CHK-SUM says ( a -- b ) but takes 2 items and leaves 1." MENTIONS -> TRUE }T
T{ : CHK-NIP ( a b -- )  DROP ; S" CHK-NIP says ( a b -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-DROP ( n -- n )  DROP ; S" CHK-DROP says ( n -- n ) but leaves no items." MENTIONS -> TRUE }T
T{ : CHK-GRAB ( -- )  2DROP ; S" CHK-GRAB says ( -- ) but takes 2 items and leaves none." MENTIONS -> TRUE }T
T{ : CHK-SPACED (   n    --   n n  )  DUP DUP ; S" CHK-SPACED says ( n -- n n ) but leaves 3 items." MENTIONS -> TRUE }T
T{ : CHK-FDUP ( F: r -- r )  FDUP ; S" CHK-FDUP says ( F: r -- r ) but leaves 2 items on the floating-point stack." MENTIONS -> TRUE }T
T{ : CHK-BOTH ( n -- ) ( F: r -- )  FDUP ; S" CHK-BOTH says ( n -- ) ( F: r -- ) but leaves 1 item, and leaves 2 items on the floating-point stack." MENTIONS -> TRUE }T
T{ : CHK-FLOAT ( n -- ) ( F: r -- )  DROP FDROP ; S" " PRINTS -> TRUE }T
T{ : CHK-LESS ( F: r1 r2 -- S: flag )  F< ; S" " PRINTS -> TRUE }T
T{ : CHK-MORE ( F: r1 r2 -- S: flag )  F< DROP ; S" CHK-MORE says ( F: r1 r2 -- S: flag ) but leaves no items." MENTIONS -> TRUE }T
T{ : CHK-GFORTH ( r -- r )  FDUP F* ; S" " PRINTS -> TRUE }T
T{ : CHK-MIXED ( n -- r )  S>F ; S" " PRINTS -> TRUE }T
T{ : CHK-UNLISTED ( n -- )  S>F ; S" CHK-UNLISTED says ( n -- ) but leaves 1 item on the floating-point stack." MENTIONS -> TRUE }T
T{ : CHK-D+ ( d1 d2 -- d3 )  D+ ; S" " PRINTS -> TRUE }T
T{ : CHK-D2 ( d1 d2 -- ud )  + ; S" CHK-D2 says ( d1 d2 -- ud ) but leaves 3 items." MENTIONS -> TRUE }T
T{ : CHK-DUD ( d ud -- )  2DROP ; S" CHK-DUD says ( d ud -- ) but leaves 2 items." MENTIONS -> TRUE }T
T{ : CHK-M+ ( d1 n2 -- ud3 )  M+ ; S" " PRINTS -> TRUE }T
T{ : CHK-M+DROP ( d1 n2 -- ud3 )  M+ DROP ; S" CHK-M+DROP says ( d1 n2 -- ud3 ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-NAMED ( "name" -- )  CREATE ; S" " PRINTS -> TRUE }T
T{ : CHK-PHRASE ( n "text with spaces" -- )  DROP ; S" " PRINTS -> TRUE }T
T{ : CHK-PHRASED ( n "text with spaces" -- n )  DROP ; S\" CHK-PHRASED says ( n \"text with spaces\" -- n ) but leaves no items." MENTIONS -> TRUE }T
T{ : CHK-RETURN ( x -- ) ( R: -- x )  >R ; S" " PRINTS -> TRUE }T
T{ : CHK-BIGS ( n -- ) ( B: b1 b2 -- b3 )  B+ ; S" CHK-BIGS says ( n -- ) ( B: b1 b2 -- b3 ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-ADDED ( n -- ) ( B: b1 b2 -- b3 )  DROP B+ ; S" " PRINTS -> TRUE }T
T{ : CHK-EITHER ( x -- 0 | x x )  ?DUP ; S" " PRINTS -> TRUE }T
T{ : CHK-SAME ( x -- x 0 | x x )  0 ; S" " PRINTS -> TRUE }T
T{ : CHK-SEVERAL ( x1 .. xn -- )  DROP 1 ; S" " PRINTS -> TRUE }T
T{ : CHK-ANY ( i*x xt -- j*x )  DROP 1 2 ; S" " PRINTS -> TRUE }T

TESTING which comments are stack comments

T{ : CHK-NOTE ( says hello )  1 ; S" " PRINTS -> TRUE }T
T{ : CHK-SECOND ( first ) ( -- )  1 ; S" CHK-SECOND says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-LATE  1 ( -- ) ; S" " PRINTS -> TRUE }T
T{ : CHK-UNCOMMENTED  1 2 ; S" " PRINTS -> TRUE }T
T{ :NONAME ( n -- )  DUP ; DROP S" :NONAME says ( n -- ) but leaves 2 items." MENTIONS -> TRUE }T
T{ : CHK-QUOTE ( -- xt )  [: ( n -- n*n )  DUP DUP * ;] ; S" The quotation in CHK-QUOTE says ( n -- n*n ) but leaves 2 items." MENTIONS -> TRUE }T
T{ : CHK-INNER ( -- xt )  [: DUP DUP * ;] ; S" " PRINTS -> TRUE }T

TESTING control flow

T{ : CHK-ABS ( n -- n' )  DUP 0< IF NEGATE THEN ; S" " PRINTS -> TRUE }T
T{ : CHK-SIGN ( n -- )  DUP 0< IF NEGATE THEN ; S" CHK-SIGN says ( n -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-ELSE ( n -- n )  IF 1 ELSE 2 3 THEN ; S" " PRINTS -> TRUE }T
T{ : CHK-COUNT ( n -- )  0 DO I . LOOP ; S" " PRINTS -> TRUE }T
T{ : CHK-PILE ( n -- )  0 DO I LOOP ; S" " PRINTS -> TRUE }T
T{ : CHK-LOOPED ( n -- n )  0 ?DO I . 2 +LOOP ; S" CHK-LOOPED says ( n -- n ) but leaves no items." MENTIONS -> TRUE }T
T{ : CHK-LEAVE ( n -- )  0 DO I 5 = IF LEAVE THEN LOOP 1 ; S" CHK-LEAVE says ( n -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-WHILE ( n -- n )  BEGIN DUP WHILE 1- REPEAT DROP ; S" CHK-WHILE says ( n -- n ) but leaves no items." MENTIONS -> TRUE }T
T{ : CHK-UNTIL ( n -- )  BEGIN 1- DUP 0= UNTIL ; S" CHK-UNTIL says ( n -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-FOREVER ( -- n )  BEGIN AGAIN ; S" " PRINTS -> TRUE }T
T{ : CHK-CASE ( n -- n )  CASE 1 OF ENDOF ENDCASE ; S" CHK-CASE says ( n -- n ) but leaves no items." MENTIONS -> TRUE }T
T{ : CHK-CASES ( n -- )  CASE 1 OF 1 ENDOF ENDCASE ; S" " PRINTS -> TRUE }T
T{ : CHK-EXIT ( n -- n n )  DUP 0= IF EXIT THEN 1- ; S" CHK-EXIT says ( n -- n n ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-EXITS ( n -- n n )  DUP 0= IF DROP EXIT THEN 1- ; S" " PRINTS -> TRUE }T
T{ : CHK-QUOTED-EXIT ( -- xt )  [: ( n -- n n )  DUP 0= IF EXIT THEN 1- ;] ; S" The quotation in CHK-QUOTED-EXIT says ( n -- n n ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-QUOTED-EXITS ( -- xt )  [: ( n -- n )  DUP 0= IF EXIT THEN 1- ;] ; S" " PRINTS -> TRUE }T
T{ : CHK-AHEAD ( -- )  AHEAD 1 THEN ; S" " PRINTS -> TRUE }T
T{ : CHK-FACTORIAL ( n -- n! )  DUP 1 > IF DUP 1- RECURSE * THEN ; S" " PRINTS -> TRUE }T
T{ : CHK-RECURSE ( n -- )  DUP IF 1- RECURSE ELSE DROP THEN 1 ; S" CHK-RECURSE says ( n -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-UNBALANCED ( n -- )  DUP IF 1- RECURSE THEN ; S" " PRINTS -> TRUE }T
T{ : CHK-THROW ( n -- n )  DUP 0< IF DROP -24 THROW THEN 1 ; S" CHK-THROW says ( n -- n ) but leaves 2 items." MENTIONS -> TRUE }T
T{ : CHK-NOTHROW ( -- )  0 THROW 1 ; S" CHK-NOTHROW says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-ABORT ( n -- )  IF 1 ABORT THEN ; S" " PRINTS -> TRUE }T
T{ : CHK-ABORTS ( n -- )  ABORT" Stopped" 1 ; S" CHK-ABORTS says ( n -- ) but leaves 1 item." MENTIONS -> TRUE }T

TESTING what words do

T{ : CHK-EXECUTE ( xt -- )  EXECUTE 1 ; S" " PRINTS -> TRUE }T
T{ : CHK-CATCH ( xt -- )  CATCH ; S" " PRINTS -> TRUE }T
T{ : CHK-PICK ( a b -- )  1 PICK ; S" " PRINTS -> TRUE }T
T{ : CHK-TWICE  2 * ; : CHK-USE ( n -- )  CHK-TWICE ; S" CHK-USE says ( n -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-WRONG ( n -- )  DUP DUP * ; : CHK-CALLER ( n -- )  CHK-WRONG ; S" CHK-CALLER" MENTIONS -> FALSE }T
T{ DEFER CHK-DEFERRED : CHK-DEFER ( -- )  CHK-DEFERRED 1 ; S" " PRINTS -> TRUE }T
T{ VARIABLE CHK-VARIABLE : CHK-VAR ( -- )  CHK-VARIABLE ; S" CHK-VAR says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ 1 VALUE CHK-VALUE : CHK-VAL ( n -- )  CHK-VALUE TO CHK-VALUE ; S" CHK-VAL says ( n -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ 1. 2VALUE CHK-2VALUE : CHK-2VAL ( -- d )  CHK-2VALUE 2DUP TO CHK-2VALUE ; S" " PRINTS -> TRUE }T
T{ 1E FVALUE CHK-FVALUE : CHK-FVAL ( -- )  CHK-FVALUE ; S" CHK-FVAL says ( -- ) but leaves 1 item on the floating-point stack." MENTIONS -> TRUE }T
T{ 7 CONSTANT CHK-SEVEN : CHK-CONST ( -- )  CHK-SEVEN ; S" CHK-CONST says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ 7. 2CONSTANT CHK-PAIR : CHK-2CONST ( -- d )  CHK-PAIR ; S" " PRINTS -> TRUE }T
T{ 7E FCONSTANT CHK-FSEVEN : CHK-FCONST ( F: -- r )  CHK-FSEVEN ; S" " PRINTS -> TRUE }T
T{ : CHK-ARRAY ( n "name" -- )  CREATE CELLS ALLOT DOES> ( n -- addr )  SWAP CELLS + ; S" " PRINTS -> TRUE }T
T{ 5 CHK-ARRAY CHK-ITEMS : CHK-ITEM ( -- )  2 CHK-ITEMS ; S" CHK-ITEM says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-CAPPED ( n "name" -- )  CREATE , DOES> ( n -- n' )  @ 2DUP > IF NIP EXIT THEN DROP ; S" " PRINTS -> TRUE }T
T{ 9 CHK-CAPPED CHK-CAP : CHK-CAPS ( -- )  1 CHK-CAP ; S" CHK-CAPS says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ BEGIN-STRUCTURE CHK-POINT FIELD: CHK-X END-STRUCTURE : CHK-PX ( -- )  0 CHK-X ; S" CHK-PX says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ SYNONYM CHK-EXEC EXECUTE : CHK-SYNONYM ( xt -- )  CHK-EXEC 1 ; S" " PRINTS -> TRUE }T
T{ SYNONYM CHK-DUP DUP : CHK-COPY ( n -- )  CHK-DUP ; S" CHK-COPY says ( n -- ) but leaves 2 items." MENTIONS -> TRUE }T
T{ : CHK-THEN ( -- )  POSTPONE THEN ; IMMEDIATE S" " PRINTS -> TRUE }T
T{ : CHK-POSTPONE ( -- )  POSTPONE DUP 1 ; S" CHK-POSTPONE says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-EVALUATE ( addr u -- )  EVALUATE 1 ; S" " PRINTS -> TRUE }T
T{ : CHK-BIG ( B: b -- b b )  BDUP 1 ; S" CHK-BIG says ( B: b -- b b ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-BIGGER ( n -- n )  BDUP ; S" " PRINTS -> TRUE }T

TESTING results that depend on success

T{ : CHK-REPORT ( n -- )  ?DUP IF . THEN ; S" " PRINTS -> TRUE }T
T{ : CHK-DIGIT ( char -- u )  DIGIT? IF ELSE 0 THEN ; S" " PRINTS -> TRUE }T
T{ : CHK-NODIGIT ( char -- )  DIGIT? IF ELSE 0 THEN ; S" CHK-NODIGIT says ( char -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-SKIP ( addr -- addr )  BEGIN DUP C@ DIGIT? WHILE DROP 1+ REPEAT ; S" " PRINTS -> TRUE }T
T{ : CHK-SKIPS ( addr -- )  BEGIN DUP C@ DIGIT? WHILE DROP 1+ REPEAT ; S" CHK-SKIPS says ( addr -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-READ ( addr u -- ) ( F: -- r )  >FLOAT IF ELSE 0E THEN ; S" " PRINTS -> TRUE }T
T{ : CHK-UNREAD ( addr u -- ) ( F: -- )  >FLOAT IF ELSE 0E THEN ; S" CHK-UNREAD says ( addr u -- ) ( F: -- ) but leaves 1 item on the floating-point stack." MENTIONS -> TRUE }T
T{ : CHK-FOUND ( addr u -- n )  FORTH-WORDLIST SEARCH-WORDLIST IF DROP THEN ; S" CHK-FOUND says ( addr u -- n ) but leaves no items." MENTIONS -> TRUE }T
T{ : CHK-UNTESTED ( x -- )  ?DUP DROP ; S" " PRINTS -> TRUE }T
T{ : CHK-UNTIL-ZERO ( x -- )  BEGIN ?DUP UNTIL ; S" " PRINTS -> TRUE }T

TESTING what compiled code does

T{ : CHK-DOUBLE ( -- d )  1. ; S" " PRINTS -> TRUE }T
T{ : CHK-REAL ( -- )  1.5E0 ; S" CHK-REAL says ( -- ) but leaves 1 item on the floating-point stack." MENTIONS -> TRUE }T
T{ : CHK-TEXT ( -- )  S" text" ; S" CHK-TEXT says ( -- ) but leaves 2 items." MENTIONS -> TRUE }T
T{ : CHK-COUNTED ( -- addr )  C" text" ; S" " PRINTS -> TRUE }T
T{ : CHK-CHAR ( -- )  [CHAR] A ; S" CHK-CHAR says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-TICK ( -- xt )  ['] DUP ; S" " PRINTS -> TRUE }T
T{ : CHK-PRINT ( -- )  ." text" ; S" " PRINTS -> TRUE }T
T{ : CHK-LITERAL ( -- )  [ 5 ] LITERAL ; S" CHK-LITERAL says ( -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-LOCALS ( a b -- c )  {: a b :} a b + ; S" " PRINTS -> TRUE }T
T{ : CHK-LOCAL ( a b -- )  {: a b :} a b + ; S" CHK-LOCAL says ( a b -- ) but leaves 1 item." MENTIONS -> TRUE }T
T{ : CHK-TO ( n -- )  0 {: a :} TO a ; S" " PRINTS -> TRUE }T

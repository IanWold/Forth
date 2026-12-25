\ Error: punctuation.fth:81:1: warning: 1+ replaces a built-in word. [redefined]
TESTING names made of operators

: <=> ( n1 n2 -- n3 )  2DUP < IF 2DROP -1 EXIT THEN  > IF 1 ELSE 0 THEN ;
: ** ( n1 n2 -- n3 )  1 SWAP 0 ?DO OVER * LOOP NIP ;
: % ( part whole -- percent )  100 SWAP */ ;
: == ( x1 x2 -- flag )  = ;
: & ( x1 x2 -- x3 )  AND ;
: | ( x1 x2 -- x3 )  OR ;
: ^ ( n1 n2 -- n3 )  ** ;
: ~ ( x1 -- x2 )  INVERT ;
: -- ( n -- n-1 )  1- ;
: |> ( x xt -- y )  EXECUTE ;
T{ 3 5 <=> 5 5 <=> 7 5 <=> -> -1 0 1 }T
T{ 2 10 ** 3 2 ^ -> 1024 9 }T
T{ 3 12 % -> 25 }T
T{ 4 4 == 4 5 == -> TRUE FALSE }T
T{ 12 10 & 12 10 | -> 8 14 }T
T{ 0 ~ -> -1 }T
T{ 5 -- -- -> 3 }T
T{ 9 ' -- |> 2 6 ' ** |> -> 8 64 }T

TESTING names that start like comments, strings and definitions

: (( ( -- )  ;
: )) ( -- )  ;
: \\ ( n1 n2 -- n3 )  / ;
: \N ( -- char )  10 ;
: (x ( -- n )  1 ;
: "" ( addr u -- )  [CHAR] " EMIT TYPE [CHAR] " EMIT ;
: '' ( -- char )  [CHAR] ' ;
: :) ( -- flag )  TRUE ;
: :( ( -- flag )  FALSE ;
: ;) ( n -- n+1 )  1+ ;
: .. ( n1 n2 -- )  SWAP N>S TYPE ." .." N>S TYPE ;
T{ (( 1 2 + )) -> 3 }T
T{ 7 2 \\ -> 3 }T
T{ \N (x -> 10 1 }T
T{ S" rain" S\" \"rain\"" ' "" PRINTS? -> TRUE }T
T{ '' -> 39 }T
T{ :) :( -> TRUE FALSE }T
T{ 1 ;) -> 2 }T
T{ 3 9 S" 3..9" ' .. PRINTS? -> TRUE }T

TESTING names with brackets and braces

: [] ( -- addr 0 )  PAD 0 ;
: {} ( -- n )  0 ;
: ][ ( n -- n )  NEGATE ;
: }{ ( -- n )  -1 ;
: [WIND] ( -- n )  3 ;
: <READING> ( -- n )  21 ;
T{ [] NIP {} 5 ][ }{ -> 0 0 -5 -1 }T
T{ [WIND] <READING> -> 3 21 }T

TESTING names that start with digits or number prefixes

: 24H ( -- n )  24 60 * 60 * ;
: 1ST ( x1 x2 -- x1 )  DROP ;
: 2ND ( x1 x2 -- x2 )  NIP ;
: $ ( cents -- )  ." $" 100 /MOD N>S TYPE ." ." 2 .R ;
T{ 24H -> 86400 }T
T{ 5 6 1ST 5 6 2ND -> 5 6 }T
T{ 1250 S" $12.50" ' $ PRINTS? -> TRUE }T
T{ $10 #10 %10 'a' -> 16 10 2 97 }T

TESTING names that are numbers in another base

: ADD ( n1 n2 -- n3 )  + ;
HEX
: SHIFTED ( -- n )  FACE 10 ADD ;
DECIMAL
T{ SHIFTED -> 64222 }T
T{ 1. -1. 1.5 -> 1 0 -1 -1 15 0 }T
T{ 1E3 F>S -2.5E0 F>S -> 1000 -2 }T

TESTING names that are numbers, until a marker forgets them

MARKER FORGET-STATUSES
: 404 ( -- addr u )  S" Not Found" ;
: 1+ ( n -- n+2 )  2 + ;
T{ 404 S" Not Found" COMPARE -> 0 }T
T{ 1 1+ -> 3 }T
FORGET-STATUSES
T{ 404 1 1+ -> 404 2 }T

TESTING names outside ASCII

: °C>°F ( c -- f )  9 5 */ 32 + ;
: Δ ( n1 n2 -- n3 )  - ABS ;
: 🌧? ( mm -- flag )  0> ;
: →°C ( f -- c )  32 - 5 9 */ ;
T{ 100 °C>°F -40 °C>°F -> 212 -40 }T
T{ 3 10 Δ -> 7 }T
T{ 0 🌧? 4 🌧? -> FALSE TRUE }T
T{ 212 →°C -> 100 }T
: 🌧→☀ ( mm -- mm' )  DUP 🌧? IF 1- THEN ;
T{ 3 🌧→☀ 0 🌧→☀ -> 2 0 }T

TESTING names separated by tabs

:	TABBED	( -- n )	9	;
T{	TABBED	->	9	}T

TESTING punctuation names inside definitions and ticks

: SHARE ( part whole -- percent )  % ;
: OPERATORS ( -- xt1 xt2 xt3 )  ['] <=> ['] \\ ['] "" ;
: EITHER ( x1 x2 -- x3 )  {: a b | c :}  a b | TO c  c ;
: @+ ( addr -- addr' x )  DUP CELL+ SWAP @ ;
: !! ( addr -- )  TRUE SWAP ! ;
VARIABLE #DRY
T{ 1 4 SHARE -> 25 }T
T{ 12 10 EITHER -> 14 }T
T{ #DRY !! #DRY @+ NIP -> TRUE }T
T{ OPERATORS -> ' <=> ' \\ ' "" }T
T{ S" %" FIND-NAME 0<> -> TRUE }T

T{ DEPTH FDEPTH -> 0 0 }T

CR .( End of punctuation corpus) CR

\ Check: punctuation.fth:81:1: warning: 1+ replaces a built-in word. [redefined]
\ Format: punctuation.fth:102:18: warning: A tab after the stack comment, not 2 spaces. [format]

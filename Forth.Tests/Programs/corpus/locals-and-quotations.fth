TESTING locals declared over several lines

: FEELS-LIKE ( c kmh -- c' )
    {: temperature
       wind
       | chill
       -- c' :}
    wind 5 / TO chill
    temperature chill - ;
T{ 2 20 FEELS-LIKE -> -2 }T

: RANGE ( n1 n2 n3 -- low high )  {: a b c -- low high :}
    a b MIN c MIN
    a b MAX c MAX ;
T{ 4 -2 9 RANGE -> -2 9 }T

TESTING locals named like words, numbers and punctuation

: DOUBLED ( n -- 2n )  {: DUP :}  DUP DUP + ;
: SWAPPED ( n1 n2 -- n2 n1 )  {: SWAP OVER :}  OVER SWAP ;
: TIMES-ITSELF ( n -- n*n )  {: 10 :}  10 10 * ;
: °C>°F ( c -- f )  {: °C :}  °C 9 5 */ 32 + ;
: 1ST-AND-2ND ( a b -- a+b )  {: 1st 2nd :}  1st 2nd + ;
: ARROWS ( n1 n2 -- n3 )  {: -> <- :}  -> <- - ;
T{ 4 DOUBLED -> 8 }T
T{ 1 2 SWAPPED -> 2 1 }T
T{ 7 TIMES-ITSELF -> 49 }T
T{ 100 °C>°F -> 212 }T
T{ 3 4 1ST-AND-2ND -> 7 }T
T{ 10 3 ARROWS -> 7 }T

TESTING a local named like the word it's in

: GUST ( kmh -- kmh' )  {: GUST :}  GUST 2* ;
: STORM ( kmh -- kmh' )  GUST GUST ;
T{ 5 GUST 5 STORM -> 10 20 }T

TESTING locals declared after some code

: SPAN ( addr u -- n )  OVER + SWAP {: end start :}  end start - ;
T{ PAD 12 SPAN -> 12 }T

TESTING LOCALS| with its items the other way round

: DIFFERENCE ( n1 n2 -- n3 )  LOCALS| second first |  first second - ;
T{ 10 4 DIFFERENCE -> 6 }T

TESTING TO on a local with the same name as a value

0 VALUE TOTAL
: SUM ( n1 n2 -- n3 )  {: a b | total :}  a b + TO total  total ;
: KEEP ( n -- )  TO TOTAL ;
T{ 3 4 SUM -> 7 }T
T{ TOTAL -> 0 }T
T{ 9 KEEP TOTAL -> 9 }T

TESTING quotations that hold the characters that end them

: NOISY ( -- xt )  [: ." ;] isn't the end ; nor is ]" ;] ;
: QUIET ( -- xt )
    [: \ the comment holds ;] but the quotation goes on
       ." still in" ( and ;] here too ) ;] ;
T{ S" ;] isn't the end ; nor is ]" NOISY PRINTS? -> TRUE }T
T{ S" still in" QUIET PRINTS? -> TRUE }T

TESTING nested quotations, each with its own locals

: NESTED ( n -- n' )
    {: x :}
    x [: {: x :} x [: {: x :} x 1+ ;] EXECUTE 10 * ;] EXECUTE
    x + ;
T{ 2 NESTED -> 32 }T

TESTING a name in a quotation that a local outside it hides

100 VALUE LIMIT
: CLAMPER ( limit -- xt n )  {: limit :}  [: limit MIN ;]  limit ;
T{ 500 CLAMPER SWAP 250 SWAP EXECUTE -> 500 100 }T

TESTING quotations with loops, recursion and exits

: COUNTDOWN ( n -- xt )  DROP [: DUP 0> IF DUP 1- RECURSE THEN ;] ;
T{ 3 0 COUNTDOWN EXECUTE -> 3 2 1 0 }T
: FIRST-DRY ( -- n )  [: 10 0 DO I 3 = IF I UNLOOP EXIT THEN LOOP -1 ;] EXECUTE ;
T{ FIRST-DRY -> 3 }T

TESTING quotations given to words that run them for each item

VECTOR VALUE RAINFALL
4 RAINFALL PUSH  0 RAINFALL PUSH  12 RAINFALL PUSH  7 RAINFALL PUSH
: WET-DAYS ( v -- n )  [: 0> ;] FILTER  DUP @ SWAP FREE THROW ;
: TOTAL-RAIN ( v -- n )  0 SWAP [: {: sum mm :} sum mm + ;] REDUCE ;
: IN-INCHES ( v -- v' )  [: 10 * 254 / ;] MAP ;
T{ RAINFALL WET-DAYS -> 3 }T
T{ RAINFALL TOTAL-RAIN -> 23 }T
T{ RAINFALL IN-INCHES DUP TOTAL-RAIN SWAP FREE THROW -> 0 }T
RAINFALL FREE THROW

TESTING locals in :NONAME and in DOES>

:NONAME ( a b -- n )  {: a b :}  a b * ; CONSTANT AREA
T{ 3 4 AREA EXECUTE -> 12 }T
: SCALED ( n "name" -- )  CREATE ,  DOES> ( n -- n' )  @ {: n factor :}  n factor * ;
3 SCALED TRIPLE
T{ 5 TRIPLE -> 15 }T

T{ DEPTH FDEPTH -> 0 0 }T

CR .( End of locals and quotations corpus) CR

\ Check: locals-and-quotations.fth:105:6: note: TRIPLE: Unable to recognize word. [-13]
\ Format: locals-and-quotations.fth:4:1: note: Left as written through line 7, since its {: locals go over several lines. [format]
\ Format: locals-and-quotations.fth:62:1: warning: Indented 7 spaces, not 8. [format]
\ Format: locals-and-quotations.fth:104:1: note: Left as written, since it uses SCALED, which reads the text after it. [format]

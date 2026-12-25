\ Sizes: 1 20

200000 CONSTANT REQUESTS
50000 CONSTANT STATIONS
VECTOR VALUE TIMES
VECTOR VALUE STATUSES
VECTOR VALUE NETWORK
VARIABLE STEP

: NEXT ( -- u )  STEP @ 1103515245 * 12345 + $7FFFFFFF AND  DUP STEP ! ;
: STATION ( -- vector )  VECTOR  8 0 DO  NEXT 100 MOD 41 -  OVER PUSH  LOOP ;
: RECORD ( -- )
    1 STEP !
    REQUESTS 0 DO  NEXT 2000 MOD TIMES PUSH  NEXT 100 MOD 97 > IF  503  ELSE  200  THEN  STATUSES PUSH  LOOP
    STATIONS 0 DO  STATION NETWORK PUSH  LOOP ;

: SLOW? ( ms -- flag )  500 > ;
: STUCK? ( ms -- flag )  1990 > ;
: FAILED? ( status -- flag )  500 >= ;
: CLASS ( status -- addr u )  100 / 5 = IF  S" 5xx"  ELSE  S" 2xx"  THEN ;
: FREE-GROUP ( addr u vector -- )  NIP NIP FREE THROW ;
: UNGROUP ( table -- )  DUP ['] FREE-GROUP EACH-KEY  FREE THROW ;
: REPORT ( -- u1 u2 flag u3 )
    TIMES ['] SLOW? COUNT-IF
    TIMES ['] STUCK? FIND-NTH DROP
    STATUSES ['] FAILED? ANY?
    STATUSES ['] CLASS GROUP-BY  S" 5xx" 2 PICK TABLE@ DROP @  SWAP UNGROUP ;

: SENSIBLE? ( n -- flag )  -40 60 WITHIN ;
: WORKING? ( station -- flag )  ['] SENSIBLE? ALL? ;
: CHECK ( -- u )  NETWORK ['] WORKING? COUNT-IF ;

: BENCHMARK ( n -- )
    RECORD
    0 ?DO  REPORT 2DROP 2DROP  CHECK DROP  LOOP
    CHECK 46093 <> ABORT" Wrong number of working stations"
    REPORT
    3968 <> ABORT" Wrong number of failed requests"
    0= ABORT" Wrong answer for any failed"
    509 <> ABORT" Wrong first stuck request"
    149774 <> ABORT" Wrong number of slow requests" ;

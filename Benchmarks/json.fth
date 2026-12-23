\ Sizes: 1000 500000

ALSO JSON
VARIABLE OUT
0 VALUE DOCUMENT

: HUMIDITY ( n1 -- n2 )  30 MOD 40 + ;
: READING ( n -- )
    OUT JSON{
        S" station" OUT JSON-KEY  DUP 7 MOD OUT JSON#
        S" humidity" OUT JSON-KEY  HUMIDITY OUT JSON#
    OUT }JSON ;
: SETUP ( n -- )
    OUT JSON[  0 ?DO  I READING  LOOP  OUT ]JSON
    OUT $@ S" readings.json" SPIT-FILE  OUT $FREE ;
: READ-DOCUMENT ( -- )  S" readings.json" SLURP-FILE  2DUP S>JSON TO DOCUMENT  DROP FREE THROW ;
: LAST-HUMIDITY ( n1 -- n2 )  1- S" [%d].humidity" FORMAT DOCUMENT JSON@ ;
: BENCHMARK ( n -- )
    READ-DOCUMENT
    S" " DOCUMENT JSON-COUNT OVER <> ABORT" Wrong count of readings"
    DUP LAST-HUMIDITY  SWAP 1- HUMIDITY <> ABORT" Wrong humidity"
    DOCUMENT FREE THROW ;

\ Sizes: 1000 1000000

0 VALUE LINES

: HUMIDITY ( n1 -- n2 )  30 MOD 40 + ;
: READING ( n -- addr u )  DUP 7 MOD  OVER HUMIDITY  S" Reading %d from station %d: humidity %d%%" FORMAT ;
: SETUP ( n -- )
    S" lines.txt" W/O CREATE-FILE THROW TO LINES
    0 ?DO  I READING LINES WRITE-LINE THROW  LOOP
    LINES CLOSE-FILE THROW ;
: ADD-HUMIDITY ( n1 addr u -- n2 )
    S" humidity (\d+)%" MATCH? 0= ABORT" No match"  1 GROUP S>N? DROP + ;
: EXPECTED ( n -- total )  0 SWAP 0 ?DO  I HUMIDITY +  LOOP ;
: BENCHMARK ( n -- )
    S" lines.txt" R/O OPEN-FILE THROW TO LINES
    0 LINES ['] ADD-HUMIDITY EACH-LINE  LINES CLOSE-FILE THROW
    SWAP EXPECTED <> ABORT" Wrong total humidity" ;

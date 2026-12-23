\ Sizes: 1000 1000000

0 VALUE LINES

: READING ( n -- addr u )  DUP 7 MOD  OVER 30 MOD 40 +  S" Reading %d from station %d: humidity %d%%" FORMAT ;
: SETUP ( n -- )
    S" lines.txt" W/O CREATE-FILE THROW TO LINES
    0 ?DO  I READING LINES WRITE-LINE THROW  LOOP
    LINES CLOSE-FILE THROW ;
: COUNT-LINE ( n1 addr u -- n2 )  2DROP 1+ ;
: BENCHMARK ( n -- )
    S" lines.txt" R/O OPEN-FILE THROW TO LINES
    0 LINES ['] COUNT-LINE EACH-LINE  LINES CLOSE-FILE THROW
    <> ABORT" Wrong count of lines" ;

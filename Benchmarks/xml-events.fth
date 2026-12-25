\ Sizes: 1000 500000

ALSO XML
0 VALUE READINGS
VARIABLE COUNTED

: HUMIDITY ( n1 -- n2 )  30 MOD 40 + ;
: READING ( n -- addr u )  DUP 7 MOD  SWAP HUMIDITY  S\"   <reading station=\"%d\"><humidity>%d</humidity></reading>" FORMAT ;
: SETUP ( n -- )
    S" readings.xml" W/O CREATE-FILE THROW TO READINGS
    S" <readings>" READINGS WRITE-LINE THROW
    0 ?DO  I READING READINGS WRITE-LINE THROW  LOOP
    S" </readings>" READINGS WRITE-LINE THROW
    READINGS CLOSE-FILE THROW ;
: ?READING ( addr u xml n -- )  NIP XML-START = IF  S" reading" COMPARE 0= IF  1 COUNTED +!  THEN  ELSE  2DROP  THEN ;
: BENCHMARK ( n -- )
    0 COUNTED !
    S" readings.xml" R/O OPEN-FILE THROW TO READINGS
    READINGS ['] ?READING EACH-XML-EVENT  READINGS CLOSE-FILE THROW
    COUNTED @ <> ABORT" Wrong count of readings" ;

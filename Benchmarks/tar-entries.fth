\ Sizes: 200 2000

CREATE CHUNK 4096 CHARS ALLOT
VARIABLE FILES
VARIABLE BYTES

: READING ( n -- addr u )  DUP 7 MOD  OVER 30 MOD 40 +  S" Reading %d from station %d: humidity %d%%" FORMAT ;
: DAY ( n -- )
    S" days/%04d.txt" FORMAT W/O CREATE-FILE THROW
    50 0 DO  I READING 2 PICK WRITE-LINE THROW  LOOP
    CLOSE-FILE THROW ;
: SETUP ( n -- )
    S" days" MAKE-DIR THROW
    0 ?DO  I DAY  LOOP
    S" tar" S" czf" S" days.tar.gz" S" days" 4 RUN  DROP FREE THROW ;
: READ-ENTRY ( addr u fileid -- )
    >R 2DROP  1 FILES +!
    BEGIN  CHUNK 4096 R@ READ-FILE THROW  ?DUP WHILE  BYTES +!  REPEAT
    R> DROP ;
: BENCHMARK ( n -- )
    0 FILES !  0 BYTES !
    S" days.tar.gz" R/O BIN OPEN-FILE THROW  DUP ['] READ-ENTRY EACH-TAR-ENTRY  CLOSE-FILE THROW
    FILES @ <> ABORT" Wrong count of files"
    BYTES @ 0= ABORT" No bytes read" ;

\ Output: Before
\ Output: started
\ Output: middle
\ Output: sorted 1
\ Output: sorted 2
\ Output: ended
\ Output: Closed 0
TEMP-DIR SAVE-MEM 2CONSTANT SCRATCH
: READY? ( -- flag )  SCRATCH S" ready" PATH-JOIN FILE-EXISTS? ;
: SHOUT ( -- )
    S" sh" S" -c" S" echo started; touch ready; sort; echo ended" 3 W/O OPEN-PROGRAM THROW
    BEGIN READY? 0= WHILE 10 MS REPEAT
    ." middle" CR
    S" sorted 2" 2 PICK WRITE-LINE THROW  S" sorted 1" 2 PICK WRITE-LINE THROW
    CLOSE-PIPE THROW ." Closed " $? . CR ;
." Before" CR
SCRATCH ' SHOUT PROGRAM-DIR-EXECUTE
SCRATCH DELETE-TREE THROW

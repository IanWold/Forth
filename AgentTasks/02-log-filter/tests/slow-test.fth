400000 CONSTANT REQUESTS
1090 CONSTANT LIMIT

VARIABLE EXPECTED
VARIABLE #SLOW
0 VALUE LOG

: DURATION ( i -- ms )  7919 * 1100 MOD ;
: STATUS ( i -- n )  101 MOD 0= IF  500  ELSE  200  THEN ;

: REQUEST ( i -- addr u )
    DUP 3 MOD 0= IF  DROP S" GET /timetable" EXIT  THEN
    DUP 3 MOD 1 = IF  DROP S" POST /bookings" EXIT  THEN
    S" GET /bookings/%d" FORMAT ;

: LOG-LINE ( i -- addr u )
    >R  R@ 60 / 60 MOD  R@ 60 MOD  R@ REQUEST  R@ STATUS  R> DURATION
    S" 2026-12-14T09:%02d:%02dZ %s %d %dms" FORMAT ;

: EXPECT ( addr u -- )  EXPECTED $+!  S\" \n" EXPECTED $+!  1 #SLOW +! ;

: WRITE-LOG ( -- )
    S" large.log" W/O CREATE-FILE THROW TO LOG
    REQUESTS 0 DO
        I LOG-LINE  2DUP LOG WRITE-LINE THROW
        I DURATION LIMIT < IF  2DROP  ELSE  EXPECT  THEN
    LOOP
    LOG CLOSE-FILE THROW
    #SLOW @ REQUESTS LIMIT S\" %d of %d requests took %dms or more.\n" FORMAT EXPECTED $+! ;

: SLOW-REQUESTS ( -- addr u )  S" ians-forth" S" slow.fth" S" large.log" LIMIT N>S 4 RUN ;

: SAME-AS-EXPECTED? ( addr u -- flag )  2DUP EXPECTED $@ COMPARE 0=  -ROT DROP FREE THROW ;

WRITE-LOG

TESTING a log too big to read into memory at once
T{ S" large.log" R/O OPEN-FILE THROW  DUP FILE-SIZE THROW  ROT CLOSE-FILE THROW  D>S 1 24 LSHIFT > -> TRUE }T
T{ SLOW-REQUESTS SAME-AS-EXPECTED? $? -> TRUE 0 }T

S" large.log" DELETE-FILE THROW
EXPECTED $FREE

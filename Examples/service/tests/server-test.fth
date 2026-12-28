REQUIRE ../server.fth
ALSO NET

: TEST-TEMPLATES ( -- addr u )  S" ../templates" ;
TEST-TEMPLATES TO TEMPLATE-FOLDER
LOAD-TEMPLATES

: DATA ( -- addr u )  S" data" ;
DATA TO FOLDER

MEMORY-SYSTEM VALUE READINGS
: WRITE-READINGS ( -- )
    DATA MAKE-DIR THROW
    S\" 2026-12-14T09:30:00Z,garden,52\n2026-12-14T09:30:00Z,shed,47\n2026-12-14T09:31:00Z,garden,59\n" S" data/2026-12-14.csv.gz" APPEND-READINGS ;
READINGS ' WRITE-READINGS FILE-SYSTEM-EXECUTE

VARIABLE LOGGED
VARIABLE PLAIN
: UNSTAMP ( addr u -- )  21 /STRING PLAIN $+!  S\" \n" PLAIN $+! ;
: LOG-LINES ( -- addr u )  PLAIN $FREE  LOGGED $@ S>FILE DUP ['] UNSTAMP EACH-LINE CLOSE-FILE THROW  LOGGED $FREE  PLAIN $@ ;
LOGGED $>FILE TO LOG-FID

1 CHANNEL VALUE STOPS
TASK SERVICE  SERVICE CONSTRUCT
0 VALUE PORT
: STARTED ( n1 n2 -- )  OVER TO PORT  READINGS [: STOPS 3 ['] SERVE-READINGS SERVICE START-TASK-WITH ;] FILE-SYSTEM-EXECUTE ;
: STOPPED ( n -- )  STOPS SEND  SERVICE JOIN ;

: CALL ( -- fileid )
    50 0 DO  S" localhost" PORT ['] OPEN-SOCKET CATCH 0= IF  UNLOOP EXIT  THEN  DROP 2DROP  20 MS  LOOP
    S" localhost" PORT OPEN-SOCKET ;
: ASK ( addr u fileid -- )  WRITE-LINE THROW ;

CREATE LINE  LONGEST 2 + ALLOT
VARIABLE HEARD
: HEARD-LINE ( fileid -- flag )  LINE LONGEST 2 + ROT 2000 ['] READ-LINE TIMEOUT-EXECUTE THROW  DUP IF  LINE ROT HEARD $+!  S\" \n" HEARD $+!  ELSE  NIP  THEN ;
: HEAR ( fileid -- addr u )  HEARD $FREE  BEGIN  DUP HEARD-LINE WHILE  HEARD $@ S\" \n\n" STRING-SUFFIX? UNTIL  ELSE  S" [end]" HEARD $+!  THEN  DROP  HEARD $@ ;
: HEAR-LINE ( fileid -- addr u )  HEARD $FREE  HEARD-LINE 0= IF  S" [end]" HEARD $+!  THEN  HEARD $@ ;
: ENDED? ( fileid -- flag )  HEARD $FREE  HEARD-LINE 0= ;

TESTING a conversation

0 VALUE ALICE
0 VALUE BOB
T{ 8791 8 STARTED  CALL TO ALICE -> }T
T{ S" latest" ALICE ASK  ALICE HEAR S\" Latest readings, on 2026-12-14\nStation  Humidity  Time\ngarden        59%  09:31 UTC\nshed          47%  09:30 UTC\n\n" STR= -> TRUE }T
T{ S" json stations" ALICE ASK  ALICE HEAR-LINE S\" {\"day\":\"2026-12-14\",\"stations\":[{\"name\":\"garden\",\"readings\":2},{\"name\":\"shed\",\"readings\":1}]}\n" STR= -> TRUE }T
T{ S"    " ALICE ASK  S" day shed 2026-12-14" ALICE ASK  ALICE HEAR S\" shed on 2026-12-14, 1 reading\n" STRING-PREFIX? -> TRUE }T
T{ S" day shed 2026-12-15" ALICE ASK  ALICE HEAR S\" error: No readings on 2026-12-15.\n\n" STR= -> TRUE }T
T{ S" quit" ALICE ASK  ALICE ENDED? -> TRUE }T
T{ ALICE CLOSE-SOCKET -> }T
T{ LOG-LINES S\" INFO Listening task=SERVICE port=8791 connections=8\nINFO Answered task=CONVERSE request=latest\nINFO Answered task=CONVERSE request=\"json stations\"\nINFO Answered task=CONVERSE request=\"day shed 2026-12-14\"\nINFO Answered task=CONVERSE request=\"day shed 2026-12-15\"\nINFO Closed a connection task=CONVERSE reason=quit\n" STR= -> TRUE }T

TESTING two connections at once

T{ CALL TO ALICE  CALL TO BOB -> }T
T{ S" stations" BOB ASK  BOB HEAR S\" Stations, on 2026-12-14\n" STRING-PREFIX? -> TRUE }T
T{ S" latest" ALICE ASK  ALICE HEAR S\" Latest readings, on 2026-12-14\n" STRING-PREFIX? -> TRUE }T
T{ S" quit" BOB ASK  BOB ENDED?  S" quit" ALICE ASK  ALICE ENDED? -> TRUE TRUE }T
T{ ALICE CLOSE-SOCKET  BOB CLOSE-SOCKET  LOG-LINES NIP 0> -> TRUE }T

TESTING a request that's too long

T{ CALL TO ALICE -> }T
CREATE LONG-REQUEST  300 ALLOT  LONG-REQUEST 300 CHAR x FILL
T{ LONG-REQUEST 300 ALICE ASK  ALICE HEAR S\" error: Requires a request of at most 256 characters.\n\n" STR= -> TRUE }T
T{ ALICE ENDED? -> TRUE }T
T{ ALICE CLOSE-SOCKET  LOG-LINES S\" INFO Closed a connection task=CONVERSE reason=too-long\n" STR= -> TRUE }T

TESTING stopping with a connection open

T{ CALL TO ALICE  S" help" ALICE ASK  ALICE HEAR NIP 0> -> TRUE }T
T{ 15 STOPPED -> }T
T{ ALICE ENDED? -> TRUE }T
T{ ALICE CLOSE-SOCKET -> }T
T{ S" localhost" PORT ' OPEN-SOCKET CATCH NIP NIP NIP -> -274 }T
T{ LOG-LINES S\" INFO Answered task=CONVERSE request=help\nINFO Stopped task=SERVICE signal=15\n" STR= -> TRUE }T

TESTING a busy service

300 TO IDLE
T{ 8792 1 STARTED  CALL TO ALICE -> }T
T{ S" latest" ALICE ASK  ALICE HEAR NIP 0> -> TRUE }T
T{ CALL TO BOB  BOB HEAR S\" error: Busy, so try again soon.\n\n" STR= -> TRUE }T
T{ BOB ENDED? -> TRUE }T
T{ BOB CLOSE-SOCKET -> }T

TESTING an idle connection

T{ ALICE ENDED? -> TRUE }T
T{ ALICE CLOSE-SOCKET -> }T
T{ 2 STOPPED -> }T
T{ LOG-LINES S\" INFO Listening task=SERVICE port=8792 connections=1\nINFO Answered task=CONVERSE request=latest\nINFO Closed a connection task=ACCEPTOR reason=busy\nINFO Closed a connection task=CONVERSE reason=idle\nINFO Stopped task=SERVICE signal=2\n" STR= -> TRUE }T

LOG-FID CLOSE-FILE THROW  STDERR TO LOG-FID
LOGGED $FREE  PLAIN $FREE  HEARD $FREE
STOPS FREE THROW
READINGS FREE THROW
PREVIOUS

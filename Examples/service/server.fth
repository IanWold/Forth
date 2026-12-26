REQUIRE answers.fth
ALSO NET

256 CONSTANT LONGEST
30000 VALUE IDLE

: QUIT? ( addr u -- flag )  TRIM S" quit" COMPARE 0= ;

: BLANK? ( addr u -- flag )  TRIM NIP 0= ;

: REPLY ( addr u fileid -- )  >R ANSWER  OVER SWAP R> WRITE-FILE  SWAP FREE THROW  THROW ;

: REFUSE ( addr u fileid -- )  WRITE-FILE DROP ;

: CLOSING ( addr u -- )  S" reason" LOG-FIELD  S" Closed a connection" LOG-INFO ;

: TALK ( fileid buffer -- )
    {: socket buffer :}
    BEGIN  buffer LONGEST 1+ socket IDLE ['] READ-LINE TIMEOUT-EXECUTE THROW  WHILE
        DUP LONGEST > IF
            DROP  S\" error: Requires a request of at most 256 characters.\n\n" socket REFUSE  S" too-long" CLOSING  EXIT
        THEN
        buffer SWAP  2DUP BLANK? IF  2DROP  ELSE
            2DUP QUIT? IF  2DROP S" quit" CLOSING  EXIT  THEN
            2DUP socket REPLY  S" request" LOG-FIELD  S" Answered" LOG-INFO
        THEN
    REPEAT  DROP  S" closed" CLOSING ;

: CONVERSE ( fileid -- )
    DUP CLOSE-LATER DROP
    LONGEST 1+ ['] TALK ['] ALLOCATE-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP -299 = IF  THROW  THEN
        DUP -292 = IF  DROP S" idle" CLOSING  ELSE  ERROR$ S" error" LOG-FIELD  S" failed" S" reason" LOG-FIELD  S" Closed a connection" LOG-WARN  THEN
    THEN ;

: SLOT ( slots n -- task )  /TASK * + ;

: BUSY? ( task -- flag )  TASK-STATE  DUP TASK-RUNNING =  SWAP TASK-WAITING =  OR ;

: FREE-SLOT ( slots n -- task flag )
    {: slots n :}
    n 0 ?DO  slots I SLOT  DUP BUSY? 0= IF  TRUE UNLOOP EXIT  THEN  DROP  LOOP
    0 FALSE ;

: HAND-OFF ( slots n fileid -- slots n )
    >R  2DUP FREE-SLOT IF
        R> SWAP >R  1 ['] CONVERSE R> START-TASK-WITH
    ELSE
        DROP  S\" error: Busy, so try again soon.\n\n" R@ REFUSE  S" busy" CLOSING  R> CLOSE-SOCKET
    THEN ;

: ACCEPTING ( server slots n -- )
    {: server slots n :}
    BEGIN  slots n  server ACCEPT-SOCKET HAND-OFF  2DROP  AGAIN ;

TASK ACCEPTOR  ACCEPTOR CONSTRUCT

: STOP-SLOTS ( slots n -- )  0 ?DO  DUP I SLOT  DUP BUSY? IF  KILL  ELSE  DROP  THEN  LOOP  DROP ;

: SERVING ( stop server slots n -- n )
    {: stop server slots n :}
    server slots n 3 ['] ACCEPTING ACCEPTOR START-TASK-WITH
    stop RECEIVE DROP
    ACCEPTOR KILL  slots n STOP-SLOTS ;

: OPEN-SLOTS ( n -- slots )
    DUP /TASK * ALLOCATE THROW  DUP FREE-LATER DROP
    SWAP 0 ?DO  DUP I SLOT CONSTRUCT  LOOP ;

: LISTENING ( n1 n2 stop -- n3 )
    {: port n stop :}
    port CREATE-SERVER  DUP ['] CLOSE-SERVER EXECUTE-LATER DROP
    n OPEN-SLOTS  {: server slots :}
    port S" port" LOG-FIELD#  n S" connections" LOG-FIELD#  S" Listening" LOG-INFO
    stop server slots n ['] SERVING TASK-GROUP-EXECUTE ;

: SERVE-READINGS ( n1 n2 stop -- )
    ['] LISTENING SCOPE-EXECUTE
    S" signal" LOG-FIELD#  S" Stopped" LOG-INFO ;

PREVIOUS

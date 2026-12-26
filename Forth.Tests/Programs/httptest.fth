REQUIRE net
ALSO NET

TESTING the net package's HTTP words against a server in a task

0 CREATE-SERVER VALUE WEB-LISTENER
WEB-LISTENER SERVER-PORT CONSTANT WEB-PORT
CREATE WEB-LINE 4096 CHARS ALLOT
CREATE WEB-BYTES 256 CHARS ALLOT
:NONAME ( -- )  256 0 DO  I WEB-BYTES I CHARS + C!  LOOP ; EXECUTE
VARIABLE WEB-METHOD
VARIABLE WEB-PATH
VARIABLE WEB-HEADERS
VARIABLE WEB-BODY
VARIABLE WEB-REPLY
VARIABLE WEB-LENGTH

: WEB-HEARD ( fileid -- addr u )
    WEB-LINE 4096 ROT READ-LINE THROW DROP  WEB-LINE SWAP
    DUP IF  2DUP 1- CHARS + C@ 13 = IF  1-  THEN  THEN ;

: WEB-ASKED ( addr u -- )
    2DUP BL SCAN {: line lines rest rests :}
    line lines rests - WEB-METHOD $!
    rest rests 1 /STRING  2DUP BL SCAN NIP -  WEB-PATH $! ;

: WEB-HEADER ( addr u -- )
    2DUP WEB-HEADERS $+!  S\" \n" WEB-HEADERS $+!
    2DUP 15 MIN S" Content-Length:" CAPSCOMPARE IF  2DROP EXIT  THEN
    15 /STRING TRIM  0. 2SWAP >NUMBER 2DROP DROP  WEB-LENGTH ! ;

: WEB-READ ( fileid -- )
    {: fid :}
    WEB-HEADERS $FREE  WEB-BODY $FREE  0 WEB-LENGTH !
    fid WEB-HEARD WEB-ASKED
    BEGIN  fid WEB-HEARD DUP  WHILE  WEB-HEADER  REPEAT  2DROP
    BEGIN  WEB-BODY $@ NIP WEB-LENGTH @ <  WHILE
        WEB-LINE  WEB-LENGTH @ WEB-BODY $@ NIP - 4096 MIN  fid READ-FILE THROW
        DUP 0= IF  DROP EXIT  THEN
        WEB-LINE SWAP WEB-BODY $+!
    REPEAT ;

: WEB-MATCH ( addr1 u1 addr2 u2 -- addr1 u1 )
    {: name names line lines :}
    line lines 2DUP [CHAR] : SCAN NIP - TRIM name names CAPSCOMPARE 0= IF
        line lines [CHAR] : SCAN 1 /STRING TRIM WEB-REPLY $!
    THEN
    name names ;

: WEB-VALUE ( addr u -- )  WEB-REPLY $FREE  WEB-HEADERS $@ 10 ['] WEB-MATCH SPLIT 2DROP ;

: WEB-ANSWER ( addr1 u1 addr2 u2 n fileid -- )
    {: body bodies extra extras status fid :}
    status bodies extra extras
    S\" HTTP/1.1 %d Answered\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: %d\r\nConnection: close\r\n%s\r\n" FORMAT
    fid WRITE-FILE THROW
    WEB-METHOD $@ S" HEAD" COMPARE IF  body bodies fid WRITE-FILE THROW  THEN ;

: WEB-PATH? ( addr u -- flag )  WEB-PATH $@ COMPARE 0= ;

: WEB-DISPATCH ( fileid -- )
    {: fid :}
    S" /hello" WEB-PATH? IF  S" Hello, world!" S" " 200 fid WEB-ANSWER EXIT  THEN
    S" /echo" WEB-PATH? IF  WEB-METHOD $@ WEB-BODY $@ S" %s %s" FORMAT WEB-REPLY $!  WEB-REPLY $@ S" " 200 fid WEB-ANSWER EXIT  THEN
    WEB-PATH $@ S" /header/" STRING-PREFIX? IF  WEB-PATH $@ 8 /STRING WEB-VALUE  WEB-REPLY $@ S" " 200 fid WEB-ANSWER EXIT  THEN
    S" /bytes" WEB-PATH? IF  WEB-BYTES 256 S" " 200 fid WEB-ANSWER EXIT  THEN
    S" /twice" WEB-PATH? IF  S" Twice" S\" X-Twice: one\r\nX-Twice: two\r\n" 200 fid WEB-ANSWER EXIT  THEN
    S" /redirect" WEB-PATH? IF  S" " S\" Location: /hello\r\n" 302 fid WEB-ANSWER EXIT  THEN
    S" /slow" WEB-PATH? IF  1000 MS  S" Done" S" " 200 fid WEB-ANSWER EXIT  THEN
    S" Not found" S" " 404 fid WEB-ANSWER ;

: WEB-SERVE-ONE ( fileid -- )  DUP WEB-READ WEB-DISPATCH ;
: WEB-GUARDED ( fileid -- )  ['] WEB-SERVE-ONE CATCH IF  DROP  THEN ;
: WEB-RUN ( -- )  WEB-LISTENER ['] WEB-GUARDED SERVE-ON ;

TASK WEB-SERVER  WEB-SERVER CONSTRUCT
' WEB-RUN WEB-SERVER START-TASK

VARIABLE WEB-PAGE
: WEB ( addr u -- addr2 u2 )  WEB-PORT -ROT S" http://localhost:%d%s" FORMAT ;
: WEB-KEEP ( addr u n -- n )  >R 2DUP WEB-PAGE $! DROP FREE THROW R> ;
: WEB-GOT ( -- addr u )  WEB-PAGE $@ ;
: WEB-ASK ( addr u -- n )  WEB HTTP-GET WEB-KEEP ;

T{ S" /hello" WEB-ASK WEB-GOT S" Hello, world!" COMPARE 0= -> 200 TRUE }T
T{ S" /missing" WEB-ASK WEB-GOT S" Not found" COMPARE 0= -> 404 TRUE }T
T{ S" /redirect" WEB-ASK WEB-GOT S" Hello, world!" COMPARE 0= -> 200 TRUE }T
T{ S" café ☕" S" /echo" WEB HTTP-POST WEB-KEEP WEB-GOT S" POST café ☕" COMPARE 0= -> 200 TRUE }T
CREATE WEB-ODD  2 CHARS ALLOT  CHAR a WEB-ODD C!  $D800 WEB-ODD CHAR+ C!
T{ WEB-ODD 2 S" /echo" WEB HTTP-POST WEB-KEEP WEB-GOT 2DUP 6 MIN S" POST a" COMPARE 0= -ROT 1- CHARS + C@ -> 200 TRUE $FFFD }T
T{ S" Ada" S" /echo" WEB HTTP-PUT WEB-KEEP WEB-GOT S" PUT Ada" COMPARE 0= -> 200 TRUE }T
T{ S" Ada" S" /echo" WEB HTTP-PATCH WEB-KEEP WEB-GOT S" PATCH Ada" COMPARE 0= -> 200 TRUE }T
T{ S" " S" /echo" WEB HTTP-POST WEB-KEEP WEB-GOT S" POST " COMPARE 0= -> 200 TRUE }T
T{ S" /echo" WEB HTTP-DELETE WEB-KEEP WEB-GOT S" DELETE " COMPARE 0= -> 200 TRUE }T
T{ S" body" S" /echo" WEB S" options" HTTP-REQUEST WEB-KEEP WEB-GOT S" OPTIONS body" COMPARE 0= -> 200 TRUE }T
T{ S" " S" /hello" WEB S" HEAD" HTTP-REQUEST WEB-KEEP WEB-GOT NIP S" Content-Length" HTTP-HEADER@ S" 13" COMPARE 0= -> 200 0 TRUE }T

TESTING HTTP-HEADER and HTTP-HEADER@ against a server in a task

T{ S" /header/User-Agent" WEB-ASK WEB-GOT S" ians-forth" COMPARE 0= -> 200 TRUE }T
T{ S" X-Test: yes" HTTP-HEADER S" /header/X-Test" WEB-ASK WEB-GOT S" yes" COMPARE 0= -> 200 TRUE }T
T{ S" /header/X-Test" WEB-ASK WEB-GOT NIP -> 200 0 }T
T{ S" User-Agent: tester" HTTP-HEADER S" /header/User-Agent" WEB-ASK WEB-GOT S" tester" COMPARE 0= -> 200 TRUE }T
T{ S" Content-Type: application/json" HTTP-HEADER S" {}" S" /header/Content-Type" WEB HTTP-POST WEB-KEEP WEB-GOT S" application/json" COMPARE 0= -> 200 TRUE }T
: WEB-HEADER-THEN-FAIL ( -- )  S" X-Test: yes" HTTP-HEADER  7 THROW ;
T{ ' WEB-HEADER-THEN-FAIL CATCH S" /header/X-Test" WEB-ASK WEB-GOT NIP -> 7 200 0 }T
T{ S" /hello" WEB-ASK S" content-type" HTTP-HEADER@ S" text/plain; charset=utf-8" COMPARE 0= -> 200 TRUE }T
T{ S" /twice" WEB-ASK S" X-Twice" HTTP-HEADER@ S" one, two" COMPARE 0= -> 200 TRUE }T
T{ S" X-Missing" HTTP-HEADER@ NIP -> 0 }T

TESTING HTTP-SAVE against a server in a task

CREATE WEB-SAVED 300 CHARS ALLOT
: WEB-SAVED-BYTES ( -- n )  S" web-bytes.bin" R/O BIN OPEN-FILE THROW >R  WEB-SAVED 300 R@ READ-FILE THROW  R> CLOSE-FILE THROW ;
: WEB-IN-ORDER? ( -- flag )  TRUE 256 0 DO  WEB-SAVED I CHARS + C@ I = AND  LOOP ;
T{ S" /bytes" WEB S" web-bytes.bin" HTTP-SAVE -> 200 }T
T{ WEB-SAVED-BYTES WEB-IN-ORDER? -> 256 TRUE }T
T{ S" /hello" WEB S" no/such/folder/hello.txt" ' HTTP-SAVE CATCH >R 2DROP 2DROP R> -> -37 }T
T{ S" web-bytes.bin" DELETE-FILE -> 0 }T

TESTING errors and time limits against a server in a task

T{ S" localhost:8080/hello" ' HTTP-GET CATCH NIP NIP -> -275 }T
T{ S" " S" /echo" WEB S" GE T" ' HTTP-REQUEST CATCH >R 2DROP 2DROP 2DROP R> -> -275 }T
T{ S" http://localhost:1/" ' HTTP-GET CATCH NIP NIP -> -274 }T
T{ 200 TO HTTP-TIMEOUT S" /slow" WEB ' HTTP-GET CATCH NIP NIP 100000 TO HTTP-TIMEOUT -> -292 }T
: WEB-SLOW-GET ( -- )  200 [: S" /slow" WEB HTTP-GET ;] TIMEOUT-EXECUTE ;
T{ ' WEB-SLOW-GET CATCH -> -292 }T
T{ S" /hello" WEB-ASK -> 200 }T

WEB-SERVER KILL  WEB-LISTENER CLOSE-SERVER
WEB-METHOD $FREE  WEB-PATH $FREE  WEB-HEADERS $FREE  WEB-BODY $FREE  WEB-REPLY $FREE  WEB-PAGE $FREE

PREVIOUS

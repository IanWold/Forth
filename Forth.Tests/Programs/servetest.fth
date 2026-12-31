REQUIRE tester.fth

REQUIRE net
ALSO NET

TESTING HTTP-SERVE against the net package's HTTP words

0 CREATE-SERVER VALUE SITE-LISTENER
SITE-LISTENER SERVER-PORT CONSTANT SITE-PORT
0 VALUE SITE-HOLD-PORT
VARIABLE SITE-RETURNED
VARIABLE SITE-PAGE
VARIABLE SITE-AFTER
VARIABLE SITE-LATE
VARIABLE SITE-HELD
VARIABLE SITE-HOLDING
VARIABLE SITE-ASKED
CREATE SITE-LINE 200 CHARS ALLOT
CREATE SITE-BYTES 256 CHARS ALLOT
:NONAME ( -- )  256 0 DO  I SITE-BYTES I CHARS + C!  LOOP ; EXECUTE

: SITE-URL ( addr u -- addr2 u2 )  SITE-PORT -ROT S" http://localhost:%d%s" FORMAT ;
: SITE-KEEP ( addr u n -- n )  >R 2DUP SITE-PAGE $! DROP FREE THROW R> ;
: SITE-GOT ( -- addr u )  SITE-PAGE $@ ;
: SITE-IS? ( addr u -- flag )  SITE-GOT STR= ;
: SITE-ASK ( addr u -- n )  SITE-URL HTTP-GET SITE-KEEP ;
: SITE-SEND ( addr1 u1 addr2 u2 -- n )  SITE-URL HTTP-POST SITE-KEEP ;
: SITE-PATH? ( addr u -- flag )  REQUEST-PATH STR= ;

: SITE-ECHO ( -- )  REQUEST-METHOD REQUEST-BODY S" %s %s" FORMAT 200 RESPOND ;
: SITE-QUERY ( -- )  S" bird" REQUEST-QUERY S" count" REQUEST-QUERY S" none" REQUEST-QUERY S" [%s] [%s] [%s]" FORMAT 200 RESPOND ;
: SITE-HEADERS ( -- )  S" x-bird" REQUEST-HEADER@ S" X-None" REQUEST-HEADER@ S" [%s] [%s]" FORMAT 200 RESPOND ;
: SITE-FORM ( -- )  S" bird" REQUEST-FORM S" note" REQUEST-FORM S" none" REQUEST-FORM S" [%s] [%s] [%s]" FORMAT 200 RESPOND ;

: SITE-UPLOAD ( -- )
    S" photo" S" site-upload.bin" SAVE-UPLOAD  S" none" S" site-none.bin" SAVE-UPLOAD  S" photo" S" no/such/folder/site.bin" SAVE-UPLOAD
    S" photo" REQUEST-FORM S" note" REQUEST-FORM S" %d %d %d [%s] [%s]" FORMAT 200 RESPOND ;

: SITE-CODES ( -- )
    S" x" 199 ['] RESPOND CATCH >R 2DROP DROP R>
    S" x" 600 ['] RESPOND CATCH >R 2DROP DROP R>
    S" x" 204 ['] RESPOND CATCH >R 2DROP DROP R>
    S" Content-Length: 3" ['] RESPONSE-HEADER CATCH >R 2DROP R>
    S" transfer-encoding: chunked" ['] RESPONSE-HEADER CATCH >R 2DROP R>
    S" No colon here" ['] RESPONSE-HEADER CATCH >R 2DROP R>
    S\" X-Bird: robin\nX-Other: wren" ['] RESPONSE-HEADER CATCH >R 2DROP R>
    S" %d %d %d %d %d %d %d" FORMAT 200 RESPOND ;

: SITE-TWICE ( -- )
    S" first" 200 RESPOND
    S" second" 200 ['] RESPOND CATCH >R 2DROP DROP R> SITE-AFTER !
    S" X-Late: yes" ['] RESPONSE-HEADER CATCH >R 2DROP R> SITE-LATE !
    S" /twice" SITE-PATH? 0= THROW ;

: SITE-MISSING ( -- )  S" site-missing.txt" ['] RESPOND-FILE CATCH >R 2DROP R> N>S 200 RESPOND ;
: SITE-CREATED ( -- )  S" Location: /birds/1" RESPONSE-HEADER  S" Made" 201 RESPOND ;
: SITE-MOVED ( -- )  S" Location: /hello" RESPONSE-HEADER  S" " 303 RESPOND ;
: SITE-TYPED ( -- )  S" Content-Type: text/x-garden" RESPONSE-HEADER  S" garden.CSS" RESPOND-FILE ;
: SITE-HALF ( -- )  S" Content-Type: application/json" RESPONSE-HEADER  1 0 / DROP ;
: SITE-CLOSING ( -- )  S" Connection: close" RESPONSE-HEADER  S" Closing" 200 RESPOND ;
: SITE-JUNK ( -- n1 n2 n3 )  1 2 3  S" Junk" 200 RESPOND ;
: SITE-DEPTH ( -- )  DEPTH N>S 200 RESPOND ;
: SITE-FIELD ( -- )  S" robin" S" bird" LOG-FIELD  S" Noted" 200 RESPOND ;
: SITE-LOGGED ( -- )  S" Logged" LOG-INFO  S" Logged" 200 RESPOND ;
: SITE-RELEASED ( x -- )  SITE-HELD ! ;
: SITE-HOLD ( -- )  TRUE ['] SITE-RELEASED EXECUTE-LATER DROP  TRUE SITE-HOLDING !  60000 MS  S" Too late" 200 RESPOND ;
MEMORY-SYSTEM VALUE SITE-FILES
33554432 CONSTANT SITE-LARGE
CREATE SITE-PIECE 65536 CHARS ALLOT
VARIABLE SITE-DEAF-TOOK
VARIABLE SITE-SLOW-TOOK
VARIABLE SITE-SLOW-GOT
0 VALUE SITE-SLOW
: SITE-LARGE-FILE ( -- )  S" large.bin" W/O BIN CREATE-FILE THROW  SITE-LARGE 65536 / 0 DO  SITE-PIECE 65536 2 PICK WRITE-FILE THROW  LOOP  CLOSE-FILE THROW ;
SITE-FILES ' SITE-LARGE-FILE FILE-SYSTEM-EXECUTE
: SITE-SEND-LARGE ( -- )  S" large.bin" RESPOND-FILE ;
: SITE-SENT-LARGE ( a-addr -- )  COUNTER  SITE-FILES ['] SITE-SEND-LARGE FILE-SYSTEM-EXECUTE  COUNTER SWAP -  SWAP ! ;
: SITE-SLOW-READ ( u -- )
    BEGIN  DUP 0>  WHILE
        SITE-SLOW SITE-PIECE 65536 READ-SOCKET NIP  DUP 0= IF  2DROP EXIT  THEN
        DUP SITE-SLOW-GOT +!  -
    REPEAT
    DROP ;
: SITE-SLOWLY ( -- )  5000 MS  8388608 SITE-SLOW-READ  5200 MS  SITE-LARGE 2* SITE-SLOW-READ ;

: SITE-ROUTE ( -- )
    S" /hello" SITE-PATH? IF  S" Hello, world!" 200 RESPOND EXIT  THEN
    S" /echo" SITE-PATH? IF  SITE-ECHO EXIT  THEN
    S" /query" SITE-PATH? IF  SITE-QUERY EXIT  THEN
    S" /headers" SITE-PATH? IF  SITE-HEADERS EXIT  THEN
    S" /form" SITE-PATH? IF  SITE-FORM EXIT  THEN
    S" /upload" SITE-PATH? IF  SITE-UPLOAD EXIT  THEN
    S" /length" SITE-PATH? IF  REQUEST-BODY NIP N>S 200 RESPOND EXIT  THEN
    S" /codes" SITE-PATH? IF  SITE-CODES EXIT  THEN
    S" /twice" SITE-PATH? IF  SITE-TWICE EXIT  THEN
    S" /bytes" SITE-PATH? IF  S" site-bytes.bin" RESPOND-FILE EXIT  THEN
    S" /style" SITE-PATH? IF  S" garden.CSS" RESPOND-FILE EXIT  THEN
    S" /typed" SITE-PATH? IF  SITE-TYPED EXIT  THEN
    S" /missing" SITE-PATH? IF  SITE-MISSING EXIT  THEN
    S" /created" SITE-PATH? IF  SITE-CREATED EXIT  THEN
    S" /gone" SITE-PATH? IF  S" " 204 RESPOND EXIT  THEN
    S" /moved" SITE-PATH? IF  SITE-MOVED EXIT  THEN
    S" /broken" SITE-PATH? IF  1 0 / DROP EXIT  THEN
    S" /half" SITE-PATH? IF  SITE-HALF EXIT  THEN
    S" /closing" SITE-PATH? IF  SITE-CLOSING EXIT  THEN
    S" /junk" SITE-PATH? IF  SITE-JUNK EXIT  THEN
    S" /depth" SITE-PATH? IF  SITE-DEPTH EXIT  THEN
    S" /field" SITE-PATH? IF  SITE-FIELD EXIT  THEN
    S" /logged" SITE-PATH? IF  SITE-LOGGED EXIT  THEN
    S" /hold" SITE-PATH? IF  SITE-HOLD EXIT  THEN
    S" /deaf" SITE-PATH? IF  SITE-DEAF-TOOK SITE-SENT-LARGE EXIT  THEN
    S" /slow" SITE-PATH? IF  SITE-SLOW-TOOK SITE-SENT-LARGE EXIT  THEN
    REQUEST-PATH S" /path/" STRING-PREFIX? IF  REQUEST-PATH 200 RESPOND  THEN ;

: SITE-RUN ( -- )  SITE-LISTENER ['] SITE-ROUTE HTTP-SERVE-ON ;

S" site-bytes.bin" W/O BIN CREATE-FILE THROW  SITE-BYTES 256 2 PICK WRITE-FILE THROW  CLOSE-FILE THROW
S" body { color: green }" S" garden.CSS" SPIT-FILE

TASK SITE-SERVER  SITE-SERVER CONSTRUCT
' SITE-RUN SITE-SERVER START-TASK  PAUSE
S" localhost" SITE-PORT OPEN-SOCKET VALUE SITE-IDLE
COUNTER VALUE SITE-OPENED
S" localhost" SITE-PORT OPEN-SOCKET VALUE SITE-DEAF
S\" GET /deaf HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-DEAF WRITE-SOCKET
S" localhost" SITE-PORT OPEN-SOCKET TO SITE-SLOW
S\" GET /slow HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-SLOW WRITE-SOCKET
TASK SITE-SLOW-READER  SITE-SLOW-READER CONSTRUCT
' SITE-SLOWLY SITE-SLOW-READER START-TASK
S" localhost" SITE-PORT OPEN-SOCKET VALUE SITE-STALLED
S\" GET /hello HTTP/1.1\r\nHost: x\r\n" SITE-STALLED WRITE-SOCKET
S" localhost" SITE-PORT OPEN-SOCKET VALUE SITE-SHORT
S\" POST /echo HTTP/1.1\r\nHost: x\r\nContent-Length: 10\r\n\r\nwre" SITE-SHORT WRITE-SOCKET
S" localhost" SITE-PORT OPEN-SOCKET VALUE SITE-DRIP
S\" GET /hello HTTP/1.1\r\nHost: x\r\nX-Bird: " SITE-DRIP WRITE-SOCKET
: SITE-DRIPPING ( -- )  BEGIN  2000 MS  S" w" SITE-DRIP ['] WRITE-SOCKET CATCH  UNTIL  2DROP DROP ;
TASK SITE-DRIPPER  SITE-DRIPPER CONSTRUCT
' SITE-DRIPPING SITE-DRIPPER START-TASK

T{ S" /hello" SITE-ASK S" Hello, world!" SITE-IS? -> 200 TRUE }T
T{ S" Content-Type" HTTP-HEADER@ S" text/plain; charset=utf-8" STR= -> TRUE }T
T{ S" /nowhere" SITE-ASK S" Not Found" SITE-IS? -> 404 TRUE }T
T{ S" /echo" SITE-ASK S" GET " SITE-IS? -> 200 TRUE }T
T{ S" Ada" S" /echo" SITE-SEND S" POST Ada" SITE-IS? -> 200 TRUE }T
T{ S" Ada" S" /echo" SITE-URL HTTP-PUT SITE-KEEP S" PUT Ada" SITE-IS? -> 200 TRUE }T
T{ S" Ada" S" /echo" SITE-URL HTTP-PATCH SITE-KEEP S" PATCH Ada" SITE-IS? -> 200 TRUE }T
T{ S" /echo" SITE-URL HTTP-DELETE SITE-KEEP S" DELETE " SITE-IS? -> 200 TRUE }T
T{ S" body" S" /echo" SITE-URL S" OPTIONS" HTTP-REQUEST SITE-KEEP S" OPTIONS body" SITE-IS? -> 200 TRUE }T
T{ S" café ☕" S" /echo" SITE-SEND S" POST café ☕" SITE-IS? -> 200 TRUE }T
T{ S" " S" /hello" SITE-URL S" HEAD" HTTP-REQUEST SITE-KEEP SITE-GOT NIP S" Content-Length" HTTP-HEADER@ S" 13" COMPARE -> 200 0 0 }T
T{ S" /path/birds/robin?season=winter" SITE-ASK S" /path/birds/robin" SITE-IS? -> 200 TRUE }T
T{ S" /query?bird=blue+tit&count=1%2B1&bird=wren" SITE-ASK S" [blue tit] [1+1] []" SITE-IS? -> 200 TRUE }T
T{ S" X-Bird: robin" HTTP-HEADER S" /headers" SITE-ASK S" [robin] []" SITE-IS? -> 200 TRUE }T
T{ S" Content-Type: application/x-www-form-urlencoded" HTTP-HEADER S" bird=song+thrush&note=at%20the%20feeder&bird=wren" S" /form" SITE-SEND S" [song thrush] [at the feeder] []" SITE-IS? -> 200 TRUE }T

TESTING RESPOND RESPONSE-HEADER and their errors

T{ S" /created" SITE-ASK S" Made" SITE-IS? S" Location" HTTP-HEADER@ S" /birds/1" COMPARE -> 201 TRUE 0 }T
T{ S" /gone" SITE-ASK SITE-GOT NIP -> 204 0 }T
T{ S" /moved" SITE-ASK S" Hello, world!" SITE-IS? -> 200 TRUE }T
T{ S" /codes" SITE-ASK S" -24 -24 -24 -24 -24 -275 -275" SITE-IS? -> 200 TRUE }T
T{ S" /twice" SITE-ASK S" first" SITE-IS? SITE-AFTER @ SITE-LATE @ -> 200 TRUE -21 -21 }T
T{ S" /broken" SITE-ASK S" Internal Server Error" SITE-IS? PRINTED 2DUP S" GET /broken: /: Division by zero." SEARCH NIP NIP -ROT S" in task SITE-ROUTE" SEARCH NIP NIP -> 500 TRUE TRUE TRUE }T
T{ S" /hello" SITE-ASK -> 200 }T
T{ S" /half" SITE-ASK S" Content-Type" HTTP-HEADER@ S" text/plain; charset=utf-8" COMPARE -> 500 0 }T
T{ ' REQUEST-PATH CATCH -> -21 }T
T{ ' REQUEST-METHOD CATCH ' REQUEST-BODY CATCH -> -21 -21 }T
T{ S" bird" ' REQUEST-QUERY CATCH NIP NIP -> -21 }T
T{ S" bird" ' REQUEST-FORM CATCH NIP NIP -> -21 }T
T{ S" Accept" ' REQUEST-HEADER@ CATCH NIP NIP -> -21 }T
T{ S" Hello" 200 ' RESPOND CATCH NIP NIP NIP -> -21 }T
T{ S" X-Bird: robin" ' RESPONSE-HEADER CATCH NIP NIP -> -21 }T
T{ S" garden.CSS" ' RESPOND-FILE CATCH NIP NIP -> -21 }T
T{ S" photo" S" site.bin" ' SAVE-UPLOAD CATCH NIP NIP NIP NIP -> -21 }T
T{ -1 ' SITE-ROUTE ' HTTP-SERVE CATCH NIP NIP -> -24 }T
T{ 65536 ' SITE-ROUTE ' HTTP-SERVE CATCH NIP NIP -> -24 }T
T{ SITE-PORT ' SITE-ROUTE ' HTTP-SERVE CATCH NIP NIP -> -274 }T
T{ STDIN ' SITE-ROUTE ' HTTP-SERVE-ON CATCH NIP NIP -> -269 }T
T{ 0 CREATE-UDP-SERVER DUP ' SITE-ROUTE ' HTTP-SERVE-ON CATCH NIP NIP SWAP CLOSE-SERVER -> -269 }T
T{ SITE-LISTENER 12345 ' HTTP-SERVE-ON CATCH NIP NIP -> -256 }T

TESTING RESPOND-FILE

: SITE-SAVED-BYTES ( -- n )  S" site-saved.bin" R/O BIN OPEN-FILE THROW >R  SITE-LINE 200 R@ READ-FILE THROW  R> CLOSE-FILE THROW ;
: SITE-IN-ORDER? ( -- flag )  TRUE 200 0 DO  SITE-LINE I CHARS + C@ I = AND  LOOP ;
T{ S" /bytes" SITE-URL S" site-saved.bin" HTTP-SAVE -> 200 }T
T{ S" Content-Type" HTTP-HEADER@ S" application/octet-stream" STR= S" Content-Length" HTTP-HEADER@ S" 256" STR= -> TRUE TRUE }T
T{ SITE-SAVED-BYTES SITE-IN-ORDER? -> 200 TRUE }T
T{ S" " S" /bytes" SITE-URL S" HEAD" HTTP-REQUEST SITE-KEEP SITE-GOT NIP S" Content-Length" HTTP-HEADER@ S" 256" COMPARE -> 200 0 0 }T
T{ S" /style" SITE-ASK S" body { color: green }" SITE-IS? S" Content-Type" HTTP-HEADER@ S" text/css; charset=utf-8" COMPARE -> 200 TRUE 0 }T
T{ S" /typed" SITE-ASK S" Content-Type" HTTP-HEADER@ S" text/x-garden" COMPARE -> 200 0 }T
T{ S" /missing" SITE-ASK S" -38" SITE-IS? -> 200 TRUE }T

TESTING REQUEST-LIMIT

: SITE-BIG ( n -- addr u )  DUP ALLOCATE THROW SWAP 2DUP [CHAR] a FILL ;
: SITE-SEND-BIG ( n -- n2 )  SITE-BIG OVER >R S" /length" SITE-SEND R> FREE THROW ;
T{ REQUEST-LIMIT -> 1048576 }T
T{ 1048576 SITE-SEND-BIG S" 1048576" SITE-IS? -> 200 TRUE }T
T{ 1048577 SITE-SEND-BIG -> 413 }T
T{ 2000000 TO REQUEST-LIMIT 1048577 SITE-SEND-BIG S" 1048577" SITE-IS? 1048576 TO REQUEST-LIMIT -> 200 TRUE }T

TESTING HTTP-SERVE with requests sent byte for byte

: SITE-OPEN ( -- fileid )  S" localhost" SITE-PORT OPEN-SOCKET ;
: SITE-ANSWER ( fileid -- )  DUP SLURP-FID 2DUP SITE-PAGE $! DROP FREE THROW  CLOSE-SOCKET ;
: SITE-RAW ( addr u -- )  SITE-OPEN DUP >R WRITE-SOCKET R> SITE-ANSWER ;
: SITE-STATUS? ( addr u -- flag )  SITE-GOT 2SWAP STRING-PREFIX? ;
: SITE-SAYS? ( addr u -- flag )  SITE-GOT 2SWAP SEARCH NIP NIP ;
: SITE-REFUSED? ( addr u -- flag )  SITE-RAW S" HTTP/1.1 400 Bad Request" SITE-STATUS? ;

T{ S\" GET /path/caf%C3%A9%20au+lait HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S\" \r\n\r\n/path/caf\xC3\xA9 au+lait" SITE-SAYS? -> TRUE }T
T{ S\" GET /query?bird=blue+tit&count=1%2B1&bird=wren HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S" [blue tit] [1+1] []" SITE-SAYS? -> TRUE }T
T{ S\" GET http://x/path/absolute HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S" /path/absolute" SITE-SAYS? -> TRUE }T
T{ S\" GET /headers HTTP/1.1\r\nHost: x\r\nX-Bird: robin\r\nx-bird: wren\r\nConnection: close\r\n\r\n" SITE-RAW S" [robin, wren] []" SITE-SAYS? -> TRUE }T
T{ S\" GET /hello HTTP/1.1\nHost: x\nConnection: close\n\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET /hello HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S" Date: " SITE-SAYS? S" Server:" SITE-SAYS? S" Connection: close" SITE-SAYS? -> TRUE FALSE TRUE }T

T{ S\" GET /hello HTTP/1.1\r\nHost: x\r\n\r\nGET /path/two HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S" Hello, world!HTTP/1.1 200 OK" SITE-SAYS? S" /path/two" SITE-SAYS? -> TRUE TRUE }T
T{ S\" GET /closing HTTP/1.1\r\nHost: x\r\n\r\nGET /hello HTTP/1.1\r\nHost: x\r\n\r\n" SITE-RAW S" Closing" SITE-SAYS? S" Hello" SITE-SAYS? -> TRUE FALSE }T
T{ S\" GET /hello HTTP/1.0\r\n\r\nGET /hello HTTP/1.0\r\n\r\n" SITE-RAW S" Connection: close" SITE-SAYS? S" Hello, world!HTTP" SITE-SAYS? -> TRUE FALSE }T
T{ S\" GET /hello HTTP/1.0\r\nConnection: keep-alive\r\n\r\nGET /path/two HTTP/1.0\r\n\r\n" SITE-RAW S" Connection: keep-alive" SITE-SAYS? S" /path/two" SITE-SAYS? -> TRUE TRUE }T
T{ S\" GET /junk HTTP/1.1\r\nHost: x\r\n\r\nGET /depth HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S\" \r\n\r\n0" SITE-SAYS? -> TRUE }T
T{ S\" GET /field HTTP/1.1\r\nHost: x\r\n\r\nGET /logged HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW PRINTED 2DUP S" Logged task=SITE-ROUTE" SEARCH NIP NIP -ROT S" bird=robin" SEARCH NIP NIP -> TRUE FALSE }T
T{ S\" HEAD /hello HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S\" Content-Length: 13\r\n" SITE-SAYS? S" Hello" SITE-SAYS? -> TRUE FALSE }T

T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n5\r\nhello\r\n6;note=x\r\n world\r\n0\r\nX-Trailer: 1\r\n\r\n" SITE-RAW S\" \r\n\r\nPOST hello world" SITE-SAYS? -> TRUE }T
T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nContent-Length: 9\r\nConnection: close\r\n\r\ncaf\xC3\xA9 \xE2\x98\x95" SITE-RAW S\" POST caf\xC3\xA9 \xE2\x98\x95" SITE-SAYS? -> TRUE }T
T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nContent-Length: 2\r\nConnection: close\r\n\r\n\xFFa" SITE-RAW S\" POST \xEF\xBF\xBDa" SITE-SAYS? -> TRUE }T

: SITE-CONTINUED ( -- flag )
    SITE-OPEN {: fid :}
    S\" POST /echo HTTP/1.1\r\nHost: x\r\nContent-Length: 4\r\nExpect: 100-continue\r\nConnection: close\r\n\r\n" fid WRITE-SOCKET
    SITE-LINE 200 fid READ-LINE THROW DROP SITE-LINE SWAP S" HTTP/1.1 100 Continue" STRING-PREFIX?
    S" wren" fid WRITE-SOCKET  fid SITE-ANSWER ;
T{ SITE-CONTINUED S" POST wren" SITE-SAYS? -> TRUE TRUE }T

: SITE-PART ( -- addr u )
    S\" --XYZ\r\nContent-Disposition: form-data; name=\"note\"\r\n\r\nRobin at the feeder\r\n--XYZ\r\nContent-Disposition: form-data; name=\"photo\"; filename=\"robin.jpg\"\r\nContent-Type: image/jpeg\r\n\r\n\x00\xFF\x01\r\n--\r\n--XYZ--\r\n" ;
: SITE-UPLOADED ( -- )
    SITE-OPEN {: fid :}
    SITE-PART NIP S\" POST /upload HTTP/1.1\r\nHost: x\r\nContent-Type: multipart/form-data; boundary=XYZ\r\nContent-Length: %d\r\nConnection: close\r\n\r\n" FORMAT fid WRITE-SOCKET
    SITE-PART fid WRITE-SOCKET  fid SITE-ANSWER ;
: SITE-UPLOAD-BYTES ( -- n )  S" site-upload.bin" R/O BIN OPEN-FILE THROW >R  SITE-LINE 200 R@ READ-FILE THROW  R> CLOSE-FILE THROW ;
: SITE-UPLOAD? ( -- flag )  SITE-LINE C@ 0=  SITE-LINE CHAR+ C@ 255 = AND  SITE-LINE 2 CHARS + C@ 1 = AND  SITE-LINE 5 CHARS + C@ [CHAR] - = AND ;
T{ SITE-UPLOADED S" 0 -38 -37 [robin.jpg] [Robin at the feeder]" SITE-SAYS? -> TRUE }T
T{ SITE-UPLOAD-BYTES SITE-UPLOAD? -> 7 TRUE }T
T{ S" site-upload.bin" DELETE-FILE -> 0 }T

T{ S\" GET / HTTP/1.1\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET / HTTP/2.0\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET  / HTTP/1.1\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET path HTTP/1.1\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET localhost:8080 HTTP/1.1\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET * HTTP/1.1\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" OPTIONS *?bird=wren HTTP/1.1\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" OPTIONS * HTTP/1.1\r\nHost: x\r\n\r\nGET /hello HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S\" HTTP/1.1 200 OK\r\n" SITE-STATUS? S\" Content-Length: 0\r\n\r\nHTTP/1.1 200 OK" SITE-SAYS? S" Hello, world!" SITE-SAYS? -> TRUE TRUE TRUE }T
T{ S\" GET /path/\x1B[31m HTTP/1.1\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET /path/%zz HTTP/1.1\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET /path/%C3 HTTP/1.1\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET /query?bird=%E2%98 HTTP/1.1\r\nHost: x\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET / HTTP/1.1\r\nHost: x\r\nNo colon\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" GET / HTTP/1.1\r\nHost: x\r\nX-Bird: ro\x01bin\r\n\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nContent-Length: 4\r\nTransfer-Encoding: chunked\r\n\r\nwren" SITE-REFUSED? -> TRUE }T
T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nContent-Length: 4, 5\r\n\r\nwren" SITE-REFUSED? -> TRUE }T
T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nContent-Length: -4\r\n\r\nwren" SITE-REFUSED? -> TRUE }T
T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nTransfer-Encoding: chunked\r\n\r\nzz\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" POST /form HTTP/1.1\r\nHost: x\r\nContent-Type: application/x-www-form-urlencoded\r\nContent-Length: 8\r\n\r\nbird=%zz" SITE-REFUSED? -> TRUE }T
T{ S\" POST /form HTTP/1.1\r\nHost: x\r\nContent-Type: multipart/form-data; boundary=XYZ\r\nContent-Length: 7\r\n\r\n--XYZ\r\n" SITE-REFUSED? -> TRUE }T
T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nTransfer-Encoding: gzip\r\n\r\n" SITE-RAW S" HTTP/1.1 501 Not Implemented" SITE-STATUS? -> TRUE }T
T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nContent-Length: 2000000\r\n\r\n" SITE-RAW S" HTTP/1.1 413 Content Too Large" SITE-STATUS? -> TRUE }T
T{ S\" POST /echo HTTP/1.1\r\nHost: x\r\nTransfer-Encoding: chunked\r\n\r\n200000\r\n" SITE-RAW S" HTTP/1.1 413 Content Too Large" SITE-STATUS? -> TRUE }T

: SITE-CROWDED ( -- )
    SITE-OPEN {: fid :}
    S\" GET /hello HTTP/1.1\r\nHost: x\r\nX-Big: " fid WRITE-SOCKET
    1100000 SITE-BIG OVER >R fid WRITE-SOCKET R> FREE THROW
    S\" \r\n\r\n" fid WRITE-SOCKET  fid SITE-ANSWER ;
T{ SITE-CROWDED S" HTTP/1.1 431 Request Header Fields Too Large" SITE-STATUS? -> TRUE }T

TESTING paths that HTTP-SERVE cleans

: SITE-CLEANED ( addr u -- )  S\" GET %s HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" FORMAT SITE-RAW ;
: SITE-MOVED? ( addr u -- flag1 flag2 )  S" HTTP/1.1 301 Moved Permanently" SITE-STATUS?  -ROT S\" \r\nLocation: %s\r\n" FORMAT SITE-SAYS? ;
T{ S" /path/a/../b?bird=blue+tit" SITE-CLEANED S" /path/b?bird=blue+tit" SITE-MOVED? -> TRUE TRUE }T
T{ S" /path/a%2F..%2Fb" SITE-CLEANED S" /path/b" SITE-MOVED? -> TRUE TRUE }T
T{ S" //path/./b//c/" SITE-CLEANED S" /path/b/c/" SITE-MOVED? -> TRUE TRUE }T
T{ S" /path/../.." SITE-CLEANED S" HTTP/1.1 400 Bad Request" SITE-STATUS? -> TRUE }T
T{ S" /path/..%2F..%2Fsecret.txt" SITE-CLEANED S" HTTP/1.1 400 Bad Request" SITE-STATUS? -> TRUE }T
T{ S" /path/caf%C3%A9/../caf%C3%A9%20au%3Flait" SITE-CLEANED S" /path/caf%C3%A9%20au%3Flait" SITE-MOVED? -> TRUE TRUE }T
T{ S" http://x/path/./b" SITE-CLEANED S" /path/b" SITE-MOVED? -> TRUE TRUE }T
T{ S" /path/a%00b" SITE-CLEANED S" HTTP/1.1 400 Bad Request" SITE-STATUS? -> TRUE }T
T{ S" /path/..%5C..%5Csecret.txt" SITE-CLEANED S" HTTP/1.1 400 Bad Request" SITE-STATUS? -> TRUE }T
T{ S" /path/a\b" SITE-CLEANED S" HTTP/1.1 400 Bad Request" SITE-STATUS? -> TRUE }T
T{ S" /path/caf%C3%A9.txt" SITE-CLEANED S" HTTP/1.1 200 OK" SITE-STATUS? -> TRUE }T
T{ S\" GET /path/./two HTTP/1.1\r\nHost: x\r\n\r\nGET /path/two HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S\" \r\n\r\nMoved Permanently" SITE-SAYS? S\" \r\n\r\n/path/two" SITE-SAYS? -> TRUE TRUE }T
T{ S\" HEAD /path/./two HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" SITE-RAW S" Location: /path/two" SITE-SAYS? SITE-GOT S\" \r\n\r\n" STRING-SUFFIX? -> TRUE TRUE }T
T{ S" /path%2F..%2Fhello" SITE-ASK S" Hello, world!" SITE-IS? -> 200 TRUE }T

TESTING HTTP-SERVE-ON on two servers at once, and CLOSE-SERVER ending it

0 CREATE-SERVER VALUE SITE-OTHER
0 VALUE SITE-KEPT
TASK SITE-OTHER-SERVER  SITE-OTHER-SERVER CONSTRUCT
TASK SITE-OTHER-ASKER  SITE-OTHER-ASKER CONSTRUCT
: SITE-OTHER-RUN ( -- )  0 SITE-RETURNED !  SITE-OTHER ['] SITE-ROUTE HTTP-SERVE-ON  TRUE SITE-RETURNED ! ;
: SITE-OTHER-URL ( addr u -- addr2 u2 )  SITE-OTHER SERVER-PORT -ROT S" http://localhost:%d%s" FORMAT ;
: SITE-OTHER-ASK ( -- )  S" /hold" SITE-OTHER-URL ['] HTTP-GET CATCH SITE-ASKED ! ;
: SITE-OTHER-KEPT ( -- fileid )
    S" localhost" SITE-OTHER SERVER-PORT OPEN-SOCKET {: fid :}
    S\" GET /hello HTTP/1.1\r\nHost: x\r\n\r\n" fid WRITE-SOCKET
    fid SITE-LINE 200 READ-SOCKET 2DROP  fid ;
: SITE-AWAIT-HOLDING ( -- )  BEGIN  10 MS  SITE-HOLDING @  UNTIL ;
: SITE-DRAIN ( fileid -- )  BEGIN  DUP SITE-LINE 200 READ-SOCKET NIP 0=  UNTIL  DROP ;
T{ ' SITE-OTHER-RUN SITE-OTHER-SERVER START-TASK  SITE-PORT SITE-OTHER SERVER-PORT = -> FALSE }T
T{ S" /hello" SITE-OTHER-URL HTTP-GET SITE-KEEP S" Hello, world!" SITE-IS? -> 200 TRUE }T
T{ S" /hello" SITE-ASK S" Hello, world!" SITE-IS? -> 200 TRUE }T
T{ SITE-OTHER-KEPT TO SITE-KEPT  0 SITE-HELD !  0 SITE-HOLDING !  ' SITE-OTHER-ASK SITE-OTHER-ASKER START-TASK  SITE-AWAIT-HOLDING -> }T
T{ SITE-OTHER CLOSE-SERVER  SITE-OTHER-SERVER JOIN  SITE-OTHER-ASKER JOIN  SITE-RETURNED @ SITE-HELD @ SITE-ASKED @ -> TRUE TRUE -274 }T
T{ SITE-KEPT 1000 ' SITE-DRAIN TIMEOUT-EXECUTE  SITE-KEPT CLOSE-SOCKET  SITE-OTHER-SERVER TASK-STATE TASK-ENDED = -> TRUE }T
T{ S" /hello" SITE-ASK -> 200 }T

TESTING an idle connection and stopping HTTP-SERVE

: SITE-IDLED ( -- u n )  SITE-IDLE SITE-LINE 200 READ-SOCKET NIP  COUNTER SITE-OPENED - ;
T{ 15000 ' SITE-IDLED TIMEOUT-EXECUTE 4900 > SITE-IDLE CLOSE-SOCKET -> 0 TRUE }T

TESTING requests that stall partway

: SITE-STALLS ( fileid -- flag n )  15000 ['] SITE-ANSWER TIMEOUT-EXECUTE  S" HTTP/1.1 408 Request Timeout" SITE-STATUS?  COUNTER SITE-OPENED - ;
: SITE-DRIPPED ( -- flag n )
    SITE-DRIP 15000 ['] SLURP-FID TIMEOUT-EXECUTE  SITE-DRIPPER KILL  SITE-DRIP CLOSE-SOCKET
    2DUP SITE-PAGE $! DROP FREE THROW  S" HTTP/1.1 408 Request Timeout" SITE-STATUS?  COUNTER SITE-OPENED - ;
T{ SITE-SHORT SITE-STALLS 4900 > -> TRUE TRUE }T
T{ SITE-STALLED SITE-STALLS 9900 > -> TRUE TRUE }T
T{ SITE-DRIPPED 9900 > -> TRUE TRUE }T

TESTING answers to a client that stops reading and to one that reads slowly

: SITE-SENT ( -- )  BEGIN  10 MS  SITE-DEAF-TOOK @ SITE-SLOW-TOOK @ AND  UNTIL ;
: SITE-DEAF-READ ( -- u )  SITE-DEAF SITE-PIECE 65536 ['] READ-SOCKET CATCH IF  2DROP DROP 0  ELSE  NIP  THEN ;
: SITE-DEAF-GOT ( -- u )  0  BEGIN  SITE-DEAF-READ DUP  WHILE  +  REPEAT  DROP ;
T{ 15000 ' SITE-SENT TIMEOUT-EXECUTE  SITE-DEAF-TOOK @ 9900 >  SITE-SLOW-TOOK @ 10000 > -> TRUE TRUE }T
T{ SITE-SLOW-READER JOIN  SITE-SLOW CLOSE-SOCKET  SITE-SLOW-GOT @ SITE-LARGE - 0 200 WITHIN -> TRUE }T
T{ SITE-DEAF-GOT SITE-LARGE <  SITE-DEAF CLOSE-SOCKET -> TRUE }T

SITE-SERVER KILL
T{ SITE-SERVER TASK-STATE TASK-CANCELLED =  SITE-LISTENER SERVER-PORT SITE-PORT = -> TRUE TRUE }T
T{ SITE-LISTENER CLOSE-SERVER  S" /hello" SITE-URL ' HTTP-GET CATCH NIP NIP -> -274 }T

TASK SITE-HOLDER  SITE-HOLDER CONSTRUCT
TASK SITE-ASKER  SITE-ASKER CONSTRUCT
: SITE-HOLD-RUN ( -- )  SITE-HOLD-PORT ['] SITE-ROUTE HTTP-SERVE ;
: SITE-HOLD-ASK ( -- )  SITE-HOLD-PORT S" http://localhost:%d/hold" FORMAT ['] HTTP-GET CATCH SITE-ASKED ! ;
: SITE-CANCEL ( -- )
    ['] SITE-HOLD-RUN SITE-HOLDER START-TASK  PAUSE
    ['] SITE-HOLD-ASK SITE-ASKER START-TASK
    BEGIN  10 MS  SITE-HOLDING @  UNTIL
    7 THROW ;
T{ 0 CREATE-SERVER DUP SERVER-PORT TO SITE-HOLD-PORT CLOSE-SERVER -> }T
T{ 0 SITE-HELD !  0 SITE-HOLDING !  ' SITE-CANCEL ' TASK-GROUP-EXECUTE CATCH NIP SITE-HELD @ SITE-ASKED @ -> 7 TRUE -299 }T
T{ SITE-HOLDER TASK-STATE TASK-CANCELLED = -> TRUE }T
T{ SITE-HOLD-PORT S" http://localhost:%d/hello" FORMAT ' HTTP-GET CATCH NIP NIP -> -274 }T

: SITE-ANYWHERE ( -- )  0 ['] SITE-ROUTE HTTP-SERVE ;
T{ ' SITE-ANYWHERE SITE-HOLDER START-TASK PAUSE SITE-HOLDER TASK-STATE TASK-WAITING = -> TRUE }T
T{ SITE-HOLDER KILL SITE-HOLDER TASK-STATE TASK-CANCELLED = -> TRUE }T

T{ S" site-bytes.bin" DELETE-FILE S" site-saved.bin" DELETE-FILE S" garden.CSS" DELETE-FILE -> 0 0 0 }T
SITE-PAGE $FREE  SITE-FILES FREE THROW

PREVIOUS

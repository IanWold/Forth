\ HTTP requests: HTTP-GET and the other words that talk to web servers, with TLS sockets and WebSockets, over libcurl on Linux and macOS and WinHTTP and Schannel on Windows, which REQUIRE net adds to the NET word list.
\ Exports: HTTP-TIMEOUT HTTP-LIMIT HTTP-COOKIES HTTP-GET HTTP-POST HTTP-PUT HTTP-PATCH HTTP-DELETE HTTP-REQUEST HTTP-SAVE HTTP-UPLOAD HTTP-OPEN HTTP-HEADER HTTP-HEADER@ HTTP-FIELD HTTP-FILE-FIELD CLEAR-COOKIES OPEN-TLS-SOCKET OPEN-WEBSOCKET MESSAGE-END? BINARY-MESSAGES
\ Word list: NET

PACKAGE NET-PARTS

S" PLATFORM" ENVIRONMENT? DROP  2DUP S" win-" STRING-PREFIX? CONSTANT WINDOWS  S" osx-" STRING-PREFIX? CONSTANT MACOS

65536 CONSTANT ROOM

C-LIBRARY net-memory
C-FUNCTION C-REALLOC realloc a u -- a
C-FUNCTION C-FREE free a -- void
C-FUNCTION C-COPY memcpy a a u -- a
C-FUNCTION C-MOVE memmove a a u -- a
C-FUNCTION C-FIND memchr a int u -- a
END-C-LIBRARY

BEGIN-STRUCTURE TRANSFER
    FIELD: TARGET
    FIELD: #TARGET
    FIELD: VERB
    FIELD: #VERB
    FIELD: PAYLOAD
    FIELD: #PAYLOAD
    FIELD: EXTRA
    FIELD: #EXTRA
    FIELD: RECEIVED
    FIELD: FILLED
    FIELD: CAPACITY
    FIELD: SAVING
    FIELD: DESTINATION
    FIELD: #DESTINATION
    FIELD: HANDLE
    FIELD: CONNECTION
    FIELD: LISTED
    FIELD: SCRATCH
    FIELD: DEADLINE
    FIELD: HOST
    FIELD: #HOST
    FIELD: PORT
    FIELD: SECURE
    FIELD: SPOKEN
    FIELD: AS-BODY
    FIELD: AS-HEAD
    FIELD: AS-READ
    FIELD: RELEASING
    FIELD: STREAMING
    FIELD: CONSUMED
    FIELD: EXPECTED
    FIELD: PAUSED
    FIELD: HEADED
    FIELD: DONE
    FIELD: RESULT
    FIELD: RAW
    FIELD: UPLOADING
    FIELD: SOURCE
    FIELD: #SOURCE
    FIELD: PIECES
    FIELD: #PIECES
    FIELD: STAGED
    FIELD: GATHERED
    FIELD: BOUNDARY
    FIELD: #BOUNDARY
    FIELD: SESSION-OF
    FIELD: HOP-URL
    FIELD: #HOP-URL
    FIELD: HOPS
    FIELD: STATUS
    FIELD: HEAD-OPEN
    FIELD: HEAD-BYTES
    FIELD: HEAD-LINES
    FIELD: REDIRECTING
    FIELD: LIMIT
    FIELD: SESSION-HANDLE
    FIELD: SENT-BYTES
    FIELD: FETCHING
    FIELD: RECEIVING
END-STRUCTURE

1 CELLS +USER ADDED
1 CELLS +USER SENT
$USER ASKED
$USER ANSWERED
$USER LOOKED
1 CELLS +USER FIELDED
1 CELLS +USER POSTED
$USER FIELDS
ADDED CATCH-RESTORES
FIELDED CATCH-RESTORES

PUBLIC

100000 VALUE HTTP-TIMEOUT ( -- n )
\G Leaves how many milliseconds an HTTP request can take before it throws exception -292.
\G It's 100000 at first, which is 100 seconds, and it's a VALUE, so TO changes it.
\G When it's 0, a request can take as long as it needs.
\G
\G     200 TO HTTP-TIMEOUT
\G     S" http://localhost:8765/slow" ' HTTP-GET CATCH .  2DROP  \ -292
\G     100000 TO HTTP-TIMEOUT
\G
\G The test server's /slow page waits two seconds before it answers.
\G The time counts from the start of the request to the end of what the server sends, so it includes downloading a file with HTTP-SAVE and sending one with HTTP-UPLOAD.
\G For HTTP-OPEN it counts until the answer's headers arrive, and for OPEN-WEBSOCKET until the server has agreed, so a stream can go on for as long as it lasts.
\G Connecting is part of it, so the HTTP words and OPEN-WEBSOCKET go by HTTP-TIMEOUT rather than SET-CONNECT-TIMEOUT.
\G It counts real time, as SET-SOCKET-TIMEOUT does, since waits for the network take their real time under FAKE-CLOCK-EXECUTE, so a request still times out on a fake clock.
\G Ctrl+C stops a request whatever HTTP-TIMEOUT is.
\G On Windows, where WinHTTP waits in calls that can't be stopped partway, Ctrl+C, TIMEOUT-EXECUTE and KILL stop a request once the call it's in returns, and HTTP-TIMEOUT limits how long that can be.
\G
\G HTTP-TIMEOUT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-GET, HTTP-SAVE, HTTP-OPEN, OPEN-WEBSOCKET, SET-CONNECT-TIMEOUT, CATCH

16777216 VALUE HTTP-LIMIT ( -- n )
\G Leaves the most bytes that the answer to an HTTP request can have, past which the request throws exception -59.
\G It's 16777216 at first, which is 16 MiB, and it's a VALUE, so TO changes it.
\G When it's 0, an answer can be as long as a string can hold.
\G
\G     5 TO HTTP-LIMIT
\G     S" http://localhost:8765/hello" ' HTTP-GET CATCH .  2DROP  \ -59
\G     16777216 TO HTTP-LIMIT
\G
\G The test server's /hello page is 13 bytes long.
\G HTTP-GET, HTTP-POST, HTTP-PUT, HTTP-PATCH, HTTP-DELETE, HTTP-REQUEST and HTTP-UPLOAD go by it, since they keep the whole answer in memory, so a server can't fill the memory with one.
\G It counts the answer after decompression, so a small compressed answer that would unpack to more stops at the limit too, and when the answer's Content-Length is longer, the request throws before reading any of it.
\G HTTP-SAVE and HTTP-OPEN don't go by it, since they don't keep the answer, so HTTP-SAVE writes a file of any size, and HTTP-TIMEOUT limits how long that can take.
\G The answer's headers have limits of their own, which no setting changes: 307200 bytes in all, 5000 lines, and less than 102400 bytes a line, as libcurl has, past which a request throws exception -274.
\G
\G HTTP-LIMIT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-GET, HTTP-TIMEOUT, HTTP-SAVE, HTTP-OPEN

FALSE VALUE HTTP-COOKIES ( -- flag )
\G Leaves TRUE while HTTP requests keep the cookies that servers set and send them back, as a browser does, or FALSE, which it is at first.
\G It's a VALUE, so TO changes it:
\G
\G     TRUE TO HTTP-COOKIES
\G     S" http://localhost:8765/cookies/set?station=7" HTTP-GET .  DROP FREE THROW  \ 200
\G     S" http://localhost:8765/cookies" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 station=7
\G     CLEAR-COOKIES  FALSE TO HTTP-COOKIES
\G
\G The test server's /cookies/set page sets a cookie for each name in its query, and its /cookies page answers with the cookies it was sent.
\G A kept cookie goes back only to the site and the paths it was set for, only over HTTPS if it was set as Secure, and only until it expires, as in a browser.
\G They're kept in memory until the program ends or CLEAR-COOKIES forgets them, so a script that logs in does it each time it runs.
\G Every task shares them, as the tabs of a browser do.
\G While it's FALSE, requests neither send the kept cookies nor keep new ones, and HTTP-HEADER can still send a Cookie header of its own.
\G OPEN-WEBSOCKET doesn't send them.
\G
\G HTTP-COOKIES isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: CLEAR-COOKIES, HTTP-GET, HTTP-HEADER

PRIVATE

: KEPT ( addr u -- addr2 u2 )  SAVE-MEM OVER FREE-LATER DROP ;

: DUE ( n -- deadline )  DUP 0> IF  REAL-COUNTER +  ELSE  DROP 0  THEN ;

: REMAINING ( deadline -- n )  DUP IF  REAL-COUNTER - 1 MAX  THEN ;

: OVERDUE? ( deadline -- flag )  DUP IF  REAL-COUNTER - 0> 0=  THEN ;

: CONNECT-LIMIT ( -- n )  GET-CONNECT-TIMEOUT  DUP 1 $FFFFFFFF WITHIN AND ;

: CONNECT-TIMED-OUT ( addr u n -- )
    {: host hosts port :}
    -292 host hosts port CONNECT-LIMIT S" Unable to connect to %s on port %d: Timed out after %d ms, which SET-CONNECT-TIMEOUT sets." FORMAT THROW$ ;

: FIRST-LINES ( addr u n -- addr u2 )
    >R OVER SWAP R>
    0 ?DO  10 SCAN DUP IF  1 /STRING  THEN  LOOP
    DROP OVER - ;

: LINE-COUNT ( addr u -- n )  0 -ROT  BOUNDS ?DO  I C@ 10 = -  LOOP ;

: WAITING ( -- n )  ADDED @ SENT @ - 0 MAX ;

: CAUGHT-UP ( -- )
    SENT @ ADDED @ MAX ADDED !
    ASKED $@ LINE-COUNT WAITING > IF
        ASKED $@ WAITING FIRST-LINES SAVE-MEM  2DUP ASKED $!  DROP FREE THROW
    THEN ;

: TAKEN ( -- addr u )
    ASKED $@ WAITING FIRST-LINES KEPT
    ADDED @ SENT @ MAX DUP ADDED ! SENT !
    ASKED $FREE ;

: PIECE ( addr1 u1 -- addr2 u2 addr3 u3 )
    0. 2SWAP >NUMBER  1 /STRING  2SWAP D>S {: rest rests count :}
    rest count CHARS +  rests count -  rest count ;

: ENTRY ( addr1 u1 -- addr2 u2 char addr3 u3 addr4 u4 )
    OVER C@ {: kind :}
    1 /STRING PIECE {: name names :}
    PIECE {: value values :}
    kind name names value values ;

: ENTRY-COUNT ( addr u -- n )
    0 -ROT  BEGIN  DUP 0>  WHILE  ENTRY 2DROP 2DROP DROP  ROT 1+ -ROT  REPEAT  2DROP ;

: FIRST-ENTRIES ( addr u n -- addr u2 )
    >R OVER SWAP R>
    0 ?DO  DUP 0> 0= IF  LEAVE  THEN  ENTRY 2DROP 2DROP DROP  LOOP
    DROP OVER - ;

: FIELDS-WAITING ( -- n )  FIELDED @ POSTED @ - 0 MAX ;

: FIELDS-CAUGHT-UP ( -- )
    POSTED @ FIELDED @ MAX FIELDED !
    FIELDS $@ ENTRY-COUNT FIELDS-WAITING > IF
        FIELDS $@ FIELDS-WAITING FIRST-ENTRIES SAVE-MEM  2DUP FIELDS $!  DROP FREE THROW
    THEN ;

: FIELDS-TAKEN ( -- addr u )
    FIELDS $@ FIELDS-WAITING FIRST-ENTRIES KEPT
    FIELDED @ POSTED @ MAX DUP FIELDED ! POSTED !
    FIELDS $FREE ;

: ENTERED ( addr1 u1 addr2 u2 addr3 u3 -- )
    {: name names value values kind kinds :}
    FIELDS-CAUGHT-UP
    kind kinds FIELDS $+!
    names S" %d:" FORMAT FIELDS $+!  name names FIELDS $+!
    values S" %d:" FORMAT FIELDS $+!  value values FIELDS $+!
    1 FIELDED +! ;

: NAME-OF ( addr u -- addr2 u2 )  2DUP [CHAR] : SCAN NIP - TRIM ;

: VALUE-OF ( addr u -- addr2 u2 )  [CHAR] : SCAN DUP IF  1 /STRING  THEN  TRIM ;

: TOKEN? ( char -- flag )
    DUP [CHAR] 0 [CHAR] 9 1+ WITHIN  OVER $20 OR [CHAR] a [CHAR] z 1+ WITHIN OR
    SWAP S" !#$%&'*+-.^_`|~" ROT SCAN NIP 0<> OR ;

: NAME-BAD? ( addr u -- flag )
    DUP 0= IF  2DROP TRUE EXIT  THEN
    FALSE -ROT  BOUNDS ?DO  I C@ TOKEN? 0= OR  LOOP ;

: BREAKS? ( addr u -- flag )
    2DUP 10 SCAN NIP >R  2DUP 13 SCAN NIP >R  0 SCAN NIP  R> OR R> OR 0<> ;

: NAMED? ( flag addr1 u1 addr2 u2 -- flag addr1 u1 )
    {: flag name names line lines :}
    line lines NAME-OF name names CAPSCOMPARE 0=  flag OR  name names ;

: ASKED-FOR? ( addr u record -- flag )
    >R FALSE -ROT  R> DUP EXTRA @ SWAP #EXTRA @  10 ['] NAMED? SPLIT  2DROP ;

: ANSWERED? ( addr u -- flag )  FALSE -ROT  ANSWERED $@  10 ['] NAMED? SPLIT  2DROP ;

: TRIMMED ( addr u1 -- addr u2 )
    BEGIN  DUP  WHILE
        2DUP 1- CHARS + C@  DUP [CHAR] . =  SWAP BL 1+ < OR
    WHILE  1-  REPEAT  THEN ;

: UNREACHED ( n1 addr u record -- )  DUP TARGET @ SWAP #TARGET @ 2SWAP TRIMMED S" Unable to reach %s: %s." FORMAT THROW$ ;

: STATUS-OF ( addr u -- n )  BL SCAN DUP IF  1 /STRING  THEN  0. 2SWAP >NUMBER 2DROP D>S ;

: UNENDED ( addr u -- addr u2 )
    DUP IF  2DUP 1- CHARS + C@ 10 = IF  1-  THEN  THEN
    DUP IF  2DUP 1- CHARS + C@ 13 = IF  1-  THEN  THEN ;

: TRAILED ( addr u -- addr u2 )  BEGIN  DUP  WHILE  2DUP 1- CHARS + C@ BL 1+ <  WHILE  1-  REPEAT  THEN ;

: LED ( addr u -- addr2 u2 )  BEGIN  DUP  WHILE  OVER C@ BL 1+ <  WHILE  1 /STRING  REPEAT  THEN ;

: PLAIN? ( addr u -- flag )  TRUE -ROT  BOUNDS ?DO  I C@ 127 > IF  0= LEAVE  THEN  LOOP ;

: WIDE? ( addr u -- flag )  FALSE -ROT  BOUNDS ?DO  I C@ 255 > IF  0= LEAVE  THEN  LOOP ;

: LENIENT ( addr u -- addr2 u2 )
    S>FILE {: file :}
    file UTF8 OPEN-TEXT THROW {: layer :}
    layer SLURP-FID  layer CLOSE-FILE DROP  file CLOSE-FILE DROP ;

: ANSWER-TEXT ( addr u -- )
    OVER C@ DUP BL = SWAP 9 = OR IF
        ANSWERED $@ NIP 0= IF  2DROP EXIT  THEN
        LED  S"  " ANSWERED $+!  ANSWERED $+!  EXIT
    THEN
    ANSWERED $@ NIP IF  S\" \n" ANSWERED $+!  THEN
    ANSWERED $+! ;

: DECODED-ANSWER ( addr u -- )
    2DUP PLAIN?  2 PICK 2 PICK WIDE? OR IF  ANSWER-TEXT EXIT  THEN
    2DUP ['] UTF8> CATCH 0= IF  2SWAP 2DROP ANSWER-TEXT EXIT  THEN
    2DROP  LENIENT  OVER >R  ANSWER-TEXT  R> FREE THROW ;

: HEAD-COUNTED ( u record -- )
    {: wire record :}
    wire record HEAD-BYTES +!
    wire 102400 < 0= IF  -274 S" The answer has a header line of 102400 bytes or more" record UNREACHED  THEN
    record HEAD-BYTES @ 307200 > IF  -274 S" The answer's headers are longer than 307200 bytes" record UNREACHED  THEN ;

: ANSWER-LINE ( addr u n record -- )
    {: line lines wire record :}
    wire record HEAD-COUNTED
    line lines UNENDED {: text texts :}
    texts 0= IF  FALSE record HEAD-OPEN !  EXIT  THEN
    record HEAD-OPEN @ 0=  text texts S" HTTP/" STRING-PREFIX? AND IF
        ANSWERED $FREE  TRUE record HEAD-OPEN !  text texts STATUS-OF record STATUS !  EXIT
    THEN
    1 record HEAD-LINES +!
    record HEAD-LINES @ 5000 > IF  -274 S" The answer has more than 5000 header lines" record UNREACHED  THEN
    text texts TRAILED  DUP 0= IF  2DROP EXIT  THEN
    DECODED-ANSWER ;

: NEXT-LINE ( addr u -- addr2 u2 addr3 u3 )
    2DUP 10 SCAN  2SWAP 2 PICK -  2SWAP DUP IF  1 /STRING  THEN  2SWAP ;

: LOCATION ( -- addr u )
    ANSWERED $@
    BEGIN  DUP  WHILE
        NEXT-LINE  2DUP NAME-OF S" Location" CAPSCOMPARE 0= IF  2SWAP 2DROP VALUE-OF EXIT  THEN
        2DROP
    REPEAT ;

: FOLLOWS? ( record -- flag )
    STATUS @  DUP 301 304 WITHIN  SWAP 307 309 WITHIN OR  S" Location" ANSWERED? AND ;

: HEADLESS ( record -- )  >R  -274 S" The answer ends before its headers do" R> UNREACHED ;

67108864 CONSTANT STRING-BYTES

: BODY-MOST ( record -- n )  LIMIT @ ?DUP 0= IF  STRING-BYTES  THEN ;

: OVER-LIMIT ( record -- )
    LIMIT @ ?DUP IF  -59 SWAP S" The answer is longer than HTTP-LIMIT's %d bytes." FORMAT THROW$  THEN
    -59 STRING-BYTES S" The answer is longer than %d bytes, more than a string can hold." FORMAT THROW$ ;

: LIMITS? ( record -- flag )  LIMIT @ 0< 0= ;

: ADD-ANSWER ( addr1 u1 addr2 u2 -- addr1 u1 )
    {: name names line lines :}
    line lines NAME-OF name names CAPSCOMPARE 0= IF
        LOOKED $@ NIP IF  S" , " LOOKED $+!  THEN
        line lines VALUE-OF LOOKED $+!
    THEN
    name names ;

: METHOD? ( addr u -- )
    DUP 0= IF  2DROP -275 S" Requires a method such as GET or POST, not ." THROW$  THEN
    2DUP BOUNDS DO
        I C@ $20 OR [CHAR] a [CHAR] z 1+ WITHIN 0= IF
            -275 -ROT S" Requires a method such as GET or POST, not %s." FORMAT THROW$
        THEN
    LOOP
    2DROP ;

: WEB-URL? ( addr u -- flag )
    2DUP 7 MIN S" http://" CAPSCOMPARE 0= >R
    8 MIN S" https://" CAPSCOMPARE 0= R> OR ;

: SPACED? ( addr u -- flag )  FALSE -ROT  BOUNDS ?DO  I C@ DUP BL 1+ <  SWAP 127 = OR OR  LOOP ;

: URL? ( addr u -- )
    2DUP WEB-URL? 0= IF  -275 -ROT S" Requires a URL that starts with http:// or https://, not %s." FORMAT THROW$  THEN
    2DUP SPACED? IF  -275 -ROT S" Requires a URL without spaces or control characters, not %s." FORMAT THROW$  THEN
    2DROP ;

: HEADER? ( addr u -- )
    2DUP [CHAR] : SCAN NIP 0=  >R  2DUP NAME-OF NAME-BAD?  >R  2DUP BREAKS?  R> OR R> OR IF
        -275 -ROT S" Requires a header written as Name: value, not %s." FORMAT THROW$
    THEN
    2DROP ;

: SENDS? ( record -- flag )
    DUP #PAYLOAD @ 0> IF  DROP TRUE EXIT  THEN
    DUP VERB @ SWAP #VERB @
    2DUP S" POST" STR= >R  2DUP S" PUT" STR= >R  S" PATCH" STR=  R> OR R> OR ;

: VERB? ( addr u record -- flag )  DUP VERB @ SWAP #VERB @ STR= ;

: GROWN ( u record -- )
    {: more record :}
    record FILLED @ more + 1+  DUP record CAPACITY @ > IF
        record CAPACITY @ 2* MAX ROOM MAX
        record RECEIVED @ OVER C-REALLOC
        DUP 0= IF  -59 S" Unable to allocate native memory." THROW$  THEN
        record RECEIVED !  record CAPACITY !  EXIT
    THEN
    DROP ;

: UNWRITTEN ( record -- )  -37 SWAP DUP DESTINATION @ SWAP #DESTINATION @ S" Unable to write %s." FORMAT THROW$ ;

: OPENED-FILE ( record -- fileid )
    DUP SAVING @ ?DUP IF  NIP EXIT  THEN
    DUP DESTINATION @ OVER #DESTINATION @ W/O BIN CREATE-FILE IF  DROP UNWRITTEN  THEN
    TUCK SWAP SAVING ! ;

: SAVE-CHUNK ( a u record -- )
    {: from count record :}
    from count NATIVE>BYTES record OPENED-FILE WRITE-FILE IF  record UNWRITTEN  THEN ;

: KEEP-CHUNK ( a u record -- )
    {: from count record :}
    record LIMITS? IF  record FILLED @ count + record BODY-MOST > IF  record OVER-LIMIT  THEN  THEN
    count record GROWN
    record RECEIVED @ record FILLED @ +  from count C-COPY DROP
    count record FILLED +! ;

: CHUNK ( a u record -- )  DUP DESTINATION @ IF  SAVE-CHUNK  ELSE  KEEP-CHUNK  THEN ;

: PENDING ( record -- n )  DUP FILLED @ SWAP CONSUMED @ - ;

: COMPACTED ( record -- )
    {: record :}
    record CONSUMED @ IF
        record RECEIVED @  DUP record CONSUMED @ +  record PENDING  C-MOVE DROP
        record PENDING record FILLED !  0 record CONSUMED !
    THEN ;

: TEXT-OF ( record -- addr u )
    DUP RECEIVED @ SWAP FILLED @ {: bytes many :}
    bytes 0= IF  1 ALLOCATE THROW 0 EXIT  THEN
    0 bytes many + NATIVE-C!
    bytes 0 many C-FIND 0= IF
        bytes NATIVE>STRING  DUP 1 MAX ALLOCATE THROW  SWAP  2DUP 2>R MOVE  2R> EXIT
    THEN
    bytes many NATIVE>BYTES S>FILE {: file :}
    file UTF8 OPEN-TEXT THROW {: layer :}
    layer SLURP-FID  layer CLOSE-FILE DROP  file CLOSE-FILE DROP ;

: CLEANED ( addr u -- addr2 u2 )
    DUP CHARS ALLOCATE THROW  DUP FREE-LATER DROP  {: from count into :}
    count 0 ?DO
        from I CHARS + C@  DUP $D800 $E000 WITHIN  OVER $10FFFF U> OR IF  DROP $FFFD  THEN
        into I CHARS + C!
    LOOP
    into count ;

: ENCODED ( addr u -- addr2 u2 )
    2DUP 2>R ['] >UTF8 CATCH IF  2DROP 2R> CLEANED >UTF8 EXIT  THEN
    2R> 2DROP ;

: TIMED-OUT ( record -- )
    -292 SWAP DUP TARGET @ SWAP #TARGET @ HTTP-TIMEOUT
    S" Unable to reach %s: Timed out after %d ms, which HTTP-TIMEOUT sets." FORMAT THROW$ ;

: UNREAD ( record -- )  -37 SWAP DUP TARGET @ SWAP #TARGET @ S" Unable to read what goes to %s." FORMAT THROW$ ;

: PORT-OF ( addr u record -- )
    {: digits many record :}
    0. digits many >NUMBER NIP NIP  many 0= OR  OVER 1 65536 WITHIN 0= OR IF
        DROP  -275 record TARGET @ record #TARGET @ S" Requires a URL with a port from 1 to 65535, not %s." FORMAT THROW$
    THEN
    record PORT ! ;

: AUTHORITY ( addr u record -- )
    {: place length record :}
    place length
    2DUP [CHAR] @ SCAN DUP IF  2SWAP 2DROP 1 /STRING  ELSE  2DROP  THEN
    2DUP S" [" STRING-PREFIX? IF
        2DUP [CHAR] ] SCAN DUP IF  1 /STRING  THEN
    ELSE
        2DUP [CHAR] : SCAN
    THEN
    {: server servers rest rests :}
    servers rests - record #HOST !  server record HOST !
    rests IF  rest rests 1 /STRING record PORT-OF  THEN
    record #HOST @ 0= IF
        -275 record TARGET @ record #TARGET @ S" Requires a URL with the name of a server, not %s." FORMAT THROW$
    THEN ;

: SPLIT-URL ( record -- addr u )
    {: record :}
    record HOP-URL @ record #HOP-URL @
    2DUP S" ://" SEARCH DROP {: whole wholes after afters :}
    whole wholes afters -  2DUP S" https" CAPSCOMPARE 0=  -ROT S" wss" CAPSCOMPARE 0=  OR  DUP record SECURE !
    IF  443  ELSE  80  THEN  record PORT !
    after afters 3 /STRING
    2DUP [CHAR] # SCAN NIP -
    2DUP  BEGIN  DUP  WHILE  OVER C@ DUP [CHAR] / = SWAP [CHAR] ? = OR 0=  WHILE  1 /STRING  REPEAT  THEN
    {: start total rest rests :}
    start total rests - record AUTHORITY
    rests 0= IF  S" /" EXIT  THEN
    rest C@ [CHAR] ? = IF  rest rests S" /%s" FORMAT EXIT  THEN
    rest rests ;

: SCHEME-CHAR? ( char -- flag )
    DUP $20 OR [CHAR] a [CHAR] z 1+ WITHIN  OVER [CHAR] 0 [CHAR] 9 1+ WITHIN OR
    SWAP S" +-." ROT SCAN NIP 0<> OR ;

: SCHEMED? ( addr u -- flag )
    DUP 0= IF  2DROP FALSE EXIT  THEN
    OVER C@ $20 OR [CHAR] a [CHAR] z 1+ WITHIN 0= IF  2DROP FALSE EXIT  THEN
    BEGIN  DUP  WHILE
        OVER C@ [CHAR] : = IF  2DROP TRUE EXIT  THEN
        OVER C@ SCHEME-CHAR? 0= IF  2DROP FALSE EXIT  THEN
        1 /STRING
    REPEAT
    2DROP FALSE ;

: PART-END ( addr u -- u2 )
    TUCK  BEGIN  DUP  WHILE  OVER C@ DUP [CHAR] / = OVER [CHAR] ? = OR SWAP [CHAR] # = OR 0=  WHILE  1 /STRING  REPEAT  THEN
    NIP - ;

: ORIGIN-END ( addr u -- u2 )
    2DUP S" ://" SEARCH 0= IF  2DROP NIP EXIT  THEN
    3 /STRING  2DUP PART-END /STRING  NIP - NIP ;

: POPPED ( addr u -- addr u2 )
    BEGIN  DUP  WHILE  1-  2DUP CHARS + C@ [CHAR] / =  UNTIL  THEN ;

: DOT-PIECE ( addr1 u1 flag addr2 u2 -- addr1 u3 flag2 )
    {: out made dotted piece pieces :}
    piece pieces S" ." STR= IF  out made TRUE EXIT  THEN
    piece pieces S" .." STR= IF  out made POPPED TRUE EXIT  THEN
    [CHAR] / out made CHARS + C!
    piece  out made 1+ CHARS +  pieces CHARS MOVE
    out made 1+ pieces + FALSE ;

: UNDOTTED ( addr u -- addr2 u2 )
    DUP 0= IF  EXIT  THEN
    OVER C@ [CHAR] / <> IF  EXIT  THEN
    DUP 1+ CHARS ALLOCATE THROW  DUP FREE-LATER DROP  {: path paths out :}
    out 0 FALSE  path paths 1 /STRING [CHAR] / ['] DOT-PIECE SPLIT
    IF  [CHAR] / 2 PICK 2 PICK CHARS + C!  1+  THEN ;

: DIRECTORY ( addr u -- addr u2 )
    BEGIN  DUP  WHILE  2DUP 1- CHARS + C@ [CHAR] / <>  WHILE  1-  REPEAT  THEN ;

: MERGED ( addr1 u1 addr2 u2 -- addr3 u3 )
    {: base bases ref refs :}
    base bases ORIGIN-END {: origin :}
    base bases origin /STRING  2DUP [CHAR] ? SCAN NIP -  2DUP [CHAR] # SCAN NIP -  {: path paths :}
    refs 0= IF  base bases 2DUP [CHAR] # SCAN NIP -  EXIT  THEN
    ref C@ [CHAR] / = IF  base origin ref refs S" %s%s" FORMAT KEPT EXIT  THEN
    ref C@ [CHAR] ? = IF  base origin path paths ref refs S" %s%s%s" FORMAT KEPT EXIT  THEN
    paths 0= IF  base origin ref refs S" %s/%s" FORMAT KEPT EXIT  THEN
    base origin  path paths DIRECTORY  ref refs S" %s%s%s" FORMAT KEPT ;

: ABSOLUTE ( addr1 u1 addr2 u2 -- addr3 u3 )
    {: base bases ref refs :}
    ref refs SCHEMED? IF  ref refs EXIT  THEN
    ref refs S" //" STRING-PREFIX? IF  base  base bases [CHAR] : SCAN NIP bases SWAP -  ref refs S" %s:%s" FORMAT KEPT EXIT  THEN
    base bases ref refs MERGED ;

: ESCAPED-PART ( addr u record -- addr2 u2 )
    {: record :}
    record GATHERED $FREE
    ENCODED KEPT BOUNDS ?DO
        I C@ 33 127 WITHIN IF  I 1 record GATHERED $+!  ELSE  S" %" record GATHERED $+!  I 1 >HEX record GATHERED $+!  THEN
    LOOP
    record GATHERED $@ KEPT  record GATHERED $FREE ;

: RESOLVED ( addr1 u1 addr2 u2 record -- addr3 u3 )
    {: record :}
    2DUP [CHAR] # SCAN NIP -  LED TRAILED  ABSOLUTE  2DUP ORIGIN-END {: url urls origin :}
    url origin  url urls origin /STRING  2DUP [CHAR] ? SCAN {: query queries :}  queries - UNDOTTED
    query queries S" %s%s" FORMAT KEPT  record ESCAPED-PART
    S" %s%s" FORMAT KEPT ;

: CREDENTIAL? ( addr u -- flag )
    NAME-OF  2DUP S" Authorization" CAPSCOMPARE 0= >R  2DUP S" Proxy-Authorization" CAPSCOMPARE 0= >R
    2DUP S" Cookie" CAPSCOMPARE 0= >R  S" Host" CAPSCOMPARE 0=  R> OR R> OR R> OR ;

: CREDENTIAL-FREE ( record addr u -- record )
    DUP 0= IF  2DROP EXIT  THEN
    2DUP CREDENTIAL? IF  2DROP EXIT  THEN
    2 PICK GATHERED $+!  S\" \n" 2 PICK GATHERED $+! ;

: UNCREDENTIALED ( record -- )
    {: record :}
    record GATHERED $FREE
    record  record EXTRA @ record #EXTRA @  10 ['] CREDENTIAL-FREE SPLIT  DROP
    record GATHERED $@ KEPT  record #EXTRA !  record EXTRA !
    record GATHERED $FREE ;

: UNBODIED ( record -- )
    {: record :}
    S" GET" record #VERB ! record VERB !
    0 record #PAYLOAD !
    record SOURCE @ ?DUP IF  CLOSE-FILE DROP  0 record SOURCE !  THEN ;

: REDIRECT-METHOD ( record -- )
    {: record :}
    record STATUS @ {: code :}
    code 303 =  S" GET" record VERB? 0= AND  S" HEAD" record VERB? 0= AND
    code 303 <  S" POST" record VERB? AND  OR IF  record UNBODIED EXIT  THEN
    record SOURCE @ IF  -274 code S" The server redirected with status %d, which would send the file again" FORMAT KEPT record UNREACHED  THEN ;

: REDIRECTED ( addr1 u1 addr2 u2 record -- )
    {: why whys next nexts record :}
    -274 next nexts why whys S" The server redirected to %s, %s" FORMAT KEPT record UNREACHED ;

: FOLLOWED ( record -- )
    {: record :}
    record HOPS @ 50 = IF  -274 S" The server redirected more than 50 times" record UNREACHED  THEN
    1 record HOPS +!
    record HOP-URL @ record #HOP-URL @  LOCATION  record RESOLVED  {: next nexts :}
    next nexts WEB-URL? 0= IF  S" which doesn't start with http:// or https://" next nexts record REDIRECTED  THEN
    record SECURE @  record HOST @ record #HOST @  record PORT @  {: was-secure was-host was-hosts was-port :}
    next nexts record #HOP-URL ! record HOP-URL !
    record ['] SPLIT-URL CATCH IF  DROP  S" which isn't a URL that net can reach" next nexts record REDIRECTED  THEN
    2DROP
    was-secure  record SECURE @ 0= AND IF  S" which isn't HTTPS, from an HTTPS URL" next nexts record REDIRECTED  THEN
    record SECURE @ was-secure <>  record PORT @ was-port <> OR  record HOST @ record #HOST @ was-host was-hosts CAPSCOMPARE 0<> OR IF
        record UNCREDENTIALED
    THEN
    record REDIRECT-METHOD
    0 record STATUS !  FALSE record REDIRECTING !  FALSE record HEADED !  FALSE record DONE !  0 record RESULT !
    FALSE record PAUSED !  0 record FILLED !  0 record CONSUMED ! ;

: BRACKETLESS ( addr u -- addr2 u2 )
    DUP 2 < IF  EXIT  THEN
    OVER C@ [CHAR] [ = IF  2DUP 1- CHARS + C@ [CHAR] ] = IF  1 /STRING 1-  THEN  THEN ;

: ADD-PIECE ( fileid record -- )
    {: file record :}
    file  record PIECES @ record #PIECES @ CELLS +  !
    1 record #PIECES +! ;

: ADD-SIZE ( n record -- )
    DUP #SOURCE @ 0< IF  2DROP EXIT  THEN
    #SOURCE +! ;

: READABLE ( addr u record -- )
    {: path paths record :}
    path paths R/O BIN OPEN-FILE IF  DROP -37 path paths S" Unable to read %s." FORMAT THROW$  THEN
    DUP record ADD-PIECE
    FILE-SIZE IF  2DROP -1 record #SOURCE !  ELSE  D>S record ADD-SIZE  THEN ;

: FLUSHED ( record -- )
    {: record :}
    record GATHERED $@ NIP IF
        record GATHERED $@ ENCODED  DUP record ADD-SIZE  S>FILE record ADD-PIECE
        record GATHERED $FREE
    THEN ;

: CONCATENATED ( record -- )
    {: record :}
    record #PIECES @ 0 ?DO  record PIECES @ I CELLS + @  LOOP
    record #PIECES @ OPEN-CONCAT THROW  record SOURCE ! ;

: UNTYPED-LINE ( record addr u -- record )
    DUP 0= IF  2DROP EXIT  THEN
    2DUP NAME-OF S" Content-Type" CAPSCOMPARE 0= IF  2DROP EXIT  THEN
    2 PICK GATHERED $+!  S\" \n" 2 PICK GATHERED $+! ;

: TYPED ( addr u record -- )
    {: kind kinds record :}
    record GATHERED $FREE
    record  record EXTRA @ record #EXTRA @  10 ['] UNTYPED-LINE SPLIT  DROP
    S" Content-Type: " record GATHERED $+!  kind kinds record GATHERED $+!  S\" \n" record GATHERED $+!
    record GATHERED $@ KEPT  record #EXTRA !  record EXTRA !
    record GATHERED $FREE ;

: ESCAPED ( addr u -- addr2 u2 )
    S\" \"" S" %22" REPLACE-ALL KEPT  S" \r" S" %0D" REPLACE-ALL KEPT  S" \n" S" %0A" REPLACE-ALL KEPT ;

: LAST-PART ( addr u char -- addr2 u2 )
    {: mark :}
    BEGIN  2DUP mark SCAN DUP  WHILE  1 /STRING 2SWAP 2DROP  REPEAT
    2DROP ;

: FILE-NAME ( addr u -- addr2 u2 )  [CHAR] / LAST-PART  WINDOWS IF  [CHAR] \ LAST-PART  THEN ;

: FORM-ENTRY ( char addr1 u1 addr2 u2 record -- )
    {: kind name names value values record :}
    record BOUNDARY @ record #BOUNDARY @  name names ESCAPED
    S\" --%s\r\nContent-Disposition: form-data; name=\"%s\"" FORMAT record GATHERED $+!
    kind [CHAR] F = IF
        value values FILE-NAME ESCAPED S\" ; filename=\"%s\"\r\nContent-Type: application/octet-stream\r\n\r\n" FORMAT record GATHERED $+!
        record FLUSHED
        value values record READABLE
    ELSE
        S\" \r\n\r\n" record GATHERED $+!  value values record GATHERED $+!
    THEN
    S\" \r\n" record GATHERED $+! ;

: FORMED ( addr u record -- )
    {: entries many record :}
    12 RANDOM-BYTES >HEX S" ians-forth-%s" FORMAT KEPT  record #BOUNDARY !  record BOUNDARY !
    record BOUNDARY @ record #BOUNDARY @ S" multipart/form-data; boundary=%s" FORMAT KEPT record TYPED
    entries many ENTRY-COUNT 2* 1+ CELLS ALLOCATE THROW  record PIECES !
    entries many  BEGIN  DUP 0>  WHILE  ENTRY record FORM-ENTRY  REPEAT  2DROP
    record BOUNDARY @ record #BOUNDARY @ S\" --%s--\r\n" FORMAT record GATHERED $+!
    record FLUSHED
    record CONCATENATED ;

: CERTIFIED ( -- addr u )  S" SSL_CERT_FILE" GETENV ;

WINDOWS [IF]

    C-LIBRARY net-winhttp
    S" winhttp.dll" ADD-LIB
    S" kernel32.dll" ADD-LIB
    C-FUNCTION WIN-OPEN WinHttpOpen 0 uint 0 0 uint -- n
    STDCALL
    C-FUNCTION WIN-CONNECT WinHttpConnect n ws uint16 uint -- n
    STDCALL
    C-FUNCTION WIN-REQUEST WinHttpOpenRequest n ws ws 0 0 0 uint -- n
    STDCALL
    C-FUNCTION WIN-OPTION WinHttpSetOption n uint a uint -- int
    STDCALL
    C-FUNCTION WIN-TIMEOUTS WinHttpSetTimeouts n int int int int -- int
    STDCALL
    C-FUNCTION WIN-ADD-HEADERS WinHttpAddRequestHeaders n ws uint uint -- int
    STDCALL
    C-FUNCTION WIN-SEND WinHttpSendRequest n 0 uint a uint uint n -- int
    STDCALL
    BLOCKING
    C-FUNCTION WIN-WRITE WinHttpWriteData n b uint *uint -- int
    STDCALL
    BLOCKING
    C-FUNCTION WIN-RECEIVE WinHttpReceiveResponse n 0 -- int
    STDCALL
    BLOCKING
    C-FUNCTION WIN-QUERY WinHttpQueryHeaders n uint 0 a a 0 -- int
    STDCALL
    C-FUNCTION WIN-READ WinHttpReadData n a uint *uint -- int
    STDCALL
    BLOCKING
    C-FUNCTION WIN-AVAILABLE WinHttpQueryDataAvailable n *uint -- int
    STDCALL
    BLOCKING
    C-FUNCTION WIN-CLOSE WinHttpCloseHandle n -- int
    STDCALL
    C-FUNCTION MODULE GetModuleHandleW ws -- n
    STDCALL
    C-FUNCTION FORMATMESSAGE FormatMessageW uint n uint uint a uint 0 -- uint
    STDCALL
    END-C-LIBRARY

    C-LIBRARY net-schannel
    S" secur32.dll" ADD-LIB
    C-FUNCTION ACQUIRE AcquireCredentialsHandleW 0 ws uint 0 a 0 0 a 0 -- uint
    STDCALL
    C-FUNCTION INITIALIZE InitializeSecurityContextW a a ws uint uint uint a uint a a a 0 -- uint
    STDCALL
    C-FUNCTION ATTRIBUTES QueryContextAttributesW a uint a -- uint
    STDCALL
    C-FUNCTION ENCRYPT EncryptMessage a uint a uint -- uint
    STDCALL
    C-FUNCTION DECRYPT DecryptMessage a a uint 0 -- uint
    STDCALL
    C-FUNCTION CONTROL-TOKEN ApplyControlToken a a -- uint
    STDCALL
    C-FUNCTION FREE-TOKEN FreeContextBuffer a -- uint
    STDCALL
    C-FUNCTION DELETE-CONTEXT DeleteSecurityContext a -- uint
    STDCALL
    C-FUNCTION FREE-CREDENTIALS FreeCredentialsHandle a -- uint
    STDCALL
    END-C-LIBRARY

    4 CONSTANT AUTOMATIC-PROXY
    $800000 CONSTANT FLAG-SECURE
    19 CONSTANT QUERY-STATUS
    22 CONSTANT QUERY-RAW-HEADERS
    $20000000 CONSTANT QUERY-NUMBER
    $20000000 CONSTANT ADD-HEADER
    63 CONSTANT OPTION-DISABLE-FEATURE
    91 CONSTANT OPTION-HEADER-SIZE
    2 CONSTANT DISABLE-REDIRECTS
    8 CONSTANT DISABLE-KEEP-ALIVE
    $01000000 CONSTANT QUERY-WIRE
    5 CONSTANT QUERY-LENGTH
    $08000000 CONSTANT QUERY-NUMBER64
    118 CONSTANT OPTION-DECOMPRESSION
    1 CONSTANT DISABLE-COOKIES
    122 CONSTANT INSUFFICIENT-BUFFER
    12002 CONSTANT WINHTTP-TIMEOUT
    12005 CONSTANT WINHTTP-INVALID-URL
    12006 CONSTANT WINHTTP-UNRECOGNIZED-SCHEME

    VARIABLE OPENED-SESSION

    : DESCRIBED ( n a -- addr u )
        {: code text :}
        $1A00 S" winhttp.dll" MODULE code 0 text 512 FORMATMESSAGE  2* text SWAP NATIVE>BYTES UTF16>
        DUP 0= IF  2DROP code S" Windows error %d" FORMAT  THEN ;

    : REASON ( n -- addr u )  1024 ['] DESCRIBED NATIVE-ALLOCATE-EXECUTE ;

    : FAILED ( record -- )
        ERRNO {: record code :}
        code WINHTTP-TIMEOUT = IF  record TIMED-OUT  THEN
        code WINHTTP-INVALID-URL =  code WINHTTP-UNRECOGNIZED-SCHEME = OR  record HOPS @ 0= AND IF  -275  ELSE  -274  THEN
        code REASON record UNREACHED ;

    : USERS+! ( n place -- )  NATIVE-CELL+ DUP NATIVE@ UNDER+ NATIVE! ;

    : SESSION ( record -- n )
        {: record :}
        OPENED-SESSION @ 0= IF
            2 NATIVE-CELLS NATIVE-ALLOCATE THROW {: place :}
            AUTOMATIC-PROXY 0 WIN-OPEN  ?DUP 0= IF  0 0 WIN-OPEN  THEN
            ?DUP 0= IF  place NATIVE-FREE DROP  record FAILED  THEN
            place NATIVE!  place OPENED-SESSION !
        THEN
        OPENED-SESSION @  DUP record SESSION-OF !  1 OVER USERS+!  NATIVE@ ;

    : RETIRED ( place -- )
        DUP NATIVE-CELL+ NATIVE@ 0=  OVER OPENED-SESSION @ <> AND IF  DUP NATIVE@ WIN-CLOSE DROP  NATIVE-FREE DROP EXIT  THEN
        DROP ;

    : COOKIES-CLEARED ( -- )
        OPENED-SESSION @ ?DUP IF  0 OPENED-SESSION !  RETIRED  THEN ;

    : SET-NUMBER ( handle n1 n2 record -- )
        {: handle option value record :}
        value record SCRATCH @ NATIVE-L!
        handle option record SCRATCH @ 4 WIN-OPTION DROP ;

    : LIMITED ( record -- )
        {: record :}
        record DEADLINE @ IF
            record DEADLINE @ REAL-COUNTER -  DUP 0> 0= IF  DROP record TIMED-OUT  THEN
            $7FFFFFFF MIN
        ELSE
            -1
        THEN
        {: left :}
        record HANDLE @ left left left left WIN-TIMEOUTS DROP ;

    : ADD-LINE ( record addr u -- record )
        DUP 0= IF  2DROP EXIT  THEN
        2 PICK SPOKEN $+!  S\" \r\n" 2 PICK SPOKEN $+! ;

    : PREPARED ( addr u record -- )
        {: path paths record :}
        record SCRATCH @ 0= IF  16 NATIVE-ALLOCATE THROW record SCRATCH !  THEN
        record SESSION-HANDLE @ 0= IF  record SESSION record SESSION-HANDLE !  THEN
        record SESSION-HANDLE @ record HOST @ record #HOST @ record PORT @ 0 WIN-CONNECT
        ?DUP 0= IF  record FAILED  THEN
        record CONNECTION !
        record CONNECTION @ record VERB @ record #VERB @ path paths record SECURE @ IF  FLAG-SECURE  ELSE  0  THEN WIN-REQUEST
        ?DUP 0= IF  record FAILED  THEN
        record HANDLE !
        record HANDLE @ OPTION-DISABLE-FEATURE  DISABLE-REDIRECTS DISABLE-KEEP-ALIVE OR  HTTP-COOKIES 0= IF  DISABLE-COOKIES OR  THEN  record SET-NUMBER
        record HANDLE @ OPTION-HEADER-SIZE 614400 record SET-NUMBER
        record RAW @ 0= IF  record HANDLE @ OPTION-DECOMPRESSION 3 record SET-NUMBER  THEN
        record SPOKEN $FREE
        record  record EXTRA @ record #EXTRA @  10 ['] ADD-LINE SPLIT  DROP
        S" User-Agent" record ASKED-FOR? 0= IF  record S" User-Agent: ians-forth" ADD-LINE DROP  THEN
        record SOURCE @  record #SOURCE @ 0< AND IF  record S" Transfer-Encoding: chunked" ADD-LINE DROP  THEN
        record HANDLE @ record SPOKEN $@ -1 ADD-HEADER WIN-ADD-HEADERS 0= IF  record FAILED  THEN
        record SOURCE @ IF  0 record SENT-BYTES !  EXIT  THEN
        record SENDS? IF
            record PAYLOAD @ record #PAYLOAD @ ENCODED {: body bodies :}
            bodies IF
                0 bodies C-REALLOC  DUP 0= IF  -59 S" Unable to allocate native memory." THROW$  THEN  record RECEIVED !
                body record RECEIVED @ bodies >NATIVE
            THEN
            bodies
        ELSE
            0
        THEN
        record SENT-BYTES ! ;

    : WRITTEN ( addr u record -- )
        {: from count record :}
        record LIMITED
        record HANDLE @ from count count WIN-WRITE NIP 0= IF  record FAILED  THEN ;

    : STREAMED ( record -- )
        {: record :}
        record #SOURCE @ 0< {: chunked :}
        record STAGED @ 0= IF  ROOM CHARS ALLOCATE THROW record STAGED !  THEN
        BEGIN
            record STAGED @ ROOM record SOURCE @ READ-FILE IF  record UNREAD  THEN
            ?DUP
        WHILE
            {: count :}
            chunked IF  count S\" %x\r\n" FORMAT record WRITTEN  THEN
            record STAGED @ count record WRITTEN
            chunked IF  S\" \r\n" record WRITTEN  THEN
        REPEAT
        chunked IF  S\" 0\r\n\r\n" record WRITTEN  THEN ;

    : SENT-REQUEST ( record -- )
        {: record :}
        record LIMITED
        record SOURCE @ IF
            record HANDLE @ 0 0 0 record #SOURCE @ 0 MAX 0 WIN-SEND 0= IF  record FAILED  THEN
            record STREAMED
        ELSE
            record HANDLE @ 0 record RECEIVED @ record SENT-BYTES @ DUP 0 WIN-SEND 0= IF  record FAILED  THEN
        THEN
        record LIMITED
        record HANDLE @ WIN-RECEIVE 0= IF  record FAILED  THEN
        record RECEIVED @ C-FREE  0 record RECEIVED ! ;

    : NATIVE-FREED ( a -- )  NATIVE-FREE DROP ;

    : HEADER-BLOCK ( n record -- a u true | false )
        {: level record :}
        0 record SCRATCH @ 8 + NATIVE-L!
        record HANDLE @ level 0 record SCRATCH @ 8 + WIN-QUERY DROP
        ERRNO INSUFFICIENT-BUFFER <> IF  FALSE EXIT  THEN
        record SCRATCH @ 8 + NATIVE-L@ {: size :}
        size 2 + NATIVE-ALLOCATE THROW {: block :}
        block ['] NATIVE-FREED EXECUTE-LATER DROP
        record HANDLE @ level block record SCRATCH @ 8 + WIN-QUERY 0= IF  FALSE EXIT  THEN
        block record SCRATCH @ 8 + NATIVE-L@ TRUE ;

    : RAW-LINE ( record addr u -- record )  DUP 1+ 3 PICK ANSWER-LINE ;

    : KNOWN-VERSION? ( addr u -- flag )
        2DUP S" HTTP/1.0" STRING-PREFIX? >R  2DUP S" HTTP/1.1" STRING-PREFIX? >R
        2DUP S" HTTP/2" STRING-PREFIX? >R  S" HTTP/3" STRING-PREFIX?  R> OR R> OR R> OR ;

    : WITHOUT-LAST-FEED ( addr u -- addr u2 )  DUP IF  2DUP 1- CHARS + C@ 10 = IF  1-  THEN  THEN ;

    : QUERIED ( record -- )
        {: record :}
        4 record SCRATCH @ 8 + NATIVE-L!
        record HANDLE @ QUERY-STATUS QUERY-NUMBER OR record SCRATCH @ DUP 8 + WIN-QUERY 0= IF  record FAILED  THEN
        record SCRATCH @ NATIVE-L@ record FILLED !
        QUERY-RAW-HEADERS QUERY-WIRE OR record HEADER-BLOCK IF
            NATIVE>BYTES KEPT
        ELSE
            QUERY-RAW-HEADERS record HEADER-BLOCK 0= IF  record FAILED  THEN
            NATIVE>BYTES UTF16> KEPT
        THEN
        {: raw raws :}
        raw raws KNOWN-VERSION? 0= IF  -274 S" The answer isn't in a version of HTTP that net reads" record UNREACHED  THEN
        record FILLED @ 100 < IF  -274 record FILLED @ S" The answer has status %d, which is below 100" FORMAT KEPT record UNREACHED  THEN
        record  raw raws WITHOUT-LAST-FEED  10 ['] RAW-LINE SPLIT DROP
        record HEAD-OPEN @ IF  2 record HEAD-COUNTED  FALSE record HEAD-OPEN !  THEN
        record FILLED @ record STATUS ! ;

    : ANNOUNCED ( record -- n true | false )
        {: record :}
        S" HEAD" record VERB?  record STATUS @ 204 = OR  record STATUS @ 304 = OR IF  FALSE EXIT  THEN
        0 record SCRATCH @ NATIVE-X!  8 record SCRATCH @ 8 + NATIVE-L!
        record HANDLE @ QUERY-LENGTH QUERY-NUMBER64 OR record SCRATCH @ DUP 8 + WIN-QUERY 0= IF  FALSE EXIT  THEN
        record SCRATCH @ NATIVE-X@ TRUE ;

    : DECLARED ( record -- )
        {: record :}
        record LIMITS? 0= IF  EXIT  THEN
        record ANNOUNCED IF  DUP 0<  SWAP record BODY-MOST > OR IF  record OVER-LIMIT  THEN  THEN ;

    : EXPECTING ( record -- )
        {: record :}
        0 record CONSUMED !  -1 record EXPECTED !
        S" Transfer-Encoding" ANSWERED?  S" Content-Encoding" ANSWERED? record RAW @ 0= AND  OR IF  EXIT  THEN
        record ANNOUNCED IF  record EXPECTED !  THEN ;

    : CUT-SHORT? ( record -- flag )  DUP CONSUMED @ SWAP EXPECTED @ < ;

    : READ-ROOM ( record -- n )
        DUP LIMITS? 0= IF  DROP ROOM EXIT  THEN
        DUP BODY-MOST SWAP FILLED @ - 1+ ;

    : READ-ALL ( record -- )
        {: record :}
        BEGIN
            record LIMITED
            record DESTINATION @ IF
                record HANDLE @ record RECEIVED @ ROOM WIN-READ
            ELSE
                ROOM record GROWN
                record HANDLE @  record RECEIVED @ record FILLED @ +  record CAPACITY @ record FILLED @ - 1-  record READ-ROOM MIN  WIN-READ
            THEN
            0= IF  DROP record FAILED  THEN
            ?DUP
        WHILE
            DUP record CONSUMED +!
            record DESTINATION @ IF  record RECEIVED @ SWAP record SAVE-CHUNK  ELSE  record FILLED +!  THEN
            record DESTINATION @ 0=  record LIMITS? AND IF  record FILLED @ record BODY-MOST > IF  record OVER-LIMIT  THEN  THEN
        REPEAT
        record CUT-SHORT? IF  -274 S" The answer ends before its body does" record UNREACHED  THEN ;

    : HOP-CLOSED ( record -- )
        {: record :}
        record HANDLE @ ?DUP IF  WIN-CLOSE DROP  0 record HANDLE !  THEN
        record CONNECTION @ ?DUP IF  WIN-CLOSE DROP  0 record CONNECTION !  THEN ;

    : ANSWERED-HOPS ( record -- )
        {: record :}
        HTTP-TIMEOUT DUE record DEADLINE !
        BEGIN
            record SPLIT-URL record PREPARED
            record SENT-REQUEST
            record QUERIED
            record FOLLOWS?
        WHILE
            record HOP-CLOSED
            record FOLLOWED
        REPEAT ;

    : PERFORMED ( record -- n )
        {: record :}
        record ANSWERED-HOPS
        record FILLED @  0 record FILLED !  {: status :}
        record DECLARED
        record EXPECTING
        record DESTINATION @ IF  ROOM record GROWN  THEN
        record READ-ALL
        status ;

    : STREAM-STARTED ( record -- n )
        {: record :}
        record ANSWERED-HOPS
        record FILLED @  0 record FILLED !  {: status :}
        record EXPECTING
        0 record DEADLINE !
        record LIMITED
        ROOM record GROWN
        status ;

    : STREAM-READ ( addr u n record -- u2 ior )
        NIP {: addr length record :}
        length 0= IF  0 0 EXIT  THEN
        record HANDLE @ WIN-AVAILABLE  0= IF  DROP 0 -70 S" Unable to read the answer from the server." IOR$ EXIT  THEN
        ?DUP 0= IF  0  record CUT-SHORT? -70 AND  S" Requires the whole answer, but the connection ended early." IOR$  EXIT  THEN
        {: available :}
        record HANDLE @ record RECEIVED @ length available MIN ROOM MIN WIN-READ  0= IF  DROP 0 -70 S" Unable to read the answer from the server." IOR$ EXIT  THEN
        {: count :}
        record RECEIVED @ addr count NATIVE>
        count record CONSUMED +!
        count 0 ;

    : RELEASED ( record -- )
        {: record :}
        record HANDLE @ ?DUP IF  WIN-CLOSE DROP  THEN
        record CONNECTION @ ?DUP IF  WIN-CLOSE DROP  THEN
        record SESSION-OF @ ?DUP IF  -1 OVER USERS+!  RETIRED  THEN
        record SCRATCH @ ?DUP IF  NATIVE-FREE DROP  THEN
        record SPOKEN $FREE ;

    1 NATIVE-CELLS CONSTANT POINTER
    8 POINTER + CONSTANT SEC-BUFFER
    $811C CONSTANT CONTEXT-FLAGS
    $00090312 CONSTANT CONTINUE-NEEDED
    $80090318 CONSTANT INCOMPLETE-MESSAGE
    $00090320 CONSTANT INCOMPLETE-CREDENTIALS
    $00090317 CONSTANT CONTEXT-EXPIRED
    $00090321 CONSTANT RENEGOTIATE
    0 CONSTANT KIND-EMPTY
    1 CONSTANT KIND-DATA
    2 CONSTANT KIND-TOKEN
    5 CONSTANT KIND-EXTRA
    6 CONSTANT KIND-TRAILER
    7 CONSTANT KIND-HEADER
    16384 CONSTANT STAGE

    0 CONSTANT AT-CREDENTIALS
    16 CONSTANT AT-CONTEXT
    32 CONSTANT AT-SIZES
    56 CONSTANT AT-ATTRIBUTES
    64 CONSTANT AT-INPUT
    80 CONSTANT AT-OUTPUT
    96 CONSTANT AT-INPUTS
    160 CONSTANT AT-OUTPUTS
    192 CONSTANT AT-SCHANNEL
    264 CONSTANT AT-SHUTDOWN
    288 CONSTANT BLOCK-SIZE

    BEGIN-STRUCTURE SECURE-SOCKET
        FIELD: CARRIER
        FIELD: BLOCK
        FIELD: INCOMING
        FIELD: #INCOMING
        FIELD: INCOMING-ROOM
        FIELD: OUTGOING
        FIELD: PLAIN
        FIELD: PLAIN-START
        FIELD: PLAIN-END
        FIELD: STAGING
        FIELD: CONTEXTED
        FIELD: CREDENTIALED
        FIELD: ENDED
        FIELD: PEER
        FIELD: #PEER
        FIELD: PEER-PORT
        FIELD: WANTED
        FIELD: HANDSHAKE-DUE
    END-STRUCTURE

    : NATIVE-ZERO ( a u -- )  0 ?DO  0 OVER I + NATIVE-C!  LOOP  DROP ;

    : SLOT ( n a -- a2 )  SWAP SEC-BUFFER * + ;

    : SLOT! ( u1 u2 a1 a2 -- )
        {: size kind where slot :}
        size slot NATIVE-L!  kind slot 4 + NATIVE-L!  where slot 8 + NATIVE! ;

    : LISTED-SLOTS ( a1 u a2 -- )
        {: slots many descriptor :}
        0 descriptor NATIVE-L!  many descriptor 4 + NATIVE-L!  slots descriptor 8 + NATIVE! ;

    : AT ( u secure -- a )  BLOCK @ + ;

    : REFUSED ( u secure -- )
        {: code secure :}
        -274 secure PEER @ secure #PEER @ secure PEER-PORT @ code REASON TRIMMED
        S" Unable to connect to %s on port %d: %s." FORMAT THROW$ ;

    : CREDENTIALS-ACQUIRED ( secure -- )
        {: secure :}
        AT-SCHANNEL secure AT {: schannel :}
        5 schannel NATIVE-L!
        $00400030 schannel  POINTER 8 = IF  52  ELSE  32  THEN  +  NATIVE-L!
        S" Microsoft Unified Security Protocol Provider" 2 schannel AT-CREDENTIALS secure AT ACQUIRE
        ?DUP IF  secure REFUSED  THEN
        TRUE secure CREDENTIALED ! ;

    : TOKEN-SENT ( secure -- )
        {: secure :}
        AT-OUTPUTS secure AT {: slot :}
        slot 8 + NATIVE@ {: where :}
        where IF
            slot NATIVE-L@ {: size :}
            0 slot 8 + NATIVE!
            size IF  where size NATIVE>BYTES secure CARRIER @ WRITE-FILE  ELSE  0  THEN
            where FREE-TOKEN DROP
            THROW
        THEN ;

    : GROWN-IN ( secure -- )
        {: secure :}
        secure INCOMING @  secure INCOMING-ROOM @ 2*  C-REALLOC  DUP 0= IF  -59 S" Unable to allocate native memory." THROW$  THEN
        secure INCOMING !  secure INCOMING-ROOM @ 2* secure INCOMING-ROOM ! ;

    : GATHERED-IN ( n secure -- u ior )
        {: wait secure :}
        secure #INCOMING @ secure INCOMING-ROOM @ = IF  secure GROWN-IN  THEN
        secure STAGING @  secure INCOMING-ROOM @ secure #INCOMING @ -  STAGE MIN  wait secure CARRIER @ READ-WITHIN
        {: count ior :}
        secure STAGING @  secure INCOMING @ secure #INCOMING @ +  count >NATIVE
        count secure #INCOMING +!
        count ior ;

    : MOVED-EXTRA ( a secure -- )
        {: slot secure :}
        slot IF  slot 4 + NATIVE-L@ KIND-EXTRA =  ELSE  FALSE  THEN  IF
            slot NATIVE-L@ {: extra :}
            secure INCOMING @  DUP secure #INCOMING @ + extra -  extra  C-MOVE DROP
            extra secure #INCOMING !  EXIT
        THEN
        0 secure #INCOMING ! ;

    : ASKED-CONTEXT ( a1 a2 a3 secure -- u )
        {: context input new secure :}
        AT-CREDENTIALS secure AT  context  secure PEER @ secure #PEER @  secure WANTED @ 0 0  input  0  new
        AT-OUTPUT secure AT  AT-ATTRIBUTES secure AT  INITIALIZE ;

    : CONTEXT-ASKED ( secure -- u )
        {: secure :}
        secure #INCOMING @ KIND-TOKEN secure INCOMING @  0 AT-INPUTS secure AT SLOT  SLOT!
        0 KIND-EMPTY 0  1 AT-INPUTS secure AT SLOT  SLOT!
        AT-INPUTS secure AT 2 AT-INPUT secure AT LISTED-SLOTS
        0 KIND-TOKEN 0  AT-OUTPUTS secure AT  SLOT!
        AT-OUTPUTS secure AT 1 AT-OUTPUT secure AT LISTED-SLOTS
        secure CONTEXTED @ IF
            AT-CONTEXT secure AT  AT-INPUT secure AT  AT-CONTEXT secure AT
        ELSE
            0 0 AT-CONTEXT secure AT
        THEN
        secure ASKED-CONTEXT ;

    : NEGOTIATED ( flag secure -- )
        {: reading secure :}
        secure CONTEXTED @ 0= IF
            0 KIND-TOKEN 0  AT-OUTPUTS secure AT  SLOT!
            AT-OUTPUTS secure AT 1 AT-OUTPUT secure AT LISTED-SLOTS
            0 0 AT-CONTEXT secure AT secure ASKED-CONTEXT {: first :}
            first $80000000 AND IF  first secure REFUSED  THEN
            TRUE secure CONTEXTED !
            secure TOKEN-SENT
            first CONTINUE-NEEDED <> IF  EXIT  THEN
        THEN
        BEGIN
            reading IF
                secure HANDSHAKE-DUE @ REMAINING secure GATHERED-IN
                DUP -292 = IF  secure PEER @ secure #PEER @ secure PEER-PORT @ CONNECT-TIMED-OUT  THEN
                SWAP 0= OR IF
                    -274 secure PEER @ secure #PEER @ secure PEER-PORT @ S" Unable to connect to %s on port %d: The server closed the connection." FORMAT THROW$
                THEN
            THEN
            TRUE TO reading
            secure CONTEXT-ASKED {: status :}
            status INCOMPLETE-MESSAGE <> IF  secure TOKEN-SENT  THEN
            status INCOMPLETE-CREDENTIALS = IF
                secure WANTED @ $80 AND IF  status secure REFUSED  THEN
                $80 secure WANTED @ OR secure WANTED !
                FALSE TO reading
            ELSE
                status INCOMPLETE-MESSAGE <> IF
                    status $80000000 AND IF  status secure REFUSED  THEN
                    1 AT-INPUTS secure AT SLOT secure MOVED-EXTRA
                    secure #INCOMING @ IF  FALSE TO reading  THEN
                THEN
            THEN
            status 0=
        UNTIL ;

    : SIZED ( secure -- )
        {: secure :}
        AT-CONTEXT secure AT 4 AT-SIZES secure AT ATTRIBUTES ?DUP IF  secure REFUSED  THEN
        AT-SIZES secure AT NATIVE-L@  AT-SIZES secure AT 4 + NATIVE-L@ +  AT-SIZES secure AT 8 + NATIVE-L@ +
        NATIVE-ALLOCATE THROW secure OUTGOING !
        AT-SIZES secure AT 8 + NATIVE-L@ CHARS ALLOCATE THROW secure PLAIN ! ;

    : SECURE-RELEASED ( secure -- )
        {: secure :}
        secure CONTEXTED @ IF  AT-CONTEXT secure AT DELETE-CONTEXT DROP  THEN
        secure CREDENTIALED @ IF  AT-CREDENTIALS secure AT FREE-CREDENTIALS DROP  THEN
        secure CARRIER @ ?DUP IF  CLOSE-FILE DROP  THEN
        secure BLOCK @ ?DUP IF  NATIVE-FREE DROP  THEN
        secure INCOMING @ C-FREE
        secure OUTGOING @ ?DUP IF  NATIVE-FREE DROP  THEN
        secure PLAIN @ ?DUP IF  FREE DROP  THEN
        secure STAGING @ ?DUP IF  FREE DROP  THEN
        secure PEER @ ?DUP IF  FREE DROP  THEN
        secure FREE DROP ;

    : SECURED ( addr u n -- secure )
        >R KEPT R> {: host hosts port :}
        SECURE-SOCKET ALLOCATE THROW  DUP SECURE-SOCKET ERASE  {: secure :}
        secure ['] SECURE-RELEASED EXECUTE-LATER {: release :}
        host hosts SAVE-MEM  secure #PEER !  secure PEER !
        port secure PEER-PORT !
        CONNECT-LIMIT DUE secure HANDSHAKE-DUE !
        host hosts port OPEN-SOCKET secure CARRIER !
        BLOCK-SIZE NATIVE-ALLOCATE THROW  DUP secure BLOCK !  BLOCK-SIZE NATIVE-ZERO
        0 ROOM C-REALLOC  DUP 0= IF  -59 S" Unable to allocate native memory." THROW$  THEN  secure INCOMING !  ROOM secure INCOMING-ROOM !
        STAGE CHARS ALLOCATE THROW secure STAGING !
        CONTEXT-FLAGS secure WANTED !
        secure CREDENTIALS-ACQUIRED
        TRUE secure NEGOTIATED
        0 secure HANDSHAKE-DUE !
        secure SIZED
        release DISMISS
        secure ;

    : PLAIN-FROM ( a secure -- )
        {: slot secure :}
        slot 4 + NATIVE-L@ KIND-DATA = IF
            slot 8 + NATIVE@  secure PLAIN @  slot NATIVE-L@  NATIVE>
            0 secure PLAIN-START !  slot NATIVE-L@ secure PLAIN-END !
        THEN ;

    : EXTRA-SLOT ( secure -- a )
        {: secure :}
        0  4 0 DO  I AT-INPUTS secure AT SLOT  DUP 4 + NATIVE-L@ KIND-EXTRA = IF  NIP LEAVE  THEN  DROP  LOOP ;

    : TAKEN-PLAIN ( secure -- )
        {: secure :}
        4 1 DO  I AT-INPUTS secure AT SLOT secure PLAIN-FROM  LOOP
        secure EXTRA-SLOT secure MOVED-EXTRA ;

    : DECRYPTED ( secure -- u )
        {: secure :}
        secure #INCOMING @ KIND-DATA secure INCOMING @  0 AT-INPUTS secure AT SLOT  SLOT!
        4 1 DO  0 KIND-EMPTY 0  I AT-INPUTS secure AT SLOT  SLOT!  LOOP
        AT-INPUTS secure AT 4 AT-INPUT secure AT LISTED-SLOTS
        AT-CONTEXT secure AT  AT-INPUT secure AT  0 DECRYPT ;

    : SECURE-READ ( addr u n secure -- u2 ior )
        {: addr length wait secure :}
        length 0= IF  0 0 EXIT  THEN
        wait DUE {: due :}
        BEGIN  secure PLAIN-START @ secure PLAIN-END @ =  WHILE
            secure ENDED @ IF  0 0 EXIT  THEN
            secure #INCOMING @ IF  secure DECRYPTED  ELSE  INCOMPLETE-MESSAGE  THEN {: status :}
            status INCOMPLETE-MESSAGE = IF
                due REMAINING secure GATHERED-IN  ?DUP IF  NIP 0 SWAP EXIT  THEN
                0= IF  0 -70 S" Requires the server to close TLS first, but the connection ended." IOR$ EXIT  THEN
            ELSE
                status 0<>  status CONTEXT-EXPIRED <> AND  status RENEGOTIATE <> AND IF  0 -70 S" Unable to decrypt what the server sent." IOR$ EXIT  THEN
                secure TAKEN-PLAIN
                status CONTEXT-EXPIRED = IF  TRUE secure ENDED !  THEN
                status RENEGOTIATE = IF  FALSE secure NEGOTIATED  THEN
            THEN
        REPEAT
        secure PLAIN-END @ secure PLAIN-START @ -  length MIN {: count :}
        secure PLAIN @ secure PLAIN-START @ CHARS +  addr  count MOVE
        count secure PLAIN-START +!
        count 0 ;

    : SEALED ( addr u secure -- ior )
        {: from count secure :}
        secure OUTGOING @ {: out :}
        AT-SIZES secure AT NATIVE-L@ {: header :}
        AT-SIZES secure AT 4 + NATIVE-L@ {: trailer :}
        from out header + count >NATIVE
        header KIND-HEADER out  0 AT-INPUTS secure AT SLOT  SLOT!
        count KIND-DATA out header +  1 AT-INPUTS secure AT SLOT  SLOT!
        trailer KIND-TRAILER out header + count +  2 AT-INPUTS secure AT SLOT  SLOT!
        0 KIND-EMPTY 0  3 AT-INPUTS secure AT SLOT  SLOT!
        AT-INPUTS secure AT 4 AT-INPUT secure AT LISTED-SLOTS
        AT-CONTEXT secure AT 0 AT-INPUT secure AT 0 ENCRYPT IF  -75 S" Unable to encrypt what's written to the connection." IOR$ EXIT  THEN
        out
        0 AT-INPUTS secure AT SLOT NATIVE-L@  1 AT-INPUTS secure AT SLOT NATIVE-L@ +  2 AT-INPUTS secure AT SLOT NATIVE-L@ +
        NATIVE>BYTES secure CARRIER @ WRITE-FILE ;

    : SECURE-WRITE ( addr u secure -- ior )
        {: secure :}
        BEGIN  DUP  WHILE
            DUP  AT-SIZES secure AT 8 + NATIVE-L@ MIN {: piece :}
            OVER piece secure SEALED  ?DUP IF  NIP NIP EXIT  THEN
            piece /STRING
        REPEAT
        2DROP 0 ;

    : SHUT-DOWN ( secure -- )
        {: secure :}
        1 AT-SHUTDOWN secure AT NATIVE-L!
        4 KIND-TOKEN AT-SHUTDOWN secure AT  AT-OUTPUTS secure AT  SLOT!
        AT-OUTPUTS secure AT 1 AT-OUTPUT secure AT LISTED-SLOTS
        AT-CONTEXT secure AT  AT-OUTPUT secure AT  CONTROL-TOKEN IF  EXIT  THEN
        0 KIND-TOKEN 0  AT-OUTPUTS secure AT  SLOT!
        AT-OUTPUTS secure AT 1 AT-OUTPUT secure AT LISTED-SLOTS
        AT-CONTEXT secure AT 0 AT-CONTEXT secure AT secure ASKED-CONTEXT DROP
        secure TOKEN-SENT ;

    : SECURE-CLOSED ( secure -- ior )
        DUP CONTEXTED @ IF  DUP ['] SHUT-DOWN CATCH IF  DROP  THEN  THEN
        SECURE-RELEASED 0 ;

[ELSE]

    MACOS [IF]
        S" /usr/lib/libcurl.4.dylib"
    [ELSE]
        S" libcurl.so.4"  2DUP OPEN-LIB 0= [IF]  2DROP S" libcurl-gnutls.so.4"  [THEN]
    [THEN]
    2CONSTANT CURL-FILE

    CURL-FILE OPEN-LIB 0= [IF]
        MACOS [IF]
            -295 LIB-ERROR S" Requires libcurl, which didn't load: %s" FORMAT THROW$
        [ELSE]
            S" libcurl.so.4" OPEN-LIB DROP
            -295 LIB-ERROR S" Requires libcurl, which didn't load: %s Install it with apt-get install libcurl4 on Debian and Ubuntu, dnf install libcurl on Fedora and Red Hat, zypper install libcurl4 on openSUSE, pacman -S curl on Arch, or apk add libcurl-openssl4 on Wolfi, or on an image with no package manager, copy it in with the libraries it needs." FORMAT THROW$
        [THEN]
    [THEN]

    C-LIBRARY net-curl
    CURL-FILE ADD-LIB
    C-FUNCTION CURL-INIT curl_global_init long -- int
    C-FUNCTION EASY-INIT curl_easy_init -- a
    C-FUNCTION EASY-CLEANUP curl_easy_cleanup a -- void
    C-FUNCTION SET-NUMBER curl_easy_setopt a int va long -- int
    C-FUNCTION SET-TEXT curl_easy_setopt a int va s -- int
    C-FUNCTION SET-BYTES curl_easy_setopt a int va b -- int
    C-FUNCTION SET-POINTER curl_easy_setopt a int va a -- int
    C-FUNCTION SET-SIZE curl_easy_setopt a int va int64 -- int
    C-FUNCTION GET-NUMBER curl_easy_getinfo a int va *long -- int
    C-FUNCTION GET-SOCKET curl_easy_getinfo a int va *int -- int
    C-FUNCTION EASY-ERROR curl_easy_strerror int -- s
    C-FUNCTION EASY-SEND curl_easy_send a b u *u -- int
    C-FUNCTION EASY-RECV curl_easy_recv a a u *u -- int
    C-FUNCTION EASY-PAUSE curl_easy_pause a int -- int
    C-FUNCTION LIST-ADD curl_slist_append a s -- a
    C-FUNCTION LIST-FREE curl_slist_free_all a -- void
    C-FUNCTION MULTI-INIT curl_multi_init -- a
    C-FUNCTION MULTI-ADD curl_multi_add_handle a a -- int
    C-FUNCTION MULTI-REMOVE curl_multi_remove_handle a a -- int
    C-FUNCTION MULTI-PERFORM curl_multi_perform a *int -- int
    C-FUNCTION MULTI-POLL curl_multi_poll a 0 uint int *int -- int
    BLOCKING
    C-FUNCTION MULTI-READ curl_multi_info_read a *int -- a
    C-FUNCTION MULTI-CLEANUP curl_multi_cleanup a -- int
    C-FUNCTION SHARE-INIT curl_share_init -- a
    C-FUNCTION SHARE-SET curl_share_setopt a int va long -- int
    C-FUNCTION URL-INIT curl_url -- a
    C-FUNCTION URL-SET curl_url_set a int s uint -- int
    C-FUNCTION URL-CLEANUP curl_url_cleanup a -- void
    END-C-LIBRARY

    C-LIBRARY net-poll
    C-FUNCTION POLL-FD poll a u int -- int
    BLOCKING
    END-C-LIBRARY

    C-CALLBACK RECEIVER a u u a -- u
    $10000000 ON-THROW

    10001 CONSTANT OPT-WRITEDATA
    10002 CONSTANT OPT-URL
    10004 CONSTANT OPT-PROXY
    10009 CONSTANT OPT-READDATA
    10010 CONSTANT OPT-ERRORBUFFER
    10018 CONSTANT OPT-USERAGENT
    10023 CONSTANT OPT-HTTPHEADER
    10029 CONSTANT OPT-HEADERDATA
    10031 CONSTANT OPT-COOKIEFILE
    10036 CONSTANT OPT-CUSTOMREQUEST
    10065 CONSTANT OPT-CAINFO
    10100 CONSTANT OPT-SHARE
    10102 CONSTANT OPT-ACCEPT-ENCODING
    10135 CONSTANT OPT-COOKIELIST
    10165 CONSTANT OPT-COPYPOSTFIELDS
    20011 CONSTANT OPT-WRITEFUNCTION
    20012 CONSTANT OPT-READFUNCTION
    20079 CONSTANT OPT-HEADERFUNCTION
    30115 CONSTANT OPT-INFILESIZE
    30120 CONSTANT OPT-POSTFIELDSIZE
    30117 CONSTANT OPT-MAXFILESIZE
    44 CONSTANT OPT-NOBODY
    46 CONSTANT OPT-UPLOAD
    80 CONSTANT OPT-HTTPGET
    99 CONSTANT OPT-NOSIGNAL
    141 CONSTANT OPT-CONNECT-ONLY
    155 CONSTANT OPT-TIMEOUT
    156 CONSTANT OPT-CONNECTTIMEOUT
    181 CONSTANT OPT-PROTOCOLS
    226 CONSTANT OPT-SSL-ENABLE-ALPN
    $200002 CONSTANT INFO-STATUS
    $500000 44 + CONSTANT INFO-ACTIVESOCKET
    28 CONSTANT CURL-TIMED-OUT
    63 CONSTANT CURL-TOO-LARGE
    81 CONSTANT CURL-AGAIN
    $10000001 CONSTANT WRITE-PAUSE

    VARIABLE STARTED
    VARIABLE SHARING

    : STARTED-CURL ( -- )  STARTED @ 0= IF  3 CURL-INIT DROP  TRUE STARTED !  THEN ;

    : TRUSTED ( a -- )
        CERTIFIED DUP IF  >R >R OPT-CAINFO R> R> SET-TEXT DROP EXIT  THEN
        2DROP DROP ;

    : SHARED ( -- a )
        SHARING @ ?DUP IF  EXIT  THEN
        SHARE-INIT DUP 0= IF  -59 S" Unable to start curl." THROW$  THEN
        DUP 1 2 SHARE-SET DROP
        DUP SHARING ! ;

    : COOKIED ( a -- )
        DUP OPT-SHARE SHARED SET-POINTER DROP
        OPT-COOKIEFILE S" " SET-TEXT DROP ;

    : COOKIES-CLEARED ( -- )
        SHARING @ 0= IF  EXIT  THEN
        STARTED-CURL
        EASY-INIT ?DUP IF
            DUP COOKIED
            DUP OPT-COOKIELIST S" ALL" SET-TEXT DROP
            EASY-CLEANUP
        THEN ;

    : BODY-PART ( a u record -- u2 )
        {: from count record :}
        record STREAMING @ IF
            record PENDING ROOM > IF  TRUE record PAUSED !  WRITE-PAUSE EXIT  THEN
            record COMPACTED
            TRUE record HEADED !
        THEN
        from count record CHUNK
        count ;

    : HEAD-PART ( a u record -- u2 )
        {: from count record :}
        count 1 =  from NATIVE-C@ 13 = AND IF  count EXIT  THEN
        from count NATIVE>BYTES count record ANSWER-LINE
        record HEAD-OPEN @ 0=  count 3 < AND  from NATIVE-C@ BL < AND  record STATUS @ 200 < 0= AND IF
            record FOLLOWS? IF  TRUE record REDIRECTING !  0 EXIT  THEN
            record STREAMING @ IF  TRUE record HEADED !  THEN
        THEN
        count ;

    : READ-PART ( a u record -- u2 )
        {: into most record :}
        record STAGED @ 0= IF  ROOM CHARS ALLOCATE THROW record STAGED !  THEN
        record STAGED @  most ROOM MIN  record SOURCE @ READ-FILE IF  record UNREAD  THEN
        {: count :}
        record STAGED @ into count >NATIVE
        count ;

    : RECEIVED-PART ( a u1 u2 a2 -- u3 )
        DUP @ {: from size count place role :}
        place role CELLS - [ 0 AS-BODY ] LITERAL - {: record :}
        from size count * record
        role 0= IF  BODY-PART EXIT  THEN
        role 1 = IF  HEAD-PART EXIT  THEN
        READ-PART ;

    : LISTED-LINE ( record addr u -- record )
        DUP 0= IF  2DROP EXIT  THEN
        2 PICK LISTED @ -ROT LIST-ADD  OVER LISTED ! ;

    : HEADERS ( record -- )
        {: record :}
        record  record EXTRA @ record #EXTRA @  10 ['] LISTED-LINE SPLIT
        S" Expect:" LISTED-LINE
        S" Accept" record ASKED-FOR? 0= IF  S" Accept:" LISTED-LINE  THEN
        S" Content-Type" record ASKED-FOR? 0= IF  S" Content-Type:" LISTED-LINE  THEN
        DROP
        record HANDLE @ OPT-HTTPHEADER record LISTED @ SET-POINTER DROP ;

    : BODY ( record -- )
        {: record :}
        record PAYLOAD @ record #PAYLOAD @ ENCODED {: body bodies :}
        record HANDLE @ OPT-POSTFIELDSIZE bodies SET-SIZE DROP
        bodies IF
            record HANDLE @ OPT-COPYPOSTFIELDS body bodies SET-BYTES DROP
        ELSE
            record HANDLE @ OPT-COPYPOSTFIELDS S" " SET-TEXT DROP
        THEN ;

    : STREAMED-BODY ( a record -- )
        {: receiver record :}
        record HANDLE @ {: easy :}
        easy OPT-UPLOAD 1 SET-NUMBER DROP
        easy OPT-INFILESIZE record #SOURCE @ SET-SIZE DROP
        easy OPT-READFUNCTION receiver SET-POINTER DROP
        easy OPT-READDATA record AS-READ SET-POINTER DROP
        S" PUT" record VERB? 0= IF
            easy OPT-CUSTOMREQUEST record VERB @ record #VERB @ SET-TEXT DROP
        THEN ;

    : READABLE-URL ( record -- )
        {: record :}
        URL-INIT DUP 0= IF  -59 S" Unable to start curl." THROW$  THEN  {: parser :}
        parser 0 record HOP-URL @ record #HOP-URL @ 0 URL-SET
        parser URL-CLEANUP
        IF  -275 record TARGET @ record #TARGET @ S" Requires a URL that libcurl can read, not %s." FORMAT THROW$  THEN ;

    : PREPARED ( record -- )
        {: record :}
        HTTP-TIMEOUT DUE record DEADLINE !
        record SPLIT-URL 2DROP
        STARTED-CURL
        record READABLE-URL
        EASY-INIT DUP 0= IF  -59 S" Unable to start curl." THROW$  THEN
        DUP record HANDLE !  {: easy :}
        256 NATIVE-ALLOCATE THROW  DUP record SCRATCH !  0 OVER NATIVE-C!
        easy OPT-ERRORBUFFER ROT SET-POINTER DROP
        easy OPT-NOSIGNAL 1 SET-NUMBER DROP
        easy OPT-PROTOCOLS 3 SET-NUMBER DROP
        easy OPT-USERAGENT S" ians-forth" SET-TEXT DROP
        easy TRUSTED
        record RAW @ 0= IF  easy OPT-ACCEPT-ENCODING S" " SET-TEXT DROP  THEN
        HTTP-COOKIES IF  easy COOKIED  THEN
        ['] RECEIVED-PART RECEIVER DUP record RECEIVING !  {: receiver :}
        easy OPT-WRITEFUNCTION receiver SET-POINTER DROP
        easy OPT-WRITEDATA record AS-BODY SET-POINTER DROP
        easy OPT-HEADERFUNCTION receiver SET-POINTER DROP
        easy OPT-HEADERDATA record AS-HEAD SET-POINTER DROP ;

    : AIMED ( record -- )
        {: record :}
        record HANDLE @ {: easy :}
        record DEADLINE @ OVERDUE? IF  record TIMED-OUT  THEN
        0 record SCRATCH @ NATIVE-C!
        easy OPT-URL record HOP-URL @ record #HOP-URL @ SET-TEXT DROP
        easy OPT-HTTPGET 1 SET-NUMBER DROP
        easy OPT-CUSTOMREQUEST 0 SET-POINTER DROP
        record DEADLINE @ IF
            easy  record STREAMING @ IF  OPT-CONNECTTIMEOUT  ELSE  OPT-TIMEOUT  THEN  record DEADLINE @ REMAINING SET-NUMBER DROP
        THEN
        record LIMITS?  S" HEAD" record VERB? 0= AND IF  easy OPT-MAXFILESIZE record BODY-MOST SET-SIZE DROP  THEN
        record SOURCE @ IF
            record RECEIVING @ record STREAMED-BODY
        ELSE
            S" HEAD" record VERB? IF
                easy OPT-NOBODY 1 SET-NUMBER DROP
            ELSE
                S" GET" record VERB? record #PAYLOAD @ 0= AND  S" POST" record VERB? OR 0= IF
                    easy OPT-CUSTOMREQUEST record VERB @ record #VERB @ SET-TEXT DROP
                THEN
            THEN
            record SENDS? IF  record BODY  THEN
        THEN
        record LISTED @ ?DUP IF  LIST-FREE  0 record LISTED !  THEN
        record HEADERS ;

    : CONNECTED ( record -- multi )
        DUP CONNECTION @ ?DUP IF  NIP EXIT  THEN
        MULTI-INIT DUP 0= IF  -59 S" Unable to start curl." THROW$  THEN
        TUCK SWAP CONNECTION ! ;

    : TRANSFERRED ( record -- n )
        {: record :}
        record CONNECTED {: multi :}
        multi record HANDLE @ MULTI-ADD DROP
        BEGIN
            multi MULTI-PERFORM DROP
        WHILE
            multi 0 50 MULTI-POLL 2DROP
        REPEAT
        multi MULTI-READ NIP  DUP IF  16 + NATIVE-L@  THEN
        multi record HANDLE @ MULTI-REMOVE DROP ;

    : FAILED ( n record -- )
        {: code record :}
        code CURL-TIMED-OUT = IF  record TIMED-OUT  THEN
        code CURL-TOO-LARGE = IF  record OVER-LIMIT  THEN
        -274  record SCRATCH @ DUP NATIVE-C@ IF  NATIVE>STRING  ELSE  DROP code EASY-ERROR  THEN
        record UNREACHED ;

    : PERFORMED ( record -- n )
        {: record :}
        record PREPARED
        BEGIN
            record AIMED
            record TRANSFERRED
            record REDIRECTING @
        WHILE
            DROP record FOLLOWED
        REPEAT
        ?DUP IF  record FAILED  THEN
        record HEAD-OPEN @ IF  record HEADLESS  THEN
        record HANDLE @ INFO-STATUS GET-NUMBER DROP ;

    : STEPPED ( n record -- )
        {: wait record :}
        record CONNECTION @ MULTI-PERFORM 2DROP
        record CONNECTION @ MULTI-READ NIP ?DUP IF
            16 + NATIVE-L@ record RESULT !  TRUE record DONE !  TRUE record HEADED !  EXIT
        THEN
        record HEADED @ 0=  record PENDING 0= OR IF  record CONNECTION @ 0 wait MULTI-POLL 2DROP  THEN ;

    : SLICE ( deadline -- n )  REMAINING ?DUP IF  50 MIN  ELSE  50  THEN ;

    : STREAM-STARTED ( record -- n )
        {: record :}
        record PREPARED
        BEGIN
            record AIMED
            record CONNECTED record HANDLE @ MULTI-ADD DROP
            BEGIN  record HEADED @ 0=  WHILE
                record DEADLINE @ OVERDUE? IF  record TIMED-OUT  THEN
                50 record STEPPED
            REPEAT
            record REDIRECTING @
        WHILE
            record CONNECTION @ record HANDLE @ MULTI-REMOVE DROP
            record FOLLOWED
        REPEAT
        record DONE @ IF  record RESULT @ ?DUP IF  record FAILED  THEN  THEN
        record HEAD-OPEN @ IF  record HEADLESS  THEN
        record HANDLE @ INFO-STATUS GET-NUMBER DROP ;

    : STREAM-READ ( addr u n record -- u2 ior )
        {: addr length wait record :}
        length 0= IF  0 0 EXIT  THEN
        wait DUE {: due :}
        record PENDING 0=  record PAUSED @ AND IF  FALSE record PAUSED !  record HANDLE @ 0 EASY-PAUSE DROP  THEN
        BEGIN  record PENDING 0=  record DONE @ 0= AND  WHILE
            due OVERDUE? IF  0 -292 EXIT  THEN
            due SLICE record STEPPED
        REPEAT
        record PENDING 0= IF  0  record RESULT @ IF  -70 S" Unable to read the answer from the server." IOR$  ELSE  0  THEN  EXIT  THEN
        record PENDING length MIN {: count :}
        record RECEIVED @ record CONSUMED @ +  addr  count NATIVE>
        count record CONSUMED +!
        count 0 ;

    : RELEASED ( record -- )
        {: record :}
        record CONNECTION @ ?DUP IF  DUP record HANDLE @ MULTI-REMOVE DROP  MULTI-CLEANUP DROP  THEN
        record HANDLE @ ?DUP IF  EASY-CLEANUP  THEN
        record RECEIVING @ ?DUP IF  FREE-CALLBACK  THEN
        record LISTED @ ?DUP IF  LIST-FREE  THEN
        record SCRATCH @ ?DUP IF  NATIVE-FREE DROP  THEN ;

    BEGIN-STRUCTURE SECURE-SOCKET
        FIELD: CURL-OF
        FIELD: MULTI-OF
        FIELD: FD-OF
        FIELD: BUFFER-OF
        FIELD: POLLING
        FIELD: ERRORS-OF
    END-STRUCTURE

    : HOST-CHAR? ( char -- flag )
        DUP 33 127 WITHIN  OVER 127 > OR  SWAP S" /?#@[]\" ROT SCAN NIP 0= AND ;

    : HOST? ( addr u -- flag )
        DUP 0= IF  2DROP FALSE EXIT  THEN
        TRUE -ROT  BOUNDS ?DO  I C@ HOST-CHAR? AND  LOOP ;

    : SECURE-URL ( addr u n -- addr2 u2 )
        {: host hosts port :}
        host hosts [CHAR] : SCAN NIP IF
            host hosts S" %" S" %25" REPLACE-ALL port S" https://[%s]:%d/" FORMAT EXIT
        THEN
        host hosts port S" https://%s:%d/" FORMAT ;

    : WAITED ( n1 n2 secure -- )
        {: events wait secure :}
        secure FD-OF @ secure POLLING @ NATIVE-L!
        events secure POLLING @ 4 + NATIVE-W!
        0 secure POLLING @ 6 + NATIVE-W!
        secure POLLING @ 1 wait POLL-FD DROP ;

    : SECURE-READ ( addr u n secure -- u2 ior )
        {: addr length wait secure :}
        length 0= IF  0 0 EXIT  THEN
        wait DUE {: due :}
        BEGIN
            secure CURL-OF @ secure BUFFER-OF @ length ROOM MIN EASY-RECV
            DUP CURL-AGAIN =
        WHILE
            2DROP
            due OVERDUE? IF  0 -292 EXIT  THEN
            1 due SLICE secure WAITED
        REPEAT
        IF  DROP 0 -70 S" Unable to read the TLS connection." IOR$ EXIT  THEN
        {: count :}
        secure BUFFER-OF @ addr count NATIVE>
        count 0 ;

    : SECURE-WRITE ( addr u secure -- ior )
        {: secure :}
        BEGIN  DUP  WHILE
            secure CURL-OF @  2 PICK 2 PICK  DUP EASY-SEND
            DUP CURL-AGAIN = IF
                2DROP 4 50 secure WAITED
            ELSE
                IF  DROP 2DROP -75 S" Unable to write to the TLS connection." IOR$ EXIT  THEN
                /STRING
            THEN
        REPEAT
        2DROP 0 ;

    : SECURE-RELEASED ( secure -- )
        {: secure :}
        secure CURL-OF @ IF
            secure MULTI-OF @ IF  secure MULTI-OF @ secure CURL-OF @ MULTI-REMOVE DROP  THEN
            secure CURL-OF @ EASY-CLEANUP
        THEN
        secure MULTI-OF @ ?DUP IF  MULTI-CLEANUP DROP  THEN
        secure BUFFER-OF @ ?DUP IF  NATIVE-FREE DROP  THEN
        secure POLLING @ ?DUP IF  NATIVE-FREE DROP  THEN
        secure ERRORS-OF @ ?DUP IF  NATIVE-FREE DROP  THEN
        secure FREE DROP ;

    : SECURE-CLOSED ( secure -- ior )  SECURE-RELEASED 0 ;

    : SECURE-FAILED ( addr u n1 n2 secure -- )
        {: host hosts port code secure :}
        code CURL-TIMED-OUT =  CONNECT-LIMIT AND IF  host hosts port CONNECT-TIMED-OUT  THEN
        -274 host hosts port
        secure ERRORS-OF @ DUP NATIVE-C@ IF  NATIVE>STRING  ELSE  DROP code EASY-ERROR  THEN  TRIMMED
        S" Unable to connect to %s on port %d: %s." FORMAT THROW$ ;

    : SECURED ( addr u n -- secure )
        >R KEPT R> {: host hosts port :}
        port 1 65536 WITHIN 0= IF  -24 port S" Requires a port from 1 to 65535, not %d." FORMAT THROW$  THEN
        host hosts HOST? 0= IF  -274 host hosts port S" Unable to connect to %s on port %d: It isn't the name of a computer." FORMAT THROW$  THEN
        STARTED-CURL
        SECURE-SOCKET ALLOCATE THROW  DUP SECURE-SOCKET ERASE  {: secure :}
        secure ['] SECURE-RELEASED EXECUTE-LATER {: release :}
        256 NATIVE-ALLOCATE THROW  DUP secure ERRORS-OF !  0 SWAP NATIVE-C!
        ROOM NATIVE-ALLOCATE THROW secure BUFFER-OF !
        8 NATIVE-ALLOCATE THROW secure POLLING !
        EASY-INIT DUP 0= IF  -59 S" Unable to start curl." THROW$  THEN  DUP secure CURL-OF !  {: easy :}
        easy OPT-ERRORBUFFER secure ERRORS-OF @ SET-POINTER DROP
        easy OPT-URL host hosts port SECURE-URL SET-TEXT DROP
        easy OPT-NOSIGNAL 1 SET-NUMBER DROP
        easy OPT-CONNECT-ONLY 1 SET-NUMBER DROP
        easy OPT-CONNECTTIMEOUT CONNECT-LIMIT SET-NUMBER DROP
        easy OPT-SSL-ENABLE-ALPN 0 SET-NUMBER DROP
        easy OPT-PROXY S" " SET-TEXT DROP
        easy TRUSTED
        MULTI-INIT DUP 0= IF  -59 S" Unable to start curl." THROW$  THEN  DUP secure MULTI-OF !  {: multi :}
        multi easy MULTI-ADD DROP
        BEGIN
            multi MULTI-PERFORM DROP
        WHILE
            multi 0 50 MULTI-POLL 2DROP
        REPEAT
        multi MULTI-READ NIP  DUP IF  16 + NATIVE-L@  THEN
        ?DUP IF  >R host hosts port R> secure SECURE-FAILED  THEN
        easy INFO-ACTIVESOCKET GET-SOCKET DROP secure FD-OF !
        release DISMISS
        secure ;

[THEN]

BEGIN-IMPLEMENTATION SECURE-FID
    READER IMPLEMENTATION
    TIMED-READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u secure -- u2 ior )  0 SWAP SECURE-READ ;
    : READ-WITHIN ( addr u n secure -- u2 ior )  SECURE-READ ;
    : WRITE-FILE ( addr u secure -- ior )  SECURE-WRITE ;
    : FLUSH-FILE ( secure -- ior )  DROP 0 ;
    : CLOSE-FILE ( secure -- ior )  SECURE-CLOSED ;
END-IMPLEMENTATION

: RELEASE ( record -- )
    DUP RELEASED
    DUP RECEIVED @ C-FREE
    DUP SAVING @ ?DUP IF  CLOSE-FILE DROP  THEN
    DUP SOURCE @ ?DUP IF  CLOSE-FILE DROP  THEN
    DUP PIECES @ IF
        DUP #PIECES @ 0 ?DO  DUP PIECES @ I CELLS + @ CLOSE-FILE DROP  LOOP
        DUP PIECES @ FREE DROP
    THEN
    DUP STAGED @ ?DUP IF  FREE DROP  THEN
    DUP GATHERED $FREE
    FREE DROP ;

: RECORD ( -- record )
    TRANSFER ALLOCATE THROW  DUP TRANSFER ERASE
    1 OVER AS-HEAD !  2 OVER AS-READ !
    DUP ['] RELEASE EXECUTE-LATER OVER RELEASING ! ;

: ASKING ( addr1 u1 addr2 u2 addr3 u3 record -- )
    {: body bodies url urls method methods record :}
    TAKEN record #EXTRA ! record EXTRA !
    FIELDS-TAKEN {: entries many :}
    ANSWERED $FREE
    url urls URL?  method methods METHOD?
    url urls record #TARGET ! record TARGET !
    url urls record #HOP-URL ! record HOP-URL !
    HTTP-LIMIT 0 MAX record LIMIT !
    method methods UPPER KEPT record #VERB ! record VERB !
    body bodies record #PAYLOAD ! record PAYLOAD !
    many IF
        bodies record UPLOADING @ OR IF
            -24 S" Requires an empty string to send, without HTTP-UPLOAD, after HTTP-FIELD or HTTP-FILE-FIELD." THROW$
        THEN
        entries many record FORMED
    THEN ;

: REQUESTED ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )
    KEPT 2>R KEPT 2>R KEPT 2R> 2R>
    RECORD {: record :}
    record ASKING
    record PERFORMED
    record TEXT-OF ROT ;

: FETCHED ( record fileid -- n )
    OVER SAVING !  1 OVER FETCHING !
    DUP >R  ['] PERFORMED CATCH  0 R@ SAVING !
    DUP 0= IF  2 R@ FETCHING !  THEN
    RDROP THROW ;

: SAVED-FILE ( record -- )
    {: record :}
    record OPENED-FILE CLOSE-FILE  0 record SAVING !
    IF  record UNWRITTEN  THEN ;

: SAVED ( addr1 u1 addr2 u2 -- n )
    KEPT 2SWAP KEPT 2SWAP
    RECORD {: record :}
    TRUE record RAW !
    record #DESTINATION ! record DESTINATION !
    S" " 2SWAP S" GET" record ASKING
    -1 record LIMIT !
    record  record DESTINATION @ record #DESTINATION @  W/O BIN  ['] FETCHED  ['] REPLACE-FILE-EXECUTE CATCH
    ?DUP IF
        >R 2DROP 2DROP DROP
        record FETCHING @ CASE
            0 OF  RDROP  record PERFORMED  record SAVED-FILE  ENDOF
            1 OF  R> THROW  ENDOF
            RDROP record UNWRITTEN
        ENDCASE
    THEN ;

: UPLOADED ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )
    KEPT 2>R KEPT 2>R KEPT 2R> 2R>
    RECORD {: path paths url urls method methods record :}
    TRUE record UPLOADING !
    S" " url urls method methods record ASKING
    1 CELLS ALLOCATE THROW record PIECES !
    path paths record READABLE
    record CONCATENATED
    S" Content-Type" record ASKED-FOR? 0= IF  S" application/octet-stream" record TYPED  THEN
    record PERFORMED
    record TEXT-OF ROT ;

BEGIN-IMPLEMENTATION HTTP-STREAM
    READER IMPLEMENTATION
    TIMED-READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u record -- u2 ior )  0 SWAP STREAM-READ ;
    : READ-WITHIN ( addr u n record -- u2 ior )  STREAM-READ ;
    : CLOSE-FILE ( record -- ior )  RELEASE 0 ;
END-IMPLEMENTATION

: OPENED ( addr1 u1 addr2 u2 addr3 u3 -- fileid n )
    KEPT 2>R KEPT 2>R KEPT 2R> 2R>
    RECORD {: record :}
    TRUE record STREAMING !
    record ASKING
    -1 record LIMIT !
    record STREAM-STARTED {: status :}
    record RELEASING @ DISMISS
    record HTTP-STREAM status ;

: REQUEST ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )  ['] REQUESTED SCOPE-EXECUTE ;
: SAVE ( addr1 u1 addr2 u2 -- n )  ['] SAVED SCOPE-EXECUTE ;

PUBLIC

: HTTP-GET ( addr1 u1 -- addr2 u2 n )  S" " 2SWAP S" GET" REQUEST ;
\G Asks the web server at the URL in the string for a page, and leaves the page as a string and the HTTP status, such as 200 when it worked or 404 when there's no such page.
\G The string is yours, and lasts until you give it back with FREE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" http://localhost:8765/hello" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 Hello, world!
\G
\G The examples ask a test server on this computer, which Ian's Forth's tests start on port 8765.
\G The URL has to start with http:// or https://.
\G It reads the page as UTF-8 text, as READ-FILE does from a file opened without BIN, so use HTTP-SAVE for pictures and other files that aren't text.
\G
\G A status of 400 or above isn't an exception, so check it:
\G
\G     S" http://localhost:8765/missing" HTTP-GET .  DROP FREE THROW  \ 404
\G
\G It follows up to 50 redirects, and HTTP-HEADER adds headers to the request.
\G A redirect to another server, port or scheme leaves behind the Authorization, Proxy-Authorization, Cookie and Host headers that HTTP-HEADER added, and one from an https:// URL has to go to another https:// URL, so what went over TLS isn't sent without it.
\G It asks for the page compressed, as a browser does, and leaves it decompressed.
\G It throws exception -274 if it can't reach the server or the server's answer is wrong, -292 if the server doesn't answer within HTTP-TIMEOUT, -59 if the page is longer than HTTP-LIMIT, and -275 if the URL isn't right.
\G It goes through libcurl on Linux and macOS and WinHTTP on Windows, so HTTPS uses the system's TLS and the certificates it trusts.
\G
\G HTTP-GET isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-POST, HTTP-HEADER, HTTP-HEADER@, HTTP-SAVE, HTTP-TIMEOUT, FREE

: HTTP-POST ( addr1 u1 addr2 u2 -- addr3 u3 n )  S" POST" REQUEST ;
\G Sends the first string to the URL in the second, and leaves the server's answer as a string and the HTTP status.
\G The string is yours, and lasts until you give it back with FREE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" Ada" S" http://localhost:8765/echo" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 POST Ada
\G
\G The test server's /echo page answers with the method and what it was sent.
\G The string goes as UTF-8, without a Content-Type unless HTTP-HEADER adds one, which most servers want for JSON:
\G
\G     S" Content-Type: application/json" HTTP-HEADER
\G     S\" {\"name\":\"Ada\"}" S" http://localhost:8765/echo" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 POST {"name":"Ada"}
\G
\G The rest works as it does for HTTP-GET, and a status of 400 or above isn't an exception.
\G A redirect with status 301, 302 or 303 asks for the new URL with GET, without the string, as a browser does, and one with 307 or 308 sends the string again.
\G It throws exception -274 if it can't reach the server or the server's answer is wrong, -59 if the answer is longer than HTTP-LIMIT, and -275 if the URL isn't right.
\G
\G HTTP-POST isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-GET, HTTP-PUT, HTTP-PATCH, HTTP-REQUEST, HTTP-HEADER, JSON{

: HTTP-PUT ( addr1 u1 addr2 u2 -- addr3 u3 n )  S" PUT" REQUEST ;
\G Works like HTTP-POST, but sends the first string with the PUT method, which usually asks the server to put it at the URL in the second, in place of what was there.
\G The string is yours, and lasts until you give it back with FREE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" Ada" S" http://localhost:8765/echo" HTTP-PUT .  2DUP TYPE  DROP FREE THROW  \ 200 PUT Ada
\G
\G It leaves the server's answer as a string, and the HTTP status.
\G A redirect with status 303 asks for the new URL with GET, without the string, and the others send the string again.
\G It throws exception -274 if it can't reach the server or the server's answer is wrong, -59 if the answer is longer than HTTP-LIMIT, and -275 if the URL isn't right.
\G
\G HTTP-PUT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-POST, HTTP-PATCH, HTTP-DELETE, HTTP-REQUEST

: HTTP-PATCH ( addr1 u1 addr2 u2 -- addr3 u3 n )  S" PATCH" REQUEST ;
\G Works like HTTP-POST, but sends the first string with the PATCH method, which usually asks the server to change part of what's at the URL in the second.
\G The string is yours, and lasts until you give it back with FREE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" Ada" S" http://localhost:8765/echo" HTTP-PATCH .  2DUP TYPE  DROP FREE THROW  \ 200 PATCH Ada
\G
\G It leaves the server's answer as a string, and the HTTP status.
\G A redirect with status 303 asks for the new URL with GET, without the string, and the others send the string again.
\G It throws exception -274 if it can't reach the server or the server's answer is wrong, -59 if the answer is longer than HTTP-LIMIT, and -275 if the URL isn't right.
\G
\G HTTP-PATCH isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-POST, HTTP-PUT, HTTP-REQUEST

: HTTP-DELETE ( addr1 u1 -- addr2 u2 n )  S" " 2SWAP S" DELETE" REQUEST ;
\G Works like HTTP-GET, but asks the server to delete what's at the URL in the string.
\G The string is yours, and lasts until you give it back with FREE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" http://localhost:8765/echo" HTTP-DELETE .  2DUP TYPE  DROP FREE THROW  \ 200 DELETE
\G
\G It leaves the server's answer as a string, and the HTTP status.
\G It follows redirects as HTTP-GET does, and a redirect with status 303 asks for the new URL with GET.
\G It throws exception -274 if it can't reach the server or the server's answer is wrong, -59 if the answer is longer than HTTP-LIMIT, and -275 if the URL isn't right.
\G
\G HTTP-DELETE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-GET, HTTP-PUT, HTTP-REQUEST

: HTTP-REQUEST ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )  REQUEST ;
\G Sends the first string to the URL in the second with the HTTP method named in the third, and leaves the server's answer as a string and the HTTP status.
\G The string is yours, and lasts until you give it back with FREE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G It's for methods that don't have a word of their own, such as OPTIONS and HEAD:
\G
\G     S" " S" http://localhost:8765/echo" S" OPTIONS" HTTP-REQUEST .  2DUP TYPE  DROP FREE THROW  \ 200 OPTIONS
\G
\G HTTP-GET, HTTP-POST and the others work the same way, so S" PUT" HTTP-REQUEST does what HTTP-PUT does.
\G It doesn't send an empty string, except with POST, PUT and PATCH.
\G The answer to HEAD is always empty, and HTTP-HEADER@ reads its headers:
\G
\G     S" " S" http://localhost:8765/hello" S" HEAD" HTTP-REQUEST .  DROP FREE THROW  \ 200
\G     S" Content-Length" HTTP-HEADER@ TYPE  \ 13
\G
\G It follows up to 50 redirects with status 301, 302, 303, 307 or 308, as HTTP-GET does.
\G After 301 or 302, a POST asks for the new URL with GET and without the string, and after 303 so does every method but HEAD, as browsers do, while the others send the same method and string again.
\G Any other status of 300 or above comes back as it is, with its answer.
\G It throws exception -274 if it can't reach the server or the server's answer is wrong, -59 if the answer is longer than HTTP-LIMIT, and -275 if the URL isn't right or the method has characters other than letters in it.
\G
\G HTTP-REQUEST isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-GET, HTTP-POST, HTTP-HEADER@

: HTTP-SAVE ( addr1 u1 addr2 u2 -- n )  SAVE ;
\G Gets the page at the URL in the first string, as HTTP-GET does, and writes it to the file named by the second, byte for byte, then leaves the HTTP status.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" http://localhost:8765/hello" S" hello.txt" HTTP-SAVE .  \ 200
\G     S" hello.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello, world!
\G
\G Use it for pictures, archives and other files that aren't text, which HTTP-GET can't keep exactly, and for big files, since it writes them as they arrive.
\G It writes them to a new file beside the one named, as REPLACE-FILE-EXECUTE does, and renames that over the file once the whole answer has arrived, so a download that fails leaves the file as it was.
\G It writes what the server sent whatever the status, so check that it's 200 before you use the file.
\G It doesn't ask for the file compressed, so a file such as an archive.gz is saved as the server keeps it.
\G HTTP-LIMIT doesn't limit it, since it doesn't keep the file in memory, and HTTP-TIMEOUT limits the whole download, so make it 0 for a file that takes longer than that.
\G It follows redirects as HTTP-GET does.
\G It throws exception -274 if it can't reach the server or the server's answer is wrong, -275 if the URL isn't right, and -37 if it can't write the file.
\G
\G Under FILE-SYSTEM-EXECUTE, it saves the file to that file system instead of the disk, as CREATE-FILE does.
\G Where it can't make a new file beside the one named, as in an archive that CREATE-ZIP-SYSTEM or CREATE-TAR-SYSTEM is writing, it writes the answer straight into the file named instead, so a download that fails there leaves part of it.
\G
\G HTTP-SAVE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-GET, HTTP-TIMEOUT, SLURP-FILE, BIN

: HTTP-HEADER ( addr u -- )
    2DUP HEADER?
    CAUGHT-UP
    2DUP NAME-OF ASKED $+!  S" : " ASKED $+!  VALUE-OF ASKED $+!  S\" \n" ASKED $+!
    1 ADDED +! ;
\G Adds the header in the string to the next HTTP request, written as a name, a colon and a value, the way curl -H takes it.
\G
\G     S" Accept: text/csv" HTTP-HEADER
\G     S" http://localhost:8765/header/Accept" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 text/csv
\G
\G The test server's /header/ pages answer with the value of the header named at the end of the URL.
\G Use HTTP-HEADER once for each header, before the request.
\G The request uses them all and forgets them, so the one after it has none of them.
\G Each task has its own headers, so a header never goes with another task's request, and CATCH drops the ones that a word added before it threw.
\G FORMAT fills in values, such as a token for an API:
\G
\G     S" secret" S" Authorization: Bearer %s" FORMAT HTTP-HEADER
\G     S" http://localhost:8765/header/Authorization" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 Bearer secret
\G
\G Requests say they come from ians-forth in their User-Agent header, unless HTTP-HEADER gives another.
\G A redirect to another server, port or scheme leaves behind the Authorization, Proxy-Authorization, Cookie and Host headers, so a token for one site isn't sent to another.
\G It throws exception -275 if the string doesn't start with a name and a colon, or has a line break in it.
\G
\G HTTP-HEADER isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-HEADER@, HTTP-GET, HTTP-POST, FORMAT

: HTTP-HEADER@ ( addr1 u1 -- addr2 u2 )
    LOOKED $FREE  ANSWERED $@ 10 ['] ADD-ANSWER SPLIT 2DROP
    LOOKED $@ S" %s" FORMAT  LOOKED $FREE ;
\G Leaves the value of the header with the name in the string, from the server's answer to the last HTTP request, or an empty string if the answer didn't have one.
\G The string is short-lived, so use it or copy it before your task runs another word that might make one.
\G
\G     S" http://localhost:8765/hello" HTTP-GET 2DROP FREE THROW
\G     S" Content-Type" HTTP-HEADER@ TYPE  \ text/plain; charset=utf-8
\G
\G Upper and lower case are the same in the name.
\G When the answer has the header more than once, the values come together, with a comma and a space between them.
\G It reads the value as UTF-8, with U+FFFD, the replacement character, in place of bytes that aren't, and a header that an old server folded onto more lines comes as one, with a space where each line break was.
\G Each task reads the answer to its own last request, and OPEN-WEBSOCKET's answer counts as one.
\G When the server compressed its answer, Content-Length is the compressed size, so take the size of the page from the string that HTTP-GET leaves.
\G
\G HTTP-HEADER@ isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-HEADER, HTTP-GET, HTTP-REQUEST

: HTTP-UPLOAD ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )  ['] UPLOADED SCOPE-EXECUTE ;
\G Sends the file named by the first string to the URL in the second, with the HTTP method named in the third, byte for byte, and leaves the server's answer as a string and the HTTP status.
\G The string is yours, and lasts until you give it back with FREE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" Hello, world!" S" hello.txt" SPIT-FILE
\G     S" hello.txt" S" http://localhost:8765/upload" S" PUT" HTTP-UPLOAD .  2DUP TYPE  DROP FREE THROW  \ 200 PUT 13 bytes of application/octet-stream
\G
\G The test server's /upload page answers with the method, how many bytes it was sent, and their Content-Type.
\G It reads the file as it sends it, so a big file doesn't have to fit in memory, and sends its bytes as they are, so it suits pictures, archives and anything else that isn't text.
\G The Content-Type is application/octet-stream unless HTTP-HEADER gives another, such as image/png.
\G HTTP-TIMEOUT limits the whole upload, so make it 0 for a file that takes longer than that.
\G HTTP-FILE-FIELD sends a file in a form instead, as a browser does.
\G A redirect that asks for the new URL with GET, as 303 does, goes without the file, and since the file has been read once, one that would send it again throws exception -274.
\G It throws exception -37 if it can't read the file, -274 if it can't reach the server or the server's answer is wrong, -59 if the answer is longer than HTTP-LIMIT, -275 if the URL isn't right, and -24 if HTTP-FIELD or HTTP-FILE-FIELD has added fields for the request.
\G
\G Under FILE-SYSTEM-EXECUTE, it reads the file from that file system instead of the disk, as OPEN-FILE does.
\G
\G HTTP-UPLOAD isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-FILE-FIELD, HTTP-PUT, HTTP-SAVE, HTTP-HEADER

: HTTP-OPEN ( addr1 u1 addr2 u2 addr3 u3 -- fileid n )  ['] OPENED SCOPE-EXECUTE ;
\G Sends the first string to the URL in the second with the HTTP method named in the third, as HTTP-REQUEST does, and leaves a file id, fileid, that reads the server's answer as it arrives, and the HTTP status.
\G The file id is yours, and stays open until you close it with CLOSE-FILE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" " S" http://localhost:8765/events" S" GET" HTTP-OPEN .  VALUE EVENTS  \ 200
\G     PAD 80 EVENTS READ-LINE THROW DROP  PAD SWAP TYPE  \ event 1
\G     PAD 80 EVENTS READ-LINE THROW DROP  PAD SWAP TYPE  \ event 2
\G     EVENTS CLOSE-FILE THROW
\G
\G The test server's /events page sends a line every tenth of a second, for as long as it's read.
\G It leaves as soon as the answer's headers have arrived, which HTTP-HEADER@ reads, so it suits answers that go on for a long time, such as a stream of server-sent events, and big ones that don't have to fit in memory.
\G The file id carries bytes, one to a character, as a socket does, so UTF8 OPEN-TEXT puts a layer of text over it, and READ-FILE waits for the next part of the answer and leaves 0 at its end.
\G Closing it before the end stops the answer, even one that would go on for ever.
\G HTTP-TIMEOUT limits how long the headers can take, and after them READ-FILE and READ-LINE wait for as long as the server takes, so TIMEOUT-EXECUTE limits them instead.
\G The file id is a value of TIMED-READER, so READ-SOCKET waits for the next part within the limit that SET-SOCKET-TIMEOUT sets, and READ-WITHIN within one of its own.
\G The answer comes decompressed, as HTTP-GET's does, and a read leaves ior -70 if the connection breaks before the end.
\G On Windows, a read waits until the next part arrives whatever the limit, and Ctrl+C, TIMEOUT-EXECUTE and KILL stop it once the next part arrives, since WinHTTP waits in calls that can't be stopped partway.
\G It follows redirects as HTTP-REQUEST does, and HTTP-LIMIT doesn't limit it, since it doesn't keep the answer.
\G It throws exception -274 if it can't reach the server or the server's answer is wrong, -292 if the headers don't arrive within HTTP-TIMEOUT, and -275 if the URL isn't right.
\G
\G HTTP-OPEN isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-REQUEST, HTTP-GET, HTTP-SAVE, READ-LINE, READ-WITHIN, OPEN-TEXT

: HTTP-FIELD ( addr1 u1 addr2 u2 -- )  S" T" ENTERED ;
\G Adds a field named by the first string, with the second string as its value, to a form that the next HTTP request sends, as a browser sends a form that uploads a file.
\G
\G     S" station" S" 7" HTTP-FIELD
\G     S" note" S" Windy" HTTP-FIELD
\G     S" " S" http://localhost:8765/form" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 station=7, note=Windy
\G
\G The test server's /form page answers with the fields it was sent.
\G The request sends the fields as multipart/form-data, in the order they were added, and forgets them, so the one after it has none of them.
\G Its string has to be empty, since the fields are what it sends, and the form's Content-Type takes the place of one that HTTP-HEADER gives.
\G HTTP-FILE-FIELD adds a file to the form, and REQUEST-FORM reads the fields on a server that HTTP-SERVE runs.
\G The values go as UTF-8.
\G Each task has its own fields, and CATCH drops the ones that a word added before it threw, as it does for HTTP-HEADER.
\G The request throws exception -24 if its string isn't empty, and so do HTTP-UPLOAD and OPEN-WEBSOCKET, which can't send a form.
\G
\G HTTP-FIELD isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-FILE-FIELD, HTTP-POST, HTTP-HEADER, REQUEST-FORM

: HTTP-FILE-FIELD ( addr1 u1 addr2 u2 -- )  S" F" ENTERED ;
\G Adds the file named by the second string to a form that the next HTTP request sends, as a field named by the first string, the way a browser sends a file that a form uploads.
\G
\G     S" 12.5,13.1,12.8" S" readings.csv" SPIT-FILE
\G     S" station" S" 7" HTTP-FIELD
\G     S" readings" S" readings.csv" HTTP-FILE-FIELD
\G     S" " S" http://localhost:8765/form" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 station=7, readings=readings.csv (14 bytes)
\G
\G The request reads the file as it sends it, byte for byte, with the last part of its name as the file's name and application/octet-stream as its Content-Type, and SAVE-UPLOAD saves it on a server that HTTP-SERVE runs.
\G It opens the file when the request goes, and throws exception -37 then if it can't read it.
\G The rest works as it does for HTTP-FIELD.
\G
\G Under FILE-SYSTEM-EXECUTE, the request reads the file from that file system instead of the disk, as OPEN-FILE does.
\G
\G HTTP-FILE-FIELD isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-FIELD, HTTP-UPLOAD, SAVE-UPLOAD

: CLEAR-COOKIES ( -- )  COOKIES-CLEARED ;
\G Forgets the cookies that requests have kept while HTTP-COOKIES was TRUE, as logging out of every site at once would.
\G
\G     TRUE TO HTTP-COOKIES
\G     S" http://localhost:8765/cookies/set?station=7" HTTP-GET .  DROP FREE THROW  \ 200
\G     CLEAR-COOKIES
\G     S" http://localhost:8765/cookies" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200
\G     FALSE TO HTTP-COOKIES
\G
\G The test server's /cookies page answers with the cookies it was sent, and here there are none.
\G It forgets them for every task, since every task shares them.
\G
\G CLEAR-COOKIES isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-COOKIES

: OPEN-TLS-SOCKET ( addr u n -- fileid )  ['] SECURED SCOPE-EXECUTE SECURE-FID ;
\G Connects over TCP to port n of the computer named in the string, as OPEN-SOCKET does, and leaves a file id, fileid, for a connection that TLS encrypts, as HTTPS does.
\G The file id is yours, and stays open until you close it with CLOSE-FILE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" localhost" 8766 OPEN-TLS-SOCKET VALUE SAFE
\G     S" Hello" SAFE WRITE-LINE THROW
\G     PAD 80 SAFE READ-LINE THROW DROP  PAD SWAP TYPE  \ Hello
\G     SAFE CLOSE-FILE THROW
\G
\G The test server on port 8766 sends back each line it's sent.
\G It checks the server's certificate against the ones the computer trusts, and the name on it against the one in the string, as a browser does, so nobody else can pose as the server.
\G What goes over the connection is bytes, one to a character, as with OPEN-SOCKET, so UTF8 OPEN-TEXT puts a layer of UTF-8 text over it.
\G READ-FILE leaves what has arrived, 0 once the server has closed the connection, and ior -70 if the connection breaks or the server closes it without saying so in TLS.
\G The file id is a value of TIMED-READER, so READ-SOCKET waits within the limit that SET-SOCKET-TIMEOUT sets, and READ-WITHIN within one of its own, as they do on a socket from OPEN-SOCKET.
\G It suits protocols that use TLS from the start of the connection, such as mail sent on port 465 and IMAP on port 993, and OPEN-WEBSOCKET uses it for a wss:// URL.
\G It goes through libcurl on Linux and macOS, which trusts the certificates in the file that the SSL_CERT_FILE environment variable names, when there is one, and Schannel on Windows 10 from version 1809 on.
\G SET-CONNECT-TIMEOUT limits how long it can take, from looking up the name until the TLS handshake is done, and it counts real time, so it limits a connect under FAKE-CLOCK-EXECUTE too.
\G It throws exception -274 if it can't connect or the certificate isn't right, -292 if it runs out of the time that SET-CONNECT-TIMEOUT gives it, and -24 if n isn't from 1 to 65535.
\G
\G OPEN-TLS-SOCKET isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-SOCKET, OPEN-WEBSOCKET, OPEN-TEXT, READ-WITHIN, SET-CONNECT-TIMEOUT, HTTP-GET

PRIVATE

: GUID ( -- addr u )  S" 258EAFA5-E914-47DA-95CA-C5AB0DC85B11" ;
16384 CONSTANT FRAME-PIECE

BEGIN-STRUCTURE WEBSOCKET
    FIELD: CARRIED
    FIELD: PHASE
    FIELD: #HELD
    14 CELLS +FIELD HELD
    FIELD: LEFT
    FIELD: FINAL
    FIELD: OPENED-MESSAGE
    FIELD: CONTROL-OP
    FIELD: #CONTROL
    126 CELLS +FIELD CONTROL
    FIELD: BINARY
    FIELD: SENDING
    FIELD: CLOSING
    FIELD: CLOSE-SENT
    14 CELLS +FIELD FRAME-HEAD
    2 CELLS +FIELD FAREWELL
    FIELD: FRAMING
END-STRUCTURE

INTERFACE
    SELECTOR WS-ENDED? ( ws -- flag )
    SELECTOR WS-BINARY! ( flag ws -- )
END-INTERFACE MESSAGES

: FRAME-LENGTH ( u ws -- n )
    {: count ws :}
    count 126 < IF  count $80 OR ws FRAME-HEAD 1 CHARS + C!  2 EXIT  THEN
    count 65536 < IF  254 ws FRAME-HEAD 1 CHARS + C!  count ws FRAME-HEAD 2 CHARS + 2 BE!  4 EXIT  THEN
    255 ws FRAME-HEAD 1 CHARS + C!  count ws FRAME-HEAD 2 CHARS + 8 BE!  10 ;

: FRAMED ( addr u n ws -- ior )
    {: from count opcode ws :}
    $80 opcode OR ws FRAME-HEAD C!
    count ws FRAME-LENGTH {: used :}
    ws FRAME-HEAD used CHARS + {: mask :}
    4 RANDOM-BYTES DROP mask 4 MOVE
    ws FRAME-HEAD used 4 + ws CARRIED @ WRITE-FILE ?DUP IF  EXIT  THEN
    ws FRAMING @ 0= IF  FRAME-PIECE CHARS ALLOCATE THROW ws FRAMING !  THEN
    0  BEGIN  DUP count <  WHILE
        count OVER - FRAME-PIECE MIN {: done piece :}
        piece 0 ?DO  from done I + CHARS + C@  mask I 3 AND CHARS + C@ XOR  ws FRAMING @ I CHARS + C!  LOOP
        ws FRAMING @ piece ws CARRIED @ WRITE-FILE ?DUP IF  EXIT  THEN
        done piece +
    REPEAT
    DROP
    ws CARRIED @ FLUSH-FILE ;

: FRAME-SENT ( addr u n ws -- ior )
    BEGIN  DUP SENDING @  WHILE  PAUSE  REPEAT
    TRUE OVER SENDING !
    DUP >R  ['] FRAMED CATCH  FALSE R> SENDING !
    ?DUP IF  >R 2DROP 2DROP R> THROW  THEN ;

: CONTROLLED ( ws -- ior )
    {: ws :}
    0 ws PHASE !
    ws CONTROL-OP @ 9 = IF  ws CONTROL ws #CONTROL @ 10 ws FRAME-SENT EXIT  THEN
    ws CONTROL-OP @ 8 = IF
        TRUE ws CLOSING !
        ws #CONTROL @ 1 = IF  -70 S" Requires a WebSocket close frame with a 2-byte code, but it has 1 byte." IOR$ EXIT  THEN
        ws CLOSE-SENT @ IF  0 EXIT  THEN
        TRUE ws CLOSE-SENT !
        ws CONTROL ws #CONTROL @ 2 MIN 8 ws FRAME-SENT DROP
    THEN
    0 ;

: HEAD-NEEDED ( ws -- n )
    {: ws :}
    ws #HELD @ 2 < IF  2 EXIT  THEN
    ws HELD 1 CHARS + C@ {: second :}
    2  second $7F AND  DUP 126 = IF  DROP 2 +  ELSE  127 = IF  8 +  THEN  THEN
    second $80 AND IF  4 +  THEN ;

: PARSED ( ws -- ior )
    {: ws :}
    ws HELD C@ {: first :}
    ws HELD 1 CHARS + C@ {: second :}
    second $7F AND {: short :}
    short
    short 126 = IF  DROP ws HELD 2 CHARS + 2 BE@  THEN
    short 127 = IF  DROP ws HELD 2 CHARS + 8 BE@  THEN
    {: length :}
    first $0F AND {: opcode :}
    first $80 AND 0<> {: fin :}
    0 ws #HELD !
    first $70 AND  second $80 AND OR  length 0< OR IF  -70 S" Requires a WebSocket frame without reserved bits or a mask." IOR$ EXIT  THEN
    opcode 8 AND IF
        fin 0=  length 125 > OR  opcode 10 > OR IF  -70 S" Requires a whole WebSocket control frame of at most 125 bytes." IOR$ EXIT  THEN
        opcode ws CONTROL-OP !  length ws LEFT !  0 ws #CONTROL !  2 ws PHASE !
        0 EXIT
    THEN
    opcode 2 > IF  -70 opcode S" Requires a WebSocket frame with a known opcode, not %d." FORMAT IOR$ EXIT  THEN
    opcode 0= ws OPENED-MESSAGE @ <> IF  -70 S" Requires a WebSocket message's frames in order." IOR$ EXIT  THEN
    fin 0= ws OPENED-MESSAGE !
    fin ws FINAL !
    length ws LEFT !
    1 ws PHASE !
    0 ;

: HEAD-READ ( deadline ws -- ior )
    {: due ws :}
    ws HELD ws #HELD @ CHARS +  ws HEAD-NEEDED ws #HELD @ -  due REMAINING ws CARRIED @ READ-WITHIN
    OVER ws #HELD +!
    ?DUP IF  NIP EXIT  THEN
    0= IF
        ws #HELD @ 0=  ws OPENED-MESSAGE @ 0= AND IF  TRUE ws CLOSING !  0 EXIT  THEN
        -70 S" Requires the rest of the WebSocket frame, but the connection ended." IOR$ EXIT
    THEN
    ws #HELD @ ws HEAD-NEEDED = IF  ws PARSED EXIT  THEN
    0 ;

: CONTROL-READ ( deadline ws -- ior )
    {: due ws :}
    ws LEFT @ 0= IF  ws CONTROLLED EXIT  THEN
    ws CONTROL ws #CONTROL @ CHARS +  ws LEFT @  due REMAINING ws CARRIED @ READ-WITHIN
    OVER ws #CONTROL +!  OVER NEGATE ws LEFT +!
    ?DUP IF  NIP EXIT  THEN
    0= IF  -70 S" Requires the rest of the WebSocket frame, but the connection ended." IOR$ EXIT  THEN
    0 ;

: STEPPED-FRAME ( deadline ws -- ior )
    {: due ws :}
    ws PHASE @ 1 = IF  0 ws PHASE !  0 EXIT  THEN
    ws PHASE @ 2 = IF  due ws CONTROL-READ EXIT  THEN
    due ws HEAD-READ ;

: WS-READ ( addr u n ws -- u2 ior )
    {: addr length wait ws :}
    length 0= IF  0 0 EXIT  THEN
    wait DUE {: due :}
    BEGIN
        ws CLOSING @ IF  0 0 EXIT  THEN
        ws PHASE @ 1 =  ws LEFT @ 0> AND IF
            addr  length ws LEFT @ MIN  due REMAINING ws CARRIED @ READ-WITHIN
            OVER NEGATE ws LEFT +!
            ?DUP IF  NIP 0 SWAP EXIT  THEN
            DUP 0= IF  DROP 0 -70 S" Requires the rest of the WebSocket frame, but the connection ended." IOR$ EXIT  THEN
            0 EXIT
        THEN
        due ws STEPPED-FRAME ?DUP IF  0 SWAP EXIT  THEN
    AGAIN ;

: WS-END? ( ws -- flag )
    {: ws :}
    BEGIN
        ws CLOSING @ IF  TRUE EXIT  THEN
        ws PHASE @ 1 =  ws LEFT @ 0> AND IF  FALSE EXIT  THEN
        ws PHASE @ 0=  ws #HELD @ 0= AND  ws OPENED-MESSAGE @ 0= AND IF  TRUE EXIT  THEN
        0 ws STEPPED-FRAME ?DUP IF  THROW  THEN
    AGAIN ;

: WS-WRITE ( addr u ws -- ior )
    {: from count ws :}
    count 0= IF  0 EXIT  THEN
    ws CLOSE-SENT @ IF  -75 S" Requires an open WebSocket, but its close has been sent." IOR$ EXIT  THEN
    from count  ws BINARY @ IF  2  ELSE  1  THEN  ws FRAME-SENT ;

: WS-CLOSED ( ws -- ior )
    {: ws :}
    ws CLOSE-SENT @ 0= IF
        TRUE ws CLOSE-SENT !
        1000 ws FAREWELL 2 BE!
        ws FAREWELL 2 8 ws ['] FRAME-SENT CATCH IF  2DROP 2DROP  ELSE  DROP  THEN
    THEN
    ws CARRIED @ CLOSE-FILE DROP
    ws FRAMING @ ?DUP IF  FREE DROP  THEN
    ws FREE ;

BEGIN-IMPLEMENTATION WEBSOCKET-FID
    READER IMPLEMENTATION
    TIMED-READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    MESSAGES IMPLEMENTATION
    : READ-FILE ( addr u ws -- u2 ior )  0 SWAP WS-READ ;
    : READ-WITHIN ( addr u n ws -- u2 ior )  WS-READ ;
    : WRITE-FILE ( addr u ws -- ior )  WS-WRITE ;
    : FLUSH-FILE ( ws -- ior )  CARRIED @ FLUSH-FILE ;
    : CLOSE-FILE ( ws -- ior )  WS-CLOSED ;
    : WS-ENDED? ( ws -- flag )  WS-END? ;
    : WS-BINARY! ( flag ws -- )  BINARY ! ;
END-IMPLEMENTATION

: WS-URL? ( addr u -- )
    2DUP 5 MIN S" ws://" CAPSCOMPARE 0= >R
    2DUP 6 MIN S" wss://" CAPSCOMPARE 0= R> OR IF  2DROP EXIT  THEN
    -275 -ROT S" Requires a URL that starts with ws:// or wss://, not %s." FORMAT THROW$ ;

: ASKED-LINE ( record addr u -- record )
    DUP 0= IF  2DROP EXIT  THEN
    2 PICK GATHERED $+!  S\" \r\n" 2 PICK GATHERED $+! ;

: UPGRADE-ASKED ( addr1 u1 addr2 u2 record -- )
    {: path paths key keys record :}
    record GATHERED $FREE
    path paths S\" GET %s HTTP/1.1\r\n" FORMAT record GATHERED $+!
    record HOST @ record #HOST @ S" Host: %s" FORMAT record GATHERED $+!
    record PORT @  record SECURE @ IF  443  ELSE  80  THEN  <> IF  record PORT @ S" :%d" FORMAT record GATHERED $+!  THEN
    S\" \r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" record GATHERED $+!
    key keys S\" Sec-WebSocket-Key: %s\r\nSec-WebSocket-Version: 13\r\n" FORMAT record GATHERED $+!
    S" User-Agent" record ASKED-FOR? 0= IF  S\" User-Agent: ians-forth\r\n" record GATHERED $+!  THEN
    record  record EXTRA @ record #EXTRA @  10 ['] ASKED-LINE SPLIT  DROP
    S\" \r\n" record GATHERED $+! ;

: UNUPGRADED ( record -- )
    -274 SWAP DUP TARGET @ SWAP #TARGET @ S" Unable to open a WebSocket at %s: The server closed the connection." FORMAT THROW$ ;

: LINE-WITHIN ( addr u fileid record -- u2 )
    {: line most socket record :}
    0 {: count :}
    BEGIN  count most <  WHILE
        line count CHARS + 1 record DEADLINE @ REMAINING socket READ-WITHIN
        DUP -292 = IF  record TIMED-OUT  THEN  THROW
        0= IF  record UNUPGRADED  THEN
        line count CHARS + C@ 10 = IF
            count  DUP IF  line OVER 1- CHARS + C@ 13 = IF  1-  THEN  THEN  EXIT
        THEN
        count 1+ TO count
    REPEAT
    count ;

: UPGRADE-ANSWERED ( fileid record -- n )
    {: socket record :}
    8192 CHARS ALLOCATE THROW  DUP FREE-LATER DROP  {: line :}
    BEGIN
        line 8192 socket record LINE-WITHIN
        {: count :}
        line count  count 2 +  record ANSWER-LINE
        count 0=  record STATUS @ 0<> AND IF  record STATUS @ EXIT  THEN
    AGAIN ;

: HANDSHAKEN ( record -- fileid )
    {: record :}
    record SPLIT-URL KEPT {: path paths :}
    record HOST @ record #HOST @ BRACKETLESS  record PORT @
    GET-CONNECT-TIMEOUT ['] SET-CONNECT-TIMEOUT EXECUTE-LATER DROP
    record DEADLINE @ REMAINING SET-CONNECT-TIMEOUT
    record SECURE @ IF  ['] OPEN-TLS-SOCKET  ELSE  ['] OPEN-SOCKET  THEN  CATCH
    DUP -292 = IF  -292 ERROR$ S" SET-CONNECT-TIMEOUT" SEARCH NIP NIP IF  record TIMED-OUT  THEN  THEN
    THROW {: socket :}
    socket CLOSE-LATER {: closing :}
    16 RANDOM-BYTES >BASE64 KEPT {: key keys :}
    path paths key keys record UPGRADE-ASKED
    record GATHERED $@ ENCODED socket WRITE-FILE THROW
    socket FLUSH-FILE THROW
    record GATHERED $FREE
    socket record UPGRADE-ANSWERED {: status :}
    status 101 <> IF
        -274 record TARGET @ record #TARGET @ status S" Unable to open a WebSocket at %s: The server answered with status %d." FORMAT THROW$
    THEN
    S" Sec-WebSocket-Accept" HTTP-HEADER@ KEPT  key keys GUID S" %s%s" FORMAT SHA1 >BASE64 COMPARE
    S" Upgrade" HTTP-HEADER@ S" websocket" CAPSCOMPARE  OR IF
        -274 record TARGET @ record #TARGET @ S" Unable to open a WebSocket at %s: The server's answer isn't a WebSocket's." FORMAT THROW$
    THEN
    closing DISMISS
    socket ;

: WS-OPENED ( addr u -- ws )
    KEPT {: url urls :}
    RECORD {: record :}
    TAKEN record #EXTRA ! record EXTRA !
    FIELDS-TAKEN NIP IF  -24 S" Requires no fields from HTTP-FIELD or HTTP-FILE-FIELD, which OPEN-WEBSOCKET can't send." THROW$  THEN
    ANSWERED $FREE
    url urls WS-URL?
    url urls record #TARGET ! record TARGET !
    url urls record #HOP-URL ! record HOP-URL !
    -1 record LIMIT !
    HTTP-TIMEOUT DUE record DEADLINE !
    HTTP-TIMEOUT IF
        REAL-COUNTER {: started :}
        record HTTP-TIMEOUT ['] HANDSHAKEN ['] TIMEOUT-EXECUTE CATCH
        ?DUP IF
            >R 2DROP DROP
            R@ -292 =  REAL-COUNTER started - HTTP-TIMEOUT < 0= AND IF  RDROP record TIMED-OUT  THEN
            R> THROW
        THEN
    ELSE
        record HANDSHAKEN
    THEN
    {: socket :}
    WEBSOCKET ALLOCATE THROW  DUP WEBSOCKET ERASE
    socket OVER CARRIED ! ;

PUBLIC

: OPEN-WEBSOCKET ( addr u -- fileid )  ['] WS-OPENED SCOPE-EXECUTE WEBSOCKET-FID ;
\G Opens a WebSocket at the URL in the string, which starts with ws:// or wss://, and leaves a file id, fileid, that sends and receives its messages.
\G The file id is yours, and stays open until you close it with CLOSE-FILE.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G     S" ws://localhost:8765/socket" OPEN-WEBSOCKET VALUE CHAT
\G     S" Hello" CHAT WRITE-FILE THROW
\G     PAD 80 CHAT READ-FILE THROW  PAD SWAP TYPE  \ Hello
\G     CHAT CLOSE-FILE THROW
\G
\G The test server's /socket page sends back each message it's sent.
\G Each WRITE-FILE sends one message, as text unless BINARY-MESSAGES has made it binary, and READ-FILE leaves as much of a message as fits, never the end of one with the start of the next, so MESSAGE-END? tells when a message is whole.
\G What goes over it is bytes, one to a character, so put UTF8 OPEN-TEXT over it to write and read text that isn't ASCII, and then each WRITE-LINE sends one message, with a line feed at its end.
\G It answers the server's pings itself, skips empty messages, and leaves 0, the end of the file, once the server has closed the WebSocket.
\G CLOSE-FILE tells the server that it's closing, and closes the connection.
\G HTTP-HEADER adds headers to the request that opens it, such as an Origin or a token, and HTTP-HEADER@ reads the server's answer to it.
\G HTTP-TIMEOUT limits how long it can take to connect and for the server to agree, rather than SET-CONNECT-TIMEOUT, and after that READ-FILE waits for as long as the next message takes.
\G The file id is a value of TIMED-READER, so READ-SOCKET waits within the limit that SET-SOCKET-TIMEOUT sets, and READ-WITHIN within one of its own, and a read that runs out of time keeps any part of a frame that had arrived for the next read.
\G It throws exception -274 if it can't connect or the server doesn't agree to a WebSocket, -275 if the URL isn't right, and -292 if it can't connect and have the server agree within HTTP-TIMEOUT, while a read leaves ior -70 if the server breaks the rules of WebSockets.
\G
\G OPEN-WEBSOCKET isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: MESSAGE-END?, BINARY-MESSAGES, OPEN-TLS-SOCKET, READ-WITHIN, HTTP-HEADER

: MESSAGE-END? ( fileid -- flag )  WS-ENDED? ;
\G Leaves TRUE if the last read from the WebSocket fileid, from OPEN-WEBSOCKET, reached the end of a message, or FALSE if there's more of the message to read.
\G
\G     S" ws://localhost:8765/socket" OPEN-WEBSOCKET VALUE CHAT
\G     S" Hello, world" CHAT WRITE-FILE THROW
\G     PAD 5 CHAT READ-FILE THROW  PAD SWAP TYPE SPACE  CHAT MESSAGE-END? .  \ Hello 0
\G     PAD 80 CHAT READ-FILE THROW  PAD SWAP TYPE SPACE  CHAT MESSAGE-END? .  \ , world -1
\G     CHAT CLOSE-FILE THROW
\G
\G A READ-FILE leaves at most the rest of one message, so reading until MESSAGE-END? is TRUE reads one whole message, however long it is.
\G It's TRUE before the first read, too, and once the server has closed the WebSocket.
\G When a message comes in parts and a read has reached the end of one, it waits for the next part, since only that says whether the message goes on.
\G It throws exception -269 if fileid isn't from OPEN-WEBSOCKET.
\G
\G MESSAGE-END? isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-WEBSOCKET, READ-FILE, BINARY-MESSAGES

: BINARY-MESSAGES ( flag fileid -- )  WS-BINARY! ;
\G Makes each WRITE-FILE to the WebSocket fileid, from OPEN-WEBSOCKET, send a binary message when flag is TRUE, or a text message, as at first, when it's FALSE.
\G
\G     S" ws://localhost:8765/socket" OPEN-WEBSOCKET VALUE CHAT
\G     TRUE CHAT BINARY-MESSAGES
\G     3 1 4 S" %c%c%c" FORMAT CHAT WRITE-FILE THROW
\G     PAD 80 CHAT READ-FILE THROW .  PAD C@ .  \ 3 3
\G     CHAT CLOSE-FILE THROW
\G
\G A text message has to be UTF-8, which UTF8 OPEN-TEXT over the file id writes, while a binary one can hold any bytes, such as a picture or a format of a program's own.
\G Reads leave both kinds of message the same way.
\G It throws exception -269 if fileid isn't from OPEN-WEBSOCKET.
\G
\G BINARY-MESSAGES isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-WEBSOCKET, MESSAGE-END?, WRITE-FILE

END-PACKAGE

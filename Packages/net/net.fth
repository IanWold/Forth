\ Networking over libcurl: HTTP-GET and the other HTTP words over libcurl's easy and multi interfaces, OPEN-SOCKET over its CONNECT_ONLY, and servers over the C library's sockets, as item 22's spike.

PACKAGE NET-PARTS

S" PLATFORM" ENVIRONMENT? DROP  S" osx-" STRING-PREFIX? CONSTANT MACOS

: CURL-FILE ( -- addr u )  MACOS IF  S" libcurl.4.dylib"  ELSE  S" libcurl.so.4"  THEN ;

: INSTALLING ( -- addr u )
    MACOS IF  S" macOS keeps it in /usr/lib, so the system's libraries need checking"  EXIT  THEN
    S" install it with apt-get install libcurl4 on Debian and Ubuntu, dnf install libcurl on Fedora and Red Hat, zypper install libcurl4 on openSUSE, or pacman -S curl on Arch" ;

CURL-FILE OPEN-LIB 0= [IF]
    -295 CURL-FILE INSTALLING S" The net package needs libcurl, and %s isn't on this system, so %s." FORMAT THROW$
[THEN]

C-LIBRARY net-curl
CURL-FILE ADD-LIB
C-FUNCTION CURL-VERSION curl_version -- s
C-FUNCTION CURL-INIT curl_global_init long -- int
C-FUNCTION EASY-INIT curl_easy_init -- a
C-FUNCTION EASY-CLEANUP curl_easy_cleanup a -- void
C-FUNCTION EASY-PERFORM curl_easy_perform a -- int
BLOCKING
C-FUNCTION SET-NUMBER curl_easy_setopt a int va long -- int
C-FUNCTION SET-TEXT curl_easy_setopt a int va s -- int
C-FUNCTION SET-BYTES curl_easy_setopt a int va b -- int
C-FUNCTION SET-POINTER curl_easy_setopt a int va a -- int
C-FUNCTION SET-SIZE curl_easy_setopt a int va int64 -- int
C-FUNCTION GET-NUMBER curl_easy_getinfo a int va *long -- int
C-FUNCTION GET-SOCKET curl_easy_getinfo a int va *int -- int
C-FUNCTION EASY-SEND curl_easy_send a b u *u -- int
C-FUNCTION EASY-RECV curl_easy_recv a a u *u -- int
C-FUNCTION EASY-ERROR curl_easy_strerror int -- s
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
END-C-LIBRARY

C-LIBRARY net-sockets
C-FUNCTION SOCKET-FD socket int int int -- int
C-FUNCTION SET-OPTION setsockopt int int int a uint -- int
C-FUNCTION BIND-FD bind int a uint -- int
C-FUNCTION LISTEN-FD listen int int -- int
C-FUNCTION ACCEPT-FD accept int 0 0 -- int
C-FUNCTION RECV-FD recv int a u int -- n
C-FUNCTION SEND-FD send int b u int -- n
C-FUNCTION CLOSE-FD close int -- int
C-FUNCTION CONTROL-FD fcntl int int va int -- int
C-FUNCTION POLL-FD poll a u int -- int
BLOCKING
C-FUNCTION HOST-NAME gethostname a u -- int
C-FUNCTION STRERROR strerror int -- s
C-FUNCTION C-REALLOC realloc a u -- a
C-FUNCTION C-FREE free a -- void
C-FUNCTION C-COPY memcpy a a u -- a
C-FUNCTION C-FIND memchr a int u -- a
END-C-LIBRARY

C-CALLBACK RECEIVER a u u a -- u

3 CURL-INIT DROP

MACOS [IF]
    30 CONSTANT AF-INET6
    $FFFF CONSTANT SOL-SOCKET
    4 CONSTANT SO-REUSEADDR
    27 CONSTANT IPV6-V6ONLY
    4 CONSTANT O-NONBLOCK
    0 CONSTANT MSG-NOSIGNAL
    35 CONSTANT EAGAIN
[ELSE]
    10 CONSTANT AF-INET6
    1 CONSTANT SOL-SOCKET
    2 CONSTANT SO-REUSEADDR
    26 CONSTANT IPV6-V6ONLY
    $800 CONSTANT O-NONBLOCK
    $4000 CONSTANT MSG-NOSIGNAL
    11 CONSTANT EAGAIN
[THEN]
4 CONSTANT EINTR
81 CONSTANT CURLE-AGAIN
65536 CONSTANT ROOM

: OPTION! ( fd n1 n2 n3 a -- ior )
    {: fd level name value scratch :}
    value scratch NATIVE-L!  fd level name scratch 4 SET-OPTION ;

: OPTION ( fd n1 n2 n3 -- )  16 ['] OPTION! NATIVE-ALLOCATE-EXECUTE DROP ;

: UNBLOCKED ( fd -- )  DUP 3 0 CONTROL-FD O-NONBLOCK OR  4 SWAP CONTROL-FD DROP ;

: BUFFERED ( conn -- a )  2 CELLS + @ 16 + ;

: AWAIT ( conn u -- )
    {: conn events :}
    conn 2 CELLS + @
    conn CELL+ @ OVER NATIVE-L!  events OVER 4 + NATIVE-W!  0 OVER 6 + NATIVE-W!
    1 50 POLL-FD DROP ;

: RECEIVED ( addr u conn -- u2 ior true | false )
    {: addr length conn :}
    conn @ ?DUP IF
        conn BUFFERED length ROOM MIN EASY-RECV
        ?DUP IF  NIP CURLE-AGAIN = IF  FALSE EXIT  THEN  0 -70 TRUE EXIT  THEN
    ELSE
        conn CELL+ @ conn BUFFERED length ROOM MIN 0 RECV-FD
        DUP 0< IF  DROP ERRNO DUP EAGAIN = SWAP EINTR = OR IF  FALSE EXIT  THEN  0 -70 TRUE EXIT  THEN
    THEN
    DUP conn BUFFERED addr ROT NATIVE>  0 TRUE ;

: READ-CONN ( addr u conn -- u2 ior )
    {: addr length conn :}
    length 0= IF  0 0 EXIT  THEN
    BEGIN  addr length conn RECEIVED 0=  WHILE  conn 1 AWAIT  REPEAT ;

: SENT ( addr u conn -- n )
    {: addr length conn :}
    conn @ ?DUP IF
        addr length ROOM MIN DUP EASY-SEND
        ?DUP IF  NIP CURLE-AGAIN = IF  0  ELSE  -1  THEN  THEN
        EXIT
    THEN
    conn CELL+ @ addr length ROOM MIN DUP MSG-NOSIGNAL SEND-FD
    DUP 0< IF  DROP ERRNO DUP EAGAIN = SWAP EINTR = OR IF  0  ELSE  -1  THEN  THEN ;

: WRITE-CONN ( addr u conn -- ior )
    {: conn :}
    BEGIN  DUP  WHILE
        2DUP conn SENT
        DUP 0< IF  DROP 2DROP -75 EXIT  THEN
        ?DUP IF  /STRING  ELSE  conn 4 AWAIT  THEN
    REPEAT
    2DROP 0 ;

: CLOSE-CONN ( conn -- ior )
    DUP @ ?DUP IF  EASY-CLEANUP  ELSE  DUP CELL+ @ CLOSE-FD DROP  THEN
    DUP 2 CELLS + @ NATIVE-FREE DROP  FREE ;

BEGIN-IMPLEMENTATION CONNECTION
    READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u1 conn -- u2 ior )  READ-CONN ;
    : WRITE-FILE ( addr u conn -- ior )  WRITE-CONN ;
    : FLUSH-FILE ( conn -- ior )  DROP 0 ;
    : CLOSE-FILE ( conn -- ior )  CLOSE-CONN ;
END-IMPLEMENTATION

: CONNECTED ( easy fd -- fileid )
    ROOM 16 + NATIVE-ALLOCATE THROW
    3 CELLS ALLOCATE THROW
    TUCK 2 CELLS + !  TUCK CELL+ !  TUCK !  CONNECTION ;

: ACCEPTED ( fd -- fileid )  DUP UNBLOCKED  DUP 6 1 1 OPTION  0 SWAP CONNECTED ;

INTERFACE
    SELECTOR LISTENING ( server -- a-addr )
END-INTERFACE LISTENER

BEGIN-IMPLEMENTATION SERVER-SOCKET
    LISTENER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : LISTENING ( record -- record )  ;
    : CLOSE-FILE ( record -- ior )  DUP @ CLOSE-FD DROP  DUP CELL+ @ NATIVE-FREE DROP  FREE ;
END-IMPLEMENTATION

: SERVER-RECORD ( server -- record )
    DUP LISTENER IMPLEMENTS? 0= IF  DROP -269 S" Requires a server from CREATE-SERVER." THROW$  THEN
    LISTENING ;

: PORT? ( n -- )  DUP 1 65536 WITHIN IF  DROP EXIT  THEN  -24 SWAP S" Requires a port from 1 to 65535, not %d." FORMAT THROW$ ;

: ADDRESSED ( n1 n2 a -- n3 )
    {: fd port place :}
    28 0 DO  0 place I + NATIVE-C!  LOOP
    MACOS IF  28 place NATIVE-C!  AF-INET6 place 1+ NATIVE-C!  ELSE  AF-INET6 place NATIVE-W!  THEN
    port 8 RSHIFT place 2 + NATIVE-C!  port 255 AND place 3 + NATIVE-C!
    fd place 28 BIND-FD ;

: BIND-FAILED ( fd n -- )
    {: fd port :}
    ERRNO {: code :}
    fd CLOSE-FD DROP
    -274 port code STRERROR S" Unable to listen on port %d: %s." FORMAT THROW$ ;

: BOUND ( n -- fd )
    {: port :}
    AF-INET6 1 0 SOCKET-FD
    DUP 0< IF  DROP -274 ERRNO STRERROR S" Unable to listen: %s." FORMAT THROW$  THEN
    DUP 41 IPV6-V6ONLY 0 OPTION
    DUP SOL-SOCKET SO-REUSEADDR 1 OPTION
    DUP port 32 ['] ADDRESSED NATIVE-ALLOCATE-EXECUTE IF  port BIND-FAILED  THEN
    DUP 4096 LISTEN-FD IF  port BIND-FAILED  THEN
    DUP UNBLOCKED ;

: LISTENED ( fd -- server )
    16 NATIVE-ALLOCATE THROW  2 CELLS ALLOCATE THROW  TUCK CELL+ !  TUCK !  SERVER-SOCKET ;

: AWAIT-CONNECTION ( record -- )
    DUP CELL+ @  OVER @ OVER NATIVE-L!  1 OVER 4 + NATIVE-W!  0 OVER 6 + NATIVE-W!
    1 50 POLL-FD 2DROP ;

: ERROR-TEXT ( n a -- addr u )  DUP NATIVE-C@ IF  NIP NATIVE>STRING  ELSE  DROP EASY-ERROR  THEN ;

: HOST-URL ( addr u n -- addr2 u2 )
    >R 2DUP S" :" SEARCH NIP NIP IF  S" [%s]" FORMAT  THEN
    R> S" http://%s:%d" FORMAT ;

: DIALED ( addr u n a -- easy )
    {: host length port message :}
    EASY-INIT {: easy :}
    easy ['] EASY-CLEANUP EXECUTE-LATER {: reg :}
    0 message NATIVE-C!
    easy 10010 message SET-POINTER DROP
    easy 10002 host length port HOST-URL SET-TEXT DROP
    easy 141 1 SET-NUMBER DROP
    easy 99 1 SET-NUMBER DROP
    easy 121 1 SET-NUMBER DROP
    easy EASY-PERFORM ?DUP IF
        message ERROR-TEXT {: reason size :}
        -274 host length port reason size S" Unable to connect to %s on port %d: %s." FORMAT THROW$
    THEN
    easy 10010 0 SET-POINTER DROP
    reg DISMISS  easy ;

: DIAL ( addr u n -- easy )  >R SAVE-MEM OVER FREE-LATER DROP R>  256 ['] DIALED NATIVE-ALLOCATE-EXECUTE ;

: SOCKET-OF ( easy -- fd )  $50002C GET-SOCKET DROP ;

: RECORD ( -- a-addr )  12 CELLS ALLOCATE THROW  DUP 12 CELLS ERASE ;

: GROWN ( u record -- flag )
    {: more record :}
    record 5 CELLS + @ more + 1+  DUP record 6 CELLS + @ > IF
        record 6 CELLS + @ 2* MAX 65536 MAX
        record 4 CELLS + @ OVER C-REALLOC
        ?DUP 0= IF  DROP FALSE EXIT  THEN
        record 4 CELLS + !  record 6 CELLS + !  TRUE EXIT
    THEN
    DROP TRUE ;

: SAVED ( a u record -- u2 )
    {: from count record :}
    record 7 CELLS + @ 0= IF
        record 9 CELLS + @ record 8 CELLS + @ W/O BIN CREATE-FILE IF  DROP -37 record 10 CELLS + !  0 EXIT  THEN
        record 7 CELLS + !
    THEN
    from count NATIVE>BYTES record 7 CELLS + @ WRITE-FILE IF  -37 record 10 CELLS + !  0 EXIT  THEN
    count ;

: ON-BODY ( a u1 u2 record -- u3 )
    {: from size count record :}
    size count * {: total :}
    record 9 CELLS + @ IF  from total record SAVED EXIT  THEN
    total record GROWN 0= IF  0 EXIT  THEN
    record 4 CELLS + @ record 5 CELLS + @ +  from total C-COPY DROP
    total record 5 CELLS + +!  total ;

1 CELLS +USER ASKED
1 CELLS +USER ANSWERED
1 CELLS +USER LOOKED

: ON-HEADER ( a u1 u2 record -- u3 )
    DROP * {: from total :}
    from total NATIVE>BYTES
    BEGIN  DUP  WHILE  2DUP 1- + C@ BL 1+ <  WHILE  1-  REPEAT  THEN
    2DUP S" HTTP/" STRING-PREFIX? IF  2DROP S" " ANSWERED $!  total EXIT  THEN
    DUP IF  ANSWERED $+!  S\" \n" ANSWERED $+!  ELSE  2DROP  THEN
    total ;

' ON-BODY RECEIVER CONSTANT BODY-CALLBACK
' ON-HEADER RECEIVER CONSTANT HEADER-CALLBACK

: RELEASE-TRANSFER ( record -- )
    {: record :}
    record CELL+ @ ?DUP IF  DUP record @ MULTI-REMOVE DROP  MULTI-CLEANUP DROP  THEN
    record @ ?DUP IF  EASY-CLEANUP  THEN
    record 2 CELLS + @ ?DUP IF  LIST-FREE  THEN
    record 3 CELLS + @ ?DUP IF  NATIVE-FREE DROP  THEN
    record 4 CELLS + @ ?DUP IF  C-FREE  THEN
    record 7 CELLS + @ ?DUP IF  CLOSE-FILE DROP  THEN
    record FREE DROP ;

: NAME-OF ( addr u -- addr2 u2 )  2DUP [CHAR] : SCAN NIP - TRIM ;

: VALUE-OF ( addr u -- addr2 u2 )  [CHAR] : SCAN DUP IF  1 /STRING  THEN  TRIM ;

: NAMED? ( flag addr1 u1 addr2 u2 -- flag addr1 u1 )
    {: flag name names line lines :}
    line lines NAME-OF name names CAPSCOMPARE 0=  flag OR  name names ;

: ASKED-FOR? ( addr u -- flag )  FALSE -ROT ASKED $@ 10 ['] NAMED? SPLIT 2DROP ;

: LISTED ( list addr u -- list )  DUP IF  LIST-ADD  ELSE  2DROP  THEN ;

: HEADERS ( record -- )
    {: record :}
    0 ASKED $@ 10 ['] LISTED SPLIT
    S" Expect:" LIST-ADD
    S" Content-Type" ASKED-FOR? 0= IF  S" Content-Type:" LIST-ADD  THEN
    DUP record 2 CELLS + !
    record @ 10023 ROT SET-POINTER DROP
    S" " ASKED $! ;

: METHOD? ( addr u -- )
    DUP 0= IF  2DROP -275 S" Requires a method such as GET or POST, not ." THROW$  THEN
    2DUP OVER + SWAP DO
        I C@ $20 OR [CHAR] a [CHAR] z 1+ WITHIN 0= IF
            -275 -ROT S" Requires a method such as GET or POST, not %s." FORMAT THROW$
        THEN
    LOOP
    2DROP ;

: URL? ( addr u -- )
    2DUP 7 MIN S" http://" CAPSCOMPARE 0= >R
    2DUP 8 MIN S" https://" CAPSCOMPARE 0= R> OR IF  2DROP EXIT  THEN
    -275 -ROT S" Requires a URL that starts with http:// or https://, not %s." FORMAT THROW$ ;

: SENDS? ( addr u n -- flag )
    0> IF  2DROP TRUE EXIT  THEN
    2DUP S" POST" COMPARE 0= >R  2DUP S" PUT" COMPARE 0= >R  S" PATCH" COMPARE 0=  R> OR R> OR ;

: SET-BODY ( addr u easy -- )
    {: easy :}
    >UTF8 easy 30120 2 PICK SET-SIZE DROP
    DUP IF  easy 10165 2SWAP SET-BYTES  ELSE  2DROP easy 10165 S" " SET-TEXT  THEN  DROP ;

VARIABLE TIMING

: TIMEOUT ( -- n )  TIMING @ EXECUTE ;

: PREPARED ( addr1 u1 addr2 u2 addr3 u3 record -- )
    {: body length url size method count record :}
    EASY-INIT DUP record !  {: easy :}
    256 NATIVE-ALLOCATE THROW  DUP record 3 CELLS + !  0 OVER NATIVE-C!
    easy 10010 ROT SET-POINTER DROP
    easy 10002 url size SET-TEXT DROP
    easy 99 1 SET-NUMBER DROP
    easy 52 1 SET-NUMBER DROP
    easy 68 50 SET-NUMBER DROP
    easy 181 3 SET-NUMBER DROP
    easy 182 3 SET-NUMBER DROP
    easy 155 TIMEOUT SET-NUMBER DROP
    easy 10018 S" ians-forth" SET-TEXT DROP
    easy 20011 BODY-CALLBACK SET-POINTER DROP
    easy 10001 record SET-POINTER DROP
    easy 20079 HEADER-CALLBACK SET-POINTER DROP
    easy 10029 record SET-POINTER DROP
    method count UPPER SAVE-MEM {: verb verbs :}
    verb verbs S" HEAD" COMPARE 0= IF
        easy 44 1 SET-NUMBER DROP
    ELSE
        verb verbs S" GET" COMPARE  length 0> OR IF  easy 10036 verb verbs SET-TEXT DROP  THEN
    THEN
    verb verbs length SENDS? IF  body length easy SET-BODY  THEN
    verb FREE DROP
    record HEADERS ;

: TRANSFERRED ( record -- n )
    {: record :}
    MULTI-INIT DUP record CELL+ !  {: multi :}
    multi record @ MULTI-ADD DROP
    BEGIN
        multi MULTI-PERFORM DROP
    WHILE
        multi 0 50 MULTI-POLL 2DROP
    REPEAT
    multi MULTI-READ NIP  DUP IF  16 + NATIVE-L@  THEN ;

: FAILED ( n addr u record -- )
    {: code url size record :}
    record 10 CELLS + @ IF  -37 record 9 CELLS + @ record 8 CELLS + @ S" Unable to write %s." FORMAT THROW$  THEN
    code 28 = IF  -292 url size TIMEOUT S" Unable to reach %s: Timed out after %d ms, which HTTP-TIMEOUT sets." FORMAT THROW$  THEN
    code 1 = code 3 = OR IF  -275  ELSE  -274  THEN
    url size code record 3 CELLS + @ ERROR-TEXT S" Unable to reach %s: %s." FORMAT THROW$ ;

: STATUS ( record -- n )  @ $200002 GET-NUMBER DROP ;

: TEXT-OF ( record -- addr u )
    {: record :}
    record 4 CELLS + @ record 5 CELLS + @ {: bytes many :}
    bytes 0= IF  1 ALLOCATE THROW 0 EXIT  THEN
    0 bytes many + NATIVE-C!
    bytes 0 many C-FIND 0= IF
        bytes NATIVE>STRING  DUP 1 MAX ALLOCATE THROW  SWAP  2DUP 2>R MOVE  2R> EXIT
    THEN
    bytes many NATIVE>BYTES S>FILE {: file :}
    file UTF8 OPEN-TEXT THROW {: layer :}
    layer SLURP-FID  layer CLOSE-FILE DROP  file CLOSE-FILE DROP ;

: SEND-REQUEST ( addr1 u1 addr2 u2 addr3 u3 record -- n )
    {: body length url size method count record :}
    record ['] RELEASE-TRANSFER EXECUTE-LATER DROP
    S" " ANSWERED $!
    url size URL?  method count METHOD?
    body length url size method count record PREPARED
    record TRANSFERRED ?DUP IF  url size record FAILED  THEN
    record STATUS ;

: KEPT ( addr u -- addr2 u2 )  SAVE-MEM OVER FREE-LATER DROP ;

: REQUESTED ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )
    KEPT 2>R KEPT 2>R KEPT 2R> 2R>
    RECORD {: record :}
    record SEND-REQUEST  record TEXT-OF  ROT ;

: REQUEST ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )  ['] REQUESTED SCOPE-EXECUTE ;

: SAVING ( addr1 u1 addr2 u2 -- n )
    KEPT 2SWAP KEPT 2SWAP
    RECORD {: url size file count record :}
    count record 8 CELLS + !  file record 9 CELLS + !
    S" " url size S" GET" record SEND-REQUEST
    record 7 CELLS + @ 0= IF
        file count W/O BIN CREATE-FILE IF  DROP -37 file count S" Unable to write %s." FORMAT THROW$  THEN
        record 7 CELLS + !
    THEN ;

: ADD-ANSWER ( addr1 u1 addr2 u2 -- addr1 u1 )
    {: name names line lines :}
    line lines NAME-OF name names CAPSCOMPARE 0= IF
        LOOKED $@ NIP IF  S" , " LOOKED $+!  THEN
        line lines VALUE-OF LOOKED $+!
    THEN
    name names ;

: TOKEN? ( char -- flag )
    DUP [CHAR] 0 [CHAR] 9 1+ WITHIN  OVER $20 OR [CHAR] a [CHAR] z 1+ WITHIN OR
    SWAP S" !#$%&'*+-.^_`|~" ROT SCAN NIP 0<> OR ;

: HEADER-BAD? ( addr u -- flag )
    2DUP [CHAR] : SCAN NIP 0= IF  2DROP TRUE EXIT  THEN
    2DUP NAME-OF DUP 0= IF  2DROP 2DROP TRUE EXIT  THEN
    FALSE -ROT OVER + SWAP ?DO  I C@ TOKEN? 0= OR  LOOP
    -ROT 2DUP 10 SCAN NIP >R  2DUP 13 SCAN NIP >R  0 SCAN NIP  R> OR R> OR OR ;

: HEADER? ( addr u -- )
    2DUP HEADER-BAD? IF  -275 -ROT S" Requires a header written as Name: value, not %s." FORMAT THROW$  THEN
    2DROP ;

: ACCEPTING ( server -- fileid )
    SERVER-RECORD {: record :}
    BEGIN
        record @ ACCEPT-FD DUP 0<
    WHILE
        DROP ERRNO DUP EAGAIN = SWAP EINTR = OR 0= IF  -274 ERRNO STRERROR S" Unable to accept a connection: %s." FORMAT THROW$  THEN
        record AWAIT-CONNECTION
    REPEAT
    ACCEPTED ;

: VISITED ( fileid xt -- n )  CATCH DUP IF  NIP  THEN ;

: SERVING ( server xt -- )
    {: server visit :}
    BEGIN
        server ['] ACCEPTING CATCH ?DUP IF  NIP server CLOSE-FILE DROP THROW  THEN
        DUP visit VISITED  SWAP CLOSE-FILE DROP
        ?DUP IF  server CLOSE-FILE DROP THROW  THEN
    AGAIN ;

PUBLIC

[DEFINED] NET [IF]  PACKAGE CURL-PARTS  [ELSE]  PACKAGE NET  [THEN]

100000 VALUE HTTP-TIMEOUT
' HTTP-TIMEOUT TIMING !

: HTTP-REQUEST ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )  REQUEST ;

: HTTP-GET ( addr1 u1 -- addr2 u2 n )  S" " 2SWAP S" GET" REQUEST ;

: HTTP-DELETE ( addr1 u1 -- addr2 u2 n )  S" " 2SWAP S" DELETE" REQUEST ;

: HTTP-POST ( addr1 u1 addr2 u2 -- addr3 u3 n )  S" POST" REQUEST ;

: HTTP-PUT ( addr1 u1 addr2 u2 -- addr3 u3 n )  S" PUT" REQUEST ;

: HTTP-PATCH ( addr1 u1 addr2 u2 -- addr3 u3 n )  S" PATCH" REQUEST ;

: HTTP-SAVE ( addr1 u1 addr2 u2 -- n )  ['] SAVING SCOPE-EXECUTE ;

: HTTP-HEADER ( addr u -- )  2DUP HEADER? 2DUP NAME-OF ASKED $+!  S" : " ASKED $+!  VALUE-OF ASKED $+!  S\" \n" ASKED $+! ;

: HTTP-HEADER@ ( addr1 u1 -- addr2 u2 )  S" " LOOKED $!  ANSWERED $@ 10 ['] ADD-ANSWER SPLIT 2DROP  LOOKED $@ ;

: OPEN-SOCKET ( addr u n -- fileid )  DUP PORT?  ['] DIAL SCOPE-EXECUTE  DUP SOCKET-OF CONNECTED ;

: CLOSE-SOCKET ( fileid -- )  CLOSE-FILE IF  -62 S" Requires an open connection." THROW$  THEN ;

: READ-SOCKET ( fileid addr u1 -- addr u2 )
    ROT >R OVER SWAP R> READ-FILE IF  2DROP -37 S" Unable to read from the connection." THROW$  THEN ;

: WRITE-SOCKET ( addr u fileid -- )
    DUP >R WRITE-FILE R> FLUSH-FILE OR IF  -37 S" Unable to write to the connection." THROW$  THEN ;

: CREATE-SERVER ( n -- server )  DUP PORT?  BOUND LISTENED ;

: LISTEN ( server n -- )  SWAP SERVER-RECORD @ SWAP 1 MAX LISTEN-FD DROP ;

: ACCEPT-SOCKET ( server -- fileid )  ACCEPTING ;

: CLOSE-SERVER ( server -- )  DUP SERVER-RECORD DROP  CLOSE-FILE DROP ;

: SERVE ( n xt -- )
    DUP ['] >BODY CATCH DUP -256 = IF  THROW  THEN  2DROP
    SWAP CREATE-SERVER SWAP SERVING ;

: HOSTNAME ( -- addr u )  256 [: DUP 256 HOST-NAME DROP NATIVE>STRING ;] NATIVE-ALLOCATE-EXECUTE ;

: CURL-VERSION ( -- addr u )  CURL-VERSION ;

END-PACKAGE

END-PACKAGE

\ HTTP requests: HTTP-GET and the other words that talk to web servers, over libcurl on Linux and macOS and WinHTTP on Windows, which REQUIRE net adds to the NET word list.
\ Exports: HTTP-TIMEOUT HTTP-GET HTTP-POST HTTP-PUT HTTP-PATCH HTTP-DELETE HTTP-REQUEST HTTP-SAVE HTTP-HEADER HTTP-HEADER@
\ Word list: NET

PACKAGE NET-PARTS

S" PLATFORM" ENVIRONMENT? DROP  2DUP S" win-" STRING-PREFIX? CONSTANT WINDOWS  S" osx-" STRING-PREFIX? CONSTANT MACOS

65536 CONSTANT ROOM

C-LIBRARY net-memory
C-FUNCTION C-REALLOC realloc a u -- a
C-FUNCTION C-FREE free a -- void
C-FUNCTION C-COPY memcpy a a u -- a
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
END-STRUCTURE

1 CELLS +USER ADDED
1 CELLS +USER SENT
1 CELLS +USER ASKED
1 CELLS +USER ANSWERED
1 CELLS +USER LOOKED
ADDED CATCH-RESTORES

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
\G The time counts from the start of the request to the end of what the server sends, so it includes downloading a file with HTTP-SAVE.
\G Ctrl+C stops a request whatever HTTP-TIMEOUT is.
\G On Windows, where WinHTTP waits in calls that can't be stopped partway, Ctrl+C, TIMEOUT-EXECUTE and KILL stop a request once the call it's in returns, and HTTP-TIMEOUT limits how long that can be.
\G
\G HTTP-TIMEOUT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-GET, HTTP-SAVE, CATCH

PRIVATE

: KEPT ( addr u -- addr2 u2 )  SAVE-MEM OVER FREE-LATER DROP ;

: FIRST-LINES ( addr u n -- addr u2 )
    >R OVER SWAP R>
    0 ?DO  10 SCAN DUP IF  1 /STRING  THEN  LOOP
    DROP OVER - ;

: LINE-COUNT ( addr u -- n )  0 -ROT  OVER + SWAP ?DO  I C@ 10 = -  LOOP ;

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

: NAME-OF ( addr u -- addr2 u2 )  2DUP [CHAR] : SCAN NIP - TRIM ;

: VALUE-OF ( addr u -- addr2 u2 )  [CHAR] : SCAN DUP IF  1 /STRING  THEN  TRIM ;

: TOKEN? ( char -- flag )
    DUP [CHAR] 0 [CHAR] 9 1+ WITHIN  OVER $20 OR [CHAR] a [CHAR] z 1+ WITHIN OR
    SWAP S" !#$%&'*+-.^_`|~" ROT SCAN NIP 0<> OR ;

: NAME-BAD? ( addr u -- flag )
    DUP 0= IF  2DROP TRUE EXIT  THEN
    FALSE -ROT  OVER + SWAP ?DO  I C@ TOKEN? 0= OR  LOOP ;

: BREAKS? ( addr u -- flag )
    2DUP 10 SCAN NIP >R  2DUP 13 SCAN NIP >R  0 SCAN NIP  R> OR R> OR 0<> ;

: NAMED? ( flag addr1 u1 addr2 u2 -- flag addr1 u1 )
    {: flag name names line lines :}
    line lines NAME-OF name names CAPSCOMPARE 0=  flag OR  name names ;

: ASKED-FOR? ( addr u record -- flag )
    >R FALSE -ROT  R> DUP EXTRA @ SWAP #EXTRA @  10 ['] NAMED? SPLIT  2DROP ;

: ANSWER-LINE ( addr u -- )
    BEGIN  DUP  WHILE  2DUP 1- CHARS + C@ BL 1+ <  WHILE  1-  REPEAT  THEN
    2DUP S" HTTP/" STRING-PREFIX? IF  2DROP ANSWERED $FREE EXIT  THEN
    DUP 0= IF  2DROP EXIT  THEN
    ANSWERED $+!  S\" \n" ANSWERED $+! ;

: ADD-ANSWER ( addr1 u1 addr2 u2 -- addr1 u1 )
    {: name names line lines :}
    line lines NAME-OF name names CAPSCOMPARE 0= IF
        LOOKED $@ NIP IF  S" , " LOOKED $+!  THEN
        line lines VALUE-OF LOOKED $+!
    THEN
    name names ;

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

: HEADER? ( addr u -- )
    2DUP [CHAR] : SCAN NIP 0=  >R  2DUP NAME-OF NAME-BAD?  >R  2DUP BREAKS?  R> OR R> OR IF
        -275 -ROT S" Requires a header written as Name: value, not %s." FORMAT THROW$
    THEN
    2DROP ;

: SENDS? ( record -- flag )
    DUP #PAYLOAD @ 0> IF  DROP TRUE EXIT  THEN
    DUP VERB @ SWAP #VERB @
    2DUP S" POST" COMPARE 0= >R  2DUP S" PUT" COMPARE 0= >R  S" PATCH" COMPARE 0=  R> OR R> OR ;

: VERB? ( addr u record -- flag )  DUP VERB @ SWAP #VERB @ COMPARE 0= ;

: GROWN ( u record -- )
    {: more record :}
    record FILLED @ more + 1+  DUP record CAPACITY @ > IF
        record CAPACITY @ 2* MAX ROOM MAX
        record RECEIVED @ OVER C-REALLOC
        DUP 0= IF  -59 THROW  THEN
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
    record OPENED-FILE {: file :}
    from count NATIVE>BYTES file WRITE-FILE IF  record UNWRITTEN  THEN ;

: KEEP-CHUNK ( a u record -- )
    {: from count record :}
    count record GROWN
    record RECEIVED @ record FILLED @ +  from count C-COPY DROP
    count record FILLED +! ;

: CHUNK ( a u record -- )  DUP DESTINATION @ IF  SAVE-CHUNK  ELSE  KEEP-CHUNK  THEN ;

: SAVED-FILE ( record -- )
    {: record :}
    record OPENED-FILE CLOSE-FILE  0 record SAVING !
    IF  record UNWRITTEN  THEN ;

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

: TRIMMED ( addr u1 -- addr u2 )
    BEGIN  DUP  WHILE
        2DUP 1- CHARS + C@  DUP [CHAR] . =  SWAP BL 1+ < OR
    WHILE  1-  REPEAT  THEN ;

: TIMED-OUT ( record -- )
    -292 SWAP DUP TARGET @ SWAP #TARGET @ HTTP-TIMEOUT
    S" Unable to reach %s: Timed out after %d ms, which HTTP-TIMEOUT sets." FORMAT THROW$ ;

: UNREACHED ( n1 addr u record -- )  DUP TARGET @ SWAP #TARGET @ 2SWAP TRIMMED S" Unable to reach %s: %s." FORMAT THROW$ ;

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
    C-FUNCTION WIN-RECEIVE WinHttpReceiveResponse n 0 -- int
    STDCALL
    BLOCKING
    C-FUNCTION WIN-QUERY WinHttpQueryHeaders n uint 0 a a 0 -- int
    STDCALL
    C-FUNCTION WIN-READ WinHttpReadData n a uint *uint -- int
    STDCALL
    BLOCKING
    C-FUNCTION WIN-CLOSE WinHttpCloseHandle n -- int
    STDCALL
    C-FUNCTION MODULE GetModuleHandleW ws -- n
    STDCALL
    C-FUNCTION FORMATMESSAGE FormatMessageW uint n uint uint a uint 0 -- uint
    STDCALL
    END-C-LIBRARY

    4 CONSTANT AUTOMATIC-PROXY
    $800000 CONSTANT FLAG-SECURE
    19 CONSTANT QUERY-STATUS
    22 CONSTANT QUERY-RAW-HEADERS
    $20000000 CONSTANT QUERY-NUMBER
    $20000000 CONSTANT ADD-HEADER
    63 CONSTANT OPTION-DISABLE-FEATURE
    89 CONSTANT OPTION-REDIRECTS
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
        code WINHTTP-INVALID-URL =  code WINHTTP-UNRECOGNIZED-SCHEME = OR IF  -275  ELSE  -274  THEN
        code REASON record UNREACHED ;

    : SESSION ( record -- n )
        OPENED-SESSION @ ?DUP IF  NIP EXIT  THEN
        AUTOMATIC-PROXY 0 WIN-OPEN  ?DUP 0= IF  0 0 WIN-OPEN  THEN
        ?DUP 0= IF  FAILED  THEN
        NIP DUP OPENED-SESSION ! ;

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
        OVER C@ [CHAR] [ = IF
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
        record TARGET @ record #TARGET @
        2DUP 5 MIN S" https" CAPSCOMPARE 0= DUP record SECURE !
        IF  443 8  ELSE  80 7  THEN  >R record PORT !  R> /STRING
        2DUP [CHAR] # SCAN NIP -
        2DUP  BEGIN  DUP  WHILE  OVER C@ DUP [CHAR] / = SWAP [CHAR] ? = OR 0=  WHILE  1 /STRING  REPEAT  THEN
        {: start total rest rests :}
        start total rests - record AUTHORITY
        rests 0= IF  S" /" EXIT  THEN
        rest C@ [CHAR] ? = IF  rest rests S" /%s" FORMAT EXIT  THEN
        rest rests ;

    : SET-NUMBER ( handle n1 n2 record -- )
        {: handle option value record :}
        value record SCRATCH @ NATIVE-L!
        handle option record SCRATCH @ 4 WIN-OPTION DROP ;

    : LIMITED ( record -- )
        {: record :}
        record DEADLINE @ IF
            record DEADLINE @ COUNTER -  DUP 0> 0= IF  DROP record TIMED-OUT  THEN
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
        HTTP-TIMEOUT IF  COUNTER HTTP-TIMEOUT + record DEADLINE !  THEN
        16 NATIVE-ALLOCATE THROW record SCRATCH !
        record SESSION record HOST @ record #HOST @ record PORT @ 0 WIN-CONNECT
        ?DUP 0= IF  record FAILED  THEN
        record CONNECTION !
        record CONNECTION @ record VERB @ record #VERB @ path paths record SECURE @ IF  FLAG-SECURE  ELSE  0  THEN WIN-REQUEST
        ?DUP 0= IF  record FAILED  THEN
        record HANDLE !
        record HANDLE @ OPTION-DISABLE-FEATURE DISABLE-COOKIES record SET-NUMBER
        record HANDLE @ OPTION-REDIRECTS 50 record SET-NUMBER
        record  record EXTRA @ record #EXTRA @  10 ['] ADD-LINE SPLIT  DROP
        S" User-Agent" record ASKED-FOR? 0= IF  record S" User-Agent: ians-forth" ADD-LINE DROP  THEN
        record HANDLE @ record SPOKEN $@ -1 ADD-HEADER WIN-ADD-HEADERS 0= IF  record FAILED  THEN
        record SENDS? IF
            record PAYLOAD @ record #PAYLOAD @ ENCODED {: body bodies :}
            bodies IF
                0 bodies C-REALLOC  DUP 0= IF  -59 THROW  THEN  record RECEIVED !
                body record RECEIVED @ bodies >NATIVE
            THEN
            bodies
        ELSE
            0
        THEN
        record #PAYLOAD ! ;

    : SENT-REQUEST ( record -- )
        {: record :}
        record LIMITED
        record HANDLE @ 0 record RECEIVED @ record #PAYLOAD @ DUP 0 WIN-SEND 0= IF  record FAILED  THEN
        record LIMITED
        record HANDLE @ WIN-RECEIVE 0= IF  record FAILED  THEN
        record RECEIVED @ C-FREE  0 record RECEIVED ! ;

    : NATIVE-FREED ( a -- )  NATIVE-FREE DROP ;

    : QUERIED ( record -- )
        {: record :}
        4 record SCRATCH @ 8 + NATIVE-L!
        record HANDLE @ QUERY-STATUS QUERY-NUMBER OR record SCRATCH @ DUP 8 + WIN-QUERY 0= IF  record FAILED  THEN
        record SCRATCH @ NATIVE-L@ record FILLED !
        0 record SCRATCH @ 8 + NATIVE-L!
        record HANDLE @ QUERY-RAW-HEADERS 0 record SCRATCH @ 8 + WIN-QUERY DROP
        ERRNO INSUFFICIENT-BUFFER <> IF  record FAILED  THEN
        record SCRATCH @ 8 + NATIVE-L@ {: size :}
        size 2 + NATIVE-ALLOCATE THROW {: block :}
        block ['] NATIVE-FREED EXECUTE-LATER DROP
        record HANDLE @ QUERY-RAW-HEADERS block record SCRATCH @ 8 + WIN-QUERY 0= IF  record FAILED  THEN
        block record SCRATCH @ 8 + NATIVE-L@ NATIVE>BYTES UTF16> 10 ['] ANSWER-LINE SPLIT ;

    : READ-ALL ( record -- )
        {: record :}
        BEGIN
            record LIMITED
            record DESTINATION @ IF
                record HANDLE @ record RECEIVED @ ROOM WIN-READ
            ELSE
                ROOM record GROWN
                record HANDLE @  record RECEIVED @ record FILLED @ +  record CAPACITY @ record FILLED @ - 1-  WIN-READ
            THEN
            0= IF  DROP record FAILED  THEN
            ?DUP
        WHILE
            record DESTINATION @ IF  record RECEIVED @ SWAP record SAVE-CHUNK  ELSE  record FILLED +!  THEN
        REPEAT ;

    : PERFORMED ( record -- n )
        {: record :}
        record SPLIT-URL record PREPARED
        record SENT-REQUEST
        record QUERIED
        record FILLED @  0 record FILLED !  {: status :}
        record DESTINATION @ IF  ROOM record GROWN  THEN
        record READ-ALL
        status ;

    : RELEASED ( record -- )
        {: record :}
        record HANDLE @ ?DUP IF  WIN-CLOSE DROP  THEN
        record CONNECTION @ ?DUP IF  WIN-CLOSE DROP  THEN
        record SCRATCH @ ?DUP IF  NATIVE-FREE DROP  THEN
        record SPOKEN $FREE ;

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

    C-CALLBACK RECEIVER a u u a -- u

    10001 CONSTANT OPT-WRITEDATA
    10002 CONSTANT OPT-URL
    10010 CONSTANT OPT-ERRORBUFFER
    10018 CONSTANT OPT-USERAGENT
    10023 CONSTANT OPT-HTTPHEADER
    10029 CONSTANT OPT-HEADERDATA
    10036 CONSTANT OPT-CUSTOMREQUEST
    10165 CONSTANT OPT-COPYPOSTFIELDS
    20011 CONSTANT OPT-WRITEFUNCTION
    20079 CONSTANT OPT-HEADERFUNCTION
    30120 CONSTANT OPT-POSTFIELDSIZE
    44 CONSTANT OPT-NOBODY
    52 CONSTANT OPT-FOLLOWLOCATION
    68 CONSTANT OPT-MAXREDIRS
    99 CONSTANT OPT-NOSIGNAL
    155 CONSTANT OPT-TIMEOUT
    181 CONSTANT OPT-PROTOCOLS
    182 CONSTANT OPT-REDIRECTS
    $200002 CONSTANT INFO-STATUS
    1 CONSTANT CURL-UNSUPPORTED
    3 CONSTANT CURL-MALFORMED
    28 CONSTANT CURL-TIMED-OUT

    VARIABLE STARTED

    : RECEIVED-PART ( a u1 u2 record -- u3 )
        >R * TUCK R> ?DUP IF  CHUNK  ELSE  NATIVE>BYTES ANSWER-LINE  THEN ;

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

    : PREPARED ( record -- )
        {: record :}
        STARTED @ 0= IF  3 CURL-INIT DROP  TRUE STARTED !  THEN
        EASY-INIT DUP 0= IF  -59 THROW  THEN
        DUP record HANDLE !  {: easy :}
        256 NATIVE-ALLOCATE THROW  DUP record SCRATCH !  0 OVER NATIVE-C!
        easy OPT-ERRORBUFFER ROT SET-POINTER DROP
        easy OPT-URL record TARGET @ record #TARGET @ SET-TEXT DROP
        easy OPT-NOSIGNAL 1 SET-NUMBER DROP
        easy OPT-FOLLOWLOCATION 1 SET-NUMBER DROP
        easy OPT-MAXREDIRS 50 SET-NUMBER DROP
        easy OPT-PROTOCOLS 3 SET-NUMBER DROP
        easy OPT-REDIRECTS 3 SET-NUMBER DROP
        easy OPT-TIMEOUT HTTP-TIMEOUT SET-NUMBER DROP
        easy OPT-USERAGENT S" ians-forth" SET-TEXT DROP
        ['] RECEIVED-PART RECEIVER {: receiver :}
        easy OPT-WRITEFUNCTION receiver SET-POINTER DROP
        easy OPT-WRITEDATA record SET-POINTER DROP
        easy OPT-HEADERFUNCTION receiver SET-POINTER DROP
        easy OPT-HEADERDATA 0 SET-POINTER DROP
        S" HEAD" record VERB? IF
            easy OPT-NOBODY 1 SET-NUMBER DROP
        ELSE
            S" GET" record VERB? record #PAYLOAD @ 0= AND  S" POST" record VERB? OR 0= IF
                easy OPT-CUSTOMREQUEST record VERB @ record #VERB @ SET-TEXT DROP
            THEN
        THEN
        record SENDS? IF  record BODY  THEN
        record HEADERS ;

    : TRANSFERRED ( record -- n )
        {: record :}
        MULTI-INIT DUP 0= IF  -59 THROW  THEN
        DUP record CONNECTION !  {: multi :}
        multi record HANDLE @ MULTI-ADD DROP
        BEGIN
            multi MULTI-PERFORM DROP
        WHILE
            multi 0 50 MULTI-POLL 2DROP
        REPEAT
        multi MULTI-READ NIP  DUP IF  16 + NATIVE-L@  THEN ;

    : FAILED ( n record -- )
        {: code record :}
        code CURL-TIMED-OUT = IF  record TIMED-OUT  THEN
        code CURL-UNSUPPORTED =  code CURL-MALFORMED = OR IF  -275  ELSE  -274  THEN
        record SCRATCH @ DUP NATIVE-C@ IF  NATIVE>STRING  ELSE  DROP code EASY-ERROR  THEN
        record UNREACHED ;

    : PERFORMED ( record -- n )
        {: record :}
        record PREPARED
        record TRANSFERRED ?DUP IF  record FAILED  THEN
        record HANDLE @ INFO-STATUS GET-NUMBER DROP ;

    : RELEASED ( record -- )
        {: record :}
        record CONNECTION @ ?DUP IF  DUP record HANDLE @ MULTI-REMOVE DROP  MULTI-CLEANUP DROP  THEN
        record HANDLE @ ?DUP IF  EASY-CLEANUP  THEN
        record LISTED @ ?DUP IF  LIST-FREE  THEN
        record SCRATCH @ ?DUP IF  NATIVE-FREE DROP  THEN ;

[THEN]

: RELEASE ( record -- )
    DUP RELEASED
    DUP RECEIVED @ C-FREE
    DUP SAVING @ ?DUP IF  CLOSE-FILE DROP  THEN
    FREE DROP ;

: RECORD ( -- record )
    TRANSFER ALLOCATE THROW  DUP TRANSFER ERASE
    DUP ['] RELEASE EXECUTE-LATER DROP ;

: ASKING ( addr1 u1 addr2 u2 addr3 u3 record -- )
    {: body bodies url urls method methods record :}
    TAKEN record #EXTRA ! record EXTRA !
    ANSWERED $FREE
    url urls URL?  method methods METHOD?
    url urls record #TARGET ! record TARGET !
    method methods UPPER KEPT record #VERB ! record VERB !
    body bodies record #PAYLOAD ! record PAYLOAD ! ;

: REQUESTED ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )
    KEPT 2>R KEPT 2>R KEPT 2R> 2R>
    RECORD {: record :}
    record ASKING
    record PERFORMED
    record TEXT-OF ROT ;

: SAVED ( addr1 u1 addr2 u2 -- n )
    KEPT 2SWAP KEPT 2SWAP
    RECORD {: record :}
    record #DESTINATION ! record DESTINATION !
    S" " 2SWAP S" GET" record ASKING
    record PERFORMED
    record SAVED-FILE ;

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
\G It follows redirects, and HTTP-HEADER adds headers to the request.
\G It throws exception -274 if it can't reach the server, -292 if the server doesn't answer within HTTP-TIMEOUT, and -275 if the URL isn't right.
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
\G It throws exception -274 if it can't reach the server, and -275 if the URL isn't right.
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
\G It throws exception -274 if it can't reach the server, and -275 if the URL isn't right.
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
\G It throws exception -274 if it can't reach the server, and -275 if the URL isn't right.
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
\G It throws exception -274 if it can't reach the server, and -275 if the URL isn't right.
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
\G It throws exception -274 if it can't reach the server, and -275 if the URL isn't right or the method has characters other than letters in it.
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
\G It replaces anything that was in the file, and writes what the server sent whatever the status, so check that it's 200 before you use the file.
\G HTTP-TIMEOUT limits the whole download, so make it 0 for a file that takes longer than that.
\G It throws exception -274 if it can't reach the server, -275 if the URL isn't right, and -37 if it can't write the file.
\G
\G Under FILE-SYSTEM-EXECUTE, it saves the file to that file system instead of the disk, as CREATE-FILE does.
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
\G Each task reads the answer to its own last request.
\G
\G HTTP-HEADER@ isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HTTP-HEADER, HTTP-GET, HTTP-REQUEST

END-PACKAGE

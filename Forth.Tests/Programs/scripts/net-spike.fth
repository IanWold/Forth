REQUIRE net

: CHECK ( flag addr u -- )
    ROT 0= IF  1 -ROT S" Failed: %s." FORMAT THROW$  THEN
    ." ok: " TYPE CR ;

ALSO NET-PARTS

." libcurl: " CURL-VERSION TYPE CR

EASY-INIT CONSTANT EASY
EASY 10002 S" http://localhost:8765/hello" SET-TEXT 0= S" curl_easy_setopt with a string through va" CHECK
EASY 155 5000 SET-NUMBER 0= S" curl_easy_setopt with a long through va" CHECK
EASY 99999 1 SET-NUMBER 48 = S" curl_easy_setopt refusing an unknown option with 48" CHECK
EASY $100001 GET-NUMBER 0= SWAP NATIVE>STRING S" http://localhost:8765/hello" COMPARE 0= AND S" curl_easy_getinfo giving the URL back through a pointer after va" CHECK
EASY EASY-CLEANUP

PREVIOUS
[DEFINED] CURL-PARTS [IF]  ALSO CURL-PARTS  [ELSE]  ALSO NET  [THEN]

: FETCHED? ( -- flag )
    S" http://localhost:8765/hello" HTTP-GET 200 =
    >R 2DUP S" Hello, world!" COMPARE 0= R> AND
    -ROT DROP FREE THROW ;

FETCHED? S" HTTP-GET of the local server's /hello, waiting in curl_multi_poll" CHECK

8796 CREATE-SERVER CONSTANT SERVER
S" localhost" 8796 OPEN-SOCKET CONSTANT CALLER
SERVER ACCEPT-SOCKET CONSTANT ANSWERER
S" Hello" CALLER WRITE-LINE THROW
PAD 80 ANSWERER READ-LINE THROW DROP  PAD SWAP S" Hello" COMPARE 0= S" OPEN-SOCKET through CONNECT_ONLY to a server on the C library's sockets" CHECK
CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

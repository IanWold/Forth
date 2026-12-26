\ Output: 500 Internal Server Error
\ Output: 200 Still serving
\ Error: serve-error.fth:13:34: error: GET /broken: /: Division by zero. [-10]
\ Error:   at ROUTE (serve-error.fth:9:49)
\ Error:   in task ROUTE
REQUIRE net
ALSO NET
: ROUTE ( -- )
    REQUEST-PATH S" /broken" COMPARE 0= IF  1 0 / DROP  THEN
    S" Still serving" 200 RESPOND ;
: OPEN-SITE ( -- )  8833 ['] ROUTE HTTP-SERVE ;
TASK SITE  SITE CONSTRUCT  ' OPEN-SITE SITE START-TASK  PAUSE
S" http://localhost:8833/broken" HTTP-GET . TYPE CR
S" http://localhost:8833/hello" HTTP-GET . TYPE CR
SITE KILL

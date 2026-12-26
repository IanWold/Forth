\ Output: 500 Internal Server Error
\ Output: 200 Still serving
\ Error: serve-error.fth:15:22: error: GET /broken: /: Division by zero. [-10]
\ Error:   at ROUTE (serve-error.fth:9:49)
\ Error:   in task ROUTE
REQUIRE net
ALSO NET
: ROUTE ( -- )
    REQUEST-PATH S" /broken" COMPARE 0= IF  1 0 / DROP  THEN
    S" Still serving" 200 RESPOND ;
0 CREATE-SERVER VALUE LISTENER
: OPEN-SITE ( -- )  LISTENER ['] ROUTE HTTP-SERVE-ON ;
: SITE-URL ( addr u -- addr2 u2 )  LISTENER SERVER-PORT -ROT S" http://localhost:%d%s" FORMAT ;
TASK SITE  SITE CONSTRUCT  ' OPEN-SITE SITE START-TASK
S" /broken" SITE-URL HTTP-GET . TYPE CR
S" /hello" SITE-URL HTTP-GET . TYPE CR
LISTENER CLOSE-SERVER  SITE JOIN

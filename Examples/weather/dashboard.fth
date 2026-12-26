REQUIRE recorder.fth
ALSO JSON

1 CELLS +USER JSON-OUT
600 CONSTANT CHART-WIDTH
200 CONSTANT CHART-HEIGHT

: LATEST ( site -- n1 n2 flag )
    SITE.RECENT @  DUP @ 0= IF  DROP 0 0 FALSE EXIT  THEN
    DUP @ 2 - OVER NTH @  SWAP DUP @ 1- SWAP NTH @  TRUE ;

: JSON-READING ( n1 n2 -- )
    JSON-OUT JSON{
    S" time" JSON-OUT JSON-KEY  SWAP S" " TIME>S JSON-OUT JSON$
    S" humidity" JSON-OUT JSON-KEY  JSON-OUT JSON#
    JSON-OUT }JSON ;

: JSON-SITE ( site -- )
    JSON-OUT JSON{
    S" name" JSON-OUT JSON-KEY  DUP SITE.NAME 2@ JSON-OUT JSON$
    S" latest" JSON-OUT JSON-KEY  DUP LATEST IF  JSON-READING  ELSE  2DROP S" null" JSON-OUT JSON-TEXT  THEN
    S" recent" JSON-OUT JSON-KEY  JSON-OUT JSON[
    SITE.RECENT @  DUP @ 0 ?DO  I OVER NTH @  I 1+ 2 PICK NTH @  JSON-READING  2 +LOOP  DROP
    JSON-OUT ]JSON
    JSON-OUT }JSON ;

: WRITE-STATIONS-JSON ( sites fileid -- )
    JSON-OUT $FREE
    JSON-OUT JSON{  S" stations" JSON-OUT JSON-KEY  JSON-OUT JSON[
    SWAP ['] JSON-SITE EACH-SITE
    JSON-OUT ]JSON  JSON-OUT }JSON
    JSON-OUT SWAP WRITE-JSON  JSON-OUT $FREE  THROW ;

: .LATEST ( site -- )
    LATEST 0= IF  2DROP ." No readings yet"  EXIT  THEN
    0 .R ." % at "  S" %R UTC on %F" TIME>S TYPE ;

: .POINTS ( site -- )
    SITE.RECENT @  DUP @ 2/  {: recent n :}
    n 0 ?DO
        I CHART-WIDTH *  n 1- 1 MAX /  0 .R  [CHAR] , EMIT
        CHART-HEIGHT  I 2* 1+ recent NTH @ CHART-HEIGHT * 100 /  -  0 .R
        I 1+ n < IF  SPACE  THEN
    LOOP ;

: PAGE-FILE-DEFAULT ( -- addr u )  S" templates/page.html" ;
PAGE-FILE-DEFAULT 2VALUE PAGE-FILE
0 VALUE PAGE-TEMPLATE

: LOAD-TEMPLATES ( -- )  TRUE TO HTML-ESCAPE  PAGE-FILE PROGRAM-PATH TEMPLATE-FILE TO PAGE-TEMPLATE  FALSE TO HTML-ESCAPE ;

: WRITE-PAGE ( sites fileid -- )  >R PAGE-TEMPLATE R> OUTFILE-EXECUTE ;

PREVIOUS
ALSO NET

0 VALUE SHOWING
1 CELLS +USER ANSWER-TEXT

: ANSWERED ( n -- )
    REQUEST-METHOD S" method" LOG-FIELD  REQUEST-PATH S" path" LOG-FIELD  S" status" LOG-FIELD#
    S" Answered" LOG-INFO ;

: ANSWER ( xt addr u -- )
    RESPONSE-HEADER  {: xt :}
    ANSWER-TEXT DUP ['] $FREE EXECUTE-LATER DROP  $>FILE  DUP CLOSE-LATER DROP
    SHOWING SWAP xt EXECUTE
    200 ANSWERED  ANSWER-TEXT $@ 200 RESPOND ;

: PATH? ( addr u -- flag )  REQUEST-PATH COMPARE 0= ;

: DASHBOARD ( -- )
    S" /" PATH? IF  ['] WRITE-PAGE S" Content-Type: text/html; charset=utf-8" ANSWER  EXIT  THEN
    S" /readings.json" PATH? IF  ['] WRITE-STATIONS-JSON S" Content-Type: application/json" ANSWER  EXIT  THEN
    404 ANSWERED ;

: SERVE-DASHBOARD ( server -- )  ['] DASHBOARD HTTP-SERVE-ON ;

TASK WEB  WEB CONSTRUCT

: SERVED ( sites server stop -- )
    {: sites server stop :}
    server ['] CLOSE-SERVER EXECUTE-LATER DROP
    sites TO SHOWING  server 1 ['] SERVE-DASHBOARD WEB START-TASK-WITH
    server SERVER-PORT S" port" LOG-FIELD#  S" Serving" LOG-INFO
    sites stop WATCH ;

: WATCH-AND-SERVE ( sites server stop -- )  [: ['] SERVED SCOPE-EXECUTE ;] TASK-GROUP-EXECUTE ;

: OPEN-DASHBOARD ( n -- server )
    DUP ['] CREATE-SERVER CATCH ?DUP IF  NIP NIP S" Unable to serve the dashboard" THROW$  THEN  NIP ;

: SERVING ( stop n sites -- )  SWAP OPEN-DASHBOARD ROT WATCH-AND-SERVE ;

: SERVE-STATIONS ( addr u baud n stop -- )  {: addr u baud port stop :}  stop port addr u baud ['] SERVING CONNECTED ;

PREVIOUS

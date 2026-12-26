REQUIRE parse.fth
REQUIRE inputs.fth
ALSO JSON

60000 CONSTANT MAX-MS
4096 VALUE LINE-LIMIT
1000 VALUE PATH-LIMIT
100000 VALUE CLIENT-LIMIT

VARIABLE REQUESTS
VARIABLE OTHERS
VARIABLE EARLIEST
VARIABLE LATEST
VARIABLE SLOWEST
VARIABLE CROWDED
CREATE CLASSES  5 CELLS ALLOT
CREATE HOURS  24 CELLS ALLOT
0 VALUE CLIENTS
0 VALUE PATHS
0 VALUE PATH-ERRORS
0 VALUE PATH-MS
0 VALUE PATH-SLOWEST
0 VALUE TIMES

: KEPT-TABLE ( -- table )  TABLE DUP FREE-LATER DROP ;

: START-SUMMARY ( -- )
    0 REQUESTS !  0 OTHERS !  0 SLOWEST !  FALSE CROWDED !
    -1 1 RSHIFT EARLIEST !  -1 1 RSHIFT INVERT LATEST !
    CLASSES 5 CELLS ERASE  HOURS 24 CELLS ERASE
    KEPT-TABLE TO CLIENTS  KEPT-TABLE TO PATHS  KEPT-TABLE TO PATH-ERRORS  KEPT-TABLE TO PATH-MS  KEPT-TABLE TO PATH-SLOWEST
    MAX-MS 1+ CELLS ALLOCATE THROW  DUP FREE-LATER DROP  DUP MAX-MS 1+ CELLS ERASE  TO TIMES ;

: ROOM? ( addr u table u2 -- flag )  {: key len table limit :}  key len table HAS?  table #KEYS limit <  OR ;

: OTHER-PATHS ( -- addr u )  S" (other paths)" ;

: PATH-KEY ( request -- addr u )  REQUEST.PATH 2@  2DUP PATHS PATH-LIMIT ROOM? 0= IF  2DROP OTHER-PATHS  THEN ;

: COUNT-PATH ( request -- )
    DUP PATH-KEY {: request key len :}
    1 key len PATHS TABLE+!
    request REQUEST.STATUS @ 499 > NEGATE  key len PATH-ERRORS TABLE+!
    request REQUEST.MS @  key len PATH-MS TABLE+!
    key len PATH-SLOWEST TABLE@ DROP  request REQUEST.MS @ MAX  key len PATH-SLOWEST TABLE! ;

: COUNT-CLIENT ( request -- )
    REQUEST.CLIENT 2@  2DUP CLIENTS CLIENT-LIMIT ROOM? IF  1 -ROT CLIENTS TABLE+!  ELSE  2DROP TRUE CROWDED !  THEN ;

: COUNT-TIME ( n -- )  DUP SLOWEST @ MAX SLOWEST !  MAX-MS MIN CELLS TIMES +  1 SWAP +! ;

: COUNTED ( request -- )
    1 REQUESTS +!
    DUP REQUEST.TIME @  DUP EARLIEST @ MIN EARLIEST !  DUP LATEST @ MAX LATEST !
    3600 / 24 MOD CELLS HOURS +  1 SWAP +!
    DUP COUNT-CLIENT  DUP COUNT-PATH
    1 OVER REQUEST.STATUS @ 100 / 1- CELLS CLASSES +  +!
    REQUEST.MS @ COUNT-TIME ;

: TALLY ( request addr u -- request )  2 PICK -ROT PARSE-REQUEST IF  DUP COUNTED  ELSE  1 OTHERS +!  THEN ;

: SKIP-REST ( addr u fileid -- )
    {: buffer size fileid :}
    BEGIN  buffer size fileid READ-LINE THROW  0=  SWAP size <  OR  UNTIL ;

: READ-LINES ( request fileid buffer -- request )
    {: fileid buffer :}
    BEGIN  buffer LINE-LIMIT 1+ fileid READ-LINE THROW  WHILE
        DUP LINE-LIMIT > IF
            DROP  buffer LINE-LIMIT 1+ fileid SKIP-REST  1 OTHERS +!
        ELSE
            buffer SWAP TALLY
        THEN
    REPEAT  DROP ;

: TALLY-LINES ( fileid -- )
    REQUEST [: SWAP LINE-LIMIT 1+ ['] READ-LINES ALLOCATE-EXECUTE  DROP ;] ALLOCATE-EXECUTE ;

: TALLY-ALL ( fileid -- )
    ['] TALLY-LINES CATCH ?DUP IF
        NIP  REQUESTS @ OTHERS @ + 1+  S" Stopped reading at line %d." FORMAT THROW$
    THEN ;

: NTH-TIME ( u -- n )
    0  MAX-MS 1+ 0 DO
        TIMES I CELLS + @ +  2DUP < IF  2DROP I UNLOOP EXIT  THEN
    LOOP  2DROP MAX-MS ;

: PERCENTILE ( -- n ) ( F: r -- )
    REQUESTS @ 1- S>F F* 100E F/  FDUP F>S  DUP S>F F-
    DUP NTH-TIME S>F  1+ REQUESTS @ 1- MIN NTH-TIME S>F
    FOVER F-  FROT F*  F+  FROUND F>S ;

: MEAN ( n1 n2 -- n3 )  >R 2* R@ + R> 2* / ;

: .SPAN ( -- )
    ." Requests: " REQUESTS @ 0 .R
    REQUESTS @ IF  ." , from " EARLIEST @ S" " TIME>S TYPE  ."  to " LATEST @ S" " TIME>S TYPE  THEN  CR ;

: .CLIENTS ( -- )  ." Clients: "  CROWDED @ IF  ." at least "  THEN  CLIENTS #KEYS 0 .R CR ;

: .CLASSES ( -- )
    ." Statuses:"  FALSE  5 0 DO
        CLASSES I CELLS + @ ?DUP IF  SWAP IF  ." ,"  THEN  I 1+ SPACE 0 .R ." xx " 0 .R  TRUE  THEN
    LOOP  DROP CR ;

: .TIMES ( -- )
    ." Times: median " 50E PERCENTILE 0 .R  ." ms, 95th percentile " 95E PERCENTILE 0 .R  ." ms, slowest " SLOWEST @ 0 .R ." ms" CR ;

: .HOURS ( -- )  ." By hour, 00 to 23 UTC: " HOURS 24 SPARKLINE CR ;

: .PATH ( u1 addr u2 n -- u3 )
    {: rows key len count :}
    rows IF
        key len TYPE 9 EMIT  count 0 .R 9 EMIT  key len PATH-ERRORS TABLE@ DROP 0 .R 9 EMIT
        key len PATH-MS TABLE@ DROP count MEAN 0 .R 9 EMIT  key len PATH-SLOWEST TABLE@ DROP 0 .R CR
        rows 1-
    ELSE  0  THEN ;

: SORT-PATHS ( -- )  PATHS SORT-KEYS  PATHS ['] > SORT-TABLE ;

: .PATH-TABLE ( u -- )
    ." Path" 9 EMIT ." Requests" 9 EMIT ." 5xx" 9 EMIT ." Mean ms" 9 EMIT ." Slowest ms" CR
    PATHS ['] .PATH EACH-KEY  DROP ;

: .PATHS ( u -- )
    DUP 0= IF  DROP EXIT  THEN
    SORT-PATHS  ." Busiest paths:" CR  ['] .PATH-TABLE >STRING-EXECUTE  OVER >R TABULATE TYPE  R> FREE THROW ;

: .OTHERS ( -- )  OTHERS @ ?DUP IF  ." Other lines: " 0 .R CR  THEN ;

: .TEXT ( u1 u2 -- )
    SWAP .BYTES  .SPAN
    REQUESTS @ IF  .CLIENTS .CLASSES .TIMES .HOURS  DUP .PATHS  THEN  DROP
    .OTHERS ;

: WRITE-TEXT ( u1 u2 fileid -- )  ['] .TEXT SWAP OUTFILE-EXECUTE ;

: .CSV-PATH ( u1 addr u2 n -- u3 )
    {: rows key len count :}
    rows IF
        key len .QUOTED-CSV
        count  key len PATH-ERRORS TABLE@ DROP  key len PATH-MS TABLE@ DROP count MEAN  key len PATH-SLOWEST TABLE@ DROP
        S" ,%d,%d,%d,%d" FORMAT TYPE CR
        rows 1-
    ELSE  0  THEN ;

: .CSV ( u1 u2 -- )
    NIP  ." path,requests,server_errors,mean_ms,slowest_ms" CR
    SORT-PATHS  PATHS ['] .CSV-PATH EACH-KEY  DROP ;

: WRITE-CSV ( u1 u2 fileid -- )  ['] .CSV SWAP OUTFILE-EXECUTE ;

: KEYED# ( n addr u $addr -- )  DUP >R JSON-KEY  R> JSON# ;

: KEYED-TIME ( n addr u $addr -- )  DUP >R JSON-KEY  S" " TIME>S R> JSON$ ;

: JSON-PATH ( $addr u1 addr u2 n -- $addr u3 )
    {: out rows key len count :}
    rows 0= IF  out 0 EXIT  THEN
    out JSON{
    S" path" out JSON-KEY  key len out JSON$
    count S" requests" out KEYED#
    key len PATH-ERRORS TABLE@ DROP  S" server_errors" out KEYED#
    key len PATH-MS TABLE@ DROP count MEAN  S" mean_ms" out KEYED#
    key len PATH-SLOWEST TABLE@ DROP  S" slowest_ms" out KEYED#
    out }JSON
    out rows 1- ;

: JSON-REQUESTS ( u $addr -- )
    {: top out :}
    EARLIEST @ S" from" out KEYED-TIME  LATEST @ S" to" out KEYED-TIME
    CLIENTS #KEYS S" clients" out KEYED#
    S" clients_limited" out JSON-KEY  CROWDED @ out JSON-FLAG
    S" statuses" out JSON-KEY  out JSON{
    5 0 DO  CLASSES I CELLS + @ ?DUP IF  I 1+ S" %dxx" FORMAT out KEYED#  THEN  LOOP
    out }JSON
    S" times_ms" out JSON-KEY  out JSON{
    50E PERCENTILE S" median" out KEYED#  95E PERCENTILE S" p95" out KEYED#  SLOWEST @ S" slowest" out KEYED#
    out }JSON
    S" by_hour" out JSON-KEY  out JSON[  24 0 DO  HOURS I CELLS + @ out JSON#  LOOP  out ]JSON
    S" paths" out JSON-KEY  out JSON[  SORT-PATHS  out top PATHS ['] JSON-PATH EACH-KEY  2DROP  out ]JSON ;

: JSON-REPORT ( u1 u2 $addr -- )
    {: limit top out :}
    out JSON{
    BYTES-READ @ S" bytes" out KEYED#
    S" limited" out JSON-KEY  limit 0<>  BYTES-READ @ limit =  AND out JSON-FLAG
    S" sha256" out JSON-KEY  HASHED DIGEST >HEX out JSON$
    REQUESTS @ S" requests" out KEYED#
    REQUESTS @ IF  top out JSON-REQUESTS  THEN
    OTHERS @ S" other_lines" out KEYED#
    out }JSON ;

VARIABLE BUILT

: WRITE-JSON-REPORT ( u1 u2 fileid -- )  BUILT $FREE  >R BUILT JSON-REPORT  BUILT R> WRITE-JSON THROW  BUILT $FREE ;

' WRITE-TEXT VALUE PRINTER

: SUMMARIZE ( fileid1 u1 flag u2 fileid2 -- )
    {: limit checked top out :}
    limit checked OPEN-LINES  START-SUMMARY  TALLY-ALL
    limit top out PRINTER EXECUTE ;

: REPORT ( fileid1 u1 flag u2 fileid2 -- )  ['] SUMMARIZE SCOPE-EXECUTE ;

PREVIOUS

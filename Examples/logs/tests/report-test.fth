REQUIRE ../summary.fth
REQUIRE iotest

: FEW ( -- addr u )
    S\" 2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5321 12ms\n2026-12-14T09:30:04Z 192.0.2.9 GET / 304 0 3ms\n2026-12-14T09:31:10Z 192.0.2.17 GET /readings 200 5288 20ms\n2026-12-14T09:32:00Z 192.0.2.40 \\x16\\x03\\x01 - 400 0 0ms\n2026-12-14T09:33:15Z 192.0.2.9 GET /alerts 503 0 952ms\n2026-12-14T09:34:00Z 192.0.2.21 GET /favicon.ico 404 0 1ms\n2026-12-14T09:35:30Z 192.0.2.17 GET /readings/latest 200 154 4ms\n" ;
: FEW-REPORT ( -- addr u )
    S\" Bytes: 403, SHA-256 e0213f3a4b9893f40372763337cfa8707edc84b1bedaf223f86be48d90fe5b24\nRequests: 6, from 2026-12-14T09:30:00Z to 2026-12-14T09:35:30Z\nClients: 3\nStatuses: 2xx 3, 3xx 1, 4xx 1, 5xx 1\nTimes: median 8ms, 95th percentile 719ms, slowest 952ms\nBusiest paths:\n      2 /readings\n      1 /\n      1 /alerts\n      1 /favicon.ico\n      1 /readings/latest\nOther lines: 1\n" ;

VARIABLE PRINTED
: KEPT ( addr u -- addr u )  2DUP PRINTED $!  DROP FREE THROW  PRINTED $@ ;
: REPORTED ( fileid u1 flag u2 -- addr u )  ['] REPORT >STRING-EXECUTE KEPT ;
: CLOSED ( fileid -- fileid )  DUP CLOSE-LATER DROP ;
: REPORT-OF ( addr u u1 flag u2 -- addr2 u2 )  [: {: limit checked top :}  S>FILE CLOSED  limit checked top REPORTED ;] SCOPE-EXECUTE ;
: CONTAINS? ( addr1 u1 addr2 u2 -- flag )  SEARCH NIP NIP ;

TESTING REPORT

T{ FEW 0 FALSE 5 REPORT-OF FEW-REPORT COMPARE -> 0 }T
T{ FEW 0 FALSE 2 REPORT-OF S\" Busiest paths:\n      2 /readings\n      1 /\nOther lines: 1\n" STRING-SUFFIX? -> TRUE }T
T{ FEW 0 FALSE 0 REPORT-OF S" Busiest paths" CONTAINS? -> FALSE }T
T{ S" " 0 FALSE 5 REPORT-OF S\" Bytes: 0, SHA-256 e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855\nRequests: 0\n" COMPARE -> 0 }T
T{ S\" not a request\n\n" 0 FALSE 5 REPORT-OF S\" \nRequests: 0\nOther lines: 2\n" STRING-SUFFIX? -> TRUE }T

TESTING the limit

T{ FEW 137 FALSE 5 REPORT-OF S\" Bytes: 137 (the limit), SHA-256 baea30eaa67b14c60c1dba2da813749857870b9b6bc1c8e46a1fb44bc05519c4\nRequests: 2, from 2026-12-14T09:30:00Z to 2026-12-14T09:30:04Z\nClients: 2\nStatuses: 2xx 1, 3xx 1\nTimes: median 8ms, 95th percentile 12ms, slowest 12ms\nBusiest paths:\n      1 /\n      1 /readings\nOther lines: 1\n" COMPARE -> 0 }T
T{ FEW 107 FALSE 5 REPORT-OF  2DUP S" Bytes: 107 (the limit), SHA-256 6d313be00ff3aa1daf8051ab83bb9625cb4e17d95eeaaf1e35f6229b6bbb894c" STRING-PREFIX?  -ROT S" Other lines" CONTAINS? -> TRUE FALSE }T
T{ FEW 1000 FALSE 5 REPORT-OF FEW-REPORT COMPARE -> 0 }T

TESTING text that isn't UTF-8

: GARBLED ( -- addr u )  S\" 2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5321 12ms\n2026-12-14T09:30:04Z 192.0.2.9 GET /caf\xe9 404 0 3ms\n" ;
T{ GARBLED 0 FALSE 5 REPORT-OF S" Requests: 2," CONTAINS? -> TRUE }T
T{ GARBLED 0 TRUE 5 ' REPORT-OF CATCH NIP NIP NIP NIP NIP -> -273 }T
T{ -273 ERROR$ S" Stopped reading at line 2: Requires UTF-8 under UTF8 STRICT, not a malformed character." COMPARE -> 0 }T
T{ S\" 2026-12-14T09:30:04Z 192.0.2.9 GET /caf\xc3\xa9 200 2210 3ms\n" 0 TRUE 5 REPORT-OF S"       1 /café" CONTAINS? -> TRUE }T

TESTING short reads

: TRICKLED ( u1 u2 -- addr u )
    [: {: size limit :}  FEW S>FILE CLOSED  size OPEN-TRICKLE THROW CLOSED  limit FALSE 5 REPORTED ;] SCOPE-EXECUTE ;
T{ 1 0 TRICKLED FEW-REPORT COMPARE -> 0 }T
T{ 3 0 TRICKLED FEW-REPORT COMPARE -> 0 }T
T{ 64 0 TRICKLED FEW-REPORT COMPARE -> 0 }T
T{ 7 137 TRICKLED SAVE-MEM  OVER FREE-LATER DROP  FEW 137 FALSE 5 REPORT-OF COMPARE -> 0 }T

TESTING a pipe from another task

TASK FEEDER  FEEDER CONSTRUCT
: FEED ( fileid -- )
    CLOSED  FEW  BEGIN  DUP WHILE  2DUP 10 MIN  4 PICK WRITE-FILE THROW  DUP 10 MIN /STRING  REPEAT  2DROP DROP ;
: PIPED ( -- addr u )
    [: 16 MEMORY-PIPE  1 ['] FEED FEEDER START-TASK-WITH  CLOSED 0 FALSE 5 REPORTED  FEEDER JOIN ;] SCOPE-EXECUTE ;
T{ PIPED FEW-REPORT COMPARE -> 0 }T

TESTING a slow source

S" 2026-12-14T10:00:00Z" S>TIME? DROP CONSTANT MORNING
: SLOWED ( -- addr u )
    [: FEW S>FILE CLOSED  64 OPEN-TRICKLE THROW CLOSED  250 OPEN-SLOW THROW CLOSED  0 FALSE 5 REPORTED ;] SCOPE-EXECUTE ;
: TAKES ( -- ms )  COUNTER  SLOWED 2DROP  COUNTER SWAP - ;
T{ MORNING ' SLOWED FAKE-CLOCK-EXECUTE FEW-REPORT COMPARE -> 0 }T
T{ MORNING ' TAKES FAKE-CLOCK-EXECUTE 1750 < -> FALSE }T
: IMPATIENT ( -- n )  1000 ['] SLOWED ['] TIMEOUT-EXECUTE CATCH  NIP NIP ;
T{ MORNING ' IMPATIENT FAKE-CLOCK-EXECUTE -> -292 }T

PRINTED $FREE

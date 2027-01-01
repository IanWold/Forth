REQUIRE ../summary.fth
REQUIRE iotest

: FEW ( -- addr u )
    S\" 2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5321 12ms\n2026-12-14T09:30:04Z 192.0.2.9 GET / 304 0 3ms\n2026-12-14T09:31:10Z 192.0.2.17 GET /readings 200 5288 20ms\n2026-12-14T09:32:00Z 192.0.2.40 \\x16\\x03\\x01 - 400 0 0ms\n2026-12-14T09:33:15Z 192.0.2.9 GET /alerts 503 0 952ms\n2026-12-14T09:34:00Z 192.0.2.21 GET /favicon.ico 404 0 1ms\n2026-12-14T09:35:30Z 192.0.2.17 GET /readings/latest 200 154 4ms\n" ;
: FEW-REPORT ( -- addr u )
    S\" Bytes: 403, SHA-256 e0213f3a4b9893f40372763337cfa8707edc84b1bedaf223f86be48d90fe5b24\nRequests: 6, from 2026-12-14T09:30:00Z to 2026-12-14T09:35:30Z\nClients: 3\nStatuses: 2xx 3, 3xx 1, 4xx 1, 5xx 1\nTimes: median 8ms, 95th percentile 719ms, slowest 952ms\nBy hour, 00 to 23 UTC: ▁▁▁▁▁▁▁▁▁█▁▁▁▁▁▁▁▁▁▁▁▁▁▁\nBusiest paths:\nPath              Requests  5xx  Mean ms  Slowest ms\n/readings                2    0       16          20\n/                        1    0        3           3\n/alerts                  1    1      952         952\n/favicon.ico             1    0        1           1\n/readings/latest         1    0        4           4\nOther lines: 1\n" ;

VARIABLE PRINTED
: REPORTED ( fileid u1 flag u2 -- addr u )  PRINTED $FREE  [: PRINTED $>FILE  DUP CLOSE-LATER DROP  REPORT ;] SCOPE-EXECUTE  PRINTED $@ ;
: CLOSED ( fileid -- fileid )  DUP CLOSE-LATER DROP ;
: REPORT-OF ( addr u u1 flag u2 -- addr2 u2 )  [: {: limit checked top :}  S>FILE CLOSED  limit checked top REPORTED ;] SCOPE-EXECUTE ;
: CONTAINS? ( addr1 u1 addr2 u2 -- flag )  SEARCH NIP NIP ;

TESTING REPORT

T{ FEW 0 FALSE 5 REPORT-OF FEW-REPORT STR= -> TRUE }T
T{ FEW 0 FALSE 2 REPORT-OF S\" Busiest paths:\nPath       Requests  5xx  Mean ms  Slowest ms\n/readings         2    0       16          20\n/                 1    0        3           3\nOther lines: 1\n" STRING-SUFFIX? -> TRUE }T
T{ FEW 0 FALSE 0 REPORT-OF S" Busiest paths" CONTAINS? -> FALSE }T
T{ S" " 0 FALSE 5 REPORT-OF S\" Bytes: 0, SHA-256 e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855\nRequests: 0\n" STR= -> TRUE }T
T{ S\" not a request\n\n" 0 FALSE 5 REPORT-OF S\" \nRequests: 0\nOther lines: 2\n" STRING-SUFFIX? -> TRUE }T

TESTING the limit

T{ FEW 137 FALSE 5 REPORT-OF S\" Bytes: 137 (the limit), SHA-256 baea30eaa67b14c60c1dba2da813749857870b9b6bc1c8e46a1fb44bc05519c4\nRequests: 2, from 2026-12-14T09:30:00Z to 2026-12-14T09:30:04Z\nClients: 2\nStatuses: 2xx 1, 3xx 1\nTimes: median 8ms, 95th percentile 12ms, slowest 12ms\nBy hour, 00 to 23 UTC: ▁▁▁▁▁▁▁▁▁█▁▁▁▁▁▁▁▁▁▁▁▁▁▁\nBusiest paths:\nPath       Requests  5xx  Mean ms  Slowest ms\n/                 1    0        3           3\n/readings         1    0       12          12\nOther lines: 1\n" STR= -> TRUE }T
T{ FEW 107 FALSE 5 REPORT-OF  2DUP S" Bytes: 107 (the limit), SHA-256 6d313be00ff3aa1daf8051ab83bb9625cb4e17d95eeaaf1e35f6229b6bbb894c" STRING-PREFIX?  -ROT S" Other lines" CONTAINS? -> TRUE FALSE }T
T{ FEW 1000 FALSE 5 REPORT-OF FEW-REPORT STR= -> TRUE }T

TESTING text that isn't UTF-8

: GARBLED ( -- addr u )  S\" 2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5321 12ms\n2026-12-14T09:30:04Z 192.0.2.9 GET /caf\xe9 404 0 3ms\n" ;
T{ GARBLED 0 FALSE 5 REPORT-OF S" Requests: 2," CONTAINS? -> TRUE }T
T{ GARBLED 0 TRUE 5 ' REPORT-OF CATCH NIP NIP NIP NIP NIP -> -273 }T
T{ -273 ERROR$ S" Unable to read line 2: Requires UTF-8 under utf8 strict, not a malformed character." STR= -> TRUE }T
T{ S\" 2026-12-14T09:30:04Z 192.0.2.9 GET /caf\xc3\xa9 200 2210 3ms\n" 0 TRUE 5 REPORT-OF S" /café         1    0        3           3" CONTAINS? -> TRUE }T

TESTING a line that's too long

: LONG-LINE ( -- addr u )  S" 2026-12-14T09:30:00Z 192.0.2.17 GET /readings 200 5321 12ms" ;
: LIMITED-REPORT ( addr u n -- addr2 u2 )  TO LINE-LIMIT  0 FALSE 5 REPORT-OF  4096 TO LINE-LIMIT ;
: TOO-LONG ( -- addr u )  PRINTED $FREE  LONG-LINE PRINTED $+!  S\" \n" PRINTED $+!  S" x" 5000 0 DO  2DUP PRINTED $+!  LOOP 2DROP  S\" \n" PRINTED $+!  LONG-LINE PRINTED $+!  PRINTED $@ SAVE-MEM ;
T{ LONG-LINE 59 LIMITED-REPORT S" Requests: 1," CONTAINS? -> TRUE }T
T{ LONG-LINE 58 LIMITED-REPORT S\" Requests: 0\nOther lines: 1\n" STRING-SUFFIX? -> TRUE }T
T{ TOO-LONG  OVER FREE-LATER DROP  4096 LIMITED-REPORT  2DUP S" Requests: 2," CONTAINS?  -ROT S\" Other lines: 1\n" STRING-SUFFIX? -> TRUE TRUE }T

TESTING the limits on paths and clients

: MANY ( -- addr u )
    S\" 2026-12-14T09:30:00Z 192.0.2.1 GET /a 200 1 1ms\n2026-12-14T09:30:01Z 192.0.2.2 GET /b 200 1 2ms\n2026-12-14T09:30:02Z 192.0.2.3 GET /c 500 1 3ms\n2026-12-14T09:30:03Z 192.0.2.1 GET /a 200 1 4ms\n2026-12-14T09:30:04Z 192.0.2.4 GET /d 200 1 5ms\n" ;
: CAPPED ( u1 u2 -- addr u )  TO CLIENT-LIMIT  TO PATH-LIMIT  MANY 0 FALSE 5 REPORT-OF  1000 TO PATH-LIMIT  100000 TO CLIENT-LIMIT ;
T{ 2 100 CAPPED S\" Path           Requests  5xx  Mean ms  Slowest ms\n(other paths)         2    1        4           5\n/a                    2    0        3           4\n/b                    1    0        2           2\n" CONTAINS? -> TRUE }T
T{ 100 2 CAPPED S" Clients: at least 2" CONTAINS? -> TRUE }T
T{ 100 100 CAPPED S" Clients: 4" CONTAINS? -> TRUE }T

TESTING CSV and JSON

: WRITTEN-AS ( addr u u1 xt -- addr2 u2 )  PRINTER >R  TO PRINTER  0 FALSE ROT REPORT-OF  R> TO PRINTER ;
T{ FEW 3 ' WRITE-CSV WRITTEN-AS S\" path,requests,server_errors,mean_ms,slowest_ms\n\"/readings\",2,0,16,20\n\"/\",1,0,3,3\n\"/alerts\",1,1,952,952\n" STR= -> TRUE }T
T{ S\" 2026-12-14T09:30:00Z 192.0.2.1 GET /say?\"hi\",there 200 1 1ms\n" 5 ' WRITE-CSV WRITTEN-AS S\" path,requests,server_errors,mean_ms,slowest_ms\n\"/say?\"\"hi\"\",there\",1,0,1,1\n" STR= -> TRUE }T
T{ FEW 1 ' WRITE-JSON-REPORT WRITTEN-AS S\" {\"bytes\":403,\"limited\":false,\"sha256\":\"e0213f3a4b9893f40372763337cfa8707edc84b1bedaf223f86be48d90fe5b24\",\"requests\":6,\"from\":\"2026-12-14T09:30:00Z\",\"to\":\"2026-12-14T09:35:30Z\",\"clients\":3,\"clients_limited\":false,\"statuses\":{\"2xx\":3,\"3xx\":1,\"4xx\":1,\"5xx\":1},\"times_ms\":{\"median\":8,\"p95\":719,\"slowest\":952},\"by_hour\":[0,0,0,0,0,0,0,0,0,6,0,0,0,0,0,0,0,0,0,0,0,0,0,0],\"paths\":[{\"path\":\"/readings\",\"requests\":2,\"server_errors\":0,\"mean_ms\":16,\"slowest_ms\":20}],\"other_lines\":1}\n" STR= -> TRUE }T
T{ S" " 5 ' WRITE-JSON-REPORT WRITTEN-AS S\" {\"bytes\":0,\"limited\":false,\"sha256\":\"e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855\",\"requests\":0,\"other_lines\":0}\n" STR= -> TRUE }T

TESTING a report that replaces a file

MEMORY-SYSTEM VALUE REPORTS
: REPLACING ( addr u -- )  [: S>FILE DUP CLOSE-LATER DROP  0 FALSE 5  S" report.txt" W/O ['] REPORT REPLACE-FILE-EXECUTE ;] SCOPE-EXECUTE ;
: REPORT-FILE ( -- addr u )  S" report.txt" SLURP-FILE  OVER >R PRINTED $!  R> FREE THROW  PRINTED $@ ;
: WRITE-OLD ( -- )  S" old" S" report.txt" SPIT-FILE ;
T{ REPORTS ' WRITE-OLD FILE-SYSTEM-EXECUTE -> }T
T{ FEW REPORTS ' REPLACING FILE-SYSTEM-EXECUTE -> }T
T{ REPORTS ' REPORT-FILE FILE-SYSTEM-EXECUTE FEW-REPORT STR= -> TRUE }T
T{ REPORTS ' WRITE-OLD FILE-SYSTEM-EXECUTE -> }T
: STRICTLY ( addr u -- )  [: S>FILE DUP CLOSE-LATER DROP  0 TRUE 5  S" report.txt" W/O ['] REPORT REPLACE-FILE-EXECUTE ;] SCOPE-EXECUTE ;
T{ GARBLED REPORTS ' STRICTLY ' FILE-SYSTEM-EXECUTE CATCH NIP NIP NIP NIP -> -273 }T
T{ REPORTS ' REPORT-FILE FILE-SYSTEM-EXECUTE S" old" STR= -> TRUE }T
REPORTS FREE THROW

TESTING short reads

: TRICKLED ( u1 u2 -- addr u )
    [: {: size limit :}  FEW S>FILE CLOSED  size OPEN-TRICKLE THROW CLOSED  limit FALSE 5 REPORTED ;] SCOPE-EXECUTE ;
T{ 1 0 TRICKLED FEW-REPORT STR= -> TRUE }T
T{ 3 0 TRICKLED FEW-REPORT STR= -> TRUE }T
T{ 64 0 TRICKLED FEW-REPORT STR= -> TRUE }T
T{ 7 137 TRICKLED SAVE-MEM  OVER FREE-LATER DROP  FEW 137 FALSE 5 REPORT-OF STR= -> TRUE }T

TESTING a pipe from another task

TASK FEEDER  FEEDER CONSTRUCT
: FEED ( fileid -- )
    CLOSED  FEW  BEGIN  DUP WHILE  2DUP 10 MIN  4 PICK WRITE-FILE THROW  DUP 10 MIN /STRING  REPEAT  2DROP DROP ;
: PIPED ( -- addr u )
    [: 16 MEMORY-PIPE  1 ['] FEED FEEDER START-TASK-WITH  CLOSED 0 FALSE 5 REPORTED  FEEDER JOIN ;] SCOPE-EXECUTE ;
T{ PIPED FEW-REPORT STR= -> TRUE }T

TESTING a slow source

S" 2026-12-14T10:00:00Z" S>TIME? DROP CONSTANT MORNING
: SLOWED ( -- addr u )
    [: FEW S>FILE CLOSED  64 OPEN-TRICKLE THROW CLOSED  250 OPEN-SLOW THROW CLOSED  0 FALSE 5 REPORTED ;] SCOPE-EXECUTE ;
: TAKES ( -- ms )  COUNTER  SLOWED 2DROP  COUNTER SWAP - ;
T{ MORNING ' SLOWED FAKE-CLOCK-EXECUTE FEW-REPORT STR= -> TRUE }T
T{ MORNING ' TAKES FAKE-CLOCK-EXECUTE 1750 < -> FALSE }T
: IMPATIENT ( -- n )  1000 ['] SLOWED ['] TIMEOUT-EXECUTE CATCH  NIP NIP ;
T{ MORNING ' IMPATIENT FAKE-CLOCK-EXECUTE -> -292 }T

PRINTED $FREE

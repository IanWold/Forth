REQUIRE ../summary.fth
REQUIRE ../traffic.fth

VARIABLE PRINTED
: KEPT ( addr u -- addr u )  2DUP PRINTED $!  DROP FREE THROW  PRINTED $@ ;
: WRITE-GZ ( addr1 u1 addr2 u2 -- )  W/O BIN CREATE-FILE THROW >R  GZIP R@ WRITE-FILE THROW  R> CLOSE-FILE THROW ;
: READ-LOG ( addr u -- addr2 u2 )  [: OPEN-LOG SLURP-FID KEPT ;] SCOPE-EXECUTE ;

TESTING OPEN-LOG

MEMORY-SYSTEM VALUE ROTATION
: ROTATE ( -- )
    S\" three\n" S" access.log.3.gz" WRITE-GZ
    S\" two\n" S" access.log.2.gz" WRITE-GZ
    S\" one\n" S" access.log.1" SPIT-FILE
    S\" now\n" S" access.log" SPIT-FILE
    S\" elsewhere\n" S" error.log" SPIT-FILE ;
ROTATION ' ROTATE FILE-SYSTEM-EXECUTE

T{ S" access.log" ROTATION ' READ-LOG FILE-SYSTEM-EXECUTE S\" three\ntwo\none\nnow\n" STR= -> TRUE }T
T{ S" error.log" ROTATION ' READ-LOG FILE-SYSTEM-EXECUTE S\" elsewhere\n" STR= -> TRUE }T
T{ S" missing.log" ROTATION ' READ-LOG ' FILE-SYSTEM-EXECUTE CATCH NIP NIP NIP NIP -> -69 }T
T{ -69 ERROR$ S" File not found: missing.log" STR= -> TRUE }T

MEMORY-SYSTEM VALUE GAPPED
: LEAVE-A-GAP ( -- )
    S\" three\n" S" access.log.3" SPIT-FILE
    S\" one\n" S" access.log.1.gz" WRITE-GZ
    S\" now\n" S" access.log" SPIT-FILE ;
GAPPED ' LEAVE-A-GAP FILE-SYSTEM-EXECUTE
T{ S" access.log" GAPPED ' READ-LOG FILE-SYSTEM-EXECUTE S\" one\nnow\n" STR= -> TRUE }T

TESTING a damaged gzip file

MEMORY-SYSTEM VALUE DAMAGED
: DAMAGE ( -- )
    S\" 2026-12-13T23:59:00Z 192.0.2.4 GET / 200 1187 2ms\n" S" access.log.2" SPIT-FILE
    S" access.log.1.gz" W/O BIN CREATE-FILE THROW >R
    S\" 2026-12-14T00:00:10Z 192.0.2.4 GET /readings 200 5120 9ms\n" GZIP 12 - R@ WRITE-FILE THROW  R> CLOSE-FILE THROW
    S\" 2026-12-14T00:01:00Z 192.0.2.4 GET / 200 1187 2ms\n" S" access.log" SPIT-FILE ;
DAMAGED ' DAMAGE FILE-SYSTEM-EXECUTE
: REPORT-DAMAGED ( -- )  [: S" access.log" OPEN-LOG 0 FALSE 5 STDOUT REPORT ;] SCOPE-EXECUTE ;
T{ DAMAGED ' REPORT-DAMAGED ' FILE-SYSTEM-EXECUTE CATCH NIP NIP -> -39 }T
T{ -39 ERROR$ S" Unable to read line 2: Requires the rest of the compressed data, but it ends at byte 64." STR= -> TRUE }T

TESTING the sample

MEMORY-SYSTEM VALUE SAMPLE
: WRITE-THE-SAMPLE ( -- )  S" access.log" WRITE-SAMPLE ;
SAMPLE ' WRITE-THE-SAMPLE FILE-SYSTEM-EXECUTE
: SAMPLE-REPORT ( -- addr u )
    S\" Bytes: 69242, SHA-256 ee6c990d7aa7f178c756753dbf61ad7150cc38bf2d3d621b15e6e51998b617cf\nRequests: 1155, from 2026-12-11T00:07:25Z to 2026-12-14T23:59:22Z\nClients: 40\nStatuses: 2xx 1033, 3xx 40, 4xx 76, 5xx 6\nTimes: median 9ms, 95th percentile 251ms, slowest 1877ms\nBy hour, 00 to 23 UTC: ▄▃▃█▅▇▆▃▅▄▅▅▇▃▁▃▅▅▃▃▅▂▅▅\nBusiest paths:\nPath              Requests  5xx  Mean ms  Slowest ms\n/readings              482    0       37         595\n/readings/latest       237    0       32         552\n/                      131    0       36         602\n/stations               94    0       12         320\n/alerts                 86    6      117        1877\nOther lines: 9\n" ;
: REPORT-SAMPLE ( -- addr u )  PRINTED $FREE  [: S" access.log" OPEN-LOG 0 FALSE 5 PRINTED $>FILE  DUP CLOSE-LATER DROP  REPORT ;] SCOPE-EXECUTE  PRINTED $@ ;
: REPORTED-SAMPLE ( -- addr u )  SAMPLE ['] REPORT-SAMPLE FILE-SYSTEM-EXECUTE ;
T{ REPORTED-SAMPLE SAMPLE-REPORT STR= -> TRUE }T

ROTATION FREE THROW  GAPPED FREE THROW  DAMAGED FREE THROW  SAMPLE FREE THROW
PRINTED $FREE

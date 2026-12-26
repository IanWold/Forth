REQUIRE turtle
REQUIRE iotest
' FORWARD CATCH . -4 ERROR-LOCATION TYPE CR
: SAMPLE ( -- fileid )  S" one line" S>FILE ;
' SAMPLE S" two lines" CHECK-READER
\ Output: -4 FORWARD (turtle/turtle.fth:252:21)
\ Error: trace-package.fth:5:24: error: CHECK-READER: iotest: Reading 1 at a time gave "one line", not "two lines". [-279]
\ Exit code: 1

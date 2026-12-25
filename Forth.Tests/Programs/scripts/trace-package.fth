REQUIRE turtle
REQUIRE iotest
' FORWARD CATCH . -4 ERROR-LOCATION TYPE CR
: SAMPLE ( -- fileid )  S" one line" S>FILE ;
' SAMPLE S" two lines" CHECK-READER
\ Output: -4 FORWARD (turtle/turtle.fth:252:21)
\ Error: trace-package.fth:5:24: error: iotest: Reading 1 at a time gave "one line", not "two lines". [-279]
\ Error:   at FAIL (iotest/iotest.fth:6:44)
\ Error:   at IN-PIECES (iotest/iotest.fth:154:109)
\ Error:   at SCOPE-EXECUTE (built in)
\ Error:   at READER-CHECKS (iotest/iotest.fth:177:63)
\ Error:   at ALLOCATE-EXECUTE (built in)
\ Error:   at READS-ALIKE (iotest/iotest.fth:181:84)
\ Error:   at CHECK-READER (iotest/iotest.fth:329:34)
\ Exit code: 1

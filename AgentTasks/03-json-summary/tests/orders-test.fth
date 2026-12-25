VARIABLE PRINTED
VARIABLE REPORTED

: KEEP ( addr u variable -- )  >R  2DUP R> $!  DROP FREE THROW ;
: SUMMARIZE ( addr u -- status )
    S" ians-forth" S" orders.fth" 2ROT 3 RUN-ERRORS  REPORTED KEEP  PRINTED KEEP  $? ;
: TRIMMED ( addr u -- addr2 u2 )  S" (?m)[ \t]+$" S" " REPLACE-ALL ;
: PRINTED? ( addr u -- flag )  PRINTED $@ TRIMMED COMPARE 0= ;
: REPORTED? ( addr u -- flag )  REPORTED $@ 2SWAP SEARCH NIP NIP ;

TESTING a week of orders
T{ S" tests/week.json" SUMMARIZE -> 0 }T
T{ S\" Orders: 3\nBooks: 10\nTotal: 103.92\n" PRINTED? -> TRUE }T

TESTING a week without orders
T{ S" tests/quiet.json" SUMMARIZE -> 0 }T
T{ S\" Orders: 0\nBooks: 0\nTotal: 0.00\n" PRINTED? -> TRUE }T

TESTING files that aren't JSON
T{ S" tests/broken.json" SUMMARIZE -> 1 }T
T{ S" " PRINTED? -> TRUE }T
T{ S" tests/broken.json isn't valid JSON." REPORTED? -> TRUE }T
T{ S" tests/orders.csv" SUMMARIZE -> 1 }T
T{ S" " PRINTED? -> TRUE }T
T{ S" tests/orders.csv isn't valid JSON." REPORTED? -> TRUE }T

PRINTED $FREE
REPORTED $FREE

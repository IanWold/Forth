VARIABLE PRINTED

: CALCULATE ( addr u -- status )  S" ians-forth" S" calc.fth" 2 RUN-WITH  2DUP PRINTED $!  DROP FREE THROW  $? ;
: TRIMMED ( addr u -- addr2 u2 )  S" (?m)[ \t]+$" S" " REPLACE-ALL ;
: PRINTED? ( addr u -- flag )  PRINTED $@ TRIMMED COMPARE 0= ;

TESTING powers
T{ S\" 2 ^ 10\n" CALCULATE -> 0 }T
T{ S\" 1024\n" PRINTED? -> TRUE }T
T{ S\" 5 ^ 0\n7 ^ 1\n" CALCULATE -> 0 }T
T{ S\" 1\n7\n" PRINTED? -> TRUE }T
T{ S\" 2 ^ 3 ^ 2\n" CALCULATE -> 0 }T
T{ S\" 512\n" PRINTED? -> TRUE }T

TESTING powers among the other operators
T{ S\" 3 * 2 ^ 2\n2 ^ 2 * 3\n100 / 5 ^ 2\n1 + 2 ^ 3 - 1\n" CALCULATE -> 0 }T
T{ S\" 12\n12\n4\n8\n" PRINTED? -> TRUE }T
T{ S\" (1 + 1) ^ 3\n2 ^ (1 + 2)\n" CALCULATE -> 0 }T
T{ S\" 8\n8\n" PRINTED? -> TRUE }T
T{ S\" x = 3\nx ^ 2 + 1\ny = x ^ x\n" CALCULATE -> 0 }T
T{ S\" 3\n10\n27\n" PRINTED? -> TRUE }T

TESTING mistakes
T{ S\" 2 ^\n2 ^ ^ 3\n" CALCULATE -> 0 }T
T{ S\" Expected a number or ( at column 4\nExpected a number or ( at column 5\n" PRINTED? -> TRUE }T

TESTING what the calculator already did
T{ S\" 2 + 3 * (4 - 1)\n-(2 + 3) * 4\n2 * (3 + 4\n2 3\n" CALCULATE -> 0 }T
T{ S\" 11\n-20\nExpected ) at column 11\nExpected an operator at column 3\n" PRINTED? -> TRUE }T

PRINTED $FREE

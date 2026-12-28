#!/usr/bin/env ians-forth
\ Input: First
\ Input: Second line
\ Input:
\ Input: Fourth 😀
\ Error: Printed by a command
INCLUDE ../tester.fth

CREATE LINE 80 CHARS ALLOT
CREATE JOINED 200 CHARS ALLOT
VARIABLE #JOINED

: JOIN-LINE ( n1 addr u -- n2 )  TUCK JOINED #JOINED @ CHARS + SWAP CMOVE #JOINED +! [CHAR] | JOINED #JOINED @ CHARS + C! 1 #JOINED +! 1+ ;

TESTING EACH-LINE ON STDIN

T{ LINE 80 STDIN READ-LINE -> 5 TRUE 0 }T
T{ 0 STDIN ' JOIN-LINE EACH-LINE -> 3 }T
T{ JOINED #JOINED @ S" Second line||Fourth 😀|" STR= -> TRUE }T
T{ 0 STDIN ' JOIN-LINE EACH-LINE -> 0 }T

TESTING SH-GET STANDARD ERROR

T{ S" echo Printed by a command >&2" SH-GET SWAP FREE THROW -> 0 }T

CR .( End of line tests) CR

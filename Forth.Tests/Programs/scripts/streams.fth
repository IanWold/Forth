#!/usr/bin/env ians-forth
\ Input: First line
\ Input: Wörld 😀
\ Input:
\ Input: Key then line
\ Input: Accepted
\ Input: Rest
\ Error: Reported on standard error
INCLUDE ../tester.fth

CREATE LINE 80 CHARS ALLOT
: NEXT-LINE ( u1 -- addr u2 flag )  LINE SWAP STDIN READ-LINE THROW >R LINE SWAP R> ;

TESTING STDIN

T{ 80 NEXT-LINE >R S" First line" STR= R> -> TRUE TRUE }T
T{ 80 NEXT-LINE >R S" Wörld 😀" STR= R> -> TRUE TRUE }T
T{ 80 NEXT-LINE ROT DROP -> 0 TRUE }T

TESTING STDIN WITH KEY AND ACCEPT

T{ KEY -> CHAR K }T
T{ 80 NEXT-LINE >R S" ey then line" STR= R> -> TRUE TRUE }T
T{ LINE 80 ACCEPT LINE SWAP S" Accepted" STR= -> TRUE }T
T{ 0 NEXT-LINE ROT DROP -> 0 TRUE }T
T{ KEY -> CHAR R }T
T{ 80 NEXT-LINE >R S" est" STR= R> -> TRUE TRUE }T
T{ 80 NEXT-LINE ROT DROP -> 0 FALSE }T
T{ LINE 80 STDIN READ-FILE -> 0 0 }T

TESTING STDOUT AND STDERR

T{ S" Reported on standard error" STDERR WRITE-LINE -> 0 }T
T{ S" Printed on standard output" STDOUT WRITE-LINE -> 0 }T
T{ STDIN CLOSE-FILE STDOUT CLOSE-FILE STDERR CLOSE-FILE -> 0 0 0 }T
T{ S" Still open" STDOUT WRITE-LINE -> 0 }T

CR .( End of stream tests) CR

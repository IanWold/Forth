#!/usr/bin/env ians-forth
\ Input: One
\ Input: Twö 😀
INCLUDE ../tester.fth

TESTING SLURP-FID ON STDIN

T{ STDIN SLURP-FID S\" One\nTwö 😀\n" STR= -> TRUE }T
T{ STDIN SLURP-FID NIP -> 0 }T

CR .( End of slurp tests) CR

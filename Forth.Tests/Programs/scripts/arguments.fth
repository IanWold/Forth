#!/usr/bin/env ians-forth
\ Command line: ians-forth arguments.fth one two three
INCLUDE ../tester.fth

TESTING ARGC ARG

T{ ARGC @ -> 4 }T
T{ 0 ARG S" ians-forth" S= -> TRUE }T
T{ 1 ARG S" one" S= -> TRUE }T
T{ 3 ARG S" three" S= -> TRUE }T
T{ 4 ARG -> 0 0 }T

TESTING NEXT-ARG SHIFT-ARGS

T{ NEXT-ARG S" one" S= -> TRUE }T
T{ ARGC @ -> 3 }T
T{ 1 ARG S" two" S= -> TRUE }T
T{ SHIFT-ARGS ARGC @ -> 2 }T
T{ NEXT-ARG S" three" S= -> TRUE }T
T{ NEXT-ARG -> 0 0 }T
T{ SHIFT-ARGS ARGC @ -> 1 }T

CR .( End of argument tests) CR

#!/usr/bin/env ians-forth
\ Command line: ians-forth options.fth first -v --port=9000 --name Ada - -w 1m30s -h example.com second --port -5 -- --third -v
INCLUDE ../tester.fth

S" Print more detail" S" -v --verbose" SWITCH VERBOSE
S" Print less" S" -q --quiet" SWITCH QUIET
S" Port to listen on" 8080 S" -p --port" NUMBER-OPTION PORT
S" How long to wait" 30000 S" -w --wait" DURATION-OPTION WAIT
S" Name to greet" S" World" S" -n --name" TEXT-OPTION WHO
S" Host to connect to" S" localhost" S" -h --host" TEXT-OPTION HOST

TESTING PARSE-OPTIONS

T{ ARGC @ -> 17 }T
T{ PARSE-OPTIONS -> }T
T{ VERBOSE QUIET PORT WAIT -> TRUE FALSE -5 90000 }T
T{ WHO S" Ada" S= -> TRUE }T
T{ HOST S" example.com" S= -> TRUE }T
T{ ARGC @ -> 6 }T
T{ NEXT-ARG S" first" S= -> TRUE }T
T{ NEXT-ARG S" -" S= -> TRUE }T
T{ NEXT-ARG S" second" S= -> TRUE }T
T{ NEXT-ARG S" --third" S= -> TRUE }T
T{ NEXT-ARG S" -v" S= -> TRUE }T
T{ NEXT-ARG -> 0 0 }T
T{ PARSE-OPTIONS VERBOSE PORT ARGC @ -> TRUE -5 1 }T

CR .( End of option tests) CR

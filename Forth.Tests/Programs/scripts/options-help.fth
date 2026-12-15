\ Command line: ians-forth options-help.fth extra -h --port eighty
\ Output: Options:
\ Output:   -v, --verbose  Print more detail
\ Output:   -p, --port=N   Port to listen on (default 8080)
\ Output:   -h, --help     Print this help
S" Print more detail" S" -v --verbose" SWITCH VERBOSE
S" Port to listen on" 8080 S" -p --port" NUMBER-OPTION PORT
PARSE-OPTIONS
.( INCORRECT RESULT: kept running after -h) CR

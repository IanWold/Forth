\ Command line: ians-forth options-unknown.fth --port 80 --prot 81
\ Error: Unknown option --prot.
\ Error: Options:
\ Error:   -p, --port=N  Port to listen on (default 8080)
\ Error:   -h, --help    Print this help
\ Exit code: 2
S" Port to listen on" 8080 S" -p --port" NUMBER-OPTION PORT
PARSE-OPTIONS
.( INCORRECT RESULT: kept running after an unknown option) CR

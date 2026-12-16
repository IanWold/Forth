\ Command line: ians-forth options-switch.fth --verbose=yes
\ Error: --verbose doesn't take a value.
\ Error: Options:
\ Error:   -v, --verbose  Print more detail
\ Error:   -h, --help     Print this help
\ Exit code: 2
S" Print more detail" S" -v --verbose" SWITCH VERBOSE
PARSE-OPTIONS
.( INCORRECT RESULT: kept running after a switch with a value) CR

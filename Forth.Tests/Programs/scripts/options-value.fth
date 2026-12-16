\ Command line: ians-forth options-value.fth -n
\ Error: -n needs a value.
\ Error: Options:
\ Error:   -n, --name=TEXT  Name to greet (default World)
\ Error:   -h, --help       Print this help
\ Exit code: 2
S" Name to greet" S" World" S" -n --name" TEXT-OPTION WHO
PARSE-OPTIONS
.( INCORRECT RESULT: kept running after a missing value) CR

\ Command line: ians-forth usage-error.fth notes.txt extra.txt
\ Error: Unexpected argument extra.txt.
\ Error: Options:
\ Error:   -v, --verbose  Print more detail
\ Error:   -h, --help     Print this help
\ Exit code: 2
S" Print more detail" S" -v --verbose" SWITCH VERBOSE
PARSE-OPTIONS
NEXT-ARG 2DROP
NEXT-ARG DUP [IF] S" Unexpected argument %s." FORMAT USAGE-ERROR [ELSE] 2DROP [THEN]
.( INCORRECT RESULT: kept running after USAGE-ERROR) CR

\ Command line: ians-forth options-rest.fth notes.fth -v -- -e ".( INCORRECT RESULT: ran an argument that was left )"
\ Output: -1 4
S" Print more detail" S" -v --verbose" SWITCH VERBOSE
PARSE-OPTIONS
VERBOSE . ARGC @ . CR

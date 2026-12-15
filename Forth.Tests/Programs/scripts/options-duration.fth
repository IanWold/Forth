\ Command line: ians-forth options-duration.fth --wait=soon
\ Error: --wait needs a duration such as 30s, not soon.
\ Error: Options:
\ Error:   -w, --wait=DURATION  How long to wait (default 30s)
\ Error:   -h, --help           Print this help
\ Exit code: 2
S" How long to wait" 30000 S" -w --wait" DURATION-OPTION WAIT
PARSE-OPTIONS
.( INCORRECT RESULT: kept running after a bad duration) CR

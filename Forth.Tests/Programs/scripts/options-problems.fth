\ Command line: ians-forth options-problems.fth --port=eighty --wait=-5s --prot 81
\ Error: --port needs a number, not eighty.
\ Error: --wait needs a duration such as 30s, not -5s.
\ Error: Unknown option --prot.
\ Error: Requires --name.
\ Error: Options:
\ Error:   -p, --port=N         Port to listen on (default 8080)
\ Error:   -w, --wait=DURATION  How long to wait (default 30s)
\ Error:   -n, --name=TEXT      Name to greet (required)
\ Error:   -h, --help           Print this help
\ Exit code: 2
S" Port to listen on" 8080 S" -p --port" NUMBER-OPTION PORT
S" How long to wait" 30000 S" -w --wait" DURATION-OPTION WAIT
S" Name to greet" S" " S" -n --name" TEXT-OPTION WHO  MANDATORY
PARSE-OPTIONS
.( INCORRECT RESULT: kept running after several problems) CR

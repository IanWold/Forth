REQUIRE inputs.fth
REQUIRE summary.fth

S" Read at most this many bytes of the logs, or 0 to read them all" 0 S" -m --max-bytes" NUMBER-OPTION MAX-BYTES
S" How many of the busiest paths to list" 5 S" -t --top" NUMBER-OPTION TOP
S" Stop at bytes that aren't UTF-8, rather than reading them as U+FFFD" S" -s --strict" SWITCH CHECKED
PARSE-OPTIONS

NEXT-ARG 2CONSTANT LOG-PATH
LOG-PATH NIP 0= [IF]  S" Name the log to read, such as sample/access.log, or - for standard input." USAGE-ERROR  [THEN]
NEXT-ARG DUP [IF]  S" Unexpected argument %s." FORMAT USAGE-ERROR  [ELSE]  2DROP  [THEN]
MAX-BYTES 0< [IF]  MAX-BYTES S" --max-bytes needs a number of 0 or more, not %d." FORMAT USAGE-ERROR  [THEN]
TOP 0< [IF]  TOP S" --top needs a number of 0 or more, not %d." FORMAT USAGE-ERROR  [THEN]

LOG-PATH OPEN-LOG  MAX-BYTES CHECKED TOP REPORT

REQUIRE inputs.fth
REQUIRE summary.fth

S" Read at most this many bytes of the logs, or 0 to read them all" 0 S" -m --max-bytes" NUMBER-OPTION MAX-BYTES
S" How many of the busiest paths to list" 5 S" -t --top" NUMBER-OPTION TOP
S" Stop at bytes that aren't UTF-8, rather than reading them as U+FFFD" S" -s --strict" SWITCH CHECKED
S" How to write the report: text, csv or json" S" text" S" -f --format" TEXT-OPTION REPORT-FORMAT
S" Write the report to this file, replacing it once the report is whole, rather than to standard output" S" " S" -o --output" TEXT-OPTION OUTPUT-FILE
S" Count a line longer than this many characters as another line, without keeping it" 4096 S" --max-line" NUMBER-OPTION MAX-LINE
S" Count at most this many different paths, and the rest as (other paths)" 1000 S" --max-paths" NUMBER-OPTION MAX-PATHS
S" Count at most this many different clients" 100000 S" --max-clients" NUMBER-OPTION MAX-CLIENTS
CONFIG-DIR S" logs/settings.json" PATH-JOIN  S" LOGS" PARSE-SETTINGS

NEXT-ARG 2CONSTANT LOG-PATH
LOG-PATH NIP 0= [IF]  S" Name the log to read, such as sample/access.log, or - for standard input." USAGE-ERROR  [THEN]
NEXT-ARG DUP [IF]  S" Unexpected argument %s." FORMAT USAGE-ERROR  [ELSE]  2DROP  [THEN]
MAX-BYTES 0< [IF]  MAX-BYTES S" --max-bytes needs a number of 0 or more, not %d." FORMAT USAGE-ERROR  [THEN]
TOP 0< [IF]  TOP S" --top needs a number of 0 or more, not %d." FORMAT USAGE-ERROR  [THEN]
MAX-LINE 1 < [IF]  MAX-LINE S" --max-line needs a number above 0, not %d." FORMAT USAGE-ERROR  [THEN]
MAX-PATHS 1 < [IF]  MAX-PATHS S" --max-paths needs a number above 0, not %d." FORMAT USAGE-ERROR  [THEN]
MAX-CLIENTS 1 < [IF]  MAX-CLIENTS S" --max-clients needs a number above 0, not %d." FORMAT USAGE-ERROR  [THEN]

: PRINTER-FOR ( addr u -- xt )
    2DUP S" text" COMPARE 0= IF  2DROP ['] WRITE-TEXT EXIT  THEN
    2DUP S" csv" COMPARE 0= IF  2DROP ['] WRITE-CSV EXIT  THEN
    2DUP S" json" COMPARE 0= IF  2DROP ['] WRITE-JSON-REPORT EXIT  THEN
    S" --format needs text, csv or json, not %s." FORMAT USAGE-ERROR ;

REPORT-FORMAT PRINTER-FOR TO PRINTER
MAX-LINE TO LINE-LIMIT  MAX-PATHS TO PATH-LIMIT  MAX-CLIENTS TO CLIENT-LIMIT

LOG-PATH OPEN-LOG  MAX-BYTES CHECKED TOP
OUTPUT-FILE NIP [IF]  OUTPUT-FILE W/O ' REPORT REPLACE-FILE-EXECUTE  [ELSE]  STDOUT REPORT  [THEN]

REQUIRE readings
ALSO JSON

: DEFAULT-FOLDER ( -- addr u )  S" readings" ;
DEFAULT-FOLDER 2VALUE FOLDER
: DEFAULT-TEMPLATES ( -- addr u )  S" templates" ;
DEFAULT-TEMPLATES 2VALUE TEMPLATE-FOLDER

0 VALUE LATEST-TEMPLATE
0 VALUE STATIONS-TEMPLATE
0 VALUE DAY-TEMPLATE
0 VALUE HELP-TEMPLATE

: TEMPLATE-IN ( addr u -- xt )  TEMPLATE-FOLDER 2SWAP PATH-JOIN PROGRAM-PATH TEMPLATE-FILE ;

: LOAD-TEMPLATES ( -- )
    S" latest.txt" TEMPLATE-IN TO LATEST-TEMPLATE
    S" stations.txt" TEMPLATE-IN TO STATIONS-TEMPLATE
    S" day.txt" TEMPLATE-IN TO DAY-TEMPLATE
    S" help.txt" TEMPLATE-IN TO HELP-TEMPLATE ;

1 CELLS +USER AS-JSON
1 CELLS +USER NEWEST
1 CELLS +USER BUILT

: .DATE ( n -- )  S" %F" TIME>S TYPE ;
: .CLOCK ( n -- )  S" %R" TIME>S TYPE ;
: .READINGS ( n -- )  DUP 0 .R SPACE  1 = IF  ." reading"  ELSE  ." readings"  THEN ;

: DAY-FILE? ( addr u -- flag )  S" \d{4}-\d{2}-\d{2}\.csv\.gz$" MATCH? ;

: NEWER ( addr u -- )
    2DUP DAY-FILE? IF  2DUP NEWEST $@ COMPARE 0> IF  NEWEST $!  EXIT  THEN  THEN  2DROP ;

: NEWEST-DAY ( -- n addr u )
    NEWEST $FREE  FOLDER S" *.csv.gz" PATH-JOIN ['] NEWER GLOB
    NEWEST $@ DUP 0= IF  -24 S" There are no readings yet." THROW$  THEN
    2DUP BASENAME 7 - S>TIME? DROP  -ROT ;

BEGIN-STRUCTURE STATION
    FIELD: STATION.COUNT
    FIELD: STATION.TIME
    FIELD: STATION.HUMIDITY
    FIELD: STATION.LENGTH
    32 CHARS +FIELD STATION.TEXT
END-STRUCTURE

: STATION.NAME ( station -- addr u )  DUP STATION.TEXT SWAP STATION.LENGTH @ ;

BEGIN-STRUCTURE SUMMARY
    FIELD: SUMMARY.DAY
    FIELD: SUMMARY.STATIONS
END-STRUCTURE

: NAMED? ( addr u station -- addr u flag )  >R 2DUP R> STATION.NAME COMPARE 0= ;

: STATION-OF ( vector addr u -- station )
    {: stations name len :}
    stations @ 0 ?DO  name len I stations NTH @ NAMED? NIP NIP IF  I stations NTH @ UNLOOP EXIT  THEN  LOOP
    STATION ALLOCATE THROW  DUP STATION ERASE
    len OVER STATION.LENGTH !  name OVER STATION.TEXT len CHARS MOVE
    DUP stations PUSH ;

: NOTE ( vector n1 n2 addr u -- vector )
    {: stations when humidity name len :}
    stations name len STATION-OF
    1 OVER STATION.COUNT +!  when OVER STATION.TIME !  humidity SWAP STATION.HUMIDITY !
    stations ;

: FREE-STATIONS ( vector -- )  DUP [: FREE THROW ;] EACH  FREE THROW ;

: SUMMARIZED ( summary -- summary )
    NEWEST-DAY {: summary day path len :}
    day summary SUMMARY.DAY !
    VECTOR DUP summary SUMMARY.STATIONS !  DUP ['] FREE-STATIONS EXECUTE-LATER DROP
    path len ['] NOTE EACH-READING DROP
    summary ;

: SUMMARY-EXECUTE ( i*x xt -- j*x )  SUMMARY [: SUMMARIZED SWAP EXECUTE ;] ALLOCATE-EXECUTE ;

: TABULATED ( i*x xt -- j*x )  >STRING-EXECUTE  OVER >R TABULATE TYPE  R> FREE THROW ;

: JSON-STATIONS ( summary xt -- )
    {: summary xt :}
    BUILT JSON{
    S" day" BUILT JSON-KEY  summary SUMMARY.DAY @ S" %F" TIME>S BUILT JSON$
    S" stations" BUILT JSON-KEY  BUILT JSON[
    summary SUMMARY.STATIONS @  DUP @ 0 ?DO
        I OVER NTH @  BUILT JSON{  S" name" BUILT JSON-KEY  DUP STATION.NAME BUILT JSON$  xt EXECUTE  BUILT }JSON
    LOOP  DROP
    BUILT ]JSON  BUILT }JSON
    BUILT $@ TYPE CR ;

: JSON-LATEST ( station -- )
    S" humidity" BUILT JSON-KEY  DUP STATION.HUMIDITY @ BUILT JSON#
    S" time" BUILT JSON-KEY  STATION.TIME @ S" " TIME>S BUILT JSON$ ;

: JSON-COUNTED ( station -- )  S" readings" BUILT JSON-KEY  STATION.COUNT @ BUILT JSON# ;

: .LATEST ( -- )
    AS-JSON @ IF  [: ['] JSON-LATEST JSON-STATIONS ;]  ELSE  [: LATEST-TEMPLATE TABULATED ;]  THEN  SUMMARY-EXECUTE ;

: .STATIONS ( -- )
    AS-JSON @ IF  [: ['] JSON-COUNTED JSON-STATIONS ;]  ELSE  [: STATIONS-TEMPLATE TABULATED ;]  THEN  SUMMARY-EXECUTE ;

BEGIN-STRUCTURE DAILY
    FIELD: DAILY.TIME
    FIELD: DAILY.COUNT
    FIELD: DAILY.LOWEST
    FIELD: DAILY.LOWEST-TIME
    FIELD: DAILY.HIGHEST
    FIELD: DAILY.HIGHEST-TIME
    FIELD: DAILY.VALUES
    2 CELLS +FIELD DAILY.NAME
END-STRUCTURE

: DAILY-NOTE ( stats n1 n2 addr u -- stats )
    {: stats when humidity name len :}
    name len stats DAILY.NAME 2@ COMPARE IF  stats EXIT  THEN
    1 stats DAILY.COUNT +!
    humidity S>F stats DAILY.VALUES @ FPUSH
    humidity stats DAILY.LOWEST @ < IF  humidity stats DAILY.LOWEST !  when stats DAILY.LOWEST-TIME !  THEN
    humidity stats DAILY.HIGHEST @ > IF  humidity stats DAILY.HIGHEST !  when stats DAILY.HIGHEST-TIME !  THEN
    stats ;

: DAILY.MEAN ( daily -- n )  DAILY.VALUES @  DUP CELL+ SWAP @ FMEAN  FROUND F>S ;
: DAILY.MEDIAN ( daily -- n )  DAILY.VALUES @  DUP CELL+ SWAP @ FMEDIAN  FROUND F>S ;

: READ-DAY ( addr u n stats -- stats )
    {: name len day stats :}
    stats DAILY ERASE  day stats DAILY.TIME !  name len stats DAILY.NAME 2!
    101 stats DAILY.LOWEST !  -1 stats DAILY.HIGHEST !
    VECTOR DUP stats DAILY.VALUES !  FREE-LATER DROP
    day FOLDER READINGS-PATH  2DUP FILE-EXISTS? 0= IF  2DROP -24 day S" %F" TIME>S S" No readings on %s." FORMAT THROW$  THEN
    stats -ROT ['] DAILY-NOTE EACH-READING
    DUP DAILY.COUNT @ 0= IF  -24 name len day S" %F" TIME>S S" No readings from %s on %s." FORMAT THROW$  THEN ;

: JSON-EXTREME ( n1 n2 addr u -- )
    BUILT JSON-KEY  BUILT JSON{
    S" humidity" BUILT JSON-KEY  BUILT JSON#
    S" time" BUILT JSON-KEY  S" " TIME>S BUILT JSON$
    BUILT }JSON ;

: JSON-DAY ( stats -- )
    {: stats :}
    BUILT JSON{
    S" station" BUILT JSON-KEY  stats DAILY.NAME 2@ BUILT JSON$
    S" day" BUILT JSON-KEY  stats DAILY.TIME @ S" %F" TIME>S BUILT JSON$
    S" readings" BUILT JSON-KEY  stats DAILY.COUNT @ BUILT JSON#
    stats DAILY.LOWEST-TIME @  stats DAILY.LOWEST @  S" lowest" JSON-EXTREME
    stats DAILY.HIGHEST-TIME @  stats DAILY.HIGHEST @  S" highest" JSON-EXTREME
    S" mean" BUILT JSON-KEY  stats DAILY.MEAN BUILT JSON#
    S" median" BUILT JSON-KEY  stats DAILY.MEDIAN BUILT JSON#
    BUILT }JSON
    BUILT $@ TYPE CR ;

: .DAY ( addr u n -- )
    DAILY [: [: READ-DAY  AS-JSON @ IF  JSON-DAY  ELSE  DAY-TEMPLATE TABULATED  THEN ;] SCOPE-EXECUTE ;] ALLOCATE-EXECUTE ;

: KEPT ( addr1 u1 addr2 u2 -- addr2 u3 )  {: from len buffer limit :}  from buffer len limit MIN  DUP >R MOVE  buffer R> ;

: DAY-REQUEST ( -- addr u n )
    1 GROUP PAD 33 KEPT  2 GROUP PAD 40 + 11 KEPT  {: name len date dlen :}
    name len STATION-NAME? 0= IF  -24 name len S" Requires a station's name of lowercase letters, digits and hyphens, not %s." FORMAT THROW$  THEN
    date dlen S" ^\d{4}-\d{2}-\d{2}$" MATCH? IF  date dlen S>TIME? IF  name len ROT EXIT  THEN  DROP  THEN
    -24 date dlen S" Requires a day such as 2026-12-14, not %s." FORMAT THROW$ ;

: .HELP ( -- )
    AS-JSON @ 0= IF  HELP-TEMPLATE TABULATED EXIT  THEN
    BUILT JSON{  S" requests" BUILT JSON-KEY  BUILT JSON[
    S" latest" BUILT JSON$  S" stations" BUILT JSON$  S" day STATION DATE" BUILT JSON$  S" help" BUILT JSON$  S" quit" BUILT JSON$
    BUILT ]JSON  BUILT }JSON  BUILT $@ TYPE CR ;

: ANSWERED ( addr u -- )
    BUILT $FREE  TRIM
    2DUP S" json " STRING-PREFIX? DUP AS-JSON !  IF  5 /STRING TRIM  THEN
    2DUP S" latest" COMPARE 0= IF  2DROP .LATEST EXIT  THEN
    2DUP S" stations" COMPARE 0= IF  2DROP .STATIONS EXIT  THEN
    2DUP S" help" COMPARE 0= IF  2DROP .HELP EXIT  THEN
    2DUP S" ^day\s+(\S+)\s+(\S+)$" MATCH? IF  2DROP DAY-REQUEST .DAY EXIT  THEN
    -24 -ROT S" Unknown request: %s. Try help." FORMAT THROW$ ;

: .ERROR ( n -- )
    ERROR$  AS-JSON @ 0= IF  ." error: " TYPE CR EXIT  THEN
    BUILT $FREE  BUILT JSON{  S" error" BUILT JSON-KEY  BUILT JSON$  BUILT }JSON  BUILT $@ TYPE CR ;

: ENDED ( -- )  AS-JSON @ 0= IF  CR  THEN  BUILT $FREE ;

: ANSWER ( addr u -- addr2 u2 )
    [: ANSWERED ENDED ;] ['] >STRING-EXECUTE CATCH ?DUP IF
        NIP NIP NIP  DUP -299 = OVER -28 = OR IF  THROW  THEN
        [: .ERROR ENDED ;] >STRING-EXECUTE
    THEN ;

PREVIOUS

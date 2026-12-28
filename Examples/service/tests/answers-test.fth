REQUIRE ../answers.fth

: TEST-TEMPLATES ( -- addr u )  S" ../templates" ;
TEST-TEMPLATES TO TEMPLATE-FOLDER
LOAD-TEMPLATES
: DATA ( -- addr u )  S" data" ;
DATA TO FOLDER

MEMORY-SYSTEM VALUE READINGS
: WRITE-READINGS ( -- )
    DATA MAKE-DIR THROW
    S\" 2026-12-13T23:59:00Z,garden,50\n" S" data/2026-12-13.csv.gz" APPEND-READINGS
    S\" 2026-12-14T09:30:00Z,garden,52\n2026-12-14T09:30:00Z,shed,47\n2026-12-14T09:31:00Z,garden,59\n" S" data/2026-12-14.csv.gz" APPEND-READINGS
    S\" 2026-12-14T09:31:00Z,shed,40\n2026-12-14T09:32:00Z,garden,66\n" S" data/2026-12-14.csv.gz" APPEND-READINGS
    S" not readings" S" data/notes.txt" SPIT-FILE ;
READINGS ' WRITE-READINGS FILE-SYSTEM-EXECUTE

VARIABLE ANSWERED-TEXT
: ASKED ( addr u -- addr2 u2 )  ['] ANSWER READINGS SWAP FILE-SYSTEM-EXECUTE  OVER >R ANSWERED-TEXT $!  R> FREE THROW  ANSWERED-TEXT $@ ;

TESTING latest and stations

T{ S" latest" ASKED S\" Latest readings, on 2026-12-14\nStation  Humidity  Time\ngarden        66%  09:32 UTC\nshed          40%  09:31 UTC\n\n" STR= -> TRUE }T
T{ S"   latest  " ASKED S\" Latest readings, on 2026-12-14\n" STRING-PREFIX? -> TRUE }T
T{ S" json latest" ASKED S\" {\"day\":\"2026-12-14\",\"stations\":[{\"name\":\"garden\",\"humidity\":66,\"time\":\"2026-12-14T09:32:00Z\"},{\"name\":\"shed\",\"humidity\":40,\"time\":\"2026-12-14T09:31:00Z\"}]}\n" STR= -> TRUE }T
T{ S" stations" ASKED S\" Stations, on 2026-12-14\nStation  Readings\ngarden          3\nshed            2\n\n" STR= -> TRUE }T
T{ S" json stations" ASKED S\" {\"day\":\"2026-12-14\",\"stations\":[{\"name\":\"garden\",\"readings\":3},{\"name\":\"shed\",\"readings\":2}]}\n" STR= -> TRUE }T

TESTING day

T{ S" day garden 2026-12-14" ASKED S\" garden on 2026-12-14, 3 readings\nLowest   52%  at 09:30 UTC\nHighest  66%  at 09:32 UTC\nMean     59%\nMedian   59%\n\n" STR= -> TRUE }T
T{ S" json day shed 2026-12-14" ASKED S\" {\"station\":\"shed\",\"day\":\"2026-12-14\",\"readings\":2,\"lowest\":{\"humidity\":40,\"time\":\"2026-12-14T09:31:00Z\"},\"highest\":{\"humidity\":47,\"time\":\"2026-12-14T09:30:00Z\"},\"mean\":44,\"median\":44}\n" STR= -> TRUE }T
T{ S" day garden 2026-12-13" ASKED S\" garden on 2026-12-13, 1 reading\n" STRING-PREFIX? -> TRUE }T

TESTING errors as answers

T{ S" day garden 2026-12-15" ASKED S\" error: No readings on 2026-12-15.\n\n" STR= -> TRUE }T
T{ S" day porch 2026-12-14" ASKED S\" error: No readings from porch on 2026-12-14.\n\n" STR= -> TRUE }T
T{ S" json day Porch 2026-12-14" ASKED S\" {\"error\":\"Requires a station's name of lowercase letters, digits and hyphens, not Porch.\"}\n" STR= -> TRUE }T
T{ S" day garden yesterday" ASKED S\" error: Requires a day such as 2026-12-14, not yesterday.\n\n" STR= -> TRUE }T
T{ S" day garden 2026-13-40" ASKED S\" error: Requires a day such as 2026-12-14, not 2026-13-40.\n\n" STR= -> TRUE }T
T{ S" day garden" ASKED S\" error: Unknown request: day garden. Try help.\n\n" STR= -> TRUE }T
T{ S" weather" ASKED S\" error: Unknown request: weather. Try help.\n\n" STR= -> TRUE }T
T{ S\" json \"latest\"" ASKED S\" {\"error\":\"Unknown request: \\\"latest\\\". Try help.\"}\n" STR= -> TRUE }T

MEMORY-SYSTEM VALUE NOTHING
: EMPTY-FOLDER ( -- )  DATA MAKE-DIR THROW ;
NOTHING ' EMPTY-FOLDER FILE-SYSTEM-EXECUTE
: ASKED-NOTHING ( addr u -- addr2 u2 )  ['] ANSWER NOTHING SWAP FILE-SYSTEM-EXECUTE  OVER >R ANSWERED-TEXT $!  R> FREE THROW  ANSWERED-TEXT $@ ;
T{ S" latest" ASKED-NOTHING S\" error: There are no readings yet.\n\n" STR= -> TRUE }T
T{ S" json stations" ASKED-NOTHING S\" {\"error\":\"There are no readings yet.\"}\n" STR= -> TRUE }T

MEMORY-SYSTEM VALUE DAMAGED
: DAMAGE ( -- )  DATA MAKE-DIR THROW  S\" 2026-12-14T09:30:00Z,garden,wet\n" S" data/2026-12-14.csv.gz" APPEND-READINGS ;
DAMAGED ' DAMAGE FILE-SYSTEM-EXECUTE
: ASKED-DAMAGED ( addr u -- addr2 u2 )  ['] ANSWER DAMAGED SWAP FILE-SYSTEM-EXECUTE  OVER >R ANSWERED-TEXT $!  R> FREE THROW  ANSWERED-TEXT $@ ;
T{ S" latest" ASKED-DAMAGED S\" error: readings: Row 2 of data/2026-12-14.csv.gz isn't a reading.\n\n" STR= -> TRUE }T

TESTING help

T{ S" help" ASKED S\" Requests, one to a line:\nlatest            The latest reading from each station\n" STRING-PREFIX? -> TRUE }T
T{ S" json help" ASKED S\" {\"requests\":[\"latest\",\"stations\",\"day STATION DATE\",\"help\",\"quit\"]}\n" STR= -> TRUE }T

READINGS FREE THROW
NOTHING FREE THROW
DAMAGED FREE THROW
ANSWERED-TEXT $FREE

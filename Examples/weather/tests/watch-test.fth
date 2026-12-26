REQUIRE ../recorder.fth

VARIABLE LOGGED
: QUIETLY ( i*x xt -- j*x )
    LOGGED $FREE  LOGGED $>FILE TO LOG-FID
    CATCH  LOG-FID CLOSE-FILE THROW  STDERR TO LOG-FID  THROW ;
S" 2026-12-14T09:30:00Z" S>TIME? DROP CONSTANT MORNING
MORNING VALUE START
: IN-THE-MORNING ( i*x xt -- j*x )  START SWAP FAKE-CLOCK-EXECUTE ;
MEMORY-SYSTEM VALUE DISKLESS
: ON-DISKLESS ( i*x xt -- j*x )  DISKLESS SWAP FILE-SYSTEM-EXECUTE ;
: WATCHED ( i*x xt -- j*x )  DISKLESS FREE THROW  MEMORY-SYSTEM TO DISKLESS  ['] ON-DISKLESS ['] IN-THE-MORNING QUIETLY ;
: LOG-LINES ( -- addr u )  LOGGED $@ ;
1 CHANNEL VALUE STOPS
: DATA ( -- addr u )  S" data" ;
DATA TO FOLDER
: PLAN ( ms1 ms2 n ms3 -- )  TO SAVE-EVERY  TO QUOTA  TO PATIENCE  TO INTERVAL ;

VARIABLE SEEN
: NOTE-READING ( n1 n2 addr u -- )  {: when humidity name len :}  when S" %T" TIME>S  name len  humidity  S" %s %s %d|" FORMAT SEEN $+! ;
: NOTE-READINGS ( addr u -- )  ['] NOTE-READING EACH-READING ;
: SAVED ( addr u -- addr2 u2 )  SEEN $FREE  ['] NOTE-READINGS ON-DISKLESS  SEEN $@ ;
: SAVED? ( addr u -- flag )  ['] FILE-EXISTS? ON-DISKLESS ;

: SITES-OF ( station addr u -- sites )  1 NEW-SITES  DUP >R  -ROT NEW-SITE SITE.STATION !  R> ;
: WATCH-ONE ( station addr u -- )  [: SITES-OF STOPS WATCH ;] SCOPE-EXECUTE ;

TESTING WATCH-STATIONS

: WATCH-GARDEN ( -- )  S" garden" 9600 STOPS WATCH-STATIONS ;
1000 5000 3 300000 PLAN
T{ ' WATCH-GARDEN WATCHED -> }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=garden humidity=52\n2026-12-14T09:30:01Z INFO Reading station=garden humidity=59\n2026-12-14T09:30:02Z INFO Reading station=garden humidity=66\n2026-12-14T09:30:02Z INFO Saved readings=3 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:02Z INFO Stopped readings=3 reason=done\n" COMPARE -> 0 }T
T{ S" data/2026-12-14.csv.gz" SAVED S" 09:30:00 garden 52|09:30:01 garden 59|09:30:02 garden 66|" COMPARE -> 0 }T

1000 5000 1 300000 PLAN
T{ ' WATCH-GARDEN WATCHED -> }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=garden humidity=52\n2026-12-14T09:30:00Z INFO Saved readings=1 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:00Z INFO Stopped readings=1 reason=done\n" COMPARE -> 0 }T

: WATCH-HOURLY ( -- ms )  COUNTER  WATCH-GARDEN  COUNTER SWAP - ;
3600000 5000 3 300000 PLAN
T{ ' WATCH-HOURLY WATCHED -> 7200000 }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=garden humidity=52\n2026-12-14T09:35:00Z INFO Saved readings=1 file=data/2026-12-14.csv.gz\n2026-12-14T10:30:00Z INFO Reading station=garden humidity=59\n2026-12-14T10:35:00Z INFO Saved readings=1 file=data/2026-12-14.csv.gz\n2026-12-14T11:30:00Z INFO Reading station=garden humidity=66\n2026-12-14T11:30:00Z INFO Saved readings=1 file=data/2026-12-14.csv.gz\n2026-12-14T11:30:00Z INFO Stopped readings=3 reason=done\n" COMPARE -> 0 }T
T{ S" data/2026-12-14.csv.gz" SAVED S" 09:30:00 garden 52|10:30:00 garden 59|11:30:00 garden 66|" COMPARE -> 0 }T

TESTING several stations

: WATCH-TWO ( -- )  S" garden, shed" 9600 STOPS WATCH-STATIONS ;
1000 5000 3 2000 PLAN
T{ ' WATCH-TWO WATCHED -> }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=garden humidity=52\n2026-12-14T09:30:00Z INFO Reading station=shed humidity=63\n2026-12-14T09:30:01Z INFO Reading station=garden humidity=59\n2026-12-14T09:30:01Z INFO Reading station=shed humidity=40\n2026-12-14T09:30:02Z INFO Saved readings=4 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:02Z INFO Reading station=garden humidity=66\n2026-12-14T09:30:02Z INFO Reading station=shed humidity=47\n2026-12-14T09:30:02Z INFO Saved readings=2 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:02Z INFO Stopped readings=6 reason=done\n" COMPARE -> 0 }T
T{ S" data/2026-12-14.csv.gz" SAVED S" 09:30:00 garden 52|09:30:00 shed 63|09:30:01 garden 59|09:30:01 shed 40|09:30:02 garden 66|09:30:02 shed 47|" COMPARE -> 0 }T

TESTING readings on either side of midnight

S" 2026-12-14T23:59:58Z" S>TIME? DROP CONSTANT LATE-NIGHT
1000 5000 4 300000 PLAN
LATE-NIGHT TO START
T{ ' WATCH-GARDEN WATCHED -> }T
MORNING TO START
T{ LOG-LINES S\" 2026-12-14T23:59:58Z INFO Reading station=garden humidity=52\n2026-12-14T23:59:59Z INFO Reading station=garden humidity=59\n2026-12-15T00:00:00Z INFO Saved readings=2 file=data/2026-12-14.csv.gz\n2026-12-15T00:00:00Z INFO Reading station=garden humidity=66\n2026-12-15T00:00:01Z INFO Reading station=garden humidity=43\n2026-12-15T00:00:01Z INFO Saved readings=2 file=data/2026-12-15.csv.gz\n2026-12-15T00:00:01Z INFO Stopped readings=4 reason=done\n" COMPARE -> 0 }T
T{ S" data/2026-12-14.csv.gz" SAVED S" 23:59:58 garden 52|23:59:59 garden 59|" COMPARE -> 0 }T
T{ S" data/2026-12-15.csv.gz" SAVED S" 00:00:00 garden 66|00:00:01 garden 43|" COMPARE -> 0 }T

TESTING a station that's slow to answer

VARIABLE INNER
BEGIN-IMPLEMENTATION SLUGGISH-STATION
    STATION IMPLEMENTATION
    : HUMIDITY ( addr -- percent )  600 MS  @ HUMIDITY ;
    : CLOSE-STATION ( addr -- )  @ DISCONNECT ;
END-IMPLEMENTATION

: WATCH-SLUGGISH ( -- )  42 SIMULATE INNER !  INNER SLUGGISH-STATION S" porch" WATCH-ONE ;
1000 5000 3 300000 PLAN
T{ ' WATCH-SLUGGISH WATCHED -> }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=porch humidity=52\n2026-12-14T09:30:01Z INFO Reading station=porch humidity=59\n2026-12-14T09:30:02Z INFO Reading station=porch humidity=66\n2026-12-14T09:30:02Z INFO Saved readings=3 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:02Z INFO Stopped readings=3 reason=done\n" COMPARE -> 0 }T
T{ S" data/2026-12-14.csv.gz" SAVED S" 09:30:00 porch 52|09:30:01 porch 59|09:30:02 porch 66|" COMPARE -> 0 }T

1000 500 3 300000 PLAN
T{ ' WATCH-SLUGGISH WATCHED -> }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z WARN Missed a reading station=porch reason=timeout\n2026-12-14T09:30:01Z WARN Missed a reading station=porch reason=timeout\n2026-12-14T09:30:02Z WARN Missed a reading station=porch reason=timeout\n2026-12-14T09:30:02Z INFO Stopped readings=0 reason=done\n" COMPARE -> 0 }T
T{ S" data/2026-12-14.csv.gz" SAVED? -> FALSE }T

TESTING a station whose answers are garbled

BEGIN-IMPLEMENTATION SMUDGED-STATION
    STATION IMPLEMENTATION
    : HUMIDITY ( addr -- percent )  1 OVER +!  @  DUP 2 = IF  GARBLED THROW  THEN  60 + ;
    : CLOSE-STATION ( addr -- )  DROP ;
END-IMPLEMENTATION

VARIABLE SMUDGES
: WATCH-SMUDGED ( -- )  0 SMUDGES !  SMUDGES SMUDGED-STATION S" roof" WATCH-ONE ;
1000 5000 3 300000 PLAN
T{ ' WATCH-SMUDGED WATCHED -> }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=roof humidity=61\n2026-12-14T09:30:01Z WARN Missed a reading station=roof reason=garbled\n2026-12-14T09:30:02Z INFO Reading station=roof humidity=63\n2026-12-14T09:30:02Z INFO Saved readings=2 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:02Z INFO Stopped readings=2 reason=done\n" COMPARE -> 0 }T

TESTING a station that fails

BEGIN-IMPLEMENTATION FLAKY-STATION
    STATION IMPLEMENTATION
    : HUMIDITY ( addr -- percent )  1 OVER +!  @  DUP 3 = IF  SILENT THROW  THEN  60 + ;
    : CLOSE-STATION ( addr -- )  TRUE SWAP ! ;
END-IMPLEMENTATION

VARIABLE FLAKES
: WATCH-FLAKY ( -- )  0 FLAKES !  FLAKES FLAKY-STATION S" shed" WATCH-ONE ;
1000 5000 5 300000 PLAN
T{ ' WATCH-FLAKY ' WATCHED CATCH NIP -> SILENT }T
T{ SILENT ERROR$ S" Unable to read the shed station: The station stopped answering." COMPARE -> 0 }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=shed humidity=61\n2026-12-14T09:30:01Z INFO Reading station=shed humidity=62\n2026-12-14T09:30:02Z INFO Saved readings=2 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:02Z ERROR Stopped readings=2 reason=failed\n" COMPARE -> 0 }T
T{ S" data/2026-12-14.csv.gz" SAVED S" 09:30:00 shed 61|09:30:01 shed 62|" COMPARE -> 0 }T
T{ FLAKES @ -> TRUE }T

: WATCH-BOTH ( -- )  0 FLAKES !  [: 2 NEW-SITES  FLAKES FLAKY-STATION OVER S" shed" NEW-SITE SITE.STATION !  42 SIMULATE OVER S" garden" NEW-SITE SITE.STATION !  STOPS WATCH ;] SCOPE-EXECUTE ;
T{ ' WATCH-BOTH ' WATCHED CATCH NIP -> SILENT }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=shed humidity=61\n2026-12-14T09:30:00Z INFO Reading station=garden humidity=52\n2026-12-14T09:30:01Z INFO Reading station=shed humidity=62\n2026-12-14T09:30:01Z INFO Reading station=garden humidity=59\n2026-12-14T09:30:02Z INFO Saved readings=4 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:02Z ERROR Stopped readings=4 reason=failed\n" COMPARE -> 0 }T
T{ FLAKES @ -> TRUE }T
T{ ' WATCH-GARDEN WATCHED -> }T

TESTING a watch that's stopped

: WATCH-STOPPED ( -- n )  [: 1500 ['] WATCH-GARDEN TIMEOUT-EXECUTE ;] CATCH ;
1000 5000 0 300000 PLAN
T{ ' WATCH-STOPPED WATCHED -> -292 }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=garden humidity=52\n2026-12-14T09:30:01Z INFO Reading station=garden humidity=59\n2026-12-14T09:30:01Z INFO Saved readings=2 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:01Z ERROR Stopped readings=2 reason=failed\n" COMPARE -> 0 }T

TESTING a watch that's stopped by a signal

TASK STOPPER  STOPPER CONSTRUCT
: STOP-AFTER ( ms -- )  MS  15 STOPS SEND ;
: UNTIL-STOPPED ( i*x xt -- j*x ms )  COUNTER >R  2500 1 ['] STOP-AFTER STOPPER START-TASK-WITH  EXECUTE  STOPPER JOIN  COUNTER R> - ;
: WATCH-SIGNALLED ( -- ms )  ['] WATCH-TWO UNTIL-STOPPED ;
1000 5000 0 300000 PLAN
T{ ' WATCH-SIGNALLED WATCHED -> 2500 }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z INFO Reading station=garden humidity=52\n2026-12-14T09:30:00Z INFO Reading station=shed humidity=63\n2026-12-14T09:30:01Z INFO Reading station=garden humidity=59\n2026-12-14T09:30:01Z INFO Reading station=shed humidity=40\n2026-12-14T09:30:02Z INFO Reading station=garden humidity=66\n2026-12-14T09:30:02Z INFO Reading station=shed humidity=47\n2026-12-14T09:30:02Z INFO Saved readings=6 file=data/2026-12-14.csv.gz\n2026-12-14T09:30:02Z INFO Stopped readings=6 reason=signal signal=15\n" COMPARE -> 0 }T
T{ S" data/2026-12-14.csv.gz" SAVED S" 09:30:00 garden 52|09:30:00 shed 63|09:30:01 garden 59|09:30:01 shed 40|09:30:02 garden 66|09:30:02 shed 47|" COMPARE -> 0 }T

TESTING a watch that's stopped while the station doesn't answer

VARIABLE UNPLUGGED
BEGIN-IMPLEMENTATION MUTE-BOARD
    READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u1 unplugged -- u2 ior )  DROP 2DROP  3600000 MS  0 0 ;
    : WRITE-FILE ( addr u unplugged -- ior )  DROP 2DROP 0 ;
    : FLUSH-FILE ( unplugged -- ior )  DROP 0 ;
    : CLOSE-FILE ( unplugged -- ior )  TRUE SWAP !  0 ;
END-IMPLEMENTATION

: WATCH-MUTE ( -- )  FALSE UNPLUGGED !  UNPLUGGED MUTE-BOARD ATTACH S" cellar" WATCH-ONE ;
: WATCH-MUTE-STOPPED ( -- ms )  ['] WATCH-MUTE UNTIL-STOPPED ;
1000 3600000 0 300000 PLAN
T{ ' WATCH-MUTE-STOPPED WATCHED UNPLUGGED @ -> 2500 TRUE }T
T{ LOG-LINES S\" 2026-12-14T09:30:02Z INFO Stopped readings=0 reason=signal signal=15\n" COMPARE -> 0 }T

1000 500 2 300000 PLAN
T{ ' WATCH-MUTE WATCHED UNPLUGGED @ -> TRUE }T
T{ LOG-LINES S\" 2026-12-14T09:30:00Z WARN Missed a reading station=cellar reason=timeout\n2026-12-14T09:30:01Z WARN Missed a reading station=cellar reason=timeout\n2026-12-14T09:30:01Z INFO Stopped readings=0 reason=done\n" COMPARE -> 0 }T

STOPS FREE THROW
DISKLESS FREE THROW
LOGGED $FREE
SEEN $FREE

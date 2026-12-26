REQUIRE sampler.fth

: DEFAULT-FOLDER ( -- addr u )  S" readings" ;
DEFAULT-FOLDER 2VALUE FOLDER
300000 VALUE SAVE-EVERY
1440 CONSTANT #RECENT

VARIABLE BATCH
VARIABLE BATCHED
VARIABLE BATCH-DAY
VARIABLE TAKEN

: DAY ( n1 -- n2 )  86400 / ;

: SAVE ( -- )
    BATCHED @ 0= IF  EXIT  THEN
    BATCH $@  BATCH-DAY @ FOLDER READINGS-PATH  APPEND-READINGS
    BATCHED @ S" readings" LOG-FIELD#  BATCH-DAY @ FOLDER READINGS-PATH S" file" LOG-FIELD  S" Saved" LOG-INFO
    BATCH $FREE  0 BATCHED ! ;

: KEEP ( n1 n2 addr u -- )
    [: BATCH $>FILE  DUP CLOSE-LATER DROP  WRITE-READING THROW ;] SCOPE-EXECUTE
    1 BATCHED +! ;

: REMEMBER ( n1 n2 vector -- )
    {: when humidity recent :}
    when recent PUSH  humidity recent PUSH
    recent @ #RECENT 2* > IF  0 recent REMOVE-NTH DROP  0 recent REMOVE-NTH DROP  THEN ;

: NOTED ( n site -- )
    {: humidity site | when :}
    NOW TO when
    BATCHED @ IF  BATCH-DAY @ DAY  when DAY <> IF  SAVE  THEN  THEN
    BATCHED @ 0= IF  when BATCH-DAY !  THEN
    when humidity site SITE.NAME 2@ KEEP
    when humidity site SITE.RECENT @ REMEMBER
    1 TAKEN +!
    site SITE.NAME 2@ S" station" LOG-FIELD  humidity S" humidity" LOG-FIELD#  S" Reading" LOG-INFO ;

: MISSED ( n site -- )
    SITE.NAME 2@ S" station" LOG-FIELD
    -292 = IF  S" timeout"  ELSE  S" garbled"  THEN  S" reason" LOG-FIELD
    S" Missed a reading" LOG-WARN ;

: SITE-OF ( channel sites -- site )
    {: channel sites :}
    sites #SITES 0 ?DO
        sites I SITE#  DUP SITE.READINGS @ channel = IF  UNLOOP EXIT  THEN  DROP
    LOOP  0 ;

: TAKE ( site -- )
    DUP SITE.READINGS @ RECEIVE 0= IF  DROP TRUE SWAP SITE.DONE !  EXIT  THEN
    DUP 0< IF  SWAP MISSED  ELSE  SWAP NOTED  THEN ;

: DONE? ( sites -- flag )  TRUE SWAP [: SITE.DONE @ AND ;] EACH-SITE ;

: WAIT-FOR ( sites stop saving -- channel )
    {: sites stop saving :}
    stop saving 2  sites #SITES 0 ?DO
        sites I SITE#  DUP SITE.DONE @ IF  DROP  ELSE  SITE.READINGS @ SWAP 1+  THEN
    LOOP  -1 WAIT-CHANNELS ;

: RECORD ( sites stop saving -- n )
    {: sites stop saving :}
    BEGIN  sites DONE? 0= WHILE
        sites stop saving WAIT-FOR
        DUP stop = IF  RECEIVE DROP  sites STOP-SAMPLERS  EXIT  THEN
        DUP saving = IF  RECEIVE 2DROP  SAVE  ELSE  sites SITE-OF TAKE  THEN
    REPEAT  0 ;

: SUPERVISED ( sites stop saving -- n )  2 PICK START-SAMPLERS  RECORD ;

: SUPERVISE ( sites stop -- n )  SAVE-EVERY [: ['] SUPERVISED TASK-GROUP-EXECUTE ;] TICKER-EXECUTE ;

: STOPPED ( n -- )
    TAKEN @ S" readings" LOG-FIELD#
    DUP 0< IF  DROP  S" failed" S" reason" LOG-FIELD  S" Stopped" LOG-ERROR  EXIT  THEN
    ?DUP IF  S" signal" S" reason" LOG-FIELD  S" signal" LOG-FIELD#  ELSE  S" done" S" reason" LOG-FIELD  THEN
    S" Stopped" LOG-INFO ;

: FINISH ( addr -- )  SAVE  @ STOPPED ;

: PREPARE ( -- )
    0 TAKEN !  0 BATCHED !  BATCH $FREE
    FOLDER MAKE-DIR ?DUP IF  FOLDER S" Unable to make the folder %s." FORMAT THROW$  THEN ;

VARIABLE OUTCOME

: WATCH ( sites stop -- )
    PREPARE  -1 OUTCOME !
    [: OUTCOME ['] FINISH EXECUTE-LATER DROP  SUPERVISE OUTCOME ! ;] SCOPE-EXECUTE ;

: WATCHING ( stop sites -- )  SWAP WATCH ;

: WATCH-STATIONS ( addr u baud stop -- )  {: addr u baud stop :}  stop addr u baud ['] WATCHING CONNECTED ;

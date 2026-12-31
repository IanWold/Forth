REQUIRE tester.fth

VARIABLE RT-PATH
VARIABLE RT-SHM
MEMORY-SYSTEM VALUE RT-MEMORY
TASK RT-WORKER  RT-WORKER CONSTRUCT
0 CHANNEL VALUE RT-GATE

: RT-HOLDS? ( addr1 u1 addr2 u2 -- flag )  2SWAP SLURP-FILE 2DUP 2>R STR= 2R> DROP FREE THROW ;
: RT-SAYS? ( addr1 u1 addr2 u2 -- flag )  2SWAP SH-GET 2DUP 2>R STR= 2R> DROP FREE THROW ;
: RT-HIDDEN ( addr u -- n )
    0 -ROT OPEN-DIR THROW >R
    BEGIN PAD 256 R@ READ-DIR THROW WHILE  DROP PAD C@ [CHAR] . = IF 1+ THEN  REPEAT DROP
    R> CLOSE-DIR THROW ;
: RT-SETTLE ( -- )  10 0 DO PAUSE RT-WORKER TASK-STATE TASK-WAITING = IF LEAVE THEN LOOP ;
: RT-SHM-NAME ( -- )  TEMP-FILE 2DUP DELETE-FILE THROW  BASENAME S" /dev/shm" 2SWAP PATH-JOIN RT-SHM $! ;
: RT-ROOT? ( -- flag )  S" test $(id -u) = 0" SYSTEM $? 0= ;

TESTING REPLACE-FILE

T{ S" replacing" MAKE-DIR -> 0 }T
T{ S" Draft" S" replacing/draft.txt" SPIT-FILE  S" Final" S" replacing/final.txt" SPIT-FILE -> }T
T{ S" replacing/draft.txt" S" replacing/final.txt" REPLACE-FILE -> 0 }T
T{ S" replacing/final.txt" S" Draft" RT-HOLDS?  S" replacing/draft.txt" FILE-EXISTS? -> TRUE FALSE }T
T{ S" Moved" S" replacing/draft.txt" SPIT-FILE  S" replacing/draft.txt" S" replacing/new.txt" REPLACE-FILE  S" replacing/new.txt" S" Moved" RT-HOLDS? -> 0 TRUE }T
T{ S" replacing/missing.txt" S" replacing/final.txt" REPLACE-FILE  S" replacing/final.txt" S" Draft" RT-HOLDS? -> -307 TRUE }T
T{ S" replacing/final.txt" S" replacing/final.txt" REPLACE-FILE  S" replacing/final.txt" S" Draft" RT-HOLDS? -> 0 TRUE }T
T{ S" replacing/sub" MAKE-DIR  S" replacing/sub" S" replacing/moved-sub" REPLACE-FILE  S" replacing/sub" DIR-EXISTS? -> 0 -307 TRUE }T
T{ S" replacing/new.txt" S" replacing/sub" REPLACE-FILE  S" replacing/new.txt" S" replacing/no-such/new.txt" REPLACE-FILE  S" replacing/new.txt" FILE-EXISTS? -> -307 -307 TRUE }T
T{ S" replacing/new.txt" S" replacing/final.txt" RENAME-FILE  S" replacing/final.txt" S" Draft" RT-HOLDS? -> -72 TRUE }T
T{ ' REPLACE-FILE CATCH -> -4 }T

S" /dev/shm" DIR-EXISTS? [IF]
    T{ RT-SHM-NAME  S" Elsewhere" RT-SHM $@ SPIT-FILE  RT-SHM $@ S" replacing/final.txt" REPLACE-FILE -> -307 }T
    T{ RT-SHM $@ S" Elsewhere" RT-HOLDS?  S" replacing/final.txt" S" Draft" RT-HOLDS? -> TRUE TRUE }T
[THEN]

: RT-MEMORY-RENAME ( -- ior1 ior2 flag1 flag2 )
    S" Kept" S" kept.txt" SPIT-FILE  S" Other" S" other.txt" SPIT-FILE
    S" other.txt" S" kept.txt" REPLACE-FILE  S" missing.txt" S" kept.txt" REPLACE-FILE
    S" kept.txt" S" Other" RT-HOLDS?  S" other.txt" FILE-EXISTS? ;

T{ RT-MEMORY ' RT-MEMORY-RENAME FILE-SYSTEM-EXECUTE -> 0 -307 TRUE FALSE }T

TESTING REPLACE-FILE-EXECUTE

: RT-NEW ( fileid -- )  S" New settings" ROT WRITE-FILE THROW ;
: RT-BAD ( fileid -- )  S" Half" ROT WRITE-FILE THROW  5 THROW ;
: RT-CAUGHT ( addr u fam xt -- n )  ['] REPLACE-FILE-EXECUTE CATCH  DUP IF >R 2DROP 2DROP R> THEN ;
: RT-READ-BACK ( fileid -- u )  >R  S" round" R@ WRITE-FILE THROW  0. R@ REPOSITION-FILE THROW  PAD 80 R> READ-FILE THROW ;
: RT-BYTE ( fileid -- )  200 PAD C!  PAD 1 ROT WRITE-FILE THROW ;
: RT-CLOSE-EARLY ( fileid -- )  CLOSE-FILE THROW ;
: RT-PULL-AWAY ( fileid -- )  DROP  S" replacing/doomed" DELETE-TREE THROW ;
: RT-SYNCED ( fileid -- )  S" Durable" 2 PICK WRITE-FILE THROW  SYNC-FILE THROW ;

T{ S" Old settings" S" replacing/settings.txt" SPIT-FILE -> }T
T{ S" replacing/settings.txt" W/O ' RT-NEW REPLACE-FILE-EXECUTE  S" replacing/settings.txt" S" New settings" RT-HOLDS?  S" replacing" RT-HIDDEN -> TRUE 0 }T
T{ S" replacing/settings.txt" W/O ' RT-BAD RT-CAUGHT  S" replacing/settings.txt" S" New settings" RT-HOLDS?  S" replacing" RT-HIDDEN -> 5 TRUE 0 }T
T{ S" replacing/fresh.txt" W/O ' RT-NEW REPLACE-FILE-EXECUTE  S" replacing/fresh.txt" S" New settings" RT-HOLDS? -> TRUE }T
T{ S" replacing/plain.txt" W/O CREATE-FILE THROW CLOSE-FILE THROW  S" replacing/fresh.txt" FILE-MODE THROW  S" replacing/plain.txt" FILE-MODE THROW = -> TRUE }T
T{ S" replacing/unmade.txt" W/O ' RT-BAD RT-CAUGHT  S" replacing/unmade.txt" FILE-EXISTS?  S" replacing" RT-HIDDEN -> 5 FALSE 0 }T
T{ S" replacing/rw.txt" R/W ' RT-READ-BACK REPLACE-FILE-EXECUTE  PAD SWAP S" round" STR= -> TRUE }T
T{ S" replacing/byte.bin" W/O BIN ' RT-BYTE REPLACE-FILE-EXECUTE -> }T
T{ S" replacing/byte.bin" R/O BIN OPEN-FILE THROW  DUP PAD 10 ROT READ-FILE THROW  PAD C@  ROT CLOSE-FILE -> 1 200 0 }T
T{ S" replacing/settings.txt" W/O ' RT-SYNCED REPLACE-FILE-EXECUTE  S" replacing/settings.txt" S" Durable" RT-HOLDS? -> TRUE }T

T{ 416 S" replacing/settings.txt" SET-FILE-MODE  S" replacing/settings.txt" W/O ' RT-NEW REPLACE-FILE-EXECUTE  S" replacing/settings.txt" FILE-MODE -> 0 416 0 }T
T{ 493 S" replacing/settings.txt" SET-FILE-MODE  S" replacing/settings.txt" W/O ' RT-NEW REPLACE-FILE-EXECUTE  S" replacing/settings.txt" FILE-MODE -> 0 493 0 }T
T{ 292 S" replacing/settings.txt" SET-FILE-MODE  S" replacing/settings.txt" W/O ' RT-NEW REPLACE-FILE-EXECUTE  S" replacing/settings.txt" FILE-MODE -> 0 292 0 }T

T{ S" ln -s settings.txt replacing/link.txt && ln -s link.txt replacing/link2.txt && ln -s nowhere.txt replacing/broken.txt" SYSTEM $? -> 0 }T
T{ S" replacing/link.txt" W/O ' RT-SYNCED REPLACE-FILE-EXECUTE  S" replacing/settings.txt" S" Durable" RT-HOLDS? -> TRUE }T
T{ S" readlink replacing/link.txt" S\" settings.txt\n" RT-SAYS?  S" replacing/settings.txt" FILE-MODE -> TRUE 292 0 }T
T{ S" replacing/link2.txt" W/O ' RT-NEW REPLACE-FILE-EXECUTE  S" replacing/settings.txt" S" New settings" RT-HOLDS?  S" readlink replacing/link2.txt" S\" link.txt\n" RT-SAYS? -> TRUE TRUE }T
T{ S" replacing/broken.txt" W/O ' RT-NEW REPLACE-FILE-EXECUTE  S" replacing/nowhere.txt" S" New settings" RT-HOLDS?  S" replacing" RT-HIDDEN -> TRUE 0 }T
T{ 420 S" replacing/settings.txt" SET-FILE-MODE -> 0 }T

S" /dev/shm" DIR-EXISTS? [IF]
    T{ RT-SHM $@ S" ln -s %s replacing/shm-link.txt" FORMAT SYSTEM $? -> 0 }T
    T{ S" replacing/shm-link.txt" W/O ' RT-NEW REPLACE-FILE-EXECUTE  RT-SHM $@ S" New settings" RT-HOLDS?  S" replacing/shm-link.txt" S" New settings" RT-HOLDS?  S" replacing" RT-HIDDEN -> TRUE TRUE 0 }T
    T{ RT-SHM $@ DELETE-FILE -> 0 }T
[THEN]

T{ S" replacing" W/O ' RT-NEW RT-CAUGHT -> -63 }T
T{ S" replacing/no-such/x.txt" W/O ' RT-NEW RT-CAUGHT  S" replacing" RT-HIDDEN -> -63 0 }T
T{ S" replacing/settings.txt" W/O ' RT-CLOSE-EARLY RT-CAUGHT  S" replacing/settings.txt" S" New settings" RT-HOLDS?  S" replacing" RT-HIDDEN -> -62 TRUE 0 }T
T{ S" replacing/doomed" MAKE-DIR  S" replacing/doomed/x.txt" W/O ' RT-PULL-AWAY RT-CAUGHT -> 0 -307 }T
T{ S" replacing/x.txt" W/O 12345 RT-CAUGHT  ' REPLACE-FILE-EXECUTE CATCH -> -256 -4 }T

: RT-MEMORY-REPLACE ( -- n flag1 flag2 )
    S" Old" S" kept.txt" SPIT-FILE  S" kept.txt" W/O ['] RT-NEW REPLACE-FILE-EXECUTE  S" kept.txt" W/O ['] RT-BAD RT-CAUGHT
    S" kept.txt" S" New settings" RT-HOLDS?  S" ." RT-HIDDEN 0= ;

T{ RT-MEMORY ' RT-MEMORY-REPLACE FILE-SYSTEM-EXECUTE -> 5 TRUE TRUE }T
: RT-MEMORY-MODE ( -- mode ior )  S" Old" S" moded.txt" SPIT-FILE  416 S" moded.txt" SET-FILE-MODE THROW  S" moded.txt" W/O ['] RT-NEW REPLACE-FILE-EXECUTE  S" moded.txt" FILE-MODE ;
T{ RT-MEMORY ' RT-MEMORY-MODE FILE-SYSTEM-EXECUTE -> 416 0 }T

: RT-STUCK ( fileid -- )  S" Half" ROT WRITE-FILE THROW  RT-GATE RECEIVE 2DROP ;
: RT-REPLACE-STUCK ( -- )  S" replacing/settings.txt" W/O ['] RT-STUCK REPLACE-FILE-EXECUTE ;
: RT-SLOW ( fileid -- )  S" Half" ROT WRITE-FILE THROW  5000 MS ;
: RT-REPLACE-SLOW ( -- )  S" replacing/settings.txt" W/O ['] RT-SLOW REPLACE-FILE-EXECUTE ;
: RT-TIMED ( -- )  50 ['] RT-REPLACE-SLOW TIMEOUT-EXECUTE ;

T{ ' RT-REPLACE-STUCK RT-WORKER START-TASK RT-SETTLE  S" replacing" RT-HIDDEN  RT-WORKER KILL  S" replacing" RT-HIDDEN -> 1 0 }T
T{ S" replacing/settings.txt" S" New settings" RT-HOLDS?  RT-WORKER TASK-STATE -> TRUE TASK-CANCELLED }T
T{ ' RT-TIMED CATCH  S" replacing" RT-HIDDEN  S" replacing/settings.txt" S" New settings" RT-HOLDS? -> -292 0 TRUE }T

TESTING SYNC-FILE

BEGIN-IMPLEMENTATION RT-REFUSING
    WRITER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  DROP 2DROP 0 ;
    : FLUSH-FILE ( fileid -- ior )  DROP -5 ;
END-IMPLEMENTATION

: RT-MEMORY-SYNC ( -- ior )  S" synced.txt" W/O CREATE-FILE THROW  DUP SYNC-FILE  SWAP CLOSE-FILE THROW ;
: RT-SYNC-IN-TASK ( -- )  S" replacing/task-synced.txt" W/O CREATE-FILE THROW  S" Tasked" 2 PICK WRITE-FILE THROW  DUP SYNC-FILE THROW  CLOSE-FILE THROW ;

T{ S" replacing/synced.txt" W/O CREATE-FILE THROW  S" Kept" 2 PICK WRITE-FILE THROW  DUP SYNC-FILE SWAP CLOSE-FILE -> 0 0 }T
T{ S" replacing/synced.txt" S" Kept" RT-HOLDS? -> TRUE }T
T{ S" replacing/synced.txt" R/W BIN OPEN-FILE THROW  DUP SYNC-FILE SWAP CLOSE-FILE -> 0 0 }T
T{ S" replacing/synced.txt" R/O OPEN-FILE THROW  DUP SYNC-FILE SWAP CLOSE-FILE -> 0 0 }T
T{ S" replacing/synced.txt" R/O OPEN-FILE THROW  DUP CLOSE-FILE DROP SYNC-FILE -> -68 }T
T{ S" text" S>FILE  DUP SYNC-FILE SWAP CLOSE-FILE -> 0 0 }T
T{ 12345 SYNC-FILE  STDOUT SYNC-FILE -> -68 0 }T
T{ 0 RT-REFUSING  DUP SYNC-FILE  SWAP FREE -> -5 0 }T
T{ RT-MEMORY ' RT-MEMORY-SYNC FILE-SYSTEM-EXECUTE -> 0 }T
T{ ' RT-SYNC-IN-TASK RT-WORKER START-TASK  RT-WORKER JOIN  S" replacing/task-synced.txt" S" Tasked" RT-HOLDS? -> TRUE }T
T{ ' SYNC-FILE CATCH -> -4 }T

TESTING TEMP-FILE TEMP-DIR TEMP-FILE-EXECUTE TEMP-DIR-EXECUTE

: RT-INSIDE ( addr u -- flag mode )  2DUP RT-PATH $!  2DUP FILE-EXISTS?  -ROT FILE-MODE THROW ;
: RT-INSIDE-BAD ( addr u -- )  RT-PATH $!  7 THROW ;
: RT-DELETE-ITSELF ( addr u -- )  DELETE-FILE THROW ;
: RT-FILL ( addr u -- flag )
    2DUP RT-PATH $!
    2DUP S" deep/inner" PATH-JOIN MAKE-DIR THROW
    2DUP S" deep/inner/note.txt" PATH-JOIN  S" Note" 2SWAP SPIT-FILE
    PAD 256 GET-DIR S" replacing/outside" PATH-JOIN  2OVER S" ln -s %s %s/link" FORMAT SYSTEM
    S" deep/inner/note.txt" PATH-JOIN FILE-EXISTS? ;
: RT-TEMP-STUCK ( addr u -- )  RT-PATH $!  RT-GATE RECEIVE 2DROP ;
: RT-TEMP-FILE-TASK ( -- )  ['] RT-TEMP-STUCK TEMP-FILE-EXECUTE ;
: RT-TEMP-DIR-TASK ( -- )  ['] RT-TEMP-STUCK TEMP-DIR-EXECUTE ;
: RT-TEMP-SLOW ( addr u -- )  RT-PATH $!  5000 MS ;
: RT-TEMP-TIMED ( -- )  50 [: ['] RT-TEMP-SLOW TEMP-FILE-EXECUTE ;] TIMEOUT-EXECUTE ;

T{ TEMP-FILE RT-PATH $!  RT-PATH $@ BASENAME S" ians-forth-" STRING-PREFIX?  RT-PATH $@ EXTENSION S" .tmp" STR=  RT-PATH $@ DELETE-FILE -> TRUE TRUE 0 }T
T{ TEMP-DIR RT-PATH $!  RT-PATH $@ BASENAME S" ians-forth-" STRING-PREFIX?  RT-PATH $@ DELETE-TREE -> TRUE 0 }T

T{ ' RT-INSIDE TEMP-FILE-EXECUTE  RT-PATH $@ FILE-EXISTS?  RT-PATH $@ BASENAME S" ians-forth-" STRING-PREFIX? -> TRUE 384 FALSE TRUE }T
T{ ' RT-INSIDE-BAD ' TEMP-FILE-EXECUTE CATCH NIP  RT-PATH $@ FILE-EXISTS? -> 7 FALSE }T
T{ ' RT-DELETE-ITSELF TEMP-FILE-EXECUTE -> }T
T{ ' RT-TEMP-FILE-TASK RT-WORKER START-TASK RT-SETTLE  RT-PATH $@ FILE-EXISTS?  RT-WORKER KILL  RT-PATH $@ FILE-EXISTS? -> TRUE FALSE }T
T{ ' RT-TEMP-TIMED CATCH  RT-PATH $@ FILE-EXISTS? -> -292 FALSE }T

T{ S" replacing/outside" MAKE-DIR  S" Outside" S" replacing/outside/keep.txt" SPIT-FILE -> 0 }T
T{ ' RT-FILL TEMP-DIR-EXECUTE  RT-PATH $@ DIR-EXISTS?  S" replacing/outside/keep.txt" FILE-EXISTS? -> TRUE FALSE TRUE }T
T{ ' RT-INSIDE-BAD ' TEMP-DIR-EXECUTE CATCH NIP  RT-PATH $@ DIR-EXISTS? -> 7 FALSE }T
T{ ' RT-TEMP-DIR-TASK RT-WORKER START-TASK RT-SETTLE  RT-PATH $@ DIR-EXISTS?  RT-WORKER KILL  RT-PATH $@ DIR-EXISTS? -> TRUE FALSE }T
T{ ' TEMP-FILE-EXECUTE CATCH -> -4 }T
T{ ' TEMP-DIR-EXECUTE CATCH -> -4 }T
T{ 12345 ' TEMP-FILE-EXECUTE CATCH NIP -> -256 }T

RT-ROOT? 0= [IF]
    : RT-LOCK ( addr u -- )  2DUP RT-PATH $!  2DUP S" locked" PATH-JOIN MAKE-DIR THROW  2DUP S" locked/stuck.txt" PATH-JOIN  S" Stuck" 2SWAP SPIT-FILE  S" chmod 500 %s/locked" FORMAT SYSTEM ;
    T{ ' RT-LOCK ' TEMP-DIR-EXECUTE CATCH NIP  RT-PATH $@ S" locked/stuck.txt" PATH-JOIN FILE-EXISTS? -> -284 TRUE }T
    T{ RT-PATH $@ S" chmod 700 %s/locked" FORMAT SYSTEM  RT-PATH $@ DELETE-TREE -> 0 }T
[THEN]

TESTING DELETE-LATER

: RT-LATER ( -- n flag )  S" replacing/later.txt" DELETE-LATER  S" Soon gone" S" replacing/later.txt" SPIT-FILE  S" replacing/later.txt" FILE-EXISTS? ;
: RT-LATER-FOLDER ( -- )  S" replacing/later-dir/inner" MAKE-DIR THROW  S" Inside" S" replacing/later-dir/inner/a.txt" SPIT-FILE  S" replacing/later-dir" DELETE-LATER DROP ;
: RT-LATER-NOTHING ( -- )  S" replacing/never.txt" DELETE-LATER DROP ;
: RT-LATER-MOVED ( -- )  S" replacing/staged.txt" DELETE-LATER DROP  S" Staged" S" replacing/staged.txt" SPIT-FILE  S" replacing/staged.txt" S" replacing/settings.txt" REPLACE-FILE THROW ;
: RT-SCRATCH ( -- )  S" Scratch" S" replacing/scratch.txt" SPIT-FILE  S" replacing/scratch.txt" DELETE-LATER HAND-OVER ;
: RT-USE-SCRATCH ( -- flag )  ['] RT-SCRATCH SCOPE-EXECUTE  S" replacing/scratch.txt" FILE-EXISTS? ;
: RT-SCRATCH-FAILS ( -- )  RT-SCRATCH  9 THROW ;
: RT-USE-FAILING ( -- n flag )  ['] RT-SCRATCH-FAILS ['] SCOPE-EXECUTE CATCH NIP  S" replacing/scratch.txt" FILE-EXISTS? ;
: RT-KEEP ( -- )  RT-GATE RECEIVE 2DROP ;
: RT-HAND-TO-TASK ( -- )  ['] RT-KEEP RT-WORKER START-TASK  S" replacing/given.txt" DELETE-LATER RT-WORKER GIVE ;
: RT-KEEP-FOR-GOOD ( -- )  S" Kept" S" replacing/kept.txt" SPIT-FILE  S" replacing/kept.txt" DELETE-LATER DISMISS ;
: RT-MOVE-AWAY ( -- )  S" Here" S" replacing/here.txt" SPIT-FILE  S" replacing/here.txt" DELETE-LATER DROP  S" replacing" SET-DIR THROW ;
: RT-MEMORY-LATER ( -- )  S" Brief" S" brief.txt" SPIT-FILE  S" brief.txt" DELETE-LATER DROP ;
: RT-MEMORY-SCOPE ( -- )  RT-MEMORY ['] RT-MEMORY-LATER FILE-SYSTEM-EXECUTE ;
: RT-MEMORY-HAS ( -- flag )  S" brief.txt" FILE-EXISTS? ;

T{ ' RT-LATER SCOPE-EXECUTE  SWAP 0>  S" replacing/later.txt" FILE-EXISTS? -> TRUE TRUE FALSE }T
T{ ' RT-LATER-FOLDER SCOPE-EXECUTE  S" replacing/later-dir" DIR-EXISTS? -> FALSE }T
T{ ' RT-LATER-NOTHING SCOPE-EXECUTE -> }T
T{ ' RT-LATER-MOVED SCOPE-EXECUTE  S" replacing/settings.txt" S" Staged" RT-HOLDS?  S" replacing/staged.txt" FILE-EXISTS? -> TRUE FALSE }T
T{ ' RT-USE-SCRATCH SCOPE-EXECUTE  S" replacing/scratch.txt" FILE-EXISTS? -> TRUE FALSE }T
T{ ' RT-USE-FAILING SCOPE-EXECUTE -> 9 FALSE }T
T{ S" Given" S" replacing/given.txt" SPIT-FILE  ' RT-HAND-TO-TASK SCOPE-EXECUTE  S" replacing/given.txt" FILE-EXISTS? -> TRUE }T
T{ 1 RT-GATE SEND  RT-WORKER JOIN  S" replacing/given.txt" FILE-EXISTS? -> FALSE }T
T{ ' RT-KEEP-FOR-GOOD SCOPE-EXECUTE  S" replacing/kept.txt" FILE-EXISTS? -> TRUE }T
T{ ' RT-MOVE-AWAY SCOPE-EXECUTE  S" here.txt" FILE-EXISTS?  S" .." SET-DIR  S" replacing/here.txt" FILE-EXISTS? -> FALSE 0 FALSE }T
T{ S" Disk" S" brief.txt" SPIT-FILE  ' RT-MEMORY-SCOPE SCOPE-EXECUTE  RT-MEMORY ' RT-MEMORY-HAS FILE-SYSTEM-EXECUTE  S" brief.txt" FILE-EXISTS? -> FALSE TRUE }T
T{ S" brief.txt" DELETE-FILE -> 0 }T
T{ S" " ' DELETE-LATER CATCH NIP NIP  ' DELETE-LATER CATCH -> -24 -4 }T

RT-ROOT? 0= [IF]
    : RT-LATER-LOCKED ( -- )  S" replacing/locked/stuck.txt" DELETE-LATER DROP  S" chmod 500 replacing/locked" SYSTEM ;
    T{ S" replacing/locked" MAKE-DIR  S" Stuck" S" replacing/locked/stuck.txt" SPIT-FILE  ' RT-LATER-LOCKED ' SCOPE-EXECUTE CATCH NIP -> 0 -64 }T
    T{ S" chmod 700 replacing/locked" SYSTEM $? -> 0 }T
[THEN]

T{ S" replacing" DELETE-TREE -> 0 }T
T{ RT-PATH $FREE  RT-SHM $FREE  RT-MEMORY FREE  RT-GATE FREE -> 0 0 }T

CR .( End of replace tests) CR

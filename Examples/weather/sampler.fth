REQUIRE station.fth

TASK SAMPLER  SAMPLER CONSTRUCT

: TAKE-READINGS ( station n readings ticks -- )
    {: station n readings ticks :}
    0 BEGIN
        station HUMIDITY readings SEND  1+
    DUP n <> WHILE
        ticks RECEIVE 2DROP
    REPEAT DROP ;

: SAMPLE ( station ms n readings -- )
    DUP >R  ROT ['] TAKE-READINGS TICKER-EXECUTE  R> CLOSE-CHANNEL ;

: STOPPED ( n addr u -- )  ROT S" readings" LOG-FIELD#  S" reason" LOG-FIELD ;

: INTERRUPTED ( n stop -- )
    RECEIVE DROP  SAMPLER KILL
    SWAP S" signal" STOPPED  S" signal" LOG-FIELD#  S" Stopped" LOG-INFO ;

: RECORD ( readings stop -- )
    {: readings stop :}
    0 BEGIN
        stop readings 2 -1 WAIT-CHANNELS  stop = IF  stop INTERRUPTED EXIT  THEN
        readings RECEIVE
    WHILE
        S" humidity" LOG-FIELD#  S" Reading" LOG-INFO  1+
    REPEAT
    DROP  S" done" STOPPED  S" Stopped" LOG-INFO ;

: SAMPLED ( station ms n stop readings -- )
    SWAP >R  DUP >R  4 ['] SAMPLE SAMPLER START-TASK-WITH  R> R> RECORD ;

: WATCH ( station ms n stop -- )
    4 [: ['] SAMPLED TASK-GROUP-EXECUTE ;] CHANNEL-EXECUTE ;

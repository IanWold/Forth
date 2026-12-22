REQUIRE station.fth

TASK SAMPLER  SAMPLER CONSTRUCT

: SAMPLE ( station ms n readings -- )
  {: station interval n readings :}
  0 BEGIN
    station HUMIDITY readings SEND  1+
  DUP n <> WHILE
    interval MS
  REPEAT DROP
  readings CLOSE-CHANNEL ;

: RECORD ( readings -- n )
  0 BEGIN  OVER RECEIVE  WHILE
    S" humidity" LOG-FIELD#  S" Reading" LOG-INFO  1+
  REPEAT  DROP NIP ;

: SAMPLED ( station ms n readings -- n )
  DUP >R  4 ['] SAMPLE SAMPLER START-TASK-WITH  R> RECORD ;

: WATCH ( station ms n -- )
  4 [: ['] SAMPLED TASK-GROUP-EXECUTE ;] CHANNEL-EXECUTE
  S" readings" LOG-FIELD#  S" Stopped" LOG-INFO ;

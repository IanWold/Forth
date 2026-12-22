INCLUDE ../tester.fth

TESTING PROFILE with waits

: PROFILED ( i*x xt -- j*x addr u )  ['] PROFILE >STRING-EXECUTE ;
: SQUARES ( -- )  0 100 0 DO I DUP * + LOOP DROP ;
: NAP ( -- )  SQUARES 20 MS ;

T{ ' NAP PROFILED S\" ^Calls  Working  Waiting  Word\n +1 +[0-9.]+ .s +[0-9.]+ .?s  NAP\n +1 +[0-9.]+ .s +SQUARES\n$" MATCH? -> TRUE }T

1 CHANNEL VALUE DONE
TASK HELPER  HELPER CONSTRUCT
: HELP-OUT ( -- )  20 MS  SQUARES  1 DONE SEND ;
: AWAIT ( -- n )  ['] HELP-OUT HELPER START-TASK  DONE RECEIVE DROP ;

T{ ' AWAIT PROFILED S\" \n +1 +[0-9.]+ .s +[0-9.]+ .?s  AWAIT\n" MATCH? -> 1 TRUE }T
T{ ' AWAIT PROFILED S\" \n +1 +[0-9.]+ .s +[0-9.]+ .?s  HELP-OUT\n" MATCH? -> 1 TRUE }T
T{ ' AWAIT PROFILED S\" \n +1 +[0-9.]+ .s +SQUARES\n" MATCH? -> 1 TRUE }T

: DOZE ( -- )  30 MS ;
TASK SECOND  SECOND CONSTRUCT
: BOTH ( -- )  ['] DOZE HELPER START-TASK  ['] DOZE SECOND START-TASK  HELPER JOIN  SECOND JOIN ;

T{ ' BOTH PROFILED S\" \n +2 +[0-9.]+ .s +([6-9][0-9][.][0-9] ms|[1-9][0-9][0-9] ms|[0-9.]+ s)  DOZE\n" MATCH? -> TRUE }T

CR .( End of PROFILE tests) CR

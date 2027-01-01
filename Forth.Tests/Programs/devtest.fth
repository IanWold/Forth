REQUIRE tester.fth

TESTING LOCATE WHERE EDIT

VARIABLE DEV-PROGRAM
S\" VARIABLE DEV-SCORE  \\ points so far\n" DEV-PROGRAM $!
S\" : DEV-SQUARE ( n -- n*n )\n    DUP * ;\n" DEV-PROGRAM $+!
S\" : DEV-CUBE ( n -- n*n*n )  DUP DEV-SQUARE * ;\n" DEV-PROGRAM $+!
S\" : DEV-FOURTH ( n -- n )  DEV-SQUARE DEV-SQUARE ;\n" DEV-PROGRAM $+!
S\" : DEV-TICKED ( -- xt )  ['] DEV-SQUARE ;\n" DEV-PROGRAM $+!
S\" : DEV-QUOTED ( n -- n )  [: DEV-SQUARE ;] EXECUTE ;\n" DEV-PROGRAM $+!
S\" :NONAME ( n -- n )  DEV-SQUARE ; CONSTANT DEV-NONAME\n" DEV-PROGRAM $+!
S\" : DEV-POSTPONED ( -- )  POSTPONE DEV-SQUARE ; IMMEDIATE\n" DEV-PROGRAM $+!
S\" 100 VALUE DEV-PRICE\n" DEV-PROGRAM $+!
S\" : DEV-RAISE ( -- )  DEV-PRICE 1+ TO DEV-PRICE ;\n" DEV-PROGRAM $+!
S\" DEFER DEV-ACTION\n" DEV-PROGRAM $+!
S\" : DEV-SET ( xt -- )  IS DEV-ACTION ;\n" DEV-PROGRAM $+!
S\" : DEV-GET ( -- xt )  ACTION-OF DEV-ACTION ;\n" DEV-PROGRAM $+!
S\" SYNONYM DEV-SAME DEV-CUBE\n" DEV-PROGRAM $+!
S\" : DEV-SQUARES ( -- )  10 0 DO I DEV-SQUARE DROP LOOP ;\n" DEV-PROGRAM $+!
S\" : DEV-COUNTDOWN ( n -- )  DUP IF 1- RECURSE ELSE DROP THEN ;\n" DEV-PROGRAM $+!
S\" : DEV-RUN ( -- )  DEV-SQUARES [: 3 DEV-COUNTDOWN ;] EXECUTE ;\n" DEV-PROGRAM $+!
S\" S\" : DEV-EVALUATED ( -- )  DEV-SCORE @ DROP ;\" EVALUATE\n" DEV-PROGRAM $+!
DEV-PROGRAM $@ S" devprogram.fth" SPIT-FILE
DEV-PROGRAM $FREE
S" devprogram.fth" INCLUDED

T{ LOCATE DEV-SQUARE S\" devprogram.fth:2\n: DEV-SQUARE ( n -- n*n )\n    DUP * ;\n" PRINTS -> TRUE }T
T{ LOCATE DEV-SCORE S\" devprogram.fth:1\nVARIABLE DEV-SCORE  \\ points so far\n" PRINTS -> TRUE }T
T{ LOCATE DEV-PRICE S\" devprogram.fth:10\n100 VALUE DEV-PRICE\n" PRINTS -> TRUE }T
T{ LOCATE DEV-SAME S\" devprogram.fth:15\nSYNONYM DEV-SAME DEV-CUBE\n" PRINTS -> TRUE }T
T{ LOCATE DEV-EVALUATED S\" devprogram.fth:19\nS\" : DEV-EVALUATED ( -- )  DEV-SCORE @ DROP ;\" EVALUATE\n" PRINTS -> TRUE }T
T{ LOCATE DUP S\" dup is built in, in the Stack word set.\nhttps://ian.wold.guru/Forth/reference.html#dup\n" PRINTS -> TRUE }T
T{ LOCATE FMEDIAN S\" fmedian is built in, in the Statistics word set.\nhttps://ian.wold.guru/Forth/reference.html#fmedian\n" PRINTS -> TRUE }T
T{ ." x" LOCATE DUP S\" x\ndup is built in, in the Stack word set.\nhttps://ian.wold.guru/Forth/reference.html#dup\n" PRINTS -> TRUE }T
T{ S" LOCATE DEV-MISSING" ' EVALUATE CATCH NIP NIP -> -13 }T

T{ WHERE DEV-SQUARE S\" devprogram.fth:4: : DEV-CUBE ( n -- n*n*n )  DUP DEV-SQUARE * ;\ndevprogram.fth:5: : DEV-FOURTH ( n -- n )  DEV-SQUARE DEV-SQUARE ;\ndevprogram.fth:6: : DEV-TICKED ( -- xt )  ['] DEV-SQUARE ;\ndevprogram.fth:7: : DEV-QUOTED ( n -- n )  [: DEV-SQUARE ;] EXECUTE ;\ndevprogram.fth:8: :NONAME ( n -- n )  DEV-SQUARE ;\ndevprogram.fth:9: : DEV-POSTPONED ( -- )  POSTPONE DEV-SQUARE ;\ndevprogram.fth:16: : DEV-SQUARES ( -- )  10 0 DO I DEV-SQUARE DROP LOOP ;\n" PRINTS -> TRUE }T
T{ WHERE DEV-PRICE S\" devprogram.fth:11: : DEV-RAISE ( -- )  DEV-PRICE 1+ TO DEV-PRICE ;\n" PRINTS -> TRUE }T
T{ WHERE DEV-ACTION S\" devprogram.fth:13: : DEV-SET ( xt -- )  IS DEV-ACTION ;\ndevprogram.fth:14: : DEV-GET ( -- xt )  ACTION-OF DEV-ACTION ;\n" PRINTS -> TRUE }T
T{ WHERE DEV-COUNTDOWN S\" devprogram.fth:17: : DEV-COUNTDOWN ( n -- )  DUP IF 1- RECURSE ELSE DROP THEN ;\ndevprogram.fth:18: : DEV-RUN ( -- )  DEV-SQUARES [: 3 DEV-COUNTDOWN ;] EXECUTE ;\n" PRINTS -> TRUE }T
T{ WHERE DEV-SCORE S\" devprogram.fth:19: : DEV-EVALUATED ( -- )  DEV-SCORE @ DROP ;\n" PRINTS -> TRUE }T
T{ WHERE DEV-RUN S\" No definition uses DEV-RUN.\n" PRINTS -> TRUE }T
T{ ." x" WHERE DEV-RUN S\" x\nNo definition uses DEV-RUN.\n" PRINTS -> TRUE }T
T{ S" WHERE DEV-MISSING" ' EVALUATE CATCH NIP NIP -> -13 }T

T{ S" EDIT DUP" ' EVALUATE CATCH NIP NIP -> -32 }T
T{ S" EDIT DEV-MISSING" ' EVALUATE CATCH NIP NIP -> -13 }T

T{ S" devprogram.fth" DELETE-FILE -> 0 }T
T{ LOCATE DEV-SQUARE S\" devprogram.fth:2\n: DEV-SQUARE ( n -- n*n )\n    DUP * ;\n" PRINTS -> TRUE }T
T{ LOCATE DEV-SCORE S\" devprogram.fth:1\nvariable DEV-SCORE\n" PRINTS -> TRUE }T
T{ S" EDIT DEV-SQUARE" ' EVALUATE CATCH NIP NIP -> -38 }T

TESTING BENCH

VARIABLE DEV-RUNS
: DEV-TICK ( -- )  1 DEV-RUNS +! ;
: DEV-FAIL ( -- )  1 DEV-RUNS +!  77 THROW ;

T{ 0 DEV-RUNS !  5 ' DEV-TICK BENCH  DEV-RUNS @ -> 5 }T
T{ 3 ' DEV-TICK BENCH PRINTED S\" ^Average [0-9.]+ .s, fastest [0-9.]+ .s\n$" MATCH? -> TRUE }T
T{ ." x" 1 ' DEV-TICK BENCH PRINTED DROP 2 S\" x\n" STR= -> TRUE }T
T{ 0 DEV-RUNS !  3 ' DEV-FAIL ' BENCH CATCH NIP NIP  DEV-RUNS @ -> 77 1 }T
T{ 0 ' DEV-TICK ' BENCH CATCH NIP NIP -> -24 }T
T{ -1 ' DEV-TICK ' BENCH CATCH NIP NIP -> -24 }T
T{ 3 -1 ' BENCH CATCH NIP NIP -> -256 }T

TESTING PROFILE

T{ ' DEV-RUN PROFILE PRINTED S\" ^Calls +Working +Waiting  Word\n +1 +[0-9.]+ .s +DEV-RUN\n" MATCH? -> TRUE }T
T{ ' DEV-RUN PROFILE PRINTED S\" \n +1 +[0-9.]+ .s +DEV-SQUARES\n" MATCH? -> TRUE }T
T{ ' DEV-RUN PROFILE PRINTED S\" \n +10 +[0-9.]+ .s +DEV-SQUARE\n" MATCH? -> TRUE }T
T{ ' DEV-RUN PROFILE PRINTED S\" \n +1 +[0-9.]+ .s +[[]: in DEV-RUN\n" MATCH? -> TRUE }T
T{ ' DEV-RUN PROFILE PRINTED S\" \n +4 +[0-9.]+ .s +DEV-COUNTDOWN\n" MATCH? -> TRUE }T
T{ ' DEV-RUN PROFILE PRINTED S\" ^([^\n]*\n){6}$" MATCH? -> TRUE }T
T{ 3 ' DEV-COUNTDOWN PROFILE PRINTED S\" ^Calls +Working +Waiting  Word\n +4 +[0-9.]+ .s +DEV-COUNTDOWN\n$" MATCH? -> TRUE }T
T{ 5 DEV-NONAME PROFILE PRINTED S\" ^Calls +Working +Waiting  Word\n +1 +[0-9.]+ .s +:noname\n +1 +[0-9.]+ .s +DEV-SQUARE\n$" MATCH? -> 25 TRUE }T
T{ 2 ' DEV-SAME PROFILE PRINTED S\" ^Calls +Working +Waiting  Word\n +1 +[0-9.]+ .s +DEV-SAME\n +1 +[0-9.]+ .s +DEV-SQUARE\n$" MATCH? -> 8 TRUE }T
T{ ." x" ' DEV-SQUARES PROFILE PRINTED DROP 7 S\" x\nCalls" STR= -> TRUE }T
T{ 0 DEV-RUNS !  ' DEV-FAIL ' PROFILE CATCH NIP  DEV-RUNS @ -> 77 1 }T
T{ ' DEV-FAIL ' PROFILE CATCH 2DROP S\"   DEV-FAIL\n" MENTIONS -> TRUE }T
T{ 1 ' DROP PROFILE S" " PRINTS -> TRUE }T
T{ -1 ' PROFILE CATCH NIP -> -256 }T

: DEV-NAP ( -- )  DEV-SQUARES 20 MS ;
: DEV-LATER ( -- )  S" : DEV-DEFINED ( -- )  DEV-SQUARES ; DEV-DEFINED" EVALUATE ;
T{ ' DEV-NAP PROFILE PRINTED S\" ^Calls +Working +Waiting  Word\n +1 +[0-9.]+ .s +[0-9.]+ .?s  DEV-NAP\n" MATCH? -> TRUE }T
T{ ' DEV-NAP PROFILE PRINTED S\" \n +1 +[0-9.]+ .s +DEV-SQUARES\n" MATCH? -> TRUE }T
T{ ' DEV-LATER PROFILE PRINTED S\" \n +1 +[0-9.]+ .s +DEV-DEFINED\n" MATCH? -> TRUE }T

CREATE DEV-READINGS  3 FLOATS ALLOT
1E DEV-READINGS F!  3E DEV-READINGS FLOAT+ F!  2E DEV-READINGS 2 FLOATS + F!
: DEV-MIDDLE ( -- )  DEV-READINGS 3 FMEDIAN FDROP ;
T{ ' DEV-MIDDLE PROFILE PRINTED S\" ^Calls +Working +Waiting  Word\n +1 +[0-9.]+ .s +DEV-MIDDLE\n$" MATCH? -> TRUE }T
T{ ' DEV-RUN ' PROFILE PROFILE PRINTED S\" ^Calls +Working +Waiting  Word\n +1 +[0-9.]+ .s +DEV-RUN\n([^\n]*\n){4}Calls +Working +Waiting  Word\n +1 +[0-9.]+ .s +DEV-RUN\n" MATCH? -> TRUE }T

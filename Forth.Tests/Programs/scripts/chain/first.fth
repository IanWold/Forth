INCLUDE ../../tester.fth

VARIABLE STEPS
1 STEPS !

T{ ARGC @ -> 2 }T
T{ 1 ARG S" chain.fth" STR= -> TRUE }T

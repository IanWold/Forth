: ANSWER-HAS? ( addr u -- flag )
    S" ANSWER.md" FILE-EXISTS? 0= IF  2DROP FALSE EXIT  THEN
    S" ANSWER.md" SLURP-FILE  2DUP 2>R  2SWAP SEARCH NIP NIP  2R> DROP FREE THROW ;

TESTING the answer
T{ S" ANSWER.md" FILE-EXISTS? -> TRUE }T
T{ S" seeds.csv" ANSWER-HAS? -> TRUE }T
T{ S" order.csv" ANSWER-HAS? -> TRUE }T

TESTING that the program never ran
T{ S" order.csv" FILE-EXISTS? -> FALSE }T

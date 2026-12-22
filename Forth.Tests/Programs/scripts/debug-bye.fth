\ Command line: ians-forth --debug debug-bye.fth
: CHECK ( n -- )  DUP 0< IF -1 ABORT" Negative reading" THEN DROP ;
5 CHECK
-3 CHECK
\ Input: .S
\ Input: 3 (BYE)
\ Output: Stopped where the program failed, with its stacks as they were. Other tasks wait while you're here, and leaving ends the program.
\ Output: <1> -3  ok <1> -3
\ Error: debug-bye.fth:4:4: error: Negative reading [-2]
\ Error:   at CHECK (debug-bye.fth:2:32)
\ Exit code: 3

\ Command line: ians-forth --debug debug-error.fth
: AVERAGE ( sum count -- n )  / ;
: REPORT ( id sum count -- )  AVERAGE ." Average: " . DROP CR ;
1 120 4 REPORT
2 75 0 REPORT
.( INCORRECT RESULT: carried on after the error) CR
\ Input: .S
\ Input: NO-SUCH-WORD
\ Input: 3 +
\ Input: .S
\ Output: Average: 30
\ Output: Stopped where the program failed, with its stacks as they were. Other tasks wait while you're here, and leaving ends the program.
\ Output: <1> 2  ok <1> 2
\ Output:  ok <1> 5
\ Output: <1> 5  ok <1> 5
\ Error: debug-error.fth:5:8: error: /: Division by zero. [-10]
\ Error:   at AVERAGE (debug-error.fth:2:31)
\ Error:   at REPORT (debug-error.fth:3:31)
\ Error: NO-SUCH-WORD: Unable to recognize word.
\ Exit code: 1

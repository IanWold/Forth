\ Command line: ians-forth --debug debug-joined.fth
TASK FETCHER  FETCHER CONSTRUCT
: READ-STATION ( -- )  1 0 / DROP ;
: FETCH ( -- )  ['] READ-STATION CATCH ?DUP IF S" Unable to read the station." THROW$ THEN ;
: CHART ( -- )  ['] FETCH FETCHER START-TASK  FETCHER JOIN ;
CHART
.( INCORRECT RESULT: carried on after the error) CR
\ Input: exit
\ Input: .S
\ Output: Stopped where task FETCHER failed, with its stacks as they were. Other tasks wait while you're here, and leaving lets the task fail.
\ Output: Stopped where the program failed, with its stacks as they were. Other tasks wait while you're here, and leaving ends the program.
\ Output: <0>  ok
\ Error: debug-joined.fth:6:1: error: Unable to read the station: /: Division by zero. [-10]
\ Error:   at READ-STATION (debug-joined.fth:3:28)
\ Error:   at THROW$ (built in)
\ Error:   at FETCH (debug-joined.fth:4:80)
\ Error:   in task FETCHER
\ Error: debug-joined.fth:6:1: error: Unable to read the station: /: Division by zero. [-10]
\ Error:   at READ-STATION (debug-joined.fth:3:28)
\ Error:   at THROW$ (built in)
\ Error:   at FETCH (debug-joined.fth:4:80)
\ Error:   in task FETCHER
\ Error:   at JOIN (built in)
\ Error:   at CHART (debug-joined.fth:5:55)
\ Exit code: 1

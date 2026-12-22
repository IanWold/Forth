TASK FETCHER  FETCHER CONSTRUCT
: READ-STATION ( -- )  10 MS  1 0 / DROP ;
: FETCH ( -- )  READ-STATION ;
: CHART ( -- )  ['] FETCH FETCHER START-TASK  FETCHER JOIN ;
CHART
\ Error: trace-joined.fth:5:1: error: /: Division by zero. [-10]
\ Error:   at READ-STATION (trace-joined.fth:2:35)
\ Error:   at FETCH (trace-joined.fth:3:17)
\ Error:   in task FETCHER
\ Error:   at JOIN (built in)
\ Error:   at CHART (trace-joined.fth:4:55)
\ Exit code: 1

: LOAD-STATIONS ( -- )  S" stations.json" SLURP-FILE 2DROP ;
: SETUP ( -- )  ['] LOAD-STATIONS CATCH ?DUP IF S" Unable to load the stations." THROW$ THEN ;
SETUP
\ Error: trace-reworded.fth:3:1: error: Unable to load the stations: SLURP-FILE: File not found: stations.json [-38]
\ Error:   at LOAD-STATIONS (trace-reworded.fth:1:43)
\ Error:   at THROW$ (built in)
\ Error:   at SETUP (trace-reworded.fth:2:82)
\ Exit code: 1

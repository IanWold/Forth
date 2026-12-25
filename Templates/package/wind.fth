\ Wind: the force on the Beaufort scale of a wind speed, as a weather station reports it.
\ Exports: BEAUFORT

PACKAGE WIND-HELPERS

CREATE LIMITS  1 , 6 , 12 , 20 , 29 , 39 , 50 , 62 , 75 , 89 , 103 , 118 ,

: LIMIT ( force -- km/h )  CELLS LIMITS + @ ;

PUBLIC

: BEAUFORT ( km/h -- force )
    12 0 DO
        DUP I LIMIT <  IF  DROP I UNLOOP EXIT  THEN
    LOOP
    DROP 12 ;
\G Leaves the force on the Beaufort scale of a wind speed in kilometres an hour, from 0 for calm air to 12 for a hurricane.
\G
\G     30 BEAUFORT .  \ 5
\G
\G The scale stops at 12, so every speed of 118 or more is force 12.

END-PACKAGE

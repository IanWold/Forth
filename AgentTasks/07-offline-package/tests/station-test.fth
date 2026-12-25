VARIABLE PRINTED

: FILE-HAS? ( addr u addr2 u2 -- flag )
    2OVER FILE-EXISTS? 0= IF  2DROP 2DROP FALSE EXIT  THEN
    2SWAP SLURP-FILE  2DUP 2>R  2SWAP MATCH?  2R> DROP FREE THROW ;

: STATION-REPORT ( -- status )  S" ians-forth" S" station/report.fth" 2 RUN  2DUP PRINTED $!  DROP FREE THROW  $? ;

: BUILT-REPORT ( -- status )
    S" station/report" S" built-report" COPY-FILE THROW
    [ 8 BASE ! ] 755 [ DECIMAL ] S" built-report" SET-FILE-MODE THROW
    S" ./built-report" 1 RUN  2DUP PRINTED $!  DROP FREE THROW  $?
    S" built-report" DELETE-FILE THROW ;

: BUILD-STATION ( -- status )
    S" station/report" DELETE-FILE DROP
    S" station" SET-DIR THROW
    S" ians-forth" S" --build" 2 RUN  DROP FREE THROW  $?
    S" .." SET-DIR THROW ;

TESTING the package and the project that uses it
T{ S" units/units.fth" FILE-EXISTS? -> TRUE }T
T{ S" station/project.fth" S" (?m)^\s*DEPENDS\s+units\s" FILE-HAS? -> TRUE }T
T{ S" station/project.lock" S" (?m)^units [^\s:]+ v1\.0\.0 [0-9a-f]{40} [0-9a-f]{64}\s*$" FILE-HAS? -> TRUE }T
T{ S" station/report.fth" S" (?i):\s+(C>F|KMH>MPH)\s" FILE-HAS? -> FALSE }T

TESTING the report
T{ STATION-REPORT -> 0 }T
T{ PRINTED $@ S\" Temperature 21.5 C (70.7 F)\nWind 12 km/h (7 mph)\n" COMPARE -> 0 }T

TESTING the build
T{ BUILD-STATION -> 0 }T
T{ S" station/report" FILE-EXISTS? -> TRUE }T
T{ BUILT-REPORT -> 0 }T
T{ PRINTED $@ S\" Temperature 21.5 C (70.7 F)\nWind 12 km/h (7 mph)\n" COMPARE -> 0 }T

PRINTED $FREE

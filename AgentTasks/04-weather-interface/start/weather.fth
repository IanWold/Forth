: .TENTHS ( n -- )  DUP 0< IF  '-' EMIT  THEN  ABS 10 /MOD 0 .R  '.' EMIT  0 .R ;

215 CONSTANT TEMPERATURE
12 CONSTANT WIND-SPEED

: REPORT ( -- )
    ." Temperature " TEMPERATURE .TENTHS ."  C, wind " WIND-SPEED 0 .R ."  km/h" ;

REPORT CR

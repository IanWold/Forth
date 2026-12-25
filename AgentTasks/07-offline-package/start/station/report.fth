: C>F ( tenths-c -- tenths-f )  9 * 5 / 320 + ;
: KMH>MPH ( kmh -- mph )  1000 * 1609 / ;

: .TENTHS ( n -- )  DUP 0< IF  '-' EMIT  THEN  ABS 10 /MOD 0 .R  '.' EMIT  0 .R ;

: REPORT ( tenths-c kmh -- )
    ." Temperature " OVER .TENTHS ."  C (" SWAP C>F .TENTHS ."  F)" CR
    ." Wind " DUP 0 .R ."  km/h (" KMH>MPH 0 .R ."  mph)" CR ;

215 12 REPORT

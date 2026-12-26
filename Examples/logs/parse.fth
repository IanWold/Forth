BEGIN-STRUCTURE REQUEST
    FIELD: REQUEST.TIME
    2 CELLS +FIELD REQUEST.CLIENT
    2 CELLS +FIELD REQUEST.PATH
    FIELD: REQUEST.STATUS
    FIELD: REQUEST.MS
END-STRUCTURE

: FIELD? ( scanner addr u -- flag )  ROT SCAN? ;

: NUMBER-FIELD? ( scanner addr u -- n flag )  FIELD? IF  1 GROUP S>N? EXIT  THEN  0 FALSE ;

: TEXT-FIELD? ( addr1 u1 scanner addr2 u2 -- addr3 u3 flag )
    2 PICK SCAN-POS {: line len scanner pattern plen start :}
    scanner pattern plen FIELD? 0= IF  0 0 FALSE EXIT  THEN
    line start +  scanner SCAN-POS 1- start -  TRUE ;

: PARSE-SCANNED ( request addr u scanner -- flag )
    {: request line len scanner :}
    scanner S" (\S+) " FIELD? 0= IF  FALSE EXIT  THEN
    1 GROUP S>TIME? 0= IF  DROP FALSE EXIT  THEN  request REQUEST.TIME !
    line len scanner S" \S+ " TEXT-FIELD? 0= IF  2DROP FALSE EXIT  THEN  request REQUEST.CLIENT 2!
    scanner S" [A-Z]+ " FIELD? 0= IF  FALSE EXIT  THEN
    line len scanner S" /\S* " TEXT-FIELD? 0= IF  2DROP FALSE EXIT  THEN  request REQUEST.PATH 2!
    scanner S" ([1-5]\d\d) \d+ " NUMBER-FIELD? 0= IF  DROP FALSE EXIT  THEN  request REQUEST.STATUS !
    scanner S" (\d{1,9})ms$" NUMBER-FIELD? 0= IF  DROP FALSE EXIT  THEN  request REQUEST.MS !
    TRUE ;

: PARSE-REQUEST ( request addr u -- flag )  2DUP ['] PARSE-SCANNED SCANNER-EXECUTE ;

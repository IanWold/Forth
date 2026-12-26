REQUIRE readings
REQUIRE station.fth

BEGIN-STRUCTURE SITE
    2 CELLS +FIELD SITE.NAME
    FIELD: SITE.STATION
    FIELD: SITE.READINGS
    FIELD: SITE.RECENT
    FIELD: SITE.DONE
    /TASK +FIELD SITE.TASK
END-STRUCTURE

: #SITES ( sites -- n )  @ ;

: SITE# ( sites n -- site )  SITE * + CELL+ ;

: EACH-SITE ( i*x sites xt -- j*x )
    {: sites xt :}
    sites #SITES 0 ?DO  sites I SITE# xt EXECUTE  LOOP ;

: ENTRY ( addr1 u1 -- addr2 u2 addr3 u3 )
    TRIM  2DUP [CHAR] = SCAN  {: addr u rest len :}
    addr u len - TRIM  rest len DUP IF  1 /STRING TRIM  THEN ;

: CHECKED ( table addr u -- table )
    ENTRY 2DROP {: table name len :}
    len 0= IF  -24 S" Requires a name for each station." THROW$  THEN
    name len STATION-NAME? 0= IF  -24 name len S" Requires stations named with lowercase letters, digits and hyphens, not %s." FORMAT THROW$  THEN
    name len table HAS? IF  -24 name len S" Requires a different name for each station, not %s twice." FORMAT THROW$  THEN
    0 name len table TABLE!  table ;

: CHECK-STATIONS ( addr u -- )  [: -ROT [CHAR] , ['] CHECKED SPLIT DROP ;] TABLE-EXECUTE ;

: COUNTED ( n1 addr u -- n2 )  2DROP 1+ ;

: #ENTRIES ( addr u -- n )  0 -ROT [CHAR] , ['] COUNTED SPLIT ;

: SEED-OF ( addr u -- n )  CRC32 30 MOD ;

: PLUG-IN ( addr1 u1 baud addr2 u2 -- station )
    {: port plen baud name len :}
    port plen baud name len SEED-OF ['] CONNECT CATCH ?DUP IF
        NIP NIP NIP NIP  name len S" Unable to connect to the %s station" FORMAT THROW$
    THEN ;

: CLOSE-SITE ( site -- )
    DUP SITE.STATION @ ?DUP IF  DISCONNECT  THEN
    DUP SITE.READINGS @ ?DUP IF  FREE THROW  THEN
    DUP SITE.RECENT @ ?DUP IF  FREE THROW  THEN
    SITE.NAME 2@ DROP ?DUP IF  FREE THROW  THEN ;

: CLOSE-SITES ( sites -- )  DUP ['] CLOSE-SITE EACH-SITE  FREE THROW ;

: NEW-SITES ( n -- sites )  SITE * CELL+ ALLOCATE THROW  0 OVER !  DUP ['] CLOSE-SITES EXECUTE-LATER DROP ;

: NEW-SITE ( sites addr u -- site )
    {: sites name len | new :}
    sites DUP #SITES SITE# TO new
    new SITE ERASE  1 sites +!
    name len SAVE-MEM new SITE.NAME 2!
    4 CHANNEL new SITE.READINGS !
    VECTOR new SITE.RECENT !
    new ;

: ADD-SITE ( sites baud addr u -- sites baud )
    ENTRY {: sites baud name len port plen :}
    sites name len NEW-SITE >R  port plen baud name len PLUG-IN  R> SITE.STATION !
    sites baud ;

: OPEN-SITES ( addr u baud -- sites )  >R  2DUP #ENTRIES NEW-SITES  -ROT R> -ROT  [CHAR] , ['] ADD-SITE SPLIT  DROP ;

: CONNECTED ( i*x addr u baud xt -- j*x )  [: >R OPEN-SITES R> EXECUTE ;] SCOPE-EXECUTE ;

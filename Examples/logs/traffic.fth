S" 2026-12-11T00:00:00Z" S>TIME? DROP CONSTANT FIRST-DAY
86400 CONSTANT DAY

: READINGS ( -- addr u status bytes ms )  S" /readings" 200  2000 CHOOSE 4000 +  25 CHOOSE 5 + ;
: LATEST-READING ( -- addr u status bytes ms )  S" /readings/latest" 200  50 CHOOSE 150 +  6 CHOOSE 2 + ;
: HOME ( -- addr u status bytes ms )  S" /"  4 CHOOSE IF  200 1187  ELSE  304 0  THEN  8 CHOOSE 2 + ;
: STATIONS ( -- addr u status bytes ms )  S" /stations" 200 812  10 CHOOSE 5 + ;
: ALERTS ( -- addr u status bytes ms )
    S" /alerts"  25 CHOOSE IF  200  300 CHOOSE 300 +  12 CHOOSE 4 +  ELSE  503 0  1200 CHOOSE 800 +  THEN ;
: SCRIPT ( -- addr u status bytes ms )  S" /static/app.js"  3 CHOOSE IF  200 24310  ELSE  304 0  THEN  9 CHOOSE 3 + ;
: ICON ( -- addr u status bytes ms )  S" /favicon.ico" 404 0 1 ;
: LOGIN-PROBE ( -- addr u status bytes ms )  S" /wp-login.php" 404 0 1 ;

CREATE MIX
    ' READINGS , ' READINGS , ' READINGS , ' READINGS , ' READINGS ,
    ' READINGS , ' READINGS , ' READINGS , ' READINGS , ' READINGS ,
    ' LATEST-READING , ' LATEST-READING , ' LATEST-READING , ' LATEST-READING , ' LATEST-READING ,
    ' HOME , ' HOME , ' HOME , ' STATIONS , ' STATIONS ,
    ' ALERTS , ' ALERTS , ' SCRIPT , ' ICON , ' LOGIN-PROBE ,

: SLOWER ( ms1 -- ms2 )  20 CHOOSE 0= IF  500 CHOOSE 100 +  +  THEN ;
: ANY-REQUEST ( -- addr u status bytes ms )  25 CHOOSE CELLS MIX + @ EXECUTE  SLOWER ;
: CLIENT ( -- n )  40 CHOOSE 1+ ;

: WRITE-REQUEST ( n fileid -- )
    >R  S" " TIME>S  CLIENT
    200 CHOOSE IF  ANY-REQUEST S" %s 192.0.2.%d GET %s %d %d %dms"  ELSE  S" %s 192.0.2.%d \x16\x03\x01 - 400 0 0ms"  THEN
    FORMAT  R> WRITE-LINE THROW ;

: WRITE-DAY ( n fileid -- )
    {: start fileid :}
    start  BEGIN  600 CHOOSE 1+ +  DUP start DAY + <  WHILE  DUP fileid WRITE-REQUEST  REPEAT  DROP ;

: WRITE-PLAIN ( n addr u -- )  W/O CREATE-FILE THROW  TUCK WRITE-DAY  CLOSE-FILE THROW ;

VARIABLE UNPACKED
: WRITE-GZIPPED ( n addr u -- )
    W/O BIN CREATE-FILE THROW >R
    UNPACKED $>FILE  TUCK WRITE-DAY  CLOSE-FILE THROW
    UNPACKED $@ GZIP  R@ WRITE-FILE THROW  R> CLOSE-FILE THROW  UNPACKED $FREE ;

: WRITE-SAMPLE ( addr u -- )
    {: path len :}
    42 TO SEED
    FIRST-DAY  path len 3 S" %s.%d.gz" FORMAT  WRITE-GZIPPED
    FIRST-DAY DAY +  path len 2 S" %s.%d.gz" FORMAT  WRITE-GZIPPED
    FIRST-DAY DAY 2 * +  path len 1 S" %s.%d" FORMAT  WRITE-PLAIN
    FIRST-DAY DAY 3 * +  path len WRITE-PLAIN ;

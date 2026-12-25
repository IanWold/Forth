: OPENED ( fileid ior -- fileid )  THROW  DUP CLOSE-LATER DROP ;

: ROTATED ( addr1 u1 n -- addr2 u2 )  S" %s.%d" FORMAT ;
: GZIPPED ( addr1 u1 n -- addr2 u2 )  S" %s.%d.gz" FORMAT ;
: ROTATED? ( addr u n -- flag )  >R  2DUP R@ ROTATED FILE-EXISTS?  -ROT R> GZIPPED FILE-EXISTS?  OR ;
: OLDEST ( addr u -- n )  {: path len :}  0  BEGIN  path len 2 PICK 1+ ROTATED?  WHILE  1+  REPEAT ;

: OPEN-PART ( addr u -- fileid )
    2DUP R/O BIN OPEN-FILE  ?DUP IF  NIP -ROT S" Unable to read %s." FORMAT THROW$  THEN
    NIP NIP  DUP CLOSE-LATER DROP ;
: OPEN-ROTATED ( addr u n -- fileid )
    >R  2DUP R@ GZIPPED FILE-EXISTS? IF  R> GZIPPED OPEN-PART  OPEN-GUNZIP OPENED  ELSE  R> ROTATED OPEN-PART  THEN ;

: OPEN-LOG ( addr u -- fileid )
    {: path len :}
    path len S" -" COMPARE 0= IF  STDIN >BYTES  EXIT  THEN
    path len OLDEST {: rotated :}
    rotated  BEGIN  DUP WHILE  path len 2 PICK OPEN-ROTATED  SWAP 1-  REPEAT  DROP
    path len OPEN-PART  rotated 1+ OPEN-CONCAT OPENED ;

VARIABLE BYTES-READ
0 VALUE HASHED

: OPEN-LINES ( fileid1 u flag -- fileid2 )
    {: limit checked :}
    limit IF  limit OPEN-LIMIT OPENED  THEN
    0 BYTES-READ !  BYTES-READ OPEN-COUNTING OPENED
    ['] SHA256 OPEN-HASH  DUP CLOSE-LATER DROP  DUP TO HASHED  OPEN-TEE OPENED
    UTF8  checked IF  STRICT  THEN  OPEN-TEXT OPENED ;

: .BYTES ( u -- )
    ." Bytes: " BYTES-READ @ 0 .R
    DUP 0<> SWAP BYTES-READ @ = AND IF  ."  (the limit)"  THEN
    ." , SHA-256 " HASHED DIGEST >HEX TYPE CR ;

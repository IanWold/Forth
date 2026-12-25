REQUIRE pool.fth

S" Corrupt photo" EXCEPTION CONSTANT CORRUPT

: THUMBNAIL ( n -- )
    100 MS
    DUP 13 = IF  CORRUPT THROW  THEN
    ." Made thumbnail " 0 .R CR ;

: THUMBNAILS ( -- )
    20 4 ['] THUMBNAIL POOL  20 OVER - 0 .R ."  made, " 0 .R ."  failed." CR ;

THUMBNAILS

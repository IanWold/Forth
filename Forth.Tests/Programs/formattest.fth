REQUIRE tester.fth

TESTING CSV-SEPARATOR CSV-QUOTE EACH-ROW

VARIABLE GOT
: FIELD+ ( addr u -- )  GOT $+! S" |" GOT $+! ;
: FIELDS ( addr1 u1 ... addrn un n -- )  DUP 0= IF DROP EXIT THEN 1- -ROT 2>R RECURSE 2R> FIELD+ ;
: ROW ( addr1 u1 ... addrn un n -- )  FIELDS S" ;" GOT $+! ;
: ROWS-IN ( addr u fam -- addr2 u2 )  >R S" rows.csv" SPIT-FILE S" " GOT $! S" rows.csv" R> OPEN-FILE THROW DUP ['] ROW EACH-ROW CLOSE-FILE THROW GOT $@ ;
: ROWS ( addr u -- addr2 u2 )  R/O ROWS-IN ;

T{ CSV-SEPARATOR CSV-QUOTE -> 44 34 }T
T{ 9 TO CSV-SEPARATOR CSV-SEPARATOR 44 TO CSV-SEPARATOR CSV-SEPARATOR -> 9 44 }T

T{ S\" a,b\nc,d\n" ROWS S" a|b|;c|d|;" STR= -> TRUE }T
T{ S\" a,b\nc,d" ROWS S" a|b|;c|d|;" STR= -> TRUE }T
T{ S\" a,b\r\nc,d\r\n" ROWS S" a|b|;c|d|;" STR= -> TRUE }T
T{ S\" a\rb\r" ROWS S" a|;b|;" STR= -> TRUE }T
T{ S" " ROWS NIP -> 0 }T
T{ S\" \n" ROWS S" |;" STR= -> TRUE }T
T{ S\" a\n\nb\n" ROWS S" a|;|;b|;" STR= -> TRUE }T
T{ S\" a,\n" ROWS S" a||;" STR= -> TRUE }T
T{ S\" ,\n" ROWS S" ||;" STR= -> TRUE }T
T{ S\" \"a,b\",c\n" ROWS S" a,b|c|;" STR= -> TRUE }T
T{ S\" \"a\nb\",c\n" ROWS S\" a\nb|c|;" STR= -> TRUE }T
T{ S\" \"a\r\nb\"\r\n" ROWS S\" a\r\nb|;" STR= -> TRUE }T
T{ S\" \"a\"\"b\"\n" ROWS S\" a\"b|;" STR= -> TRUE }T
T{ S\" \"\",\"\"\"\"\n" ROWS S\" |\"|;" STR= -> TRUE }T
T{ S\" \"ab\"c,d\n" ROWS S" abc|d|;" STR= -> TRUE }T
T{ S\" a\"b,c\n" ROWS S\" a\"b|c|;" STR= -> TRUE }T
T{ S\" \"abc\n" S" rows.csv" SPIT-FILE S" rows.csv" R/O OPEN-FILE THROW DUP ' ROW ' EACH-ROW CATCH NIP NIP SWAP CLOSE-FILE THROW -> -39 }T
T{ S\" é,日本,😀\n" ROWS S" é|日本|😀|;" STR= -> TRUE }T
T{ S\" é\n" R/O BIN ROWS-IN NIP -> 4 }T

CREATE BOMMED $FEFF , CHAR a , CHAR , , CHAR b ,
CREATE LATE-BOM CHAR a , $FEFF ,
T{ BOMMED 4 ROWS S" a|b|;" STR= -> TRUE }T
T{ LATE-BOM 2 ROWS NIP -> 4 }T

T{ 9 TO CSV-SEPARATOR S\" a\tb,c\n" ROWS 44 TO CSV-SEPARATOR S" a|b,c|;" STR= -> TRUE }T
T{ CHAR ' TO CSV-QUOTE S\" 'a,b','it''s',\"c\"\n" ROWS 34 TO CSV-QUOTE S\" a,b|it's|\"c\"|;" STR= -> TRUE }T

VARIABLE WIDE
: COMMAS ( n -- addr u )  S" " WIDE $! 0 ?DO S" x," WIDE $+! LOOP S\" x\n" WIDE $+! WIDE $@ ;
VARIABLE FIELD-COUNT
: TALLY ( addr1 u1 ... addrn un n -- )  DUP FIELD-COUNT ! 0 ?DO 2DROP LOOP ;
: TALLIED ( addr u -- n )  S" rows.csv" SPIT-FILE S" rows.csv" R/O OPEN-FILE THROW DUP ['] TALLY EACH-ROW CLOSE-FILE THROW FIELD-COUNT @ ;
T{ 999 COMMAS TALLIED -> 1000 }T
T{ 9999 COMMAS TALLIED -> 10000 }T

: LONG-FIELD ( n -- addr u )  S" " WIDE $! 0 ?DO S" y" WIDE $+! LOOP S\" ,z\n" WIDE $+! WIDE $@ ;
T{ 10000 LONG-FIELD ROWS NIP -> 10004 }T

: BOOM ( addr1 u1 ... addrn un n -- )  99 THROW ;
T{ S\" a\nb\n" S" rows.csv" SPIT-FILE S" rows.csv" R/O OPEN-FILE THROW DUP ' BOOM ' EACH-ROW CATCH NIP NIP SWAP CLOSE-FILE THROW -> 99 }T
T{ 9999 ' ROW ' EACH-ROW CATCH NIP NIP -> -37 }T
T{ STDIN 12345 ' EACH-ROW CATCH NIP NIP -> -256 }T

TESTING READ-CSV

: GATHER ( addr u field line -- )  N>S GOT $+! S" ." GOT $+! N>S GOT $+! S" =" GOT $+! GOT $+! S" ;" GOT $+! ;
: GATHERED ( addr u -- addr2 u2 )  S" read.csv" SPIT-FILE S" " GOT $! S" read.csv" ['] GATHER READ-CSV GOT $@ ;

T{ S\" a,b\n\"c\nd\",e\n" GATHERED S\" 1.0=a;1.1=b;2.0=c\nd;2.1=e;" STR= -> TRUE }T
T{ S\" x\n\ny,\n" GATHERED S" 1.0=x;2.0=;3.0=y;3.1=;" STR= -> TRUE }T
T{ S" " GATHERED NIP -> 0 }T
T{ 9 TO CSV-SEPARATOR S\" a\tb\n" GATHERED 44 TO CSV-SEPARATOR S" 1.0=a;1.1=b;" STR= -> TRUE }T
T{ S" missing.csv" ' GATHER ' READ-CSV CATCH NIP NIP NIP -> -38 }T
: BOOM-FIELD ( addr u field line -- )  2DROP 2DROP 98 THROW ;
T{ S" read.csv" ' BOOM-FIELD ' READ-CSV CATCH NIP NIP NIP -> 98 }T

TESTING .QUOTED-CSV

T{ S" a" .QUOTED-CSV S\" \"a\"" PRINTS -> TRUE }T
T{ S" " .QUOTED-CSV S\" \"\"" PRINTS -> TRUE }T
T{ S\" say \"hi\", ok" .QUOTED-CSV S\" \"say \"\"hi\"\", ok\"" PRINTS -> TRUE }T
T{ CHAR ' TO CSV-QUOTE S" it's" .QUOTED-CSV 34 TO CSV-QUOTE S" 'it''s'" PRINTS -> TRUE }T
T{ S\" \"say \"\"hi\"\", ok\",\"\"\"\"\n" ROWS S\" say \"hi\", ok|\"|;" STR= -> TRUE }T

TESTING .CSV

T{ S" plain" .CSV S" plain" PRINTS -> TRUE }T
T{ S" " .CSV S" " PRINTS -> TRUE }T
T{ S" roof, north" .CSV S\" \"roof, north\"" PRINTS -> TRUE }T
T{ S\" say \"hi\"" .CSV S\" \"say \"\"hi\"\"\"" PRINTS -> TRUE }T
T{ S\" two\nlines" .CSV S\" \"two\nlines\"" PRINTS -> TRUE }T
T{ S\" cr\rhere" .CSV S\" \"cr\rhere\"" PRINTS -> TRUE }T
T{ 9 TO CSV-SEPARATOR S" a,b" .CSV S" a,b" PRINTS S\" a\tb" .CSV S\" \"a\tb\"" PRINTS 44 TO CSV-SEPARATOR -> TRUE TRUE }T
T{ CHAR ' TO CSV-QUOTE S" it's" .CSV S\" say \"hi\"" .CSV 34 TO CSV-QUOTE S\" 'it''s'say \"hi\"" PRINTS -> TRUE }T
: .FIELDS ( -- )  S" ws-07" .CSV  CSV-SEPARATOR EMIT  215 0 .R  CSV-SEPARATOR EMIT  S\" roof, \"north\"" .CSV CR ;
T{ ' .FIELDS >STRING-EXECUTE  2DUP ROWS S\" ws-07|215|roof, \"north\"|;" STR= NIP SWAP FREE -> TRUE 0 }T

TESTING WRITE-ROW

REQUIRE iotest

VARIABLE SHEET
VARIABLE WANTED
VARIABLE SAMPLED
SHEET $>FILE VALUE SHEET-FILE
CREATE SAMPLES 5 CELLS ALLOT  SAMPLES 5 CELLS ERASE
CREATE LETTERS CHAR a , CHAR , , CHAR " , 10 , 13 , 9 , BL , $E9 ,

: WROTE-ROW ( i*x n -- ior )  S" " SHEET $!  SHEET-FILE WRITE-ROW ;
: SHEET? ( addr u -- flag )  SHEET $@ STR= ;
: LETTER ( -- char )  8 RANDOM CELLS LETTERS + @ ;
: SAMPLE ( n -- addr u )  CELLS SAMPLES + >R  S" " R@ $!  6 RANDOM 0 ?DO  LETTER PAD C!  PAD 1 R@ $+!  LOOP  R> $@ ;
: RANDOM-ROW ( -- addr1 u1 ... addrn un n )  5 RANDOM 1+ >R  R@ 0 ?DO  I SAMPLE  LOOP  R> ;
: ROUND-TRIPS? ( addr1 u1 ... addrn un n -- flag )
    DUP SAMPLED !  WROTE-ROW 0=
    S" " WANTED $!  SAMPLED @ 0 ?DO  I CELLS SAMPLES + $@ WANTED $+!  S" |" WANTED $+!  LOOP  S" ;" WANTED $+!
    SHEET $@ ROWS WANTED $@ STR= AND ;
: DRIPPED-ROW ( -- ior )  S" " SHEET $!  SHEET $>FILE DUP CLOSE-LATER DROP  1 OPEN-TRICKLE THROW DUP CLOSE-LATER DROP  >R S" a,b" S" c" 2 R> WRITE-ROW ;
: FAILED-ROW ( -- ior )  S" " SHEET $!  SHEET $>FILE DUP CLOSE-LATER DROP  3 -76 OPEN-FAILING THROW DUP CLOSE-LATER DROP  >R S" abc" S" def" 2 R> WRITE-ROW ;
: TOO-LONG ( -- n )  1000000 CHARS ALLOCATE THROW  DUP FREE-LATER DROP  17 0 DO  DUP 1000000 ROT  LOOP  DROP  17 SHEET-FILE ['] WRITE-ROW CATCH  >R 36 0 DO  DROP  LOOP  R> ;

T{ S" a" S" b" 2 WROTE-ROW S\" a,b\n" SHEET? -> 0 TRUE }T
T{ S" ws-07" 1 WROTE-ROW S\" ws-07\n" SHEET? S" " 1 WROTE-ROW S\" \n" SHEET? S" " S" " 2 WROTE-ROW S\" ,\n" SHEET? -> 0 TRUE 0 TRUE 0 TRUE }T
T{ S" a,b" S\" say \"hi\"" S\" two\nlines" S\" cr\rhere" S" plain" 5 WROTE-ROW S\" \"a,b\",\"say \"\"hi\"\"\",\"two\nlines\",\"cr\rhere\",plain\n" SHEET? -> 0 TRUE }T
T{ S\" \"" 1 WROTE-ROW S\" \"\"\"\"\n" SHEET? S" a b;c" S\" tab\there" 2 WROTE-ROW S\" a b;c,tab\there\n" SHEET? -> 0 TRUE 0 TRUE }T
T{ S" é" S" 日本" S" 😀" 3 WROTE-ROW S\" é,日本,😀\n" SHEET? -> 0 TRUE }T
T{ 9 TO CSV-SEPARATOR S" a,b" S\" c\td" 2 WROTE-ROW 44 TO CSV-SEPARATOR S\" a,b\t\"c\td\"\n" SHEET? -> 0 TRUE }T
T{ CHAR ' TO CSV-QUOTE S" it's" S\" \"c\"" S" a,b" 3 WROTE-ROW 34 TO CSV-QUOTE S\" 'it''s',\"c\",'a,b'\n" SHEET? -> 0 TRUE }T
T{ S" " SHEET $!  S" a,b" S\" x\"y" 2 SHEET-FILE WRITE-ROW  S\" line\nbreak" S" " 2 SHEET-FILE WRITE-ROW  SHEET $@ ROWS S\" a,b|x\"y|;line\nbreak||;" STR= -> 0 0 TRUE }T
T{ 200 ' RANDOM-ROW ' ROUND-TRIPS? FOR-ALL -> }T
T{ ' DRIPPED-ROW SCOPE-EXECUTE S\" \"a,b\",c\n" SHEET? -> 0 TRUE }T
T{ ' FAILED-ROW SCOPE-EXECUTE S" abc" SHEET? -> -76 TRUE }T
T{ S" a" 1 12345 WRITE-ROW S" a" 1 SHEET-FILE WRITE-ROW -> -75 0 }T
T{ S" a" 0 SHEET-FILE ' WRITE-ROW CATCH NIP NIP NIP NIP S" a" -1 SHEET-FILE ' WRITE-ROW CATCH NIP NIP NIP NIP -> -24 -24 }T
T{ S" a" 2 SHEET-FILE ' WRITE-ROW CATCH NIP NIP NIP NIP -1 5 1 SHEET-FILE ' WRITE-ROW CATCH NIP NIP NIP NIP -> -4 -9 }T
T{ SHEET-FILE ' WRITE-ROW CATCH NIP ' TOO-LONG SCOPE-EXECUTE -> -4 -59 }T
: FREE-SAMPLES ( -- )  SAMPLES 5 0 DO  DUP $FREE CELL+  LOOP  DROP ;

T{ SHEET-FILE CLOSE-FILE SHEET $FREE WANTED $FREE FREE-SAMPLES -> 0 }T

ONLY FORTH

TESTING >UTF8 UTF8>

T{ S" café" >UTF8 >HEX S" 636166c3a9" STR= -> TRUE }T
T{ S" 日本" >UTF8 >HEX S" e697a5e69cac" STR= -> TRUE }T
T{ S" 😀" >UTF8 >HEX S" f09f9880" STR= -> TRUE }T
T{ S" " >UTF8 NIP -> 0 }T
T{ S" café 日本 😀" >UTF8 UTF8> S" café 日本 😀" STR= -> TRUE }T

CREATE EXTREMES 0 , $7F , $80 , $7FF , $800 , $FFFF , $10000 , $10FFFF , $D7FF , $E000 ,
T{ EXTREMES 10 >UTF8 >HEX S" 007fc280dfbfe0a080efbfbff0908080f48fbfbfed9fbfee8080" STR= -> TRUE }T
T{ EXTREMES 10 >UTF8 UTF8> EXTREMES 10 STR= -> TRUE }T

CREATE NOT-CHARS $110000 , $D800 , -1 ,
CREATE LOW-HALF CHAR a , $DFFF ,
T{ NOT-CHARS 1 ' >UTF8 CATCH NIP NIP -> -12 }T
T{ NOT-CHARS CELL+ 1 ' >UTF8 CATCH NIP NIP -> -12 }T
T{ NOT-CHARS 2 CELLS + 1 ' >UTF8 CATCH NIP NIP -> -12 }T
T{ LOW-HALF 2 ' >UTF8 CATCH NIP NIP -> -12 }T
T{ 0 -1 ' >UTF8 CATCH NIP NIP -> -9 }T

T{ S" 63c328" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" ff" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" 80" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" c0af" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" e08080" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" eda080" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" edbfbf" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" f4908080" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" f5" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" e228" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" e080" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" eda0" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" f09f9841" HEX> ' UTF8> CATCH NIP NIP -> -273 }T
T{ S" c3" HEX> ' UTF8> CATCH NIP NIP -> -39 }T
T{ S" 63c3" HEX> ' UTF8> CATCH NIP NIP -> -39 }T
T{ S" e282" HEX> ' UTF8> CATCH NIP NIP -> -39 }T
T{ S" c3a9f09f98" HEX> ' UTF8> CATCH NIP NIP -> -39 }T
T{ S" f4" HEX> ' UTF8> CATCH NIP NIP -> -39 }T
T{ S" 日" ' UTF8> CATCH NIP NIP -> -12 }T
T{ 0 -1 ' UTF8> CATCH NIP NIP -> -9 }T

TESTING >UTF16 UTF16>

T{ S" café" >UTF16 >HEX S" 630061006600e900" STR= -> TRUE }T
T{ S" 😀" >UTF16 >HEX S" 3dd800de" STR= -> TRUE }T
T{ S" " >UTF16 NIP -> 0 }T
T{ EXTREMES 10 >UTF16 >HEX S" 00007f008000ff070008ffff00d800dcffdbffdfffd700e0" STR= -> TRUE }T
T{ EXTREMES 10 >UTF16 UTF16> EXTREMES 10 STR= -> TRUE }T
T{ S" café 日本 😀" >UTF16 UTF16> S" café 日本 😀" STR= -> TRUE }T
T{ NOT-CHARS 1 ' >UTF16 CATCH NIP NIP -> -12 }T
T{ NOT-CHARS CELL+ 1 ' >UTF16 CATCH NIP NIP -> -12 }T
T{ NOT-CHARS 2 CELLS + 1 ' >UTF16 CATCH NIP NIP -> -12 }T
T{ LOW-HALF 2 ' >UTF16 CATCH NIP NIP -> -12 }T

T{ S" 48006900" HEX> UTF16> S" Hi" STR= -> TRUE }T
T{ S" fffe4800" HEX> UTF16> DROP @ -> $FEFF }T
T{ S" 3dd800de" HEX> UTF16> DROP @ -> $1F600 }T
T{ S" 00dc" HEX> ' UTF16> CATCH NIP NIP -> -273 }T
T{ S" 3dd84100" HEX> ' UTF16> CATCH NIP NIP -> -273 }T
T{ S" 3dd83dd8" HEX> ' UTF16> CATCH NIP NIP -> -273 }T
T{ S" 41" HEX> ' UTF16> CATCH NIP NIP -> -39 }T
T{ S" 480069" HEX> ' UTF16> CATCH NIP NIP -> -39 }T
T{ S" 3dd8" HEX> ' UTF16> CATCH NIP NIP -> -39 }T
T{ S" 3dd800" HEX> ' UTF16> CATCH NIP NIP -> -39 }T
T{ S" 日本" ' UTF16> CATCH NIP NIP -> -12 }T

TESTING text-mode reads of bad UTF-8

: SPIT-BYTES ( addr u addr2 u2 -- )  W/O BIN CREATE-FILE THROW DUP >R WRITE-FILE THROW R> CLOSE-FILE THROW ;
: READS-AS ( addr1 u1 addr2 u2 -- flag )  2SWAP HEX> S" mixed.bin" SPIT-BYTES S" mixed.bin" SLURP-FILE 2DUP 2>R STR= 2R> DROP FREE THROW ;
CREATE REPLACED CHAR c , CHAR a , CHAR f , $E9 , $FFFD , CHAR A , $FFFD ,
CREATE ALL-REPLACED $FFFD , $FFFD , $FFFD , $FFFD , $FFFD , $FFFD , $FFFD , $FFFD , $FFFD , $FFFD ,
CREATE SMILE CHAR A , $1F600 , $FFFD , CHAR A , CHAR A , $FFFD ,
T{ S" 636166c3a9ff41e282" REPLACED 7 READS-AS -> TRUE }T
T{ S" c0afeda080f4908080e2" ALL-REPLACED 10 READS-AS -> TRUE }T
T{ S" 80bfc3" ALL-REPLACED 3 READS-AS -> TRUE }T
T{ S" e080" ALL-REPLACED 2 READS-AS -> TRUE }T
T{ S" 41f09f9880f09f984141f09f98" SMILE 6 READS-AS -> TRUE }T

CREATE CROSSING 4100 CHARS ALLOT
: CROSSES? ( -- flag )
    CROSSING 4095 [CHAR] a FILL  S" f09f988041" HEX> CROSSING 4095 CHARS + SWAP MOVE
    CROSSING 4100 S" crossing.bin" SPIT-BYTES
    S" crossing.bin" SLURP-FILE  OVER 4095 CHARS + @ $1F600 =  SWAP 4097 = AND  SWAP FREE THROW ;
T{ CROSSES? -> TRUE }T

TESTING >HEX HEX>

T{ S" Hi!" >HEX S" 486921" STR= -> TRUE }T
T{ S" " >HEX NIP -> 0 }T
T{ S" 486921" HEX> S" Hi!" STR= -> TRUE }T
T{ S\" 48 69\n\t21\r\n" HEX> S" Hi!" STR= -> TRUE }T
T{ S" 4A4a" HEX> S" JJ" STR= -> TRUE }T
T{ S" 00ff80" HEX> DROP DUP @ OVER CELL+ @ ROT 2 CELLS + @ -> 0 255 128 }T
T{ S" " HEX> NIP -> 0 }T
T{ S" 00ff80" HEX> >HEX S" 00ff80" STR= -> TRUE }T

CREATE EDGES 0 , 255 ,
CREATE OVER-BYTE 256 ,
CREATE UNDER-BYTE -1 ,
T{ EDGES 2 >HEX S" 00ff" STR= -> TRUE }T
T{ OVER-BYTE 1 ' >HEX CATCH NIP NIP -> -12 }T
T{ UNDER-BYTE 1 ' >HEX CATCH NIP NIP -> -12 }T
T{ S" 日" ' >HEX CATCH NIP NIP -> -12 }T
T{ S" 4" ' HEX> CATCH NIP NIP -> -273 }T
T{ S" 4 8 6" ' HEX> CATCH NIP NIP -> -273 }T
T{ S" 4g" ' HEX> CATCH NIP NIP -> -273 }T
T{ S" 0x41" ' HEX> CATCH NIP NIP -> -273 }T

TESTING >BASE64 >BASE64URL BASE64>

T{ S" " >BASE64 NIP S" " >BASE64URL NIP -> 0 0 }T
T{ S" f" >BASE64 S" Zg==" STR= S" fo" >BASE64 S" Zm8=" STR= S" foo" >BASE64 S" Zm9v" STR= -> TRUE TRUE TRUE }T
T{ S" foob" >BASE64 S" Zm9vYg==" STR= S" fooba" >BASE64 S" Zm9vYmE=" STR= S" foobar" >BASE64 S" Zm9vYmFy" STR= -> TRUE TRUE TRUE }T
T{ S" f" >BASE64URL S" Zg" STR= S" fo" >BASE64URL S" Zm8" STR= S" foobar" >BASE64URL S" Zm9vYmFy" STR= -> TRUE TRUE TRUE }T
T{ S" fbff" HEX> >BASE64 S" +/8=" STR= S" fbff" HEX> >BASE64URL S" -_8" STR= -> TRUE TRUE }T

T{ S" Zm9vYmFy" BASE64> S" foobar" STR= S" Zm9vYmE=" BASE64> S" fooba" STR= S" Zm9vYg==" BASE64> S" foob" STR= -> TRUE TRUE TRUE }T
T{ S" Zg" BASE64> S" f" STR= S" Zg=" BASE64> S" f" STR= S" Zg==" BASE64> S" f" STR= -> TRUE TRUE TRUE }T
T{ S" +/8=" BASE64> >HEX S" fbff" STR= S" -_8" BASE64> >HEX S" fbff" STR= -> TRUE TRUE }T
T{ S\" Zm9v\r\nYmFy\n" BASE64> S" foobar" STR= S" Zm 9v Ym Fy" BASE64> S" foobar" STR= -> TRUE TRUE }T
T{ S" " BASE64> NIP S" ==" BASE64> NIP -> 0 0 }T
T{ S" ada:secret" >BASE64 BASE64> S" ada:secret" STR= -> TRUE }T

T{ S" Zm9v!" ' BASE64> CATCH NIP NIP -> -273 }T
T{ S" Z" ' BASE64> CATCH NIP NIP -> -273 }T
T{ S" Zm9vY" ' BASE64> CATCH NIP NIP -> -273 }T
T{ S" Zg==Zg==" ' BASE64> CATCH NIP NIP -> -273 }T
T{ S" Zm=9v" ' BASE64> CATCH NIP NIP -> -273 }T
T{ S" 日本" ' BASE64> CATCH NIP NIP -> -273 }T
T{ S" 日" ' >BASE64 CATCH NIP NIP S" 日" ' >BASE64URL CATCH NIP NIP -> -12 -12 }T

TESTING >PEM PEM>

: HEX-48 ( -- addr u )  S" 000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f202122232425262728292a2b2c2d2e2f" ;
: HEX-49 ( -- addr u )  S" 000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f202122232425262728292a2b2c2d2e2f30" ;
: TWO-BLOCKS ( -- addr u )  S\" -----BEGIN A-----\nSGkh\n-----END A-----\n-----BEGIN B-----\nWWVz\n-----END B-----\n" ;
CREATE ALL-BYTES 256 CHARS ALLOT
: FILL-BYTES ( -- )  256 0 DO  I ALL-BYTES I CHARS + C!  LOOP ;
FILL-BYTES

T{ S" Hi!" S" MESSAGE" >PEM S\" -----BEGIN MESSAGE-----\nSGkh\n-----END MESSAGE-----\n" STR= -> TRUE }T
T{ S" " S" X" >PEM S\" -----BEGIN X-----\n-----END X-----\n" STR= -> TRUE }T
T{ HEX-48 HEX> S" A" >PEM S\" -----BEGIN A-----\nAAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8gISIjJCUmJygpKissLS4v\n-----END A-----\n" STR= -> TRUE }T
T{ HEX-49 HEX> S" A" >PEM S\" -----BEGIN A-----\nAAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8gISIjJCUmJygpKissLS4v\nMA==\n-----END A-----\n" STR= -> TRUE }T
T{ S" Hi!" S" PRIVATE KEY" >PEM S\" -----BEGIN PRIVATE KEY-----\nSGkh\n-----END PRIVATE KEY-----\n" STR= -> TRUE }T
T{ S" Hi!" S" X509 CRL" >PEM PEM> S" Hi!" STR= -> TRUE }T
T{ S" Hi!" S" A-B C" >PEM PEM> S" Hi!" STR= -> TRUE }T
T{ ALL-BYTES 256 S" DATA" >PEM PEM> ALL-BYTES 256 STR= -> TRUE }T
T{ ALL-BYTES 256 S" DATA" >PEM NIP -> 390 }T
T{ S" 日" S" A" ' >PEM CATCH NIP NIP NIP NIP -> -12 }T
T{ S" Hi!" S"  KEY" ' >PEM CATCH NIP NIP NIP NIP -> -24 }T
T{ S" Hi!" S" KEY " ' >PEM CATCH NIP NIP NIP NIP -> -24 }T
T{ S" Hi!" S" -KEY" ' >PEM CATCH NIP NIP NIP NIP -> -24 }T
T{ S" Hi!" S" KEY-" ' >PEM CATCH NIP NIP NIP NIP -> -24 }T
T{ S" Hi!" S" A--B" ' >PEM CATCH NIP NIP NIP NIP -> -24 }T
T{ S" Hi!" S" A  B" ' >PEM CATCH NIP NIP NIP NIP -> -24 }T
T{ S" Hi!" S" A- B" ' >PEM CATCH NIP NIP NIP NIP -> -24 }T
T{ S" Hi!" S" CLÉ" ' >PEM CATCH NIP NIP NIP NIP -> -24 }T
T{ S" Hi!" S\" A\tB" ' >PEM CATCH NIP NIP NIP NIP -> -24 }T
T{ 0 -1 S" A" ' >PEM CATCH NIP NIP NIP NIP -> -9 }T

T{ S\" -----BEGIN A-----\nSGkh\n-----END A-----" PEM> S" Hi!" STR= -> TRUE }T
T{ S\" -----BEGIN A-----\r\nSGkh\r\n-----END A-----\r\n" PEM> S" Hi!" STR= -> TRUE }T
T{ S\" Made by the weather station\n-----BEGIN A-----\nSGkh\n-----END A-----\nEnd of file" PEM> S" Hi!" STR= -> TRUE }T
T{ S\" -----BEGIN A-----\nSG\n  kh\n-----END A-----\n" PEM> S" Hi!" STR= -> TRUE }T
T{ TWO-BLOCKS PEM> S" Hi!" STR= -> TRUE }T
T{ TWO-BLOCKS 39 /STRING PEM> S" Yes" STR= -> TRUE }T
T{ S\" -----BEGIN X-----\n-----END X-----\n" PEM> NIP -> 0 }T
T{ S" " ' PEM> CATCH NIP NIP -> -39 }T
T{ S" SGkh" ' PEM> CATCH NIP NIP -> -39 }T
T{ S\" -----BEGIN A-----\nSGkh\n-----END B-----\n" ' PEM> CATCH NIP NIP -> -273 }T
T{ S\" -----BEGIN A-----\nSG!h\n-----END A-----\n" ' PEM> CATCH NIP NIP -> -273 }T
T{ S\" -----BEGIN A-----\nSGkh\n" ' PEM> CATCH NIP NIP -> -39 }T
T{ S\" -----BEGIN A-----\nSG!h\n-----END A-----\n-----BEGIN B-----\nWWVz\n-----END B-----\n" ' PEM> CATCH NIP NIP -> -273 }T
T{ S\" -----BEGIN A-----\nSGkh\n-----END B-----\n-----BEGIN B-----\nWWVz\n-----END B-----\n" ' PEM> CATCH NIP NIP -> -273 }T
T{ S" -----BEGIN A-----" ' PEM> CATCH NIP NIP -> -39 }T
T{ 0 -1 ' PEM> CATCH NIP NIP -> -9 }T

TESTING SHA256 HMAC-SHA256

T{ S" " SHA256 >HEX S" e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855" STR= -> TRUE }T
T{ S" abc" SHA256 >HEX S" ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad" STR= -> TRUE }T
T{ S" abcdbcdecdefdefgefghfghighijhijkijkljklmklmnlmnomnopnopq" SHA256 >HEX S" 248d6a61d20638b8e5c026930c3e6039a33ce45964ff2167f6ecedd419db06c1" STR= -> TRUE }T
: MILLION-A ( -- addr u )  1000000 ALLOCATE THROW DUP 1000000 [CHAR] a FILL 1000000 ;
T{ MILLION-A 2DUP SHA256 >HEX S" cdc76e5c9914fb9281a1c7e284d73e67f1809a48a497200e046d39ccc7112cd0" STR= -ROT DROP FREE THROW -> TRUE }T
T{ S" café" >UTF8 SHA256 >HEX S" 850f7dc43910ff890f8879c0ed26fe697c93a067ad93a7d50f466a7028a9bf4e" STR= -> TRUE }T
T{ S" abc" SHA256 NIP -> 32 }T
T{ S" abc" SHA256 DROP DUP C@ SWAP 31 CHARS + C@ -> 186 173 }T
T{ S" abc" SHA256 >BASE64 S" ungWv48Bz+pBQUDeXa4iI7ADYaOWF3qctBD/YfIAFa0=" STR= -> TRUE }T
T{ S" 日" ' SHA256 CATCH NIP NIP -> -12 }T

T{ S" abc" S" abc.bin" SPIT-FILE S" abc.bin" R/O BIN OPEN-FILE THROW DUP SLURP-FID 2DUP SHA256 >HEX S" ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad" STR= -ROT DROP FREE THROW SWAP CLOSE-FILE THROW -> TRUE }T

T{ S" Hi There" S" 0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b" HEX> HMAC-SHA256 >HEX S" b0344c61d8db38535ca8afceaf0bf12b881dc200c9833da726e9376c2e32cff7" STR= -> TRUE }T
T{ S" what do ya want for nothing?" S" Jefe" HMAC-SHA256 >HEX S" 5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843" STR= -> TRUE }T
T{ S" Test Using Larger Than Block-Size Key - Hash Key First" S" aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" HEX> HMAC-SHA256 >HEX S" 60e431591ee0b67f0d8a26aacbf5b77f8e0bc6213728c5140546040f0ee37f54" STR= -> TRUE }T
T{ S" msg" S" kkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkk" HMAC-SHA256 >HEX S" d62ad25bb128e96ab6ef43464aaf2bb91b5b85f013381e9ba6be747e8d0911b2" STR= -> TRUE }T
T{ S" msg" S" kkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkk" HMAC-SHA256 >HEX S" c65585780e821bd312cfaa440c33cb28d6af6b323d4977ae83934834ce589e38" STR= -> TRUE }T
T{ S" GET /orders" S" secret" HMAC-SHA256 NIP -> 32 }T
T{ S" 20261214" S" secret" HMAC-SHA256 S" us-east-1" 2SWAP HMAC-SHA256 >HEX S" 6bd0d883e5f6f8f3f42f0347104132fe08fffe164cca645694f3cbeccc19eca8" STR= -> TRUE }T
T{ S" " S" " HMAC-SHA256 >HEX S" b613679a0814d9ec772f95d778c35fc5ff1697c493715653c6c712144292c5ad" STR= -> TRUE }T
T{ S" 日" S" key" ' HMAC-SHA256 CATCH >R 2DROP 2DROP R> -> -12 }T
T{ S" msg" S" 日" ' HMAC-SHA256 CATCH >R 2DROP 2DROP R> -> -12 }T

TESTING >URL URL>

T{ S" AZaz09-._~" >URL S" AZaz09-._~" STR= -> TRUE }T
T{ S" a b&c=d/e?f+g%h#i" >URL S" a%20b%26c%3Dd%2Fe%3Ff%2Bg%25h%23i" STR= -> TRUE }T
T{ S" café ☕" >URL S" caf%C3%A9%20%E2%98%95" STR= -> TRUE }T
T{ S" 😀" >URL S" %F0%9F%98%80" STR= -> TRUE }T
T{ S" " >URL NIP -> 0 }T
T{ S\" \n\t" >URL S" %0A%09" STR= -> TRUE }T
T{ NOT-CHARS 1 ' >URL CATCH NIP NIP -> -12 }T
T{ NOT-CHARS CELL+ 1 ' >URL CATCH NIP NIP -> -12 }T
T{ NOT-CHARS 2 CELLS + 1 ' >URL CATCH NIP NIP -> -12 }T
T{ LOW-HALF 2 ' >URL CATCH NIP NIP -> -12 }T
T{ 0 -1 ' >URL CATCH NIP NIP -> -9 }T

T{ S" caf%C3%A9%20%E2%98%95" URL> S" café ☕" STR= -> TRUE }T
T{ S" caf%c3%a9" URL> S" café" STR= -> TRUE }T
T{ S" a+b" URL> S" a+b" STR= -> TRUE }T
T{ S" café ☕" URL> S" café ☕" STR= -> TRUE }T
T{ S" %25%2541" URL> S" %%41" STR= -> TRUE }T
T{ S" " URL> NIP -> 0 }T
T{ S" é%C3%A9" URL> S" éé" STR= -> TRUE }T
T{ S" %F0%9F%98%80" URL> DROP @ -> $1F600 }T
T{ S" a b/c?d=é&f" >URL URL> S" a b/c?d=é&f" STR= -> TRUE }T
T{ S" %FF" ' URL> CATCH NIP NIP -> -273 }T
T{ S" %C3x" ' URL> CATCH NIP NIP -> -273 }T
T{ S" %ED%A0%80" ' URL> CATCH NIP NIP -> -273 }T
T{ S" %C0%AF" ' URL> CATCH NIP NIP -> -273 }T
T{ S" %C3" ' URL> CATCH NIP NIP -> -39 }T
T{ S" a%E2%82" ' URL> CATCH NIP NIP -> -39 }T
T{ S" 100%" ' URL> CATCH NIP NIP -> -39 }T
T{ S" %4" ' URL> CATCH NIP NIP -> -39 }T
T{ S" %4g" ' URL> CATCH NIP NIP -> -273 }T
T{ S" %%41" ' URL> CATCH NIP NIP -> -273 }T

TESTING >HTML

T{ S" Fish & <Chips>" >HTML S" Fish &amp; &lt;Chips&gt;" STR= -> TRUE }T
T{ S\" \"it's\"" >HTML S" &quot;it&#39;s&quot;" STR= -> TRUE }T
T{ S" &amp;" >HTML S" &amp;amp;" STR= -> TRUE }T
T{ S" café ☕ plain" >HTML S" café ☕ plain" STR= -> TRUE }T
T{ S" " >HTML NIP -> 0 }T
T{ 0 -1 ' >HTML CATCH NIP NIP -> -9 }T

TESTING IP? IP-IN?

T{ S" 0.0.0.0" IP? S" 192.168.1.20" IP? S" 255.255.255.255" IP? -> TRUE TRUE TRUE }T
T{ S" ::" IP? S" ::1" IP? S" 2001:db8::1" IP? S" 2001:DB8::AB:CD" IP? -> TRUE TRUE TRUE TRUE }T
T{ S" 1:2:3:4:5:6:7:8" IP? S" 1::" IP? S" 1:2:3:4:5:6:7::" IP? S" ::2:3:4:5:6:7:8" IP? S" 0001:00a::" IP? -> TRUE TRUE TRUE TRUE TRUE }T
T{ S" ::ffff:192.168.1.20" IP? S" ::1.2.3.4" IP? S" 1:2:3:4:5:6:1.2.3.4" IP? -> TRUE TRUE TRUE }T
T{ S" fe80::1%eth0" IP? S" fe80::%2" IP? S" ::ffff:1.2.3.4%en0" IP? -> TRUE TRUE TRUE }T
T{ S" " IP? S" 1" IP? S" 1.2.3" IP? S" 1.2.3.4.5" IP? S" 256.0.0.1" IP? S" 1.2.3.256" IP? -> FALSE FALSE FALSE FALSE FALSE FALSE }T
T{ S" 01.2.3.4" IP? S" 1.2.3.04" IP? S" 1.2.3.00" IP? S" 1..2.3" IP? S" .1.2.3" IP? S" 1.2.3." IP? -> FALSE FALSE FALSE FALSE FALSE FALSE }T
T{ S"  1.2.3.4" IP? S" 1.2.3.4 " IP? S" 1.2.3.4:80" IP? S" 1.2.3.4%eth0" IP? S" 0x7f.0.0.1" IP? S" １.２.３.４" IP? -> FALSE FALSE FALSE FALSE FALSE FALSE }T
T{ S" [::1]" IP? S" ::1/128" IP? S" 1:2:3:4:5:6:7:8:9" IP? S" 1:2:3:4:5:6:7:8::" IP? S" :::1" IP? S" 1::2::3" IP? -> FALSE FALSE FALSE FALSE FALSE FALSE }T
T{ S" 12345::" IP? S" ::g" IP? S" fe80::1%" IP? S" %eth0" IP? S" 1:2:3:4:5:1.2.3.4" IP? S" ::1.2.3" IP? -> FALSE FALSE FALSE FALSE FALSE FALSE }T
T{ S" ::01.2.3.4" IP? S" 1:" IP? S" :1" IP? S" 1:2:3:4:5:6:7" IP? S" ::ffff:1.2.3.4:5" IP? S" weather.example" IP? -> FALSE FALSE FALSE FALSE FALSE FALSE }T
T{ 0 -1 ' IP? CATCH NIP NIP -> -9 }T

T{ S" 10.1.2.3" S" 10.0.0.0/8" IP-IN? S" 11.0.0.1" S" 10.0.0.0/8" IP-IN? -> TRUE FALSE }T
T{ S" 10.1.2.3" S" 10.1.2.3/32" IP-IN? S" 10.1.2.4" S" 10.1.2.3/32" IP-IN? S" 8.8.8.8" S" 0.0.0.0/0" IP-IN? -> TRUE FALSE TRUE }T
T{ S" 192.168.1.200" S" 192.168.1.128/25" IP-IN? S" 192.168.1.100" S" 192.168.1.128/25" IP-IN? -> TRUE FALSE }T
T{ S" 172.31.255.255" S" 172.16.0.0/12" IP-IN? S" 172.32.0.0" S" 172.16.0.0/12" IP-IN? -> TRUE FALSE }T
T{ S" 10.1.2.3" S" 10.200.0.0/8" IP-IN? S" 10.1.2.3" S" 10.0.0.0/0" IP-IN? -> TRUE TRUE }T
T{ S" 2001:db8::1" S" 2001:db8::/32" IP-IN? S" 2001:db9::1" S" 2001:db8::/32" IP-IN? S" ::1" S" ::1/128" IP-IN? S" 2001:db8::1" S" ::/0" IP-IN? -> TRUE FALSE TRUE TRUE }T
T{ S" fe80::1" S" fe80::/10" IP-IN? S" febf::1" S" fe80::/10" IP-IN? S" fec0::1" S" fe80::/10" IP-IN? -> TRUE TRUE FALSE }T
T{ S" 10.1.2.3" S" ::/0" IP-IN? S" ::ffff:10.1.2.3" S" 10.0.0.0/8" IP-IN? S" ::ffff:10.1.2.3" S" ::ffff:10.0.0.0/104" IP-IN? -> FALSE FALSE TRUE }T
T{ S" fe80::1%eth0" S" fe80::/10" IP-IN? S" not an address" S" 10.0.0.0/8" IP-IN? S" " S" 10.0.0.0/8" IP-IN? -> FALSE FALSE FALSE }T

: RANGE-ERROR ( addr u -- n )  S" 10.1.2.3" 2SWAP ['] IP-IN? CATCH >R 2DROP 2DROP R> ;
T{ S" 10.0.0.0" RANGE-ERROR S" 10.0.0.0/33" RANGE-ERROR S" ::/129" RANGE-ERROR S" 10.0.0.0/08" RANGE-ERROR -> -24 -24 -24 -24 }T
T{ S" 10.0.0.0/" RANGE-ERROR S" 10.0.0.0/+8" RANGE-ERROR S" 10.0.0/8" RANGE-ERROR S" 10.0.0.0/8/8" RANGE-ERROR -> -24 -24 -24 -24 }T
T{ S" fe80::%eth0/10" RANGE-ERROR S" /8" RANGE-ERROR S" " RANGE-ERROR S" 10.0.0.0/1000" RANGE-ERROR -> -24 -24 -24 -24 }T
T{ S" 10.1.2.3" 0 -1 ' IP-IN? CATCH >R 2DROP 2DROP R> -> -9 }T

S" abc.bin" DELETE-FILE THROW  S" crossing.bin" DELETE-FILE THROW  S" mixed.bin" DELETE-FILE THROW  S" read.csv" DELETE-FILE THROW  S" rows.csv" DELETE-FILE THROW

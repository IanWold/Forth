TESTING DEFLATE INFLATE

: FREED ( addr u -- )  DROP FREE THROW ;
: SAME-FREED ( addr1 u1 addr2 u2 -- flag )  2OVER 2OVER S= >R FREED 2DROP R> ;
: DEFLATED? ( addr u -- flag )  2DUP DEFLATE INFLATE S= ;
: GZIPPED? ( addr u -- flag )  2DUP GZIP GUNZIP S= ;
: PACKED-SIZE ( addr u xt -- n )  EXECUTE NIP ;
: UNPACKS-TO? ( addr1 u1 xt addr2 u2 -- flag )  2>R EXECUTE 2R> S= ;
: UNPACK-CAUGHT ( addr u xt -- n )  CATCH NIP NIP ;

VARIABLE WORDS$
: WORDS-TEXT ( n -- addr u )  S" " WORDS$ $! 0 ?DO I 7 MOD 0= IF S" the " ELSE S" quick brown fox " THEN WORDS$ $+! I N>S WORDS$ $+! LOOP WORDS$ $@ ;

CREATE ALL-BYTES 256 CHARS ALLOT
: FILL-BYTES ( -- )  256 0 DO I ALL-BYTES I CHARS + C! LOOP ;
FILL-BYTES

VARIABLE NOISE-SEED
: NOISE-BYTE ( -- c )  NOISE-SEED @ 1103515245 * 12345 + $7FFFFFFF AND DUP NOISE-SEED ! 16 RSHIFT 255 AND ;
: NOISE ( n -- addr u )  1 NOISE-SEED ! DUP CHARS ALLOCATE THROW SWAP 2DUP 0 ?DO NOISE-BYTE OVER I CHARS + C! LOOP DROP ;
: SAME-BYTES ( n c -- addr u )  OVER CHARS ALLOCATE THROW >R  R@ 2 PICK ROT FILL  R> SWAP ;

T{ S" " DEFLATED? -> TRUE }T
T{ S" a" DEFLATED? S" ab" DEFLATED? S" Hello" DEFLATED? -> TRUE TRUE TRUE }T
T{ ALL-BYTES 256 DEFLATED? -> TRUE }T
T{ 3000 WORDS-TEXT DEFLATED? -> TRUE }T
T{ 3000 WORDS-TEXT ' DEFLATE PACKED-SIZE 3000 WORDS-TEXT NIP 4 / < -> TRUE }T
T{ 200000 NOISE 2DUP DEFLATED? -ROT FREED -> TRUE }T
T{ 200000 NOISE 2DUP ' DEFLATE PACKED-SIZE -ROT FREED 200000 200100 WITHIN -> TRUE }T
T{ 300000 65 SAME-BYTES 2DUP DEFLATED? -ROT FREED -> TRUE }T
T{ 300000 65 SAME-BYTES 2DUP ' DEFLATE PACKED-SIZE -ROT FREED 1000 < -> TRUE }T
T{ S" " ' DEFLATE PACKED-SIZE -> 2 }T

T{ S" f348cdc9c90700" HEX> ' INFLATE S" Hello" UNPACKS-TO? -> TRUE }T
T{ S" 0300" HEX> ' INFLATE S" " UNPACKS-TO? -> TRUE }T
T{ S" 010500faff48656c6c6f" HEX> ' INFLATE S" Hello" UNPACKS-TO? -> TRUE }T
T{ S" 789c030000000001" HEX> ' INFLATE S" " UNPACKS-TO? -> TRUE }T
T{ S" 789cf348cdc9c90700058c01f5" HEX> ' INFLATE S" Hello" UNPACKS-TO? -> TRUE }T
T{ S" 7801010500faff48656c6c6f058c01f5" HEX> ' INFLATE S" Hello" UNPACKS-TO? -> TRUE }T

VARIABLE DYNAMIC$
S" 3d8e410e83201444af32dd379ca3e9aa49bd000a028a7c0511e5f4fdd6b4eb79f3665eb21b311d68694771ab45ef360d45550778b7648a18b249020f2ad8f4ee82f10796ecb8a664bfa2" DYNAMIC$ $!
S" ea36cac4d034dfd0587d0958c7241bab8cea4aaf923f04deb3756107f568fd39bf6419d77a674a197d9ed9a8083485a022cb0206eac604abfd8c5eeedfbbce9cbe2af064839225c1d3a67f51fa2f5c6ef101" DYNAMIC$ $+!
VARIABLE PANGRAMS$
S" Pack my box with five dozen liquor jugs. How vexingly quick daft zebras jump! The five boxing wizards jump quickly. " PANGRAMS$ $!
S" Sphinx of black quartz, judge my vow. Two driven jocks help fax my big quiz. Jackdaws love my big sphinx of quartz." PANGRAMS$ $+!
T{ DYNAMIC$ $@ HEX> ' INFLATE PANGRAMS$ $@ UNPACKS-TO? -> TRUE }T

T{ S" 789c" HEX> ' INFLATE UNPACK-CAUGHT -> -39 }T
T{ S" 07" HEX> ' INFLATE UNPACK-CAUGHT -> -288 }T
T{ S" 010500fbff48656c6c6f" HEX> ' INFLATE UNPACK-CAUGHT -> -288 }T
T{ S" 010500faff48656c" HEX> ' INFLATE UNPACK-CAUGHT -> -39 }T
T{ S" 789cf348cdc9c90700058c01f6" HEX> ' INFLATE UNPACK-CAUGHT -> -288 }T
T{ S" 789cf348cdc9c90700058c01f500" HEX> ' INFLATE UNPACK-CAUGHT -> -288 }T
T{ S" f348cdc9c9070000" HEX> ' INFLATE UNPACK-CAUGHT -> -288 }T
T{ S" 010500faff48656c6c6fff" HEX> ' INFLATE UNPACK-CAUGHT -> -288 }T
T{ S" 789cf348cdc9c90700058c01" HEX> ' INFLATE UNPACK-CAUGHT -> -39 }T
T{ S" 78bb00000000f348cdc9c90700" HEX> ' INFLATE UNPACK-CAUGHT -> -21 }T
T{ S" " ' INFLATE UNPACK-CAUGHT -> -39 }T
T{ S" 日" ' DEFLATE CATCH NIP NIP S" 日" ' INFLATE CATCH NIP NIP -> -12 -12 }T
T{ 0 -1 ' DEFLATE CATCH NIP NIP -> -9 }T
T{ 1 ' INFLATE CATCH NIP -> -4 }T

TESTING GZIP GUNZIP

VARIABLE JOINED

T{ S" " GZIPPED? S" Hello" GZIPPED? ALL-BYTES 256 GZIPPED? 3000 WORDS-TEXT GZIPPED? -> TRUE TRUE TRUE TRUE }T
T{ S" Hello" ' GZIP PACKED-SIZE -> 25 }T
T{ S" Hello" GZIP DROP 10 >HEX S" 1f8b08000000000000ff" COMPARE -> 0 }T
T{ S" 1f8b08000000000002fff348cdc9c907008289d1f705000000" HEX> ' GUNZIP S" Hello" UNPACKS-TO? -> TRUE }T
T{ S" 1f8b081e000000000003060041420200686968656c6c6f2e747874006120636f6d6d656e74009544f348cdc9c907008289d1f705000000" HEX> ' GUNZIP S" Hello" UNPACKS-TO? -> TRUE }T
T{ S" 1f8b08020000000000ff90c9f348cdc9c907008289d1f705000000" HEX> ' GUNZIP S" Hello" UNPACKS-TO? -> TRUE }T
T{ S" 1f8b08000000000002fff348cdc9c907008289d1f705000000" HEX> JOINED $! S" 1f8b08000000000002ff0bcf2fca490100473eb6fb05000000" HEX> JOINED $+! -> }T
T{ JOINED $@ ' GUNZIP S" HelloWorld" UNPACKS-TO? -> TRUE }T
T{ S" 00000000" HEX> JOINED $+! JOINED $@ ' GUNZIP S" HelloWorld" UNPACKS-TO? -> TRUE }T
T{ S" 01" HEX> JOINED $+! JOINED $@ ' GUNZIP UNPACK-CAUGHT -> -288 }T
T{ S" Hello" ' GUNZIP UNPACK-CAUGHT -> -288 }T
T{ S" " ' GUNZIP UNPACK-CAUGHT -> -39 }T
T{ S" 1f8b" HEX> ' GUNZIP UNPACK-CAUGHT -> -39 }T
T{ S" 1f8b07000000000002fff348cdc9c907008289d1f705000000" HEX> ' GUNZIP UNPACK-CAUGHT -> -288 }T
T{ S" 1f8b08200000000002fff348cdc9c907008289d1f705000000" HEX> ' GUNZIP UNPACK-CAUGHT -> -288 }T
T{ S" 1f8b08000000000002fff348cdc9c907008289d1f605000000" HEX> ' GUNZIP UNPACK-CAUGHT -> -288 }T
T{ S" 1f8b08000000000002fff348cdc9c907008289d1f706000000" HEX> ' GUNZIP UNPACK-CAUGHT -> -288 }T
T{ S" 1f8b08020000000000ff91c9f348cdc9c907008289d1f705000000" HEX> ' GUNZIP UNPACK-CAUGHT -> -288 }T
T{ S" 1f8b08020000000000ff90" HEX> ' GUNZIP UNPACK-CAUGHT -> -39 }T
T{ S" 1f8b08000000000002fff348cdc9c907008289d1f7050000" HEX> ' GUNZIP UNPACK-CAUGHT -> -39 }T
T{ S" 日" ' GZIP CATCH NIP NIP S" 日" ' GUNZIP CATCH NIP NIP -> -12 -12 }T
T{ 1 ' GUNZIP CATCH NIP -> -4 }T
T{ JOINED $FREE -> }T

TESTING GZIP GUNZIP with the gzip command

: SAVE-BYTES ( addr1 u1 addr2 u2 -- )  W/O BIN CREATE-FILE THROW >R R@ WRITE-FILE THROW R> CLOSE-FILE THROW ;
: LOAD-BYTES ( addr u -- addr2 u2 )  R/O BIN OPEN-FILE THROW DUP SLURP-FID ROT CLOSE-FILE THROW ;
: SAME-AS-FILE? ( addr1 u1 addr2 u2 -- flag )  LOAD-BYTES 2OVER 2OVER S= >R FREED FREED R> ;
: GZIP-READS? ( addr u -- flag )  2DUP S" sample.bin" SAVE-BYTES GZIP S" sample.gz" SAVE-BYTES  S" gzip -dc sample.gz | cmp -s - sample.bin" SYSTEM $? 0= ;
: PACKED-BY-GZIP ( addr1 u1 addr2 u2 -- addr3 u3 )  2SWAP S" sample.bin" SAVE-BYTES  S" gzip %s -c sample.bin > sample.gz" FORMAT SYSTEM  S" sample.gz" LOAD-BYTES ;
: GUNZIPS? ( addr1 u1 addr2 u2 -- flag )  2OVER 2SWAP PACKED-BY-GZIP 2DUP GUNZIP 2SWAP FREED S= ;
VARIABLE MIXED$
: MIXED ( -- addr u )  3000 WORDS-TEXT MIXED$ $!  50000 NOISE 2DUP MIXED$ $+! FREED  100000 65 SAME-BYTES 2DUP MIXED$ $+! FREED  3000 WORDS-TEXT MIXED$ $+!  MIXED$ $@ ;

T{ S" " GZIP-READS? S" *" GZIP-READS? ALL-BYTES 256 GZIP-READS? -> TRUE TRUE TRUE }T
T{ 20000 WORDS-TEXT GZIP-READS? MIXED GZIP-READS? -> TRUE TRUE }T
T{ 300000 65 SAME-BYTES 2DUP GZIP-READS? -ROT FREED -> TRUE }T
T{ 100000 NOISE 2DUP GZIP-READS? -ROT FREED -> TRUE }T
T{ S" " S" -6" GUNZIPS? ALL-BYTES 256 S" -6" GUNZIPS? -> TRUE TRUE }T
T{ 20000 WORDS-TEXT S" -1" GUNZIPS? 20000 WORDS-TEXT S" -9" GUNZIPS? MIXED S" -6" GUNZIPS? -> TRUE TRUE TRUE }T
T{ 300000 65 SAME-BYTES 2DUP S" -1" GUNZIPS? -ROT FREED -> TRUE }T
T{ 100000 NOISE 2DUP S" -9" GUNZIPS? -ROT FREED -> TRUE }T
T{ MIXED$ $FREE S" sample.bin" DELETE-FILE S" sample.gz" DELETE-FILE -> 0 0 }T

TESTING unpacking stops at the longest string

: BOMB ( -- )  1000000 0 SAME-BYTES 2DUP GZIP 2SWAP FREED  S" " JOINED $!  17 0 DO 2DUP JOINED $+! LOOP 2DROP ;
T{ BOMB JOINED $@ NIP 20000 < -> TRUE }T
T{ JOINED $@ ' GUNZIP UNPACK-CAUGHT -> -59 }T
T{ JOINED $FREE -> }T

TESTING OPEN-GUNZIP

0 VALUE PACKED
0 VALUE UNPACKED
VARIABLE TOTAL
CREATE LINE 100 CHARS ALLOT
: ADD-LINE ( addr u -- )  S>N? DROP TOTAL +! ;
: WRITE-GZIP ( addr1 u1 addr2 u2 -- )  W/O BIN CREATE-FILE THROW TO PACKED  GZIP PACKED WRITE-FILE THROW  PACKED CLOSE-FILE THROW ;
: GUNZIPPED ( addr u fam -- fileid )  OPEN-FILE THROW DUP TO PACKED OPEN-GUNZIP THROW ;

T{ S\" one\ntwo\r\nthree" S" lines.gz" WRITE-GZIP -> }T
T{ S" lines.gz" R/O GUNZIPPED TO UNPACKED -> }T
T{ LINE 100 UNPACKED READ-LINE ROT LINE SWAP S" one" S= -> TRUE 0 TRUE }T
T{ LINE 100 UNPACKED READ-LINE ROT LINE SWAP S" two" S= -> TRUE 0 TRUE }T
T{ LINE 100 UNPACKED READ-LINE ROT LINE SWAP S" three" S= -> TRUE 0 TRUE }T
T{ LINE 100 UNPACKED READ-LINE -> 0 FALSE 0 }T
T{ UNPACKED FILE-POSITION NIP NIP 0= UNPACKED FILE-SIZE NIP NIP 0= -> FALSE FALSE }T
T{ S" more" UNPACKED WRITE-FILE 0= -> FALSE }T
T{ UNPACKED CLOSE-FILE PACKED CLOSE-FILE -> 0 0 }T
T{ S" lines.gz" DELETE-FILE -> 0 }T

T{ S" seq 1000 | gzip > numbers.gz" SYSTEM $? -> 0 }T
T{ 0 TOTAL ! S" numbers.gz" R/O GUNZIPPED DUP ' ADD-LINE EACH-LINE CLOSE-FILE PACKED CLOSE-FILE TOTAL @ -> 0 0 500500 }T
T{ S" numbers.gz" R/O OPEN-FILE THROW TO PACKED PACKED OPEN-GUNZIP SWAP TO UNPACKED -> 0 }T
T{ UNPACKED SLURP-FID SWAP FREE UNPACKED CLOSE-FILE -> 3893 0 0 }T
T{ PACKED FILE-POSITION NIP NIP 0= PACKED CLOSE-FILE -> TRUE 0 }T

T{ S" café" >UTF8 S" cafe.gz" WRITE-GZIP -> }T
T{ S" cafe.gz" R/O GUNZIPPED DUP SLURP-FID 2DUP S" café" >UTF8 S= -ROT FREED SWAP CLOSE-FILE PACKED CLOSE-FILE -> TRUE 0 0 }T
T{ S" cafe.gz" R/O GUNZIPPED DUP UTF8 OPEN-TEXT THROW DUP SLURP-FID 2DUP S" café" S= -ROT FREED SWAP CLOSE-FILE ROT CLOSE-FILE PACKED CLOSE-FILE -> TRUE 0 0 0 }T
T{ S" cafe.gz" R/O BIN GUNZIPPED DUP SLURP-FID 2DUP S" café" >UTF8 S= -ROT FREED SWAP CLOSE-FILE PACKED CLOSE-FILE -> TRUE 0 0 }T
T{ S" cafe.gz" R/O BIN OPEN-FILE THROW TO PACKED LINE 2 PACKED READ-FILE THROW PACKED OPEN-GUNZIP SWAP TO UNPACKED -> 2 0 }T
T{ LINE 100 UNPACKED READ-LINE UNPACKED CLOSE-FILE PACKED CLOSE-FILE -> 0 0 -71 0 0 }T

: WRITE-HEADED ( -- )  S" headed.gz" W/O BIN CREATE-FILE THROW TO PACKED  S" header" PACKED WRITE-LINE THROW  S" body" GZIP PACKED WRITE-FILE THROW  PACKED CLOSE-FILE THROW ;
T{ WRITE-HEADED S" headed.gz" R/O BIN OPEN-FILE THROW TO PACKED LINE 100 PACKED READ-LINE ROT LINE SWAP S" header" S= -> TRUE 0 TRUE }T
T{ PACKED OPEN-GUNZIP THROW DUP SLURP-FID 2DUP S" body" S= -ROT FREED SWAP CLOSE-FILE PACKED CLOSE-FILE -> TRUE 0 0 }T

T{ S" seq 3 | gzip | cat - cafe.gz" R/O BIN OPEN-PIPE THROW DUP TO PACKED OPEN-GUNZIP THROW DUP SLURP-FID 2DUP S\" 1\n2\n3\ncafé" >UTF8 S= -ROT FREED SWAP CLOSE-FILE PACKED CLOSE-FILE -> TRUE 0 0 }T

T{ S" not gzip" S" broken.gz" SPIT-FILE -> }T
T{ S" broken.gz" R/O GUNZIPPED TO UNPACKED -> }T
T{ LINE 100 UNPACKED READ-LINE UNPACKED CLOSE-FILE PACKED CLOSE-FILE -> 0 0 -71 0 0 }T
T{ S" broken.gz" R/O GUNZIPPED DUP ' ADD-LINE ' EACH-LINE CATCH NIP NIP SWAP CLOSE-FILE PACKED CLOSE-FILE -> -37 0 0 }T
T{ S" 1f8b08000000000002fff348cdc9c907008289d1f705000000" HEX> S>FILE DUP TO PACKED OPEN-GUNZIP THROW DUP SLURP-FID 2DUP S" Hello" S= -ROT FREED SWAP CLOSE-FILE PACKED CLOSE-FILE -> TRUE 0 0 }T
T{ S" ☕" S>FILE DUP TO PACKED OPEN-GUNZIP THROW DUP ' SLURP-FID CATCH NIP SWAP CLOSE-FILE PACKED CLOSE-FILE -> -37 0 0 }T
T{ STDIN OPEN-GUNZIP STDOUT OPEN-GUNZIP -> 0 -21 0 -21 }T
T{ 123456 OPEN-GUNZIP -> 0 -37 }T
T{ S" unread.gz" W/O CREATE-FILE THROW DUP OPEN-GUNZIP ROT CLOSE-FILE -> 0 -269 0 }T
T{ ' OPEN-GUNZIP CATCH -> -4 }T
T{ S" numbers.gz" DELETE-FILE S" cafe.gz" DELETE-FILE S" broken.gz" DELETE-FILE S" headed.gz" DELETE-FILE S" unread.gz" DELETE-FILE -> 0 0 0 0 0 }T

TESTING EACH-TAR-FILE UNTAR-FILE

VARIABLE NAMES
: ADD-NAME ( addr u -- )  NAMES $+! S"  " NAMES $+! ;
: TAR-LISTED ( addr u -- addr2 u2 )  S" " NAMES $! ['] ADD-NAME EACH-TAR-FILE NAMES $@ ;
: UNTARRED? ( addr1 u1 addr2 u2 addr3 u3 -- flag )  2>R UNTAR-FILE 2R> 2SWAP SAME-FREED ;

T{ S" tarred/css" MAKE-DIR S" tarred/empty" MAKE-DIR -> 0 0 }T
T{ S" <h1>Hello</h1>" S" tarred/index.html" SPIT-FILE S" body {}" S" tarred/css/style.css" SPIT-FILE -> }T
T{ S" café" S" tarred/café.txt" SPIT-FILE S" " S" tarred/nothing.txt" SPIT-FILE -> }T
T{ S" ln -s index.html tarred/link.html" SYSTEM $? -> 0 }T
T{ S" tar cf site.tar tarred/index.html tarred/empty tarred/css/style.css tarred/link.html tarred/café.txt tarred/nothing.txt" SYSTEM $? -> 0 }T
T{ S" tar czf site.tgz -C tarred ./index.html ./css" SYSTEM $? -> 0 }T
T{ S" site.tar" TAR-LISTED S" tarred/index.html tarred/css/style.css tarred/café.txt tarred/nothing.txt " S= -> TRUE }T
T{ S" site.tgz" TAR-LISTED S" index.html css/style.css " S= -> TRUE }T
T{ S" tarred/index.html" S" site.tar" S" <h1>Hello</h1>" UNTARRED? -> TRUE }T
T{ S" ./tarred/css/style.css" S" site.tar" S" body {}" UNTARRED? -> TRUE }T
T{ S" tarred/café.txt" S" site.tar" S" café" >UTF8 UNTARRED? -> TRUE }T
T{ S" tarred/nothing.txt" S" site.tar" S" " UNTARRED? -> TRUE }T
T{ S" css/style.css" S" site.tgz" S" body {}" UNTARRED? -> TRUE }T
T{ S" tarred/link.html" S" site.tar" ' UNTAR-FILE CATCH NIP NIP NIP NIP -> -38 }T
T{ S" tarred/empty" S" site.tar" ' UNTAR-FILE CATCH NIP NIP NIP NIP -> -38 }T
T{ S" index.html" S" missing.tar" ' UNTAR-FILE CATCH NIP NIP NIP NIP -> -38 }T
T{ S" missing.tar" ' ADD-NAME ' EACH-TAR-FILE CATCH NIP NIP NIP -> -38 }T

T{ S" tarred/index.html" S" tarred/index.html" ' UNTAR-FILE CATCH NIP NIP NIP NIP -> -289 }T
T{ S" head -c 1000 site.tar > short.tar && head -c 300 site.tar > shorter.tar" SYSTEM $? -> 0 }T
T{ S" tarred/nothing.txt" S" short.tar" ' UNTAR-FILE CATCH NIP NIP NIP NIP -> -289 }T
T{ S" shorter.tar" ' ADD-NAME ' EACH-TAR-FILE CATCH NIP NIP NIP -> -289 }T
T{ S" head -c 100 site.tgz > short.tgz" SYSTEM S" short.tgz" ' ADD-NAME ' EACH-TAR-FILE CATCH NIP NIP NIP -> -289 }T
T{ S" echo new > tarred/index.html && tar rf site.tar tarred/index.html" SYSTEM $? -> 0 }T
T{ S" tarred/index.html" S" site.tar" S\" new\n" UNTARRED? -> TRUE }T

: DAMAGE ( c n addr u -- )  R/W BIN OPEN-FILE THROW >R  S>D R@ REPOSITION-FILE THROW  PAD C!  PAD 1 R@ WRITE-FILE THROW  R> CLOSE-FILE THROW ;
T{ S" cp site.tar checksum.tar" SYSTEM $? CHAR X 10 S" checksum.tar" DAMAGE -> 0 }T
T{ S" checksum.tar" ' ADD-NAME ' EACH-TAR-FILE CATCH NIP NIP NIP S" checksum.tar" DELETE-FILE -> -289 0 }T

: FIRST-NAME ( addr u -- )  NAMES $! 1 THROW ;
T{ S" site.tar" ' FIRST-NAME ' EACH-TAR-FILE CATCH NIP NIP NIP NAMES $@ S" tarred/index.html" S= -> 1 TRUE }T
T{ S" site.tar" 0 ' EACH-TAR-FILE CATCH NIP NIP NIP -> -256 }T
T{ 1 2 ' EACH-TAR-FILE CATCH NIP NIP -> -4 }T

TESTING EACH-TAR-ENTRY

CREATE PIECE 4096 CHARS ALLOT
VARIABLE PIECE-SIZE
VARIABLE GOT$
VARIABLE KEPT
: ADD-ENTRY ( addr u fileid -- )  SLURP-FID SWAP FREE THROW >R  NAMES $+!  R> S" :%d " FORMAT NAMES $+! ;
: ENTRIES-OF ( fileid -- addr u )  S" " NAMES $!  ['] ADD-ENTRY EACH-TAR-ENTRY  NAMES $@ ;
: TAR-ENTRIES ( addr u -- addr2 u2 )  R/O BIN ['] ENTRIES-OF OPEN-FILE-EXECUTE ;
: PIPED-ENTRIES ( addr u -- addr2 u2 )  R/O OPEN-PIPE THROW  DUP >R ENTRIES-OF  R> CLOSE-PIPE THROW DROP ;
: GUNZIPPED-ENTRIES ( fileid -- addr u )  OPEN-GUNZIP THROW  DUP >R ENTRIES-OF  R> CLOSE-FILE THROW ;
: PIECES ( fileid u -- addr u2 )  S" " GOT$ $!  BEGIN  PIECE OVER 3 PICK READ-FILE THROW  ?DUP WHILE  PIECE SWAP GOT$ $+!  REPEAT  2DROP GOT$ $@ ;
: ADD-PIECES ( addr u fileid -- )  >R NAMES $+!  S" =" NAMES $+!  R> PIECE-SIZE @ PIECES NAMES $+!  S" |" NAMES $+! ;
: PIECES-OF ( fileid -- addr u )  S" " NAMES $!  ['] ADD-PIECES EACH-TAR-ENTRY  NAMES $@ ;
: IN-PIECES ( addr u n -- addr2 u2 )  PIECE-SIZE !  R/O BIN ['] PIECES-OF OPEN-FILE-EXECUTE ;
: ADD-START ( addr u fileid -- )  >R NAMES $+!  S" =" NAMES $+!  PIECE 3 R> READ-FILE THROW PIECE SWAP NAMES $+!  S" |" NAMES $+! ;
: STARTS-OF ( fileid -- addr u )  S" " NAMES $!  ['] ADD-START EACH-TAR-ENTRY  NAMES $@ ;
: ADD-NUMBER ( n -- )  N>S NAMES $+!  S"  " NAMES $+! ;
: ENDS ( addr u fileid -- )  NIP NIP  DUP KEPT !  >R  PIECE 100 R@ READ-EXACTLY SWAP ADD-NUMBER ADD-NUMBER  PIECE 100 R> READ-FILE SWAP ADD-NUMBER ADD-NUMBER ;
: ALL-ENDS ( fileid -- addr u )  S" " NAMES $!  ['] ENDS EACH-TAR-ENTRY  NAMES $@ ;
: KIND ( addr u fileid -- )  NIP NIP  DUP KEPT !  DUP READER IMPLEMENTS? ADD-NUMBER  SEEKER IMPLEMENTS? ADD-NUMBER ;
: KINDS ( fileid -- addr u )  S" " NAMES $!  ['] KIND EACH-TAR-ENTRY  NAMES $@ ;
: KEEP-THROW ( addr u fileid -- )  KEPT !  2DROP  7 THROW ;
: GONE? ( fileid -- flag )  PIECE 1 ROT READ-FILE NIP 0<> ;

T{ S" site.tar" TAR-ENTRIES S" tarred/index.html:14 tarred/css/style.css:7 tarred/café.txt:5 tarred/nothing.txt:0 tarred/index.html:4 " S= -> TRUE }T
T{ S" site.tgz" TAR-ENTRIES S" index.html:14 css/style.css:7 " S= -> TRUE }T
T{ S" cat site.tgz" PIPED-ENTRIES S" index.html:14 css/style.css:7 " S= -> TRUE }T
T{ S" site.tgz" R/O BIN ' GUNZIPPED-ENTRIES OPEN-FILE-EXECUTE S" index.html:14 css/style.css:7 " S= -> TRUE }T
T{ S" site.tgz" 1 IN-PIECES S" index.html=<h1>Hello</h1>|css/style.css=body {}|" S= -> TRUE }T
T{ S" site.tgz" 7 IN-PIECES S" index.html=<h1>Hello</h1>|css/style.css=body {}|" S= -> TRUE }T
T{ S" site.tgz" 4096 IN-PIECES S" index.html=<h1>Hello</h1>|css/style.css=body {}|" S= -> TRUE }T
T{ S" site.tgz" R/O BIN ' STARTS-OF OPEN-FILE-EXECUTE S" index.html=<h1|css/style.css=bod|" S= -> TRUE }T
T{ S" site.tgz" R/O BIN ' ALL-ENDS OPEN-FILE-EXECUTE S" 14 -39 0 0 7 -39 0 0 " S=  KEPT @ GONE? -> TRUE TRUE }T
T{ S" site.tgz" R/O BIN ' KINDS OPEN-FILE-EXECUTE S" -1 0 -1 0 " S=  KEPT @ GONE? -> TRUE TRUE }T
T{ S" site.tgz" R/O BIN OPEN-FILE THROW DUP ' KEEP-THROW ' EACH-TAR-ENTRY CATCH NIP NIP SWAP CLOSE-FILE THROW  KEPT @ GONE? -> 7 TRUE }T

T{ S" short.tar" ' TAR-ENTRIES CATCH NIP NIP  NAMES $@ S" tarred/index.html:14 " S= -> -289 TRUE }T
T{ S" shorter.tar" ' TAR-ENTRIES CATCH NIP NIP -> -289 }T
T{ S" short.tgz" ' TAR-ENTRIES CATCH NIP NIP -> -289 }T
T{ S" tarred/index.html" ' TAR-ENTRIES CATCH NIP NIP -> -289 }T
T{ S" written.tar" W/O CREATE-FILE THROW DUP ' ADD-ENTRY ' EACH-TAR-ENTRY CATCH NIP NIP SWAP CLOSE-FILE THROW  S" written.tar" DELETE-FILE -> -269 0 }T
T{ 123456 ' ADD-ENTRY ' EACH-TAR-ENTRY CATCH NIP NIP -> -37 }T
T{ STDIN ' ADD-ENTRY ' EACH-TAR-ENTRY CATCH NIP NIP  STDOUT ' ADD-ENTRY ' EACH-TAR-ENTRY CATCH NIP NIP  STDERR ' ADD-ENTRY ' EACH-TAR-ENTRY CATCH NIP NIP -> -21 -21 -21 }T
T{ S" site.tar" R/O BIN OPEN-FILE THROW DUP 0 ' EACH-TAR-ENTRY CATCH NIP NIP SWAP CLOSE-FILE THROW -> -256 }T
T{ 1 ' EACH-TAR-ENTRY CATCH NIP -> -4 }T
: NEWEST ( -- u )  S" tarred/index.html" SLURP-FILE SWAP FREE THROW ;
T{ S" site.tar" R/O BIN OPEN-FILE THROW DUP TAR-SYSTEM DUP ' NEWEST FILE-SYSTEM-EXECUTE SWAP FREE THROW SWAP CLOSE-FILE THROW -> 4 }T
T{ NAMES $FREE GOT$ $FREE -> }T
T{ S" tarred" DELETE-TREE -> 0 }T
T{ S" site.tar" DELETE-FILE S" site.tgz" DELETE-FILE S" short.tar" DELETE-FILE S" shorter.tar" DELETE-FILE S" short.tgz" DELETE-FILE -> 0 0 0 0 0 }T

TESTING EACH-TAR-FILE UNTAR-FILE with each format

VARIABLE DEEP$
VARIABLE LONG$
: DEEP ( -- addr u )  S" " DEEP$ $!  20 0 DO S" folder/" DEEP$ $+! LOOP  S" deep.txt" DEEP$ $+!  DEEP$ $@ ;
: LONG-NAME ( -- addr u )  S" " LONG$ $!  200 0 DO S" n" LONG$ $+! LOOP  S" .txt" LONG$ $+!  LONG$ $@ ;
: LISTS? ( addr1 u1 addr2 u2 -- flag )  TAR-LISTED 2SWAP SEARCH NIP NIP ;
: UNTARS-PLAIN? ( addr u -- flag )  2>R  S" a.txt" 2R@ S" Hello" UNTARRED?  S" noise.bin" 2R@ UNTAR-FILE S" formats/noise.bin" SAME-AS-FILE? AND  S" link.txt" 2R> ['] UNTAR-FILE CATCH NIP NIP NIP NIP -38 = AND ;
: UNTARS-LONG? ( addr u -- flag )  2>R  2R@ UNTARS-PLAIN?  DEEP 2R@ S" Deep" UNTARRED? AND  LONG-NAME 2R@ LISTS? AND  LONG-NAME 2R@ S" Long" UNTARRED? AND  S" 日本.txt" 2R> S" こんにちは" >UTF8 UNTARRED? AND ;

T{ S" formats" DEEP DIRNAME PATH-JOIN MAKE-DIR S" ln -s a.txt formats/link.txt" SYSTEM $? -> 0 0 }T
T{ S" Hello" S" formats/a.txt" SPIT-FILE  S" Deep" S" formats" DEEP PATH-JOIN SPIT-FILE  S" Long" S" formats" LONG-NAME PATH-JOIN SPIT-FILE -> }T
T{ S" こんにちは" S" formats/日本.txt" SPIT-FILE  5000 NOISE 2DUP S" formats/noise.bin" SAVE-BYTES FREED -> }T
T{ S" cd formats && tar --format=v7 -cf ../v7.tar a.txt link.txt noise.bin" SYSTEM $? -> 0 }T
T{ S" cd formats && tar --format=ustar -cf ../ustar.tar a.txt link.txt noise.bin folder" SYSTEM $? -> 0 }T
T{ S" cd formats && tar --format=pax -cf ../pax.tar a.txt link.txt noise.bin folder n*.txt 日本.txt" SYSTEM $? -> 0 }T
T{ S" cd formats && tar --format=gnu -cf ../gnu.tar a.txt link.txt noise.bin folder n*.txt 日本.txt" SYSTEM $? -> 0 }T
T{ S" cd formats && tar --format=pax -czf ../pax.tgz a.txt link.txt noise.bin folder n*.txt 日本.txt" SYSTEM $? -> 0 }T
T{ S" cd formats && tar --format=gnu -czf ../gnu.tgz a.txt link.txt noise.bin folder n*.txt 日本.txt" SYSTEM $? -> 0 }T
T{ S" v7.tar" TAR-LISTED S" a.txt noise.bin " S= S" v7.tar" UNTARS-PLAIN? -> TRUE TRUE }T
T{ S" ustar.tar" UNTARS-PLAIN? DEEP S" ustar.tar" LISTS? DEEP S" ustar.tar" S" Deep" UNTARRED? -> TRUE TRUE TRUE }T
T{ S" pax.tar" UNTARS-LONG? S" gnu.tar" UNTARS-LONG? S" pax.tgz" UNTARS-LONG? S" gnu.tgz" UNTARS-LONG? -> TRUE TRUE TRUE TRUE }T
T{ DEEP$ $FREE LONG$ $FREE S" formats" DELETE-TREE -> 0 }T
T{ S" v7.tar" DELETE-FILE S" ustar.tar" DELETE-FILE S" pax.tar" DELETE-FILE S" gnu.tar" DELETE-FILE S" pax.tgz" DELETE-FILE S" gnu.tgz" DELETE-FILE -> 0 0 0 0 0 0 }T

TESTING EACH-ZIP-FILE UNZIP-FILE

: ZIP-LISTED ( addr u -- addr2 u2 )  S" " NAMES $! ['] ADD-NAME EACH-ZIP-FILE NAMES $@ ;
: UNZIPPED? ( addr1 u1 addr2 u2 addr3 u3 -- flag )  2>R UNZIP-FILE 2R> 2SWAP SAME-FREED ;

T{ S" zipped/pages" MAKE-DIR -> 0 }T
T{ S" <h1>Hello</h1>" S" zipped/index.html" SPIT-FILE  S" Kept as it is" S" zipped/stored.txt" SPIT-FILE -> }T
T{ S" " S" zipped/empty.txt" SPIT-FILE  S" こんにちは" S" zipped/pages/日本.txt" SPIT-FILE -> }T
T{ 3000 WORDS-TEXT S" zipped/words.txt" SPIT-FILE  100000 NOISE 2DUP S" zipped/noise.bin" SAVE-BYTES FREED -> }T
T{ S" cd zipped && zip -qX ../site.zip index.html words.txt && zip -qX0 ../site.zip stored.txt && zip -qX ../site.zip empty.txt pages/ pages/日本.txt noise.bin" SYSTEM $? -> 0 }T
T{ S" site.zip" ZIP-LISTED S" index.html words.txt stored.txt empty.txt pages/日本.txt noise.bin " S= -> TRUE }T
T{ S" index.html" S" site.zip" S" <h1>Hello</h1>" UNZIPPED? S" stored.txt" S" site.zip" S" Kept as it is" UNZIPPED? -> TRUE TRUE }T
T{ S" empty.txt" S" site.zip" S" " UNZIPPED? S" pages/日本.txt" S" site.zip" S" こんにちは" >UTF8 UNZIPPED? -> TRUE TRUE }T
T{ S" words.txt" S" site.zip" UNZIP-FILE S" zipped/words.txt" SAME-AS-FILE? S" noise.bin" S" site.zip" UNZIP-FILE S" zipped/noise.bin" SAME-AS-FILE? -> TRUE TRUE }T
T{ S" pages/" S" site.zip" ' UNZIP-FILE CATCH NIP NIP NIP NIP -> -38 }T
T{ S" nothing.txt" S" site.zip" ' UNZIP-FILE CATCH NIP NIP NIP NIP -> -38 }T
T{ S" index.html" S" nothing.zip" ' UNZIP-FILE CATCH NIP NIP NIP NIP -> -38 }T
T{ S" nothing.zip" ' ADD-NAME ' EACH-ZIP-FILE CATCH NIP NIP NIP -> -38 }T

T{ S" cd zipped && zip -qXfz ../zip64.zip index.html noise.bin" SYSTEM $? -> 0 }T
T{ S" zip64.zip" ZIP-LISTED S" index.html noise.bin " S= S" noise.bin" S" zip64.zip" UNZIP-FILE S" zipped/noise.bin" SAME-AS-FILE? -> TRUE TRUE }T

T{ S" cd zipped && zip -qX -P secret ../secret.zip index.html && zip -qX -Z bzip2 ../bzip2.zip words.txt" SYSTEM $? -> 0 }T
T{ S" index.html" S" secret.zip" ' UNZIP-FILE CATCH NIP NIP NIP NIP -> -21 }T
T{ S" words.txt" S" bzip2.zip" ' UNZIP-FILE CATCH NIP NIP NIP NIP -> -21 }T

T{ S" head -c 16777217 /dev/zero > zipped/zeros.bin && cd zipped && zip -qX ../bomb.zip zeros.bin" SYSTEM $? -> 0 }T
T{ S" zeros.bin" S" bomb.zip" ' UNZIP-FILE CATCH NIP NIP NIP NIP -> -59 }T

CREATE CHUNK 65536 CHARS ALLOT
VARIABLE BIG-SIZE
: COUNT-BYTES ( fileid -- u )  0  BEGIN  CHUNK 65536 3 PICK READ-FILE THROW  ?DUP WHILE  +  REPEAT  NIP ;
: ZEROS-SIZE ( -- ud u )  S" zeros.bin" R/O BIN OPEN-FILE THROW  DUP FILE-SIZE THROW  ROT DUP COUNT-BYTES  SWAP CLOSE-FILE THROW ;
: BIG-IN ( addr u xt -- ud u )  >R  R/O BIN OPEN-FILE THROW  DUP R> EXECUTE  DUP ['] ZEROS-SIZE FILE-SYSTEM-EXECUTE  >R 2>R  FREE THROW  CLOSE-FILE THROW  2R> R> ;
: BIG-ENTRY ( addr u fileid -- )  COUNT-BYTES BIG-SIZE !  2DROP ;
: BIG-ENTRIES ( fileid -- u )  0 BIG-SIZE !  ['] BIG-ENTRY EACH-TAR-ENTRY  BIG-SIZE @ ;

T{ S" bomb.zip" ' ZIP-SYSTEM BIG-IN -> 16777217 0 16777217 }T
T{ S" tar cf big.tar -C zipped zeros.bin && tar czf big.tgz -C zipped zeros.bin" SYSTEM $? -> 0 }T
T{ S" big.tar" ' TAR-SYSTEM BIG-IN -> 16777217 0 16777217 }T
T{ S" big.tgz" ' TAR-SYSTEM BIG-IN -> 16777217 0 16777217 }T
T{ S" big.tgz" R/O BIN ' BIG-ENTRIES OPEN-FILE-EXECUTE -> 16777217 }T
T{ S" big.tar" DELETE-FILE S" big.tgz" DELETE-FILE -> 0 0 }T

T{ S" cd zipped && zip -qX0 ../lying.zip stored.txt && zip -qX0 ../damaged.zip stored.txt" SYSTEM $? -> 0 }T
T{ 2 77 S" lying.zip" DAMAGE  CHAR X 40 S" damaged.zip" DAMAGE -> }T
T{ S" stored.txt" S" lying.zip" ' UNZIP-FILE CATCH NIP NIP NIP NIP -> -289 }T
T{ S" stored.txt" S" damaged.zip" ' UNZIP-FILE CATCH NIP NIP NIP NIP -> -289 }T
T{ S" site.zip" LOAD-BYTES 2DUP 10 - S" short.zip" SAVE-BYTES FREED -> }T
T{ S" short.zip" ' ADD-NAME ' EACH-ZIP-FILE CATCH NIP NIP NIP -> -289 }T
T{ S" Not a zip file at all" S" text.zip" SPIT-FILE -> }T
T{ S" text.zip" ' ADD-NAME ' EACH-ZIP-FILE CATCH NIP NIP NIP S" index.html" S" text.zip" ' UNZIP-FILE CATCH NIP NIP NIP NIP -> -289 -289 }T

T{ NAMES $FREE S" zipped" DELETE-TREE -> 0 }T
T{ S" site.zip" DELETE-FILE S" zip64.zip" DELETE-FILE S" secret.zip" DELETE-FILE S" bzip2.zip" DELETE-FILE S" bomb.zip" DELETE-FILE -> 0 0 0 0 0 }T
T{ S" lying.zip" DELETE-FILE S" damaged.zip" DELETE-FILE S" short.zip" DELETE-FILE S" text.zip" DELETE-FILE -> 0 0 0 0 }T

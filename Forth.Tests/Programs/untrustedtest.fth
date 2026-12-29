TESTING untrusted input: the readers and the corpus in untrusted/

REQUIRE iotest
REQUIRE net

MARKER UNTRUSTED-FORGET
ALSO JSON ALSO XML

VARIABLE ACTIVE
VARIABLE WHY
VARIABLE PROBLEMS
VARIABLE NAMED
VARIABLE COUNTED
MEMORY-SYSTEM VALUE SCRATCH

: >READER ( input -- xt )  @ ;
: TEXT-INPUT? ( input -- flag )  CELL+ @ ;
: >SEEDS ( input -- a-addr )  2 CELLS + ;
: CUT-OFF ( input -- n )  3 CELLS + @ ;
: ALLOWED? ( n input -- flag )
    OVER 0= IF  2DROP TRUE EXIT  THEN
    3 CELLS +  BEGIN  DUP @  WHILE  2DUP @ = IF  2DROP TRUE EXIT  THEN  CELL+  REPEAT  2DROP FALSE ;

: PARSE-JSON ( addr u -- )  S>JSON FREE THROW ;
: READ-XML ( addr u -- )  S>XML FREE THROW ;
: DROP-ROW ( i*x n -- )  0 ?DO  2DROP  LOOP ;
: READ-ROWS ( addr u -- )  S>FILE DUP CLOSE-LATER DROP  ['] DROP-ROW EACH-ROW ;
: READ-GZIP ( addr u -- )  GUNZIP 2DROP ;
: READ-ZLIB ( addr u -- )  INFLATE 2DROP ;
: SPIT-BYTES ( addr u -- )  S" input" W/O BIN CREATE-FILE THROW >R  R@ WRITE-FILE THROW  R> CLOSE-FILE THROW ;
: UNZIP-ONE ( addr u -- )  S" input" UNZIP-FILE DROP FREE THROW ;
: ZIP-HERE ( addr u -- )  SPIT-BYTES  S" input" ['] UNZIP-ONE EACH-ZIP-FILE ;
: READ-ZIP ( addr u -- )  SCRATCH ['] ZIP-HERE FILE-SYSTEM-EXECUTE ;
: UNTAR-ONE ( addr u -- )  S" input" UNTAR-FILE DROP FREE THROW ;
: TAR-HERE ( addr u -- )  SPIT-BYTES  S" input" ['] UNTAR-ONE EACH-TAR-FILE ;
: READ-TAR ( addr u -- )  SCRATCH ['] TAR-HERE FILE-SYSTEM-EXECUTE ;
: STREAMED ( addr u -- fileid )  S>FILE DUP CLOSE-LATER DROP  61 OPEN-TRICKLE THROW  DUP CLOSE-LATER DROP ;
: DROP-ENTRY ( addr u fileid -- )  SLURP-FID DROP FREE THROW  2DROP ;
: STREAM-TAR ( addr u -- )  STREAMED ['] DROP-ENTRY EACH-TAR-ENTRY ;
: READ-PEM ( addr u -- )  PEM> 2DROP ;
: READ-BASE64 ( addr u -- )  BASE64> 2DROP ;
: READ-BASE32 ( addr u -- )  BASE32> 2DROP ;
: READ-HEX ( addr u -- )  HEX> 2DROP ;
: READ-URL ( addr u -- )  URL> 2DROP ;
: READ-UTF8 ( addr u -- )  UTF8> 2DROP ;
: READ-UTF16 ( addr u -- )  UTF16> 2DROP ;
: READ-VARINTS ( addr u -- )  BEGIN  DUP  WHILE  2DUP VARINT@ NIP /STRING  REPEAT  2DROP ;

CREATE JSON-INPUT  ' PARSE-JSON , TRUE , 0 , -270 , 0 ,
CREATE XML-INPUT  ' READ-XML , TRUE , 0 , -280 , 0 ,
CREATE CSV-INPUT  ' READ-ROWS , TRUE , 0 , -39 , -11 , -59 , 0 ,
CREATE GZIP-INPUT  ' READ-GZIP , FALSE , 0 , -39 , -288 , -59 , 0 ,
CREATE DEFLATE-INPUT  ' READ-ZLIB , FALSE , 0 , -39 , -288 , -21 , -59 , 0 ,
CREATE ZIP-INPUT  ' READ-ZIP , FALSE , 0 , -289 , -21 , -59 , 0 ,
CREATE TAR-INPUT  ' READ-TAR , FALSE , 0 , -289 , -59 , 0 ,
CREATE TAR-STREAM-INPUT  ' STREAM-TAR , FALSE , 0 , -289 , -59 , 0 ,
CREATE PEM-INPUT  ' READ-PEM , TRUE , 0 , -39 , -273 , 0 ,
CREATE BASE64-INPUT  ' READ-BASE64 , TRUE , 0 , -273 , 0 ,
CREATE BASE32-INPUT  ' READ-BASE32 , TRUE , 0 , -273 , 0 ,
CREATE HEX-INPUT  ' READ-HEX , TRUE , 0 , -273 , 0 ,
CREATE URL-INPUT  ' READ-URL , TRUE , 0 , -39 , -273 , 0 ,
CREATE UTF8-INPUT  ' READ-UTF8 , FALSE , 0 , -39 , -273 , 0 ,
CREATE UTF16-INPUT  ' READ-UTF16 , FALSE , 0 , -39 , -273 , 0 ,
CREATE VARINT-INPUT  ' READ-VARINTS , FALSE , 0 , -39 , -273 , 0 ,

: TRICKLED ( addr u -- fileid )  S>FILE DUP CLOSE-LATER DROP  1 OPEN-TRICKLE THROW  DUP CLOSE-LATER DROP ;
: DROP-ITEM ( addr u json -- )  DROP 2DROP ;
: STREAM-JSON ( addr u -- )  TRICKLED ['] DROP EACH-JSON-VALUE ;
: STREAM-ITEMS ( addr u -- )  TRICKLED >R  S" " R> ['] DROP-ITEM EACH-JSON-ITEM ;
CREATE JSON-STREAM-INPUT  ' STREAM-JSON , TRUE , 0 , -39 , -270 , -59 , 0 ,
CREATE JSON-ITEM-INPUT  ' STREAM-ITEMS , TRUE , 0 , -39 , -270 , -12 , -59 , 0 ,
: DROP-EVENT ( addr u xml n -- )  2DROP 2DROP ;
: STREAM-XML ( addr u -- )  TRICKLED ['] DROP-EVENT EACH-XML-EVENT ;
: STREAM-ELEMENTS ( addr u -- )  TRICKLED >R  S" *" R> ['] DROP EACH-XML-ELEMENT ;
CREATE XML-STREAM-INPUT  ' STREAM-XML , TRUE , 0 , -39 , -280 , -59 , 0 ,
CREATE XML-ELEMENT-INPUT  ' STREAM-ELEMENTS , TRUE , 0 , -39 , -280 , -59 , 0 ,
CREATE SPARE 4096 CHARS ALLOT
: DRAIN ( fileid -- )  BEGIN  SPARE 4096 2 PICK READ-FILE THROW  0=  UNTIL  DROP ;
: STREAM-GZIP ( addr u -- )  STREAMED OPEN-GUNZIP THROW  DUP CLOSE-LATER DROP  DRAIN ;
CREATE GZIP-STREAM-INPUT  ' STREAM-GZIP , FALSE , 0 , -39 , -70 , 0 ,
: READ-ONE-JSON ( addr u -- )  STREAMED >R  R@ READ-JSON 0= -39 AND THROW  FREE THROW  R> READ-JSON IF  FREE THROW  -270 THROW  THEN  DROP ;
CREATE JSON-READ-INPUT  ' READ-ONE-JSON , TRUE , 0 , -39 , -270 , -59 , 0 ,

: TRY-INPUT ( addr u -- )  ACTIVE @ >READER SCOPE-EXECUTE ;
: CAUGHT ( addr u -- n )  ['] TRY-INPUT CATCH  DUP IF  NIP NIP  DUP ERROR$ WHY $!  THEN ;
: UNTRUSTED ( addr u -- addr2 u2 )  S" untrusted/%s" FORMAT PROGRAM-PATH ;
: LOADED ( addr u -- addr2 u2 )  UNTRUSTED  ACTIVE @ TEXT-INPUT? IF  R/O  ELSE  R/O BIN  THEN  OPEN-FILE THROW  DUP SLURP-FID  ROT CLOSE-FILE THROW ;
: CORPUS ( addr u input -- n )  ACTIVE !  LOADED  OVER >R  CAUGHT  R> FREE THROW ;
: SAID? ( addr u -- flag )  WHY $@ 2SWAP SEARCH NIP NIP ;
: PROBLEM ( -- )  1 PROBLEMS +!  ." INCORRECT RESULT: " ;
: VALID-ONE ( addr u -- )  2DUP ACTIVE @ CORPUS ?DUP IF  PROBLEM >R TYPE ."  gave " R> . WHY $@ TYPE CR  ELSE  2DROP  THEN ;
: VALID ( input addr u -- n )  ROT DUP ACTIVE !  >SEEDS $!  0 PROBLEMS !  ACTIVE @ >SEEDS $@ BL ['] VALID-ONE SPLIT  PROBLEMS @ ;

TESTING the valid files in the corpus, which every reader reads

T{ JSON-INPUT S" json/valid/stations.json json/valid/scalars.json json/valid/nested.json json/valid/unicode.json json/valid/number.json" VALID -> 0 }T
T{ XML-INPUT S" xml/valid/catalog.xml xml/valid/minimal.xml xml/valid/text.xml xml/valid/unicode.xml xml/valid/other-entity.xml" VALID -> 0 }T
T{ XML-STREAM-INPUT XML-INPUT >SEEDS $@ VALID -> 0 }T
T{ XML-ELEMENT-INPUT XML-INPUT >SEEDS $@ VALID -> 0 }T
T{ CSV-INPUT S" csv/valid/harvest.csv csv/valid/harvest-crlf.csv csv/valid/empty.csv csv/valid/no-final-line-break.csv" VALID -> 0 }T
T{ GZIP-INPUT S" gzip/valid/note.txt.gz gzip/valid/poem.gz gzip/valid/stored.gz gzip/valid/empty.gz gzip/valid/two-members.gz gzip/valid/every-field.gz gzip/valid/written.gz gzip/valid/written-flushed.gz" VALID -> 0 }T
T{ DEFLATE-INPUT S" deflate/valid/hello.zz deflate/valid/poem.zz deflate/valid/stored.zz deflate/valid/empty.zz deflate/valid/fast.zz deflate/valid/written.zz" VALID -> 0 }T
T{ ZIP-INPUT S" zip/valid/site.zip zip/valid/empty.zip zip/valid/commented.zip zip/valid/odd-names.zip zip/valid/written.zip" VALID -> 0 }T
T{ TAR-INPUT S" tar/valid/garden.tar tar/valid/garden.tar.gz tar/valid/long-name.tar tar/valid/pax.tar tar/valid/empty.tar tar/valid/written.tar tar/valid/written.tar.gz" VALID -> 0 }T
T{ TAR-STREAM-INPUT S" tar/valid/garden.tar tar/valid/garden.tar.gz tar/valid/long-name.tar tar/valid/pax.tar tar/valid/empty.tar tar/valid/written.tar tar/valid/written.tar.gz" VALID -> 0 }T
T{ PEM-INPUT S" pem/valid/certificate.pem pem/valid/chain.pem pem/valid/crlf.pem pem/valid/empty-block.pem" VALID -> 0 }T
T{ BASE64-INPUT S" base64/valid/hello.b64 base64/valid/wrapped.b64 base64/valid/url.b64 base64/valid/empty.b64 base64/valid/written.b64" VALID -> 0 }T
T{ BASE32-INPUT S" base32/valid/hello.b32 base32/valid/long.b32 base32/valid/unpadded.b32" VALID -> 0 }T
T{ HEX-INPUT S" hex/valid/hello.hex hex/valid/spaced.hex hex/valid/upper.hex hex/valid/written.hex" VALID -> 0 }T
T{ URL-INPUT S" url/valid/query.url url/valid/plain.url url/valid/emoji.url" VALID -> 0 }T
T{ UTF8-INPUT S" utf8/valid/mixed.txt utf8/valid/ascii.txt utf8/valid/edges.txt" VALID -> 0 }T
T{ UTF16-INPUT S" utf16/valid/mixed.txt utf16/valid/ascii.txt utf16/valid/bom.txt" VALID -> 0 }T
T{ VARINT-INPUT S" varint/valid/numbers.bin varint/valid/one.bin" VALID -> 0 }T
T{ JSON-STREAM-INPUT S" json/valid/stations.json json/valid/scalars.json json/valid/nested.json json/valid/unicode.json json/valid/number.json" VALID -> 0 }T
T{ JSON-ITEM-INPUT S" json/valid/stations.json json/valid/scalars.json json/valid/nested.json json/valid/unicode.json" VALID -> 0 }T
T{ JSON-READ-INPUT JSON-INPUT >SEEDS $@ VALID -> 0 }T
T{ GZIP-STREAM-INPUT GZIP-INPUT >SEEDS $@ VALID -> 0 }T

TESTING what the valid files hold, where a reader is lenient or keeps names as they're written

: NAME+ ( addr u -- )  NAMED $+!  S" |" NAMED $+! ;
: ZIP-NAMES ( addr u -- addr2 u2 )  S" " NAMED $!  UNTRUSTED ['] NAME+ EACH-ZIP-FILE  NAMED $@ ;
: TAR-NAMES ( addr u -- addr2 u2 )  S" " NAMED $!  UNTRUSTED ['] NAME+ EACH-TAR-FILE  NAMED $@ ;
: TOP-NAMES ( -- )  S" *" ['] NAME+ GLOB ;
: ZIP-TOP ( addr u -- addr2 u2 )
    S" " NAMED $!  UNTRUSTED R/O BIN OPEN-FILE THROW  DUP ZIP-SYSTEM  DUP ['] TOP-NAMES FILE-SYSTEM-EXECUTE
    FREE THROW  CLOSE-FILE THROW  NAMED $@ ;
: TAR-TOP ( addr u -- addr2 u2 )
    S" " NAMED $!  UNTRUSTED R/O BIN OPEN-FILE THROW  DUP TAR-SYSTEM  DUP ['] TOP-NAMES FILE-SYSTEM-EXECUTE
    FREE THROW  CLOSE-FILE THROW  NAMED $@ ;
: NAME-LENGTH ( addr u -- )  NIP COUNTED ! ;
: ROOT-TEXT ( addr u -- addr2 u2 )  UNTRUSTED SLURP-FILE  OVER >R  S>XML  R> FREE THROW  S" " 2 PICK XML$@ SAVE-MEM  ROT FREE THROW ;
: BYTES-IN ( addr u xt -- addr2 u2 )  >R  UNTRUSTED SLURP-FILE  OVER R> SWAP >R  EXECUTE SAVE-MEM  R> FREE THROW ;

T{ S" zip/valid/odd-names.zip" ZIP-NAMES S" ok.txt|../outside.txt|/rooted.txt|C:\win.txt|a\..\..\b.txt|" STR= -> TRUE }T
T{ S" zip/valid/odd-names.zip" ZIP-TOP S" C:\win.txt|a\..\..\b.txt|ok.txt|" STR= -> TRUE }T
T{ S" zip/valid/site.zip" ZIP-NAMES S" index.html|css/style.css|" STR= -> TRUE }T
T{ S" tar/valid/garden.tar" TAR-NAMES S" notes/plan.txt|notes/seeds.txt|" STR= -> TRUE }T
T{ S" tar/valid/garden.tar.gz" TAR-TOP S" notes|" STR= -> TRUE }T
T{ S" tar/valid/pax.tar" TAR-NAMES S" café-☕-" SEARCH NIP NIP -> TRUE }T
T{ S" tar/valid/long-name.tar" TAR-NAMES NIP -> 159 }T

VARIABLE TAR-PATH
VARIABLE STREAMED-NAMES
VARIABLE DIFFERENT
: SAME-ENTRY ( addr u fileid -- )
    SLURP-FID  2OVER NAME+  2SWAP TAR-PATH $@ UNTAR-FILE
    2OVER 2OVER COMPARE IF  1 DIFFERENT +!  THEN
    DROP FREE THROW  DROP FREE THROW ;
: ENTRIES-AGREE? ( addr u -- flag )
    2DUP UNTRUSTED TAR-PATH $!  0 DIFFERENT !  S" " NAMED $!
    TAR-PATH $@ R/O BIN OPEN-FILE THROW  DUP ['] SAME-ENTRY EACH-TAR-ENTRY  CLOSE-FILE THROW
    NAMED $@ STREAMED-NAMES $!  TAR-NAMES STREAMED-NAMES $@ STR=  DIFFERENT @ 0= AND ;

T{ S" tar/valid/garden.tar" ENTRIES-AGREE? -> TRUE }T
T{ S" tar/valid/garden.tar.gz" ENTRIES-AGREE? -> TRUE }T
T{ S" tar/valid/long-name.tar" ENTRIES-AGREE? -> TRUE }T
T{ S" tar/valid/pax.tar" ENTRIES-AGREE? -> TRUE }T
T{ S" tar/valid/empty.tar" ENTRIES-AGREE? -> TRUE }T
T{ S" tar/limits/long-name-limit.tar.gz" ENTRIES-AGREE? -> TRUE }T
T{ STREAMED-NAMES $@ NIP -> 1048576 }T
TAR-PATH $FREE  STREAMED-NAMES $FREE
T{ S" xml/valid/other-entity.xml" ROOT-TEXT OVER >R S" &nbsp;&copy;" COMPARE R> FREE THROW -> 0 }T
T{ S" base64/valid/url.b64" ' BASE64> BYTES-IN SWAP FREE THROW -> 50 }T
T{ S" base32/valid/unpadded.b32" ' BASE32> BYTES-IN OVER >R S" Hello" COMPARE R> FREE THROW -> 0 }T

VARIABLE STREAMED-TEXT
VARIABLE WHOLE-TEXT
VARIABLE WHOLE-JSON
: VALUE+ ( json -- )  S" " ROT JSON>S STREAMED-TEXT $+! ;
: ITEM+ ( addr u json -- )  >R STREAMED-TEXT $+!  S" =" STREAMED-TEXT $+!  S" " R> JSON>S STREAMED-TEXT $+!  S" |" STREAMED-TEXT $+! ;
: WHOLE-ITEM+ ( addr u -- )  2DUP WHOLE-TEXT $+!  S" =" WHOLE-TEXT $+!  WHOLE-JSON @ JSON>S WHOLE-TEXT $+!  S" |" WHOLE-TEXT $+! ;
: STREAM-VALUES ( addr u -- )  TRICKLED ['] VALUE+ EACH-JSON-VALUE ;
: STREAM-PATHS ( addr u -- )  TRICKLED >R  S" " R> ['] ITEM+ EACH-JSON-ITEM ;
: WHOLE-LOADED ( addr u -- addr2 u2 )  JSON-INPUT ACTIVE !  LOADED  2DUP S>JSON WHOLE-JSON ! ;
: SAME-VALUES ( addr u -- )
    2DUP WHOLE-LOADED  S" " WHOLE-JSON @ JSON>S WHOLE-TEXT $!
    S" " STREAMED-TEXT $!  OVER >R  ['] STREAM-VALUES SCOPE-EXECUTE  R> FREE THROW  WHOLE-JSON @ FREE THROW
    STREAMED-TEXT $@ WHOLE-TEXT $@ COMPARE IF  PROBLEM TYPE ."  streamed other values" CR  ELSE  2DROP  THEN ;
: SAME-ITEMS ( addr u -- )
    2DUP WHOLE-LOADED  S" " WHOLE-TEXT $!  S" " WHOLE-JSON @ ['] WHOLE-ITEM+ EACH-JSON
    S" " STREAMED-TEXT $!  OVER >R  ['] STREAM-PATHS SCOPE-EXECUTE  R> FREE THROW  WHOLE-JSON @ FREE THROW
    STREAMED-TEXT $@ WHOLE-TEXT $@ COMPARE IF  PROBLEM TYPE ."  streamed other items" CR  ELSE  2DROP  THEN ;
: STREAMED-ALIKE ( addr u xt -- n )  0 PROBLEMS !  BL SWAP SPLIT  PROBLEMS @ ;

T{ S" json/valid/stations.json json/valid/scalars.json json/valid/nested.json json/valid/unicode.json json/valid/number.json" ' SAME-VALUES STREAMED-ALIKE -> 0 }T
T{ S" json/valid/stations.json json/valid/scalars.json json/valid/nested.json json/valid/unicode.json" ' SAME-ITEMS STREAMED-ALIKE -> 0 }T
T{ STREAMED-TEXT $FREE WHOLE-TEXT $FREE -> }T

TESTING the XML events and elements of each valid file against S>XML

: TEXT-EVENT ( addr u xml n -- )  NIP XML-TEXT = IF  NAMED $+!  ELSE  2DROP  THEN ;
: EVENT-TEXT ( addr u -- addr2 u2 )  S" " NAMED $!  UNTRUSTED R/O OPEN-FILE THROW  DUP ['] TEXT-EVENT EACH-XML-EVENT  CLOSE-FILE THROW  NAMED $@ ;
: SAME-TEXT ( addr u -- )
    2DUP ROOT-TEXT  2OVER EVENT-TEXT  2OVER COMPARE IF  PROBLEM  2SWAP TYPE ."  gives other text through EACH-XML-EVENT" CR  ELSE  2SWAP 2DROP  THEN  DROP FREE THROW ;
: ELEMENT-TEXT ( xml -- )  S" " ROT XML$@ NAMED $+!  S" |" NAMED $+! ;
: STREAMED-ELEMENTS ( addr u -- addr2 u2 )  S" " NAMED $!  UNTRUSTED R/O OPEN-FILE THROW  >R  S" *" R@ ['] ELEMENT-TEXT EACH-XML-ELEMENT  R> CLOSE-FILE THROW  NAMED $@ ;
: CHILD-TEXTS ( xml -- addr u )
    S" " NAMED $!
    S" *" 2 PICK XML? IF  S" *" 2 PICK XML-COUNT 0 ?DO  I S" *[%d]" FORMAT 2 PICK XML$@ NAMED $+!  S" |" NAMED $+!  LOOP  THEN
    DROP NAMED $@ ;
: WHOLE-ELEMENTS ( addr u -- addr2 u2 )  UNTRUSTED SLURP-FILE  OVER >R  S>XML  R> FREE THROW  DUP CHILD-TEXTS SAVE-MEM  ROT FREE THROW ;
: SAME-ELEMENTS ( addr u -- )
    2DUP WHOLE-ELEMENTS  2OVER STREAMED-ELEMENTS  2OVER COMPARE IF  PROBLEM  2SWAP TYPE ."  gives other elements through EACH-XML-ELEMENT" CR  ELSE  2SWAP 2DROP  THEN  DROP FREE THROW ;

T{ XML-INPUT >SEEDS $@ ' SAME-TEXT STREAMED-ALIKE -> 0 }T
T{ XML-INPUT >SEEDS $@ ' SAME-ELEMENTS STREAMED-ALIKE -> 0 }T
T{ S" xml/valid/catalog.xml" STREAMED-ELEMENTS S\" \n    The Lighthouse Keeper's Garden\n    1987\n    Shelved under <gardening> & <memoir>\n  |\n    Café au bord de l’eau\n    2003\n    \n  |" STR= -> TRUE }T

TESTING the valid files that the writers made, which they still make byte for byte

VARIABLE WRITTEN$
VARIABLE FLUSHING
0 VALUE WRITING
: LOG-LINE ( addr u -- )  WRITING WRITE-FILE THROW  S\" \n" WRITING WRITE-FILE THROW  FLUSHING @ IF  WRITING FLUSH-FILE THROW  THEN ;
: WRITE-LOG ( fileid -- )
    TO WRITING
    S" station,time,celsius|ws-07,2026-12-24T06:00,21.5|ws-07,2026-12-24T07:00,21.7|ws-08,2026-12-24T06:00,19.0|ws-08,2026-12-24T07:00,19.2"
    [CHAR] | ['] LOG-LINE SPLIT ;
: AS-IS ( i*x fileid xt -- j*x )  EXECUTE ;
: WRITTEN-BY ( xt flag -- addr u )  FLUSHING !  S" " WRITTEN$ $!  WRITTEN$ $>FILE  DUP >R  ['] WRITE-LOG ROT EXECUTE  R> CLOSE-FILE THROW  WRITTEN$ $@ ;
: MATCHES-CORPUS? ( addr1 u1 addr2 u2 input -- flag )  ACTIVE !  2SWAP SAVE-MEM  2SWAP LOADED  2OVER 2OVER STR=  >R  DROP FREE THROW  DROP FREE THROW  R> ;

T{ ' OPEN-GZIP-EXECUTE FALSE WRITTEN-BY  S" gzip/valid/written.gz" GZIP-INPUT MATCHES-CORPUS? -> TRUE }T
T{ ' OPEN-GZIP-EXECUTE TRUE WRITTEN-BY  S" gzip/valid/written-flushed.gz" GZIP-INPUT MATCHES-CORPUS? -> TRUE }T
T{ ' AS-IS FALSE WRITTEN-BY GZIP  S" gzip/valid/written.gz" GZIP-INPUT MATCHES-CORPUS? -> TRUE }T
T{ ' AS-IS FALSE WRITTEN-BY DEFLATE  S" deflate/valid/written.zz" DEFLATE-INPUT MATCHES-CORPUS? -> TRUE }T
T{ ' OPEN-BASE64-EXECUTE TRUE WRITTEN-BY  S" base64/valid/written.b64" BASE64-INPUT MATCHES-CORPUS? -> TRUE }T
T{ ' OPEN-HEX-EXECUTE TRUE WRITTEN-BY  S" hex/valid/written.hex" HEX-INPUT MATCHES-CORPUS? -> TRUE }T
T{ ' AS-IS FALSE WRITTEN-BY  GZIP-INPUT ACTIVE !  S" gzip/valid/written-flushed.gz" LOADED OVER >R GUNZIP STR=  R> FREE THROW  WRITTEN$ $FREE -> TRUE }T

TESTING the zip and tar files that CREATE-ZIP-SYSTEM and CREATE-TAR-SYSTEM made, which they still make byte for byte

VARIABLE MADE-ARCHIVE$
: STATION-ARCHIVE ( -- )
    S" readings" MAKE-DIR THROW
    S\" station,time,celsius\nws-07,2026-12-24T06:00,21.5\nws-07,2026-12-24T07:00,21.7\n" S" readings/ws-07.csv" SPIT-FILE
    S" readings/ws-08.csv" W/O BIN CREATE-FILE THROW >R  77 S>D R@ RESIZE-FILE THROW
    S\" station,time,celsius\nws-08,2026-12-24T06:00,19.0\nws-08,2026-12-24T07:00,19.2\n" R@ WRITE-FILE THROW  R> CLOSE-FILE THROW
    S" " S" readings/empty.csv" SPIT-FILE
    S\" #!/bin/sh\nsed 's/,/ /g' readings/*.csv\n" S" tools/convert.sh" SPIT-FILE  493 S" tools/convert.sh" SET-FILE-MODE THROW
    S\" Wind from the north\n" S" notes/café.txt" SPIT-FILE
    S\" ws-07,2026-12-25T00:00,20.9\n" S" history/2026/december/coastal-stations/ws-07/hourly/readings-for-the-twenty-fifth-of-december.csv" SPIT-FILE ;
: ZIP-INTO ( fileid -- )  CREATE-ZIP-SYSTEM  DUP ['] STATION-ARCHIVE FILE-SYSTEM-EXECUTE  FREE THROW ;
: TAR-INTO ( fileid -- )  CREATE-TAR-SYSTEM  DUP ['] STATION-ARCHIVE FILE-SYSTEM-EXECUTE  FREE THROW ;
: TGZ-INTO ( fileid -- )  ['] TAR-INTO OPEN-GZIP-EXECUTE ;
: ARCHIVE-MADE-BY ( xt -- addr u )  S" " MADE-ARCHIVE$ $!  MADE-ARCHIVE$ $>FILE  DUP >R  SWAP  1798235398 SWAP FAKE-CLOCK-EXECUTE  R> CLOSE-FILE THROW  MADE-ARCHIVE$ $@ ;
: WRITTEN-NAMES ( -- addr u )  S" readings/ws-07.csv|readings/ws-08.csv|readings/empty.csv|tools/convert.sh|notes/café.txt|history/2026/december/coastal-stations/ws-07/hourly/readings-for-the-twenty-fifth-of-december.csv|" ;

T{ ' ZIP-INTO ARCHIVE-MADE-BY  S" zip/valid/written.zip" ZIP-INPUT MATCHES-CORPUS? -> TRUE }T
T{ ' TAR-INTO ARCHIVE-MADE-BY  S" tar/valid/written.tar" TAR-INPUT MATCHES-CORPUS? -> TRUE }T
T{ ' TGZ-INTO ARCHIVE-MADE-BY  S" tar/valid/written.tar.gz" TAR-INPUT MATCHES-CORPUS?  MADE-ARCHIVE$ $FREE -> TRUE }T
T{ S" zip/valid/written.zip" ZIP-NAMES WRITTEN-NAMES STR=  S" tar/valid/written.tar" TAR-NAMES WRITTEN-NAMES STR= -> TRUE TRUE }T
T{ S" zip/valid/written.zip" ZIP-TOP S" history|notes|readings|tools|" STR=  S" tar/valid/written.tar.gz" TAR-TOP S" history|notes|readings|tools|" STR= -> TRUE TRUE }T
T{ S" tar/valid/written.tar" ENTRIES-AGREE?  S" tar/valid/written.tar.gz" ENTRIES-AGREE?  TAR-PATH $FREE  STREAMED-NAMES $FREE -> TRUE TRUE }T

TESTING the malformed files in the corpus, each with its code and where it goes wrong

T{ S" json/malformed/bad-escape.json" JSON-INPUT CORPUS S" line 1, column 4:" SAID? -> -270 TRUE }T
T{ S" json/malformed/bare-exponent.json" JSON-INPUT CORPUS S" line 1, column 4:" SAID? -> -270 TRUE }T
T{ S" json/malformed/comment.json" JSON-INPUT CORPUS S" line 1, column 9:" SAID? -> -270 TRUE }T
T{ S" json/malformed/control-character.json" JSON-INPUT CORPUS S" line 1, column 4:" SAID? -> -270 TRUE }T
T{ S" json/malformed/empty.json" JSON-INPUT CORPUS S" line 1, column 1:" SAID? -> -270 TRUE }T
T{ S" json/malformed/leading-zero.json" JSON-INPUT CORPUS S" line 1, column 3:" SAID? -> -270 TRUE }T
T{ S" json/malformed/lone-minus.json" JSON-INPUT CORPUS S" line 1, column 3:" SAID? -> -270 TRUE }T
T{ S" json/malformed/missing-colon.json" JSON-INPUT CORPUS S" line 1, column 6:" SAID? -> -270 TRUE }T
T{ S" json/malformed/not-a-number.json" JSON-INPUT CORPUS S" line 1, column 2:" SAID? -> -270 TRUE }T
T{ S" json/malformed/single-quotes.json" JSON-INPUT CORPUS S" line 1, column 2:" SAID? -> -270 TRUE }T
T{ S" json/malformed/third-line.json" JSON-INPUT CORPUS S" line 3, column 8:" SAID? -> -270 TRUE }T
T{ S" json/malformed/trailing-comma.json" JSON-INPUT CORPUS S" line 1, column 9:" SAID? -> -270 TRUE }T
T{ S" json/malformed/trailing-text.json" JSON-INPUT CORPUS S" line 1, column 10:" SAID? -> -270 TRUE }T
T{ S" json/malformed/two-values.json" JSON-INPUT CORPUS S" line 1, column 3:" SAID? -> -270 TRUE }T
T{ S" json/malformed/unclosed-array.json" JSON-INPUT CORPUS S" line 1, column 6:" SAID? -> -270 TRUE }T
T{ S" json/malformed/unclosed-string.json" JSON-INPUT CORPUS S" line 1, column 13:" SAID? -> -270 TRUE }T
T{ S" json/malformed/unquoted-key.json" JSON-INPUT CORPUS S" line 1, column 2:" SAID? -> -270 TRUE }T

VARIABLE WHOLE-WHY
VARIABLE COMPARED
: AGREE-ONE ( addr u -- )
    2DUP JSON-INPUT CORPUS  WHY $@ WHOLE-WHY $!  >R  2DUP COMPARED @ CORPUS  R>
    2DUP <>  WHY $@ WHOLE-WHY $@ COMPARE  OR IF  PROBLEM 2SWAP TYPE ."  gave " . ." in place of " . WHY $@ TYPE CR  ELSE  2DROP 2DROP  THEN ;
: AGREES ( input addr u -- n )  ROT COMPARED !  0 PROBLEMS !  BL ['] AGREE-ONE SPLIT  PROBLEMS @ ;

T{ JSON-STREAM-INPUT S" json/malformed/bad-escape.json json/malformed/bare-exponent.json json/malformed/comment.json json/malformed/control-character.json json/malformed/leading-zero.json json/malformed/lone-minus.json json/malformed/missing-colon.json json/malformed/not-a-number.json json/malformed/single-quotes.json json/malformed/third-line.json json/malformed/trailing-comma.json json/malformed/unquoted-key.json" AGREES -> 0 }T
T{ JSON-ITEM-INPUT S" json/malformed/bad-escape.json json/malformed/bare-exponent.json json/malformed/comment.json json/malformed/control-character.json json/malformed/leading-zero.json json/malformed/lone-minus.json json/malformed/missing-colon.json json/malformed/not-a-number.json json/malformed/single-quotes.json json/malformed/third-line.json json/malformed/trailing-comma.json json/malformed/unquoted-key.json" AGREES -> 0 }T
T{ S" json/malformed/empty.json" JSON-STREAM-INPUT CORPUS S" json/malformed/empty.json" JSON-ITEM-INPUT CORPUS -> 0 0 }T
T{ S" json/malformed/two-values.json" JSON-STREAM-INPUT CORPUS -> 0 }T
T{ S" json/malformed/two-values.json" JSON-ITEM-INPUT CORPUS S" Requires the document to be an array or an object, not 1." SAID? -> -12 TRUE }T
T{ S" json/malformed/unclosed-array.json" JSON-STREAM-INPUT CORPUS S" starts at line 1, column 1, but the file ends at line 1, column 6." SAID? -> -39 TRUE }T
T{ S" json/malformed/unclosed-array.json" JSON-ITEM-INPUT CORPUS S" but the file ends at line 1, column 6." SAID? -> -39 TRUE }T
T{ S" json/malformed/unclosed-string.json" JSON-STREAM-INPUT CORPUS S" but the file ends at line 1, column 13." SAID? -> -39 TRUE }T
T{ S" json/malformed/unclosed-string.json" JSON-ITEM-INPUT CORPUS S" but the file ends at line 1, column 13." SAID? -> -39 TRUE }T
T{ S" json/malformed/trailing-text.json" JSON-STREAM-INPUT CORPUS S" line 1, column 10:" SAID? -> -270 TRUE }T
T{ S" json/malformed/trailing-text.json" JSON-ITEM-INPUT CORPUS S" line 1, column 10:" SAID? -> -270 TRUE }T
T{ WHOLE-WHY $FREE -> }T

T{ S" xml/malformed/cdata-end-in-text.xml" XML-INPUT CORPUS S" line 1, column 6:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/duplicate-attribute.xml" XML-INPUT CORPUS S" line 1, column 11:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/empty.xml" XML-INPUT CORPUS S" line 1, column 1:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/less-than-in-attribute.xml" XML-INPUT CORPUS S" line 1, column 7:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/mismatched.xml" XML-INPUT CORPUS S" line 1, column 7:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/null-reference.xml" XML-INPUT CORPUS S" line 1, column 4:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/text-before-root.xml" XML-INPUT CORPUS S" line 1, column 1:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/third-line.xml" XML-INPUT CORPUS S" line 3, column 3:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/two-roots.xml" XML-INPUT CORPUS S" line 1, column 5:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/unclosed-cdata.xml" XML-INPUT CORPUS S" line 1, column 18:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/unclosed-comment.xml" XML-INPUT CORPUS S" line 1, column 18:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/unclosed.xml" XML-INPUT CORPUS S" line 1, column 11:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/unquoted-attribute.xml" XML-INPUT CORPUS S" line 1, column 6:" SAID? -> -280 TRUE }T

T{ S" xml/malformed/cdata-end-in-text.xml" XML-STREAM-INPUT CORPUS S" line 1, column 6:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/duplicate-attribute.xml" XML-STREAM-INPUT CORPUS S" line 1, column 11:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/empty.xml" XML-STREAM-INPUT CORPUS S" ends at line 1, column 1." SAID? -> -39 TRUE }T
T{ S" xml/malformed/less-than-in-attribute.xml" XML-STREAM-INPUT CORPUS S" line 1, column 7:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/mismatched.xml" XML-STREAM-INPUT CORPUS S" line 1, column 7:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/null-reference.xml" XML-STREAM-INPUT CORPUS S" line 1, column 4:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/text-before-root.xml" XML-STREAM-INPUT CORPUS S" line 1, column 1:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/third-line.xml" XML-STREAM-INPUT CORPUS S" line 3, column 3:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/two-roots.xml" XML-STREAM-INPUT CORPUS S" line 1, column 5:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/unclosed-cdata.xml" XML-STREAM-INPUT CORPUS S" ends at line 1, column 18, inside <a>." SAID? -> -39 TRUE }T
T{ S" xml/malformed/unclosed-comment.xml" XML-STREAM-INPUT CORPUS S" ends at line 1, column 18, inside <a>." SAID? -> -39 TRUE }T
T{ S" xml/malformed/unclosed.xml" XML-STREAM-INPUT CORPUS S" ends at line 1, column 11, inside <a>." SAID? -> -39 TRUE }T
T{ S" xml/malformed/unquoted-attribute.xml" XML-STREAM-INPUT CORPUS S" line 1, column 6:" SAID? -> -280 TRUE }T

T{ S" xml/malformed/cdata-end-in-text.xml" XML-ELEMENT-INPUT CORPUS S" line 1, column 6:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/duplicate-attribute.xml" XML-ELEMENT-INPUT CORPUS S" line 1, column 11:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/empty.xml" XML-ELEMENT-INPUT CORPUS S" ends at line 1, column 1." SAID? -> -39 TRUE }T
T{ S" xml/malformed/less-than-in-attribute.xml" XML-ELEMENT-INPUT CORPUS S" line 1, column 7:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/mismatched.xml" XML-ELEMENT-INPUT CORPUS S" line 1, column 7:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/null-reference.xml" XML-ELEMENT-INPUT CORPUS S" line 1, column 4:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/text-before-root.xml" XML-ELEMENT-INPUT CORPUS S" line 1, column 1:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/third-line.xml" XML-ELEMENT-INPUT CORPUS S" line 3, column 3:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/two-roots.xml" XML-ELEMENT-INPUT CORPUS S" line 1, column 5:" SAID? -> -280 TRUE }T
T{ S" xml/malformed/unclosed-cdata.xml" XML-ELEMENT-INPUT CORPUS S" ends at line 1, column 18, inside <a>." SAID? -> -39 TRUE }T
T{ S" xml/malformed/unclosed-comment.xml" XML-ELEMENT-INPUT CORPUS S" ends at line 1, column 18, inside <a>." SAID? -> -39 TRUE }T
T{ S" xml/malformed/unclosed.xml" XML-ELEMENT-INPUT CORPUS S" ends at line 1, column 11, inside <a>." SAID? -> -39 TRUE }T
T{ S" xml/malformed/unquoted-attribute.xml" XML-ELEMENT-INPUT CORPUS S" line 1, column 6:" SAID? -> -280 TRUE }T

T{ S" csv/malformed/unclosed.csv" CSV-INPUT CORPUS S" field 2 of row 1," SAID? -> -39 TRUE }T
T{ S" csv/malformed/unclosed-third-row.csv" CSV-INPUT CORPUS S" field 3 of row 3," SAID? -> -39 TRUE }T

T{ S" gzip/malformed/bad-block-type.gz" GZIP-INPUT CORPUS S" at byte 10." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/bad-crc.gz" GZIP-INPUT CORPUS S" at byte 25." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/bad-header-crc.gz" GZIP-INPUT CORPUS S" whose CRC16 matches what it holds, at byte 45." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/bad-magic.gz" GZIP-INPUT CORPUS S" at byte 0." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/bad-method.gz" GZIP-INPUT CORPUS S" at byte 2." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/bad-size.gz" GZIP-INPUT CORPUS S" at byte 29." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/cut-header.gz" GZIP-INPUT CORPUS S" ends at byte 3." SAID? -> -39 TRUE }T
T{ S" gzip/malformed/cut-trailer.gz" GZIP-INPUT CORPUS S" ends at byte 32." SAID? -> -39 TRUE }T
T{ S" gzip/malformed/distance-too-far.gz" GZIP-INPUT CORPUS S" at byte 12." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/not-gzip.gz" GZIP-INPUT CORPUS S" at byte 0." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/oversubscribed-lengths.gz" GZIP-INPUT CORPUS S" at byte 19." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/reserved-flags.gz" GZIP-INPUT CORPUS S" at byte 3." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/stored-length-mismatch.gz" GZIP-INPUT CORPUS S" at byte 14." SAID? -> -288 TRUE }T
T{ S" gzip/malformed/trailing-garbage.gz" GZIP-INPUT CORPUS S" at byte 33." SAID? -> -288 TRUE }T

VARIABLE WHOLE
VARIABLE PAIRS
CREATE GZIP-PAIRS  0 , 0 ,  -39 , -39 ,  -70 , -288 ,  0 , -59 ,  1 ,
CREATE JSON-PAIRS  0 , 0 ,  -39 , -270 ,  -270 , -270 ,  -59 , -59 ,  1 ,
CREATE XML-PAIRS  0 , 0 ,  -39 , -280 ,  -280 , -280 ,  -59 , -59 ,  1 ,
: ALIKE? ( n1 n2 -- flag )
    PAIRS @ BEGIN  DUP @ 1 <>  WHILE  >R  2DUP R@ 2@ SWAP D= IF  2DROP RDROP TRUE EXIT  THEN  R> 2 CELLS +  REPEAT
    DROP 2DROP FALSE ;
: PAIR-ONE ( addr u -- )
    2DUP COMPARED @ CORPUS >R  2DUP WHOLE @ CORPUS R> SWAP
    2DUP ALIKE? IF  2DROP 2DROP  ELSE  PROBLEM 2SWAP TYPE ."  gave " SWAP . ." through the stream and " . ." whole" CR  THEN ;
: PAIRED ( input1 input2 pairs addr u -- n )  2>R  PAIRS ! WHOLE ! COMPARED !  0 PROBLEMS !  2R> BL ['] PAIR-ONE SPLIT  PROBLEMS @ ;

T{ GZIP-STREAM-INPUT GZIP-INPUT GZIP-PAIRS S" gzip/malformed/bad-block-type.gz gzip/malformed/bad-crc.gz gzip/malformed/bad-header-crc.gz gzip/malformed/bad-magic.gz gzip/malformed/bad-method.gz gzip/malformed/bad-size.gz gzip/malformed/cut-header.gz gzip/malformed/cut-trailer.gz gzip/malformed/distance-too-far.gz gzip/malformed/not-gzip.gz gzip/malformed/oversubscribed-lengths.gz gzip/malformed/reserved-flags.gz gzip/malformed/stored-length-mismatch.gz gzip/malformed/trailing-garbage.gz" PAIRED -> 0 }T
T{ S" gzip/malformed/cut-header.gz" GZIP-STREAM-INPUT CORPUS  S" gzip/malformed/bad-crc.gz" GZIP-STREAM-INPUT CORPUS -> -39 -70 }T
T{ JSON-READ-INPUT JSON-INPUT JSON-PAIRS S" json/malformed/bad-escape.json json/malformed/bare-exponent.json json/malformed/comment.json json/malformed/control-character.json json/malformed/empty.json json/malformed/leading-zero.json json/malformed/lone-minus.json json/malformed/missing-colon.json json/malformed/not-a-number.json json/malformed/single-quotes.json json/malformed/third-line.json json/malformed/trailing-comma.json json/malformed/trailing-text.json json/malformed/two-values.json json/malformed/unclosed-array.json json/malformed/unclosed-string.json json/malformed/unquoted-key.json" PAIRED -> 0 }T

T{ S" deflate/malformed/after-end.zz" DEFLATE-INPUT CORPUS S" Requires nothing after the compressed data, at byte 13." SAID? -> -288 TRUE }T
T{ S" deflate/malformed/bad-adler.zz" DEFLATE-INPUT CORPUS S" at byte 17." SAID? -> -288 TRUE }T
T{ S" deflate/malformed/bad-block-type.zz" DEFLATE-INPUT CORPUS S" at byte 2." SAID? -> -288 TRUE }T
T{ S" deflate/malformed/bad-check.zz" DEFLATE-INPUT CORPUS S" stored block whose length matches its check, at byte 4." SAID? -> -288 TRUE }T
T{ S" deflate/malformed/bad-method.zz" DEFLATE-INPUT CORPUS S" stored block whose length matches its check, at byte 4." SAID? -> -288 TRUE }T
T{ S" deflate/malformed/cut-adler.zz" DEFLATE-INPUT CORPUS S" ends at byte 19." SAID? -> -39 TRUE }T
T{ S" deflate/malformed/cut-header.zz" DEFLATE-INPUT CORPUS S" ends at byte 1." SAID? -> -39 TRUE }T
T{ S" deflate/malformed/dictionary.zz" DEFLATE-INPUT CORPUS S" preset dictionary" SAID? -> -21 TRUE }T
T{ S" deflate/malformed/distance-too-far.zz" DEFLATE-INPUT CORPUS S" at byte 4." SAID? -> -288 TRUE }T
T{ S" deflate/malformed/oversubscribed-lengths.zz" DEFLATE-INPUT CORPUS S" at byte 11." SAID? -> -288 TRUE }T

T{ S" zip/malformed/bad-crc.zip" ZIP-INPUT CORPUS S" note.txt to match its CRC32" SAID? -> -289 TRUE }T
T{ S" zip/malformed/bzip2.zip" ZIP-INPUT CORPUS S" compression method 12" SAID? -> -21 TRUE }T
T{ S" zip/malformed/cut-end.zip" ZIP-INPUT CORPUS S" ends with a list of the files" SAID? -> -289 TRUE }T
T{ S" zip/malformed/encrypted.zip" ZIP-INPUT CORPUS S" note.txt is encrypted" SAID? -> -21 TRUE }T
T{ S" zip/malformed/list-outside.zip" ZIP-INPUT CORPUS S" list of files inside the zip file" SAID? -> -289 TRUE }T
T{ S" zip/malformed/local-header-moved.zip" ZIP-INPUT CORPUS S" note.txt to be where the list" SAID? -> -289 TRUE }T
T{ S" zip/malformed/name-past-list.zip" ZIP-INPUT CORPUS S" name to fit in the list" SAID? -> -289 TRUE }T
T{ S" zip/malformed/not-zip.zip" ZIP-INPUT CORPUS S" ends with a list of the files" SAID? -> -289 TRUE }T
T{ S" zip/malformed/size-lies.zip" ZIP-INPUT CORPUS S" note.txt has 100000000" SAID? -> -59 TRUE }T
T{ S" zip/malformed/size-lies-small.zip" ZIP-INPUT CORPUS S" note.txt to be as long as" SAID? -> -289 TRUE }T
T{ S" zip/malformed/too-many-claimed.zip" ZIP-INPUT CORPUS S" list of files inside the zip file" SAID? -> -289 TRUE }T

T{ S" tar/malformed/bad-checksum.tar" TAR-INPUT CORPUS S" checksums, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/cut-data.tar" TAR-INPUT CORPUS S" middle of a file, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/cut-header.tar" TAR-INPUT CORPUS S" middle of a header, at byte 1024." SAID? -> -289 TRUE }T
T{ S" tar/malformed/huge-size.tar" TAR-INPUT CORPUS S" from 0 to 2^62, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/negative-size.tar" TAR-INPUT CORPUS S" from 0 to 2^62, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/not-octal.tar" TAR-INPUT CORPUS S" octal, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/not-tar.tar" TAR-INPUT CORPUS S" checksums, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/pax-length-wrong.tar" TAR-INPUT CORPUS S" lengths match them, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/pax-no-equals.tar" TAR-INPUT CORPUS S" key=value, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/pax-no-line-break.tar" TAR-INPUT CORPUS S" lengths match them, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/second-bad-checksum.tar" TAR-INPUT CORPUS S" checksums, at byte 1024." SAID? -> -289 TRUE }T
T{ S" tar/malformed/second-bad-checksum.tar" ' TAR-NAMES CATCH NIP NIP  NAMED $@ S" plan.txt|" COMPARE -> -289 0 }T

T{ S" tar/malformed/bad-checksum.tar" TAR-STREAM-INPUT CORPUS S" checksums, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/cut-data.tar" TAR-STREAM-INPUT CORPUS S" middle of a file, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/cut-header.tar" TAR-STREAM-INPUT CORPUS S" middle of a header, at byte 1024." SAID? -> -289 TRUE }T
T{ S" tar/malformed/huge-size.tar" TAR-STREAM-INPUT CORPUS S" from 0 to 2^62, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/negative-size.tar" TAR-STREAM-INPUT CORPUS S" from 0 to 2^62, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/not-octal.tar" TAR-STREAM-INPUT CORPUS S" octal, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/not-tar.tar" TAR-STREAM-INPUT CORPUS S" checksums, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/pax-length-wrong.tar" TAR-STREAM-INPUT CORPUS S" lengths match them, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/pax-no-equals.tar" TAR-STREAM-INPUT CORPUS S" key=value, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/pax-no-line-break.tar" TAR-STREAM-INPUT CORPUS S" lengths match them, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/malformed/second-bad-checksum.tar" TAR-STREAM-INPUT CORPUS S" checksums, at byte 1024." SAID? -> -289 TRUE }T

: NAME-ENTRY ( addr u fileid -- )  DROP NAME+ ;
: NAME-ENTRIES ( fileid -- )  ['] NAME-ENTRY EACH-TAR-ENTRY ;
: STREAM-NAMES ( addr u -- addr2 u2 )  S" " NAMED $!  UNTRUSTED R/O BIN ['] NAME-ENTRIES OPEN-FILE-EXECUTE  NAMED $@ ;

T{ S" tar/malformed/second-bad-checksum.tar" ' STREAM-NAMES CATCH NIP NIP  NAMED $@ S" plan.txt|" COMPARE -> -289 0 }T
NAMED $FREE

T{ S" pem/malformed/bad-character.pem" PEM-INPUT CORPUS S" not * at index 23." SAID? -> -273 TRUE }T
T{ S" pem/malformed/bad-length.pem" PEM-INPUT CORPUS S" ends at index 25." SAID? -> -273 TRUE }T
T{ S" pem/malformed/control-in-label.pem" PEM-INPUT CORPUS S" character 1 at index 13." SAID? -> -273 TRUE }T
T{ S" pem/malformed/early-padding.pem" PEM-INPUT CORPUS S" not at index 23." SAID? -> -273 TRUE }T
T{ S" pem/malformed/mismatched-label.pem" PEM-INPUT CORPUS S" line at index 26 to name DATA" SAID? -> -273 TRUE }T
T{ S" pem/malformed/no-begin.pem" PEM-INPUT CORPUS S" before a -----BEGIN line." SAID? -> -39 TRUE }T
T{ S" pem/malformed/no-end.pem" PEM-INPUT CORPUS S" ends at index 26." SAID? -> -39 TRUE }T

T{ S" base64/malformed/bad-character.b64" BASE64-INPUT CORPUS S" not $ at index 4." SAID? -> -273 TRUE }T
T{ S" base64/malformed/early-padding.b64" BASE64-INPUT CORPUS S" not at index 2." SAID? -> -273 TRUE }T
T{ S" base64/malformed/one-left-over.b64" BASE64-INPUT CORPUS S" the one at index 4." SAID? -> -273 TRUE }T
T{ S" base32/malformed/bad-character.b32" BASE32-INPUT CORPUS S" not 1 at index 5." SAID? -> -273 TRUE }T
T{ S" base32/malformed/early-padding.b32" BASE32-INPUT CORPUS S" not at index 4." SAID? -> -273 TRUE }T
T{ S" hex/malformed/not-hex.hex" HEX-INPUT CORPUS S" not g at index 7." SAID? -> -273 TRUE }T
T{ S" hex/malformed/odd.hex" HEX-INPUT CORPUS S" the one at index 4 has no partner." SAID? -> -273 TRUE }T

T{ S" url/malformed/bad-utf8.url" URL-INPUT CORPUS S" at index 3." SAID? -> -273 TRUE }T
T{ S" url/malformed/cut-character.url" URL-INPUT CORPUS S" ends at index 6." SAID? -> -39 TRUE }T
T{ S" url/malformed/cut-escape.url" URL-INPUT CORPUS S" % at index 3, but the text ends at index 4." SAID? -> -39 TRUE }T
T{ S" url/malformed/not-hex.url" URL-INPUT CORPUS S" % at index 4." SAID? -> -273 TRUE }T
T{ S" url/malformed/surrogate.url" URL-INPUT CORPUS S" at index 0." SAID? -> -273 TRUE }T

T{ S" utf8/malformed/above-unicode.txt" UTF8-INPUT CORPUS S" at index 0." SAID? -> -273 TRUE }T
T{ S" utf8/malformed/cut-character.txt" UTF8-INPUT CORPUS S" starts at index 4, but the bytes end at index 6." SAID? -> -39 TRUE }T
T{ S" utf8/malformed/overlong.txt" UTF8-INPUT CORPUS S" at index 3." SAID? -> -273 TRUE }T
T{ S" utf8/malformed/stray-continuation.txt" UTF8-INPUT CORPUS S" at index 2." SAID? -> -273 TRUE }T
T{ S" utf8/malformed/surrogate.txt" UTF8-INPUT CORPUS S" at index 1." SAID? -> -273 TRUE }T
T{ S" utf16/malformed/cut-pair.txt" UTF16-INPUT CORPUS S" starts at index 4, but the bytes end at index 6." SAID? -> -39 TRUE }T
T{ S" utf16/malformed/lone-high.txt" UTF16-INPUT CORPUS S" at index 4." SAID? -> -273 TRUE }T
T{ S" utf16/malformed/lone-low.txt" UTF16-INPUT CORPUS S" at index 4." SAID? -> -273 TRUE }T
T{ S" utf16/malformed/odd-length.txt" UTF16-INPUT CORPUS S" the unit at index 4." SAID? -> -39 TRUE }T
T{ S" varint/malformed/cut.bin" VARINT-INPUT CORPUS S" they end at index 1." SAID? -> -39 TRUE }T
T{ S" varint/malformed/too-big.bin" VARINT-INPUT CORPUS S" carries on at index 9." SAID? -> -273 TRUE }T
T{ S" varint/malformed/too-long.bin" VARINT-INPUT CORPUS S" carries on at index 9." SAID? -> -273 TRUE }T

TESTING the limits on untrusted input

: DIGITS-READ ( addr u -- n )  UNTRUSTED SLURP-FILE  OVER >R  S>JSON  R> FREE THROW  S" [0]" 2 PICK ['] JSON@ CATCH  DUP IF  NIP NIP NIP  DUP ERROR$ WHY $!  ELSE  NIP  THEN  SWAP FREE THROW ;
: FRACTION-READ ( addr u -- n )  UNTRUSTED SLURP-FILE  OVER >R  S>JSON  R> FREE THROW  S" [0]" 2 PICK ['] JSONF@ CATCH  DUP IF  NIP NIP NIP  DUP ERROR$ WHY $!  ELSE  FDROP  THEN  SWAP FREE THROW ;

T{ S" json/limits/depth-1000.json" JSON-INPUT CORPUS -> 0 }T
T{ S" json/limits/depth-1001.json" JSON-INPUT CORPUS S" line 1, column 1001: arrays and objects nested more than 1000 deep" SAID? -> -270 TRUE }T
T{ S" json/limits/depth-1000.json" JSON-STREAM-INPUT CORPUS S" json/limits/depth-1000.json" JSON-ITEM-INPUT CORPUS -> 0 0 }T
T{ S" json/limits/depth-1001.json" JSON-STREAM-INPUT CORPUS S" line 1, column 1001: arrays and objects nested more than 1000 deep" SAID? -> -270 TRUE }T
T{ S" json/limits/depth-1001.json" JSON-ITEM-INPUT CORPUS S" line 1, column 1001: arrays and objects nested more than 1000 deep" SAID? -> -270 TRUE }T
T{ S" json/limits/digits-4300.json" DIGITS-READ S" at most 4300 digits" SAID? -> -11 FALSE }T
T{ S" json/limits/digits-4301.json" DIGITS-READ S" at most 4300 digits, not 4301." SAID? -> -11 TRUE }T
T{ S" json/limits/fraction-4300.json" FRACTION-READ -> 0 }T
T{ S" json/limits/fraction-4301.json" FRACTION-READ S" at most 4300 digits, not 4301." SAID? -> -11 TRUE }T

T{ S" xml/limits/depth-1000.xml" XML-INPUT CORPUS -> 0 }T
T{ S" xml/limits/depth-1001.xml" XML-INPUT CORPUS S" line 1, column 3001: expected elements nested at most 1000 deep" SAID? -> -280 TRUE }T
T{ S" xml/limits/depth-1000.xml" XML-STREAM-INPUT CORPUS -> 0 }T
T{ S" xml/limits/depth-1001.xml" XML-STREAM-INPUT CORPUS S" line 1, column 3001: expected elements nested at most 1000 deep" SAID? -> -280 TRUE }T
T{ S" xml/limits/depth-1000.xml" XML-ELEMENT-INPUT CORPUS -> 0 }T
T{ S" xml/limits/depth-1001.xml" XML-ELEMENT-INPUT CORPUS S" line 1, column 3001: expected elements nested at most 1000 deep" SAID? -> -280 TRUE }T

VARIABLE BUILT
VARIABLE ROW-AT
: ATTRIBUTES ( n -- addr u )  S" <a" BUILT $!  0 ?DO  I S"  n%d=''" FORMAT BUILT $+!  LOOP  S" />" BUILT $+!  BUILT $@ ;
: FIELDS ( n -- addr u )  DUP CHARS ALLOCATE THROW  SWAP 2DUP [CHAR] , FILL  1- 2DUP CHARS + 10 SWAP C!  1+  OVER ROW-AT !  ;
: COUNT-ROW ( i*x n -- )  DUP COUNTED !  DROP-ROW ;
: ROW-WIDTH ( addr u -- n )  S>FILE DUP CLOSE-LATER DROP  ['] COUNT-ROW EACH-ROW  COUNTED @ ;
: WIDEST ( addr u field line -- )  DROP 1+ COUNTED @ MAX COUNTED !  2DROP ;
: CSV-WIDTH ( addr u -- n )  0 COUNTED !  SPIT-BYTES  S" input" ['] WIDEST READ-CSV  COUNTED @ ;

T{ XML-INPUT ACTIVE !  10000 ATTRIBUTES CAUGHT -> 0 }T
T{ 10001 ATTRIBUTES CAUGHT S" line 1, column 88894: expected at most 10000 attributes on an element" SAID? -> -280 TRUE }T
T{ XML-STREAM-INPUT ACTIVE !  10000 ATTRIBUTES CAUGHT -> 0 }T
T{ 10001 ATTRIBUTES CAUGHT S" line 1, column 88894: expected at most 10000 attributes on an element" SAID? -> -280 TRUE }T
T{ XML-ELEMENT-INPUT ACTIVE !  10001 ATTRIBUTES CAUGHT S" line 1, column 88894: expected at most 10000 attributes on an element" SAID? -> -280 TRUE }T
T{ BUILT $FREE -> }T

T{ 65536 FIELDS ' ROW-WIDTH SCOPE-EXECUTE ROW-AT @ FREE THROW -> 65536 }T
T{ 65537 FIELDS ' ROW-WIDTH ' SCOPE-EXECUTE CATCH NIP NIP NIP ROW-AT @ FREE THROW -> -11 }T
T{ -11 ERROR$ S" at most 65536 fields, but row 1 has more" SEARCH NIP NIP -> TRUE }T
T{ 65536 FIELDS SCRATCH ' CSV-WIDTH FILE-SYSTEM-EXECUTE ROW-AT @ FREE THROW -> 65536 }T
T{ 65537 FIELDS SCRATCH ' CSV-WIDTH ' FILE-SYSTEM-EXECUTE CATCH NIP NIP NIP NIP ROW-AT @ FREE THROW -> -11 }T

: GZIP-NAMED ( u -- addr u2 )
    S" 1f8b0808000000000003" HEX> BUILT $!  DUP CHARS ALLOCATE THROW  SWAP 2DUP [CHAR] a FILL  2DUP BUILT $+!  DROP FREE THROW
    S" 0003000000000000000000" HEX> BUILT $+!  BUILT $@ ;

T{ GZIP-INPUT ACTIVE !  1048576 GZIP-NAMED CAUGHT -> 0 }T
T{ 1048577 GZIP-NAMED CAUGHT S" at most 1048576 bytes each, at byte 1048586." SAID? -> -288 TRUE }T
T{ BUILT $FREE -> }T

: SPARSE ( addr u -- )
    LOADED  S" sparse.zip" W/O BIN CREATE-FILE THROW >R
    67112960. R@ RESIZE-FILE THROW  67112862. R@ REPOSITION-FILE THROW
    OVER SWAP R@ WRITE-FILE THROW  FREE THROW  R> CLOSE-FILE THROW ;
: SPARSE-NAMES ( addr u -- n )  ZIP-INPUT ACTIVE !  SPARSE  S" sparse.zip" ['] 2DROP ['] EACH-ZIP-FILE CATCH  DUP IF  NIP NIP NIP  DUP ERROR$ WHY $!  THEN ;

T{ S" zip/limits/entries-tail.bin" SPARSE-NAMES S" at most 1000000 files, listed in at most 67108864 bytes, not 1000001 in 46000046." SAID? -> -289 TRUE }T
T{ S" zip/limits/listing-tail.bin" SPARSE-NAMES S" not 1 in 67108865." SAID? -> -289 TRUE }T
T{ S" sparse.zip" DELETE-FILE -> 0 }T

T{ S" tar/limits/long-name-over.tar" TAR-INPUT CORPUS S" at most 1048576 bytes, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/limits/pax-over.tar" TAR-INPUT CORPUS S" at most 1048576 bytes, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/limits/long-name-limit.tar.gz" TAR-INPUT CORPUS -> 0 }T
T{ 0 COUNTED !  S" tar/limits/long-name-limit.tar.gz" UNTRUSTED ' NAME-LENGTH EACH-TAR-FILE  COUNTED @ -> 1048575 }T
T{ S" tar/limits/long-name-over.tar" TAR-STREAM-INPUT CORPUS S" at most 1048576 bytes, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/limits/pax-over.tar" TAR-STREAM-INPUT CORPUS S" at most 1048576 bytes, at byte 0." SAID? -> -289 TRUE }T
T{ S" tar/limits/long-name-limit.tar.gz" TAR-STREAM-INPUT CORPUS -> 0 }T

: INDEX-TAR ( addr u -- )  SPIT-BYTES  S" input" R/O BIN OPEN-FILE THROW  DUP CLOSE-LATER DROP  TAR-SYSTEM FREE THROW ;
: TAR-INDEX ( addr u -- )  SCRATCH ['] INDEX-TAR FILE-SYSTEM-EXECUTE ;
: ZIP-INDEX ( addr u -- )  S>FILE  DUP CLOSE-LATER DROP  ZIP-SYSTEM FREE THROW ;
CREATE TAR-SYSTEM-INPUT  ' TAR-INDEX , FALSE , 0 , -289 , 0 ,
CREATE ZIP-SYSTEM-INPUT  ' ZIP-INDEX , FALSE , 0 , -289 , 0 ,
: BYTE+ ( c -- )  PAD C!  PAD 1 BUILT $+! ;
: LITTLE+ ( u n -- )  0 ?DO  DUP $FF AND BYTE+  8 RSHIFT  LOOP  DROP ;
: DEEP-NAME ( u -- addr u )  S" " NAMED $!  2/ 0 ?DO  S" a/" NAMED $+!  LOOP  S" a" NAMED $+!  NAMED $@ ;
: ZIP-NAMED ( u -- addr u2 )
    DEEP-NAME NIP {: n :}
    S" 504b0304 0a00 0000 0000 0000 0000 00000000 00000000 00000000" HEX> BUILT $!  n 2 LITTLE+  0 2 LITTLE+  NAMED $@ BUILT $+!
    S" 504b0102 1400 0a00 0000 0000 0000 0000 00000000 00000000 00000000" HEX> BUILT $+!  n 2 LITTLE+  0 12 LITTLE+  0 4 LITTLE+  NAMED $@ BUILT $+!
    S" 504b0506 0000 0000 0100 0100" HEX> BUILT $+!  46 n + 4 LITTLE+  30 n + 4 LITTLE+  0 2 LITTLE+  BUILT $@ ;

T{ S" tar/limits/deep-name-limit.tar.gz" TAR-SYSTEM-INPUT CORPUS -> 0 }T
T{ S" tar/limits/deep-name-over.tar.gz" TAR-SYSTEM-INPUT CORPUS S" whose names and the folders in them take at most 67108864 characters, at byte 17408." SAID? -> -289 TRUE }T
T{ ZIP-SYSTEM-INPUT ACTIVE !  16383 ZIP-NAMED CAUGHT -> 0 }T
T{ 16385 ZIP-NAMED CAUGHT S" Requires a zip file whose names and the folders in them take at most 67108864 characters." SAID? -> -289 TRUE }T
T{ BUILT $FREE NAMED $FREE -> }T

TESTING endless input: the readers stop at their limits, when TIMEOUT-EXECUTE's time is up and when KILL ends their task

BEGIN-STRUCTURE ENDLESS
    FIELD: ENDLESS-HEAD
    FIELD: #ENDLESS-HEAD
    FIELD: ENDLESS-BODY
    FIELD: #ENDLESS-BODY
    FIELD: ENDLESS-AT
END-STRUCTURE
: GIVEN ( addr u a-addr -- addr2 u2 )
    {: to n st :}
    st #ENDLESS-HEAD @ IF
        st ENDLESS-HEAD @  to  st #ENDLESS-HEAD @ n MIN  DUP >R CHARS MOVE
        R@ NEGATE st #ENDLESS-HEAD +!  R@ CHARS st ENDLESS-HEAD +!
        to R@ CHARS +  n R> -  EXIT
    THEN
    st ENDLESS-BODY @ st ENDLESS-AT @ CHARS +  to  st #ENDLESS-BODY @ st ENDLESS-AT @ - n MIN  DUP >R CHARS MOVE
    st ENDLESS-AT @ R@ + st #ENDLESS-BODY @ MOD st ENDLESS-AT !
    to R@ CHARS +  n R> - ;
: ENDLESS-READ ( addr u a-addr -- u2 ior )  {: to n st :}  to n BEGIN  DUP  WHILE  st GIVEN  REPEAT  2DROP  n 0 ;
BEGIN-IMPLEMENTATION ENDLESS-READER
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  ENDLESS-READ ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION
BEGIN-IMPLEMENTATION NOWHERE-WRITER
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  DROP 2DROP 0 ;
    : FLUSH-FILE ( fileid -- ior )  DROP 0 ;
    : CLOSE-FILE ( fileid -- ior )  DROP 0 ;
END-IMPLEMENTATION

FALSE VALUE SLOWLY
: OPEN-ENDLESS ( addr1 u1 addr2 u2 -- fileid )
    ENDLESS ALLOCATE THROW >R
    R@ #ENDLESS-BODY ! R@ ENDLESS-BODY !  R@ #ENDLESS-HEAD ! R@ ENDLESS-HEAD !  0 R@ ENDLESS-AT !
    R> ENDLESS-READER  DUP CLOSE-LATER DROP
    SLOWLY IF  1 OPEN-SLOW THROW  DUP CLOSE-LATER DROP  THEN ;
: NOWHERE ( -- fileid )  0 NOWHERE-WRITER  DUP CLOSE-LATER DROP ;
: KEPT ( addr u -- addr2 u2 )  SAVE-MEM  OVER FREE-LATER DROP ;
: BLOCK+ ( addr u char -- )  >R  S" " BUILT $!  BUILT $+!  65536 CHARS ALLOCATE THROW  DUP 65536 R> FILL  DUP 65536 BUILT $+!  FREE THROW ;

: LONG-ELEMENTS ( -- )  S" <r><t>"  S" <a>" [CHAR] a BLOCK+  S" </a>" BUILT $+!  BUILT $@ KEPT OPEN-ENDLESS >R  S" *" R> ['] DROP EACH-XML-ELEMENT ;
: LONG-ARRAY ( -- )  S" ["  S\" \"" [CHAR] a BLOCK+  S\" \"," BUILT $+!  BUILT $@ KEPT OPEN-ENDLESS ['] DROP EACH-JSON-VALUE ;
: LONG-TEXT ( -- )  S" <r>"  S" " [CHAR] a BLOCK+  BUILT $@ KEPT OPEN-ENDLESS ['] DROP-EVENT EACH-XML-EVENT ;

T{ ' LONG-ELEMENTS ' SCOPE-EXECUTE CATCH NIP  -59 ERROR$ S" at most 16777216 characters long, but the t element is still open at line 1, column 16779011." SEARCH NIP NIP -> -59 TRUE }T
T{ ' LONG-ARRAY ' SCOPE-EXECUTE CATCH NIP  -59 ERROR$ S" at most 16777216 characters" SEARCH NIP NIP -> -59 TRUE }T
T{ ' LONG-TEXT ' SCOPE-EXECUTE CATCH NIP  -59 ERROR$ S" at most 16777216 characters in each tag and between any two tags" SEARCH NIP NIP -> -59 TRUE }T
T{ BUILT $FREE -> }T

: HEX-KEPT ( addr u -- addr2 u2 )  HEX> SAVE-MEM ;
S" 1f8b08000000000000ff03000000000000000000" HEX-KEPT 2CONSTANT EMPTY-MEMBER
S" 1f8b08000000000000ff" HEX-KEPT 2CONSTANT GZIP-HEADER
S" 000000ffff" HEX-KEPT 2CONSTANT EMPTY-BLOCK
512 CHARS ALLOCATE THROW  DUP 512 CHARS ERASE  512 2CONSTANT ZEROS
: EMPTY-ENTRY ( fileid -- )  CREATE-TAR-SYSTEM  DUP [: S" " S" a" SPIT-FILE ;] FILE-SYSTEM-EXECUTE  FREE THROW ;
S" " BUILT $!  BUILT $>FILE DUP EMPTY-ENTRY CLOSE-FILE THROW  BUILT $@ DROP 512 SAVE-MEM 2CONSTANT TAR-ENTRY  BUILT $FREE

: GUNZIP-DRAIN ( fileid -- )  OPEN-GUNZIP THROW  DUP CLOSE-LATER DROP  DRAIN ;
: MEMBERS ( -- )  S" " EMPTY-MEMBER OPEN-ENDLESS GUNZIP-DRAIN ;
: PADDING ( -- )  EMPTY-MEMBER ZEROS OPEN-ENDLESS GUNZIP-DRAIN ;
: BLOCKS ( -- )  GZIP-HEADER EMPTY-BLOCK OPEN-ENDLESS GUNZIP-DRAIN ;
: COPIES ( -- )  S" " S" readings " OPEN-ENDLESS NOWHERE COPY-FID THROW ;
: LINES ( -- )  S" " S\" ws-07,21.5\n" OPEN-ENDLESS ['] 2DROP EACH-LINE ;
: ROWS ( -- )  S" " S\" ws-07,21.5\n" OPEN-ENDLESS ['] DROP-ROW EACH-ROW ;
: VALUES ( -- )  S" " S" 1 " OPEN-ENDLESS ['] DROP EACH-JSON-VALUE ;
: ITEMS ( -- )  S" [" S" 1," OPEN-ENDLESS >R  S" " R> ['] DROP-ITEM EACH-JSON-ITEM ;
: ONE-VALUE ( -- )  S" [" S" 1," OPEN-ENDLESS READ-JSON 2DROP ;
: EVENTS ( -- )  S" <r>" S" <a/>" OPEN-ENDLESS ['] DROP-EVENT EACH-XML-EVENT ;
: ELEMENTS ( -- )  S" <r>" S" <a/>" OPEN-ENDLESS >R  S" *" R> ['] DROP EACH-XML-ELEMENT ;
: ENTRIES ( -- )  S" " TAR-ENTRY OPEN-ENDLESS ['] DROP-ENTRY EACH-TAR-ENTRY ;
: GZIPPED-ENTRIES ( -- )  S" " EMPTY-MEMBER OPEN-ENDLESS ['] DROP-ENTRY EACH-TAR-ENTRY ;

: TIMED ( xt -- n )  20 SWAP ['] TIMEOUT-EXECUTE ['] SCOPE-EXECUTE CATCH  DUP IF  >R 2DROP DROP R>  THEN ;
TASK READING  READING CONSTRUCT
VARIABLE WORK
VARIABLE ENDED
: WORKING ( -- )  WORK @ ['] SCOPE-EXECUTE CATCH  DUP IF  NIP  THEN  ENDED ! ;
: SETTLE ( -- )  100 0 DO  PAUSE  READING TASK-STATE TASK-WAITING = IF  LEAVE  THEN  LOOP ;
: KILLED ( xt -- n )  WORK !  0 ENDED !  TRUE TO SLOWLY  ['] WORKING READING START-TASK  SETTLE  READING KILL  FALSE TO SLOWLY  ENDED @ ;

T{ ' MEMBERS TIMED  ' MEMBERS KILLED -> -292 -299 }T
T{ ' PADDING TIMED  ' PADDING KILLED -> -292 -299 }T
T{ ' BLOCKS TIMED  ' BLOCKS KILLED -> -292 -299 }T
T{ ' COPIES TIMED  ' COPIES KILLED -> -292 -299 }T
T{ ' LINES TIMED  ' LINES KILLED -> -292 -299 }T
T{ ' ROWS TIMED  ' ROWS KILLED -> -292 -299 }T
T{ ' VALUES TIMED  ' VALUES KILLED -> -292 -299 }T
T{ ' ITEMS TIMED  ' ITEMS KILLED -> -292 -299 }T
T{ ' ONE-VALUE TIMED  ' ONE-VALUE KILLED -> -292 -299 }T
T{ ' EVENTS TIMED  ' EVENTS KILLED -> -292 -299 }T
T{ ' ELEMENTS TIMED  ' ELEMENTS KILLED -> -292 -299 }T
T{ ' ENTRIES TIMED  ' ENTRIES KILLED -> -292 -299 }T
T{ ' GZIPPED-ENTRIES TIMED  ' GZIPPED-ENTRIES KILLED -> -292 -299 }T

TESTING cut-off input: every prefix of every valid file gives the reader's code for input that ends early, or reads

2VARIABLE PLACE
: PREFIXES ( addr u -- )
    DUP 0 ?DO
        OVER I CAUGHT  DUP 0<>  OVER ACTIVE @ CUT-OFF <>  AND IF
            PROBLEM  ." cut to " I .  ." characters, " PLACE 2@ TYPE ."  gave " . WHY $@ TYPE CR
        ELSE  DROP  THEN
    LOOP  2DROP ;
: CUT-ONE ( addr u -- )  2DUP PLACE 2!  LOADED  DUP 4096 > IF  DROP FREE THROW EXIT  THEN  OVER >R  PREFIXES  R> FREE THROW ;
: CUT-SHORT ( input -- n )  DUP ACTIVE !  0 PROBLEMS !  >SEEDS $@ BL ['] CUT-ONE SPLIT  PROBLEMS @ ;

T{ JSON-INPUT CUT-SHORT -> 0 }T
T{ XML-INPUT CUT-SHORT -> 0 }T
T{ XML-STREAM-INPUT CUT-SHORT -> 0 }T
T{ XML-ELEMENT-INPUT CUT-SHORT -> 0 }T
T{ CSV-INPUT CUT-SHORT -> 0 }T
T{ GZIP-INPUT CUT-SHORT -> 0 }T
T{ DEFLATE-INPUT CUT-SHORT -> 0 }T
T{ ZIP-INPUT CUT-SHORT -> 0 }T
T{ TAR-INPUT CUT-SHORT -> 0 }T
T{ TAR-STREAM-INPUT CUT-SHORT -> 0 }T
T{ PEM-INPUT CUT-SHORT -> 0 }T
T{ BASE64-INPUT CUT-SHORT -> 0 }T
T{ BASE32-INPUT CUT-SHORT -> 0 }T
T{ HEX-INPUT CUT-SHORT -> 0 }T
T{ URL-INPUT CUT-SHORT -> 0 }T
T{ UTF8-INPUT CUT-SHORT -> 0 }T
T{ UTF16-INPUT CUT-SHORT -> 0 }T
T{ VARINT-INPUT CUT-SHORT -> 0 }T
T{ JSON-STREAM-INPUT CUT-SHORT -> 0 }T
T{ JSON-ITEM-INPUT CUT-SHORT -> 0 }T
T{ GZIP-STREAM-INPUT CUT-SHORT -> 0 }T

TESTING fuzzing: damaged copies of the valid files give only each reader's own codes, set FUZZ_SEED and FUZZ_ROUNDS to change the run

: SETTING ( addr u n1 -- n2 )  >R  GETENV S>N? IF  RDROP  ELSE  DROP R>  THEN ;
S" FUZZ_SEED" 61 SETTING CONSTANT FUZZ-SEED
S" FUZZ_ROUNDS" 2000 SETTING CONSTANT FUZZ-ROUNDS

16384 CONSTANT ROOM
CREATE CASE-BYTES ROOM CHARS ALLOT
VARIABLE CASE-LENGTH
VARIABLE CASE-SEED
VARIABLE ROUNDS-RUN
CREATE SEED-TABLE 64 CELLS ALLOT
VARIABLE #LOADED

: >SEED ( n -- a-addr )  4 * CELLS SEED-TABLE + ;
: LOAD-SEED ( addr u -- )
    #LOADED @ 16 = IF  2DROP EXIT  THEN
    2DUP LOADED  DUP 4096 > IF  DROP FREE THROW 2DROP EXIT  THEN
    #LOADED @ >SEED 2!  #LOADED @ >SEED 2 CELLS + 2!  1 #LOADED +! ;
: DROP-SEEDS ( -- )  #LOADED @ 0 ?DO  I >SEED 2@ DROP FREE THROW  LOOP  0 #LOADED ! ;
: SEED-BYTES ( n -- addr u )  >SEED 2@ ;
: SEED-NAME ( n -- addr u )  >SEED 2 CELLS + 2@ ;

: AT-CASE ( n -- c-addr )  CHARS CASE-BYTES + ;
: SPOT ( -- n )  CASE-LENGTH @ 1+ RANDOM ;
: SOME ( -- n )  CASE-LENGTH @ RANDOM ;
: GAP {: n u -- :}  n AT-CASE  n u + AT-CASE  CASE-LENGTH @ n - CHARS MOVE  u CASE-LENGTH +! ;
: SHUT {: n u -- :}  n u + AT-CASE  n AT-CASE  CASE-LENGTH @ n - u - CHARS MOVE  u NEGATE CASE-LENGTH +! ;
: FITS? ( u -- flag )  CASE-LENGTH @ + ROOM <= ;
: FLIP ( -- )  CASE-LENGTH @ IF  SOME AT-CASE  DUP C@  1 8 RANDOM LSHIFT XOR  SWAP C!  THEN ;
: ADD-BYTE ( -- )  1 FITS? IF  SPOT  DUP 1 GAP  256 RANDOM SWAP AT-CASE C!  THEN ;
: CUT-BYTE ( -- )  CASE-LENGTH @ IF  SOME 1 SHUT  THEN ;
: SPLICE ( -- )
    #LOADED @ RANDOM SEED-BYTES  DUP 1+ RANDOM /STRING  {: from length :}
    SPOT {: at :}  ROOM at - length MIN {: count :}
    from at AT-CASE count CHARS MOVE  at count + CASE-LENGTH ! ;
: ENLARGE ( -- )
    ACTIVE @ TEXT-INPUT? IF
        9 FITS? IF  SPOT  DUP 9 GAP  AT-CASE 9 [CHAR] 9 FILL  THEN  EXIT
    THEN
    CASE-LENGTH @ 4 < IF  EXIT  THEN
    CASE-LENGTH @ 3 - RANDOM AT-CASE  4 RANDOM IF  $FF OVER C!  $FF OVER CHAR+ C!  $FF OVER 2 CHARS + C!  $7F SWAP 3 CHARS + C!  ELSE  4 $FF FILL  THEN ;
: REPEAT-PART ( -- )
    CASE-LENGTH @ 0= IF  EXIT  THEN
    SOME {: from :}  CASE-LENGTH @ from - 64 MIN 1+ RANDOM {: count :}
    count FITS? 0= IF  EXIT  THEN
    SPOT {: at :}  at count GAP
    from at < IF  from  ELSE  from count +  THEN  AT-CASE  at AT-CASE  count CHARS MOVE ;
VARIABLE MUTATIONS  6 MUTATIONS !
: BREAK-BYTE ( -- )  1 FITS? IF  SPOT  DUP 1 GAP  S\" \r\n\z " DROP 4 RANDOM CHARS + C@  SWAP AT-CASE C!  THEN ;
: LINE-START ( n -- n2 )  BEGIN  DUP  WHILE  DUP 1- AT-CASE C@ 10 <>  WHILE  1-  REPEAT  THEN ;
: LINE-END ( n -- n2 )  BEGIN  DUP CASE-LENGTH @ <  WHILE  DUP AT-CASE C@ 10 <>  WHILE  1+  REPEAT  1+  THEN ;
: DOUBLE-LINE ( -- )
    CASE-LENGTH @ 0= IF  EXIT  THEN
    SOME  DUP LINE-START  SWAP LINE-END  {: from to :}
    to from - {: count :}
    count FITS? 0= IF  EXIT  THEN
    to count GAP  from AT-CASE  to AT-CASE  count CHARS MOVE ;
: CASE-DIGIT? ( n -- flag )  AT-CASE C@ [CHAR] 0 [CHAR] 9 1+ WITHIN ;
: NEW-DIGIT ( -- )
    CASE-LENGTH @ 0= IF  EXIT  THEN
    SOME  CASE-LENGTH @ 0 DO  DUP CASE-DIGIT? IF  LEAVE  THEN  1+ CASE-LENGTH @ MOD  LOOP
    DUP CASE-DIGIT? IF  10 RANDOM [CHAR] 0 +  SWAP AT-CASE C!  ELSE  DROP  THEN ;
: UNCHUNK ( -- )  CASE-BYTES CASE-LENGTH @ S" chunked" SEARCH IF  DROP  7 RANDOM CHARS +  DUP C@ 1 XOR SWAP C!  ELSE  2DROP  THEN ;
: MUTATE ( -- )
    MUTATIONS @ RANDOM CASE
        0 OF  FLIP  ENDOF
        1 OF  ADD-BYTE  ENDOF
        2 OF  CUT-BYTE  ENDOF
        3 OF  SPLICE  ENDOF
        4 OF  ENLARGE  ENDOF
        5 OF  REPEAT-PART  ENDOF
        6 OF  BREAK-BYTE  ENDOF
        7 OF  DOUBLE-LINE  ENDOF
        8 OF  NEW-DIGIT  ENDOF
        UNCHUNK
    ENDCASE ;
: MAKE-CASE ( -- )
    #LOADED @ RANDOM DUP CASE-SEED !  SEED-BYTES  DUP CASE-LENGTH !  CASE-BYTES SWAP CHARS MOVE
    4 RANDOM 1+ 0 DO  MUTATE  LOOP ;

: SHOW-CASE ( -- )
    CASE-BYTES CASE-LENGTH @  ACTIVE @ TEXT-INPUT? IF  ['] >UTF8 CATCH IF  2DROP S" (not UTF-8)" TYPE EXIT  THEN  THEN
    >HEX TYPE ;
: ATTEMPT ( -- n )
    CASE-BYTES CASE-LENGTH @  2000 ['] TRY-INPUT ['] TIMEOUT-EXECUTE CATCH
    DUP IF  >R 2DROP 2DROP R>  DUP ERROR$ WHY $!  THEN ;
: REPORT ( n -- )
    PROBLEM  ." fuzzing " CASE-SEED @ SEED-NAME TYPE  ."  with seed " FUZZ-SEED .  ." round " ROUNDS-RUN @ .
    ." gave " . WHY $@ TYPE  ."  Input: " SHOW-CASE CR ;
: FUZZ-ROUND ( -- )  MAKE-CASE  ATTEMPT  DUP ACTIVE @ ALLOWED? IF  DROP  ELSE  REPORT  THEN ;
: FUZZ-ROUNDS-RUN ( -- )  FUZZ-SEED SEED!  FUZZ-ROUNDS 0 ?DO  I ROUNDS-RUN !  FUZZ-ROUND  LOOP ;

TASK FUZZER  FUZZER CONSTRUCT

: FUZZ-WITH ( input xt -- n )
    >R  DUP ACTIVE !  0 PROBLEMS !  >SEEDS $@ BL ['] LOAD-SEED SPLIT
    R> FUZZER START-TASK  FUZZER ['] JOIN CATCH  ?DUP IF  NIP  DUP ERROR$ WHY $!  REPORT  THEN
    DROP-SEEDS  PROBLEMS @ ;
: FUZZ ( input -- n )  ['] FUZZ-ROUNDS-RUN FUZZ-WITH ;
: WHOLE-ATTEMPT ( -- n )  ACTIVE @  WHOLE @ ACTIVE !  ATTEMPT  SWAP ACTIVE ! ;
: DIFFER-ROUND ( -- )
    MAKE-CASE  ATTEMPT  DUP ACTIVE @ ALLOWED? 0= IF  REPORT EXIT  THEN
    WHOLE-ATTEMPT  2DUP ALIKE? IF  2DROP EXIT  THEN
    PROBLEM  ." fuzzing " CASE-SEED @ SEED-NAME TYPE  ."  with seed " FUZZ-SEED .  ." round " ROUNDS-RUN @ .
    ." gave " SWAP . ." through the stream and " . ." whole. Input: " SHOW-CASE CR ;
: DIFFER-ROUNDS-RUN ( -- )  FUZZ-SEED SEED!  FUZZ-ROUNDS 0 ?DO  I ROUNDS-RUN !  DIFFER-ROUND  LOOP ;
: DIFFER ( input1 input2 pairs -- n )  PAIRS ! WHOLE !  ['] DIFFER-ROUNDS-RUN FUZZ-WITH ;

T{ JSON-INPUT FUZZ -> 0 }T
T{ XML-INPUT FUZZ -> 0 }T
T{ XML-STREAM-INPUT XML-INPUT XML-PAIRS DIFFER -> 0 }T
T{ XML-ELEMENT-INPUT FUZZ -> 0 }T
T{ CSV-INPUT FUZZ -> 0 }T
T{ GZIP-INPUT FUZZ -> 0 }T
T{ DEFLATE-INPUT FUZZ -> 0 }T
T{ ZIP-INPUT FUZZ -> 0 }T
T{ TAR-INPUT FUZZ -> 0 }T
T{ TAR-STREAM-INPUT FUZZ -> 0 }T
T{ PEM-INPUT FUZZ -> 0 }T
T{ BASE64-INPUT FUZZ -> 0 }T
T{ BASE32-INPUT FUZZ -> 0 }T
T{ HEX-INPUT FUZZ -> 0 }T
T{ URL-INPUT FUZZ -> 0 }T
T{ UTF8-INPUT FUZZ -> 0 }T
T{ UTF16-INPUT FUZZ -> 0 }T
T{ VARINT-INPUT FUZZ -> 0 }T
T{ JSON-STREAM-INPUT FUZZ -> 0 }T
T{ JSON-ITEM-INPUT FUZZ -> 0 }T
T{ GZIP-STREAM-INPUT GZIP-INPUT GZIP-PAIRS DIFFER -> 0 }T
T{ JSON-READ-INPUT JSON-INPUT JSON-PAIRS DIFFER -> 0 }T

TESTING the inputs too big for every run, which run when FUZZ_ROUNDS asks for more than 2000 rounds

: MANY-ENTRIES ( u -- )
    S" many.tar.gz" W/O BIN CREATE-FILE THROW  DUP CLOSE-LATER DROP  OPEN-GZIP THROW  DUP CLOSE-LATER DROP
    SWAP 0 ?DO  TAR-ENTRY 2 PICK WRITE-FILE THROW  LOOP  ZEROS 2 PICK WRITE-FILE THROW  ZEROS ROT WRITE-FILE THROW ;
: MANY-INDEXED ( u -- )
    [: MANY-ENTRIES ;] SCOPE-EXECUTE  S" many.tar.gz" R/O BIN OPEN-FILE THROW  DUP CLOSE-LATER DROP  TAR-SYSTEM FREE THROW ;
: MANY ( u -- n )  SCRATCH [: ['] MANY-INDEXED SCOPE-EXECUTE ;] ['] FILE-SYSTEM-EXECUTE CATCH  DUP IF  NIP NIP NIP  DUP ERROR$ WHY $!  THEN ;

FUZZ-ROUNDS 2000 > [IF]
    T{ 1000001 MANY S" Requires a tar file of at most 1000000 entries, at byte 512000000." SAID? -> -289 TRUE }T
[THEN]

TESTING what the readers leave behind when they work, fail or run out of time

: STOPPED ( addr u input -- n )  ACTIVE !  LOADED  OVER >R  0 ['] TRY-INPUT ['] TIMEOUT-EXECUTE CATCH  DUP IF  >R 2DROP 2DROP R>  THEN  R> FREE THROW ;
: SETTLED? ( n -- flag )  DUP 0= SWAP -292 = OR ;

T{ S" json/valid/stations.json" JSON-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" xml/valid/catalog.xml" XML-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" xml/valid/catalog.xml" XML-STREAM-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" xml/valid/catalog.xml" XML-ELEMENT-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" csv/valid/harvest.csv" CSV-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" gzip/valid/poem.gz" GZIP-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" zip/valid/site.zip" ZIP-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" tar/valid/garden.tar.gz" TAR-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" tar/valid/garden.tar.gz" TAR-STREAM-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" json/valid/stations.json" JSON-STREAM-INPUT STOPPED SETTLED? -> TRUE }T
T{ S" json/valid/stations.json" JSON-ITEM-INPUT STOPPED SETTLED? -> TRUE }T

: OPENED ( addr u -- fileid )  UNTRUSTED R/O BIN OPEN-FILE THROW  DUP CLOSE-LATER DROP ;
: GUNZIPPED ( addr u -- fileid )  OPENED OPEN-GUNZIP THROW  DUP CLOSE-LATER DROP ;
: SLURP-GUNZIPPED ( addr u -- u2 )  GUNZIPPED SLURP-FID  SWAP FREE THROW ;
: SLURP-QUIETLY ( addr u -- )  SLURP-GUNZIPPED DROP ;
: LINE-COUNTED ( addr u -- )  2DROP 1 COUNTED +! ;
: EACH-GUNZIPPED ( addr u -- n )  0 COUNTED !  GUNZIPPED ['] LINE-COUNTED EACH-LINE  COUNTED @ ;
: SCOPED ( addr u xt -- i*x n )  ['] SCOPE-EXECUTE CATCH  DUP IF  >R 2DROP DROP R>  THEN ;
: ZIP-FILE ( -- u )  S" note.txt" SLURP-FILE  SWAP FREE THROW ;
: IN-ZIP ( addr u -- u2 )  OPENED ZIP-SYSTEM  DUP FREE-LATER DROP  ['] ZIP-FILE FILE-SYSTEM-EXECUTE ;
: TAR-FILE ( -- u )  S" notes/plan.txt" SLURP-FILE  SWAP FREE THROW ;
: IN-TAR ( addr u -- u2 )  OPENED TAR-SYSTEM  DUP FREE-LATER DROP  ['] TAR-FILE FILE-SYSTEM-EXECUTE ;
: TAR-QUIETLY ( addr u -- )  IN-TAR DROP ;
: ENTRY-SIZE ( addr u fileid -- )  SLURP-FID  COUNTED +!  FREE THROW  2DROP ;
: IN-STREAM ( addr u -- u2 )  0 COUNTED !  OPENED ['] ENTRY-SIZE EACH-TAR-ENTRY  COUNTED @ ;
: STREAM-QUIETLY ( addr u -- )  IN-STREAM DROP ;
: CSV-FIELD ( addr u field line -- )  2DROP 2DROP ;
: CSV-IN ( addr u -- )  SPIT-BYTES  S" input" ['] CSV-FIELD READ-CSV ;
: CSV-FILE ( addr u -- )  UNTRUSTED SLURP-FILE  OVER FREE-LATER DROP  SCRATCH ['] CSV-IN FILE-SYSTEM-EXECUTE ;
: TIMED-OUT ( addr u xt1 xt2 -- n )  0 SWAP ['] TIMEOUT-EXECUTE CATCH  DUP IF  >R 2DROP 2DROP DROP R>  THEN ;
: XML-EVENTS-IN ( addr u -- )  OPENED ['] DROP-EVENT EACH-XML-EVENT ;
: XML-ELEMENTS-IN ( addr u -- )  OPENED >R  S" *" R> ['] DROP EACH-XML-ELEMENT ;

T{ S" gzip/valid/poem.gz" ' SLURP-GUNZIPPED SCOPED -> 984 0 }T
T{ S" gzip/malformed/bad-crc.gz" ' SLURP-GUNZIPPED SCOPED -> -37 }T
T{ S" gzip/malformed/bad-header-crc.gz" ' SLURP-GUNZIPPED SCOPED -> -37 }T
T{ S" gzip/malformed/cut-trailer.gz" ' EACH-GUNZIPPED SCOPED -> -39 }T
T{ S" gzip/valid/poem.gz" ' EACH-GUNZIPPED SCOPED -> 20 0 }T
T{ S" zip/valid/commented.zip" ' IN-ZIP SCOPED -> 18 0 }T
T{ S" zip/malformed/bad-crc.zip" ' IN-ZIP SCOPED  -37 ERROR$ S" note.txt to match its CRC32" SEARCH NIP NIP -> -37 TRUE }T
T{ S" tar/valid/garden.tar.gz" ' IN-TAR SCOPED -> 43 0 }T
T{ S" tar/malformed/cut-data.tar" ' IN-TAR SCOPED -> -289 }T
T{ S" tar/valid/garden.tar.gz" ' IN-STREAM SCOPED -> 228 0 }T
T{ S" tar/malformed/cut-data.tar" ' IN-STREAM SCOPED -> -289 }T
T{ S" xml/valid/catalog.xml" ' XML-EVENTS-IN SCOPED -> 0 }T
T{ S" xml/malformed/unclosed.xml" ' XML-EVENTS-IN SCOPED -> -39 }T
T{ S" xml/malformed/mismatched.xml" ' XML-ELEMENTS-IN SCOPED -> -280 }T
T{ S" csv/malformed/unclosed.csv" ' CSV-FILE SCOPED -> -39 }T
T{ S" gzip/valid/poem.gz" ' SLURP-QUIETLY ' SCOPE-EXECUTE TIMED-OUT SETTLED? -> TRUE }T
T{ S" tar/valid/garden.tar.gz" ' TAR-QUIETLY ' SCOPE-EXECUTE TIMED-OUT SETTLED? -> TRUE }T
T{ S" tar/valid/garden.tar.gz" ' STREAM-QUIETLY ' SCOPE-EXECUTE TIMED-OUT SETTLED? -> TRUE }T
T{ S" xml/valid/catalog.xml" ' XML-EVENTS-IN ' SCOPE-EXECUTE TIMED-OUT SETTLED? -> TRUE }T

TESTING HTTP answers from a server in a task: the corpus in untrusted/http/, the limits, redirects, every prefix and fuzzing

ALSO NET

S" PLATFORM" ENVIRONMENT? DROP S" win-" STRING-PREFIX? CONSTANT WINDOWS?
0 CREATE-SERVER VALUE ANSWERER
ANSWERER SERVER-PORT CONSTANT ANSWERER-PORT
CREATE HEARD-LINE 4096 CHARS ALLOT
VARIABLE HEARD-METHOD
VARIABLE HEARD-PATH
VARIABLE HEARD-HEADERS
VARIABLE HEARD-BODY
VARIABLE HEARD-LENGTH
VARIABLE REPLY
VARIABLE REPLY-NAME

: HEARD ( fileid -- addr u )
    HEARD-LINE 4096 ROT READ-LINE THROW DROP  HEARD-LINE SWAP
    DUP IF  2DUP 1- CHARS + C@ 13 = IF  1-  THEN  THEN ;
: HEARD-HEADER ( addr u -- )
    2DUP HEARD-HEADERS $+!  S\" \n" HEARD-HEADERS $+!
    2DUP 15 MIN S" Content-Length:" CAPSCOMPARE IF  2DROP EXIT  THEN
    15 /STRING TRIM  0. 2SWAP >NUMBER 2DROP DROP  HEARD-LENGTH ! ;
: HEARD-ASK ( fileid -- )
    {: fid :}
    HEARD-HEADERS $FREE  HEARD-BODY $FREE  0 HEARD-LENGTH !
    fid HEARD  2DUP BL SCAN  {: line lines rest rests :}
    line lines rests - HEARD-METHOD $!
    rest rests DUP IF  1 /STRING  THEN  2DUP BL SCAN NIP -  HEARD-PATH $!
    BEGIN  fid HEARD DUP  WHILE  HEARD-HEADER  REPEAT  2DROP
    BEGIN  HEARD-BODY $@ NIP HEARD-LENGTH @ <  WHILE
        HEARD-LINE  HEARD-LENGTH @ HEARD-BODY $@ NIP - 4096 MIN  fid READ-FILE THROW
        DUP 0= IF  DROP EXIT  THEN
        HEARD-LINE SWAP HEARD-BODY $+!
    REPEAT ;

: SAY ( addr u fileid -- )  WRITE-FILE THROW ;
: PLAIN-ANSWER ( addr u n fileid -- )
    {: body bodies status fid :}
    status bodies S\" HTTP/1.1 %d Answered\r\nContent-Length: %d\r\nConnection: close\r\n\r\n" FORMAT fid SAY
    HEARD-METHOD $@ S" HEAD" COMPARE IF  body bodies fid SAY  THEN ;
: SERVED? ( addr u -- addr2 u2 flag )
    {: prefix prefixes :}
    HEARD-PATH $@  2DUP prefix prefixes STRING-PREFIX? IF  prefixes /STRING TRUE EXIT  THEN  FALSE ;
: NUMBER-OF ( addr u -- n )  0. 2SWAP >NUMBER 2DROP D>S ;
: FILLER ( n -- addr u )  DUP CHARS ALLOCATE THROW  SWAP  2DUP [CHAR] a FILL ;
: SAY-FILLER ( n fileid -- )  >R  FILLER OVER SWAP R> SAY  FREE THROW ;
: CORPUS-BYTES ( addr u -- addr2 u2 )
    S" http/" REPLY-NAME $!  REPLY-NAME $+!  REPLY-NAME $@ UNTRUSTED R/O BIN OPEN-FILE THROW  DUP SLURP-FID  ROT CLOSE-FILE THROW ;
: CORPUS-ANSWER ( addr u fileid -- )  >R  2DUP [CHAR] ? SCAN NIP -  CORPUS-BYTES  OVER SWAP R> SAY  FREE THROW ;
: CUT-ANSWER ( addr u fileid -- )
    {: rest rests fid :}
    rest rests [CHAR] / SCAN {: name names :}
    rest rests names - NUMBER-OF {: cut :}
    name names DUP IF  1 /STRING  THEN  CORPUS-BYTES  OVER SWAP cut MIN fid SAY  FREE THROW ;
: HOPS-ANSWER ( n fileid -- )
    {: hops fid :}
    hops 0= IF  S" Arrived" 200 fid PLAIN-ANSWER EXIT  THEN
    hops 1- S\" HTTP/1.1 302 Found\r\nLocation: /hops/%d\r\nContent-Length: 0\r\n\r\n" FORMAT fid SAY ;
: MOVED-ANSWER ( n fileid -- )  >R  S\" HTTP/1.1 %d Moved\r\nLocation: /method\r\nContent-Length: 0\r\n\r\n" FORMAT R> SAY ;
: METHOD-ANSWER ( fileid -- )  >R  HEARD-METHOD $@ HEARD-BODY $@ S" %s %s" FORMAT REPLY $!  REPLY $@ 200 R> PLAIN-ANSWER ;
: FILL-LINE ( n fileid -- )  {: wire fid :}  S" X-Fill: " fid SAY  wire 10 - fid SAY-FILLER  S\" \r\n" fid SAY ;
: LINE-ANSWER ( n fileid -- )
    {: wire fid :}
    S\" HTTP/1.1 200 OK\r\nContent-Length: 2\r\n" fid SAY  wire fid FILL-LINE  S\" \r\nok" fid SAY ;
: LINES-ANSWER ( n fileid -- )
    {: lines fid :}
    S\" HTTP/1.1 200 OK\r\nContent-Length: 2\r\n" fid SAY
    lines 1- 0 ?DO  S\" X-N: 1\r\n" fid SAY  LOOP
    S\" \r\nok" fid SAY ;
: TOTAL-ANSWER ( n fileid -- )
    {: total fid :}
    S\" HTTP/1.1 200 OK\r\nContent-Length: 2\r\n" fid SAY
    total 38 -  BEGIN  DUP 10000 >  WHILE  10000 fid FILL-LINE  10000 -  REPEAT  fid FILL-LINE
    S\" \r\nok" fid SAY ;
: BODY-ANSWER ( n fileid -- )  >R  FILLER  OVER SWAP 200 R> PLAIN-ANSWER  FREE THROW ;
: STREAM-ANSWER ( n fileid -- )  {: count fid :}  S\" HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n" fid SAY  count fid SAY-FILLER ;
: DECLARED-ANSWER ( n fileid -- )
    {: count fid :}
    count S\" HTTP/1.1 200 OK\r\nContent-Length: %d\r\n\r\n" FORMAT fid SAY  fid FLUSH-FILE THROW
    BEGIN  HEARD-LINE 4096 fid READ-FILE THROW  0=  UNTIL ;
: PACKED-ANSWER ( n fileid -- )
    {: count fid :}
    count FILLER  OVER >R  GZIP SAVE-MEM  R> FREE THROW  {: packed packs :}
    packs S\" HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: %d\r\n\r\n" FORMAT fid SAY
    packed packs fid SAY  packed FREE THROW ;
: AWAY-ANSWER ( fileid -- )  >R  ANSWERER-PORT S\" HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:%d/asked\r\nContent-Length: 0\r\n\r\n" FORMAT R> SAY ;
: NEAR-ANSWER ( fileid -- )  S\" HTTP/1.1 302 Found\r\nLocation: /asked\r\nContent-Length: 0\r\n\r\n" ROT SAY ;
: ANSWER ( fileid -- )
    {: fid :}
    S" /corpus/" SERVED? IF  fid CORPUS-ANSWER EXIT  THEN  2DROP
    S" /cut/" SERVED? IF  fid CUT-ANSWER EXIT  THEN  2DROP
    S" /fuzz" SERVED? IF  2DROP  CASE-BYTES CASE-LENGTH @ fid SAY EXIT  THEN  2DROP
    S" /hops/" SERVED? IF  NUMBER-OF fid HOPS-ANSWER EXIT  THEN  2DROP
    S" /moved/" SERVED? IF  NUMBER-OF fid MOVED-ANSWER EXIT  THEN  2DROP
    S" /method" SERVED? IF  2DROP fid METHOD-ANSWER EXIT  THEN  2DROP
    S" /line/" SERVED? IF  NUMBER-OF fid LINE-ANSWER EXIT  THEN  2DROP
    S" /lines/" SERVED? IF  NUMBER-OF fid LINES-ANSWER EXIT  THEN  2DROP
    S" /total/" SERVED? IF  NUMBER-OF fid TOTAL-ANSWER EXIT  THEN  2DROP
    S" /body/" SERVED? IF  NUMBER-OF fid BODY-ANSWER EXIT  THEN  2DROP
    S" /stream/" SERVED? IF  NUMBER-OF fid STREAM-ANSWER EXIT  THEN  2DROP
    S" /declared/" SERVED? IF  NUMBER-OF fid DECLARED-ANSWER EXIT  THEN  2DROP
    S" /packed/" SERVED? IF  NUMBER-OF fid PACKED-ANSWER EXIT  THEN  2DROP
    S" /asked" SERVED? IF  2DROP  HEARD-HEADERS $@ 200 fid PLAIN-ANSWER EXIT  THEN  2DROP
    S" /away" SERVED? IF  2DROP fid AWAY-ANSWER EXIT  THEN  2DROP
    S" /near" SERVED? IF  2DROP fid NEAR-ANSWER EXIT  THEN  2DROP
    S" Not found" 404 fid PLAIN-ANSWER ;
: ANSWER-ONE ( fileid -- )  DUP HEARD-ASK ANSWER ;
: ANSWER-GUARDED ( fileid -- )  ['] ANSWER-ONE CATCH IF  DROP  THEN ;
: ANSWERING ( -- )  ANSWERER ['] ANSWER-GUARDED SERVE-ON ;
TASK HTTP-ANSWERER  HTTP-ANSWERER CONSTRUCT
' ANSWERING HTTP-ANSWERER START-TASK

VARIABLE ASK-PATH
VARIABLE GOT-BODY
VARIABLE LOAD-NAME
: SERVED-URL ( addr u -- addr2 u2 )  ANSWERER-PORT -ROT S" http://localhost:%d%s" FORMAT ;
: KEEP-GOT ( addr u n -- n )  >R  2DUP GOT-BODY $!  DROP FREE THROW  R> ;
: ASKED-WITH ( addr1 u1 addr2 u2 addr3 u3 -- n )
    2>R SERVED-URL 2R>  ['] HTTP-REQUEST CATCH
    ?DUP IF  >R 2DROP 2DROP 2DROP R>  DUP ERROR$ WHY $!  S" " GOT-BODY $!  EXIT  THEN
    KEEP-GOT ;
: GOT ( addr u -- n )  S" " 2SWAP S" GET" ASKED-WITH ;
: GOT$ ( -- addr u )  GOT-BODY $@ ;
: CORPUS-GOT ( addr u -- n )  S" /corpus/" ASK-PATH $!  ASK-PATH $+!  ASK-PATH $@ GOT ;
: NUMBERED ( n addr u -- n2 )  FORMAT ASK-PATH $!  ASK-PATH $@ GOT ;
: EITHER? ( n1 n2 n3 -- flag )  >R OVER = SWAP R> = OR ;
: HEARD? ( addr u -- flag )  GOT$ 2SWAP SEARCH NIP NIP ;

T{ HTTP-LIMIT HTTP-TIMEOUT -> 16777216 100000 }T
T{ S" valid/content-length.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE -> 200 0 }T
T{ S" valid/chunked.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE -> 200 0 }T
T{ S" valid/trailers.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE  S" X-Checked" HTTP-HEADER@ S" yes" STR= WINDOWS? OR -> 200 0 TRUE }T
T{ S" valid/close-delimited.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE -> 200 0 }T
T{ S" valid/redirect.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE -> 200 0 }T
T{ S" valid/redirect-relative.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE -> 200 0 }T
T{ S" valid/no-content.http" CORPUS-GOT  GOT$ NIP -> 204 0 }T
T{ S" valid/not-modified.http" CORPUS-GOT  GOT$ NIP  S" ETag" HTTP-HEADER@ S\" \"ws-07\"" COMPARE -> 304 0 0 }T
T{ S" " S" /corpus/valid/head.http" S" HEAD" ASKED-WITH  GOT$ NIP  S" Content-Length" HTTP-HEADER@ S" 13" COMPARE -> 200 0 0 }T
T{ S" valid/continue.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE -> 200 0 }T
T{ S" valid/early-hints.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE  S" Link" HTTP-HEADER@ NIP -> 200 0 0 }T
T{ S" valid/utf8-headers.http" CORPUS-GOT  S" X-Station" HTTP-HEADER@ S" Café Nord" COMPARE -> 200 0 }T
T{ S" valid/repeated.http" CORPUS-GOT  S" X-Reading" HTTP-HEADER@ S" 21.5, 22.0" COMPARE -> 200 0 }T
T{ S" valid/gzip.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE -> 200 0 }T

T{ S" malformed/http09.http" CORPUS-GOT -> -274 }T
T{ S" malformed/bad-status.http" CORPUS-GOT -> -274 }T
T{ S" malformed/bad-version.http" CORPUS-GOT -> -274 }T
T{ S" malformed/status-099.http" CORPUS-GOT -> -274 }T
T{ S" malformed/status-999.http" CORPUS-GOT -> 999 }T
T{ S" malformed/bad-chunk-size.http" CORPUS-GOT -> -274 }T
T{ S" malformed/overflowing-chunk.http" CORPUS-GOT -> -274 }T
T{ S" malformed/cut-headers.http" CORPUS-GOT  S" The answer ends before its headers do." SAID? WINDOWS? OR -> -274 TRUE }T
T{ S" malformed/cut-body.http" CORPUS-GOT -> -274 }T
T{ S" malformed/cut-chunk.http" CORPUS-GOT -> -274 }T
T{ S" malformed/two-lengths.http" CORPUS-GOT 200 -274 EITHER? -> TRUE }T
T{ S" malformed/negative-length.http" CORPUS-GOT -> -274 }T
T{ S" malformed/length-and-chunked.http" CORPUS-GOT 200 -274 EITHER? -> TRUE }T
T{ S" malformed/huge-length.http" CORPUS-GOT  S" The answer is longer than HTTP-LIMIT's 16777216 bytes." SAID? -> -59 TRUE }T
T{ S" malformed/folded.http" CORPUS-GOT  S" X-Folded" HTTP-HEADER@ S" one two three" STR= WINDOWS? OR -> 200 TRUE }T
T{ S" malformed/bare-lf.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE -> 200 0 }T
T{ S" malformed/nul-header.http" CORPUS-GOT 200 -274 EITHER? -> TRUE }T
T{ S" malformed/no-colon.http" CORPUS-GOT 200 -274 EITHER? -> TRUE }T
T{ S" malformed/bad-utf8-header.http" CORPUS-GOT  S" X-Bad" HTTP-HEADER@ S" a�b" COMPARE -> 200 0 }T
T{ S" malformed/only-continue.http" CORPUS-GOT -> -274 }T
T{ S" malformed/redirect-file.http" CORPUS-GOT  S" which doesn't start with http:// or https://" SAID? -> -274 TRUE }T
T{ S" malformed/redirect-ftp.http" CORPUS-GOT -> -274 }T
T{ S" malformed/redirect-bad-url.http" CORPUS-GOT -> -274 }T
T{ S" malformed/redirect-no-location.http" CORPUS-GOT  GOT$ S" ok" COMPARE -> 302 0 }T
T{ S" malformed/redirect-300.http" CORPUS-GOT  GOT$ S" ok" COMPARE -> 300 0 }T
T{ S" malformed/redirect-loop.http" CORPUS-GOT  S" The server redirected more than 50 times." SAID? -> -274 TRUE }T
T{ S" malformed/redirect-spaces.http" CORPUS-GOT  GOT$ S" Hello, world!" COMPARE -> 200 0 }T

T{ S" http://" ' HTTP-GET CATCH NIP NIP -> -275 }T
T{ S" http:///hello" ' HTTP-GET CATCH NIP NIP -> -275 }T
T{ S" http://localhost:0/" ' HTTP-GET CATCH NIP NIP -> -275 }T
T{ S" http://a b/" ' HTTP-GET CATCH NIP NIP -> -275 }T

T{ 102399 S" /line/%d" NUMBERED -> 200 }T
T{ 102400 S" /line/%d" NUMBERED -> -274 }T
T{ 5000 S" /lines/%d" NUMBERED -> 200 }T
T{ 5001 S" /lines/%d" NUMBERED -> -274 }T
T{ 307200 S" /total/%d" NUMBERED -> 200 }T
T{ 307201 S" /total/%d" NUMBERED -> -274 }T
T{ 50 S" /hops/%d" NUMBERED  GOT$ S" Arrived" COMPARE -> 200 0 }T
T{ 51 S" /hops/%d" NUMBERED  S" The server redirected more than 50 times." SAID? -> -274 TRUE }T

: CREDENTIALED ( addr u -- n )
    S" Authorization: Bearer ws-07" HTTP-HEADER  S" Cookie: station=7" HTTP-HEADER  S" Proxy-Authorization: Basic d3M=" HTTP-HEADER  S" X-Station: ws-07" HTTP-HEADER
    GOT ;
T{ S" /near" CREDENTIALED  S" Authorization: Bearer ws-07" HEARD?  S" Cookie: station=7" HEARD?  S" Proxy-Authorization: Basic" HEARD?  S" X-Station: ws-07" HEARD? -> 200 TRUE TRUE TRUE TRUE }T
T{ S" /away" CREDENTIALED  S" Authorization: Bearer" HEARD?  S" Cookie:" HEARD?  S" Proxy-Authorization:" HEARD?  S" X-Station: ws-07" HEARD? -> 200 FALSE FALSE FALSE TRUE }T
T{ S" ws-07" S" /moved/301" S" POST" ASKED-WITH  GOT$ S" GET " COMPARE -> 200 0 }T
T{ S" ws-07" S" /moved/302" S" POST" ASKED-WITH  GOT$ S" GET " COMPARE -> 200 0 }T
T{ S" ws-07" S" /moved/303" S" PUT" ASKED-WITH  GOT$ S" GET " COMPARE -> 200 0 }T
T{ S" ws-07" S" /moved/307" S" POST" ASKED-WITH  GOT$ S" POST ws-07" COMPARE -> 200 0 }T
T{ S" ws-07" S" /moved/308" S" PUT" ASKED-WITH  GOT$ S" PUT ws-07" COMPARE -> 200 0 }T
T{ S" ws-07" S" /moved/301" S" PATCH" ASKED-WITH  GOT$ S" PATCH ws-07" COMPARE -> 200 0 }T
T{ S" " S" /moved/303" S" HEAD" ASKED-WITH -> 200 }T
: UPLOAD-ONE ( addr u -- n )
    2>R  S" ws-07" S" upload.txt" SPIT-FILE  S" upload.txt" ASK-PATH $@ SERVED-URL 2R>  ['] HTTP-UPLOAD CATCH
    ?DUP IF  >R 2DROP 2DROP 2DROP R>  DUP ERROR$ WHY $!  EXIT  THEN
    KEEP-GOT ;
: UPLOADED ( addr u addr2 u2 -- n )  2SWAP ASK-PATH $!  SCRATCH ['] UPLOAD-ONE FILE-SYSTEM-EXECUTE ;
T{ S" /moved/307" S" PUT" UPLOADED  S" The server redirected with status 307, which would send the file again." SAID? -> -274 TRUE }T
T{ S" /moved/302" S" POST" UPLOADED  GOT$ S" GET " COMPARE -> 200 0 }T

T{ 65536 TO HTTP-LIMIT  65536 S" /body/%d" NUMBERED  GOT$ NIP -> 200 65536 }T
T{ 65537 S" /body/%d" NUMBERED  S" The answer is longer than HTTP-LIMIT's 65536 bytes." SAID? -> -59 TRUE }T
T{ 65536 S" /stream/%d" NUMBERED  GOT$ NIP -> 200 65536 }T
T{ 65537 S" /stream/%d" NUMBERED -> -59 }T
T{ 99999999999 S" /declared/%d" NUMBERED -> -59 }T
T{ 1000000 S" /packed/%d" NUMBERED -> -59 }T
T{ 0 TO HTTP-LIMIT  100000 S" /stream/%d" NUMBERED  GOT$ NIP -> 200 100000 }T
: SAVE-STREAM ( -- n u )  ASK-PATH $@ SERVED-URL S" streamed.txt" HTTP-SAVE  S" streamed.txt" SLURP-FILE  SWAP FREE THROW ;
: OPEN-STREAM ( -- n u )  S" " ASK-PATH $@ SERVED-URL S" GET" HTTP-OPEN  SWAP DUP SLURP-FID  ROT CLOSE-FILE THROW  SWAP FREE THROW ;
T{ 100 TO HTTP-LIMIT  100000 S" /stream/%d" FORMAT ASK-PATH $!  SCRATCH ' SAVE-STREAM FILE-SYSTEM-EXECUTE  OPEN-STREAM -> 200 100000 200 100000 }T
T{ 16777216 TO HTTP-LIMIT -> }T
: CUT-STREAM ( -- n )
    S" " S" /corpus/malformed/cut-body.http" SERVED-URL S" GET" ['] HTTP-OPEN CATCH ?DUP IF  >R 2DROP 2DROP 2DROP R> EXIT  THEN
    DROP  DUP ['] SLURP-FID CATCH  DUP 0= IF  >R DROP FREE THROW R>  ELSE  NIP  THEN  SWAP CLOSE-FILE THROW ;
T{ CUT-STREAM -274 -70 EITHER? -> TRUE }T
: SAVE-OVER ( addr u -- n addr2 u2 )
    S" ws-07,21.5" S" kept.csv" SPIT-FILE
    SERVED-URL S" kept.csv" ['] HTTP-SAVE CATCH  ?DUP IF  >R 2DROP 2DROP R>  THEN
    S" kept.csv" SLURP-FILE ;
: HIDDEN ( -- n )  0 COUNTED !  S" .*" ['] NAME-LENGTH GLOB  COUNTED @ ;
T{ S" /corpus/malformed/cut-body.http" SCRATCH ' SAVE-OVER FILE-SYSTEM-EXECUTE  2DUP S" ws-07,21.5" COMPARE >R DROP FREE THROW R>  SCRATCH ' HIDDEN FILE-SYSTEM-EXECUTE -> -274 0 0 }T
T{ S" /corpus/valid/content-length.http" SCRATCH ' SAVE-OVER FILE-SYSTEM-EXECUTE  2DUP S" Hello, world!" COMPARE >R DROP FREE THROW R>  SCRATCH ' HIDDEN FILE-SYSTEM-EXECUTE -> 200 0 0 }T

VARIABLE CUT-NAME
VARIABLE CUT-METHOD
VARIABLE CUT-ENDED
VARIABLE CUT-CLOSING
VARIABLE CUT-LAST
VARIABLE CUT-LINE
: HTTP-BYTES ( addr u -- addr2 u2 )  S" http/" LOAD-NAME $!  LOAD-NAME $+!  LOAD-NAME $@ UNTRUSTED R/O BIN OPEN-FILE THROW  DUP SLURP-FID  ROT CLOSE-FILE THROW ;
: HEAD-END ( addr u -- n )  2DUP S\" \r\n\r\n" SEARCH IF  NIP - 3 + NIP  ELSE  2DROP NIP  THEN ;
: STATUS-END ( addr u -- n )
    DUP >R  BEGIN  2DUP 1 /STRING S" HTTP/1.1 " SEARCH  WHILE  2SWAP 2DROP  REPEAT  2DROP
    10 SCAN NIP  R> SWAP - 1+ ;
: CUT-AT ( n -- n2 )  CUT-NAME $@ S" /cut/%d/%s" FORMAT ASK-PATH $!  S" " ASK-PATH $@ CUT-METHOD $@ ASKED-WITH ;
: PREFIX-ONE ( n -- )
    DUP CUT-AT  {: at got :}
    got -274 = IF  EXIT  THEN
    got 100 1000 WITHIN  CUT-CLOSING @ AND  at CUT-ENDED @ < 0= AND IF  EXIT  THEN
    got 200 =  at CUT-LAST @ = AND  S" Transfer-Encoding" HTTP-HEADER@ NIP 0<> AND  GOT$ S" Hello, world!" STR= AND IF  EXIT  THEN
    got 100 1000 WITHIN  WINDOWS? AND  at CUT-LINE @ = AND  GOT$ NIP 0= AND IF  EXIT  THEN
    PROBLEM  ." cut to " at .  ." bytes, " CUT-NAME $@ TYPE  ."  gave " got . WHY $@ TYPE CR ;
: HTTP-PREFIXES ( addr u addr2 u2 flag -- n )
    CUT-CLOSING !  CUT-METHOD $!  2DUP CUT-NAME $!  0 PROBLEMS !
    HTTP-BYTES  2DUP HEAD-END CUT-ENDED !  2DUP STATUS-END CUT-LINE !  SWAP FREE THROW
    DUP 1- CUT-LAST !
    0 ?DO  I PREFIX-ONE  LOOP
    PROBLEMS @ ;

T{ S" valid/content-length.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/chunked.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/trailers.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/close-delimited.http" S" GET" TRUE HTTP-PREFIXES -> 0 }T
T{ S" valid/redirect.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/redirect-relative.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/no-content.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/not-modified.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/head.http" S" HEAD" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/continue.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/early-hints.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/utf8-headers.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/repeated.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T
T{ S" valid/gzip.http" S" GET" FALSE HTTP-PREFIXES -> 0 }T

: FETCH-CASE ( addr u -- )
    2DROP  S" " S" /fuzz" SERVED-URL S" GET" HTTP-REQUEST  >R DROP FREE THROW  R> 100 1000 WITHIN 0= IF  -4271 THROW  THEN ;
CREATE HTTP-INPUT  ' FETCH-CASE , FALSE , 0 , -274 , -59 , 0 ,
: HTTP-ROUNDS-RUN ( -- )  FUZZ-SEED SEED!  FUZZ-ROUNDS 3 * 20 / 0 ?DO  I ROUNDS-RUN !  FUZZ-ROUND  LOOP ;
: HTTP-FUZZ ( -- n )
    10 MUTATIONS !  65536 TO HTTP-LIMIT  2000 TO HTTP-TIMEOUT
    S" http/valid/content-length.http http/valid/chunked.http http/valid/trailers.http http/valid/close-delimited.http http/valid/redirect.http http/valid/no-content.http http/valid/continue.http http/valid/utf8-headers.http http/valid/repeated.http http/valid/gzip.http" HTTP-INPUT >SEEDS $!
    HTTP-INPUT ['] HTTP-ROUNDS-RUN FUZZ-WITH
    6 MUTATIONS !  16777216 TO HTTP-LIMIT  100000 TO HTTP-TIMEOUT ;
T{ HTTP-FUZZ -> 0 }T

ANSWERER CLOSE-SERVER  HTTP-ANSWERER JOIN
HEARD-METHOD $FREE  HEARD-PATH $FREE  HEARD-HEADERS $FREE  HEARD-BODY $FREE  REPLY $FREE  REPLY-NAME $FREE
ASK-PATH $FREE  GOT-BODY $FREE  LOAD-NAME $FREE  CUT-NAME $FREE  CUT-METHOD $FREE  HTTP-INPUT >SEEDS $FREE

TESTING WebSocket frames from a server in a task: the corpus in untrusted/websocket/, the limits, every prefix and fuzzing

0 CREATE-SERVER VALUE FRAMER
FRAMER SERVER-PORT CONSTANT FRAMER-PORT
CREATE FRAMER-SPARE 4096 CHARS ALLOT
CREATE FRAMES-PIECE 4096 CHARS ALLOT
VARIABLE FRAMER-ACCEPT
VARIABLE FRAMER-NAME
VARIABLE FRAMES-HEARD
VARIABLE FRAMES-PATH
VARIABLE FRAMES-CUT-NAME
VARIABLE FRAMES-LOAD-NAME

: FRAMER-BYTES ( addr u -- addr2 u2 )
    S" websocket/" FRAMER-NAME $!  FRAMER-NAME $+!  FRAMER-NAME $@ UNTRUSTED R/O BIN OPEN-FILE THROW  DUP SLURP-FID  ROT CLOSE-FILE THROW ;
: FRAMER-SENT ( addr u fileid -- )  >R  OVER SWAP R> SAY  FREE THROW ;
: FRAMER-UPGRADED ( fileid -- )
    {: fid :}
    HEARD-HEADERS $@ S" Sec-WebSocket-Key: " SEARCH DROP  19 /STRING  2DUP 10 SCAN NIP -
    S" 258EAFA5-E914-47DA-95CA-C5AB0DC85B11" S" %s%s" FORMAT SHA1 >BASE64 FRAMER-ACCEPT $!
    FRAMER-ACCEPT $@ S\" HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: %s\r\n\r\n" FORMAT fid SAY ;
: FRAMER-DRAINED ( fileid -- )  BEGIN  FRAMER-SPARE 4096 2 PICK READ-FILE THROW  0=  UNTIL  DROP ;
: FRAMER-CUT ( addr u fileid -- )
    {: rest rests fid :}
    rest rests [CHAR] / SCAN {: name names :}
    rest rests names - NUMBER-OF {: cut :}
    name names DUP IF  1 /STRING  THEN  FRAMER-BYTES  OVER SWAP cut MIN fid SAY  FREE THROW ;
: FRAMER-ANSWER ( fileid -- )
    {: fid :}
    fid FRAMER-UPGRADED
    S" /corpus/" SERVED? IF  FRAMER-BYTES fid FRAMER-SENT  fid FRAMER-DRAINED EXIT  THEN  2DROP
    S" /whole/" SERVED? IF  FRAMER-BYTES fid FRAMER-SENT EXIT  THEN  2DROP
    S" /cut/" SERVED? IF  fid FRAMER-CUT EXIT  THEN  2DROP
    S" /fuzz" SERVED? IF  2DROP  CASE-BYTES CASE-LENGTH @ fid SAY EXIT  THEN  2DROP ;
: FRAMER-ONE ( fileid -- )  DUP HEARD-ASK FRAMER-ANSWER ;
: FRAMER-GUARDED ( fileid -- )  ['] FRAMER-ONE CATCH IF  DROP  THEN ;
: FRAMER-SERVING ( -- )  FRAMER ['] FRAMER-GUARDED SERVE-ON ;
TASK FRAMER-TASK  FRAMER-TASK CONSTRUCT
' FRAMER-SERVING FRAMER-TASK START-TASK

: FRAMES-URL ( addr u -- addr2 u2 )  FRAMER-PORT -ROT S" ws://localhost:%d%s" FORMAT ;
: FRAMES-READ ( fileid -- )
    {: chat :}
    BEGIN  FRAMES-PIECE 4096 chat READ-FILE THROW  DUP  WHILE
        FRAMES-PIECE SWAP FRAMES-HEARD $+!
        chat MESSAGE-END? IF  S" |" FRAMES-HEARD $+!  THEN
    REPEAT  DROP ;
: FRAMES-OPENED ( addr u -- )  S" " FRAMES-HEARD $!  FRAMES-URL OPEN-WEBSOCKET  DUP CLOSE-LATER DROP  FRAMES-READ ;
CREATE FRAMES-INPUT  ' FRAMES-OPENED , FALSE , 0 , -70 , 0 ,
: FRAMES-GOT ( addr u -- n )
    FRAMES-INPUT ACTIVE !  5000 ['] TRY-INPUT ['] TIMEOUT-EXECUTE CATCH
    DUP IF  >R 2DROP 2DROP R>  DUP ERROR$ WHY $!  THEN ;
: FRAMES-ASKED ( addr1 u1 addr2 u2 -- n )  FRAMES-PATH $!  FRAMES-PATH $+!  FRAMES-PATH $@ FRAMES-GOT ;
: FRAMES-CORPUS ( addr u -- n )  S" /corpus/" FRAMES-ASKED ;
: FRAMES-WHOLE ( addr u -- n )  S" /whole/" FRAMES-ASKED ;
: FRAMES$ ( -- addr u )  FRAMES-HEARD $@ ;

T{ S" valid/text.ws" FRAMES-CORPUS  FRAMES$ S" Hello|" STR= -> 0 TRUE }T
T{ S" valid/binary.ws" FRAMES-CORPUS  FRAMES$ S\" \x00\x01\xFE\xFF|" STR= -> 0 TRUE }T
T{ S" valid/fragments.ws" FRAMES-CORPUS  FRAMES$ S" one two three|" STR= -> 0 TRUE }T
T{ S" valid/ping-between.ws" FRAMES-CORPUS  FRAMES$ S" one two|" STR= -> 0 TRUE }T
T{ S" valid/pong.ws" FRAMES-CORPUS  FRAMES$ S" ok|" STR= -> 0 TRUE }T
T{ S" valid/empty-message.ws" FRAMES-CORPUS  FRAMES$ S" after|" STR= -> 0 TRUE }T
T{ S" valid/length-16.ws" FRAMES-CORPUS  FRAMES$ NIP -> 0 131 }T
T{ S" valid/length-64.ws" FRAMES-CORPUS  FRAMES$ S" hello|" STR= -> 0 TRUE }T
T{ S" valid/close-reason.ws" FRAMES-CORPUS  FRAMES$ S" hi|" STR= -> 0 TRUE }T
T{ S" valid/close-empty.ws" FRAMES-CORPUS  FRAMES$ S" hi|" STR= -> 0 TRUE }T
T{ S" valid/many.ws" FRAMES-CORPUS  FRAMES$ S" a|bb|ccc|" STR= -> 0 TRUE }T
T{ S" valid/no-close.ws" FRAMES-WHOLE  FRAMES$ S" bye|" STR= -> 0 TRUE }T

T{ S" limits/control-125.ws" FRAMES-CORPUS  FRAMES$ S" ok|" STR= -> 0 TRUE }T
T{ S" limits/control-126.ws" FRAMES-WHOLE  S" control frame of at most 125 bytes." SAID? -> -70 TRUE }T

T{ S" malformed/masked.ws" FRAMES-WHOLE  S" frame without reserved bits or a mask." SAID? -> -70 TRUE }T
T{ S" malformed/reserved-bits.ws" FRAMES-WHOLE  S" frame without reserved bits or a mask." SAID? -> -70 TRUE }T
T{ S" malformed/negative-length.ws" FRAMES-WHOLE  S" frame without reserved bits or a mask." SAID? -> -70 TRUE }T
T{ S" malformed/unknown-opcode.ws" FRAMES-WHOLE  S" frame with a known opcode, not 3." SAID? -> -70 TRUE }T
T{ S" malformed/unknown-control.ws" FRAMES-WHOLE  S" control frame of at most 125 bytes." SAID? -> -70 TRUE }T
T{ S" malformed/fragmented-ping.ws" FRAMES-WHOLE  S" control frame of at most 125 bytes." SAID? -> -70 TRUE }T
T{ S" malformed/continuation-first.ws" FRAMES-WHOLE  S" message's frames in order." SAID? -> -70 TRUE }T
T{ S" malformed/new-message-inside.ws" FRAMES-WHOLE  S" message's frames in order." SAID?  FRAMES$ S" one" STR= -> -70 TRUE TRUE }T
T{ S" malformed/cut-header.ws" FRAMES-WHOLE  S" frame, but the connection ended." SAID? -> -70 TRUE }T
T{ S" malformed/cut-length.ws" FRAMES-WHOLE  S" frame, but the connection ended." SAID? -> -70 TRUE }T
T{ S" malformed/cut-payload.ws" FRAMES-WHOLE  S" frame, but the connection ended." SAID?  FRAMES$ S" Hel" STR= -> -70 TRUE TRUE }T
T{ S" malformed/cut-ping.ws" FRAMES-WHOLE  S" frame, but the connection ended." SAID? -> -70 TRUE }T
T{ S" malformed/unfinished-message.ws" FRAMES-WHOLE  S" frame, but the connection ended." SAID?  FRAMES$ S" one" STR= -> -70 TRUE TRUE }T
T{ S" malformed/close-one-byte.ws" FRAMES-WHOLE  S" close frame with a 2-byte code, but it has 1 byte." SAID? -> -70 TRUE }T

: FRAMES-LENGTH ( addr u -- u2 )
    S" websocket/" FRAMES-LOAD-NAME $!  FRAMES-LOAD-NAME $+!
    FRAMES-LOAD-NAME $@ UNTRUSTED R/O BIN OPEN-FILE THROW  DUP FILE-SIZE THROW D>S  SWAP CLOSE-FILE THROW ;
: FRAMES-CUT-ONE ( n -- )
    DUP FRAMES-CUT-NAME $@ S" /cut/%d/%s" FORMAT FRAMES-PATH $!  FRAMES-PATH $@ FRAMES-GOT  {: at got :}
    got 0=  got -70 = OR  got -75 = OR IF  EXIT  THEN
    PROBLEM  ." cut to " at .  ." bytes, " FRAMES-CUT-NAME $@ TYPE  ."  gave " got . WHY $@ TYPE CR ;
: FRAMES-PREFIXES ( addr u -- n )  2DUP FRAMES-CUT-NAME $!  0 PROBLEMS !  FRAMES-LENGTH 0 ?DO  I FRAMES-CUT-ONE  LOOP  PROBLEMS @ ;

T{ S" valid/text.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/binary.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/fragments.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/ping-between.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/pong.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/empty-message.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/length-16.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/length-64.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/close-reason.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/close-empty.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/many.ws" FRAMES-PREFIXES -> 0 }T
T{ S" valid/no-close.ws" FRAMES-PREFIXES -> 0 }T
T{ S" limits/control-125.ws" FRAMES-PREFIXES -> 0 }T

: FRAMES-CASE ( addr u -- )  2DROP S" /fuzz" FRAMES-OPENED ;
CREATE FRAMES-FUZZ-INPUT  ' FRAMES-CASE , FALSE , 0 , -70 , -75 , 0 ,
: FRAMES-ROUNDS-RUN ( -- )  FUZZ-SEED SEED!  FUZZ-ROUNDS 3 * 20 / 0 ?DO  I ROUNDS-RUN !  FUZZ-ROUND  LOOP ;
: FRAMES-FUZZ ( -- n )
    S" websocket/valid/text.ws websocket/valid/binary.ws websocket/valid/fragments.ws websocket/valid/ping-between.ws websocket/valid/pong.ws websocket/valid/empty-message.ws websocket/valid/length-16.ws websocket/valid/length-64.ws websocket/valid/close-reason.ws websocket/valid/many.ws websocket/valid/no-close.ws websocket/limits/control-125.ws" FRAMES-FUZZ-INPUT >SEEDS $!
    FRAMES-FUZZ-INPUT ['] FRAMES-ROUNDS-RUN FUZZ-WITH ;
T{ FRAMES-FUZZ -> 0 }T

FRAMER CLOSE-SERVER  FRAMER-TASK JOIN
HEARD-METHOD $FREE  HEARD-PATH $FREE  HEARD-HEADERS $FREE  HEARD-BODY $FREE  FRAMER-ACCEPT $FREE  FRAMER-NAME $FREE
FRAMES-HEARD $FREE  FRAMES-PATH $FREE  FRAMES-CUT-NAME $FREE  FRAMES-LOAD-NAME $FREE  FRAMES-FUZZ-INPUT >SEEDS $FREE

TESTING HTTP-SERVE against untrusted requests: the corpus in untrusted/requests/, the limits, every prefix, fuzzing, a crowd, cancelling and leaks

: PLATFORM$ ( -- addr u )  S" PLATFORM" ENVIRONMENT? DROP ;
PLATFORM$ S" win-x86" STR= CONSTANT WIN-X86?
PLATFORM$ S" linux-" STRING-PREFIX? CONSTANT LINUX?
: FD-SEEN ( addr u -- )  2DROP 1 COUNTED +! ;
: FDS ( -- n )  0 COUNTED !  LINUX? IF  S" /proc/self/fd/*" ['] FD-SEEN GLOB  THEN  COUNTED @ ;

0 CREATE-SERVER VALUE GATEWAY
GATEWAY SERVER-PORT CONSTANT GATEWAY-PORT
VARIABLE CHECKING  TRUE CHECKING !
VARIABLE SHORTED
VARIABLE DIGESTED
VARIABLE HOLD-ENDED
0 VALUE ARRIVALS
0 VALUE GATE
CREATE LARGE-PIECE 65536 CHARS ALLOT
: LARGE-FILE ( -- )  S" large.bin" W/O BIN CREATE-FILE THROW  512 0 DO  LARGE-PIECE 65536 2 PICK WRITE-FILE THROW  LOOP  CLOSE-FILE THROW ;
SCRATCH ' LARGE-FILE FILE-SYSTEM-EXECUTE

: HOLD-OVER ( x -- )  HOLD-ENDED ! ;
: HOLD-REQUEST ( -- )  TRUE ['] HOLD-OVER EXECUTE-LATER DROP  TRUE ARRIVALS SEND  GATE RECEIVE 2DROP  S" Held" 200 RESPOND ;
: SEND-LARGE ( -- )  S" large.bin" RESPOND-FILE ;
: HEADER-CAUGHT ( addr u -- n )  ['] RESPONSE-HEADER CATCH  DUP IF  NIP NIP  THEN ;
: BROKEN-HEADERS ( -- )
    S\" X-Bird: robin\rwren" HEADER-CAUGHT  S\" X-Bird: robin\nwren" HEADER-CAUGHT  S\" X-Bird: robin\r\nX-Other: wren" HEADER-CAUGHT
    S\" X-Bird: rob\zin" HEADER-CAUGHT  S\" X-Bird: robin\r\n" HEADER-CAUGHT
    S" %d %d %d %d %d" FORMAT 200 RESPOND ;
: LENGTH-RIGHT? ( -- flag )  S" X-Length" REQUEST-HEADER@ S>N? IF  REQUEST-BODY NIP =  ELSE  DROP FALSE  THEN ;
: TEXT-CRC ( addr u -- x )  >UTF8 CRC32 ;
: DIGEST-ASKED ( -- )
    1 DIGESTED +!
    CHECKING @ IF  LENGTH-RIGHT? 0= IF  1 SHORTED +!  THEN  THEN
    REQUEST-METHOD  REQUEST-PATH TEXT-CRC  S" bird" REQUEST-QUERY TEXT-CRC  S" bird" REQUEST-FORM TEXT-CRC  S" X-Bird" REQUEST-HEADER@ TEXT-CRC  REQUEST-BODY NIP  REQUEST-BODY TEXT-CRC
    S" %s %d %d %d %d %d %d" FORMAT 200 RESPOND ;
: DIGEST-REQUEST ( -- )
    REQUEST-PATH S" /hold" STR= IF  HOLD-REQUEST EXIT  THEN
    REQUEST-PATH S" /large" STR= IF  SCRATCH ['] SEND-LARGE FILE-SYSTEM-EXECUTE EXIT  THEN
    REQUEST-PATH S" /broken-headers" STR= IF  BROKEN-HEADERS EXIT  THEN
    DIGEST-ASKED ;
: GATEWAY-RUN ( -- )  GATEWAY ['] DIGEST-REQUEST HTTP-SERVE-ON ;
TASK GATEWAY-TASK  GATEWAY-TASK CONSTRUCT
' GATEWAY-RUN GATEWAY-TASK START-TASK

VARIABLE TASK-NAME  S" DIGEST-REQUEST " TASK-NAME $!
VARIABLE WAITS-TEXT
VARIABLE RUNNING
VARIABLE WAITING
VARIABLE LISTED
VARIABLE WAITS-SEEN
: TASK-LINE ( addr u -- )
    2DUP TASK-NAME $@ STRING-PREFIX? 0= IF  2DROP EXIT  THEN
    1 LISTED +!
    2DUP S"  running" SEARCH NIP NIP IF  1 RUNNING +!  THEN
    2DUP S"  waiting" SEARCH NIP NIP IF  1 WAITING +!  THEN
    WAITS-TEXT $@ SEARCH NIP NIP IF  1 WAITS-SEEN +!  THEN ;
: TASKS-NOW ( addr u -- )
    WAITS-TEXT $!  0 RUNNING !  0 WAITING !  0 LISTED !  0 WAITS-SEEN !
    ['] .TASKS >STRING-EXECUTE  2DUP 10 ['] TASK-LINE SPLIT  DROP FREE THROW ;
: SETTLED? ( -- flag )  5000 0 DO  S" " TASKS-NOW  RUNNING @ WAITING @ OR 0= IF  UNLOOP TRUE EXIT  THEN  1 MS  LOOP  FALSE ;
: READ-IN? ( n -- flag )  5000 0 DO  S" " TASKS-NOW  RUNNING @ 0=  WAITING @ 2 PICK = AND IF  DROP UNLOOP TRUE EXIT  THEN  1 MS  LOOP  DROP FALSE ;

VARIABLE REQUEST-NAME
VARIABLE ASKED
VARIABLE WHOLE-ANSWER
VARIABLE STRIPPED
VARIABLE STRIPPED-AGAIN
VARIABLE BUILT
VARIABLE BUILT-REQUEST
VARIABLE BOUNDARY
VARIABLE FOUND
: REQUEST-BYTES ( addr u -- addr2 u2 )
    S" requests/" REQUEST-NAME $!  REQUEST-NAME $+!  REQUEST-NAME $@ UNTRUSTED R/O BIN OPEN-FILE THROW  DUP SLURP-FID  ROT CLOSE-FILE THROW ;
: GATEWAY-OPEN ( -- fileid )  S" localhost" GATEWAY-PORT OPEN-SOCKET ;
: HEARD-ALL ( fileid -- addr u )  DUP SLURP-FID  ROT CLOSE-SOCKET ;
: ASK-ALL ( addr u -- addr2 u2 )  GATEWAY-OPEN  DUP >R WRITE-SOCKET  R> HEARD-ALL ;
: STATUS-OF ( addr u -- n )  DUP 12 < IF  2DROP 0 EXIT  THEN  DROP 9 CHARS + 3 S>N? 0= IF  DROP 0  THEN ;
: ASKED-STATUS ( addr u -- n )  ASK-ALL  OVER >R  STATUS-OF  R> FREE THROW ;
: PAST ( addr u addr2 u2 -- addr3 u3 )  DUP >R SEARCH IF  R> /STRING  ELSE  RDROP CHARS + 0  THEN ;
: CUT-OUT ( addr u addr2 u2 addr3 u3 a-addr -- addr4 u4 )
    {: marker markers ending endings into :}
    S" " into $!
    BEGIN  2DUP marker markers SEARCH  WHILE
        2SWAP 2 PICK - into $+!
        ending endings PAST
    REPEAT
    2DROP into $+!  into $@ ;
: STRIP ( addr u -- addr2 u2 )
    S" HTTP/1.1 100 Continue" S\" \r\n\r\n" STRIPPED CUT-OUT
    S" Date: " S\" \n" STRIPPED-AGAIN CUT-OUT ;
: OCCURRENCES ( addr u addr2 u2 -- n )
    {: what whats :}
    0 FOUND !
    BEGIN  what whats SEARCH  WHILE  1 FOUND +!  whats /STRING  REPEAT
    2DROP FOUND @ ;
: WHOLE ( addr u -- n )
    REQUEST-BYTES  OVER >R  ASK-ALL  R> FREE THROW
    OVER >R  STRIP WHOLE-ANSWER $!  R> FREE THROW
    WHOLE-ANSWER $@ S" HTTP/1.1 200 OK" OCCURRENCES ;
: WHOLE-HAS? ( addr u -- flag )  WHOLE-ANSWER $@ 2SWAP SEARCH NIP NIP ;
: REFUSAL ( addr u -- n )  REQUEST-BYTES  OVER >R  ASKED-STATUS  R> FREE THROW ;

T{ 0 SHORTED !  0 DIGESTED !  S" valid/get.http" WHOLE  S" GET " WHOLE-HAS? -> 1 TRUE }T
T{ S" valid/post-length.http" WHOLE  S" POST " WHOLE-HAS? -> 1 TRUE }T
T{ S" valid/post-chunked.http" WHOLE -> 1 }T
T{ S" valid/form.http" WHOLE -> 1 }T
T{ S" valid/multipart.http" WHOLE -> 1 }T
T{ S" valid/pipelined.http" WHOLE -> 3 }T
T{ S" valid/http10.http" WHOLE -> 1 }T
T{ S" valid/head.http" WHOLE  S" HEAD " WHOLE-HAS? -> 1 FALSE }T
T{ S" valid/continue.http" WHOLE  S" PUT " WHOLE-HAS? -> 1 TRUE }T
T{ S" valid/absolute.http" WHOLE -> 1 }T
T{ S" valid/options-star.http" WHOLE -> 2 }T
T{ S" valid/utf8-path.http" WHOLE -> 1 }T
T{ S" valid/cleaned.http" WHOLE  S\" Location: /garden/wren?bird=wren\r\n" WHOLE-HAS? -> 0 TRUE }T
T{ S" valid/empty-lines.http" WHOLE -> 1 }T
T{ S" valid/keep-alive-10.http" WHOLE -> 2 }T
T{ SHORTED @ DIGESTED @ -> 0 17 }T

T{ 0 DIGESTED !  S" malformed/length-and-chunked.http" REFUSAL -> 400 }T
T{ S" malformed/two-lengths.http" REFUSAL -> 400 }T
T{ S" malformed/length-list.http" REFUSAL -> 400 }T
T{ S" malformed/differing-lengths.http" REFUSAL -> 400 }T
T{ S" malformed/negative-length.http" REFUSAL -> 400 }T
T{ S" malformed/plus-length.http" REFUSAL -> 400 }T
T{ S" malformed/long-length.http" REFUSAL -> 400 }T
T{ S" malformed/huge-length.http" REFUSAL -> 413 }T
T{ S" malformed/folded.http" REFUSAL -> 400 }T
T{ S" malformed/folded-tab.http" REFUSAL -> 400 }T
T{ S" malformed/bare-lf.http" REFUSAL -> 400 }T
T{ S" malformed/bare-lf-header.http" REFUSAL -> 400 }T
T{ S" malformed/bare-lf-end.http" REFUSAL -> 400 }T
T{ S" malformed/bare-cr.http" REFUSAL -> 400 }T
T{ S" malformed/nul-header.http" REFUSAL -> 400 }T
T{ S" malformed/nul-target.http" REFUSAL -> 400 }T
T{ S" malformed/escape-target.http" REFUSAL -> 400 }T
T{ S" malformed/space-before-colon.http" REFUSAL -> 400 }T
T{ S" malformed/space-before-colon-length.http" REFUSAL -> 400 }T
T{ S" malformed/space-before-header.http" REFUSAL -> 400 }T
T{ S" malformed/empty-name.http" REFUSAL -> 400 }T
T{ S" malformed/no-colon.http" REFUSAL -> 400 }T
T{ S" malformed/http09.http" REFUSAL -> 400 }T
T{ S" malformed/http09-blank.http" REFUSAL -> 400 }T
T{ S" malformed/h2-preface.http" REFUSAL -> 400 }T
T{ S" malformed/http2.http" REFUSAL -> 400 }T
T{ S" malformed/http12.http" REFUSAL -> 400 }T
T{ S" malformed/lowercase-version.http" REFUSAL -> 400 }T
T{ S" malformed/two-spaces.http" REFUSAL -> 400 }T
T{ S" malformed/trailing-space.http" REFUSAL -> 400 }T
T{ S" malformed/no-host.http" REFUSAL -> 400 }T
T{ S" malformed/percent-00.http" REFUSAL -> 400 }T
T{ S" malformed/overlong-slash.http" REFUSAL -> 400 }T
T{ S" malformed/overlong-dots.http" REFUSAL -> 400 }T
T{ S" malformed/escape-dots.http" REFUSAL -> 400 }T
T{ S" malformed/escape-deeper.http" REFUSAL -> 400 }T
T{ S" malformed/escape-encoded.http" REFUSAL -> 400 }T
T{ S" malformed/escape-encoded-dots.http" REFUSAL -> 400 }T
T{ S" malformed/backslash.http" REFUSAL -> 400 }T
T{ S" malformed/bad-percent.http" REFUSAL -> 400 }T
T{ S" malformed/cut-percent.http" REFUSAL -> 400 }T
T{ S" malformed/bad-utf8.http" REFUSAL -> 400 }T
T{ S" malformed/bad-query.http" REFUSAL -> 400 }T
T{ S" malformed/asterisk-get.http" REFUSAL -> 400 }T
T{ S" malformed/asterisk-query.http" REFUSAL -> 400 }T
T{ S" malformed/authority-form.http" REFUSAL -> 400 }T
T{ S" malformed/relative-target.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-size-letters.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-overflow.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-negative.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-hex-prefix.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-plus.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-empty-size.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-bare-lf.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-bare-lf-ending.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-long-data.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-nul-extension.http" REFUSAL -> 400 }T
T{ S" malformed/chunk-bare-cr.http" REFUSAL -> 400 }T
T{ S" malformed/trailer-no-colon.http" REFUSAL -> 400 }T
T{ S" malformed/trailer-folded.http" REFUSAL -> 400 }T
T{ S" malformed/trailer-bare-lf.http" REFUSAL -> 400 }T
T{ S" malformed/huge-chunk.http" REFUSAL -> 413 }T
T{ S" malformed/unknown-coding.http" REFUSAL -> 501 }T
T{ S" malformed/chunked-twice.http" REFUSAL -> 501 }T
T{ S" malformed/coding-space-colon.http" REFUSAL -> 400 }T
T{ S" malformed/form-bad-percent.http" REFUSAL -> 400 }T
T{ S" malformed/multipart-no-boundary.http" REFUSAL -> 400 }T
T{ S" malformed/multipart-long-boundary.http" REFUSAL -> 400 }T
T{ S" malformed/multipart-no-final.http" REFUSAL -> 400 }T
T{ S" malformed/multipart-no-name.http" REFUSAL -> 400 }T
T{ S" malformed/multipart-no-start.http" REFUSAL -> 400 }T
T{ DIGESTED @ -> 0 }T

: MORE-FILL ( n -- )  FILLER OVER >R BUILT $+! R> FREE THROW ;
: BUILT-STATUS ( -- n )  BUILT $@ ASKED-STATUS ;
: BIG-HEAD ( n -- n2 )
    S\" GET /garden HTTP/1.1\r\nHost: x\r\nX-Length: 0\r\nConnection: close\r\nX-Fill: " BUILT $!
    BUILT $@ NIP 4 + - MORE-FILL  S\" \r\n\r\n" BUILT $+!  BUILT-STATUS ;
: CHUNKED-AT ( n -- n2 )
    DUP S\" POST /readings HTTP/1.1\r\nHost: x\r\nTransfer-Encoding: chunked\r\nX-Length: %d\r\nConnection: close\r\n\r\n" FORMAT BUILT $!
    DUP 1024 / 0 ?DO  S\" 400\r\n" BUILT $+!  1024 MORE-FILL  S\" \r\n" BUILT $+!  LOOP
    1024 MOD 0 ?DO  S\" 1\r\na\r\n" BUILT $+!  LOOP
    S\" 0\r\n\r\n" BUILT $+!  BUILT-STATUS ;
: CHUNK-LINE ( n -- n2 )
    S\" POST /readings HTTP/1.1\r\nHost: x\r\nTransfer-Encoding: chunked\r\nX-Length: 4\r\nConnection: close\r\n\r\n4;e=" BUILT $!
    4 - MORE-FILL  S\" \r\nwren\r\n0\r\n\r\n" BUILT $+!  BUILT-STATUS ;
: DELIMITER ( -- )  S" --" BUILT $+!  BOUNDARY $@ BUILT $+! ;
: PART-MORE ( -- )  DELIMITER  S\" \r\nContent-Disposition: form-data; name=\"bird\"\r\n\r\nwren\r\n" BUILT $+! ;
: PARTS-END ( -- )  DELIMITER  S\" --\r\n" BUILT $+! ;
: MULTIPART-STATUS ( -- n )
    BOUNDARY $@  BUILT $@ NIP DUP
    S\" POST /photos HTTP/1.1\r\nHost: x\r\nContent-Type: multipart/form-data; boundary=%s\r\nContent-Length: %d\r\nX-Length: %d\r\nConnection: close\r\n\r\n" FORMAT BUILT-REQUEST $!
    BUILT $@ BUILT-REQUEST $+!  BUILT-REQUEST $@ ASKED-STATUS ;
: PARTS ( n -- n2 )  S" feeder" BOUNDARY $!  S" " BUILT $!  0 ?DO  PART-MORE  LOOP  PARTS-END  MULTIPART-STATUS ;
: BOUNDED ( n -- n2 )  FILLER OVER >R BOUNDARY $! R> FREE THROW  S" " BUILT $!  PART-MORE PARTS-END  MULTIPART-STATUS ;
: PART-HEAD ( n -- n2 )
    S" feeder" BOUNDARY $!
    S\" --feeder\r\nContent-Disposition: form-data; name=\"bird\"\r\nX-Fill: " BUILT $!
    BUILT $@ NIP 10 - - MORE-FILL
    S\" \r\n\r\nwren\r\n--feeder--\r\n" BUILT $+!  MULTIPART-STATUS ;

T{ 1048576 BIG-HEAD  1048577 BIG-HEAD -> 200 431 }T
T{ 4096 TO REQUEST-LIMIT  4096 CHUNKED-AT  4097 CHUNKED-AT  1048576 TO REQUEST-LIMIT -> 200 413 }T
T{ 4096 CHUNK-LINE  4097 CHUNK-LINE -> 200 400 }T
T{ 1000 PARTS  1001 PARTS -> 200 413 }T
T{ 16384 PART-HEAD  16385 PART-HEAD -> 200 413 }T
T{ 70 BOUNDED  71 BOUNDED -> 200 400 }T
T{ S\" GET /broken-headers HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" ASK-ALL  2DUP S" -275 -275 -275 -275 -275" STRING-SUFFIX? >R DROP FREE THROW R> -> TRUE }T
T{ SHORTED @ -> 0 }T

32 CONSTANT BATCH
CREATE BATCH-FIDS BATCH CELLS ALLOT
: FID# ( n -- a-addr )  CELLS BATCH-FIDS + ;
: PREFIX-SENT ( n -- fileid )  >R  GATEWAY-OPEN  ASKED $@ DROP R>  2 PICK WRITE-SOCKET ;
: REST-SENT ( fileid n -- )  ASKED $@ ROT /STRING  ROT WRITE-SOCKET ;
: ANSWER-SAME ( fileid n -- )
    >R  HEARD-ALL  OVER >R  STRIP WHOLE-ANSWER $@ COMPARE  R> FREE THROW  R> SWAP
    IF  PROBLEM ." split after " . ." bytes, " REQUEST-NAME $@ TYPE ."  answered " STRIPPED-AGAIN $@ TYPE CR  ELSE  DROP  THEN ;
: SPLIT-BATCH ( from to -- )
    {: from to :}
    to from DO  I PREFIX-SENT  I from - FID# !  LOOP
    to from - READ-IN? 0= IF  PROBLEM ." the server didn't read the prefixes from " from . ." bytes of " REQUEST-NAME $@ TYPE CR  THEN
    to from DO  I from - FID# @  I REST-SENT  LOOP
    to from DO  I from - FID# @  I ANSWER-SAME  LOOP
    SETTLED? 0= IF  PROBLEM ." connections stayed open after " REQUEST-NAME $@ TYPE CR  THEN ;
: SENTINEL ( -- )  S\" GET /sentinel HTTP/1.1\r\nHost: x\r\nX-Length: 0\r\nConnection: close\r\n\r\n" ASK-ALL DROP FREE THROW ;
: CUT-BATCH ( from to -- )
    {: from to :}
    to from DO  I PREFIX-SENT CLOSE-SOCKET  LOOP
    SENTINEL
    SETTLED? 0= IF  PROBLEM ." connections cut short stayed open, from " from . ." bytes of " REQUEST-NAME $@ TYPE CR  THEN ;
: BATCHES ( xt -- )
    {: xt :}
    ASKED $@ NIP 1  BEGIN  2DUP >  WHILE  DUP BATCH + 2 PICK MIN  TUCK xt EXECUTE  REPEAT  2DROP ;
: PREFIXES ( addr u -- n )
    0 PROBLEMS !  2DUP WHOLE DROP
    REQUEST-BYTES  2DUP ASKED $!  DROP FREE THROW
    ['] SPLIT-BATCH BATCHES  ['] CUT-BATCH BATCHES
    PROBLEMS @ ;

T{ 0 SHORTED !  S" valid/get.http" PREFIXES -> 0 }T
T{ S" valid/post-length.http" PREFIXES -> 0 }T
T{ S" valid/post-chunked.http" PREFIXES -> 0 }T
T{ S" valid/form.http" PREFIXES -> 0 }T
T{ S" valid/multipart.http" PREFIXES -> 0 }T
T{ S" valid/pipelined.http" PREFIXES -> 0 }T
T{ S" valid/http10.http" PREFIXES -> 0 }T
T{ S" valid/head.http" PREFIXES -> 0 }T
T{ S" valid/continue.http" PREFIXES -> 0 }T
T{ S" valid/absolute.http" PREFIXES -> 0 }T
T{ S" valid/options-star.http" PREFIXES -> 0 }T
T{ S" valid/utf8-path.http" PREFIXES -> 0 }T
T{ S" valid/cleaned.http" PREFIXES -> 0 }T
T{ S" valid/empty-lines.http" PREFIXES -> 0 }T
T{ S" valid/keep-alive-10.http" PREFIXES -> 0 }T
T{ SHORTED @ -> 0 }T
FDS CONSTANT FDS-WARM

CREATE TAIL 4206 CHARS ALLOT
:NONAME ( -- )  TAIL 4206 [CHAR] x FILL  S\" \r\n\r\n" TAIL SWAP CHARS MOVE  S\" \r\n" TAIL 4204 CHARS + SWAP CHARS MOVE ; EXECUTE
VARIABLE FINAL
: STATUS-AT ( addr u -- n )  9 /STRING  DUP 3 < IF  2DROP -4275 EXIT  THEN  DROP 3 S>N? 0= IF  DROP -4275  THEN ;
: ALLOWED-STATUS? ( n -- flag )  DUP 100 = OVER 200 = OR OVER 301 = OR OVER 400 = OR OVER 413 = OR OVER 431 = OR OVER 501 = OR SWAP 505 = OR ;
: JUDGED ( addr u -- n )
    0 FINAL !
    BEGIN  S" HTTP/1.1 " SEARCH  WHILE
        2DUP STATUS-AT  DUP ALLOWED-STATUS? 0= IF  NIP NIP EXIT  THEN
        100 <> IF  1 FINAL +!  THEN
        1 /STRING
    REPEAT
    2DROP  FINAL @ IF  0  ELSE  -4274  THEN ;
: FUZZ-EXCHANGE ( addr u fileid -- addr2 u2 )  >R  R@ WRITE-SOCKET  TAIL 4206 R@ WRITE-SOCKET  R> SLURP-FID ;
: ASK-FUZZ ( addr u -- )
    GATEWAY-OPEN {: fid :}
    fid ['] FUZZ-EXCHANGE CATCH  fid CLOSE-SOCKET  THROW
    OVER >R  JUDGED  R> FREE THROW  ?DUP IF  THROW  THEN ;
CREATE SERVE-INPUT  ' ASK-FUZZ , FALSE , 0 , 0 ,
: SERVE-ROUNDS-RUN ( -- )  FUZZ-SEED SEED!  FUZZ-ROUNDS 3 * 20 / 0 ?DO  I ROUNDS-RUN !  FUZZ-ROUND  LOOP ;
: SERVE-FUZZ ( -- n )
    10 MUTATIONS !  4096 TO REQUEST-LIMIT  FALSE CHECKING !
    S" requests/valid/get.http requests/valid/post-length.http requests/valid/post-chunked.http requests/valid/form.http requests/valid/multipart.http requests/valid/pipelined.http requests/valid/http10.http requests/valid/head.http requests/valid/continue.http requests/valid/absolute.http requests/valid/options-star.http requests/valid/utf8-path.http requests/valid/cleaned.http requests/valid/empty-lines.http requests/valid/keep-alive-10.http" SERVE-INPUT >SEEDS $!
    SERVE-INPUT ['] SERVE-ROUNDS-RUN FUZZ-WITH
    6 MUTATIONS !  1048576 TO REQUEST-LIMIT  TRUE CHECKING ! ;
T{ SERVE-FUZZ SETTLED? -> 0 TRUE }T

256 CONSTANT CROWDED
CREATE CROWD CROWDED CELLS ALLOT
: HOLD-ASK ( -- fileid )  GATEWAY-OPEN  S\" GET /hold HTTP/1.1\r\nHost: x\r\nConnection: close\r\n\r\n" 2 PICK WRITE-SOCKET ;
: GATHER ( -- )  CROWDED 0 DO  HOLD-ASK CROWD I CELLS + !  LOOP  CROWDED 0 DO  ARRIVALS RECEIVE 2DROP  LOOP ;
: TURNED-AWAY ( -- n )  HOLD-ASK HEARD-ALL  OVER >R STATUS-OF R> FREE THROW ;
: HELD ( -- n )
    0 FOUND !
    CROWDED 0 DO  CROWD I CELLS + @ HEARD-ALL  OVER >R  STATUS-OF 200 = IF  1 FOUND +!  THEN  R> FREE THROW  LOOP
    FOUND @ ;
: SERVED-AFTER ( -- n )  S\" GET /garden HTTP/1.1\r\nHost: x\r\nX-Length: 0\r\nConnection: close\r\n\r\n" ASKED-STATUS ;
WIN-X86? 0= [IF]
    T{ 512 CHANNEL TO ARRIVALS  0 CHANNEL TO GATE  SETTLED? -> TRUE }T
    T{ 10000 ' GATHER TIMEOUT-EXECUTE  TURNED-AWAY -> 503 }T
    T{ GATE CLOSE-CHANNEL  HELD SERVED-AFTER -> 256 200 }T
    T{ GATE FREE  ARRIVALS FREE  SETTLED? -> 0 0 TRUE }T
[THEN]

0 CREATE-SERVER VALUE STUCK
STUCK SERVER-PORT CONSTANT STUCK-PORT
CREATE STUCK-FIDS 6 CELLS ALLOT
: STUCK-REQUEST ( -- )  DIGEST-REQUEST ;
: STUCK-RUN ( -- )  STUCK ['] STUCK-REQUEST HTTP-SERVE-ON ;
TASK STUCK-TASK  STUCK-TASK CONSTRUCT
: STUCK-ASK ( addr u n -- )  >R  S" localhost" STUCK-PORT OPEN-SOCKET  DUP R> CELLS STUCK-FIDS + !  OVER IF  WRITE-SOCKET  ELSE  DROP 2DROP  THEN ;
: STUCK-ASKED ( -- )
    S" " 0 STUCK-ASK
    S\" GET /garden HTTP/1.1\r\nHost: x\r\n" 1 STUCK-ASK
    S\" POST /readings HTTP/1.1\r\nHost: x\r\nContent-Length: 100\r\n\r\nwren" 2 STUCK-ASK
    S\" POST /readings HTTP/1.1\r\nHost: x\r\nTransfer-Encoding: chunked\r\n\r\n100\r\nwren" 3 STUCK-ASK
    S\" GET /hold HTTP/1.1\r\nHost: x\r\n\r\n" 4 STUCK-ASK
    S\" GET /large HTTP/1.1\r\nHost: x\r\n\r\n" 5 STUCK-ASK ;
: STUCK? ( -- flag )
    S" waits for a request" TASKS-NOW  WAITS-SEEN @ 1 =  RUNNING @ 0= AND  LISTED @ 6 = AND
    S" waits for the rest of a request" TASKS-NOW  WAITS-SEEN @ 3 = AND
    S" waits to receive" TASKS-NOW  WAITS-SEEN @ 1 = AND
    S" waits to send an answer" TASKS-NOW  WAITS-SEEN @ 1 = AND ;
: ALL-STUCK? ( -- flag )  5000 0 DO  STUCK? IF  UNLOOP TRUE EXIT  THEN  1 MS  LOOP  FALSE ;
: DRAINED ( fileid -- )  BEGIN  DUP SPARE 4096 READ-SOCKET NIP 0=  UNTIL  DROP ;
: ENDED? ( n -- flag )
    CELLS STUCK-FIDS + @ {: fid :}
    fid 5000 ['] DRAINED ['] TIMEOUT-EXECUTE CATCH  DUP IF  NIP NIP NIP  THEN
    fid CLOSE-SOCKET  -292 <> ;
: LARGE-GONE ( -- ior )  S" large.bin" DELETE-FILE ;
: FDS-BACK? ( -- flag )  LINUX? 0= IF  TRUE EXIT  THEN  2000 0 DO  FDS FDS-WARM 1- = IF  UNLOOP TRUE EXIT  THEN  1 MS  LOOP  FALSE ;

T{ S" STUCK-REQUEST " TASK-NAME $!  0 HOLD-ENDED !  16 CHANNEL TO ARRIVALS  0 CHANNEL TO GATE -> }T
T{ ' STUCK-RUN STUCK-TASK START-TASK  STUCK-ASKED  ALL-STUCK? -> TRUE }T
T{ STUCK-TASK KILL  STUCK-TASK TASK-STATE TASK-CANCELLED =  HOLD-ENDED @ -> TRUE TRUE }T
T{ 0 ENDED? 1 ENDED? 2 ENDED? 3 ENDED? 4 ENDED? 5 ENDED? -> TRUE TRUE TRUE TRUE TRUE TRUE }T
T{ S" " TASKS-NOW  LISTED @  STUCK SERVER-PORT STUCK-PORT = -> 0 TRUE }T
T{ STUCK CLOSE-SERVER  GATE FREE  ARRIVALS FREE  S" DIGEST-REQUEST " TASK-NAME $!  SERVED-AFTER -> 0 0 200 }T

T{ GATEWAY CLOSE-SERVER  GATEWAY-TASK JOIN  GATEWAY-TASK TASK-STATE TASK-ENDED =  S" " TASKS-NOW LISTED @ -> TRUE 0 }T
T{ FDS-BACK? -> TRUE }T
T{ SCRATCH ' LARGE-GONE FILE-SYSTEM-EXECUTE -> 0 }T
TASK-NAME $FREE  WAITS-TEXT $FREE  REQUEST-NAME $FREE  ASKED $FREE  WHOLE-ANSWER $FREE  STRIPPED $FREE  STRIPPED-AGAIN $FREE
BUILT $FREE  BUILT-REQUEST $FREE  BOUNDARY $FREE  SERVE-INPUT >SEEDS $FREE
PREVIOUS

EMPTY-MEMBER DROP FREE THROW  GZIP-HEADER DROP FREE THROW  EMPTY-BLOCK DROP FREE THROW  ZEROS DROP FREE THROW  TAR-ENTRY DROP FREE THROW
SCRATCH FREE THROW
PREVIOUS PREVIOUS
UNTRUSTED-FORGET

CR .( End of untrusted input tests) CR

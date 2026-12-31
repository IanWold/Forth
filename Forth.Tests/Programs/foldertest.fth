REQUIRE tester.fth

CREATE NAMES 1000 CHARS ALLOT
VARIABLE #NAMES
CREATE HOME 256 CHARS ALLOT
VARIABLE #HOME
0 VALUE FOLDER
0 VALUE HELPED

: ADD-NAME ( addr u -- )
    #NAMES @ IF BL NAMES #NAMES @ CHARS + C! 1 #NAMES +! THEN
    TUCK NAMES #NAMES @ CHARS + SWAP CMOVE #NAMES +! ;
: GLOBBED ( addr u -- addr2 u2 )  0 #NAMES ! ['] ADD-NAME GLOB NAMES #NAMES @ ;
: LISTED ( addr u -- addr2 u2 )
    0 #NAMES ! OPEN-DIR THROW >R
    BEGIN PAD 256 R@ READ-DIR THROW WHILE PAD SWAP ADD-NAME REPEAT DROP
    R> CLOSE-DIR THROW NAMES #NAMES @ ;
: GO-HOME ( -- ior )  HOME #HOME @ SET-DIR ;
: TOUCH ( addr u -- )  S" x" 2SWAP SPIT-FILE ;
: COUNT-NAME ( n addr u -- n )  2DROP 1+ ;
: FAIL-NAME ( addr u -- )  2DROP 99 THROW ;
: DELETE-NAME ( addr u -- )  DELETE-FILE THROW ;

HOME 256 GET-DIR NIP #HOME !

TESTING MAKE-DIR FILE-EXISTS? DIR-EXISTS?

T{ S" tree/src/lib" MAKE-DIR -> 0 }T
T{ S" tree/src/lib" MAKE-DIR -> 0 }T
T{ S" tree/empty" MAKE-DIR S" tree/.git" MAKE-DIR -> 0 0 }T
T{ S" tree/a.fth" TOUCH S" tree/B.fth" TOUCH S" tree/notes.txt" TOUCH S" tree/.hidden.fth" TOUCH -> }T
T{ S" tree/.git/config.fth" TOUCH S" tree/src/main.fth" TOUCH S" tree/src/lib/util.fth" TOUCH S" tree/src/lib/readme.txt" TOUCH -> }T
T{ S" tree/a.fth" MAKE-DIR -> -266 }T
T{ S" tree/a.fth/more" MAKE-DIR -> -266 }T
T{ S" " MAKE-DIR -> -266 }T
T{ S" tree/a.fth" FILE-EXISTS? S" tree/a.fth" DIR-EXISTS? -> TRUE FALSE }T
T{ S" tree/src" FILE-EXISTS? S" tree/src" DIR-EXISTS? -> FALSE TRUE }T
T{ S" tree/missing" FILE-EXISTS? S" tree/missing" DIR-EXISTS? -> FALSE FALSE }T
T{ S" " FILE-EXISTS? S" " DIR-EXISTS? -> FALSE FALSE }T
T{ S" tree/" DIR-EXISTS? S" ." DIR-EXISTS? -> TRUE TRUE }T

TESTING OPEN-DIR READ-DIR CLOSE-DIR

T{ S" tree" LISTED S" .git .hidden.fth B.fth a.fth empty notes.txt src" STR= -> TRUE }T
T{ S" tree/src/" LISTED S" lib main.fth" STR= -> TRUE }T
T{ S" tree/empty" LISTED NIP -> 0 }T

T{ S" tree/src" OPEN-DIR SWAP TO FOLDER -> 0 }T
T{ S" tree/src/new.txt" TOUCH -> }T
T{ PAD 2 FOLDER READ-DIR -> 2 TRUE -264 }T
T{ PAD 2 S" li" STR= -> TRUE }T
T{ PAD 3 FOLDER READ-DIR -> 3 TRUE 0 }T
T{ PAD 3 S" lib" STR= -> TRUE }T
T{ PAD 256 FOLDER READ-DIR -> 8 TRUE 0 }T
T{ PAD 256 FOLDER READ-DIR -> 0 FALSE 0 }T
T{ PAD 256 FOLDER READ-DIR -> 0 FALSE 0 }T
T{ FOLDER CLOSE-DIR -> 0 }T
T{ FOLDER CLOSE-DIR -> -265 }T
T{ PAD 256 FOLDER READ-DIR -> 0 0 -264 }T
T{ S" tree/src/new.txt" DELETE-FILE -> 0 }T

T{ S" tree/missing" OPEN-DIR -> 0 -263 }T
T{ S" tree/a.fth" OPEN-DIR -> 0 -263 }T
T{ S" " OPEN-DIR -> 0 -263 }T
T{ STDIN CLOSE-DIR 12345 CLOSE-DIR -> -265 -265 }T
T{ PAD 10 STDIN READ-DIR -> 0 0 -264 }T

T{ S" tree" OPEN-DIR SWAP TO FOLDER -> 0 }T
T{ PAD 10 FOLDER READ-FILE -> 0 -70 }T
T{ FOLDER CLOSE-FILE -> -62 }T
T{ FOLDER CLOSE-DIR -> 0 }T

TESTING GET-DIR SET-DIR

T{ #HOME @ 0> -> TRUE }T
T{ PAD 1 GET-DIR -> 0 0 }T
T{ PAD 0 GET-DIR -> 0 0 }T
T{ S" tree" SET-DIR -> 0 }T
T{ PAD 256 GET-DIR + 4 - 4 S" tree" STR= -> TRUE }T
T{ PAD 256 GET-DIR NIP #HOME @ 5 + = -> TRUE }T
T{ S" a.fth" FILE-EXISTS? S" src/lib" DIR-EXISTS? -> TRUE TRUE }T
SH? [IF]  T{ S" test -f a.fth" SYSTEM $? -> 0 }T  [THEN]
T{ S" .." SET-DIR -> 0 }T
T{ PAD 256 GET-DIR HOME #HOME @ STR= -> TRUE }T
T{ S" tree/missing" SET-DIR -> -262 }T
T{ S" tree/a.fth" SET-DIR -> -262 }T
T{ S" " SET-DIR -> -262 }T
T{ PAD 256 GET-DIR HOME #HOME @ STR= -> TRUE }T

DELETES-CURRENT-DIR? [IF]
    T{ S" doomed" MAKE-DIR S" doomed" SET-DIR -> 0 0 }T
    T{ S" ../doomed" DELETE-DIR -> 0 }T
    T{ PAD 256 GET-DIR -> 0 0 }T
    T{ GO-HOME -> 0 }T
[THEN]

TESTING FILENAME-MATCH?

T{ S" abc" S" abc" FILENAME-MATCH? S" abc" S" abd" FILENAME-MATCH? -> TRUE FALSE }T
T{ S" " S" " FILENAME-MATCH? S" a" S" " FILENAME-MATCH? S" " S" a" FILENAME-MATCH? -> TRUE FALSE FALSE }T
T{ S" " S" *" FILENAME-MATCH? S" abc" S" *" FILENAME-MATCH? S" abc" S" ***" FILENAME-MATCH? -> TRUE TRUE TRUE }T
T{ S" abc" S" a*" FILENAME-MATCH? S" abc" S" *c" FILENAME-MATCH? S" abc" S" *b*" FILENAME-MATCH? S" abc" S" *d*" FILENAME-MATCH? -> TRUE TRUE TRUE FALSE }T
T{ S" abc" S" ???" FILENAME-MATCH? S" abc" S" ??" FILENAME-MATCH? S" abc" S" ????" FILENAME-MATCH? S" abc" S" a?c" FILENAME-MATCH? -> TRUE FALSE FALSE TRUE }T
T{ S" aXbXbc" S" a*bc" FILENAME-MATCH? S" mississippi" S" m*iss*ppi" FILENAME-MATCH? S" mississippi" S" m*iss*x" FILENAME-MATCH? -> TRUE TRUE FALSE }T
T{ S" ABC" S" abc" FILENAME-MATCH? S" notes.TXT" S" *.txt" FILENAME-MATCH? -> FALSE FALSE }T
T{ S" a😀c" S" a?c" FILENAME-MATCH? S" é" S" ?" FILENAME-MATCH? S" 😀😀" S" ?" FILENAME-MATCH? -> TRUE TRUE FALSE }T
T{ S" a/b" S" a*b" FILENAME-MATCH? S" .hidden" S" *" FILENAME-MATCH? -> TRUE TRUE }T

TESTING GLOB

T{ S" tree/*.fth" GLOBBED S" tree/B.fth tree/a.fth" STR= -> TRUE }T
T{ S" tree/?.fth" GLOBBED S" tree/B.fth tree/a.fth" STR= -> TRUE }T
T{ S" tree/*" GLOBBED S" tree/B.fth tree/a.fth tree/empty tree/notes.txt tree/src" STR= -> TRUE }T
T{ S" tree/.*" GLOBBED S" tree/.git tree/.hidden.fth" STR= -> TRUE }T
T{ S" tree/.git/*" GLOBBED S" tree/.git/config.fth" STR= -> TRUE }T
T{ S" tree/**/*.fth" GLOBBED S" tree/B.fth tree/a.fth tree/src/lib/util.fth tree/src/main.fth" STR= -> TRUE }T
T{ S" tree/**/**/*.fth" GLOBBED S" tree/B.fth tree/a.fth tree/src/lib/util.fth tree/src/main.fth" STR= -> TRUE }T
T{ S" tree/src/**" GLOBBED S" tree/src/lib tree/src/lib/readme.txt tree/src/lib/util.fth tree/src/main.fth" STR= -> TRUE }T
T{ S" tree/*/lib/*.txt" GLOBBED S" tree/src/lib/readme.txt" STR= -> TRUE }T
T{ S" tree/**/lib" GLOBBED S" tree/src/lib" STR= -> TRUE }T
T{ S" ./tree/*.fth" GLOBBED S" ./tree/B.fth ./tree/a.fth" STR= -> TRUE }T
T{ S" tree//src/" GLOBBED S" tree/src" STR= -> TRUE }T
T{ S" tree/missing" GLOBBED NIP S" tree/missing/*" GLOBBED NIP S" tree/a.fth/*" GLOBBED NIP -> 0 0 0 }T
T{ S" tree/*.md" GLOBBED NIP S" " GLOBBED NIP -> 0 0 }T

T{ 0 S" tree/**" ' COUNT-NAME GLOB -> 9 }T
T{ S" tree/*" ' FAIL-NAME ' GLOB CATCH NIP NIP NIP -> 99 }T
T{ S" tree/*" 0 ' GLOB CATCH NIP NIP NIP -> -256 }T

T{ S" tree/tmp" MAKE-DIR -> 0 }T
T{ S" tree/tmp/1.txt" TOUCH S" tree/tmp/2.txt" TOUCH S" tree/tmp/3.txt" TOUCH -> }T
T{ S" tree/tmp/*" ' DELETE-NAME GLOB -> }T
T{ S" tree/tmp" LISTED NIP -> 0 }T

TESTING DELETE-DIR

T{ S" tree/tmp" DELETE-DIR -> 0 }T
T{ S" tree/tmp" DELETE-DIR -> -267 }T
T{ S" tree/src" DELETE-DIR S" tree/a.fth" DELETE-DIR S" " DELETE-DIR -> -267 -267 -267 }T
T{ S" tree/src" DIR-EXISTS? S" tree/a.fth" FILE-EXISTS? -> TRUE TRUE }T

TESTING EACH-PATH PATH-FILE PATH-DIR PATH-LINK SKIP-DIR SKIP-ALL

VARIABLE WALKED
: WALK-NOTE ( kind ior -- )
    ?DUP IF  S" (" WALKED $+!  N>S WALKED $+!  S" )" WALKED $+!  THEN
    DUP PATH-DIR = IF  DROP S" / "  ELSE  PATH-LINK = IF S" @ " ELSE S"  " THEN  THEN  WALKED $+! ;
: WALK-PATH ( addr u kind ior -- n )  2SWAP WALKED $+!  WALK-NOTE 0 ;
: WALKING ( addr u -- ior addr2 u2 )  S" " WALKED $!  ['] WALK-PATH EACH-PATH  WALKED $@ ;
: TREE-PATHS ( -- addr u )  S" tree/.git/ tree/.git/config.fth tree/.hidden.fth tree/B.fth tree/a.fth tree/empty/ tree/notes.txt tree/src/ tree/src/lib/ tree/src/lib/readme.txt tree/src/lib/util.fth tree/src/main.fth " ;

T{ PATH-FILE PATH-DIR PATH-LINK SKIP-DIR SKIP-ALL -> 1 2 3 4 5 }T
T{ S" tree" WALKING TREE-PATHS STR= -> 0 TRUE }T
T{ S" tree/" WALKING TREE-PATHS STR= -> 0 TRUE }T
T{ S" tree//" WALKING TREE-PATHS STR= -> 0 TRUE }T
T{ S" ./tree/src" WALKING S" ./tree/src/lib/ ./tree/src/lib/readme.txt ./tree/src/lib/util.fth ./tree/src/main.fth " STR= -> 0 TRUE }T
T{ S" tree/empty" WALKING NIP -> 0 0 }T
T{ S" tree/src" SET-DIR -> 0 }T
T{ S" " WALKING S" lib/ lib/readme.txt lib/util.fth main.fth " STR= -> 0 TRUE }T
T{ S" ." WALKING S" lib/ lib/readme.txt lib/util.fth main.fth " STR= -> 0 TRUE }T
T{ S" ./" WALKING S" lib/ lib/readme.txt lib/util.fth main.fth " STR= -> 0 TRUE }T
T{ GO-HOME -> 0 }T
T{ HOME #HOME @ S" tree/src/lib" PATH-JOIN WALKING S" /tree/src/lib/util.fth " STRING-SUFFIX?  WALKED $@ HOME #HOME @ STRING-PREFIX? -> 0 TRUE TRUE }T
T{ S" tree/missing" WALKING NIP  S" tree/a.fth" WALKING NIP  S" tree" 0 ' EACH-PATH CATCH NIP NIP NIP -> -263 0 -263 0 -256 }T

: SKIP-SRC ( addr u kind ior -- n )  2OVER S" tree/src" STR= >R WALK-PATH DROP R> IF SKIP-DIR ELSE 0 THEN ;
: SKIP-AFTER-A ( addr u kind ior -- n )  2OVER S" tree/a.fth" STR= >R WALK-PATH DROP R> IF SKIP-DIR ELSE 0 THEN ;
: STOP-AT-B ( addr u kind ior -- n )  2OVER S" tree/B.fth" STR= >R WALK-PATH DROP R> IF SKIP-ALL ELSE 0 THEN ;
: FAIL-AT-B ( addr u kind ior -- n )  2OVER S" tree/B.fth" STR= >R WALK-PATH DROP R> IF -1234 ELSE 0 THEN ;
: THROW-AT-B ( addr u kind ior -- n )  2OVER S" tree/B.fth" STR= >R WALK-PATH DROP R> IF 99 THROW THEN 0 ;
: LEAVE-NOTHING ( addr u kind ior -- )  2DROP 2DROP ;
: SKIP-FILE ( addr u kind ior -- n )  OVER PATH-FILE = >R WALK-PATH DROP R> IF SKIP-DIR ELSE 0 THEN ;
: WALKED-WITH ( addr u xt -- ior addr2 u2 )  S" " WALKED $!  EACH-PATH  WALKED $@ ;
T{ S" tree" ' SKIP-SRC WALKED-WITH S" tree/.git/ tree/.git/config.fth tree/.hidden.fth tree/B.fth tree/a.fth tree/empty/ tree/notes.txt tree/src/ " STR= -> 0 TRUE }T
T{ S" tree" ' SKIP-AFTER-A WALKED-WITH S" tree/.git/ tree/.git/config.fth tree/.hidden.fth tree/B.fth tree/a.fth " STR= -> 0 TRUE }T
T{ S" tree" ' STOP-AT-B WALKED-WITH S" tree/.git/ tree/.git/config.fth tree/.hidden.fth tree/B.fth " STR= -> 0 TRUE }T
T{ S" tree" ' FAIL-AT-B WALKED-WITH S" tree/.git/ tree/.git/config.fth tree/.hidden.fth tree/B.fth " STR= -> -1234 TRUE }T
T{ S" " WALKED $!  S" tree" ' THROW-AT-B ' EACH-PATH CATCH NIP NIP NIP  WALKED $@ S" tree/.git/ tree/.git/config.fth tree/.hidden.fth tree/B.fth " STR= -> 99 TRUE }T
T{ S" tree" ' LEAVE-NOTHING ' EACH-PATH CATCH NIP NIP NIP -> -4 }T
T{ S" tree/src" ' SKIP-FILE WALKED-WITH S" tree/src/lib/ tree/src/lib/readme.txt tree/src/main.fth " STR= -> 0 TRUE }T

T{ S" walk/sub/deep" MAKE-DIR S" walk/kept" MAKE-DIR S" walk/locked" MAKE-DIR -> 0 0 0 }T
T{ S" walk/sub/deep/file.txt" TOUCH S" walk/sub/doomed.txt" TOUCH S" walk/locked/secret.txt" TOUCH -> }T
SH? [IF]
    T{ S" ln -s ../kept walk/sub/to-folder && ln -s doomed.txt walk/sub/to-file && ln -s nowhere walk/sub/broken && ln -s .. walk/sub/up" SYSTEM $? -> 0 }T
    T{ S" walk/sub" WALKING S" walk/sub/broken@ walk/sub/deep/ walk/sub/deep/file.txt walk/sub/doomed.txt walk/sub/to-file@ walk/sub/to-folder@ walk/sub/up@ " STR= -> 0 TRUE }T
    T{ S" walk/sub/broken" FILE-STATUS NIP  S" walk/sub/broken" FILE-EXISTS?  S" walk/sub/broken" DISK FS-STATUS -> -67 FALSE 0 -67 }T
    T{ S" walk/sub/to-file" FILE-STATUS NIP  S" walk/sub/to-folder" DISK FS-STATUS  S" walk/sub/to-folder" DIR-EXISTS? -> 0 TRUE 0 TRUE }T
    T{ S" walk/sub/to-folder" WALKING NIP  S" walk/sub/broken" WALKING NIP -> 0 0 -263 0 }T

    : DELETE-AS-WALKED ( addr u kind ior -- n )  2OVER S" walk/sub/deep" STR= IF  S" walk/sub/doomed.txt" DELETE-FILE THROW  THEN  WALK-PATH ;
    T{ S" walk/sub" ' DELETE-AS-WALKED WALKED-WITH S" walk/sub/broken@ walk/sub/deep/ walk/sub/deep/file.txt walk/sub/doomed.txt walk/sub/to-file@ walk/sub/to-folder@ walk/sub/up@ " STR= -> 0 TRUE }T
    T{ S" walk/sub/doomed.txt" FILE-EXISTS? -> FALSE }T
[THEN]

FILE-MODES? [IF]
    T{ 0 S" walk/locked" SET-FILE-MODE -> 0 }T
    S" walk/locked" DISK ' 2DROP FS-DIR 0<> [IF]
        T{ S" walk" WALKING S" walk/kept/ walk/locked(-306)/ walk/sub/ walk/sub/broken@ walk/sub/deep/ walk/sub/deep/file.txt walk/sub/to-file@ walk/sub/to-folder@ walk/sub/up@ " STR= -> 0 TRUE }T
        T{ S" walk/locked" WALKING NIP  S" walk/locked" DISK ' 2DROP FS-DIR  S" walk/locked" OPEN-DIR NIP -> -306 0 -306 -306 }T
        T{ S" walk/locked" DIR-EXISTS? S" walk/missing" OPEN-DIR NIP S" walk/kept" OPEN-DIR SWAP CLOSE-DIR -> TRUE -263 0 0 }T
        : UNLOCKED-ONLY ( addr u kind ior -- n )  DUP -306 = IF  2SWAP WALKED $+! WALK-NOTE SKIP-ALL  ELSE  WALK-PATH  THEN ;
        T{ S" walk" ' UNLOCKED-ONLY WALKED-WITH S" walk/kept/ walk/locked(-306)/ " STR= -> 0 TRUE }T
        : STOP-UNREADABLE ( addr u kind ior -- n )  DUP IF NIP NIP NIP EXIT THEN  WALK-PATH ;
        T{ S" walk" ' STOP-UNREADABLE WALKED-WITH S" walk/kept/ " STR= -> -306 TRUE }T
    [THEN]
[THEN]
T{ 448 S" walk/locked" SET-FILE-MODE S" walk" DELETE-TREE S" walk" DIR-EXISTS? -> 0 0 FALSE }T
T{ WALKED $FREE -> }T

TESTING INCLUDE AND BLOCKS AFTER SET-DIR

T{ S" 1 TO HELPED" S" tree/src/helper.fth" SPIT-FILE -> }T
T{ S" 2 TO HELPED" S" tree/src/lib/helper.fth" SPIT-FILE -> }T
T{ S\" S\" tree/src/lib\" SET-DIR THROW INCLUDE helper.fth" S" tree/src/main.fth" SPIT-FILE -> }T
T{ S" tree/src/main.fth" INCLUDED HELPED -> 1 }T
T{ PAD 256 GET-DIR + 3 - 3 S" lib" STR= -> TRUE }T
T{ S" helper.fth" INCLUDED HELPED -> 2 }T
T{ GO-HOME -> 0 }T

T{ S" tree" SET-DIR -> 0 }T
T{ 1 BLOCK DROP UPDATE SAVE-BUFFERS -> }T
T{ S" blocks.blk" FILE-EXISTS? -> FALSE }T
T{ GO-HOME -> 0 }T
T{ S" blocks.blk" FILE-EXISTS? -> TRUE }T

TESTING BASENAME DIRNAME EXTENSION PATH-JOIN

T{ S" a/b/c.txt" BASENAME S" c.txt" STR= S" a/b/c.txt" DIRNAME S" a/b/" STR= -> TRUE TRUE }T
T{ S" c.txt" BASENAME S" c.txt" STR= S" c.txt" DIRNAME NIP -> TRUE 0 }T
T{ S" /c.txt" DIRNAME S" /" STR= S" /c.txt" BASENAME S" c.txt" STR= -> TRUE TRUE }T
T{ S" a/b/" BASENAME NIP S" a/b/" DIRNAME S" a/b/" STR= -> 0 TRUE }T
T{ S" " BASENAME NIP S" " DIRNAME NIP S" " EXTENSION NIP -> 0 0 0 }T
T{ S" a/b/c.txt" OVER SWAP BASENAME DROP SWAP - S" a/b/c.txt" OVER SWAP DIRNAME DROP = -> 4 CHARS TRUE }T
SLASH-PATHS? [IF]  T{ S" a\b" BASENAME S" a\b" STR= -> TRUE }T  [THEN]
T{ S" a/b/c.txt" EXTENSION S" .txt" STR= S" x.tar.gz" EXTENSION S" .gz" STR= S" file." EXTENSION S" ." STR= -> TRUE TRUE TRUE }T
T{ S" .bashrc" EXTENSION NIP S" README" EXTENSION NIP S" a.d/file" EXTENSION NIP S" a/.hidden" EXTENSION NIP -> 0 0 0 0 }T
T{ S" a/..c" EXTENSION S" .c" STR= S" a.d/b.e" EXTENSION S" .e" STR= -> TRUE TRUE }T
T{ S" a/b.c" 2DUP EXTENSION + ROT ROT + = S" a/b" 2DUP EXTENSION DROP ROT ROT + = -> TRUE TRUE }T
T{ S" a" S" b" PATH-JOIN S" a/b" STR= S" a/" S" b/c" PATH-JOIN S" a/b/c" STR= -> TRUE TRUE }T
T{ S" a" S" /etc/hosts" PATH-JOIN S" /etc/hosts" STR= S" /" S" b" PATH-JOIN S" /b" STR= -> TRUE TRUE }T
T{ S" " S" b" PATH-JOIN S" b" STR= S" a" S" " PATH-JOIN S" a" STR= S" " S" " PATH-JOIN NIP -> TRUE TRUE 0 }T
T{ S" a" S" ../b" PATH-JOIN S" a/../b" STR= S" né" S" 😀" PATH-JOIN S" né/😀" STR= -> TRUE TRUE }T
T{ S" photos/2026/beach.jpg" 2DUP DIRNAME 2SWAP BASENAME PATH-JOIN S" photos/2026/beach.jpg" STR= -> TRUE }T

TESTING PATH-CLEAN FULL-PATH RELATIVE-PATH REAL-PATH

: CLEANS ( addr1 u1 addr2 u2 -- flag )  2SWAP PATH-CLEAN STR= ;
T{ S" abc" S" abc" CLEANS  S" abc/def" S" abc/def" CLEANS  S" a/b/c" S" a/b/c" CLEANS  S" ." S" ." CLEANS -> TRUE TRUE TRUE TRUE }T
T{ S" .." S" .." CLEANS  S" ../.." S" ../.." CLEANS  S" ../../abc" S" ../../abc" CLEANS  S" /abc" S" /abc" CLEANS  S" /" S" /" CLEANS -> TRUE TRUE TRUE TRUE TRUE }T
T{ S" " S" ." CLEANS  S" abc/" S" abc" CLEANS  S" abc/def/" S" abc/def" CLEANS  S" ./" S" ." CLEANS  S" ../" S" .." CLEANS  S" /abc/" S" /abc" CLEANS -> TRUE TRUE TRUE TRUE TRUE TRUE }T
T{ S" abc//def//ghi" S" abc/def/ghi" CLEANS  S" abc//" S" abc" CLEANS -> TRUE TRUE }T
SLASH-PATHS? [IF]  T{ S" //abc" S" /abc" CLEANS  S" ///abc" S" /abc" CLEANS  S" //abc//" S" /abc" CLEANS -> TRUE TRUE TRUE }T  [THEN]
T{ S" abc/./def" S" abc/def" CLEANS  S" /./abc/def" S" /abc/def" CLEANS  S" abc/." S" abc" CLEANS -> TRUE TRUE TRUE }T
T{ S" abc/def/ghi/../jkl" S" abc/def/jkl" CLEANS  S" abc/def/../ghi/../jkl" S" abc/jkl" CLEANS  S" abc/def/.." S" abc" CLEANS  S" abc/def/../.." S" ." CLEANS -> TRUE TRUE TRUE TRUE }T
T{ S" /abc/def/../.." S" /" CLEANS  S" abc/def/../../.." S" .." CLEANS  S" /abc/def/../../.." S" /" CLEANS  S" abc/def/../../../ghi/jkl/../../../mno" S" ../../mno" CLEANS -> TRUE TRUE TRUE TRUE }T
T{ S" abc/./../def" S" def" CLEANS  S" abc//./../def" S" def" CLEANS  S" abc/../../././../def" S" ../../def" CLEANS  S" né/😀/../x" S" né/x" CLEANS -> TRUE TRUE TRUE TRUE }T
SLASH-PATHS? [IF]  T{ S" a\b/../c" S" c" CLEANS -> TRUE }T  [THEN]

T{ S" " FULL-PATH HOME #HOME @ STR=  S" ." FULL-PATH HOME #HOME @ STR=  S" tree/../" FULL-PATH HOME #HOME @ STR= -> TRUE TRUE TRUE }T
SLASH-PATHS? [IF]
    T{ S" tree/src/../a.fth" FULL-PATH SAVE-MEM OVER FREE-LATER DROP  HOME #HOME @ S" tree/a.fth" PATH-JOIN STR= -> TRUE }T
    T{ S" /usr/local/../bin/" FULL-PATH S" /usr/bin" STR=  S" /" FULL-PATH S" /" STR=  S" //a//b/" FULL-PATH S" /a/b" STR= -> TRUE TRUE TRUE }T
[THEN]
T{ S\" a\zb" ' FULL-PATH CATCH NIP NIP -> -24 }T

: RELATIVE= ( addr1 u1 addr2 u2 addr3 u3 -- flag )  2>R RELATIVE-PATH 2R> STR= ;
T{ S" site/posts/first.md" S" site" S" posts/first.md" RELATIVE=  S" site/style.css" S" site/posts" S" ../style.css" RELATIVE= -> TRUE TRUE }T
T{ S" site" S" site" S" ." RELATIVE=  S" site/" S" site/posts/" S" .." RELATIVE=  S" site/posts" S" site/posts/drafts/old" S" ../.." RELATIVE= -> TRUE TRUE TRUE }T
T{ S" a/b" S" c/d" S" ../../a/b" RELATIVE=  S" ../x" S" y" S" ../../x" RELATIVE=  S" /usr/bin" S" /usr/local/lib" S" ../../bin" RELATIVE= -> TRUE TRUE TRUE }T
T{ S" tree/a.fth" HOME #HOME @ S" tree/a.fth" RELATIVE=  S" tree" S" " S" tree" RELATIVE= -> TRUE TRUE }T
CASE-SENSITIVE? [IF]  T{ S" Site/x" S" site" S" ../Site/x" RELATIVE= -> TRUE }T  [THEN]
T{ HOME #HOME @ S" tree/a.fth" PATH-JOIN S" tree" S" a.fth" RELATIVE= -> TRUE }T
T{ S\" a\zb" S" a" ' RELATIVE-PATH CATCH NIP NIP NIP NIP  S" a" S\" a\zb" ' RELATIVE-PATH CATCH NIP NIP NIP NIP -> -24 -24 }T

: REAL= ( addr1 u1 addr2 u2 -- flag ior )  2SWAP REAL-PATH >R STR= R> ;
: REAL-IS ( addr1 u1 addr2 u2 -- flag ior )  HOME #HOME @ 2SWAP PATH-JOIN SAVE-MEM OVER FREE-LATER DROP  REAL= ;
T{ S" real/cellar/wine" MAKE-DIR S" real/notes.txt" TOUCH -> 0 }T
SH? [IF]
    T{ S" ln -s cellar/wine real/racks && ln -s /usr real/abs && ln -s loop2 real/loop1 && ln -s loop1 real/loop2 && ln -s missing real/broken && ln -s racks real/again && ln -s ../notes.txt real/cellar/note" SYSTEM $? -> 0 }T
    T{ S" real/racks/.." S" real/cellar" REAL-IS  S" real/racks/.." PATH-CLEAN S" real" STR= -> TRUE 0 TRUE }T
    T{ S" real/racks" S" real/cellar/wine" REAL-IS  S" real/again/../.." S" real" REAL-IS  S" real/./notes.txt" S" real/notes.txt" REAL-IS -> TRUE 0 TRUE 0 TRUE 0 }T
    T{ S" real/cellar/note" S" real/notes.txt" REAL-IS  S" " S" " REAL-IS  S" real/cellar/wine/../../notes.txt" S" real/notes.txt" REAL-IS -> TRUE 0 TRUE 0 TRUE 0 }T
    T{ S" real/abs/bin" S" /usr/bin" REAL=  S" /" S" /" REAL=  S" /.." S" /" REAL= -> TRUE 0 TRUE 0 TRUE 0 }T
    T{ S" real/loop1" REAL-PATH  S" real/broken" REAL-PATH  S" real/missing" REAL-PATH  S" real/notes.txt/.." REAL-PATH -> 0 0 -67 0 0 -67 0 0 -67 0 0 -67 }T
[THEN]
T{ S\" a\zb" ' REAL-PATH CATCH NIP NIP -> -24 }T
T{ S" real" DELETE-TREE -> 0 }T

TESTING PROGRAM-PATH

T{ S" foldertest.fth" PROGRAM-PATH FILE-EXISTS? -> TRUE }T
T{ S" program-path" MAKE-DIR S" program-path" SET-DIR S" foldertest.fth" PROGRAM-PATH FILE-EXISTS? GO-HOME S" program-path" DELETE-DIR -> 0 0 TRUE 0 0 }T
T{ S" foldertest.fth" PROGRAM-PATH BASENAME S" foldertest.fth" STR= -> TRUE }T
T{ S" scripts/../foldertest.fth" PROGRAM-PATH SAVE-MEM OVER FREE-LATER DROP  S" ./foldertest.fth" PROGRAM-PATH STR= -> TRUE }T
T{ S" foldertest.fth" PROGRAM-PATH SAVE-MEM OVER FREE-LATER DROP  2DUP PROGRAM-PATH STR= -> TRUE }T
T{ S" " PROGRAM-PATH SAVE-MEM OVER FREE-LATER DROP  S" foldertest.fth" PROGRAM-PATH DIRNAME 1- STR= -> TRUE }T
T{ S\" a\zb" ' PROGRAM-PATH CATCH NIP NIP -> -24 }T

TESTING COPY-FILE FILE-MODIFIED FILE-MODE SET-FILE-MODE

: SLURPED ( addr u -- addr2 u2 )  SLURP-FILE OVER >R PAD SWAP DUP >R CMOVE R> R> FREE THROW PAD SWAP ;

T{ S" Original" S" copyme.txt" SPIT-FILE S" copyme.txt" S" copied.txt" COPY-FILE -> 0 }T
T{ S" copied.txt" SLURPED S" Original" STR= -> TRUE }T
T{ S" Newer" S" copyme.txt" SPIT-FILE S" copyme.txt" S" copied.txt" COPY-FILE S" copied.txt" SLURPED S" Newer" STR= -> 0 TRUE }T
T{ S" no-such.txt" S" copied2.txt" COPY-FILE S" copied2.txt" FILE-EXISTS? -> -283 FALSE }T
T{ S" copyme.txt" S" no-such-folder/copy.txt" COPY-FILE S" tree" S" tree-copy" COPY-FILE -> -283 -283 }T
T{ S" copyme.txt" FILE-MODIFIED SWAP NOW - ABS 10 < -> 0 TRUE }T
T{ S" tree" FILE-MODIFIED NIP S" no-such.txt" FILE-MODIFIED -> 0 0 -285 }T
FILE-MODES? [IF]
    T{ 416 S" copyme.txt" SET-FILE-MODE S" copyme.txt" FILE-MODE -> 0 416 0 }T
    T{ 493 S" copyme.txt" SET-FILE-MODE S" copyme.txt" S" mode-copy.txt" COPY-FILE S" mode-copy.txt" FILE-MODE -> 0 0 493 0 }T
    T{ -1 S" copyme.txt" SET-FILE-MODE 4096 S" copyme.txt" SET-FILE-MODE S" copyme.txt" FILE-MODE -> -287 -287 493 0 }T
    T{ 420 S" no-such.txt" SET-FILE-MODE S" no-such.txt" FILE-MODE -> -287 0 -286 }T
    T{ S" tree" FILE-MODE NIP 0 S" tree" SET-FILE-MODE 448 S" tree" SET-FILE-MODE S" tree" FILE-MODE -> 0 0 0 448 0 }T
[THEN]
SH? [IF]
    T{ S\" #!/bin/sh\necho ran" S" run.sh" SPIT-FILE 448 S" run.sh" SET-FILE-MODE -> 0 }T
    T{ S" ./run.sh" SH-GET 2DUP S\" ran\n" STR= ROT ROT DROP FREE -> TRUE 0 }T
[THEN]

TESTING DELETE-TREE TEMP-FILE TEMP-DIR

VARIABLE TEMP-PATH

T{ S" doomed/a/b" MAKE-DIR S" doomed/a/b/file.txt" TOUCH S" doomed/top.txt" TOUCH S" kept/inside" MAKE-DIR S" kept/inside/keep.txt" TOUCH -> 0 0 }T
SH? [IF]  T{ S" ln -s ../kept/inside doomed/link && ln -s kept linked" SYSTEM $? -> 0 }T  [THEN]
T{ S" doomed" DELETE-TREE S" doomed" DIR-EXISTS? S" kept/inside/keep.txt" FILE-EXISTS? -> 0 FALSE TRUE }T
T{ S" doomed" DELETE-TREE S" copyme.txt" DELETE-TREE S" copyme.txt" FILE-EXISTS? -> -284 -284 TRUE }T
SH? [IF]  T{ S" linked" DELETE-TREE S" linked" FILE-STATUS NIP S" kept/inside/keep.txt" FILE-EXISTS? -> 0 -67 TRUE }T  [THEN]
SH? [IF]
    T{ S" ln -s kept to-kept && ln -s kept/inside/keep.txt to-keep.txt && ln -s nowhere to-nowhere" SYSTEM $? -> 0 }T
    T{ S" to-kept" DELETE-FILE  S" to-keep.txt" DELETE-FILE  S" to-nowhere" DELETE-FILE -> 0 0 0 }T
    T{ S" to-kept" DELETE-FILE  S" to-keep.txt" DELETE-FILE  S" to-nowhere" DELETE-FILE  S" kept/inside/keep.txt" FILE-EXISTS? -> -64 -64 -64 TRUE }T
    T{ S" ln -s kept to-kept && ln -s nowhere to-nowhere" SYSTEM $? -> 0 }T
    T{ S" to-kept" S" moved-link" RENAME-FILE  S" to-nowhere" S" moved-nowhere" RENAME-FILE  S" to-kept" FILE-STATUS NIP  S" moved-link/inside/keep.txt" FILE-EXISTS? -> 0 0 -67 TRUE }T
    T{ S" Old" S" replaced.txt" SPIT-FILE  S" moved-link" S" replaced.txt" REPLACE-FILE  S" replaced.txt/inside/keep.txt" FILE-EXISTS?  S" moved-link" FILE-STATUS NIP -> 0 TRUE -67 }T
    T{ S" replaced.txt" DELETE-FILE  S" moved-nowhere" DELETE-FILE  S" kept/inside/keep.txt" FILE-EXISTS? -> 0 0 TRUE }T
[THEN]
SH? 0= [IF]
    T{ S" mklink /J junction kept > NUL" SYSTEM $? -> 0 }T
    T{ S" junction" DELETE-FILE  S" junction" FILE-STATUS NIP  S" kept/inside/keep.txt" FILE-EXISTS? -> 0 -67 TRUE }T
    T{ S" mklink /J junction kept > NUL" SYSTEM $? -> 0 }T
    T{ S" junction" S" moved-junction" RENAME-FILE  S" junction" FILE-STATUS NIP  S" moved-junction/inside/keep.txt" FILE-EXISTS? -> 0 -67 TRUE }T
    T{ S" moved-junction" DELETE-FILE  S" moved-junction" FILE-STATUS NIP  S" kept/inside/keep.txt" FILE-EXISTS? -> 0 -67 TRUE }T
    T{ S" mklink /J junction kept > NUL" SYSTEM $?  S" Old" S" replaced.txt" SPIT-FILE -> 0 }T
    T{ S" junction" S" replaced.txt" REPLACE-FILE  S" junction" FILE-STATUS NIP  S" replaced.txt/inside/keep.txt" FILE-EXISTS? -> 0 -67 TRUE }T
    T{ S" replaced.txt" DELETE-FILE  S" kept/inside/keep.txt" FILE-EXISTS? -> 0 TRUE }T
[THEN]
T{ S" kept" S" moved" RENAME-FILE  S" kept" S" moved" REPLACE-FILE -> -72 -307 }T
T{ TEMP-FILE TEMP-PATH $! TEMP-PATH $@ FILE-EXISTS? -> TRUE }T
FILE-MODES? [IF]  T{ TEMP-PATH $@ FILE-MODE -> 384 0 }T  [THEN]
T{ TEMP-PATH $@ SLURP-FILE SWAP FREE -> 0 0 }T
T{ TEMP-FILE 2DUP TEMP-PATH $@ STR= ROT ROT DELETE-FILE TEMP-PATH $@ DELETE-FILE -> FALSE 0 0 }T
T{ TEMP-DIR TEMP-PATH $! TEMP-PATH $@ DIR-EXISTS? -> TRUE }T
FILE-MODES? [IF]  T{ TEMP-PATH $@ FILE-MODE -> 448 0 }T  [THEN]
T{ TEMP-PATH $@ S" inner/deep" PATH-JOIN MAKE-DIR TEMP-PATH $@ S" inner/deep/file.txt" PATH-JOIN TOUCH -> 0 }T
T{ TEMP-DIR 2DUP TEMP-PATH $@ STR= ROT ROT DELETE-TREE -> FALSE 0 }T
T{ TEMP-PATH $@ DELETE-TREE TEMP-PATH $@ DIR-EXISTS? -> 0 FALSE }T
T{ TEMP-PATH $FREE -> }T

DELETES-OPEN-FILES? [IF]  S" blocks.blk" DELETE-FILE THROW  [THEN]  S" copied.txt" DELETE-FILE THROW  S" copyme.txt" DELETE-FILE THROW  S" kept" DELETE-TREE THROW  FILE-MODES? [IF]  S" mode-copy.txt" DELETE-FILE THROW  [THEN]  SH? [IF]  S" run.sh" DELETE-FILE THROW  [THEN]  S" tree" DELETE-TREE THROW

CR .( End of folder tests) CR

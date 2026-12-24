CREATE NAMES 1000 CHARS ALLOT
VARIABLE #NAMES
CREATE HOME 256 CHARS ALLOT
VARIABLE #HOME
0 VALUE FOLDER
0 VALUE HELPED

: ADD-NAME ( addr u -- )
    #NAMES @ IF BL NAMES #NAMES @ CHARS + C! 1 #NAMES +! THEN
    TUCK NAMES #NAMES @ CHARS + SWAP CMOVE #NAMES +! ;
: GLOBBED ( addr u -- addr2 u2 ) 0 #NAMES ! ['] ADD-NAME GLOB NAMES #NAMES @ ;
: LISTED ( addr u -- addr2 u2 )
    0 #NAMES ! OPEN-DIR THROW >R
    BEGIN PAD 256 R@ READ-DIR THROW WHILE PAD SWAP ADD-NAME REPEAT DROP
    R> CLOSE-DIR THROW NAMES #NAMES @ ;
: GO-HOME ( -- ior ) HOME #HOME @ SET-DIR ;
: TOUCH ( addr u -- ) S" x" 2SWAP SPIT-FILE ;
: COUNT-NAME ( n addr u -- n ) 2DROP 1+ ;
: FAIL-NAME ( addr u -- ) 2DROP 99 THROW ;
: DELETE-NAME ( addr u -- ) DELETE-FILE THROW ;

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

T{ S" tree" LISTED S" .git .hidden.fth B.fth a.fth empty notes.txt src" S= -> TRUE }T
T{ S" tree/src/" LISTED S" lib main.fth" S= -> TRUE }T
T{ S" tree/empty" LISTED NIP -> 0 }T

T{ S" tree/src" OPEN-DIR SWAP TO FOLDER -> 0 }T
T{ S" tree/src/new.txt" TOUCH -> }T
T{ PAD 2 FOLDER READ-DIR -> 2 TRUE -264 }T
T{ PAD 2 S" li" S= -> TRUE }T
T{ PAD 3 FOLDER READ-DIR -> 3 TRUE 0 }T
T{ PAD 3 S" lib" S= -> TRUE }T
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
T{ PAD 256 GET-DIR + 4 - 4 S" tree" S= -> TRUE }T
T{ PAD 256 GET-DIR NIP #HOME @ 5 + = -> TRUE }T
T{ S" a.fth" FILE-EXISTS? S" src/lib" DIR-EXISTS? -> TRUE TRUE }T
T{ S" test -f a.fth" SYSTEM $? -> 0 }T
T{ S" .." SET-DIR -> 0 }T
T{ PAD 256 GET-DIR HOME #HOME @ S= -> TRUE }T
T{ S" tree/missing" SET-DIR -> -262 }T
T{ S" tree/a.fth" SET-DIR -> -262 }T
T{ S" " SET-DIR -> -262 }T
T{ PAD 256 GET-DIR HOME #HOME @ S= -> TRUE }T

T{ S" doomed" MAKE-DIR S" doomed" SET-DIR -> 0 0 }T
T{ S" ../doomed" DELETE-DIR -> 0 }T
T{ PAD 256 GET-DIR -> 0 0 }T
T{ GO-HOME -> 0 }T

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

T{ S" tree/*.fth" GLOBBED S" tree/B.fth tree/a.fth" S= -> TRUE }T
T{ S" tree/?.fth" GLOBBED S" tree/B.fth tree/a.fth" S= -> TRUE }T
T{ S" tree/*" GLOBBED S" tree/B.fth tree/a.fth tree/empty tree/notes.txt tree/src" S= -> TRUE }T
T{ S" tree/.*" GLOBBED S" tree/.git tree/.hidden.fth" S= -> TRUE }T
T{ S" tree/.git/*" GLOBBED S" tree/.git/config.fth" S= -> TRUE }T
T{ S" tree/**/*.fth" GLOBBED S" tree/B.fth tree/a.fth tree/src/lib/util.fth tree/src/main.fth" S= -> TRUE }T
T{ S" tree/**/**/*.fth" GLOBBED S" tree/B.fth tree/a.fth tree/src/lib/util.fth tree/src/main.fth" S= -> TRUE }T
T{ S" tree/src/**" GLOBBED S" tree/src/lib tree/src/lib/readme.txt tree/src/lib/util.fth tree/src/main.fth" S= -> TRUE }T
T{ S" tree/*/lib/*.txt" GLOBBED S" tree/src/lib/readme.txt" S= -> TRUE }T
T{ S" tree/**/lib" GLOBBED S" tree/src/lib" S= -> TRUE }T
T{ S" ./tree/*.fth" GLOBBED S" ./tree/B.fth ./tree/a.fth" S= -> TRUE }T
T{ S" tree//src/" GLOBBED S" tree/src" S= -> TRUE }T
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

TESTING INCLUDE AND BLOCKS AFTER SET-DIR

T{ S" 1 TO HELPED" S" tree/src/helper.fth" SPIT-FILE -> }T
T{ S" 2 TO HELPED" S" tree/src/lib/helper.fth" SPIT-FILE -> }T
T{ S\" S\" tree/src/lib\" SET-DIR THROW INCLUDE helper.fth" S" tree/src/main.fth" SPIT-FILE -> }T
T{ S" tree/src/main.fth" INCLUDED HELPED -> 1 }T
T{ PAD 256 GET-DIR + 3 - 3 S" lib" S= -> TRUE }T
T{ S" helper.fth" INCLUDED HELPED -> 2 }T
T{ GO-HOME -> 0 }T

T{ S" tree" SET-DIR -> 0 }T
T{ 1 BLOCK DROP UPDATE SAVE-BUFFERS -> }T
T{ S" blocks.blk" FILE-EXISTS? -> FALSE }T
T{ GO-HOME -> 0 }T
T{ S" blocks.blk" FILE-EXISTS? -> TRUE }T

TESTING BASENAME DIRNAME EXTENSION PATH-JOIN

T{ S" a/b/c.txt" BASENAME S" c.txt" S= S" a/b/c.txt" DIRNAME S" a/b/" S= -> TRUE TRUE }T
T{ S" c.txt" BASENAME S" c.txt" S= S" c.txt" DIRNAME NIP -> TRUE 0 }T
T{ S" /c.txt" DIRNAME S" /" S= S" /c.txt" BASENAME S" c.txt" S= -> TRUE TRUE }T
T{ S" a/b/" BASENAME NIP S" a/b/" DIRNAME S" a/b/" S= -> 0 TRUE }T
T{ S" " BASENAME NIP S" " DIRNAME NIP S" " EXTENSION NIP -> 0 0 0 }T
T{ S" a/b/c.txt" OVER SWAP BASENAME DROP SWAP - S" a/b/c.txt" OVER SWAP DIRNAME DROP = -> 4 CHARS TRUE }T
T{ S" a\b" BASENAME S" a\b" S= -> TRUE }T
T{ S" a/b/c.txt" EXTENSION S" .txt" S= S" x.tar.gz" EXTENSION S" .gz" S= S" file." EXTENSION S" ." S= -> TRUE TRUE TRUE }T
T{ S" .bashrc" EXTENSION NIP S" README" EXTENSION NIP S" a.d/file" EXTENSION NIP S" a/.hidden" EXTENSION NIP -> 0 0 0 0 }T
T{ S" a/..c" EXTENSION S" .c" S= S" a.d/b.e" EXTENSION S" .e" S= -> TRUE TRUE }T
T{ S" a/b.c" 2DUP EXTENSION + ROT ROT + = S" a/b" 2DUP EXTENSION DROP ROT ROT + = -> TRUE TRUE }T
T{ S" a" S" b" PATH-JOIN S" a/b" S= S" a/" S" b/c" PATH-JOIN S" a/b/c" S= -> TRUE TRUE }T
T{ S" a" S" /etc/hosts" PATH-JOIN S" /etc/hosts" S= S" /" S" b" PATH-JOIN S" /b" S= -> TRUE TRUE }T
T{ S" " S" b" PATH-JOIN S" b" S= S" a" S" " PATH-JOIN S" a" S= S" " S" " PATH-JOIN NIP -> TRUE TRUE 0 }T
T{ S" a" S" ../b" PATH-JOIN S" a/../b" S= S" né" S" 😀" PATH-JOIN S" né/😀" S= -> TRUE TRUE }T
T{ S" photos/2026/beach.jpg" 2DUP DIRNAME 2SWAP BASENAME PATH-JOIN S" photos/2026/beach.jpg" S= -> TRUE }T

TESTING PROGRAM-PATH

T{ S" foldertest.fth" PROGRAM-PATH FILE-EXISTS? -> TRUE }T
T{ S" program-path" MAKE-DIR S" program-path" SET-DIR S" foldertest.fth" PROGRAM-PATH FILE-EXISTS? GO-HOME S" program-path" DELETE-DIR -> 0 0 TRUE 0 0 }T
T{ S" foldertest.fth" PROGRAM-PATH BASENAME S" foldertest.fth" S= -> TRUE }T
T{ S" scripts/../foldertest.fth" PROGRAM-PATH SAVE-MEM OVER FREE-LATER DROP  S" ./foldertest.fth" PROGRAM-PATH S= -> TRUE }T
T{ S" foldertest.fth" PROGRAM-PATH SAVE-MEM OVER FREE-LATER DROP  2DUP PROGRAM-PATH S= -> TRUE }T
T{ S" " PROGRAM-PATH SAVE-MEM OVER FREE-LATER DROP  S" foldertest.fth" PROGRAM-PATH DIRNAME 1- S= -> TRUE }T
T{ S\" a\zb" ' PROGRAM-PATH CATCH NIP NIP -> -24 }T

TESTING COPY-FILE FILE-MODIFIED FILE-MODE SET-FILE-MODE

: SLURPED ( addr u -- addr2 u2 ) SLURP-FILE OVER >R PAD SWAP DUP >R CMOVE R> R> FREE THROW PAD SWAP ;

T{ S" Original" S" copyme.txt" SPIT-FILE S" copyme.txt" S" copied.txt" COPY-FILE -> 0 }T
T{ S" copied.txt" SLURPED S" Original" S= -> TRUE }T
T{ S" Newer" S" copyme.txt" SPIT-FILE S" copyme.txt" S" copied.txt" COPY-FILE S" copied.txt" SLURPED S" Newer" S= -> 0 TRUE }T
T{ S" no-such.txt" S" copied2.txt" COPY-FILE S" copied2.txt" FILE-EXISTS? -> -283 FALSE }T
T{ S" copyme.txt" S" no-such-folder/copy.txt" COPY-FILE S" tree" S" tree-copy" COPY-FILE -> -283 -283 }T
T{ S" copyme.txt" FILE-MODIFIED SWAP NOW - ABS 10 < -> 0 TRUE }T
T{ S" tree" FILE-MODIFIED NIP S" no-such.txt" FILE-MODIFIED -> 0 0 -285 }T
T{ 416 S" copyme.txt" SET-FILE-MODE S" copyme.txt" FILE-MODE -> 0 416 0 }T
T{ 493 S" copyme.txt" SET-FILE-MODE S" copyme.txt" S" mode-copy.txt" COPY-FILE S" mode-copy.txt" FILE-MODE -> 0 0 493 0 }T
T{ -1 S" copyme.txt" SET-FILE-MODE 4096 S" copyme.txt" SET-FILE-MODE S" copyme.txt" FILE-MODE -> -287 -287 493 0 }T
T{ 420 S" no-such.txt" SET-FILE-MODE S" no-such.txt" FILE-MODE -> -287 0 -286 }T
T{ S" tree" FILE-MODE NIP 0 S" tree" SET-FILE-MODE 448 S" tree" SET-FILE-MODE S" tree" FILE-MODE -> 0 0 0 448 0 }T
T{ S\" #!/bin/sh\necho ran" S" run.sh" SPIT-FILE 448 S" run.sh" SET-FILE-MODE -> 0 }T
T{ S" ./run.sh" SH-GET 2DUP S\" ran\n" S= ROT ROT DROP FREE -> TRUE 0 }T

TESTING DELETE-TREE TEMP-FILE TEMP-DIR

VARIABLE TEMP-PATH

T{ S" doomed/a/b" MAKE-DIR S" doomed/a/b/file.txt" TOUCH S" doomed/top.txt" TOUCH S" kept/inside" MAKE-DIR S" kept/inside/keep.txt" TOUCH -> 0 0 }T
T{ S" ln -s ../kept/inside doomed/link && ln -s kept linked" SYSTEM $? -> 0 }T
T{ S" doomed" DELETE-TREE S" doomed" DIR-EXISTS? S" kept/inside/keep.txt" FILE-EXISTS? -> 0 FALSE TRUE }T
T{ S" doomed" DELETE-TREE S" copyme.txt" DELETE-TREE S" copyme.txt" FILE-EXISTS? -> -284 -284 TRUE }T
T{ S" linked" DELETE-TREE S" linked" FILE-STATUS NIP S" kept/inside/keep.txt" FILE-EXISTS? -> 0 -67 TRUE }T
T{ TEMP-FILE TEMP-PATH $! TEMP-PATH $@ FILE-EXISTS? TEMP-PATH $@ FILE-MODE -> TRUE 384 0 }T
T{ TEMP-PATH $@ SLURP-FILE SWAP FREE -> 0 0 }T
T{ TEMP-FILE 2DUP TEMP-PATH $@ S= ROT ROT DELETE-FILE TEMP-PATH $@ DELETE-FILE -> FALSE 0 0 }T
T{ TEMP-DIR TEMP-PATH $! TEMP-PATH $@ DIR-EXISTS? TEMP-PATH $@ FILE-MODE -> TRUE 448 0 }T
T{ TEMP-PATH $@ S" inner/deep" PATH-JOIN MAKE-DIR TEMP-PATH $@ S" inner/deep/file.txt" PATH-JOIN TOUCH -> 0 }T
T{ TEMP-DIR 2DUP TEMP-PATH $@ S= ROT ROT DELETE-TREE -> FALSE 0 }T
T{ TEMP-PATH $@ DELETE-TREE TEMP-PATH $@ DIR-EXISTS? -> 0 FALSE }T
T{ TEMP-PATH $FREE -> }T

CR .( End of folder tests) CR

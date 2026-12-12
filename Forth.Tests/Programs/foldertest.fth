CREATE NAMES 1000 CHARS ALLOT
VARIABLE #NAMES
CREATE HOME 256 CHARS ALLOT
VARIABLE #HOME
0 VALUE FOLDER
0 VALUE HELPED

: ADD-NAME ( addr u -- )
  #NAMES @ IF BL NAMES #NAMES @ CHARS + C! 1 #NAMES +! THEN
  TUCK NAMES #NAMES @ CHARS + SWAP CMOVE #NAMES +! ;
: GLOBBED ( addr u -- addr2 u2 ) 0 #NAMES ! ['] ADD-NAME ROT ROT GLOB NAMES #NAMES @ ;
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

TESTING FILENAME-MATCH

T{ S" abc" S" abc" FILENAME-MATCH S" abc" S" abd" FILENAME-MATCH -> TRUE FALSE }T
T{ S" " S" " FILENAME-MATCH S" a" S" " FILENAME-MATCH S" " S" a" FILENAME-MATCH -> TRUE FALSE FALSE }T
T{ S" " S" *" FILENAME-MATCH S" abc" S" *" FILENAME-MATCH S" abc" S" ***" FILENAME-MATCH -> TRUE TRUE TRUE }T
T{ S" abc" S" a*" FILENAME-MATCH S" abc" S" *c" FILENAME-MATCH S" abc" S" *b*" FILENAME-MATCH S" abc" S" *d*" FILENAME-MATCH -> TRUE TRUE TRUE FALSE }T
T{ S" abc" S" ???" FILENAME-MATCH S" abc" S" ??" FILENAME-MATCH S" abc" S" ????" FILENAME-MATCH S" abc" S" a?c" FILENAME-MATCH -> TRUE FALSE FALSE TRUE }T
T{ S" aXbXbc" S" a*bc" FILENAME-MATCH S" mississippi" S" m*iss*ppi" FILENAME-MATCH S" mississippi" S" m*iss*x" FILENAME-MATCH -> TRUE TRUE FALSE }T
T{ S" ABC" S" abc" FILENAME-MATCH S" notes.TXT" S" *.txt" FILENAME-MATCH -> FALSE FALSE }T
T{ S" a😀c" S" a?c" FILENAME-MATCH S" é" S" ?" FILENAME-MATCH S" 😀😀" S" ?" FILENAME-MATCH -> TRUE TRUE FALSE }T
T{ S" a/b" S" a*b" FILENAME-MATCH S" .hidden" S" *" FILENAME-MATCH -> TRUE TRUE }T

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

T{ 0 ' COUNT-NAME S" tree/**" GLOB -> 9 }T
T{ ' FAIL-NAME S" tree/*" ' GLOB CATCH NIP NIP NIP -> 99 }T
T{ 0 S" tree/*" ' GLOB CATCH NIP NIP NIP -> -256 }T

T{ S" tree/tmp" MAKE-DIR -> 0 }T
T{ S" tree/tmp/1.txt" TOUCH S" tree/tmp/2.txt" TOUCH S" tree/tmp/3.txt" TOUCH -> }T
T{ ' DELETE-NAME S" tree/tmp/*" GLOB -> }T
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

CR .( End of folder tests) CR

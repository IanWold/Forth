TESTING CHAR [CHAR] AND CHARACTER LITERALS

: GRIN ( -- char )  [CHAR] 😀 ;

T{ CHAR é -> 233 }T
T{ CHAR 😀 -> 128512 }T
T{ GRIN -> 128512 }T
T{ 'é' -> 233 }T
T{ '😀' -> 128512 }T

TESTING STRINGS OF EXTENDED CHARACTERS

T{ S" aé😀b" NIP -> 4 }T
T{ S" 😀b" DROP DUP C@ SWAP CHAR+ C@ -> 128512 98 }T
T{ S" 😀" S" 😀" S= -> TRUE }T
T{ S" 😀" S" 😁" COMPARE -> -1 }T
T{ S" a😀b" S" b" SEARCH ROT DROP -> 1 TRUE }T

TESTING PARSING PAST EXTENDED CHARACTERS

: 😀 42 ;

T{ 😀 -> 42 }T
T{ PARSE-NAME a😀b NIP -> 3 }T
T{ CHAR | PARSE 😀 b| NIP -> 3 }T
T{ '😀' DROP 1 >IN +! xTRUE -> TRUE }T
T{ '😀' DROP SOURCE >IN @ /STRING DROP C@ -> CHAR / }T

TESTING XC-SIZE X-SIZE XC-WIDTH X-WIDTH

T{ CHAR A XC-SIZE -> 1 CHARS }T
T{ 128512 XC-SIZE -> 1 CHARS }T
T{ S" abc" X-SIZE -> 1 CHARS }T
T{ S" 😀bc" X-SIZE -> 1 CHARS }T
T{ S" " X-SIZE -> 0 }T
T{ CHAR A XC-WIDTH -> 1 }T
T{ S" abc" X-WIDTH -> 3 }T
T{ S" " X-WIDTH -> 0 }T
T{ CHAR 中 XC-WIDTH -> 2 }T
T{ S" 中文" X-WIDTH -> 4 }T
T{ S" a中b" X-WIDTH -> 4 }T
CREATE ACCENTED  'e' , $301 ,
T{ ACCENTED 2 X-WIDTH -> 1 }T

TESTING XCHAR+ XCHAR- +X/STRING X\STRING- -TRAILING-GARBAGE

T{ PAD XCHAR+ -> PAD CHAR+ }T
T{ PAD CHAR+ XCHAR- -> PAD }T
T{ S" 😀b" +X/STRING S" b" S= -> TRUE }T
T{ S" a😀" X\STRING- S" a" S= -> TRUE }T
T{ S" a😀" -TRAILING-GARBAGE S" a😀" S= -> TRUE }T

TESTING XC@+ XC!+ XC!+? XC,

T{ S" 😀b" DROP XC@+ SWAP C@ -> 128512 98 }T
T{ 128512 PAD XC!+ -> PAD CHAR+ }T
T{ PAD C@ -> 128512 }T
T{ 233 PAD 2 XC!+? -> PAD CHAR+ 1 TRUE }T
T{ PAD C@ -> 233 }T
T{ 98 PAD 0 XC!+? -> PAD 0 FALSE }T
T{ PAD C@ -> 233 }T
T{ HERE 128512 XC, C@ -> 128512 }T

TESTING XHOLD

T{ 5 0 <# # 128512 XHOLD #> S" 😀5" S= -> TRUE }T

TESTING TEXT BEYOND THE BASIC MULTILINGUAL PLANE

: SMP-EACH ( addr u -- )  2DROP 1 PAD +! ;
VARIABLE SMP$ 0 SMP$ !

T{ S" 𐐨𐐯" UPPER S" 𐐀𐐇" S= S" 𐐀𐐇" LOWER S" 𐐨𐐯" S= S" 𐐀𐐇" CASEFOLD S" 𐐨𐐯" S= -> TRUE TRUE TRUE }T
T{ S" 𐐀😀" S" 𐐨😀" CAPSCOMPARE S" 😀" S" 😁" CAPSCOMPARE -> 0 -1 }T
T{ CHAR 𐐀 XC-CATEGORY S" Lu" S= CHAR 😀 XC-CATEGORY S" So" S= CHAR 𝟘 XC-CATEGORY S" Nd" S= -> TRUE TRUE TRUE }T
T{ S" 😀𝄞" >NFC S" 😀𝄞" S= S" 😀𝄞" >NFD S" 😀𝄞" S= -> TRUE TRUE }T
T{ S" a😀b𝄞c" 1 3 SLICE S" 😀b𝄞" S= -> TRUE }T
T{ S" 😀𝄞" >UTF8 NIP S" 😀𝄞" >UTF8 UTF8> S" 😀𝄞" S= -> 8 TRUE }T
T{ S" 😀𝄞" >UTF16 NIP S" 😀𝄞" >UTF16 UTF16> S" 😀𝄞" S= -> 8 TRUE }T
T{ S" 😀 𝄞" >URL S" %F0%9F%98%80%20%F0%9D%84%9E" S= S" %F0%9F%98%80%20%F0%9D%84%9E" URL> S" 😀 𝄞" S= -> TRUE TRUE }T
T{ S" 😀𝄞" >UTF8 >BASE64 BASE64> UTF8> S" 😀𝄞" S= -> TRUE }T
T{ S"  😀 " TRIM S" 😀" S= S" <😀>" >HTML S" &lt;😀&gt;" S= -> TRUE TRUE }T
T{ 0 PAD ! S" 😀,𝄞,𐐀" CHAR , ' SMP-EACH SPLIT PAD @ -> 3 }T
T{ S" 😀𝄞" S" [%s]" FORMAT S" [😀𝄞]" S= -> TRUE }T
T{ S" 😀𝄞" SMP$ $! S" 𐐀" SMP$ $+! SMP$ $@ S" 😀𝄞𐐀" S= SMP$ $FREE -> TRUE }T
T{ S" 😀𝄞" X-WIDTH S" 😀𝄞" S" 😀" STRING-PREFIX? -> 3 TRUE }T
T{ S\" 😀\n𝄞" S" smp.txt" SPIT-FILE S" smp.txt" SLURP-FILE 2DUP S\" 😀\n𝄞" S= -ROT DROP FREE THROW -> TRUE }T
T{ S" smp.txt" R/O OPEN-FILE THROW DUP PAD 10 ROT READ-LINE THROW ROT CLOSE-FILE THROW PAD C@ -> 1 TRUE $1F600 }T
T{ S" smp.txt" DELETE-FILE -> 0 }T

TESTING EKEY>XCHAR

T{ CHAR é EKEY>XCHAR -> CHAR é TRUE }T
T{ K-UP EKEY>XCHAR -> K-UP FALSE }T

CR .( End of extended character tests) CR

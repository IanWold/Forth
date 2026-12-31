REQUIRE tester.fth

TESTING N>S

: BAD-BASE ( xt -- n )  BASE @ >R 1 BASE ! 5 SWAP CATCH NIP R> BASE ! ;

T{ 42 N>S S" 42" STR= -> TRUE }T
T{ -42 N>S S" -42" STR= -> TRUE }T
T{ 0 N>S S" 0" STR= -> TRUE }T
T{ 255 HEX N>S DECIMAL S" FF" STR= -> TRUE }T
T{ -6 2 BASE ! N>S DECIMAL S" -110" STR= -> TRUE }T
T{ 0 INVERT 1 RSHIFT INVERT N>S S" -9223372036854775808" STR= -> TRUE }T
T{ 1 N>S SAVE-MEM OVER FREE-LATER DROP  2 N>S 2SWAP S" 1" STR= >R S" 2" STR= R> -> TRUE TRUE }T
T{ ' N>S BAD-BASE -> -24 }T

TESTING S>N?

T{ S" 42" S>N? -> 42 TRUE }T
T{ S" -42" S>N? -> -42 TRUE }T
T{ S" #-42" S>N? -> -42 TRUE }T
T{ S" $FF" S>N? -> 255 TRUE }T
T{ S" %101" S>N? -> 5 TRUE }T
T{ S" 'A'" S>N? -> 65 TRUE }T
T{ S" 'é'" S>N? -> 233 TRUE }T
T{ S" ff" S>N? -> 0 FALSE }T
T{ HEX S" ff" S>N? DECIMAL -> 255 TRUE }T
T{ S" 4x2" S>N? -> 0 FALSE }T
T{ S" " S>N? -> 0 FALSE }T
T{ S" -" S>N? -> 0 FALSE }T
T{ S"  42" S>N? -> 0 FALSE }T
T{ S" 42 " S>N? -> 0 FALSE }T
T{ S" 1.5" S>N? -> 0 FALSE }T
T{ S" 1E3" S>N? -> 0 FALSE }T
T{ S" 9223372036854775807" S>N? -> 9223372036854775807 TRUE }T
T{ S" 18446744073709551615" S>N? -> -1 TRUE }T
T{ S" 18446744073709551616" S>N? -> 0 FALSE }T
T{ -12345 N>S S>N? -> -12345 TRUE }T
T{ 1 BASE ! S" #10" S>N? DECIMAL -> 10 TRUE }T
T{ 1 BASE ! S" 10" S>N? DECIMAL -> 0 FALSE }T

TESTING STRING-PREFIX? STRING-SUFFIX?

T{ S" hello.fth" S" hello" STRING-PREFIX? -> TRUE }T
T{ S" hello.fth" S" Hello" STRING-PREFIX? -> FALSE }T
T{ S" hello.fth" S" .fth" STRING-PREFIX? -> FALSE }T
T{ S" hello" S" hello" STRING-PREFIX? -> TRUE }T
T{ S" hello" S" " STRING-PREFIX? -> TRUE }T
T{ S" " S" " STRING-PREFIX? -> TRUE }T
T{ S" he" S" hello" STRING-PREFIX? -> FALSE }T
T{ S" héllo" S" hé" STRING-PREFIX? -> TRUE }T
T{ S" hello.fth" S" .fth" STRING-SUFFIX? -> TRUE }T
T{ S" hello.fth" S" .FTH" STRING-SUFFIX? -> FALSE }T
T{ S" hello.fth" S" hello" STRING-SUFFIX? -> FALSE }T
T{ S" hello" S" hello" STRING-SUFFIX? -> TRUE }T
T{ S" hello" S" " STRING-SUFFIX? -> TRUE }T
T{ S" " S" " STRING-SUFFIX? -> TRUE }T
T{ S" lo" S" hello" STRING-SUFFIX? -> FALSE }T
T{ S" café😀" S" é😀" STRING-SUFFIX? -> TRUE }T

TESTING CAPSCOMPARE EDIT-DISTANCE

T{ S" Apple" S" APPLE" CAPSCOMPARE S" apple" S" Banana" CAPSCOMPARE S" Banana" S" apple" CAPSCOMPARE -> 0 -1 1 }T
T{ S" abc" S" ABCD" CAPSCOMPARE S" ABCD" S" abc" CAPSCOMPARE S" " S" " CAPSCOMPARE -> -1 1 0 }T
T{ S" école" S" ÉCOLE" CAPSCOMPARE S" ÿ" S" Ÿ" CAPSCOMPARE S" 😀a" S" 😀A" CAPSCOMPARE -> 0 0 0 }T
T{ S" _" S" a" CAPSCOMPARE S" [" S" a" CAPSCOMPARE -> 1 1 }T
T{ S" straße" S" STRASSE" CAPSCOMPARE S" ﬁle" S" FILE" CAPSCOMPARE S" ΣΑΣ" S" σας" CAPSCOMPARE -> 0 0 0 }T
T{ S" ſ" S" S" CAPSCOMPARE S" K" S" k" CAPSCOMPARE S" 𐐀" S" 𐐨" CAPSCOMPARE -> 0 0 0 }T
T{ S" straße" S" strasse!" CAPSCOMPARE S" strasse!" S" STRAẞE" CAPSCOMPARE -> -1 1 }T
T{ S" kitten" S" sitting" EDIT-DISTANCE S" teh" S" the" EDIT-DISTANCE S" same" S" same" EDIT-DISTANCE -> 3 1 0 }T
T{ S" " S" abc" EDIT-DISTANCE S" abc" S" " EDIT-DISTANCE S" " S" " EDIT-DISTANCE -> 3 3 0 }T
T{ S" ca" S" abc" EDIT-DISTANCE S" Cat" S" cat" EDIT-DISTANCE S" café" S" cafe" EDIT-DISTANCE -> 3 1 1 }T
T{ S" 😀😁" S" 😁😀" EDIT-DISTANCE S" flaw" S" lawn" EDIT-DISTANCE S" abcdef" S" azced" EDIT-DISTANCE -> 1 2 3 }T

TESTING TRIM

T{ S"   hello  " TRIM S" hello" STR= -> TRUE }T
T{ S" hello" TRIM S" hello" STR= -> TRUE }T
T{ S"  a b  " TRIM S" a b" STR= -> TRUE }T
T{ S"     " TRIM NIP -> 0 }T
T{ S" " TRIM NIP -> 0 }T
T{ S\" \t a \r\n" TRIM S" a" STR= -> TRUE }T
T{ S"   x " OVER >R TRIM SWAP R> - -> 1 2 CHARS }T

TESTING UPPER LOWER

T{ S" Hello, World 1" UPPER S" HELLO, WORLD 1" STR= -> TRUE }T
T{ S" Hello, World 1" LOWER S" hello, world 1" STR= -> TRUE }T
T{ S" éàœ" UPPER S" ÉÀŒ" STR= -> TRUE }T
T{ S" ÉCOLE" LOWER S" école" STR= -> TRUE }T
T{ S" 😀a" UPPER S" 😀A" STR= -> TRUE }T
T{ S" " UPPER NIP S" " LOWER NIP -> 0 0 }T
T{ S" abc" 2DUP UPPER 2DROP S" abc" STR= -> TRUE }T
T{ S" Yes" UPPER S" YES" STR= -> TRUE }T
T{ S" Straße" UPPER S" STRASSE" STR= -> TRUE }T
T{ S" ﬁﬀ" UPPER S" FIFF" STR= -> TRUE }T
T{ S" ŉ" UPPER S" ʼN" STR= -> TRUE }T
T{ S" ΐ" UPPER NIP -> 3 }T
T{ S" ΐ" UPPER DROP DUP C@ OVER CHAR+ C@ ROT 2 CHARS + C@ -> $399 $308 $301 }T
T{ S" ıſǆ" UPPER S" ISǄ" STR= -> TRUE }T
T{ S" İ" LOWER NIP -> 2 }T
T{ S" İ" LOWER DROP DUP C@ SWAP CHAR+ C@ -> CHAR i $307 }T
T{ S" ΣΑΣ" LOWER S" σασ" STR= -> TRUE }T
T{ S" ẞǄ" LOWER S" ßǆ" STR= -> TRUE }T
CREATE NOT-LETTERS -1 , $D800 , $110000 ,
T{ NOT-LETTERS 3 UPPER NOT-LETTERS 3 STR= -> TRUE }T
T{ NOT-LETTERS 3 LOWER NOT-LETTERS 3 STR= -> TRUE }T
T{ 0 -1 ' UPPER CATCH NIP NIP -> -9 }T
T{ ' LOWER CATCH -> -4 }T

TESTING CASEFOLD

T{ S" Grün" CASEFOLD S" grün" STR= -> TRUE }T
T{ S" Straße" CASEFOLD S" strasse" STR= -> TRUE }T
T{ S" STRASSE" CASEFOLD S" strasse" STR= -> TRUE }T
T{ S" ΣΑΣ" CASEFOLD S" σασ" STR= -> TRUE }T
T{ S" ς" CASEFOLD S" σ" STR= -> TRUE }T
T{ S" ﬁ" CASEFOLD S" fi" STR= -> TRUE }T
T{ S" ſK" CASEFOLD S" sk" STR= -> TRUE }T
T{ S" İ" CASEFOLD NIP -> 2 }T
T{ S" ꭰ" CASEFOLD DROP C@ -> $13A0 }T
T{ S" ᏸ" CASEFOLD DROP C@ -> $13F0 }T
T{ S" " CASEFOLD NIP -> 0 }T
T{ NOT-LETTERS 3 CASEFOLD NOT-LETTERS 3 STR= -> TRUE }T
T{ S" Straße" CASEFOLD SAVE-MEM OVER FREE-LATER DROP  S" STRASSE" CASEFOLD STR= -> TRUE }T
T{ 0 -1 ' CASEFOLD CATCH NIP NIP -> -9 }T
T{ ' CASEFOLD CATCH -> -4 }T

TESTING XC-CATEGORY

: CATEGORY? ( xchar addr u -- flag )  ROT XC-CATEGORY STR= ;

T{ CHAR A S" Lu" CATEGORY? CHAR a S" Ll" CATEGORY? CHAR ǅ S" Lt" CATEGORY? CHAR ʰ S" Lm" CATEGORY? CHAR 字 S" Lo" CATEGORY? -> TRUE TRUE TRUE TRUE TRUE }T
T{ $301 S" Mn" CATEGORY? $903 S" Mc" CATEGORY? $20DD S" Me" CATEGORY? -> TRUE TRUE TRUE }T
T{ CHAR 7 S" Nd" CATEGORY? CHAR Ⅻ S" Nl" CATEGORY? CHAR ½ S" No" CATEGORY? -> TRUE TRUE TRUE }T
T{ BL S" Zs" CATEGORY? $2028 S" Zl" CATEGORY? $2029 S" Zp" CATEGORY? -> TRUE TRUE TRUE }T
T{ 0 S" Cc" CATEGORY? $200B S" Cf" CATEGORY? $D800 S" Cs" CATEGORY? $E000 S" Co" CATEGORY? $378 S" Cn" CATEGORY? -> TRUE TRUE TRUE TRUE TRUE }T
T{ CHAR _ S" Pc" CATEGORY? CHAR - S" Pd" CATEGORY? CHAR ( S" Ps" CATEGORY? CHAR ) S" Pe" CATEGORY? -> TRUE TRUE TRUE TRUE }T
T{ CHAR « S" Pi" CATEGORY? CHAR » S" Pf" CATEGORY? CHAR ! S" Po" CATEGORY? -> TRUE TRUE TRUE }T
T{ CHAR + S" Sm" CATEGORY? CHAR $ S" Sc" CATEGORY? CHAR ^ S" Sk" CATEGORY? CHAR © S" So" CATEGORY? -> TRUE TRUE TRUE TRUE }T
T{ CHAR 😀 S" So" CATEGORY? CHAR 𝐀 S" Lu" CATEGORY? $E0001 S" Cf" CATEGORY? $10FFFF S" Cn" CATEGORY? -> TRUE TRUE TRUE TRUE }T
T{ -1 S" Cn" CATEGORY? $110000 S" Cn" CATEGORY? $100000041 S" Cn" CATEGORY? -> TRUE TRUE TRUE }T
T{ ' XC-CATEGORY CATCH -> -4 }T

TESTING >NFC >NFD

CREATE E-ACUTE CHAR e , $301 ,
CREATE BELOW-THEN-ABOVE CHAR e , $323 , $302 ,
CREATE ABOVE-THEN-BELOW CHAR e , $302 , $323 ,
CREATE TWICE CHAR e , $301 , $301 ,
CREATE HANGUL $1100 , $1161 , $11A8 ,
CREATE KAITHI $11099 , $110BA ,
CREATE EXPECTED 8 CHARS ALLOT
: CODES ( x1 ... xn n -- addr n )  DUP >R  BEGIN DUP WHILE  1- TUCK CHARS EXPECTED + !  REPEAT DROP EXPECTED R> ;
: CODES= ( addr1 u1 x1 ... xn n -- flag )  CODES STR= ;

T{ E-ACUTE 2 >NFC $E9 1 CODES= -> TRUE }T
T{ S" é" >NFD CHAR e $301 2 CODES= -> TRUE }T
T{ S" é" >NFC $E9 1 CODES= -> TRUE }T
T{ BELOW-THEN-ABOVE 3 >NFC $1EC7 1 CODES= -> TRUE }T
T{ ABOVE-THEN-BELOW 3 >NFC $1EC7 1 CODES= -> TRUE }T
T{ ABOVE-THEN-BELOW 3 >NFD CHAR e $323 $302 3 CODES= -> TRUE }T
T{ S" ệ" >NFD CHAR e $323 $302 3 CODES= -> TRUE }T
T{ TWICE 3 >NFC $E9 $301 2 CODES= -> TRUE }T
T{ S" 한" >NFD $1112 $1161 $11AB 3 CODES= -> TRUE }T
T{ S" 한" >NFD >NFC S" 한" STR= -> TRUE }T
T{ HANGUL 3 >NFC $AC01 1 CODES= -> TRUE }T
T{ HANGUL 2 >NFC $AC00 1 CODES= -> TRUE }T
T{ $212B PAD ! PAD 1 >NFC $C5 1 CODES= -> TRUE }T
T{ $2126 PAD ! PAD 1 >NFD $3A9 1 CODES= -> TRUE }T
T{ $958 PAD ! PAD 1 >NFC $915 $93C 2 CODES= -> TRUE }T
T{ $1D15E PAD ! PAD 1 >NFC $1D157 $1D165 2 CODES= -> TRUE }T
T{ KAITHI 2 >NFC $1109A 1 CODES= -> TRUE }T
T{ $1109A PAD ! PAD 1 >NFD $11099 $110BA 2 CODES= -> TRUE }T
T{ S" plain text" >NFC S" plain text" STR= S" plain text" >NFD S" plain text" STR= -> TRUE TRUE }T
T{ S" " >NFC NIP S" " >NFD NIP -> 0 0 }T
T{ NOT-LETTERS 3 >NFC NOT-LETTERS 3 STR= NOT-LETTERS 3 >NFD NOT-LETTERS 3 STR= -> TRUE TRUE }T
T{ $301 PAD ! CHAR a PAD CELL+ ! PAD 2 >NFC $301 CHAR a 2 CODES= -> TRUE }T
T{ 0 -1 ' >NFC CATCH NIP NIP -> -9 }T
T{ ' >NFD CATCH -> -4 }T

TESTING LETTER? UPPER? LOWER? SPACE?

T{ CHAR a LETTER? CHAR é LETTER? CHAR 字 LETTER? CHAR ǅ LETTER? CHAR ʰ LETTER? CHAR 𝐀 LETTER? -> TRUE TRUE TRUE TRUE TRUE TRUE }T
T{ CHAR 7 LETTER? BL LETTER? CHAR _ LETTER? CHAR 😀 LETTER? -> FALSE FALSE FALSE FALSE }T
T{ -1 LETTER? $D800 LETTER? $110000 LETTER? $100000041 LETTER? -> FALSE FALSE FALSE FALSE }T
T{ CHAR A UPPER? CHAR É UPPER? CHAR Σ UPPER? CHAR 𝐀 UPPER? -> TRUE TRUE TRUE TRUE }T
T{ CHAR a UPPER? CHAR 字 UPPER? CHAR ǅ UPPER? CHAR 1 UPPER? $100000041 UPPER? -> FALSE FALSE FALSE FALSE FALSE }T
T{ CHAR a LOWER? CHAR ß LOWER? CHAR é LOWER? -> TRUE TRUE TRUE }T
T{ CHAR A LOWER? CHAR 字 LOWER? CHAR ǅ LOWER? CHAR 1 LOWER? -1 LOWER? -> FALSE FALSE FALSE FALSE FALSE }T
T{ BL SPACE? 9 SPACE? 10 SPACE? 11 SPACE? 12 SPACE? 13 SPACE? -> TRUE TRUE TRUE TRUE TRUE TRUE }T
T{ $85 SPACE? $A0 SPACE? $1680 SPACE? $2000 SPACE? $200A SPACE? $2028 SPACE? $2029 SPACE? $202F SPACE? $205F SPACE? $3000 SPACE? -> TRUE TRUE TRUE TRUE TRUE TRUE TRUE TRUE TRUE TRUE }T
T{ CHAR x SPACE? 0 SPACE? $1C SPACE? $200B SPACE? $FEFF SPACE? $100000020 SPACE? -> FALSE FALSE FALSE FALSE FALSE FALSE }T
T{ ' LETTER? CATCH -> -4 }T

TESTING DIGIT?

T{ CHAR 0 DIGIT? CHAR 9 DIGIT? -> 0 TRUE 9 TRUE }T
T{ CHAR A DIGIT? CHAR / DIGIT? CHAR : DIGIT? CHAR ٣ DIGIT? -1 DIGIT? $100000031 DIGIT? -> FALSE FALSE FALSE FALSE FALSE FALSE }T
T{ HEX CHAR a DIGIT? CHAR F DIGIT? CHAR g DIGIT? DECIMAL -> 10 TRUE 15 TRUE FALSE }T
T{ 36 BASE ! CHAR Z DIGIT? CHAR z DIGIT? CHAR @ DIGIT? CHAR [ DIGIT? CHAR ` DIGIT? CHAR { DIGIT? DECIMAL -> 35 TRUE 35 TRUE FALSE FALSE FALSE FALSE }T
T{ 2 BASE ! CHAR 1 DIGIT? CHAR 2 DIGIT? DECIMAL -> 1 TRUE FALSE }T
T{ CHAR 0 1 BASE ! ' DIGIT? CATCH NIP DECIMAL -> -24 }T
T{ CHAR 0 37 BASE ! ' DIGIT? CATCH NIP DECIMAL -> -24 }T
T{ ' DIGIT? CATCH -> -4 }T

TESTING SPLIT

VARIABLE JOINED
: ADD-PIECE ( addr u -- )  S" [" JOINED $+! JOINED $+! S" ]" JOINED $+! ;
: SPLITTED ( addr u char -- addr2 u2 )  JOINED $FREE ['] ADD-PIECE SPLIT JOINED $@ ;
: COUNT-PIECE ( n1 addr u -- n2 )  2DROP 1+ ;
: STOP-AT-B ( addr u -- )  S" b" STR= IF 7 THROW THEN ;

T{ S" a,b,c" ',' SPLITTED S" [a][b][c]" STR= -> TRUE }T
T{ S" a,,b" ',' SPLITTED S" [a][][b]" STR= -> TRUE }T
T{ S" ,a," ',' SPLITTED S" [][a][]" STR= -> TRUE }T
T{ S" " ',' SPLITTED S" []" STR= -> TRUE }T
T{ S" abc" ',' SPLITTED S" [abc]" STR= -> TRUE }T
T{ S" a b" BL SPLITTED S" [a][b]" STR= -> TRUE }T
T{ S" 1😀2😀3" '😀' SPLITTED S" [1][2][3]" STR= -> TRUE }T
T{ 0 S" the cat sat" BL ' COUNT-PIECE SPLIT -> 3 }T
T{ S" ab,cd" OVER >R ',' ' DROP SPLIT R@ - SWAP R> - -> 3 CHARS 0 }T
T{ S" a,b,c" ',' ' STOP-AT-B ' SPLIT CATCH NIP NIP NIP NIP -> 7 }T
T{ S" a" BL 0 ' SPLIT CATCH NIP NIP NIP NIP -> -256 }T
T{ JOINED $FREE -> }T

TESTING SCAN SKIP

T{ S" key=value" '=' SCAN S" =value" STR= -> TRUE }T
T{ S" key=value" OVER >R '=' SCAN DROP R> - -> 3 CHARS }T
T{ S" no equals" '=' SCAN NIP -> 0 }T
T{ S" no equals" 2DUP CHARS + >R '=' SCAN DROP R> = -> TRUE }T
T{ S" =x" '=' SCAN S" =x" STR= -> TRUE }T
T{ S" " '=' SCAN NIP -> 0 }T
T{ S" a😀b😀" '😀' SCAN NIP -> 3 }T
T{ S"    indented" BL SKIP S" indented" STR= -> TRUE }T
T{ S" 007" '0' SKIP S" 7" STR= -> TRUE }T
T{ S" 000" 2DUP CHARS + >R '0' SKIP SWAP R> = -> 0 TRUE }T
T{ S" abc" 'x' SKIP S" abc" STR= -> TRUE }T
T{ S" " 'x' SKIP NIP -> 0 }T
T{ S" 😀😀a" '😀' SKIP S" a" STR= -> TRUE }T
T{ S" a" ' SCAN CATCH NIP NIP -> -4 }T
T{ 0 -1 'a' ' SKIP CATCH NIP NIP NIP -> -9 }T

TESTING FORMAT

: FORMAT-PI ( -- addr u )  PRECISION 3 SET-PRECISION 3.14159E0 S" %g" FORMAT ROT SET-PRECISION ;

T{ 3 10 S" %d of %d done" FORMAT S" 3 of 10 done" STR= -> TRUE }T
T{ S" plain" FORMAT S" plain" STR= -> TRUE }T
T{ S" " FORMAT NIP -> 0 }T
T{ -5 S" %d" FORMAT S" -5" STR= -> TRUE }T
T{ 255 S" %x" FORMAT S" ff" STR= -> TRUE }T
T{ 255 S" %X" FORMAT S" FF" STR= -> TRUE }T
T{ -1 S" %x" FORMAT S" ffffffffffffffff" STR= -> TRUE }T
T{ 255 HEX S" %d" FORMAT DECIMAL S" 255" STR= -> TRUE }T
T{ S" Ada" S" Hi, %s!" FORMAT S" Hi, Ada!" STR= -> TRUE }T
T{ S" Ada" 36 S" %s is %d" FORMAT S" Ada is 36" STR= -> TRUE }T
T{ 1 2 3 S" %d%d%d" FORMAT S" 123" STR= -> TRUE }T
T{ 1.5E0 S" %g" FORMAT S" 1.5" STR= -> TRUE }T
T{ 0.1E 0.2E F+ S" %r" FORMAT S" 0.30000000000000004" STR= -> TRUE }T
T{ 1E 100E -0E S" %r %r %r" FORMAT S" 1 100 -0" STR= -> TRUE }T
T{ 1E15 1E16 1E-4 1E-5 S" %r %r %r %r" FORMAT S" 1000000000000000 10000000000000000 0.0001 1E-05" STR= -> TRUE }T
T{ 1E 0E F/ FDUP FNEGATE 0E 0E F/ S" %r %r %r" FORMAT S" Infinity -Infinity NaN" STR= -> TRUE }T
T{ -1.5E 1.5E S" [%07r] [%-6r]" FORMAT S" [-0001.5] [1.5   ]" STR= -> TRUE }T
T{ 1E 0E F/ S" [%010r]" FORMAT S" [  Infinity]" STR= -> TRUE }T
: READS-BACK? ( F: r -- ) ( -- flag )  FDUP S" %r" FORMAT >FLOAT IF F= ELSE FDROP FALSE THEN ;
T{ 1.7976931348623157E308 READS-BACK? 5E-324 READS-BACK? 1E 3E F/ READS-BACK? -> TRUE TRUE TRUE }T
: SHOW-HEX ( F: r -- ) ( -- addr u )  PRECISION 2 SET-PRECISION HEX S" %r" FORMAT DECIMAL ROT SET-PRECISION ;
T{ 123.456E SHOW-HEX S" 123.456" STR= -> TRUE }T
T{ 1.5E S" %.2r" ' FORMAT CATCH NIP NIP FDROP -> -24 }T
T{ S" %r" ' FORMAT CATCH NIP NIP -> -45 }T
T{ 1.5E0 2.25E0 S" %g %g" FORMAT S" 1.5 2.25" STR= -> TRUE }T
T{ 7 1.5E0 S" %d %g" FORMAT S" 7 1.5" STR= -> TRUE }T
T{ FORMAT-PI S" 3.14" STR= -> TRUE }T
T{ S" 100%%" FORMAT S" 100%" STR= -> TRUE }T
T{ S" é" S" à%sà" FORMAT S" àéà" STR= -> TRUE }T
T{ 99 1 S" %d" FORMAT 2DROP -> 99 }T
T{ S" %y" ' FORMAT CATCH NIP NIP -> -24 }T
T{ S" 50%" ' FORMAT CATCH NIP NIP -> -24 }T
T{ S" %5" ' FORMAT CATCH NIP NIP -> -24 }T
T{ S" %-.2" ' FORMAT CATCH NIP NIP -> -24 }T
T{ 1 S" %99999999999d" ' FORMAT CATCH NIP NIP NIP -> -24 }T
T{ S" %d" ' FORMAT CATCH NIP NIP -> -4 }T
T{ S" %f" ' FORMAT CATCH NIP NIP -> -45 }T
T{ 0 -1 S" %s" ' FORMAT CATCH >R 2DROP 2DROP R> -> -9 }T

TESTING FORMAT widths and flags

T{ 42 S" [%5d]" FORMAT S" [   42]" STR= -> TRUE }T
T{ 42 S" [%-5d]" FORMAT S" [42   ]" STR= -> TRUE }T
T{ 42 S" [%05d]" FORMAT S" [00042]" STR= -> TRUE }T
T{ -42 S" [%05d]" FORMAT S" [-0042]" STR= -> TRUE }T
T{ -42 S" [%-05d]" FORMAT S" [-42  ]" STR= -> TRUE }T
T{ 12345 S" [%3d]" FORMAT S" [12345]" STR= -> TRUE }T
T{ -9223372036854775808 S" %d" FORMAT S" -9223372036854775808" STR= -> TRUE }T
T{ 7 S" [%.3d]" FORMAT S" [007]" STR= -> TRUE }T
T{ 7 S" [%05.3d]" FORMAT S" [  007]" STR= -> TRUE }T
T{ 255 S" %08x" FORMAT S" 000000ff" STR= -> TRUE }T
T{ 255 S" %-6X|" FORMAT S" FF    |" STR= -> TRUE }T
T{ 5 8 S" %b %o" FORMAT S" 101 10" STR= -> TRUE }T
T{ 5 S" %08b" FORMAT S" 00000101" STR= -> TRUE }T
T{ -1 S" %o" FORMAT S" 1777777777777777777777" STR= -> TRUE }T
T{ S" %5%" FORMAT S" %" STR= -> TRUE }T

TESTING FORMAT characters and strings

T{ 'A' 'A' 'A' S" [%c][%3c][%-3c]" FORMAT S" [A][  A][A  ]" STR= -> TRUE }T
T{ 'A' S" [%03c]" FORMAT S" [  A]" STR= -> TRUE }T
T{ CHAR 中 S" [%3c]" FORMAT S" [ 中]" STR= -> TRUE }T
T{ -1 S" %c" FORMAT S" �" STR= -> TRUE }T
T{ S" Ada" 2DUP 2DUP S" [%5s][%-5s][%.2s]" FORMAT S" [  Ada][Ada  ][Ad]" STR= -> TRUE }T
T{ S" Ada" S" [%05s]" FORMAT S" [  Ada]" STR= -> TRUE }T
T{ S" Ada" S" [%.9s]" FORMAT S" [Ada]" STR= -> TRUE }T
T{ S" 中文" S" [%5s]" FORMAT S" [ 中文]" STR= -> TRUE }T
T{ S" 中文" S" [%-5s]" FORMAT S" [中文 ]" STR= -> TRUE }T
T{ S" 中文" S" [%2s]" FORMAT S" [中文]" STR= -> TRUE }T
T{ S" 中文!" S" [%.1s]" FORMAT S" [中]" STR= -> TRUE }T

TESTING FORMAT %q

VARIABLE QUOTED-CODE

: ROUND-TRIP ( addr u -- flag )
    2DUP S" %q" FORMAT 1 /STRING 1-
    S\" S\\\" " QUOTED-CODE $!  QUOTED-CODE $+!  S\" \"" QUOTED-CODE $+!
    QUOTED-CODE $@ EVALUATE STR= ;

T{ S" plain" S" %q" FORMAT S\" \"plain\"" STR= -> TRUE }T
T{ S\" say \"hi\"" S" %q" FORMAT S\" \"say \\\"hi\\\"\"" STR= -> TRUE }T
T{ S\" a\nb\\c" S" %q" FORMAT S\" \"a\\nb\\\\c\"" STR= -> TRUE }T
T{ S\" \x01\x7F" S" %q" FORMAT S\" \"\\x01\\x7f\"" STR= -> TRUE }T
T{ S" é中" S" %q" FORMAT S\" \"é中\"" STR= -> TRUE }T
T{ S\" \a\b\e\f\v\z\r\t\n\\\"\x01\x7F\x9Fé中" ROUND-TRIP -> TRUE }T
T{ S\" ab\n" S" [%8q][%-8q][%.1q]" 2>R 2DUP 2DUP 2R> FORMAT S\" [  \"ab\\n\"][\"ab\\n\"  ][\"a\"]" STR= -> TRUE }T
QUOTED-CODE $FREE

TESTING FORMAT floats

T{ 1.5E0 S" %f" FORMAT S" 1.500000" STR= -> TRUE }T
T{ 3.14159E0 S" %.2f" FORMAT S" 3.14" STR= -> TRUE }T
T{ 2.5E0 S" %.0f" FORMAT S" 2" STR= -> TRUE }T
T{ -1.5E0 S" [%08.2f]" FORMAT S" [-0001.50]" STR= -> TRUE }T
T{ 1.5E0 S" [%-8.2f]" FORMAT S" [1.50    ]" STR= -> TRUE }T
T{ 1.5E0 S" [%8.2f]" FORMAT S" [    1.50]" STR= -> TRUE }T
T{ 1.5E0 S" %e" FORMAT S" 1.500000e+00" STR= -> TRUE }T
T{ 12345.678E0 S" %.2e" FORMAT S" 1.23e+04" STR= -> TRUE }T
T{ -1E-300 S" %e" FORMAT S" -1.000000e-300" STR= -> TRUE }T
T{ 0E0 S" %.1e" FORMAT S" 0.0e+00" STR= -> TRUE }T
T{ 3.14159E0 S" %.2g" FORMAT S" 3.1" STR= -> TRUE }T
T{ 3.14159E0 S" %10.3g|" FORMAT S"       3.14|" STR= -> TRUE }T
T{ 1E308 10E0 F* FDUP FNEGATE S" [%6f][%06e]" FORMAT S" [   Inf][  -Inf]" STR= -> TRUE }T

TESTING TABULATE

: TABULATED ( addr1 u1 addr2 u2 -- flag )  2SWAP TABULATE STR= ;

T{ S\" a\tbb\nccc\td" S\" a    bb\nccc  d" TABULATED -> TRUE }T
T{ S\" Name\tAge\nAda\t36\nCharles\t207" S\" Name     Age\nAda       36\nCharles  207" TABULATED -> TRUE }T
T{ S\" x\ty\na\t12%\nb\t-3.5\nc\t" S\" x     y\na   12%\nb  -3.5\nc" TABULATED -> TRUE }T
T{ S\" k\tv\na\t1\nb\tx" S\" k  v\na  1\nb  x" TABULATED -> TRUE }T
T{ S\" n\tv\na\t 1 \nb\t22 " S\" n   v\na   1\nb  22" TABULATED -> TRUE }T
T{ S\" Title\na\tb\nlonger\tc\n\nx\ty" S\" Title\na       b\nlonger  c\n\nx  y" TABULATED -> TRUE }T
T{ S\" a\tb\n" S\" a  b\n" TABULATED -> TRUE }T
T{ S\" a\tb\tc\nd\te" S\" a  b  c\nd  e" TABULATED -> TRUE }T
T{ S\" 中文\tx\nab\ty" S\" 中文  x\nab    y" TABULATED -> TRUE }T
T{ S\" n\tv\na\t1e3\nb\t.5\nc\t5." S\" n    v\na  1e3\nb   .5\nc   5." TABULATED -> TRUE }T
T{ S\" n\tv\na\t1e\nb\t-" S\" n  v\na  1e\nb  -" TABULATED -> TRUE }T
T{ S" no tabs" S" no tabs" TABULATED -> TRUE }T
T{ S" " TABULATE SWAP FREE -> 0 -60 }T

TESTING $! $@ $+! $FREE

VARIABLE HELD
VARIABLE OTHER
: GROW ( n -- )  0 ?DO S" ab" HELD $+! LOOP ;

T{ HELD $@ -> 0 0 }T
T{ S" Ada" HELD $! HELD $@ S" Ada" STR= -> TRUE }T
T{ S" Grace" HELD $! HELD $@ S" Grace" STR= -> TRUE }T
T{ S" Al" HELD $! HELD $@ S" Al" STR= -> TRUE }T
T{ S" an" HELD $+! HELD $@ S" Alan" STR= -> TRUE }T
T{ S" " HELD $+! HELD $@ S" Alan" STR= -> TRUE }T
T{ S" " HELD $! HELD $@ NIP -> 0 }T
T{ HELD $FREE HELD @ HELD $@ -> 0 0 0 }T
T{ HELD $FREE HELD @ -> 0 }T
T{ S" first" HELD $+! HELD $@ S" first" STR= -> TRUE }T
T{ HELD $@ 1 /STRING HELD $! HELD $@ S" irst" STR= -> TRUE }T
T{ HELD $@ HELD $+! HELD $@ S" irstirst" STR= -> TRUE }T
T{ S" 😀é" HELD $! HELD $@ S" 😀é" STR= -> TRUE }T
T{ HELD $FREE 10000 GROW HELD $@ NIP -> 20000 }T
T{ HELD $@ DROP 19998 CHARS + 2 S" ab" STR= -> TRUE }T
T{ 1 2 S" x" HELD $! -> 1 2 }T
T{ S" one" HELD $! S" two" OTHER $! HELD $@ S" one" STR= OTHER $@ S" two" STR= -> TRUE TRUE }T
T{ HELD $FREE OTHER $FREE -> }T
T{ 5 HELD ! HELD ' $@ CATCH NIP -> -9 }T
T{ S" x" HELD ' $! CATCH NIP NIP NIP -> -9 }T
T{ S" x" HELD ' $+! CATCH NIP NIP NIP -> -9 }T
T{ HELD ' $FREE CATCH NIP -> -9 }T
T{ HERE HELD ! HELD ' $@ CATCH NIP -> -9 }T
T{ 0 ALLOCATE THROW HELD ! HELD ' $@ CATCH NIP -> -9 }T
T{ HELD @ FREE 0 HELD ! -> 0 }T

CR .( End of text tests) CR

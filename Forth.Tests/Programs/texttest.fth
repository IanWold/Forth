TESTING N>S

: BAD-BASE ( xt -- n ) BASE @ >R 1 BASE ! 5 SWAP CATCH NIP R> BASE ! ;

T{ 42 N>S S" 42" S= -> TRUE }T
T{ -42 N>S S" -42" S= -> TRUE }T
T{ 0 N>S S" 0" S= -> TRUE }T
T{ 255 HEX N>S DECIMAL S" FF" S= -> TRUE }T
T{ -6 2 BASE ! N>S DECIMAL S" -110" S= -> TRUE }T
T{ 0 INVERT 1 RSHIFT INVERT N>S S" -9223372036854775808" S= -> TRUE }T
T{ 1 N>S 2 N>S 2SWAP S" 1" S= >R S" 2" S= R> -> TRUE TRUE }T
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

TESTING TRIM

T{ S"   hello  " TRIM S" hello" S= -> TRUE }T
T{ S" hello" TRIM S" hello" S= -> TRUE }T
T{ S"  a b  " TRIM S" a b" S= -> TRUE }T
T{ S"     " TRIM NIP -> 0 }T
T{ S" " TRIM NIP -> 0 }T
T{ S\" \t a \r\n" TRIM S" a" S= -> TRUE }T
T{ S"   x " OVER >R TRIM SWAP R> - -> 1 2 CHARS }T

TESTING UPPER LOWER

T{ S" Hello, World 1" UPPER S" HELLO, WORLD 1" S= -> TRUE }T
T{ S" Hello, World 1" LOWER S" hello, world 1" S= -> TRUE }T
T{ S" éàœ" UPPER S" ÉÀŒ" S= -> TRUE }T
T{ S" ÉCOLE" LOWER S" école" S= -> TRUE }T
T{ S" 😀a" UPPER S" 😀A" S= -> TRUE }T
T{ S" " UPPER NIP S" " LOWER NIP -> 0 0 }T
T{ S" abc" 2DUP UPPER 2DROP S" abc" S= -> TRUE }T
T{ S" Yes" UPPER S" YES" COMPARE -> 0 }T

TESTING SPLIT

VARIABLE JOINED
: ADD-PIECE ( addr u -- ) S" [" JOINED $+! JOINED $+! S" ]" JOINED $+! ;
: SPLITTED ( addr u char -- addr2 u2 ) JOINED $FREE ['] ADD-PIECE SPLIT JOINED $@ ;
: COUNT-PIECE ( n1 addr u -- n2 ) 2DROP 1+ ;
: STOP-AT-B ( addr u -- ) S" b" S= IF 7 THROW THEN ;

T{ S" a,b,c" ',' SPLITTED S" [a][b][c]" S= -> TRUE }T
T{ S" a,,b" ',' SPLITTED S" [a][][b]" S= -> TRUE }T
T{ S" ,a," ',' SPLITTED S" [][a][]" S= -> TRUE }T
T{ S" " ',' SPLITTED S" []" S= -> TRUE }T
T{ S" abc" ',' SPLITTED S" [abc]" S= -> TRUE }T
T{ S" a b" BL SPLITTED S" [a][b]" S= -> TRUE }T
T{ S" 1😀2😀3" '😀' SPLITTED S" [1][2][3]" S= -> TRUE }T
T{ 0 S" the cat sat" BL ' COUNT-PIECE SPLIT -> 3 }T
T{ S" ab,cd" OVER >R ',' ' DROP SPLIT R@ - SWAP R> - -> 3 CHARS 0 }T
T{ S" a,b,c" ',' ' STOP-AT-B ' SPLIT CATCH NIP NIP NIP NIP -> 7 }T
T{ S" a" BL 0 ' SPLIT CATCH NIP NIP NIP NIP -> -256 }T
T{ JOINED $FREE -> }T

TESTING FORMAT

: FORMAT-PI ( -- addr u ) PRECISION 3 SET-PRECISION 3.14159E0 S" %f" FORMAT ROT SET-PRECISION ;

T{ 3 10 S" %d of %d done" FORMAT S" 3 of 10 done" S= -> TRUE }T
T{ S" plain" FORMAT S" plain" S= -> TRUE }T
T{ S" " FORMAT NIP -> 0 }T
T{ -5 S" %d" FORMAT S" -5" S= -> TRUE }T
T{ 255 S" %x" FORMAT S" FF" S= -> TRUE }T
T{ -1 S" %x" FORMAT S" FFFFFFFFFFFFFFFF" S= -> TRUE }T
T{ 255 HEX S" %d" FORMAT DECIMAL S" 255" S= -> TRUE }T
T{ S" Ada" S" Hi, %s!" FORMAT S" Hi, Ada!" S= -> TRUE }T
T{ S" Ada" 36 S" %s is %d" FORMAT S" Ada is 36" S= -> TRUE }T
T{ 1 2 3 S" %d%d%d" FORMAT S" 123" S= -> TRUE }T
T{ 1.5E0 S" %f" FORMAT S" 1.5" S= -> TRUE }T
T{ 1.5E0 2.25E0 S" %f %f" FORMAT S" 1.5 2.25" S= -> TRUE }T
T{ 7 1.5E0 S" %d %f" FORMAT S" 7 1.5" S= -> TRUE }T
T{ FORMAT-PI S" 3.14" S= -> TRUE }T
T{ S" 100%%" FORMAT S" 100%" S= -> TRUE }T
T{ S" é" S" à%sà" FORMAT S" àéà" S= -> TRUE }T
T{ 99 1 S" %d" FORMAT 2DROP -> 99 }T
T{ S" %q" ' FORMAT CATCH NIP NIP -> -24 }T
T{ S" 50%" ' FORMAT CATCH NIP NIP -> -24 }T
T{ S" %d" ' FORMAT CATCH NIP NIP -> -4 }T
T{ S" %f" ' FORMAT CATCH NIP NIP -> -45 }T
T{ 0 -1 S" %s" ' FORMAT CATCH >R 2DROP 2DROP R> -> -9 }T

TESTING $! $@ $+! $FREE

VARIABLE HELD
VARIABLE OTHER
: GROW ( n -- ) 0 ?DO S" ab" HELD $+! LOOP ;

T{ HELD $@ -> 0 0 }T
T{ S" Ada" HELD $! HELD $@ S" Ada" S= -> TRUE }T
T{ S" Grace" HELD $! HELD $@ S" Grace" S= -> TRUE }T
T{ S" Al" HELD $! HELD $@ S" Al" S= -> TRUE }T
T{ S" an" HELD $+! HELD $@ S" Alan" S= -> TRUE }T
T{ S" " HELD $+! HELD $@ S" Alan" S= -> TRUE }T
T{ S" " HELD $! HELD $@ NIP -> 0 }T
T{ HELD $FREE HELD @ HELD $@ -> 0 0 0 }T
T{ HELD $FREE HELD @ -> 0 }T
T{ S" first" HELD $+! HELD $@ S" first" S= -> TRUE }T
T{ HELD $@ 1 /STRING HELD $! HELD $@ S" irst" S= -> TRUE }T
T{ HELD $@ HELD $+! HELD $@ S" irstirst" S= -> TRUE }T
T{ S" 😀é" HELD $! HELD $@ S" 😀é" S= -> TRUE }T
T{ HELD $FREE 10000 GROW HELD $@ NIP -> 20000 }T
T{ HELD $@ DROP 19998 CHARS + 2 S" ab" S= -> TRUE }T
T{ 1 2 S" x" HELD $! -> 1 2 }T
T{ S" one" HELD $! S" two" OTHER $! HELD $@ S" one" S= OTHER $@ S" two" S= -> TRUE TRUE }T
T{ HELD $FREE OTHER $FREE -> }T
T{ 5 HELD ! HELD ' $@ CATCH NIP -> -9 }T
T{ S" x" HELD ' $! CATCH NIP NIP NIP -> -9 }T
T{ S" x" HELD ' $+! CATCH NIP NIP NIP -> -9 }T
T{ HELD ' $FREE CATCH NIP -> -9 }T
T{ HERE HELD ! HELD ' $@ CATCH NIP -> -9 }T
T{ 0 ALLOCATE THROW HELD ! HELD ' $@ CATCH NIP -> -9 }T
T{ HELD @ FREE 0 HELD ! -> 0 }T

CR .( End of text tests) CR

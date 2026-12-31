REQUIRE tester.fth

TESTING MATCH?

T{ S" order 66 shipped" S" \d+" MATCH? -> TRUE }T
T{ S" no numbers here" S" \d+" MATCH? -> FALSE }T
T{ S" anything" S" " MATCH? -> TRUE }T
T{ S" " S" ^$" MATCH? -> TRUE }T
T{ S" " S" ." MATCH? -> FALSE }T
T{ S" Hello" S" ^hello$" MATCH? -> FALSE }T
T{ S" Hello" S" (?i)^hello$" MATCH? -> TRUE }T
T{ S" ÉCOLE" S" (?i)école" MATCH? -> TRUE }T
T{ S" a.b" S" a\.b" MATCH? S" axb" S" a\.b" MATCH? -> TRUE FALSE }T
T{ S\" say \"hi\"" S" \x22(\w+)\x22" MATCH? 1 GROUP S" hi" STR= -> TRUE TRUE }T
T{ S" café" S" é$" MATCH? 0 GROUP S" é" STR= -> TRUE TRUE }T
T{ S" a😀b" S" a(.+)b" MATCH? 1 GROUP S" 😀" STR= -> TRUE TRUE }T
T{ S" x" S" (" ' MATCH? CATCH NIP NIP NIP NIP -> -268 }T
T{ S" x" S" [" ' MATCH? CATCH NIP NIP NIP NIP -> -268 }T
T{ S" x" S" a{2,1}" ' MATCH? CATCH NIP NIP NIP NIP -> -268 }T
T{ S" x" ' MATCH? CATCH NIP NIP -> -4 }T
T{ 0 -1 S" x" ' MATCH? CATCH NIP NIP NIP NIP -> -9 }T
T{ S" x" 0 -1 ' MATCH? CATCH NIP NIP NIP NIP -> -9 }T

TESTING GROUP

CREATE MATCHED 3 CHARS ALLOT

T{ S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" MATCH? -> TRUE }T
T{ 1 GROUP S" 2026" STR= 2 GROUP S" 12" STR= 3 GROUP S" 25" STR= -> TRUE TRUE TRUE }T
T{ 0 GROUP S" 2026-12-25" STR= -> TRUE }T
T{ 4 GROUP NIP -1 GROUP NIP 0 INVERT 1 RSHIFT GROUP NIP -> 0 0 0 }T
T{ S" ac" S" a(b)?c" MATCH? 1 GROUP NIP -> TRUE 0 }T
T{ S" abc" S" x" MATCH? 0 GROUP NIP -> FALSE 0 }T
T{ S" 1999" S" (?<year>\d+)" MATCH? 1 GROUP S" 1999" STR= -> TRUE TRUE }T
T{ S" ab" S" (?:a)(b)" MATCH? 1 GROUP S" b" STR= -> TRUE TRUE }T
T{ S" ab" S" (?<late>a)(b)" MATCH? 1 GROUP S" b" STR= 2 GROUP S" a" STR= -> TRUE TRUE TRUE }T
T{ S" abc" MATCHED SWAP CMOVE MATCHED 3 S" b" MATCH? 'x' MATCHED CHAR+ C! 0 GROUP S" b" STR= -> TRUE TRUE }T
T{ S" xyz" S" (y)" MATCH? DROP S" x" S" (" ' MATCH? CATCH NIP NIP NIP NIP 1 GROUP S" y" STR= -> -268 TRUE }T
T{ ' GROUP CATCH -> -4 }T
: BOTH-GROUPS ( -- flag1 flag2 )  S" width = 80" S" (\w+)\s*=\s*(\d+)" MATCH? DROP  1 GROUP 2 GROUP  S" 80" STR= >R  S" width" STR= R> ;
T{ BOTH-GROUPS -> TRUE TRUE }T
T{ S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" MATCH? DROP  3 GROUP 1 GROUP 2 GROUP  S" 12" STR= >R S" 2026" STR= >R S" 25" STR= R> R> -> TRUE TRUE TRUE }T
T{ S" key: value" S" (\w+): (\w+)" MATCH? DROP  2 GROUP S" (a)(l)" MATCH? 1 GROUP S" a" STR= 0 GROUP S" al" STR= -> TRUE TRUE TRUE }T
T{ S" a😀b-c" S" (.😀)(b)" MATCH? DROP  2 GROUP 1 GROUP S" a😀" STR= >R S" b" STR= R> -> TRUE TRUE }T
T{ S" key=val" SCANNER  S" (\w+)=" 2 PICK SCAN? DROP  1 GROUP  S" (\w+)" 4 PICK SCAN? DROP  1 GROUP S" val" STR= >R S" key" STR= R>  ROT FREE -> TRUE TRUE 0 }T

TESTING EACH-MATCH

VARIABLE FOUND
: ADD-MATCH ( -- )  S" [" FOUND $+! 0 GROUP FOUND $+! S" ]" FOUND $+! ;
: MATCHES ( addr1 u1 addr2 u2 -- addr3 u3 )  FOUND $FREE ['] ADD-MATCH EACH-MATCH FOUND $@ ;
: ADD-PAIR ( -- )  2 GROUP FOUND $+! 1 GROUP FOUND $+! ;
: COUNT-MATCH ( n1 -- n2 )  1+ ;
: IGNORE-MATCH ( -- )  ;
: STOP-MATCH ( -- )  7 THROW ;
: INNER-MATCH ( -- )  0 GROUP FOUND $+! S" ." FOUND $+! ;
: OUTER-MATCH ( -- )  1 GROUP S" \w" ['] INNER-MATCH EACH-MATCH 2 GROUP FOUND $+! S" ;" FOUND $+! ;

T{ S" 3 cats, 12 dogs" S" \d+" MATCHES S" [3][12]" STR= -> TRUE }T
T{ S" no numbers" S" \d+" MATCHES NIP -> 0 }T
T{ S" abc" S" x*" MATCHES S" [][][][]" STR= -> TRUE }T
T{ S" aaaa" S" aa" MATCHES S" [aa][aa]" STR= -> TRUE }T
T{ S" 1😀2é3" S" [^\d]+" MATCHES S" [😀][é]" STR= -> TRUE }T
T{ 0 S" 😀" S" ." ' COUNT-MATCH EACH-MATCH -> 2 }T
T{ FOUND $FREE S" a=1 b=2" S" (\w)=(\d)" ' ADD-PAIR EACH-MATCH FOUND $@ S" 1a2b" STR= -> TRUE }T
T{ 0 S" a b c" S" \w" ' COUNT-MATCH EACH-MATCH -> 3 }T
T{ 0 S" " S" \w" ' COUNT-MATCH EACH-MATCH -> 0 }T
T{ S" xyz" S" (y)" MATCH? DROP S" abc" S" (\w)" ' IGNORE-MATCH EACH-MATCH 1 GROUP S" y" STR= -> TRUE }T
T{ FOUND $FREE S" ab=1 cd=2" S" (\w+)=(\d)" ' OUTER-MATCH EACH-MATCH FOUND $@ S" a.b.1;c.d.2;" STR= -> TRUE }T
T{ S" xyz" S" (y)" MATCH? DROP S" ab" S" (\w)" ' STOP-MATCH ' EACH-MATCH CATCH NIP NIP NIP NIP NIP 1 GROUP S" y" STR= -> 7 TRUE }T
T{ S" a" S" a" 0 ' EACH-MATCH CATCH NIP NIP NIP NIP NIP -> -256 }T
T{ S" a" S" (" ' IGNORE-MATCH ' EACH-MATCH CATCH NIP NIP NIP NIP NIP -> -268 }T
T{ S" a" ' IGNORE-MATCH ' EACH-MATCH CATCH NIP NIP NIP -> -4 }T
T{ 0 -1 S" a" ' IGNORE-MATCH ' EACH-MATCH CATCH NIP NIP NIP NIP NIP -> -9 }T
T{ FOUND $FREE -> }T

TESTING SPLIT-MATCHES

VARIABLE PARTS
: ADD-PART ( addr u -- )  S" [" PARTS $+! PARTS $+! S" ]" PARTS $+! ;
: PARTED ( addr1 u1 addr2 u2 -- addr3 u3 )  PARTS $FREE ['] ADD-PART SPLIT-MATCHES PARTS $@ ;
: COUNT-PART ( n1 addr u -- n2 )  2DROP 1+ ;
: ADDRESS-OF ( addr u -- addr )  DROP ;
: STOP-PART ( addr u -- )  2DROP 7 THROW ;

T{ S" one  two   three" S" \s+" PARTED S" [one][two][three]" STR= -> TRUE }T
T{ S" a, b ;c" S" \s*[,;]\s*" PARTED S" [a][b][c]" STR= -> TRUE }T
T{ S"  a b " S" \s+" PARTED S" [][a][b][]" STR= -> TRUE }T
T{ S" abc" S" ," PARTED S" [abc]" STR= -> TRUE }T
T{ S" " S" ," PARTED S" []" STR= -> TRUE }T
T{ S" " S" " PARTED S" [][]" STR= -> TRUE }T
T{ S" abc" S" x*" PARTED S" [][a][b][c][]" STR= -> TRUE }T
T{ S" 😀, é,x😀y" S" ,\s*" PARTED S" [😀][é][x😀y]" STR= -> TRUE }T
T{ S" a😀😀b" S" 😀" PARTED S" [a][][b]" STR= -> TRUE }T
T{ S" ab,cd" OVER >R S" ," ' ADDRESS-OF SPLIT-MATCHES R@ - SWAP R> - -> 3 CHARS 0 }T
T{ 0 S" a b  c" S" \s+" ' COUNT-PART SPLIT-MATCHES -> 3 }T
T{ S" a,b" S" ," ' STOP-PART ' SPLIT-MATCHES CATCH NIP NIP NIP NIP NIP -> 7 }T
T{ S" a" S" ," 0 ' SPLIT-MATCHES CATCH NIP NIP NIP NIP NIP -> -256 }T
T{ S" a" S" (" ' ADD-PART ' SPLIT-MATCHES CATCH NIP NIP NIP NIP NIP -> -268 }T
T{ S" a" ' ADD-PART ' SPLIT-MATCHES CATCH NIP NIP NIP -> -4 }T
T{ S" a" 0 -1 ' ADD-PART ' SPLIT-MATCHES CATCH NIP NIP NIP NIP NIP -> -9 }T
T{ PARTS $FREE -> }T

TESTING REPLACE-ALL

T{ S" one, two,three" S" ,\s*" S" ; " REPLACE-ALL S" one; two; three" STR= -> TRUE }T
T{ S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" S" $3/$2/$1" REPLACE-ALL S" 25/12/2026" STR= -> TRUE }T
T{ S" cost 5" S" (\d)" S" $$$1.00" REPLACE-ALL S" cost $5.00" STR= -> TRUE }T
T{ S" ab" S" \w" S" <$0>" REPLACE-ALL S" <a><b>" STR= -> TRUE }T
T{ S" 1999" S" (?<year>\d+)" S" ${year}!" REPLACE-ALL S" 1999!" STR= -> TRUE }T
T{ S" Hello" S" (?i)h" S" J" REPLACE-ALL S" Jello" STR= -> TRUE }T
T{ S" abc" S" x" S" y" REPLACE-ALL S" abc" STR= -> TRUE }T
T{ S" abc" S" " S" -" REPLACE-ALL S" -a-b-c-" STR= -> TRUE }T
T{ S" " S" x" S" y" REPLACE-ALL NIP -> 0 }T
T{ S" aaa" S" a" S" " REPLACE-ALL NIP -> 0 }T
T{ S" é😀é" S" é" S" e" REPLACE-ALL S" e😀e" STR= -> TRUE }T
T{ S" a😀b" S" 😀" S" 🙂🙂" REPLACE-ALL S" a🙂🙂b" STR= -> TRUE }T
T{ S" xyz" S" (y)" MATCH? DROP S" ab" S" (a)" S" $1" REPLACE-ALL 2DROP 1 GROUP S" y" STR= -> TRUE }T
T{ S" x" S" (" S" y" ' REPLACE-ALL CATCH NIP NIP NIP NIP NIP NIP -> -268 }T
T{ S" x" S" y" ' REPLACE-ALL CATCH NIP NIP NIP NIP -> -4 }T
T{ S" x" S" y" 0 -1 ' REPLACE-ALL CATCH NIP NIP NIP NIP NIP NIP -> -9 }T

TESTING long strings

VARIABLE LONG
: BUILD-LONG ( -- )  LONG $FREE 10000 0 DO S" ab " LONG $+! LOOP ;

T{ BUILD-LONG LONG $@ NIP -> 30000 }T
T{ 0 LONG $@ S" ab" ' COUNT-MATCH EACH-MATCH -> 10000 }T
T{ 0 LONG $@ S" \s" ' COUNT-PART SPLIT-MATCHES -> 10001 }T
T{ LONG $@ S" b " S" " REPLACE-ALL NIP -> 10000 }T
T{ LONG $@ S" (ab ){10000}" MATCH? -> TRUE }T
T{ LONG $FREE -> }T

TESTING GROUP in tasks

TASK MATCHER  MATCHER CONSTRUCT
VARIABLE OWN-MATCH
: MATCH-Y ( -- )  S" xyz" S" (y)" MATCH? DROP PAUSE 1 GROUP S" y" STR= OWN-MATCH ! ;

T{ 0 OWN-MATCH ! S" abc" S" (b)" MATCH? DROP ' MATCH-Y MATCHER START-TASK PAUSE 1 GROUP S" b" STR= PAUSE OWN-MATCH @ -> TRUE TRUE }T

TESTING SCANNER SCAN? SCAN-REST SCAN-POS SCAN-SEEK SCAN-END? SCAN-LINE

0 VALUE SC
: TOKEN? ( addr u -- flag )  SC SCAN? ;
: TOKEN ( -- addr u )  0 GROUP ;

T{ S\" let x1 = 42.5 + \"hi there\"; // done" SCANNER TO SC -> }T
T{ SC SCAN-POS SC SCAN-END? -> 0 FALSE }T
T{ S" [a-z]\w*" TOKEN? TOKEN S" let" STR= -> TRUE TRUE }T
T{ S" \s+" TOKEN? SC SCAN-POS -> TRUE 4 }T
T{ S" [a-z]\w*" TOKEN? TOKEN S" x1" STR= -> TRUE TRUE }T
T{ S" \s*(=)\s*" TOKEN? 1 GROUP S" =" STR= -> TRUE TRUE }T
T{ S" \d+(\.\d+)?" TOKEN? TOKEN S" 42.5" STR= 1 GROUP S" .5" STR= -> TRUE TRUE TRUE }T
T{ S" \s*\+\s*" TOKEN? -> TRUE }T
T{ S" \x22([^\x22]*)\x22" TOKEN? 1 GROUP S" hi there" STR= -> TRUE TRUE }T
T{ S" ;" TOKEN? S" \s*//.*" TOKEN? SC SCAN-END? -> TRUE TRUE TRUE }T
T{ S" \s*" TOKEN? SC SCAN-POS SC SCAN-REST NIP -> TRUE 35 0 }T
T{ S" $" TOKEN? S" ." TOKEN? -> TRUE FALSE }T
T{ SC FREE -> 0 }T
T{ S" x" SC ' SCAN? CATCH NIP NIP NIP -> -269 }T

T{ S" a1 b" SCANNER TO SC -> }T
T{ S" \d" TOKEN? SC SCAN-POS TOKEN NIP -> FALSE 0 0 }T
T{ S" a" TOKEN? S" (\d)" TOKEN? 1 GROUP S" 1" STR= -> TRUE TRUE TRUE }T
T{ S" (x)" TOKEN? 1 GROUP NIP SC SCAN-POS -> FALSE 0 2 }T
T{ S" b" TOKEN? SC SCAN-POS -> FALSE 2 }T
T{ S" ^\s" TOKEN? S" \bb" TOKEN? S" (?<=a1)\s" TOKEN? S" \bb" TOKEN? -> FALSE FALSE TRUE TRUE }T
T{ SC SCAN-END? -> TRUE }T
T{ S" (" SC ' SCAN? CATCH NIP NIP NIP SC SCAN-POS -> -268 4 }T
T{ S" a)b(" SC ' SCAN? CATCH NIP NIP NIP -> -268 }T
T{ 0 -1 SC ' SCAN? CATCH NIP NIP NIP -> -9 }T
T{ S" x" ' SCAN? CATCH NIP NIP -> -4 }T
T{ SC FREE THROW -> }T

T{ S" 3.14 + x" SCANNER TO SC -> }T
T{ SC SCAN-POS S" \d+\.\d+" TOKEN? SWAP SC SCAN-SEEK S" \d+" TOKEN? TOKEN S" 3" STR= SC SCAN-POS -> TRUE TRUE TRUE 1 }T
T{ 8 SC SCAN-SEEK SC SCAN-END? -> TRUE }T
T{ 9 SC ' SCAN-SEEK CATCH NIP NIP SC SCAN-POS -> -24 8 }T
T{ -1 SC ' SCAN-SEEK CATCH NIP NIP -> -24 }T
T{ 5 SC SCAN-SEEK SC SCAN-REST S" + x" STR= -> TRUE }T
T{ SC SCAN-REST DROP SC 5 CHARS + = -> TRUE }T
T{ SC FREE THROW -> }T

T{ S" 😀a😀bc😀" SCANNER TO SC -> }T
T{ S" ." TOKEN? SC SCAN-POS -> TRUE 1 }T
T{ SC SCAN-REST S" a😀bc😀" STR= -> TRUE }T
T{ S" a(.+)b" TOKEN? 1 GROUP S" 😀" STR= SC SCAN-POS -> TRUE TRUE 4 }T
T{ 2 SC SCAN-SEEK SC SCAN-REST S" 😀bc😀" STR= -> TRUE }T
T{ 3 SC SCAN-SEEK S" bc" TOKEN? SC SCAN-POS -> TRUE 5 }T
T{ 1 SC SCAN-SEEK S" a" TOKEN? -> TRUE }T
T{ 0 SC SCAN-SEEK S" .{2}a" TOKEN? SC SCAN-POS -> TRUE 2 }T
T{ 6 SC SCAN-SEEK SC SCAN-END? 5 SC SCAN-SEEK S" ..$" TOKEN? SC SCAN-END? -> TRUE TRUE TRUE }T
T{ SC FREE THROW -> }T

T{ S\" ab\ncd\r\n\n😀x\ty" SCANNER TO SC -> }T
T{ SC SCAN-LINE -> 1 1 }T
T{ S" ab" TOKEN? SC SCAN-LINE -> TRUE 1 3 }T
T{ S" \n" TOKEN? SC SCAN-LINE -> TRUE 2 1 }T
T{ S" cd\r\n\n" TOKEN? SC SCAN-LINE -> TRUE 4 1 }T
T{ S" 😀x\t" TOKEN? SC SCAN-LINE -> TRUE 4 4 }T
T{ S" y" TOKEN? SC SCAN-LINE SC SCAN-END? -> TRUE 4 5 TRUE }T
T{ 3 SC SCAN-SEEK SC SCAN-LINE -> 2 1 }T
T{ 2 SC SCAN-SEEK SC SCAN-LINE -> 1 3 }T
T{ 12 SC SCAN-SEEK SC SCAN-LINE -> 4 5 }T
T{ 7 SC SCAN-SEEK SC SCAN-LINE 10 SC SCAN-SEEK SC SCAN-LINE -> 3 1 4 3 }T
T{ SC FREE THROW -> }T

T{ S" abc" MATCHED SWAP CMOVE MATCHED 3 SCANNER TO SC 'x' MATCHED C! -> }T
T{ S" abc" TOKEN? SC SCAN-REST NIP -> TRUE 0 }T
T{ 0 SC SCAN-SEEK SC SCAN-REST S" abc" STR= SC MATCHED = -> TRUE FALSE }T
T{ SC FREE THROW -> }T

T{ S" " SCANNER TO SC SC SCAN-END? SC SCAN-REST NIP -> TRUE 0 }T
T{ S" \s*" TOKEN? S" x" TOKEN? SC SCAN-LINE -> TRUE FALSE 1 1 }T
T{ SC FREE THROW -> }T

T{ -1 MATCHED ! 'z' MATCHED CHAR+ ! MATCHED 2 SCANNER TO SC -> }T
T{ S" ." TOKEN? TOKEN DROP @ SC SCAN-REST DROP @ -> TRUE -1 'z' }T
T{ SC FREE THROW -> }T

T{ 0 ' SCAN-REST CATCH NIP -> -269 }T
T{ HERE ' SCAN-POS CATCH NIP -> -269 }T
T{ TABLE DUP ' SCAN-END? CATCH NIP SWAP FREE THROW -> -269 }T
T{ 0 0 ' SCAN-SEEK CATCH NIP NIP -> -269 }T
T{ ' SCAN-LINE CATCH -> -4 }T
T{ 0 ' SCAN-SEEK CATCH NIP -> -4 }T
T{ 0 -1 ' SCANNER CATCH NIP NIP -> -9 }T
T{ S" x" ' SCANNER CATCH SWAP FREE -> 0 0 }T

CR .( End of regex tests) CR

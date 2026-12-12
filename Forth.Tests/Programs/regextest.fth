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
T{ S\" say \"hi\"" S" \x22(\w+)\x22" MATCH? 1 GROUP S" hi" S= -> TRUE TRUE }T
T{ S" café" S" é$" MATCH? 0 GROUP S" é" S= -> TRUE TRUE }T
T{ S" a😀b" S" a(.+)b" MATCH? 1 GROUP S" 😀" S= -> TRUE TRUE }T
T{ S" x" S" (" ' MATCH? CATCH NIP NIP NIP NIP -> -268 }T
T{ S" x" S" [" ' MATCH? CATCH NIP NIP NIP NIP -> -268 }T
T{ S" x" S" a{2,1}" ' MATCH? CATCH NIP NIP NIP NIP -> -268 }T
T{ S" x" ' MATCH? CATCH NIP NIP -> -4 }T
T{ 0 -1 S" x" ' MATCH? CATCH NIP NIP NIP NIP -> -9 }T
T{ S" x" 0 -1 ' MATCH? CATCH NIP NIP NIP NIP -> -9 }T

TESTING GROUP

CREATE MATCHED 3 CHARS ALLOT

T{ S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" MATCH? -> TRUE }T
T{ 1 GROUP S" 2026" S= 2 GROUP S" 12" S= 3 GROUP S" 25" S= -> TRUE TRUE TRUE }T
T{ 0 GROUP S" 2026-12-25" S= -> TRUE }T
T{ 4 GROUP NIP -1 GROUP NIP 0 INVERT 1 RSHIFT GROUP NIP -> 0 0 0 }T
T{ S" ac" S" a(b)?c" MATCH? 1 GROUP NIP -> TRUE 0 }T
T{ S" abc" S" x" MATCH? 0 GROUP NIP -> FALSE 0 }T
T{ S" 1999" S" (?<year>\d+)" MATCH? 1 GROUP S" 1999" S= -> TRUE TRUE }T
T{ S" ab" S" (?:a)(b)" MATCH? 1 GROUP S" b" S= -> TRUE TRUE }T
T{ S" ab" S" (?<late>a)(b)" MATCH? 1 GROUP S" b" S= 2 GROUP S" a" S= -> TRUE TRUE TRUE }T
T{ S" abc" MATCHED SWAP CMOVE MATCHED 3 S" b" MATCH? 'x' MATCHED CHAR+ C! 0 GROUP S" b" S= -> TRUE TRUE }T
T{ S" xyz" S" (y)" MATCH? DROP S" x" S" (" ' MATCH? CATCH NIP NIP NIP NIP 1 GROUP S" y" S= -> -268 TRUE }T
T{ ' GROUP CATCH -> -4 }T

TESTING EACH-MATCH

VARIABLE FOUND
: ADD-MATCH ( -- ) S" [" FOUND $+! 0 GROUP FOUND $+! S" ]" FOUND $+! ;
: MATCHES ( addr1 u1 addr2 u2 -- addr3 u3 ) FOUND $FREE ['] ADD-MATCH EACH-MATCH FOUND $@ ;
: ADD-PAIR ( -- ) 2 GROUP FOUND $+! 1 GROUP FOUND $+! ;
: COUNT-MATCH ( n1 -- n2 ) 1+ ;
: IGNORE-MATCH ( -- ) ;
: STOP-MATCH ( -- ) 7 THROW ;
: INNER-MATCH ( -- ) 0 GROUP FOUND $+! S" ." FOUND $+! ;
: OUTER-MATCH ( -- ) 1 GROUP S" \w" ['] INNER-MATCH EACH-MATCH 2 GROUP FOUND $+! S" ;" FOUND $+! ;

T{ S" 3 cats, 12 dogs" S" \d+" MATCHES S" [3][12]" S= -> TRUE }T
T{ S" no numbers" S" \d+" MATCHES NIP -> 0 }T
T{ S" abc" S" x*" MATCHES S" [][][][]" S= -> TRUE }T
T{ S" aaaa" S" aa" MATCHES S" [aa][aa]" S= -> TRUE }T
T{ S" 1😀2é3" S" [^\d]+" MATCHES S" [😀][é]" S= -> TRUE }T
T{ 0 S" 😀" S" ." ' COUNT-MATCH EACH-MATCH -> 2 }T
T{ FOUND $FREE S" a=1 b=2" S" (\w)=(\d)" ' ADD-PAIR EACH-MATCH FOUND $@ S" 1a2b" S= -> TRUE }T
T{ 0 S" a b c" S" \w" ' COUNT-MATCH EACH-MATCH -> 3 }T
T{ 0 S" " S" \w" ' COUNT-MATCH EACH-MATCH -> 0 }T
T{ S" xyz" S" (y)" MATCH? DROP S" abc" S" (\w)" ' IGNORE-MATCH EACH-MATCH 1 GROUP S" y" S= -> TRUE }T
T{ FOUND $FREE S" ab=1 cd=2" S" (\w+)=(\d)" ' OUTER-MATCH EACH-MATCH FOUND $@ S" a.b.1;c.d.2;" S= -> TRUE }T
T{ S" xyz" S" (y)" MATCH? DROP S" ab" S" (\w)" ' STOP-MATCH ' EACH-MATCH CATCH NIP NIP NIP NIP NIP 1 GROUP S" y" S= -> 7 TRUE }T
T{ S" a" S" a" 0 ' EACH-MATCH CATCH NIP NIP NIP NIP NIP -> -256 }T
T{ S" a" S" (" ' IGNORE-MATCH ' EACH-MATCH CATCH NIP NIP NIP NIP NIP -> -268 }T
T{ S" a" ' IGNORE-MATCH ' EACH-MATCH CATCH NIP NIP NIP -> -4 }T
T{ 0 -1 S" a" ' IGNORE-MATCH ' EACH-MATCH CATCH NIP NIP NIP NIP NIP -> -9 }T
T{ FOUND $FREE -> }T

TESTING SPLIT-MATCHES

VARIABLE PARTS
: ADD-PART ( addr u -- ) S" [" PARTS $+! PARTS $+! S" ]" PARTS $+! ;
: PARTED ( addr1 u1 addr2 u2 -- addr3 u3 ) PARTS $FREE ['] ADD-PART SPLIT-MATCHES PARTS $@ ;
: COUNT-PART ( n1 addr u -- n2 ) 2DROP 1+ ;
: ADDRESS-OF ( addr u -- addr ) DROP ;
: STOP-PART ( addr u -- ) 2DROP 7 THROW ;

T{ S" one  two   three" S" \s+" PARTED S" [one][two][three]" S= -> TRUE }T
T{ S" a, b ;c" S" \s*[,;]\s*" PARTED S" [a][b][c]" S= -> TRUE }T
T{ S"  a b " S" \s+" PARTED S" [][a][b][]" S= -> TRUE }T
T{ S" abc" S" ," PARTED S" [abc]" S= -> TRUE }T
T{ S" " S" ," PARTED S" []" S= -> TRUE }T
T{ S" " S" " PARTED S" [][]" S= -> TRUE }T
T{ S" abc" S" x*" PARTED S" [][a][b][c][]" S= -> TRUE }T
T{ S" 😀, é,x😀y" S" ,\s*" PARTED S" [😀][é][x😀y]" S= -> TRUE }T
T{ S" a😀😀b" S" 😀" PARTED S" [a][][b]" S= -> TRUE }T
T{ S" ab,cd" OVER >R S" ," ' ADDRESS-OF SPLIT-MATCHES R@ - SWAP R> - -> 3 CHARS 0 }T
T{ 0 S" a b  c" S" \s+" ' COUNT-PART SPLIT-MATCHES -> 3 }T
T{ S" a,b" S" ," ' STOP-PART ' SPLIT-MATCHES CATCH NIP NIP NIP NIP NIP -> 7 }T
T{ S" a" S" ," 0 ' SPLIT-MATCHES CATCH NIP NIP NIP NIP NIP -> -256 }T
T{ S" a" S" (" ' ADD-PART ' SPLIT-MATCHES CATCH NIP NIP NIP NIP NIP -> -268 }T
T{ S" a" ' ADD-PART ' SPLIT-MATCHES CATCH NIP NIP NIP -> -4 }T
T{ S" a" 0 -1 ' ADD-PART ' SPLIT-MATCHES CATCH NIP NIP NIP NIP NIP -> -9 }T
T{ PARTS $FREE -> }T

TESTING REPLACE-ALL

T{ S" one, two,three" S" ,\s*" S" ; " REPLACE-ALL S" one; two; three" S= -> TRUE }T
T{ S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" S" $3/$2/$1" REPLACE-ALL S" 25/12/2026" S= -> TRUE }T
T{ S" cost 5" S" (\d)" S" $$$1.00" REPLACE-ALL S" cost $5.00" S= -> TRUE }T
T{ S" ab" S" \w" S" <$0>" REPLACE-ALL S" <a><b>" S= -> TRUE }T
T{ S" 1999" S" (?<year>\d+)" S" ${year}!" REPLACE-ALL S" 1999!" S= -> TRUE }T
T{ S" Hello" S" (?i)h" S" J" REPLACE-ALL S" Jello" S= -> TRUE }T
T{ S" abc" S" x" S" y" REPLACE-ALL S" abc" S= -> TRUE }T
T{ S" abc" S" " S" -" REPLACE-ALL S" -a-b-c-" S= -> TRUE }T
T{ S" " S" x" S" y" REPLACE-ALL NIP -> 0 }T
T{ S" aaa" S" a" S" " REPLACE-ALL NIP -> 0 }T
T{ S" é😀é" S" é" S" e" REPLACE-ALL S" e😀e" S= -> TRUE }T
T{ S" a😀b" S" 😀" S" 🙂🙂" REPLACE-ALL S" a🙂🙂b" S= -> TRUE }T
T{ S" xyz" S" (y)" MATCH? DROP S" ab" S" (a)" S" $1" REPLACE-ALL 2DROP 1 GROUP S" y" S= -> TRUE }T
T{ S" x" S" (" S" y" ' REPLACE-ALL CATCH NIP NIP NIP NIP NIP NIP -> -268 }T
T{ S" x" S" y" ' REPLACE-ALL CATCH NIP NIP NIP NIP -> -4 }T
T{ S" x" S" y" 0 -1 ' REPLACE-ALL CATCH NIP NIP NIP NIP NIP NIP -> -9 }T

TESTING long strings

VARIABLE LONG
: BUILD-LONG ( -- ) LONG $FREE 10000 0 DO S" ab " LONG $+! LOOP ;

T{ BUILD-LONG LONG $@ NIP -> 30000 }T
T{ 0 LONG $@ S" ab" ' COUNT-MATCH EACH-MATCH -> 10000 }T
T{ 0 LONG $@ S" \s" ' COUNT-PART SPLIT-MATCHES -> 10001 }T
T{ LONG $@ S" b " S" " REPLACE-ALL NIP -> 10000 }T
T{ LONG $@ S" (ab ){10000}" MATCH? -> TRUE }T
T{ LONG $FREE -> }T

TESTING GROUP in tasks

TASK MATCHER  MATCHER CONSTRUCT
VARIABLE OWN-MATCH
: MATCH-Y ( -- ) S" xyz" S" (y)" MATCH? DROP PAUSE 1 GROUP S" y" S= OWN-MATCH ! ;

T{ 0 OWN-MATCH ! S" abc" S" (b)" MATCH? DROP ' MATCH-Y MATCHER START-TASK PAUSE 1 GROUP S" b" S= PAUSE OWN-MATCH @ -> TRUE TRUE }T

CR .( End of regex tests) CR

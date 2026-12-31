REQUIRE tester.fth

TESTING JSON WORD LIST

: JSON-WID ( -- wid )  ALSO JSON GET-ORDER OVER >R 0 DO DROP LOOP R> PREVIOUS ;
: COUNT-NAME ( n nt -- n+1 flag )  DROP 1+ TRUE ;
: EMPTY-ORDER-JSON ( -- n )  GET-ORDER 0 SET-ORDER ['] JSON CATCH >R SET-ORDER R> ;

T{ S" S>JSON" FIND-NAME -> 0 }T
T{ [DEFINED] S>JSON -> FALSE }T
T{ S" ' S>JSON" THROWN -> -13 }T
T{ JSON-WID FORTH-WORDLIST = -> FALSE }T
T{ S" S>JSON" JSON-WID SEARCH-WORDLIST NIP -> -1 }T
T{ S" JSON" FORTH-WORDLIST SEARCH-WORDLIST NIP -> -1 }T
T{ S" JSON" JSON-WID SEARCH-WORDLIST -> 0 }T
T{ 0 ' COUNT-NAME JSON-WID TRAVERSE-WORDLIST -> 31 }T
T{ ALSO JSON GET-ORDER PREVIOUS -> FORTH-WORDLIST JSON-WID 2 }T
T{ ALSO JSON JSON GET-ORDER PREVIOUS -> FORTH-WORDLIST JSON-WID 2 }T
T{ ALSO JSON [DEFINED] S>JSON PREVIOUS -> TRUE }T
T{ ALSO JSON ORDER PREVIOUS S" Search order: JSON FORTH" MENTIONS -> TRUE }T
T{ EMPTY-ORDER-JSON -> -50 }T
T{ S" HELP S>JSON" THROWN S" Reads the JSON text in the string" MENTIONS -> 0 TRUE }T
T{ S" SEE S>JSON" THROWN -> -13 }T

T{ MARKER JSON-MARK -> }T
T{ ALSO JSON DEFINITIONS : JSON-EXTRA 7 ; PREVIOUS DEFINITIONS -> }T
T{ S" JSON-EXTRA" FIND-NAME -> 0 }T
T{ ALSO JSON JSON-EXTRA PREVIOUS -> 7 }T
T{ 0 ' COUNT-NAME JSON-WID TRAVERSE-WORDLIST -> 32 }T
T{ JSON-MARK S" JSON-EXTRA" JSON-WID SEARCH-WORDLIST -> 0 }T
T{ S" S>JSON" JSON-WID SEARCH-WORDLIST NIP -> -1 }T

ALSO JSON

TESTING S>JSON JSON@ JSONF@ JSON$@ JSON? JSON-COUNT JSON-KEY@ JSON-TYPE JSON>S

S\" {\"name\":\"Ada\",\"born\":1815,\"langs\":[\"en\",\"fr\"],\"ok\":true,\"no\":false,\"none\":null,\"price\":2.5,\"nested\":{\"deep\":[[1,2],[3]]}}" S>JSON CONSTANT JD

T{ S" name" JD JSON$@ S" Ada" STR= -> TRUE }T
T{ S" born" JD JSON@ -> 1815 }T
T{ S" langs[0]" JD JSON$@ S" en" STR= -> TRUE }T
T{ S" langs[1]" JD JSON$@ S" fr" STR= -> TRUE }T
T{ S" ok" JD JSON@ S" no" JD JSON@ -> TRUE FALSE }T
T{ S" price" JD JSONF@ -> 2.5E0 }T
T{ S" born" JD JSONF@ -> 1815E0 }T
T{ S" nested.deep[1][0]" JD JSON@ -> 3 }T
T{ S" nested.deep[0][1]" JD JSON@ -> 2 }T
T{ S" " JD JSON-COUNT S" langs" JD JSON-COUNT S" nested.deep" JD JSON-COUNT S" nested.deep[1]" JD JSON-COUNT -> 8 2 2 1 }T
T{ 0 S" " JD JSON-KEY@ S" name" STR= 7 S" " JD JSON-KEY@ S" nested" STR= 0 S" nested" JD JSON-KEY@ S" deep" STR= -> TRUE TRUE TRUE }T
T{ S" none" JD JSON-TYPE S" ok" JD JSON-TYPE S" born" JD JSON-TYPE S" name" JD JSON-TYPE S" langs" JD JSON-TYPE S" nested" JD JSON-TYPE -> JSON-NULL JSON-BOOLEAN JSON-NUMBER JSON-STRING JSON-ARRAY JSON-OBJECT }T
T{ S" no" JD JSON-TYPE S" price" JD JSON-TYPE S" " JD JSON-TYPE -> JSON-BOOLEAN JSON-NUMBER JSON-OBJECT }T
T{ JSON-NULL JSON-BOOLEAN JSON-NUMBER JSON-STRING JSON-ARRAY JSON-OBJECT -> 1 2 3 4 5 6 }T
T{ S" none" JD JSON? S" nothing" JD JSON? S" langs[2]" JD JSON? S" name[0]" JD JSON? S" name.first" JD JSON? S" " JD JSON? -> TRUE FALSE FALSE FALSE FALSE TRUE }T
T{ S" nested" JD JSON>S S\" {\"deep\":[[1,2],[3]]}" STR= -> TRUE }T
T{ S" " JD JSON>S S\" {\"name\":\"Ada\",\"born\":1815,\"langs\":[\"en\",\"fr\"],\"ok\":true,\"no\":false,\"none\":null,\"price\":2.5,\"nested\":{\"deep\":[[1,2],[3]]}}" STR= -> TRUE }T
T{ S" none" JD JSON>S S" null" STR= S" langs[1]" JD JSON>S S\" \"fr\"" STR= -> TRUE TRUE }T

: NUM ( addr u -- n )  S>JSON DUP >R S" " ROT JSON@ R> FREE THROW ;
: NUM-ERROR ( addr u -- n )  S>JSON >R S" " R@ ['] JSON@ CATCH NIP NIP NIP R> FREE THROW ;

T{ S" 0" NUM S" -0" NUM S" 42" NUM S" -42" NUM -> 0 0 42 -42 }T
T{ S" 1e3" NUM S" 1E+3" NUM S" 2.0" NUM S" -5e0" NUM S" 1000e-3" NUM S" -0.5e1" NUM S" 0e-400" NUM -> 1000 1000 2 -5 1 -5 0 }T
T{ S" 9223372036854775807" NUM S" -9223372036854775808" NUM S" 9.223372036854775807e18" NUM -> 9223372036854775807 -9223372036854775808 9223372036854775807 }T
T{ S" 2.5" NUM-ERROR S" 1e-1" NUM-ERROR S" 1e-400" NUM-ERROR S" 1e-99999999999999999999" NUM-ERROR -> -12 -12 -12 -12 }T
T{ S" 9223372036854775808" NUM-ERROR S" -9223372036854775809" NUM-ERROR S" 1e19" NUM-ERROR S" -1e20" NUM-ERROR S" 1e400" NUM-ERROR S" 1e99999999999999999999" NUM-ERROR -> -11 -11 -11 -11 -11 -11 }T
T{ S" null" NUM-ERROR S\" \"1\"" NUM-ERROR S" []" NUM-ERROR S" {}" NUM-ERROR -> -12 -12 -12 -12 }T
T{ S" 1e400" S>JSON >R S" " R@ JSON>S S" 1e400" STR= R> FREE THROW -> TRUE }T
T{ S" [123456789012345678901234567890]" S>JSON >R S" [0]" R@ JSON>S S>B? R> FREE THROW B>S S" 123456789012345678901234567890" STR= -> TRUE TRUE }T

: BAD? ( addr u -- n )  ['] S>JSON CATCH DUP IF NIP NIP ELSE SWAP FREE THROW THEN ;
CREATE MARKED $FEFF , CHAR 1 ,

T{ S" " BAD? S" [" BAD? S" ]" BAD? S" {,}" BAD? S" [1,]" BAD? S" [,1]" BAD? -> -270 -270 -270 -270 -270 -270 }T
T{ S\" {\"a\"}" BAD? S\" {\"a\":}" BAD? S\" {\"a\":1,}" BAD? S" {a:1}" BAD? S" [1 2]" BAD? S\" {\"a\" 1}" BAD? -> -270 -270 -270 -270 -270 -270 }T
T{ S" 01" BAD? S" 1." BAD? S" .5" BAD? S" -" BAD? S" 1e" BAD? S" +1" BAD? S" 1e+" BAD? S" -01" BAD? -> -270 -270 -270 -270 -270 -270 -270 -270 }T
T{ S" tru" BAD? S" nul" BAD? S" True" BAD? S" NaN" BAD? S" Infinity" BAD? S" 'a'" BAD? -> -270 -270 -270 -270 -270 -270 }T
T{ S\" \"abc" BAD? S\" \"\\x\"" BAD? S\" \"\\u12\"" BAD? S\" \"\\u12g4\"" BAD? S\" \"a\tb\"" BAD? S\" \"a\nb\"" BAD? S\" \"\\" BAD? -> -270 -270 -270 -270 -270 -270 -270 }T
T{ S" 1 2" BAD? S" [] []" BAD? S" null x" BAD? S\" \"a\" \"b\"" BAD? -> -270 -270 -270 -270 }T
T{ S" 0" BAD? S"  1 " BAD? S\" \"\"" BAD? S" []" BAD? S" {}" BAD? S" [[]]" BAD? S" null" BAD? S" true" BAD? S" false" BAD? S" -0.5e-3" BAD? -> 0 0 0 0 0 0 0 0 0 0 }T
T{ S\" \t\n\r [ 1 , 2 ] \n" BAD? S\" {\"a\" : [ ] , \"b\" : { } }" BAD? MARKED 2 BAD? -> 0 0 0 }T
T{ MARKED 2 S>JSON >R S" " R@ JSON@ R> FREE THROW -> 1 }T

VARIABLE NESTING
: NEST ( n -- addr u )  NESTING $FREE DUP 0 ?DO S" [" NESTING $+! LOOP 0 ?DO S" ]" NESTING $+! LOOP NESTING $@ ;

T{ 1000 NEST S>JSON >R S" " R@ JSON>S NIP R> FREE THROW -> 2000 }T
T{ 1001 NEST BAD? NESTING $FREE -> -270 }T

: STR ( addr u -- addr2 u2 )  S>JSON DUP >R S" " ROT JSON$@ R> FREE THROW ;

T{ S\" \"a\\\"b\\\\c\\/d\"" STR S\" a\"b\\c/d" STR= -> TRUE }T
T{ S\" \"\\b\\f\\n\\r\\t\"" STR S\" \b\f\n\r\t" STR= -> TRUE }T
T{ S\" \"\\u0041\\u00e9\\u00E9\"" STR S\" A\xE9\xE9" STR= -> TRUE }T
T{ S\" \"\xE9t\xE9\"" STR S\" \xE9t\xE9" STR= -> TRUE }T
T{ S\" \"\\ud83d\\ude00\"" STR NIP S\" \"\\ud83d\\ude00\"" STR DROP @ -> 1 $1F600 }T
T{ S\" \"\\ud83d\"" STR DROP @ S\" \"\\u0000\"" STR NIP -> $FFFD 1 }T
T{ S\" \"\"" STR NIP -> 0 }T

S\" {\"a\":1,\"b\":2,\"a\":3}" S>JSON CONSTANT JTWICE

T{ S" a" JTWICE JSON@ S" " JTWICE JSON-COUNT 0 S" " JTWICE JSON-KEY@ S" a" STR= -> 3 2 TRUE }T
T{ S" " JTWICE JSON>S S\" {\"a\":3,\"b\":2}" STR= -> TRUE }T

S\" {\"a.b\":{\"c\":[10,20]},\"q\\\"k\":1,\"\":5,\"x\":{\"y\":{\"z\":true}},\"w]\":6}" S>JSON CONSTANT JP

: PATH-ERROR ( addr u -- n )  JP ['] JSON? CATCH NIP NIP NIP ;
: GET-ERROR ( addr u -- n )  JP ['] JSON@ CATCH NIP NIP NIP ;

T{ S\" [\"a.b\"].c[1]" JP JSON@ S\" [\"a.b\"][\"c\"][0]" JP JSON@ -> 20 10 }T
T{ S\" [\"q\\\"k\"]" JP JSON@ S\" [\"\"]" JP JSON@ S" w]" JP JSON@ -> 1 5 6 }T
T{ S" x.y.z" JP JSON@ S\" x[\"y\"].z" JP JSON@ -> TRUE TRUE }T
T{ S" .x" PATH-ERROR S" x." PATH-ERROR S" x..y" PATH-ERROR S" x[" PATH-ERROR S" x[]" PATH-ERROR S" x[a]" PATH-ERROR -> -271 -271 -271 -271 -271 -271 }T
T{ S" x[0]y" PATH-ERROR S\" [\"x" PATH-ERROR S\" [\"x\"" PATH-ERROR S" x[-1]" PATH-ERROR S" x[0" PATH-ERROR S" ." PATH-ERROR -> -271 -271 -271 -271 -271 -271 }T
T{ S" nope" GET-ERROR S" x.nope" GET-ERROR S\" [\"a.b\"].c[2]" GET-ERROR S" x[0]" GET-ERROR S" x.y.z.w" GET-ERROR S" [0]" GET-ERROR -> -272 -272 -272 -272 -272 -272 }T
T{ S\" [\"a.b\"].c[99999999999999999999]" GET-ERROR S" x.y" GET-ERROR -> -272 -12 }T
T{ S" x.y.z.w" JP JSON? S" x[0]" JP JSON? S\" [\"a.b\"].c[2]" JP JSON? -> FALSE FALSE FALSE }T

T{ S" name" JD ' JSON-COUNT CATCH NIP NIP NIP -> -12 }T
T{ S" born" JD ' JSON$@ CATCH NIP NIP NIP -> -12 }T
T{ S" name" JD ' JSONF@ CATCH NIP NIP NIP -> -12 }T
T{ S" none" JD ' JSONF@ CATCH NIP NIP NIP -> -12 }T
T{ 0 S" langs" JD ' JSON-KEY@ CATCH NIP NIP NIP NIP -> -12 }T
T{ 8 S" " JD ' JSON-KEY@ CATCH NIP NIP NIP NIP -> -24 }T
T{ -1 S" " JD ' JSON-KEY@ CATCH NIP NIP NIP NIP -> -24 }T
T{ 0 S" " S" {}" S>JSON DUP >R ' JSON-KEY@ CATCH NIP NIP NIP NIP R> FREE -> -24 0 }T
T{ -1 5 JD ' JSON@ CATCH NIP NIP NIP -> -9 }T
T{ S" " 0 ' JSON@ CATCH NIP NIP NIP -> -269 }T
T{ TABLE S" " 2 PICK ' JSON-TYPE CATCH NIP NIP NIP SWAP FREE -> -269 0 }T
T{ S" 1" S>JSON DUP FREE THROW S" " ROT ' JSON@ CATCH NIP NIP NIP -> -269 }T
T{ S" 1" S>JSON DUP FREE SWAP FREE -> 0 -60 }T
T{ S" 1" S>JSON DUP ' @ CATCH NIP SWAP FREE -> -9 0 }T
T{ S" {}" S>JSON DUP >R S" x" ROT ' TABLE@ CATCH NIP NIP NIP R> FREE -> -269 0 }T
T{ S" 1" S>JSON DUP FREE THROW 1 ALLOCATE THROW  DUP S" " ROT ' JSON? CATCH NIP NIP NIP  ROT S" " ROT ' JSON? CATCH NIP NIP NIP  ROT FREE -> -269 -269 0 }T
T{ ' S>JSON CATCH -> -4 }T
T{ S" " JD ' JSON-KEY@ CATCH NIP NIP NIP -> -4 }T

T{ S\" [\"a\\\"b\", \"\\u0001\\u001f\", \"\\n\", \"\xE9\", 1E5, -0.0, {}, [], true]" S>JSON >R S" " R@ JSON>S S\" [\"a\\\"b\",\"\\u0001\\u001f\",\"\\n\",\"\xE9\",1E5,-0.0,{},[],true]" STR= R> FREE THROW -> TRUE }T

: SUM-I ( j -- n )  0 SWAP S" " 2 PICK JSON-COUNT 0 ?DO I S" [%d].i" FORMAT 2 PICK JSON@ UNDER+ LOOP DROP ;

TESTING EACH-JSON

VARIABLE VISITED
: VISIT ( addr u -- )  VISITED $+! S" |" VISITED $+! ;
: VISITS ( addr u j -- addr2 u2 )  S" " VISITED $! ['] VISIT EACH-JSON VISITED $@ ;
: COLLECTED ( addr u j -- i*x )  [: JP JSON@ ;] EACH-JSON ;

S\" {\"k.[\\\"\\\\\":1}" S>JSON CONSTANT KJ

T{ S" langs" JD VISITS S" langs[0]|langs[1]|" STR= -> TRUE }T
T{ S" " JD VISITS S" name|born|langs|ok|no|none|price|nested|" STR= -> TRUE }T
T{ S" nested.deep" JD VISITS S" nested.deep[0]|nested.deep[1]|" STR= S" nested.deep[0]" JD VISITS S" nested.deep[0][0]|nested.deep[0][1]|" STR= -> TRUE TRUE }T
T{ S" " JP VISITS S\" [\"a.b\"]|q\"k|[\"\"]|x|w]|" STR= -> TRUE }T
T{ S\" [\"a.b\"]" JP VISITS S\" [\"a.b\"].c|" STR= S\" [\"a.b\"].c" JP VISITS S\" [\"a.b\"].c[0]|[\"a.b\"].c[1]|" STR= -> TRUE TRUE }T
T{ S" " KJ VISITS S\" [\"k.[\\\"\\\\\"]|" STR= S\" [\"k.[\\\"\\\\\"]" KJ JSON@ -> TRUE 1 }T
T{ S" []" S>JSON >R S" " R@ VISITS NIP R> FREE S" {}" S>JSON >R S" " R@ VISITS NIP R> FREE -> 0 0 0 0 }T
T{ S" name" JD ' VISIT ' EACH-JSON CATCH NIP NIP NIP NIP S" nope" JD ' VISIT ' EACH-JSON CATCH NIP NIP NIP NIP -> -12 -272 }T
T{ S" x[" JD ' VISIT ' EACH-JSON CATCH NIP NIP NIP NIP S" " 0 ' VISIT ' EACH-JSON CATCH NIP NIP NIP NIP -> -271 -269 }T
T{ S" langs" JD 0 ' EACH-JSON CATCH NIP NIP NIP NIP -> -256 }T
T{ S" " JD ' EACH-JSON CATCH NIP NIP NIP -> -4 }T
T{ S\" [\"a.b\"].c" JP COLLECTED -> 10 20 }T
T{ VISITED $FREE KJ FREE -> 0 }T

TESTING READ-JSON EACH-JSON-VALUE

REQUIRE iotest

VARIABLE SEEN
VARIABLE SEEN-WHY
VARIABLE WHOLE
VARIABLE WHOLE-WHY
VARIABLE LENT
CREATE LATE-MARK CHAR 1 , BL , $FEFF ,
S" [1]" S>FILE VALUE SPARE

: JSON+ ( json -- )  S" " ROT JSON>S SEEN $+!  S" |" SEEN $+! ;
: FAILED ( n -- n )  DUP IF  DUP ERROR$ SEEN-WHY $!  THEN ;
: SAID-SO? ( addr u -- flag )  SEEN-WHY $@ 2SWAP SEARCH NIP NIP ;
: STREAM-OF ( addr u -- fileid )  S>FILE DUP CLOSE-LATER DROP ;
: DRIPPING ( addr u -- fileid )  STREAM-OF 1 OPEN-TRICKLE THROW DUP CLOSE-LATER DROP ;
: GATHERED ( i*x xt -- addr u )  S" " SEEN $!  SCOPE-EXECUTE  SEEN $@ ;
: VALUES-OF ( addr u -- )  STREAM-OF ['] JSON+ EACH-JSON-VALUE ;
: DRIPPED-VALUES ( addr u -- )  DRIPPING ['] JSON+ EACH-JSON-VALUE ;
: VALUES-IN ( addr u -- addr2 u2 )  ['] VALUES-OF GATHERED ;
: STREAM-ERROR ( addr u xt -- n )  S" " SEEN $!  ['] SCOPE-EXECUTE CATCH  DUP IF  NIP NIP NIP  THEN  FAILED ;
: VALUES-ERROR ( addr u -- n )  ['] VALUES-OF STREAM-ERROR ;
: WHOLE-TEXT ( addr u -- addr2 u2 )  S>JSON >R  S" " R@ JSON>S WHOLE $!  S" |" WHOLE $+!  R> FREE THROW  WHOLE $@ ;
: SAME-VALUE? ( addr u -- flag )  2DUP WHOLE-TEXT 2SWAP VALUES-IN STR= ;
: SAME-ERROR? ( addr u -- flag )
    S" " SEEN-WHY $!  2DUP BAD? FAILED >R  SEEN-WHY $@ WHOLE-WHY $!
    VALUES-ERROR R> =  SEEN-WHY $@ WHOLE-WHY $@ STR=  AND ;

T{ S\" 1 [2] {\"a\":3}\n\"s\" true null -0.5e1 false" VALUES-IN S\" 1|[2]|{\"a\":3}|\"s\"|true|null|-0.5e1|false|" STR= -> TRUE }T
T{ S" {}{}[][]" VALUES-IN S" {}|{}|[]|[]|" STR= -> TRUE }T
T{ S\" {\"a\" : [ 1 , 2 ] }\r\n[ ]" VALUES-IN S\" {\"a\":[1,2]}|[]|" STR= -> TRUE }T
T{ S\" \"a]\\\"}\" [\"[{\"]" VALUES-IN S\" \"a]\\\"}\"|[\"[{\"]|" STR= -> TRUE }T
T{ S" " VALUES-IN NIP S\"  \n\t\r " VALUES-IN NIP -> 0 0 }T
T{ MARKED 2 VALUES-IN S" 1|" STR= LATE-MARK 3 VALUES-ERROR S" line 1, column 3: expected a value." SAID-SO? -> TRUE -270 TRUE }T
T{ S\" {\"a\":[1,\"x\\\"y\"]}\n2 \"\xE9\"" ' DRIPPED-VALUES GATHERED S\" {\"a\":[1,\"x\\\"y\"]}|2|\"\xE9\"|" STR= -> TRUE }T
T{ 1000 NEST VALUES-IN NIP -> 2001 }T
T{ 1001 NEST VALUES-ERROR S" line 1, column 1001: arrays and objects nested more than 1000 deep." SAID-SO? NESTING $FREE -> -270 TRUE }T

T{ S" [1, 2" VALUES-ERROR S" Requires the rest of the JSON value that starts at line 1, column 1, but the file ends at line 1, column 6." SAID-SO? -> -39 TRUE }T
T{ S\" {\"a\": \"open}" VALUES-ERROR S" but the file ends at line 1, column 13." SAID-SO? -> -39 TRUE }T
T{ S\" 7\n  {\"a\":\n" VALUES-ERROR S" starts at line 2, column 3, but the file ends at line 3, column 1." SAID-SO? SEEN $@ S" 7|" STR= -> -39 TRUE TRUE }T
T{ S" t" VALUES-ERROR S" fals" VALUES-ERROR S" [nul" VALUES-ERROR S" -" VALUES-ERROR S" 1." VALUES-ERROR S" [1e+" VALUES-ERROR -> -39 -39 -39 -39 -39 -39 }T
T{ S\" [\"\\" VALUES-ERROR S\" [\"\\u" VALUES-ERROR S\" [\"\\u00e" VALUES-ERROR S" {" VALUES-ERROR S\" {\"a\"" VALUES-ERROR S\" [{\"a\":1}," VALUES-ERROR -> -39 -39 -39 -39 -39 -39 }T
T{ S" 4" VALUES-IN S" 4|" STR= S" tru " VALUES-ERROR S" [tx" VALUES-ERROR S\" [\"\\u00g" VALUES-ERROR S" [1 2" VALUES-ERROR S\" {\"a\" 1" VALUES-ERROR -> TRUE -270 -270 -270 -270 -270 }T
T{ S" [tx]" VALUES-ERROR S" line 1, column 2: expected a value." SAID-SO? -> -270 TRUE }T
T{ S\" 1\n[1 2]" VALUES-ERROR S" line 2, column 4: expected , or ] after the item." SAID-SO? -> -270 TRUE }T
T{ S\" {\"a\":1}\n {\"b\":2,}" VALUES-ERROR S" line 2, column 9: expected a key in double quotes." SAID-SO? -> -270 TRUE }T
T{ S" {} x" VALUES-ERROR S" line 1, column 4:" SAID-SO? S" ]" VALUES-ERROR S" line 1, column 1:" SAID-SO? -> -270 TRUE -270 TRUE }T

T{ S" ]" SAME-ERROR? S" {,}" SAME-ERROR? S" [1,]" SAME-ERROR? S" [,1]" SAME-ERROR? S\" {\"a\"}" SAME-ERROR? S\" {\"a\":}" SAME-ERROR? S\" {\"a\":1,}" SAME-ERROR? -> TRUE TRUE TRUE TRUE TRUE TRUE TRUE }T
T{ S" {a:1}" SAME-ERROR? S" [1 2]" SAME-ERROR? S\" {\"a\" 1}" SAME-ERROR? S" 01" SAME-ERROR? S" .5" SAME-ERROR? S" +1" SAME-ERROR? S" -01" SAME-ERROR? -> TRUE TRUE TRUE TRUE TRUE TRUE TRUE }T
T{ S" True" SAME-ERROR? S" NaN" SAME-ERROR? S" 'a'" SAME-ERROR? S\" \"\\x\"" SAME-ERROR? S\" \"\\u12\"" SAME-ERROR? S\" \"\\u12g4\"" SAME-ERROR? S\" \"a\tb\"" SAME-ERROR? S\" \"a\nb\"" SAME-ERROR? -> TRUE TRUE TRUE TRUE TRUE TRUE TRUE TRUE }T
T{ S\" [1,\n  2,\n  x]" SAME-ERROR? S\" {\"a\":\n{\"b\":[1,]}}" SAME-ERROR? S\" [\"😀\", x]" SAME-ERROR? 1001 NEST SAME-ERROR? NESTING $FREE -> TRUE TRUE TRUE TRUE }T
T{ S\" [\"😀\", x]" VALUES-ERROR S" line 1, column 7:" SAID-SO? -> -270 TRUE }T
T{ S\" {\"name\":\"Ada\",\"langs\":[\"en\",\"fr\"],\"ok\":true,\"none\":null,\"price\":2.5,\"nested\":{\"deep\":[[1,2],[3]]}}" SAME-VALUE? -> TRUE }T
T{ S\" [\"a\\\"b\", \"\\u0001\\u001f\", \"\\n\", \"\xE9\", 1E5, -0.0, {}, [], true]" SAME-VALUE? S\" \"\\ud83d\\ude00\\ud83d\\u0000\"" SAME-VALUE? -> TRUE TRUE }T
T{ S" [123456789012345678901234567890, 1e400, -0.5e-3]" SAME-VALUE? S\" {\"a\":1,\"b\":2,\"a\":3}" SAME-VALUE? 1000 NEST SAME-VALUE? -> TRUE TRUE TRUE }T

: AFTER ( addr u -- addr2 u2 )  STREAM-OF  DUP READ-JSON DROP FREE THROW  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP ;
: READ-END ( addr u -- json flag )  STREAM-OF READ-JSON ;
: READ-ALL ( addr u -- n )  STREAM-OF 0 SWAP  BEGIN  DUP READ-JSON  WHILE  FREE THROW  1 UNDER+  REPEAT  2DROP ;
: FIRST-ITEM ( addr u -- n )  STREAM-OF READ-JSON DROP  DUP >R  S" [0]" ROT JSON@  R> FREE THROW ;
: READ-ERROR ( addr u -- n )  [: STREAM-OF READ-JSON 2DROP ;] STREAM-ERROR ;

T{ S\" {\"a\":1} rest" ' AFTER SCOPE-EXECUTE S"  rest" STR= -> TRUE }T
T{ S" 42,x" ' AFTER SCOPE-EXECUTE S" ,x" STR= S\" \"s\"x" ' AFTER SCOPE-EXECUTE S" x" STR= S" true]" ' AFTER SCOPE-EXECUTE S" ]" STR= -> TRUE TRUE TRUE }T
T{ S\"  \n " ' READ-END SCOPE-EXECUTE S" " ' READ-END SCOPE-EXECUTE -> 0 FALSE 0 FALSE }T
T{ S\" {\"n\":1}\n{\"n\":2}\n{\"n\":3}\n" ' READ-ALL SCOPE-EXECUTE MARKED 2 ' READ-ALL SCOPE-EXECUTE -> 3 1 }T
T{ S" [7]" ' FIRST-ITEM SCOPE-EXECUTE -> 7 }T
T{ S" [1, 2" READ-ERROR S" ends at line 1, column 6." SAID-SO? S" [1 2]" READ-ERROR S" line 1, column 4:" SAID-SO? -> -39 TRUE -270 TRUE }T
T{ ' READ-JSON CATCH 12345 ' READ-JSON CATCH NIP -> -4 -37 }T

: FAILING-VALUES ( addr u -- )  STREAM-OF 3 -70 OPEN-FAILING THROW DUP CLOSE-LATER DROP  ['] JSON+ EACH-JSON-VALUE ;
: ENCODED-VALUES ( addr u -- )  >UTF8 STREAM-OF UTF8 OPEN-TEXT THROW DUP CLOSE-LATER DROP  ['] JSON+ EACH-JSON-VALUE ;
: LENDING ( addr u xt -- )  >R STREAM-OF R> EACH-JSON-VALUE ;
: KEEP ( json -- )  LENT ! ;
: FREE-LENT ( json -- )  FREE LENT ! ;
: KEEP-AND-THROW ( json -- )  LENT !  97 THROW ;
: LENT-GONE? ( -- flag )  S" " LENT @ ['] JSON? CATCH NIP NIP NIP -269 = ;
: ADDED ( addr u -- n )  0 -ROT STREAM-OF [: S" " ROT JSON@ + ;] EACH-JSON-VALUE ;

T{ S" [1,2,3]" ' FAILING-VALUES STREAM-ERROR SEEN $@ NIP -> -70 0 }T
T{ S\" [\"café\"] \"日\"" ' ENCODED-VALUES GATHERED S\" [\"café\"]|\"日\"|" STR= -> TRUE }T
T{ S" [1]" ' KEEP ' LENDING SCOPE-EXECUTE LENT-GONE? -> TRUE }T
T{ S" [1]" ' FREE-LENT ' LENDING SCOPE-EXECUTE LENT @ -> -60 }T
T{ S" [1] [2]" ' KEEP-AND-THROW ' LENDING ' SCOPE-EXECUTE CATCH NIP NIP NIP NIP LENT-GONE? -> 97 TRUE }T
T{ S" 1 2 3" ' ADDED SCOPE-EXECUTE -> 6 }T
T{ ' JSON+ ' EACH-JSON-VALUE CATCH NIP SPARE 0 ' EACH-JSON-VALUE CATCH NIP NIP 12345 ' JSON+ ' EACH-JSON-VALUE CATCH NIP NIP -> -4 -256 -37 }T

TESTING EACH-JSON-ITEM

: ITEM+ ( addr u json -- )  >R SEEN $+!  S" =" SEEN $+!  R> JSON+ ;
: ITEMS-OF ( addr u addr2 u2 -- )  STREAM-OF ['] ITEM+ EACH-JSON-ITEM ;
: DRIPPED-ITEMS ( addr u addr2 u2 -- )  DRIPPING ['] ITEM+ EACH-JSON-ITEM ;
: ITEMS-IN ( addr u addr2 u2 -- addr3 u3 )  ['] ITEMS-OF GATHERED ;
: ITEMS-ERROR ( addr u addr2 u2 -- n )  S" " SEEN $!  ['] ITEMS-OF ['] SCOPE-EXECUTE CATCH  DUP IF  NIP NIP NIP NIP NIP  THEN  FAILED ;
: ITEMS-AGREE? ( addr u addr2 u2 -- flag )
    S" " SEEN-WHY $!  2DUP BAD? FAILED  SEEN-WHY $@ WHOLE-WHY $!  >R
    S" " SEEN-WHY $!  ITEMS-ERROR R> =  SEEN-WHY $@ WHOLE-WHY $@ STR=  AND ;
: STATION ( -- addr u )  S\" {\"station\":\"ws-07\",\"readings\":[{\"temp\":21},{\"temp\":-3}],\"notes\":{\"a.b\":[1,{\"c\":[]}],\"\":true,\"q\\\"\":null}}" ;

T{ S" readings" STATION ITEMS-IN S\" readings[0]={\"temp\":21}|readings[1]={\"temp\":-3}|" STR= -> TRUE }T
T{ S" notes" STATION ITEMS-IN S\" notes[\"a.b\"]=[1,{\"c\":[]}]|notes[\"\"]=true|notes.q\"=null|" STR= -> TRUE }T
T{ S\" notes[\"a.b\"]" STATION ITEMS-IN S\" notes[\"a.b\"][0]=1|notes[\"a.b\"][1]={\"c\":[]}|" STR= -> TRUE }T
T{ S\" notes[\"a.b\"][1].c" STATION ITEMS-IN NIP -> 0 }T
T{ S" " STATION ITEMS-IN S\" station=\"ws-07\"|readings=[{\"temp\":21},{\"temp\":-3}]|notes={\"a.b\":[1,{\"c\":[]}],\"\":true,\"q\\\"\":null}|" STR= -> TRUE }T
T{ S" readings" STATION ' DRIPPED-ITEMS GATHERED S" readings" STATION ITEMS-IN STR= -> TRUE }T
T{ S" [*]" S" [[1,2],[],[3]] [[4]]" ITEMS-IN S" [0][0]=1|[0][1]=2|[2][0]=3|[0][0]=4|" STR= -> TRUE }T
T{ S" [*].r[*]" S\" [{\"r\":[[1],[2,3]]},{\"r\":[]}]" ITEMS-IN S" [0].r[0][0]=1|[0].r[1][0]=2|[0].r[1][1]=3|" STR= -> TRUE }T
T{ S" [1]" S" [[9],[8,7],[6]]" ITEMS-IN S" [1][0]=8|[1][1]=7|" STR= -> TRUE }T
T{ S" a" S\" {\"a\":[1],\"b\":[0],\"a\":[2]}" ITEMS-IN S" a[0]=1|a[0]=2|" STR= -> TRUE }T
T{ S" " S\" {\"x\":1}\n[2]\n{}" ITEMS-IN S" x=1|[0]=2|" STR= -> TRUE }T

T{ S" a[2]" S\" {\"a\":[[9],[8]]}" ITEMS-ERROR S" Requires a[2] to exist, but a has 2 items." SAID-SO? -> -272 TRUE }T
T{ S" a.b" S\" {\"a\":{\"c\":1}}" ITEMS-ERROR S" Requires a.b to exist." SAID-SO? -> -272 TRUE }T
T{ S" a.b" S\" {\"a\":[1]}" ITEMS-ERROR S" Requires a to be an object, not an array." SAID-SO? -> -272 TRUE }T
T{ S" [0]" S" {}" ITEMS-ERROR S" Requires the document to be an array, not an object." SAID-SO? -> -272 TRUE }T
T{ S" x" S" 3" ITEMS-ERROR S" Requires the document to be an object, not 3." SAID-SO? -> -272 TRUE }T
T{ S" a" S\" {\"a\":5}" ITEMS-ERROR S" Requires a to be an array or an object, not 5." SAID-SO? -> -12 TRUE }T
T{ S" [*]" S" [[1],2]" ITEMS-ERROR S" Requires [1] to be an array or an object, not 2." SAID-SO? SEEN $@ S" [0][0]=1|" STR= -> -12 TRUE TRUE }T
T{ S" " S" 42" ITEMS-ERROR S" [*]" S" {}" ITEMS-ERROR S" a[" S" {}" ITEMS-ERROR S" [*" S" []" ITEMS-ERROR -> -12 -272 -271 -271 }T
T{ S" a" S\" {\"a\":[1,2" ITEMS-ERROR S" ends at line 1, column 10." SAID-SO? SEEN $@ S" a[0]=1|a[1]=2|" STR= -> -39 TRUE TRUE }T
T{ S" a" S\" {\"a\":[1,2],\"b\":[1 2]}" ITEMS-ERROR S" line 1, column 19: expected , or ] after the item." SAID-SO? -> -270 TRUE }T
T{ S" a" S\" {\"a\":[1],\"b\":tru}" ITEMS-ERROR S" line 1, column 14: expected a value." SAID-SO? -> -270 TRUE }T
T{ S" a" S\" {\"b\":[1,{]}" ITEMS-ERROR S" line 1, column 10: expected a key in double quotes." SAID-SO? -> -270 TRUE }T
T{ S" a" S\" {\"a\" [1]}" ITEMS-ERROR S" line 1, column 6: expected : after the key." SAID-SO? -> -270 TRUE }T
T{ S" a" S\" {\"a\":[1]\"b\"}" ITEMS-ERROR S" line 1, column 9: expected , or } after the value." SAID-SO? -> -270 TRUE }T
T{ S" a" S\" {\"a\":[1,]}" ITEMS-ERROR S" line 1, column 9: expected a value." SAID-SO? -> -270 TRUE }T
T{ S" a" S\" {\"\\x\":1}" ITEMS-AGREE? S" a" S\" {\"a\":[01]}" ITEMS-AGREE? S" a" S\" {\"a\":01}" ITEMS-AGREE? S" a.b" S\" {\"a\":5x}" ITEMS-AGREE? -> TRUE TRUE TRUE TRUE }T
T{ S" a" S\" {\"b\":[1x],\"a\":[]}" ITEMS-AGREE? S" a" S\" {\"b\":truex,\"a\":[]}" ITEMS-AGREE? S" [*]" S" [[1],[2]3]" ITEMS-AGREE? S" a" S\" {\"a\":[1,\n  2,\n  -]}" ITEMS-AGREE? -> TRUE TRUE TRUE TRUE }T
T{ S" a" S" {" ITEMS-ERROR S" a" S\" {\"a\"" ITEMS-ERROR S" a" S\" {\"a\":" ITEMS-ERROR S" a" S\" {\"a\":[" ITEMS-ERROR S" a" S\" {\"b\":{\"c\":[1," ITEMS-ERROR -> -39 -39 -39 -39 -39 }T
T{ S" a" 999 NEST S\" {\"a\":%s}" FORMAT ITEMS-ERROR NESTING $FREE -> 0 }T
T{ S" a" 1000 NEST S\" {\"a\":%s}" FORMAT ITEMS-ERROR S" line 1, column 1005: arrays and objects nested more than 1000 deep." SAID-SO? NESTING $FREE -> -270 TRUE }T
T{ S" b" 1000 NEST S\" {\"a\":%s,\"b\":[]}" FORMAT ITEMS-ERROR S" line 1, column 1005: arrays and objects nested more than 1000 deep." SAID-SO? NESTING $FREE -> -270 TRUE }T

: KEEP-ITEM ( addr u json -- )  LENT !  2DROP ;
: KEEP-ITEMS ( addr u addr2 u2 -- )  STREAM-OF ['] KEEP-ITEM EACH-JSON-ITEM ;
: SUMMED ( addr u -- n )  0 -ROT STREAM-OF  S" " ROT [: >R 2DROP S" " R> JSON@ + ;] EACH-JSON-ITEM ;

T{ S" a" S\" {\"a\":[1]}" ' KEEP-ITEMS SCOPE-EXECUTE LENT-GONE? -> TRUE }T
T{ S" [1,2,3] [4]" ' SUMMED SCOPE-EXECUTE -> 10 }T
T{ S" a" SPARE 0 ' EACH-JSON-ITEM CATCH NIP NIP NIP NIP S" a" 12345 ' ITEM+ ' EACH-JSON-ITEM CATCH NIP NIP NIP NIP -> -256 -37 }T
T{ ' ITEM+ ' EACH-JSON-ITEM CATCH NIP -1 5 SPARE ' ITEM+ ' EACH-JSON-ITEM CATCH NIP NIP NIP NIP -> -4 -9 }T
T{ SPARE CLOSE-FILE SEEN $FREE SEEN-WHY $FREE WHOLE $FREE WHOLE-WHY $FREE -> 0 }T

TESTING JSON{ }JSON JSON[ ]JSON JSON-KEY JSON$ JSON# JSONF# JSON-FLAG JSON-TEXT

VARIABLE OUT
: WROTE ( -- addr u )  OUT $@ ;
: CLEAR-OUT ( -- )  OUT $FREE ;

T{ OUT JSON{ OUT }JSON WROTE S" {}" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON[ OUT ]JSON WROTE S" []" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON{ S" a" OUT JSON-KEY 1 OUT JSON# S" b" OUT JSON-KEY OUT JSON[ OUT JSON[ OUT ]JSON OUT JSON{ OUT }JSON S" x" OUT JSON$ OUT ]JSON OUT }JSON WROTE S\" {\"a\":1,\"b\":[[],{},\"x\"]}" STR= CLEAR-OUT -> TRUE }T
T{ 42 OUT JSON# WROTE S" 42" STR= CLEAR-OUT -> TRUE }T
T{ S" hi" OUT JSON$ WROTE S\" \"hi\"" STR= CLEAR-OUT -> TRUE }T
T{ HEX OUT JSON[ FF OUT JSON# -1 OUT JSON# OUT ]JSON DECIMAL WROTE S" [255,-1]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON[ -9223372036854775808 OUT JSON# 9223372036854775807 OUT JSON# OUT ]JSON WROTE S" [-9223372036854775808,9223372036854775807]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON[ 2.5E0 OUT JSONF# 1E100 OUT JSONF# 0.1E0 OUT JSONF# -0E0 OUT JSONF# 1E-7 OUT JSONF# 3E0 OUT JSONF# OUT ]JSON WROTE S" [2.5,1E+100,0.1,-0,1E-07,3]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON[ TRUE OUT JSON-FLAG 0 OUT JSON-FLAG 5 OUT JSON-FLAG OUT ]JSON WROTE S" [true,false,true]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON[ S"  null " OUT JSON-TEXT S\" \n{ \"x\" : [ 1 ] }\n" OUT JSON-TEXT S" 123456789012345678901234567890" OUT JSON-TEXT OUT ]JSON WROTE S\" [null,{ \"x\" : [ 1 ] },123456789012345678901234567890]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON{ S\" a\"b\\c\n" OUT JSON-KEY S\" \t\x01\xE9" OUT JSON$ OUT }JSON WROTE S\" {\"a\\\"b\\\\c\\n\":\"\\t\\u0001\xE9\"}" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON[ S" [{" OUT JSON$ S" ]}" OUT JSON$ OUT ]JSON WROTE S\" [\"[{\",\"]}\"]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON[ S" nested" JD JSON>S OUT JSON-TEXT OUT ]JSON WROTE S\" [{\"deep\":[[1,2],[3]]}]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON{ S" n" OUT JSON-KEY 7 OUT JSON# S" s" OUT JSON-KEY S\" a\"b" OUT JSON$ OUT }JSON WROTE S>JSON >R S" s" R@ JSON$@ S\" a\"b" STR= S" n" R@ JSON@ R> FREE THROW CLEAR-OUT -> TRUE 7 }T

: BUILD ( n -- )  OUT JSON[ 0 ?DO OUT JSON{ S" i" OUT JSON-KEY I OUT JSON# OUT }JSON LOOP OUT ]JSON ;

T{ 1000 BUILD WROTE S>JSON >R S" " R@ JSON-COUNT S" [999].i" R@ JSON@ R@ SUM-I R> FREE THROW CLEAR-OUT -> 1000 999 499500 }T

T{ S" [1" OUT $! 2 OUT JSON# OUT ]JSON WROTE S" [1,2]" STR= CLEAR-OUT -> TRUE }T
T{ S\" {\"a\":" OUT $! 2 OUT JSON# OUT }JSON WROTE S\" {\"a\":2}" STR= CLEAR-OUT -> TRUE }T
T{ S\" [\"[{\\\"\"" OUT $! 2 OUT JSON# OUT ]JSON WROTE S\" [\"[{\\\"\",2]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON[ S" 1, 2" OUT $+! 3 OUT JSON# S"  " OUT $+! OUT ]JSON WROTE S" [1, 2,3 ]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON{ S" [" OUT $! 1 OUT JSON# OUT ]JSON WROTE S" [1]" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON{ OUT }JSON S\" \n" OUT $+! OUT JSON[ OUT ]JSON WROTE S\" {}\n[]" STR= CLEAR-OUT -> TRUE }T
T{ S" Result: " OUT $! OUT JSON[ OUT ]JSON WROTE S" Result: []" STR= CLEAR-OUT -> TRUE }T
T{ OUT JSON[ OUT $FREE OUT JSON{ OUT }JSON WROTE S" {}" STR= CLEAR-OUT -> TRUE }T

T{ S" OUT JSON{ 1 OUT JSON#" THROWN CLEAR-OUT -> -270 }T
T{ S\" OUT JSON{ S\" a\" OUT JSON-KEY S\" b\" OUT JSON-KEY" THROWN CLEAR-OUT -> -270 }T
T{ S\" OUT JSON{ S\" a\" OUT JSON-KEY OUT }JSON" THROWN CLEAR-OUT -> -270 }T
T{ S\" OUT JSON[ S\" a\" OUT JSON-KEY" THROWN CLEAR-OUT -> -270 }T
T{ S\" S\" a\" OUT JSON-KEY" THROWN CLEAR-OUT -> -270 }T
T{ S" OUT JSON[ OUT }JSON" THROWN CLEAR-OUT -> -270 }T
T{ S" OUT JSON{ OUT ]JSON" THROWN CLEAR-OUT -> -270 }T
T{ S" OUT }JSON" THROWN S" OUT ]JSON" THROWN CLEAR-OUT -> -270 -270 }T
T{ S" OUT JSON[ OUT ]JSON OUT ]JSON" THROWN CLEAR-OUT -> -270 }T
T{ S" 1 OUT JSON# 2 OUT JSON#" THROWN CLEAR-OUT -> -270 }T
T{ S" OUT JSON{ OUT }JSON OUT JSON[" THROWN CLEAR-OUT -> -270 }T
T{ S" OUT JSON[ 0E0 0E0 F/ OUT JSONF#" THROWN S" 1E0 0E0 F/ OUT JSONF#" THROWN S" -1E0 0E0 F/ OUT JSONF#" THROWN CLEAR-OUT -> -270 -270 -270 }T
T{ S\" OUT JSON[ S\" [1,\" OUT JSON-TEXT" THROWN S\" S\" \" OUT JSON-TEXT" THROWN S\" S\" 1 2\" OUT JSON-TEXT" THROWN CLEAR-OUT -> -270 -270 -270 }T
T{ OUT JSON[ 1 OUT JSON# S" OUT }JSON" THROWN 2 OUT JSON# OUT ]JSON WROTE S" [1,2]" STR= CLEAR-OUT -> -270 TRUE }T

CREATE BOGUS 12345 ,

T{ BOGUS ' JSON{ CATCH NIP -> -9 }T
T{ -1 ' JSON[ CATCH NIP -> -9 }T
T{ 1 BOGUS ' JSON# CATCH NIP NIP -> -9 }T
T{ OUT ' JSON# CATCH NIP -> -4 }T
T{ OUT ' JSONF# CATCH NIP -> -45 }T
T{ S" x" -1 ' JSON$ CATCH NIP NIP NIP -> -9 }T
T{ OUT WROTE NIP -> OUT 0 }T

TESTING WRITE-JSON

VARIABLE SENT
SENT $>FILE VALUE SINK

: SENT? ( addr u -- flag )  SENT $@ STR= ;
: READING ( n -- ior )  OUT JSON{  S" temp" OUT JSON-KEY OUT JSON#  OUT }JSON  OUT SINK WRITE-JSON ;
: WRITTEN-EACH ( n -- )  OUT JSON[  0 ?DO  OUT JSON{ S" i" OUT JSON-KEY I OUT JSON# OUT }JSON  OUT SINK WRITE-JSON THROW  LOOP  OUT ]JSON  OUT SINK WRITE-JSON THROW ;
: FAILED-WRITE ( -- ior )  SENT $>FILE DUP CLOSE-LATER DROP  1 -76 OPEN-FAILING THROW DUP CLOSE-LATER DROP  OUT SWAP WRITE-JSON ;

T{ S" " SENT $!  OUT JSON[ 1 OUT JSON# OUT SINK WRITE-JSON WROTE NIP S" [1" SENT? -> 0 0 TRUE }T
T{ 2 OUT JSON# OUT ]JSON OUT SINK WRITE-JSON WROTE NIP S\" [1,2]\n" SENT? -> 0 0 TRUE }T
T{ OUT JSON{ OUT }JSON OUT SINK WRITE-JSON  7 OUT JSON#  OUT SINK WRITE-JSON  S\" [1,2]\n{}\n7\n" SENT? -> 0 0 TRUE }T
T{ OUT SINK WRITE-JSON OUT SINK WRITE-JSON S\" [1,2]\n{}\n7\n" SENT? WROTE NIP -> 0 0 TRUE 0 }T
T{ S" " SENT $!  21 READING -3 READING S\" {\"temp\":21}\n{\"temp\":-3}\n" SENT? -> 0 0 TRUE }T
T{ S" " SENT $!  OUT JSON{ S" a" OUT JSON-KEY OUT SINK WRITE-JSON  S" b" OUT JSON$ OUT }JSON OUT SINK WRITE-JSON  S\" {\"a\":\"b\"}\n" SENT? -> 0 0 TRUE }T
T{ S" " SENT $!  OUT JSON[ OUT SINK WRITE-JSON  S" OUT }JSON" THROWN  S\" S\" k\" OUT JSON-KEY" THROWN  OUT ]JSON OUT SINK WRITE-JSON  S\" []\n" SENT? -> 0 -270 -270 0 TRUE }T
T{ S" " SENT $!  S" [1, 2" OUT $! OUT SINK WRITE-JSON  3 OUT JSON# OUT ]JSON OUT SINK WRITE-JSON  S\" [1, 2,3]\n" SENT? -> 0 0 TRUE }T
T{ S" " SENT $!  OUT JSON{ OUT }JSON S\" \n" OUT $+! OUT SINK WRITE-JSON  S\" [\"]\"" OUT $+! OUT SINK WRITE-JSON  S\" {}\n[\"]\"" SENT? -> 0 0 TRUE }T
T{ S" ,2]" OUT $+! OUT SINK WRITE-JSON  S\" {}\n[\"]\",2]\n" SENT? CLEAR-OUT -> 0 TRUE }T
T{ S" " SENT $!  1000 WRITTEN-EACH  SENT $@ S>JSON >R  S" " R@ JSON-COUNT R@ SUM-I  R> FREE THROW  WROTE NIP -> 1000 499500 0 }T
T{ S" " SENT $!  S" [" OUT $!  OUT SINK WRITE-JSON  OUT JSON{ OUT }JSON  OUT ]JSON  OUT SINK WRITE-JSON  SENT $@ VALUES-IN S" [{}]|" STR= -> 0 0 TRUE }T

T{ S" " SENT $!  OUT JSON[ 1 OUT JSON#  ' FAILED-WRITE SCOPE-EXECUTE  WROTE S" [1" STR=  S" [" SENT? -> -76 TRUE TRUE }T
T{ OUT 12345 WRITE-JSON WROTE S" [1" STR=  OUT ]JSON WROTE S" [1]" STR= CLEAR-OUT -> -75 TRUE TRUE }T
T{ OUT 12345 WRITE-JSON BOGUS SINK ' WRITE-JSON CATCH NIP NIP -1 SINK ' WRITE-JSON CATCH NIP NIP -> -75 -9 -9 }T
T{ OUT ' WRITE-JSON CATCH NIP ' WRITE-JSON CATCH -> -4 -4 }T
T{ SINK CLOSE-FILE SENT $FREE OUT WROTE NIP -> 0 OUT 0 }T

T{ JD FREE JP FREE JTWICE FREE -> 0 0 0 }T

ONLY FORTH

CR .( End of JSON tests) CR

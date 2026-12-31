REQUIRE tester.fth

TESTING XML WORD LIST

: XML-WID ( -- wid )  ALSO XML GET-ORDER OVER >R 0 DO DROP LOOP R> PREVIOUS ;
: COUNT-XML-NAME ( n nt -- n+1 flag )  DROP 1+ TRUE ;
: EMPTY-ORDER-XML ( -- n )  GET-ORDER 0 SET-ORDER ['] XML CATCH >R SET-ORDER R> ;

T{ S" S>XML" FIND-NAME -> 0 }T
T{ [DEFINED] S>XML -> FALSE }T
T{ S" XML" FORTH-WORDLIST SEARCH-WORDLIST NIP -> -1 }T
T{ S" S>XML" XML-WID SEARCH-WORDLIST NIP -> -1 }T
T{ 0 ' COUNT-XML-NAME XML-WID TRAVERSE-WORDLIST -> 11 }T
T{ ALSO XML GET-ORDER PREVIOUS -> FORTH-WORDLIST XML-WID 2 }T
T{ ALSO XML ORDER PREVIOUS S" Search order: XML FORTH" MENTIONS -> TRUE }T
T{ EMPTY-ORDER-XML -> -50 }T
T{ S" HELP S>XML" THROWN S" Reads the XML text in the string" MENTIONS -> 0 TRUE }T

ALSO XML

TESTING an RSS feed

VARIABLE XS
: X+ ( addr u -- )  XS $+! ;
: X-DOC ( -- x )  XS $@ S>XML XS $FREE ;
: X-THROWN ( addr u -- n )  ['] S>XML CATCH DUP IF NIP NIP ELSE SWAP FREE THROW THEN ;
: X-TEXT ( addr1 u1 addr2 u2 -- addr3 u3 )  2SWAP S>XML DUP >R XML$@ R> FREE THROW ;

S\" <?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!-- a feed -->\n" XS $!
S\" <rss version=\"2.0\" xmlns:atom=\"http://www.w3.org/2005/Atom\" xmlns:media=\"http://search.yahoo.com/mrss/\">\n" X+
S\" <channel>\n  <title>Ian&apos;s News</title>\n  <link>https://example.com/</link>\n" X+
S\"   <atom:link href=\"https://example.com/feed\" rel=\"self\" type=\"application/rss+xml\"/>\n" X+
S\"   <item>\n    <title>First &amp; best</title>\n    <description><![CDATA[<p>Hello, <b>world</b></p>]]></description>\n" X+
S\"     <media:content url=\"https://example.com/a.jpg\" width=\"640\"/>\n    <pubDate>Mon, 14 Dec 2026 09:30:00 GMT</pubDate>\n  </item>\n" X+
S\"   <item>\n    <title>Caf&#233; &#x1F600;</title>\n    <?note ignore me?>\n    <description>Second</description>\n  </item>\n" X+
S\"   <item><title>Third</title></item>\n</channel>\n</rss>\n<!-- the end -->\n" X+
XS $@ SAVE-MEM 2CONSTANT FEED-TEXT
X-DOC CONSTANT FEED

T{ S" channel.title" FEED XML$@ S" Ian's News" STR= -> TRUE }T
T{ S" @version" FEED XML$@ S" 2.0" STR= -> TRUE }T
T{ S" channel.item" FEED XML-COUNT S" channel.*" FEED XML-COUNT S" " FEED XML-COUNT S" *" FEED XML-COUNT -> 3 6 1 1 }T
T{ S" channel.item[0].title" FEED XML$@ S" First & best" STR= -> TRUE }T
T{ S" channel.item.title" FEED XML$@ S" First & best" STR= -> TRUE }T
T{ S" channel.item[0].description" FEED XML$@ S" <p>Hello, <b>world</b></p>" STR= -> TRUE }T
T{ S" channel.item[1].title" FEED XML$@ S" Café 😀" STR= -> TRUE }T
T{ S" channel.item[2].title" FEED XML$@ S" Third" STR= -> TRUE }T
T{ S" channel.item[1].description" FEED XML$@ S" Second" STR= -> TRUE }T
T{ S" channel.item[1]" FEED XML$@ S\" \n    Café 😀\n    \n    Second\n  " STR= -> TRUE }T
T{ S" channel.item[0].pubDate" FEED XML$@ S>TIME? NIP -> TRUE }T
T{ S" channel.*[1]" FEED XML$@ S" https://example.com/" STR= S" *.*[5].title" FEED XML$@ S" Third" STR= -> TRUE TRUE }T

TESTING attributes and namespaces

T{ S" channel.atom:link.@href" FEED XML$@ S" https://example.com/feed" STR= -> TRUE }T
T{ S" channel.atom:link.@rel" FEED XML$@ S" self" STR= -> TRUE }T
T{ S" channel.item[0].media:content.@width" FEED XML$@ S" 640" STR= -> TRUE }T
T{ S" @xmlns:atom" FEED XML$@ S" http://www.w3.org/2005/Atom" STR= -> TRUE }T
T{ S" channel.link.@href" FEED XML? S" channel.atom:link.@href" FEED XML? S" channel.link" FEED XML? S" channel.atom:link" FEED XML? -> FALSE TRUE TRUE TRUE }T
T{ 2 S" channel" FEED XML-NAME@ S" atom:link" STR= 1 S" channel.item[0]" FEED XML-NAME@ S" description" STR= -> TRUE TRUE }T

VARIABLE ATOM
S\" <feed xmlns=\"http://www.w3.org/2005/Atom\" xml:lang=\"en\">\n <title type='text'>Atom &lt;Feed&gt;</title>\n" ATOM $!
S\" <entry><title>One</title><link href=\"https://example.com/1\" rel='alternate'/></entry>\n" ATOM $+!
S\" <entry><title>Two</title><link href='https://example.com/2'/></entry>\n</feed>" ATOM $+!
ATOM $@ S>XML CONSTANT ATOM-DOC
ATOM $FREE

T{ S" title" ATOM-DOC XML$@ S" Atom <Feed>" STR= S" title.@type" ATOM-DOC XML$@ S" text" STR= -> TRUE TRUE }T
T{ S" entry" ATOM-DOC XML-COUNT S" entry[1].link.@href" ATOM-DOC XML$@ S" https://example.com/2" STR= -> 2 TRUE }T
T{ S" @xml:lang" ATOM-DOC XML$@ S" en" STR= S" @xmlns" ATOM-DOC XML$@ S" http://www.w3.org/2005/Atom" STR= -> TRUE TRUE }T
T{ S" channel" ATOM-DOC XML? S" feed" ATOM-DOC XML? -> FALSE FALSE }T

T{ S\" <a b=\"1&#10;2&#x9;3\r\n4\t5\" c='x\"y' d=\"it's\" e=\"&lt;&amp;&gt;&quot;&apos;\" f=\"\"/>" S>XML CONSTANT ATTRS -> }T
T{ S" @b" ATTRS XML$@ S\" 1\n2\t3 4 5" STR= -> TRUE }T
T{ S" @c" ATTRS XML$@ S\" x\"y" STR= S" @d" ATTRS XML$@ S" it's" STR= -> TRUE TRUE }T
T{ S" @e" ATTRS XML$@ S\" <&>\"'" STR= S" @f" ATTRS XML$@ NIP -> TRUE 0 }T
T{ S" @B" ATTRS XML? S" " ATTRS XML$@ NIP S" *" ATTRS ' XML-COUNT CATCH NIP NIP NIP -> FALSE 0 -282 }T
T{ 0 S" " ATTRS ' XML-NAME@ CATCH NIP NIP NIP NIP -> -24 }T

TESTING CDATA entities and the DOCTYPE

T{ S\" <a>x<![CDATA[ <&amp;> ]]>y<![CDATA[]]>z</a>" S" " X-TEXT S" x <&amp;> yz" STR= -> TRUE }T
T{ S" <a><p>x<b>y</b>z</p><q><r>1<s>2<t>3</t>4</s>5</r>6</q></a>" S" " X-TEXT S" xyz123456" STR= -> TRUE }T
T{ S\" <a>&lt;&gt;&amp;&quot;&apos; &#65;&#x42;&#x00E9;&#128512;</a>" S" " X-TEXT S\" <>&\"' ABé😀" STR= -> TRUE }T
T{ S\" <a>&nbsp;&copy;&lol9;</a>" S" " X-TEXT S" &nbsp;&copy;&lol9;" STR= -> TRUE }T
T{ S\" <a>1\r\n2\r3\n<![CDATA[4\r\n5\r]]></a>" S" " X-TEXT S\" 1\n2\n3\n4\n5\n" STR= -> TRUE }T
CREATE BOMMED 11 CHARS ALLOT
$FEFF BOMMED !  S" <a>bom</a>" BOMMED CHAR+ SWAP MOVE
T{ BOMMED 11 S" " X-TEXT S" bom" STR= -> TRUE }T

S\" <?xml version=\"1.0\"?>\n<!DOCTYPE lolz [\n <!ENTITY lol \"lol\">\n" XS $!
S\"  <!ENTITY lol2 \"&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;\">\n <!ENTITY lol3 \"&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;\">\n" X+
S\"  <!ENTITY file SYSTEM \"file:///etc/passwd\">\n <!-- ] > ' \" -->\n <!ATTLIST lolz kind CDATA 'a]>b'>\n]>\n" X+
S\" <lolz>&lol3; &file; &amp;</lolz>" X+
X-DOC CONSTANT LOLZ

T{ S" " LOLZ XML$@ S" &lol3; &file; &" STR= S" @kind" LOLZ XML? -> TRUE FALSE }T
T{ S\" <!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><html><p>hi</p></html>" S" p" X-TEXT S" hi" STR= -> TRUE }T

TESTING paths

S" <a><b>1</b><b>2</b><c><b>3</b></c><b>4</b><d.e>5</d.e><f-g:h>6</f-g:h><x><y><z>7</z></y></x></a>" S>XML CONSTANT PATHS

T{ S" b" PATHS XML$@ S" 1" STR= S" b[0]" PATHS XML$@ S" 1" STR= S" b[2]" PATHS XML$@ S" 4" STR= -> TRUE TRUE TRUE }T
T{ S" b" PATHS XML-COUNT S" c.b" PATHS XML-COUNT S" *" PATHS XML-COUNT -> 3 1 7 }T
T{ S" b[1]" PATHS XML-COUNT S" *[6]" PATHS XML-COUNT S" c.b[0]" PATHS XML-COUNT -> 1 1 1 }T
T{ S" b[3]" PATHS ' XML-COUNT CATCH NIP NIP NIP S" B" PATHS ' XML-COUNT CATCH NIP NIP NIP S" d.b" PATHS ' XML-COUNT CATCH NIP NIP NIP S" d.@e" PATHS ' XML-COUNT CATCH NIP NIP NIP -> -282 -282 -282 -282 }T
T{ S\" [\"d.e\"]" PATHS XML$@ S" 5" STR= S" f-g:h" PATHS XML$@ S" 6" STR= -> TRUE TRUE }T
T{ S" x.y.z" PATHS XML$@ S" 7" STR= S\" x[\"y\"].z" PATHS XML$@ S" 7" STR= S\" x[\"y\"][0].z[0]" PATHS XML$@ S" 7" STR= -> TRUE TRUE TRUE }T
T{ S" *[2]" PATHS XML$@ S" 3" STR= S" *[3]" PATHS XML$@ S" 4" STR= S" *[6].*.*" PATHS XML$@ S" 7" STR= S" " PATHS XML$@ S" 1234567" STR= -> TRUE TRUE TRUE TRUE }T
T{ S" b[3]" PATHS XML? S" b[99999999999]" PATHS XML? S" d.e" PATHS XML? S" B" PATHS XML? -> FALSE FALSE FALSE FALSE }T
T{ S" b[2]" PATHS XML$@ S" 4" STR= S" b[0]" PATHS XML$@ S" 1" STR= S" b[1]" PATHS XML$@ S" 2" STR= S" c.b[0]" PATHS XML$@ S" 3" STR= S" b[2]" PATHS XML$@ S" 4" STR= S" b[1]" PATHS XML$@ S" 2" STR= -> TRUE TRUE TRUE TRUE TRUE TRUE }T

: BAD-PATH ( addr u -- n )  PATHS ['] XML? CATCH DUP IF NIP NIP NIP ELSE NIP THEN ;
T{ S" .b" BAD-PATH S" b." BAD-PATH S" b..c" BAD-PATH S" [0]" BAD-PATH S" b[]" BAD-PATH S" b[x]" BAD-PATH S" b[0" BAD-PATH -> -281 -281 -281 -281 -281 -281 -281 }T
T{ S" @" BAD-PATH S" b.@" BAD-PATH S" b@c" BAD-PATH S\" [\"\"]" BAD-PATH S\" [\"b\"" BAD-PATH S" b.[0]" BAD-PATH -> -281 -281 -281 -281 -281 -281 }T
T{ S" b.@c.d" BAD-PATH S" @c" BAD-PATH S" b[0].@c" BAD-PATH -> 0 0 0 }T

TESTING going through many elements

VARIABLE MANY
: MAKE-MANY ( n -- x )  S" <list>" MANY $! 0 ?DO I S" <n>%d</n><m/>" FORMAT MANY $+! LOOP S" </list>" MANY $+! MANY $@ S>XML MANY $FREE ;
: SUM-MANY ( x -- n )  0 S" n" 3 PICK XML-COUNT 0 ?DO I S" n[%d]" FORMAT 3 PICK XML$@ S>N? DROP + LOOP NIP ;

T{ 20000 MAKE-MANY CONSTANT MANY-DOC -> }T
T{ MANY-DOC SUM-MANY -> 199990000 }T
T{ S" *" MANY-DOC XML-COUNT S" m" MANY-DOC XML-COUNT -> 40000 20000 }T
T{ S" n[19999]" MANY-DOC XML$@ S" 19999" STR= S" n[0]" MANY-DOC XML$@ S" 0" STR= S" n[20000]" MANY-DOC XML? -> TRUE TRUE FALSE }T
T{ 39999 S" " MANY-DOC XML-NAME@ S" m" STR= 39998 S" " MANY-DOC XML-NAME@ S" n" STR= -> TRUE TRUE }T
T{ MANY-DOC FREE -> 0 }T

TESTING invalid XML

T{ S" <a><b></a>" X-THROWN S" <a>" X-THROWN S" " X-THROWN S" text" X-THROWN S" <a></a><b/>" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S" <a x='1' x='2'/>" X-THROWN S" <a x=1/>" X-THROWN S" <a>&foo</a>" X-THROWN S" <a>& b</a>" X-THROWN S" <a>&#0;</a>" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S" <a x='<'/>" X-THROWN S" <a><!-- x </a>" X-THROWN S" <a b='1'c='2'/>" X-THROWN S" <a></b>" X-THROWN S" <1a/>" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S" <a><!DOCTYPE x></a>" X-THROWN S" <a b='x/>" X-THROWN S" <a><![CDATA[x</a>" X-THROWN S" <a><?x</a>" X-THROWN S" <!DOCTYPE a [" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S" <a>&#xD800;</a>" X-THROWN S" <a>&#x110000;</a>" X-THROWN S" <a>&#99999999999;</a>" X-THROWN S" <a>&#x;</a>" X-THROWN S" <a>&#xFFFE;</a>" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S\" <a>\x01</a>" X-THROWN S\" <a b='\x01'/>" X-THROWN S" <a/><!DOCTYPE a>" X-THROWN S" <a>x</a >" X-THROWN S" <a/ >" X-THROWN -> -280 -280 -280 0 -280 }T
T{ S\" <a\n\tb = \"1\"\n/>" S" @b" X-TEXT S" 1" STR= S" <a>&#9;&#10;&#13;</a>" S" " X-TEXT S\" \t\n\r" STR= -> TRUE TRUE }T
T{ S" <a/>" X-THROWN S" <a></a>" X-THROWN S"  <a/> " X-THROWN S" <?pi?><!--c--><a/><!--d--><?e?>" X-THROWN -> 0 0 0 0 }T
T{ 0 -1 ' S>XML CATCH NIP NIP -> -9 }T

TESTING handles

T{ S" a" 0 ' XML$@ CATCH NIP NIP NIP -> -269 }T
T{ TABLE S" a" 2 PICK ' XML? CATCH NIP NIP NIP SWAP FREE THROW -> -269 }T
T{ 0 S" a" 0 ' XML-NAME@ CATCH NIP NIP NIP NIP -> -269 }T
T{ 0 -1 FEED ' XML$@ CATCH NIP NIP NIP -> -9 }T
T{ S" a" ' XML-COUNT CATCH NIP NIP -> -4 }T
T{ 1 S" a" FEED ' XML-NAME@ CATCH NIP NIP NIP NIP -> -282 }T
T{ FEED FREE ATOM-DOC FREE ATTRS FREE LOLZ FREE PATHS FREE -> 0 0 0 0 0 }T
T{ S" a" FEED ' XML? CATCH NIP NIP NIP -> -269 }T

REQUIRE iotest
MARKER XML-STREAM-FORGET

TESTING EACH-XML-EVENT

VARIABLE SEEN
VARIABLE KEPT
VARIABLE TOTAL
: SEEN+ ( addr u -- )  SEEN $+! ;
: RECORD ( addr u xml n -- )
    NIP  DUP XML-START = IF  DROP S" <" SEEN+ SEEN+ S" >" SEEN+ EXIT  THEN
    XML-END = IF  S" </" SEEN+ SEEN+ S" >" SEEN+ EXIT  THEN
    S" [" SEEN+ SEEN+ S" ]" SEEN+ ;
: EVENTS-OF ( fileid -- addr u )  S" " SEEN $!  ['] RECORD EACH-XML-EVENT  SEEN $@ ;
: EVENTS ( addr u -- addr2 u2 )  S>FILE DUP >R EVENTS-OF  R> CLOSE-FILE THROW ;
: TRICKLED ( addr u -- addr2 u2 )  S>FILE DUP >R  1 OPEN-TRICKLE THROW DUP >R  EVENTS-OF  R> CLOSE-FILE THROW  R> CLOSE-FILE THROW ;
: EVENTS-THROWN ( addr u -- n )  S" " SEEN $!  S>FILE DUP >R ['] RECORD ['] EACH-XML-EVENT CATCH DUP IF  NIP NIP  THEN  R> CLOSE-FILE THROW ;

T{ S" <a x='1'>hi &amp; <![CDATA[there]]><!-- c -->!<b/><c>t</c></a>" EVENTS S" <a>[hi & there!]<b></b><c>[t]</c></a>" STR= -> TRUE }T
T{ S" <a x='1'>hi &amp; <![CDATA[there]]><!-- c -->!<b/><c>t</c></a>" TRICKLED S" <a>[hi & there!]<b></b><c>[t]</c></a>" STR= -> TRUE }T
T{ S\" <list>\n  <item/>\n</list>\n" EVENTS S\" <list>[\n  ]<item></item>[\n]</list>" STR= -> TRUE }T
T{ S\" <a>1\r\n2\r3<![CDATA[4\r\n]]>&#65;&#x42;&nbsp;</a>" EVENTS S\" <a>[1\n2\n34\nAB&nbsp;]</a>" STR= -> TRUE }T
T{ S\" <?xml version=\"1.0\"?>\n<!DOCTYPE a [ <!ENTITY e \"x\"> ]>\n<!-- c --><a/><!-- d -->\n<?e?>\n" EVENTS S" <a></a>" STR= -> TRUE }T
T{ S" <city name='東京'>☔ and 😀</city>" TRICKLED S" <city>[☔ and 😀]</city>" STR= -> TRUE }T
T{ BOMMED 11 EVENTS S" <a>[bom]</a>" STR= -> TRUE }T
T{ S\" <a>\n  <b>\n  </c>\n</a>" EVENTS-THROWN SEEN $@ S\" <a>[\n  ]<b>[\n  ]" STR= -280 ERROR$ S" line 3, column 3: expected </b>." SEARCH NIP NIP -> -280 TRUE TRUE }T
T{ S" <a><b></b>" EVENTS-THROWN SEEN $@ S" <a><b></b>" STR= -39 ERROR$ S" Requires the rest of the XML, but the file ends at line 1, column 11, inside <a>." STR= -> -39 TRUE TRUE }T
T{ S" " EVENTS-THROWN S" <a/>x" EVENTS-THROWN S" <a/><" EVENTS-THROWN S" <a/><!--" EVENTS-THROWN S" <a/> <!-- --> " EVENTS-THROWN -> -39 -280 -39 -39 0 }T
T{ S" <a></" EVENTS-THROWN S" <a x='1'/" EVENTS-THROWN S" <a>&am" EVENTS-THROWN S" <a>&am;" EVENTS-THROWN S" <a x=1" EVENTS-THROWN -> -39 -39 -39 -39 -280 }T

: TEMPERATURE ( addr u xml n -- )  XML-TEXT = IF  S" @unit" ROT XML$@ SEEN+ S" :" SEEN+ SEEN+ S" ;" SEEN+  ELSE  DROP 2DROP  THEN ;
: KEEP-HANDLE ( addr u xml n -- )  DROP NIP NIP KEPT ! ;
: FREE-HANDLE ( addr u xml n -- )  DROP NIP NIP FREE ?DUP IF  KEPT !  THEN ;
: SAME-HANDLE ( addr u xml n -- )  NIP NIP  XML-START = IF  KEPT !  ELSE  KEPT @ <> IF  -1 KEPT !  THEN  THEN ;
: BOOM ( addr u xml n -- )  2DROP 2DROP 99 THROW ;
: EVENTS-WITH ( addr u xt -- n )  >R  S>FILE DUP R> ['] EACH-XML-EVENT CATCH DUP IF  NIP NIP  THEN  SWAP CLOSE-FILE THROW ;

T{ S" " SEEN $!  S" <readings><temp unit='C'>4.5</temp><temp unit='F'>40</temp></readings>" ' TEMPERATURE EVENTS-WITH  SEEN $@ S" C:4.5;F:40;" STR= -> 0 TRUE }T
T{ S" <a x='1'/>" ' KEEP-HANDLE EVENTS-WITH  S" @x" KEPT @ ' XML? CATCH NIP NIP NIP -> 0 -269 }T
T{ 0 KEPT !  S" <a/>" ' FREE-HANDLE EVENTS-WITH KEPT @ -> 0 -60 }T
T{ 0 KEPT !  S" <a/>" ' SAME-HANDLE EVENTS-WITH KEPT @ 0> -> 0 TRUE }T
T{ S" <a><b/></a>" ' BOOM EVENTS-WITH -> 99 }T
T{ 0 ' RECORD ' EACH-XML-EVENT CATCH NIP NIP  S" <a/>" S>FILE DUP >R 12345 ' EACH-XML-EVENT CATCH NIP NIP R> CLOSE-FILE THROW -> -37 -256 }T

: ADD-READING ( addr u xml n -- )  NIP XML-TEXT = IF  S>N? IF  TOTAL +!  ELSE  DROP  THEN  ELSE  2DROP  THEN ;
: READINGS ( n -- addr u )  S" <readings>" MANY $!  0 ?DO  I S\" <reading><t>%d</t></reading>\n" FORMAT MANY $+!  LOOP  S" </readings>" MANY $+!  MANY $@ ;
: TOTALED ( addr u -- n )  0 TOTAL !  ['] ADD-READING EVENTS-WITH THROW  TOTAL @ ;
: TRICKLE-TOTALED ( addr u -- n )  0 TOTAL !  S>FILE DUP >R  1 OPEN-TRICKLE THROW DUP >R  ['] ADD-READING EACH-XML-EVENT  R> CLOSE-FILE THROW  R> CLOSE-FILE THROW  TOTAL @ ;
: TIMED-EVENTS ( addr u -- n )  0 TOTAL !  S>FILE DUP >R  ['] ADD-READING 0 ['] EACH-XML-EVENT ['] TIMEOUT-EXECUTE CATCH DUP IF  NIP NIP NIP NIP  THEN  R> CLOSE-FILE THROW ;

T{ 20000 READINGS TOTALED -> 199990000 }T
T{ 2000 READINGS TRICKLE-TOTALED -> 1999000 }T
T{ 20000 READINGS TIMED-EVENTS -> -292 }T
T{ S" <a><b/></a>" S>FILE DUP >R  5 -70 OPEN-FAILING THROW DUP >R  ' RECORD ' EACH-XML-EVENT CATCH NIP NIP  R> CLOSE-FILE THROW  R> CLOSE-FILE THROW -> -70 }T
MANY $FREE

TESTING EACH-XML-ELEMENT

: ELEMENT+ ( xml -- )  S" " ROT XML$@ SEEN+ S" |" SEEN+ ;
: ELEMENTS ( addr u addr2 u2 -- addr3 u3 )  S" " SEEN $!  S>FILE DUP >R ['] ELEMENT+ EACH-XML-ELEMENT  R> CLOSE-FILE THROW  SEEN $@ ;
: ELEMENTS-THROWN ( addr u addr2 u2 -- n )  S" " SEEN $!  S>FILE DUP >R ['] ELEMENT+ ['] EACH-XML-ELEMENT CATCH DUP IF  NIP NIP NIP NIP  THEN  R> CLOSE-FILE THROW ;
: IDS ( xml -- )  S" @id" ROT XML$@ SEEN+  S" ," SEEN+ ;

S" <list><item>a</item><item>b<item>c</item></item><note>d</note></list>" SAVE-MEM 2CONSTANT SHOPPING
T{ S" item" SHOPPING ELEMENTS S" a|bc|" STR= -> TRUE }T
T{ S" *" SHOPPING ELEMENTS S" a|bc|d|" STR= S" " SHOPPING ELEMENTS S" abcd|" STR= S" item.item" SHOPPING ELEMENTS S" c|" STR= -> TRUE TRUE TRUE }T
T{ S" *.*" SHOPPING ELEMENTS S" c|" STR= S" note" SHOPPING ELEMENTS S" d|" STR= S" box" SHOPPING ELEMENTS NIP -> TRUE TRUE 0 }T
T{ S" channel.item.title" FEED-TEXT ELEMENTS S" First & best|Café 😀|Third|" STR= -> TRUE }T
T{ S\" [\"d.e\"]" S" <a><d.e>5</d.e><d>6</d></a>" ELEMENTS S" 5|" STR= S\" x[\"y\"]" S" <a><x><y>7</y></x></a>" ELEMENTS S" 7|" STR= -> TRUE TRUE }T
T{ S" " SEEN $!  S" row" S" <table><row id='r1'/><row id='r2'><cell/></row></table>" S>FILE DUP >R ' IDS EACH-XML-ELEMENT R> CLOSE-FILE THROW SEEN $@ S" r1,r2," STR= -> TRUE }T
T{ S" item[0]" SHOPPING ELEMENTS-THROWN S" @x" SHOPPING ELEMENTS-THROWN S" item.@x" SHOPPING ELEMENTS-THROWN S" item." SHOPPING ELEMENTS-THROWN S" .item" SHOPPING ELEMENTS-THROWN S" a..b" SHOPPING ELEMENTS-THROWN -> -281 -281 -281 -281 -281 -281 }T
T{ -281 ERROR$ S" Requires a path like channel.item, without an index or an attribute, not a..b." STR= -> TRUE }T
T{ S" item" S" <list><item>a</item><item>b</oops></list>" ELEMENTS-THROWN SEEN $@ S" a|" STR= -> -280 TRUE }T
T{ S" item" S" <list><item>a</item><item>b" ELEMENTS-THROWN SEEN $@ S" a|" STR= -> -39 TRUE }T

: COUNT-ELEMENT ( xml -- )  S" t" ROT XML$@ S>N? IF  TOTAL +!  ELSE  DROP  THEN ;
: KEEP-ELEMENT ( xml -- )  KEPT ! ;
: ELEMENTS-TOTALED ( addr u -- n )  0 TOTAL !  S>FILE >R  S" reading" R@ ['] COUNT-ELEMENT EACH-XML-ELEMENT  R> CLOSE-FILE THROW  TOTAL @ ;

T{ 20000 READINGS ELEMENTS-TOTALED -> 199990000 }T
T{ S" a" S" <list><a x='1'/></list>" S>FILE DUP >R ' KEEP-ELEMENT EACH-XML-ELEMENT R> CLOSE-FILE THROW  S" @x" KEPT @ ' XML? CATCH NIP NIP NIP -> -269 }T
MANY $FREE SEEN $FREE FEED-TEXT DROP FREE THROW SHOPPING DROP FREE THROW
XML-STREAM-FORGET

PREVIOUS

CR .( End of XML tests) CR

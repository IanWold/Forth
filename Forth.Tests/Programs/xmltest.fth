TESTING XML WORD LIST

: XML-WID ( -- wid ) ALSO XML GET-ORDER OVER >R 0 DO DROP LOOP R> PREVIOUS ;
: COUNT-XML-NAME ( n nt -- n+1 flag ) DROP 1+ TRUE ;
: EMPTY-ORDER-XML ( -- n ) GET-ORDER 0 SET-ORDER ['] XML CATCH >R SET-ORDER R> ;

T{ S" S>XML" FIND-NAME -> 0 }T
T{ [DEFINED] S>XML -> FALSE }T
T{ S" XML" FORTH-WORDLIST SEARCH-WORDLIST NIP -> -1 }T
T{ S" S>XML" XML-WID SEARCH-WORDLIST NIP -> -1 }T
T{ 0 ' COUNT-XML-NAME XML-WID TRAVERSE-WORDLIST -> 5 }T
T{ ALSO XML GET-ORDER PREVIOUS -> FORTH-WORDLIST XML-WID 2 }T
T{ ALSO XML ORDER PREVIOUS S" Search order: XML FORTH" MENTIONS -> TRUE }T
T{ EMPTY-ORDER-XML -> -50 }T
T{ S" HELP S>XML" THROWN S" Reads the XML text in the string" MENTIONS -> 0 TRUE }T

ALSO XML

TESTING an RSS feed

VARIABLE XS
: X+ ( addr u -- ) XS $+! ;
: X-DOC ( -- x ) XS $@ S>XML XS $FREE ;
: X-THROWN ( addr u -- n ) ['] S>XML CATCH DUP IF NIP NIP ELSE SWAP FREE THROW THEN ;
: X-TEXT ( addr1 u1 addr2 u2 -- addr3 u3 ) 2SWAP S>XML DUP >R -ROT XML$@ R> FREE THROW ;

S\" <?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!-- a feed -->\n" XS $!
S\" <rss version=\"2.0\" xmlns:atom=\"http://www.w3.org/2005/Atom\" xmlns:media=\"http://search.yahoo.com/mrss/\">\n" X+
S\" <channel>\n  <title>Ian&apos;s News</title>\n  <link>https://example.com/</link>\n" X+
S\"   <atom:link href=\"https://example.com/feed\" rel=\"self\" type=\"application/rss+xml\"/>\n" X+
S\"   <item>\n    <title>First &amp; best</title>\n    <description><![CDATA[<p>Hello, <b>world</b></p>]]></description>\n" X+
S\"     <media:content url=\"https://example.com/a.jpg\" width=\"640\"/>\n    <pubDate>Mon, 14 Dec 2026 09:30:00 GMT</pubDate>\n  </item>\n" X+
S\"   <item>\n    <title>Caf&#233; &#x1F600;</title>\n    <?note ignore me?>\n    <description>Second</description>\n  </item>\n" X+
S\"   <item><title>Third</title></item>\n</channel>\n</rss>\n<!-- the end -->\n" X+
X-DOC CONSTANT FEED

T{ FEED S" channel.title" XML$@ S" Ian's News" S= -> TRUE }T
T{ FEED S" @version" XML$@ S" 2.0" S= -> TRUE }T
T{ FEED S" channel.item" XML-COUNT FEED S" channel.*" XML-COUNT FEED S" " XML-COUNT FEED S" *" XML-COUNT -> 3 6 1 1 }T
T{ FEED S" channel.item[0].title" XML$@ S" First & best" S= -> TRUE }T
T{ FEED S" channel.item.title" XML$@ S" First & best" S= -> TRUE }T
T{ FEED S" channel.item[0].description" XML$@ S" <p>Hello, <b>world</b></p>" S= -> TRUE }T
T{ FEED S" channel.item[1].title" XML$@ S" Café 😀" S= -> TRUE }T
T{ FEED S" channel.item[2].title" XML$@ S" Third" S= -> TRUE }T
T{ FEED S" channel.item[1].description" XML$@ S" Second" S= -> TRUE }T
T{ FEED S" channel.item[1]" XML$@ S\" \n    Café 😀\n    \n    Second\n  " S= -> TRUE }T
T{ FEED S" channel.item[0].pubDate" XML$@ S>TIME? NIP -> TRUE }T
T{ FEED S" channel.*[1]" XML$@ S" https://example.com/" S= FEED S" *.*[5].title" XML$@ S" Third" S= -> TRUE TRUE }T

TESTING attributes and namespaces

T{ FEED S" channel.atom:link.@href" XML$@ S" https://example.com/feed" S= -> TRUE }T
T{ FEED S" channel.atom:link.@rel" XML$@ S" self" S= -> TRUE }T
T{ FEED S" channel.item[0].media:content.@width" XML$@ S" 640" S= -> TRUE }T
T{ FEED S" @xmlns:atom" XML$@ S" http://www.w3.org/2005/Atom" S= -> TRUE }T
T{ FEED S" channel.link.@href" XML? FEED S" channel.atom:link.@href" XML? FEED S" channel.link" XML? FEED S" channel.atom:link" XML? -> FALSE TRUE TRUE TRUE }T
T{ 2 FEED S" channel" XML-NAME@ S" atom:link" S= 1 FEED S" channel.item[0]" XML-NAME@ S" description" S= -> TRUE TRUE }T

VARIABLE ATOM
S\" <feed xmlns=\"http://www.w3.org/2005/Atom\" xml:lang=\"en\">\n <title type='text'>Atom &lt;Feed&gt;</title>\n" ATOM $!
S\" <entry><title>One</title><link href=\"https://example.com/1\" rel='alternate'/></entry>\n" ATOM $+!
S\" <entry><title>Two</title><link href='https://example.com/2'/></entry>\n</feed>" ATOM $+!
ATOM $@ S>XML CONSTANT ATOM-DOC
ATOM $FREE

T{ ATOM-DOC S" title" XML$@ S" Atom <Feed>" S= ATOM-DOC S" title.@type" XML$@ S" text" S= -> TRUE TRUE }T
T{ ATOM-DOC S" entry" XML-COUNT ATOM-DOC S" entry[1].link.@href" XML$@ S" https://example.com/2" S= -> 2 TRUE }T
T{ ATOM-DOC S" @xml:lang" XML$@ S" en" S= ATOM-DOC S" @xmlns" XML$@ S" http://www.w3.org/2005/Atom" S= -> TRUE TRUE }T
T{ ATOM-DOC S" channel" XML? ATOM-DOC S" feed" XML? -> FALSE FALSE }T

T{ S\" <a b=\"1&#10;2&#x9;3\r\n4\t5\" c='x\"y' d=\"it's\" e=\"&lt;&amp;&gt;&quot;&apos;\" f=\"\"/>" S>XML CONSTANT ATTRS -> }T
T{ ATTRS S" @b" XML$@ S\" 1\n2\t3 4 5" S= -> TRUE }T
T{ ATTRS S" @c" XML$@ S\" x\"y" S= ATTRS S" @d" XML$@ S" it's" S= -> TRUE TRUE }T
T{ ATTRS S" @e" XML$@ S\" <&>\"'" S= ATTRS S" @f" XML$@ NIP -> TRUE 0 }T
T{ ATTRS S" @B" XML? ATTRS S" " XML$@ NIP ATTRS S" *" XML-COUNT -> FALSE 0 0 }T
T{ 0 ATTRS S" " ' XML-NAME@ CATCH NIP NIP NIP NIP -> -24 }T

TESTING CDATA entities and the DOCTYPE

T{ S\" <a>x<![CDATA[ <&amp;> ]]>y<![CDATA[]]>z</a>" S" " X-TEXT S" x <&amp;> yz" S= -> TRUE }T
T{ S" <a><p>x<b>y</b>z</p><q><r>1<s>2<t>3</t>4</s>5</r>6</q></a>" S" " X-TEXT S" xyz123456" S= -> TRUE }T
T{ S\" <a>&lt;&gt;&amp;&quot;&apos; &#65;&#x42;&#x00E9;&#128512;</a>" S" " X-TEXT S\" <>&\"' ABé😀" S= -> TRUE }T
T{ S\" <a>&nbsp;&copy;&lol9;</a>" S" " X-TEXT S" &nbsp;&copy;&lol9;" S= -> TRUE }T
T{ S\" <a>1\r\n2\r3\n<![CDATA[4\r\n5\r]]></a>" S" " X-TEXT S\" 1\n2\n3\n4\n5\n" S= -> TRUE }T
CREATE BOMMED 11 CHARS ALLOT
$FEFF BOMMED !  S" <a>bom</a>" BOMMED CHAR+ SWAP MOVE
T{ BOMMED 11 S" " X-TEXT S" bom" S= -> TRUE }T

S\" <?xml version=\"1.0\"?>\n<!DOCTYPE lolz [\n <!ENTITY lol \"lol\">\n" XS $!
S\"  <!ENTITY lol2 \"&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;\">\n <!ENTITY lol3 \"&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;\">\n" X+
S\"  <!ENTITY file SYSTEM \"file:///etc/passwd\">\n <!-- ] > ' \" -->\n <!ATTLIST lolz kind CDATA 'a]>b'>\n]>\n" X+
S\" <lolz>&lol3; &file; &amp;</lolz>" X+
X-DOC CONSTANT LOLZ

T{ LOLZ S" " XML$@ S" &lol3; &file; &" S= LOLZ S" @kind" XML? -> TRUE FALSE }T
T{ S\" <!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><html><p>hi</p></html>" S" p" X-TEXT S" hi" S= -> TRUE }T

TESTING paths

S" <a><b>1</b><b>2</b><c><b>3</b></c><b>4</b><d.e>5</d.e><f-g:h>6</f-g:h><x><y><z>7</z></y></x></a>" S>XML CONSTANT PATHS

T{ PATHS S" b" XML$@ S" 1" S= PATHS S" b[0]" XML$@ S" 1" S= PATHS S" b[2]" XML$@ S" 4" S= -> TRUE TRUE TRUE }T
T{ PATHS S" b" XML-COUNT PATHS S" c.b" XML-COUNT PATHS S" *" XML-COUNT -> 3 1 7 }T
T{ PATHS S" b[1]" XML-COUNT PATHS S" b[3]" XML-COUNT PATHS S" *[6]" XML-COUNT PATHS S" c.b[0]" XML-COUNT -> 1 0 1 1 }T
T{ PATHS S\" [\"d.e\"]" XML$@ S" 5" S= PATHS S" f-g:h" XML$@ S" 6" S= -> TRUE TRUE }T
T{ PATHS S" x.y.z" XML$@ S" 7" S= PATHS S\" x[\"y\"].z" XML$@ S" 7" S= PATHS S\" x[\"y\"][0].z[0]" XML$@ S" 7" S= -> TRUE TRUE TRUE }T
T{ PATHS S" *[2]" XML$@ S" 3" S= PATHS S" *[3]" XML$@ S" 4" S= PATHS S" *[6].*.*" XML$@ S" 7" S= PATHS S" " XML$@ S" 1234567" S= -> TRUE TRUE TRUE TRUE }T
T{ PATHS S" b[3]" XML? PATHS S" b[99999999999]" XML? PATHS S" d.e" XML? PATHS S" B" XML? -> FALSE FALSE FALSE FALSE }T
T{ PATHS S" b[2]" XML$@ S" 4" S= PATHS S" b[0]" XML$@ S" 1" S= PATHS S" b[1]" XML$@ S" 2" S= PATHS S" c.b[0]" XML$@ S" 3" S= PATHS S" b[2]" XML$@ S" 4" S= PATHS S" b[1]" XML$@ S" 2" S= -> TRUE TRUE TRUE TRUE TRUE TRUE }T

: BAD-PATH ( addr u -- n ) PATHS -ROT ['] XML? CATCH DUP IF NIP NIP NIP ELSE NIP THEN ;
T{ S" .b" BAD-PATH S" b." BAD-PATH S" b..c" BAD-PATH S" [0]" BAD-PATH S" b[]" BAD-PATH S" b[x]" BAD-PATH S" b[0" BAD-PATH -> -281 -281 -281 -281 -281 -281 -281 }T
T{ S" @" BAD-PATH S" b.@" BAD-PATH S" b@c" BAD-PATH S\" [\"\"]" BAD-PATH S\" [\"b\"" BAD-PATH S" b.[0]" BAD-PATH -> -281 -281 -281 -281 -281 -281 }T
T{ S" b.@c.d" BAD-PATH S" @c" BAD-PATH S" b[0].@c" BAD-PATH -> 0 0 0 }T

TESTING going through many elements

VARIABLE MANY
: MAKE-MANY ( n -- x ) S" <list>" MANY $! 0 ?DO I S" <n>%d</n><m/>" FORMAT MANY $+! LOOP S" </list>" MANY $+! MANY $@ S>XML MANY $FREE ;
: SUM-MANY ( x -- n ) 0 OVER S" n" XML-COUNT 0 ?DO OVER I S" n[%d]" FORMAT XML$@ S>N? DROP + LOOP NIP ;

T{ 20000 MAKE-MANY CONSTANT MANY-DOC -> }T
T{ MANY-DOC SUM-MANY -> 199990000 }T
T{ MANY-DOC S" *" XML-COUNT MANY-DOC S" m" XML-COUNT -> 40000 20000 }T
T{ MANY-DOC S" n[19999]" XML$@ S" 19999" S= MANY-DOC S" n[0]" XML$@ S" 0" S= MANY-DOC S" n[20000]" XML? -> TRUE TRUE FALSE }T
T{ 39999 MANY-DOC S" " XML-NAME@ S" m" S= 39998 MANY-DOC S" " XML-NAME@ S" n" S= -> TRUE TRUE }T
T{ MANY-DOC FREE -> 0 }T

TESTING invalid XML

T{ S" <a><b></a>" X-THROWN S" <a>" X-THROWN S" " X-THROWN S" text" X-THROWN S" <a></a><b/>" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S" <a x='1' x='2'/>" X-THROWN S" <a x=1/>" X-THROWN S" <a>&foo</a>" X-THROWN S" <a>& b</a>" X-THROWN S" <a>&#0;</a>" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S" <a x='<'/>" X-THROWN S" <a><!-- x </a>" X-THROWN S" <a b='1'c='2'/>" X-THROWN S" <a></b>" X-THROWN S" <1a/>" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S" <a><!DOCTYPE x></a>" X-THROWN S" <a b='x/>" X-THROWN S" <a><![CDATA[x</a>" X-THROWN S" <a><?x</a>" X-THROWN S" <!DOCTYPE a [" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S" <a>&#xD800;</a>" X-THROWN S" <a>&#x110000;</a>" X-THROWN S" <a>&#99999999999;</a>" X-THROWN S" <a>&#x;</a>" X-THROWN S" <a>&#xFFFE;</a>" X-THROWN -> -280 -280 -280 -280 -280 }T
T{ S\" <a>\x01</a>" X-THROWN S\" <a b='\x01'/>" X-THROWN S" <a/><!DOCTYPE a>" X-THROWN S" <a>x</a >" X-THROWN S" <a/ >" X-THROWN -> -280 -280 -280 0 -280 }T
T{ S\" <a\n\tb = \"1\"\n/>" S" @b" X-TEXT S" 1" S= S" <a>&#9;&#10;&#13;</a>" S" " X-TEXT S\" \t\n\r" S= -> TRUE TRUE }T
T{ S" <a/>" X-THROWN S" <a></a>" X-THROWN S"  <a/> " X-THROWN S" <?pi?><!--c--><a/><!--d--><?e?>" X-THROWN -> 0 0 0 0 }T
T{ 0 -1 ' S>XML CATCH NIP NIP -> -9 }T

TESTING handles

T{ 0 S" a" ' XML$@ CATCH NIP NIP NIP -> -269 }T
T{ TABLE DUP S" a" ' XML? CATCH NIP NIP NIP SWAP FREE THROW -> -269 }T
T{ 0 0 S" a" ' XML-NAME@ CATCH NIP NIP NIP NIP -> -269 }T
T{ FEED 0 -1 ' XML$@ CATCH NIP NIP NIP -> -9 }T
T{ S" a" ' XML-COUNT CATCH NIP NIP -> -4 }T
T{ 1 FEED S" a" ' XML-NAME@ CATCH NIP NIP NIP NIP -> -282 }T
T{ FEED FREE ATOM-DOC FREE ATTRS FREE LOLZ FREE PATHS FREE -> 0 0 0 0 0 }T
T{ FEED S" a" ' XML? CATCH NIP NIP NIP -> -269 }T

PREVIOUS

CR .( End of XML tests) CR

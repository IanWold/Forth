TESTING XML WORD LIST

: XML-WID ( -- wid )  ALSO XML GET-ORDER OVER >R 0 DO DROP LOOP R> PREVIOUS ;
: COUNT-XML-NAME ( n nt -- n+1 flag )  DROP 1+ TRUE ;
: EMPTY-ORDER-XML ( -- n )  GET-ORDER 0 SET-ORDER ['] XML CATCH >R SET-ORDER R> ;

T{ S" S>XML" FIND-NAME -> 0 }T
T{ [DEFINED] S>XML -> FALSE }T
T{ S" XML" FORTH-WORDLIST SEARCH-WORDLIST NIP -> -1 }T
T{ S" S>XML" XML-WID SEARCH-WORDLIST NIP -> -1 }T
T{ 0 ' COUNT-XML-NAME XML-WID TRAVERSE-WORDLIST -> 6 }T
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
X-DOC CONSTANT FEED

T{ S" channel.title" FEED XML$@ S" Ian's News" S= -> TRUE }T
T{ S" @version" FEED XML$@ S" 2.0" S= -> TRUE }T
T{ S" channel.item" FEED XML-COUNT S" channel.*" FEED XML-COUNT S" " FEED XML-COUNT S" *" FEED XML-COUNT -> 3 6 1 1 }T
T{ S" channel.item[0].title" FEED XML$@ S" First & best" S= -> TRUE }T
T{ S" channel.item.title" FEED XML$@ S" First & best" S= -> TRUE }T
T{ S" channel.item[0].description" FEED XML$@ S" <p>Hello, <b>world</b></p>" S= -> TRUE }T
T{ S" channel.item[1].title" FEED XML$@ S" Café 😀" S= -> TRUE }T
T{ S" channel.item[2].title" FEED XML$@ S" Third" S= -> TRUE }T
T{ S" channel.item[1].description" FEED XML$@ S" Second" S= -> TRUE }T
T{ S" channel.item[1]" FEED XML$@ S\" \n    Café 😀\n    \n    Second\n  " S= -> TRUE }T
T{ S" channel.item[0].pubDate" FEED XML$@ S>TIME? NIP -> TRUE }T
T{ S" channel.*[1]" FEED XML$@ S" https://example.com/" S= S" *.*[5].title" FEED XML$@ S" Third" S= -> TRUE TRUE }T

TESTING attributes and namespaces

T{ S" channel.atom:link.@href" FEED XML$@ S" https://example.com/feed" S= -> TRUE }T
T{ S" channel.atom:link.@rel" FEED XML$@ S" self" S= -> TRUE }T
T{ S" channel.item[0].media:content.@width" FEED XML$@ S" 640" S= -> TRUE }T
T{ S" @xmlns:atom" FEED XML$@ S" http://www.w3.org/2005/Atom" S= -> TRUE }T
T{ S" channel.link.@href" FEED XML? S" channel.atom:link.@href" FEED XML? S" channel.link" FEED XML? S" channel.atom:link" FEED XML? -> FALSE TRUE TRUE TRUE }T
T{ 2 S" channel" FEED XML-NAME@ S" atom:link" S= 1 S" channel.item[0]" FEED XML-NAME@ S" description" S= -> TRUE TRUE }T

VARIABLE ATOM
S\" <feed xmlns=\"http://www.w3.org/2005/Atom\" xml:lang=\"en\">\n <title type='text'>Atom &lt;Feed&gt;</title>\n" ATOM $!
S\" <entry><title>One</title><link href=\"https://example.com/1\" rel='alternate'/></entry>\n" ATOM $+!
S\" <entry><title>Two</title><link href='https://example.com/2'/></entry>\n</feed>" ATOM $+!
ATOM $@ S>XML CONSTANT ATOM-DOC
ATOM $FREE

T{ S" title" ATOM-DOC XML$@ S" Atom <Feed>" S= S" title.@type" ATOM-DOC XML$@ S" text" S= -> TRUE TRUE }T
T{ S" entry" ATOM-DOC XML-COUNT S" entry[1].link.@href" ATOM-DOC XML$@ S" https://example.com/2" S= -> 2 TRUE }T
T{ S" @xml:lang" ATOM-DOC XML$@ S" en" S= S" @xmlns" ATOM-DOC XML$@ S" http://www.w3.org/2005/Atom" S= -> TRUE TRUE }T
T{ S" channel" ATOM-DOC XML? S" feed" ATOM-DOC XML? -> FALSE FALSE }T

T{ S\" <a b=\"1&#10;2&#x9;3\r\n4\t5\" c='x\"y' d=\"it's\" e=\"&lt;&amp;&gt;&quot;&apos;\" f=\"\"/>" S>XML CONSTANT ATTRS -> }T
T{ S" @b" ATTRS XML$@ S\" 1\n2\t3 4 5" S= -> TRUE }T
T{ S" @c" ATTRS XML$@ S\" x\"y" S= S" @d" ATTRS XML$@ S" it's" S= -> TRUE TRUE }T
T{ S" @e" ATTRS XML$@ S\" <&>\"'" S= S" @f" ATTRS XML$@ NIP -> TRUE 0 }T
T{ S" @B" ATTRS XML? S" " ATTRS XML$@ NIP S" *" ATTRS ' XML-COUNT CATCH NIP NIP NIP -> FALSE 0 -282 }T
T{ 0 S" " ATTRS ' XML-NAME@ CATCH NIP NIP NIP NIP -> -24 }T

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

T{ S" " LOLZ XML$@ S" &lol3; &file; &" S= S" @kind" LOLZ XML? -> TRUE FALSE }T
T{ S\" <!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><html><p>hi</p></html>" S" p" X-TEXT S" hi" S= -> TRUE }T

TESTING paths

S" <a><b>1</b><b>2</b><c><b>3</b></c><b>4</b><d.e>5</d.e><f-g:h>6</f-g:h><x><y><z>7</z></y></x></a>" S>XML CONSTANT PATHS

T{ S" b" PATHS XML$@ S" 1" S= S" b[0]" PATHS XML$@ S" 1" S= S" b[2]" PATHS XML$@ S" 4" S= -> TRUE TRUE TRUE }T
T{ S" b" PATHS XML-COUNT S" c.b" PATHS XML-COUNT S" *" PATHS XML-COUNT -> 3 1 7 }T
T{ S" b[1]" PATHS XML-COUNT S" *[6]" PATHS XML-COUNT S" c.b[0]" PATHS XML-COUNT -> 1 1 1 }T
T{ S" b[3]" PATHS ' XML-COUNT CATCH NIP NIP NIP S" B" PATHS ' XML-COUNT CATCH NIP NIP NIP S" d.b" PATHS ' XML-COUNT CATCH NIP NIP NIP S" d.@e" PATHS ' XML-COUNT CATCH NIP NIP NIP -> -282 -282 -282 -282 }T
T{ S\" [\"d.e\"]" PATHS XML$@ S" 5" S= S" f-g:h" PATHS XML$@ S" 6" S= -> TRUE TRUE }T
T{ S" x.y.z" PATHS XML$@ S" 7" S= S\" x[\"y\"].z" PATHS XML$@ S" 7" S= S\" x[\"y\"][0].z[0]" PATHS XML$@ S" 7" S= -> TRUE TRUE TRUE }T
T{ S" *[2]" PATHS XML$@ S" 3" S= S" *[3]" PATHS XML$@ S" 4" S= S" *[6].*.*" PATHS XML$@ S" 7" S= S" " PATHS XML$@ S" 1234567" S= -> TRUE TRUE TRUE TRUE }T
T{ S" b[3]" PATHS XML? S" b[99999999999]" PATHS XML? S" d.e" PATHS XML? S" B" PATHS XML? -> FALSE FALSE FALSE FALSE }T
T{ S" b[2]" PATHS XML$@ S" 4" S= S" b[0]" PATHS XML$@ S" 1" S= S" b[1]" PATHS XML$@ S" 2" S= S" c.b[0]" PATHS XML$@ S" 3" S= S" b[2]" PATHS XML$@ S" 4" S= S" b[1]" PATHS XML$@ S" 2" S= -> TRUE TRUE TRUE TRUE TRUE TRUE }T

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
T{ S" n[19999]" MANY-DOC XML$@ S" 19999" S= S" n[0]" MANY-DOC XML$@ S" 0" S= S" n[20000]" MANY-DOC XML? -> TRUE TRUE FALSE }T
T{ 39999 S" " MANY-DOC XML-NAME@ S" m" S= 39998 S" " MANY-DOC XML-NAME@ S" n" S= -> TRUE TRUE }T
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

T{ S" a" 0 ' XML$@ CATCH NIP NIP NIP -> -269 }T
T{ TABLE S" a" 2 PICK ' XML? CATCH NIP NIP NIP SWAP FREE THROW -> -269 }T
T{ 0 S" a" 0 ' XML-NAME@ CATCH NIP NIP NIP NIP -> -269 }T
T{ 0 -1 FEED ' XML$@ CATCH NIP NIP NIP -> -9 }T
T{ S" a" ' XML-COUNT CATCH NIP NIP -> -4 }T
T{ 1 S" a" FEED ' XML-NAME@ CATCH NIP NIP NIP NIP -> -282 }T
T{ FEED FREE ATOM-DOC FREE ATTRS FREE LOLZ FREE PATHS FREE -> 0 0 0 0 0 }T
T{ S" a" FEED ' XML? CATCH NIP NIP NIP -> -269 }T

PREVIOUS

CR .( End of XML tests) CR

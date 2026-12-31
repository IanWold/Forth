REQUIRE tester.fth

TESTING TEMPLATE

: RENDERS ( i*x xt addr u -- flag )  2>R >STRING-EXECUTE 2DUP 2R> STR= >R DROP FREE THROW R> ;
: TEMPLATE-ERROR ( addr u -- n )  ['] TEMPLATE CATCH ?DUP IF NIP NIP ELSE DROP 0 THEN ;
: OPENER ( -- addr u )  S" {{" ;

T{ S" Hello" TEMPLATE S" Hello" RENDERS -> TRUE }T
T{ S" " TEMPLATE S" " RENDERS -> TRUE }T
T{ S" 2 + 3 = {{ 2 3 + N>S TYPE }}" TEMPLATE S" 2 + 3 = 5" RENDERS -> TRUE }T
T{ S" {{ 4 1 DO }}<li>{{ I N>S TYPE }}</li>{{ LOOP }}" TEMPLATE S" <li>1</li><li>2</li><li>3</li>" RENDERS -> TRUE }T
T{ S" {{ 3 1 DO }}[{{ I 0 DO }}{{ J N>S TYPE }}{{ LOOP }}]{{ LOOP }}" TEMPLATE S" [1][22]" RENDERS -> TRUE }T

S" {{ IF }}yes{{ ELSE }}no{{ THEN }}" TEMPLATE CONSTANT YES-NO
S" {{ BEGIN DUP WHILE }}{{ DUP N>S TYPE }},{{ 1- REPEAT DROP }}" TEMPLATE CONSTANT COUNTDOWN
S" {{ TYPE }} is {{ N>S TYPE }}." TEMPLATE CONSTANT AGE-LINE
S" {{ [: }}<{{ N>S TYPE }}>{{ ;] 3 0 DO I OVER EXECUTE LOOP DROP }}" TEMPLATE CONSTANT QUOTED
S" {{ {: a b :} }}{{ b N>S TYPE }}-{{ a N>S TYPE }}" TEMPLATE CONSTANT SWAPPED

T{ TRUE YES-NO S" yes" RENDERS -> TRUE }T
T{ FALSE YES-NO S" no" RENDERS -> TRUE }T
T{ 3 COUNTDOWN S" 3,2,1," RENDERS -> TRUE }T
T{ 42 S" Ada" AGE-LINE S" Ada is 42." RENDERS -> TRUE }T
T{ 1 2 S" {{ + }}" TEMPLATE EXECUTE -> 3 }T
T{ QUOTED S" <0><1><2>" RENDERS -> TRUE }T
T{ 1 2 SWAPPED S" 2-1" RENDERS -> TRUE }T
T{ S" {{ OPENER TYPE }}x}}" TEMPLATE S" {{x}}" RENDERS -> TRUE }T

TESTING TEMPLATE lines

T{ S\" <ul>\n{{ 3 1 DO }}\n  <li>{{ I N>S TYPE }}</li>\n  {{ LOOP }}  \n</ul>\n" TEMPLATE S\" <ul>\n  <li>1</li>\n  <li>2</li>\n</ul>\n" RENDERS -> TRUE }T
T{ S\" {{ 1 N>S TYPE }}\n{{ 2 N>S TYPE }}\nend" TEMPLATE S" 12end" RENDERS -> TRUE }T
T{ S\" a\n  \nb" TEMPLATE S\" a\n  \nb" RENDERS -> TRUE }T
T{ S\" a\n{{ 1\n 2 + N>S\n TYPE }}\nb" TEMPLATE S\" a\n3b" RENDERS -> TRUE }T
T{ S\" {{ 0 DROP }}\r\nx\r\n" TEMPLATE S\" x\r\n" RENDERS -> TRUE }T
T{ S\" x {{ 0 DROP }}\ny" TEMPLATE S\" x \ny" RENDERS -> TRUE }T
T{ S\" {{ \\ a note }}x{{ ( one\n two ) 7 N>S TYPE }}" TEMPLATE S" x7" RENDERS -> TRUE }T
T{ S\" {{ 3 1 DO }}\n{{ I N>S TYPE }}\t{{ I 10 * N>S TYPE }}\n{{ LOOP }}\n" TEMPLATE S\" 1\t10\n2\t20\n" RENDERS -> TRUE }T
T{ S\" {{ 1 N>S TYPE }} {{ 2 N>S TYPE }}\r\nend" TEMPLATE S\" 1 2\r\nend" RENDERS -> TRUE }T
T{ S\" \t{{ 1 N>S TYPE }}\t{{ 2 N>S TYPE }}\t\nend" TEMPLATE S\" \t1\t2\t\nend" RENDERS -> TRUE }T
T{ S\" a\n  {{ 0 DROP }}{{ 0 DROP }}  \nb" TEMPLATE S\" a\nb" RENDERS -> TRUE }T
T{ S\" a\n{{ 1 IF }} {{ THEN }}\nb" TEMPLATE S\" a\n \nb" RENDERS -> TRUE }T

TESTING TEMPLATE errors

T{ S" a {{ 1 " TEMPLATE-ERROR -> -22 }T
T{ S" {{ 3 0 DO }}x" TEMPLATE-ERROR -> -22 }T
T{ S" {{ ; }}" TEMPLATE-ERROR -> -22 }T
T{ S" {{ [ }}x" TEMPLATE-ERROR -> -22 }T
T{ S\" ok\n{{ NO-SUCH-WORD }}" TEMPLATE-ERROR -> -13 }T
T{ S" {{ ( open }}x" TEMPLATE-ERROR -> -39 }T
T{ S" {{ 1 0 }}" TEMPLATE-ERROR -> 0 }T
T{ 1 2 + -> 3 }T
T{ S" <p>{{ 1 0 / }}</p>" TEMPLATE ' >STRING-EXECUTE CATCH NIP -> -10 }T

TESTING TEMPLATE-FILE

S\" <ul>\n{{ 4 1 DO }}\n  <li>Item {{ I N>S TYPE }}</li>\n{{ LOOP }}\n</ul>\n" S" templatetest.html" SPIT-FILE
S\" first\n{{ 3 0 DO }}\n" S" templateopen.html" SPIT-FILE

T{ S" templatetest.html" TEMPLATE-FILE S\" <ul>\n  <li>Item 1</li>\n  <li>Item 2</li>\n  <li>Item 3</li>\n</ul>\n" RENDERS -> TRUE }T
T{ S" templateopen.html" ' TEMPLATE-FILE CATCH NIP NIP -> -22 }T
T{ S" no-such-template.html" ' TEMPLATE-FILE CATCH NIP NIP -> -38 }T
T{ S" templatetest.html" DELETE-FILE S" templateopen.html" DELETE-FILE -> 0 0 }T

TESTING HTML-ESCAPE RAW-TYPE

: DISH ( -- addr u )  S" Fish & <Chips>" ;
: QUOTES ( -- addr u )  S\" \"a\" 'b'" ;
: SPACED ( -- addr u )  S" a b=c" ;
: SCRIPTED ( -- addr u )  S" javascript:alert(1)" ;
: SHOUTED ( -- addr u )  S"  JavaScript:alert(1)" ;
: FOLDER ( -- addr u )  S" /my folder/é" ;
: MAIL ( -- addr u )  S" mailto:ada@example.com" ;
: QUERY-TEXT ( -- addr u )  S" a&b c" ;
: SCRIPT-END ( -- addr u )  S" </script>" ;
: OBJECT ( -- addr u )  S\" {\"a\":\"</b>\"}" ;
: TRICKY ( -- addr u )  S\" it's \"x\" \\ ${y}" ;
: HOSTILE-STYLE ( -- addr u )  S" red; background: url(x)" ;
: CHECKED ( -- addr u )  S" checked" ;
: CLICK ( -- addr u )  S" onclick" ;
: EF ( -- addr u )  S" ef" ;
: SCRIPT-NAME ( -- addr u )  S" script" ;
: REDDISH ( -- addr u )  S" red" ;
: DOTTED ( -- addr u )  S" a.b" ;
: STRONG ( addr u -- )  S" <strong>" RAW-TYPE  TYPE  S" </strong>" RAW-TYPE ;
: START-SCRIPT ( -- )  S" <script>" RAW-TYPE ;
: END-SCRIPT ( -- )  S" </script>" RAW-TYPE ;
: RAW-DISH ( -- )  DISH RAW-TYPE ;
: PLAIN-DISH ( -- )  DISH TYPE ;

T{ HTML-ESCAPE -> FALSE }T
T{ S" <p>{{ DISH TYPE }}</p>" TEMPLATE S" <p>Fish & <Chips></p>" RENDERS -> TRUE }T
S" <i>{{ DISH TYPE }}</i>" TEMPLATE CONSTANT PLAIN-PAGE
T{ ' RAW-DISH S" Fish & <Chips>" RENDERS -> TRUE }T

TRUE TO HTML-ESCAPE

T{ HTML-ESCAPE -> TRUE }T
T{ S" <p>{{ DISH TYPE }}</p>" TEMPLATE S" <p>Fish &amp; &lt;Chips&gt;</p>" RENDERS -> TRUE }T
T{ S" <p title='{{ QUOTES TYPE }}'>" TEMPLATE S" <p title='&quot;a&quot; &#39;b&#39;'>" RENDERS -> TRUE }T
T{ S" <p title={{ SPACED TYPE }}>" TEMPLATE S" <p title=a&#32;b&#61;c>" RENDERS -> TRUE }T
T{ S" <textarea>{{ DISH TYPE }}</textarea>" TEMPLATE S" <textarea>Fish &amp; &lt;Chips&gt;</textarea>" RENDERS -> TRUE }T
T{ S" <!-- {{ DISH TYPE }} -->x" TEMPLATE S" <!--  -->x" RENDERS -> TRUE }T
T{ S" <iframe srcdoc='{{ DISH TYPE }}'>" TEMPLATE S" <iframe srcdoc='Fish &amp;amp; &amp;lt;Chips&amp;gt;'>" RENDERS -> TRUE }T

S" <a href='{{ TYPE }}'>x</a>" TEMPLATE CONSTANT LINK

T{ S" https://example.com/?a=1&b=2" LINK S" <a href='https://example.com/?a=1&amp;b=2'>x</a>" RENDERS -> TRUE }T
T{ SCRIPTED LINK S" <a href='#ZgotmplZ'>x</a>" RENDERS -> TRUE }T
T{ SHOUTED LINK S" <a href='#ZgotmplZ'>x</a>" RENDERS -> TRUE }T
T{ MAIL LINK S" <a href='mailto:ada@example.com'>x</a>" RENDERS -> TRUE }T
T{ FOLDER LINK S" <a href='/my%20folder/%C3%A9'>x</a>" RENDERS -> TRUE }T
T{ S" <a href='/find?q={{ QUERY-TEXT TYPE }}'>" TEMPLATE S" <a href='/find?q=a%26b%20c'>" RENDERS -> TRUE }T
T{ S" <a href={{ SCRIPTED TYPE }}>" TEMPLATE S" <a href=#ZgotmplZ>" RENDERS -> TRUE }T
T{ S" <img data-src='{{ SCRIPTED TYPE }}'>" TEMPLATE S" <img data-src='#ZgotmplZ'>" RENDERS -> TRUE }T
T{ S" <p style='background: url({{ SCRIPTED TYPE }})'>" TEMPLATE S" <p style='background: url(#ZgotmplZ)'>" RENDERS -> TRUE }T

S" <script>let name = {{ TYPE }}, age = {{ N>S TYPE }};</script>" TEMPLATE CONSTANT PERSON

T{ 42 S" Ada" PERSON S\" <script>let name = \"Ada\", age = 42;</script>" RENDERS -> TRUE }T
T{ 7 SCRIPT-END PERSON S\" <script>let name = \"\\u003c\\/script\\u003e\", age = 7;</script>" RENDERS -> TRUE }T
T{ S" <script>let x = {{ OBJECT TYPE }};</script>" TEMPLATE S\" <script>let x = {\"a\":\"\\u003c/b\\u003e\"};</script>" RENDERS -> TRUE }T
T{ S" <script>x-{{ -1 N>S TYPE }}; return{{ 3 N>S TYPE }}in</script>" TEMPLATE S" <script>x- -1; return 3 in</script>" RENDERS -> TRUE }T
T{ S" <script>let s = '{{ TRICKY TYPE }}';</script>" TEMPLATE S" <script>let s = 'it\u0027s \u0022x\u0022 \\ ${y}';</script>" RENDERS -> TRUE }T
T{ S" <script>let t = `a ${ {{ 1 N>S TYPE }} } {{ TRICKY TYPE }}`;</script>" TEMPLATE S" <script>let t = `a ${ 1 } it\u0027s \u0022x\u0022 \\ \u0024\u007by\u007d`;</script>" RENDERS -> TRUE }T
T{ S" <script>let r = 1 / 2 / {{ 3 N>S TYPE }}, p = /{{ DOTTED TYPE }}/;</script>" TEMPLATE S" <script>let r = 1 / 2 / 3, p = /a\.b/;</script>" RENDERS -> TRUE }T
T{ S\" <script>// {{ DISH TYPE }}\n/* {{ DISH TYPE }} */</script>" TEMPLATE S\" <script>// \n/*  */</script>" RENDERS -> TRUE }T
T{ S" <button onclick='greet({{ TRICKY TYPE }})'>" TEMPLATE S" <button onclick='greet(&quot;it\u0027s \u0022x\u0022 \\ ${y}&quot;)'>" RENDERS -> TRUE }T

T{ S" <style>p { color: {{ REDDISH TYPE }}; }</style>" TEMPLATE S" <style>p { color: red; }</style>" RENDERS -> TRUE }T
T{ S" <style>p { color: {{ HOSTILE-STYLE TYPE }}; }</style>" TEMPLATE S" <style>p { color: ZgotmplZ; }</style>" RENDERS -> TRUE }T
T{ S" <p style='font-family: {{ QUOTES TYPE }}'>" TEMPLATE S" <p style='font-family: ZgotmplZ'>" RENDERS -> TRUE }T
T{ S\" <style>p::after { content: \"{{ TRICKY TYPE }}\"; }</style>" TEMPLATE S\" <style>p::after { content: \"it\\27 s \\22 x\\22  \\\\ $\\7b y\\7d \"; }</style>" RENDERS -> TRUE }T

T{ S" <input {{ CHECKED TYPE }}>" TEMPLATE S" <input checked>" RENDERS -> TRUE }T
T{ S" <input {{ CLICK TYPE }}>" TEMPLATE S" <input ZgotmplZ>" RENDERS -> TRUE }T
T{ S" <a hr{{ EF TYPE }}='x'>" TEMPLATE S" <a hrZgotmplZ='x'>" RENDERS -> TRUE }T
T{ S" <{{ SCRIPT-NAME TYPE }}>" TEMPLATE S" <&#115;cript>" RENDERS -> TRUE }T
T{ TRUE S" <{{ IF }}b{{ ELSE }}i{{ THEN }}>{{ DISH TYPE }}" TEMPLATE S" <b>Fish &amp; &lt;Chips&gt;" RENDERS -> TRUE }T
T{ S" <title>{{ DISH TYPE }}</title><script>{{ DISH TYPE }}</script>" TEMPLATE S\" <title>Fish &amp; &lt;Chips&gt;</title><script>\"Fish \\u0026 \\u003cChips\\u003e\"</script>" RENDERS -> TRUE }T

T{ S" <p>{{ DISH STRONG }}</p>" TEMPLATE S" <p><strong>Fish &amp; &lt;Chips&gt;</strong></p>" RENDERS -> TRUE }T
T{ S" {{ START-SCRIPT DISH TYPE END-SCRIPT DISH TYPE }}" TEMPLATE S\" <script>\"Fish \\u0026 \\u003cChips\\u003e\"</script>Fish &amp; &lt;Chips&gt;" RENDERS -> TRUE }T

S" <b>{{ DISH TYPE }}</b>" TEMPLATE CONSTANT INNER-PAGE
S" <a href='{{ TYPE }}" TEMPLATE CONSTANT OPEN-LINK

T{ S" <p>{{ INNER-PAGE EXECUTE }}|{{ PLAIN-PAGE EXECUTE }}</p>" TEMPLATE S" <p><b>Fish &amp; &lt;Chips&gt;</b>|&lt;i&gt;Fish &amp; &lt;Chips&gt;&lt;/i&gt;</p>" RENDERS -> TRUE }T
T{ S" {{ SCRIPTED OPEN-LINK EXECUTE }}?q={{ QUERY-TEXT TYPE }}'>" TEMPLATE S" <a href='#ZgotmplZ?q=a%26b%20c'>" RENDERS -> TRUE }T
T{ S" <p>{{ INNER-PAGE >STRING-EXECUTE 2DUP TYPE DROP FREE THROW }}</p>" TEMPLATE S" <p>&lt;b&gt;Fish &amp;amp; &amp;lt;Chips&amp;gt;&lt;/b&gt;</p>" RENDERS -> TRUE }T
T{ S" <p>{{ INNER-PAGE >STRING-EXECUTE 2DUP RAW-TYPE DROP FREE THROW }}</p>" TEMPLATE S" <p><b>Fish &amp; &lt;Chips&gt;</b></p>" RENDERS -> TRUE }T

S" <p>{{ 1 0 / }}</p>" TEMPLATE CONSTANT BROKEN

T{ BROKEN ' >STRING-EXECUTE CATCH NIP -> -10 }T
T{ ' PLAIN-DISH S" Fish & <Chips>" RENDERS -> TRUE }T
T{ ' RAW-DISH S" Fish & <Chips>" RENDERS -> TRUE }T

FALSE TO HTML-ESCAPE

T{ INNER-PAGE S" <b>Fish &amp; &lt;Chips&gt;</b>" RENDERS -> TRUE }T
T{ S" <p>{{ DISH TYPE }}</p>" TEMPLATE S" <p>Fish & <Chips></p>" RENDERS -> TRUE }T

TESTING templates in tasks

TASK PAINTER  PAINTER CONSTRUCT
2VARIABLE PAINTED
TRUE TO HTML-ESCAPE
S" <b>{{ PAUSE DISH TYPE PAUSE }}</b>" TEMPLATE CONSTANT SLOW-PAGE
FALSE TO HTML-ESCAPE
: SLOW-PAINT ( -- )  SLOW-PAGE >STRING-EXECUTE PAINTED 2! ;
: PLAIN-MEANWHILE ( -- addr u )  [: PAUSE DISH TYPE PAUSE PAUSE ;] >STRING-EXECUTE ;
: MATCHES ( addr1 u1 addr2 u2 -- flag )  2OVER STR= >R DROP FREE THROW R> ;

T{ ' SLOW-PAINT PAINTER START-TASK PLAIN-MEANWHILE S" Fish & <Chips>" MATCHES -> TRUE }T
T{ PAUSE PAUSE PAINTED 2@ S" <b>Fish &amp; &lt;Chips&gt;</b>" MATCHES -> TRUE }T

CR .( End of template tests) CR

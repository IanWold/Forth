INCLUDE ../tester.fth

NONSENSE                            \ Error: NONSENSE: Unable to recognize word.
1 2 +X                              \ Error: +X: Unable to recognize word.

DROP                                \ Error: DROP: Requires 1 value on the stack.
1 +                                 \ Error: +: Requires 2 values on the stack.
1 2 3 2SWAP                         \ Error: 2SWAP: Requires 4 values on the stack.
1 2 5 PICK                          \ Error: PICK: Requires 6 values on the stack.
FDROP                               \ Error: FDROP: Requires 1 value on the float stack.
1E F+                               \ Error: F+: Requires 2 values on the float stack.
R>                                  \ Error: R>: Requires 1 value on the return stack.

1 0 /                               \ Error: /: Division by zero.
0 1 1 UM/MOD                        \ Error: UM/MOD: Result out of range.
1E30 F>S                            \ Error: F>S: Requires a value in the range of a cell.
1E60 F>D                            \ Error: F>D: Requires a value in the range of a double cell.

-1 PICK                             \ Error: PICK: Requires a non-negative integer.
1 64 LSHIFT                         \ Error: LSHIFT: Requires a shift from 0 to 63.
5 10 1 CLAMP                        \ Error: CLAMP: Requires min <= max.
-1 EMIT                             \ Error: EMIT: Requires a valid character code.
-1 PARSE                            \ Error: PARSE: Requires a valid delimiter.
-1 0 AT-XY                          \ Error: AT-XY: Requires a position on the screen.
0 SET-PRECISION                     \ Error: SET-PRECISION: Requires a precision from 1 to 17.
9999 SET-CURRENT                    \ Error: SET-CURRENT: Invalid word list.
5 99 BASE ! .                       \ Error: .: Invalid BASE.
DECIMAL

-1 @                                \ Error: @: Invalid address.
-1 5 TYPE                           \ Error: TYPE: Invalid address range.
100000000 ALLOT                     \ Error: ALLOT: Not enough memory.
-100000000 ALLOT                    \ Error: ALLOT: Cannot release more memory than was allotted.
0 EXECUTE                           \ Error: EXECUTE: Invalid execution token.
0 BLOCK                             \ Error: BLOCK: Requires a block number from 1 to 2147483647, not 0.
UPDATE                              \ Error: UPDATE: Requires a current block buffer.

' NONSENSE                          \ Error: ': Unable to recognize NONSENSE.
5 TO DUP                            \ Error: TO: DUP is not a VALUE.
' DUP IS DUP                        \ Error: IS: DUP is not a DEFER.
' DUP >BODY                         \ Error: >BODY: Requires a word made with CREATE.
DBG DUP                             \ Error: DBG: Requires a word defined with :.
DEFER LATER LATER                   \ Error: LATER: Requires an action set with IS.
: IF ;                              \ Error: :: Cannot redefine IF.
S\" \j"                             \ Error: S\": Unknown escape \j.
S" :" EVALUATE                      \ Error: EVALUATE: :: Requires a name.
S" CHAR" EVALUATE                   \ Error: EVALUATE: CHAR: Requires a character.

IF                                  \ Error: IF: Only valid inside a definition.
[:                                  \ Error: [:: Only valid inside a definition.
]                                   \ Error: ]: ] without [.
: BAD [ : WORSE                     \ Error: :: Cannot be used inside a definition.
: BAD NONSENSE ;                    \ Error: NONSENSE: Unable to recognize word.
: BAD IF ;                          \ Error: ;: Unclosed IF.
: BAD IF ELSE ;                     \ Error: ;: Unclosed ELSE.
: BAD BEGIN ;                       \ Error: ;: Unclosed BEGIN.
: BAD DO ;                          \ Error: ;: Unclosed DO.
: BAD CASE ;                        \ Error: ;: Unclosed CASE.
: BAD LITERAL ;                     \ Error: LITERAL: Requires 1 value on the stack.
: BAD 2LITERAL ;                    \ Error: 2LITERAL: Requires 2 values on the stack.
: BAD FLITERAL ;                    \ Error: FLITERAL: Requires 1 value on the float stack.
: BAD SLITERAL ;                    \ Error: SLITERAL: Requires 2 values on the stack.
: BAD [ 0 CS-PICK ] ;               \ Error: CS-PICK: Requires an IF, AHEAD, WHILE or BEGIN.
: BAD [ 0 CS-ROLL ] ;               \ Error: CS-ROLL: Requires IFs, AHEADs, WHILEs or BEGINs.
: BAD LOCALS| A                     \ Error: LOCALS|: LOCALS| without |.
S" : BAD {: A" EVALUATE             \ Error: EVALUATE: {:: {: without :}.
S" : BAD [CHAR]" EVALUATE           \ Error: EVALUATE: [CHAR]: Requires a character.
: BAD ELSE ;                        \ Error: ELSE: ELSE without IF.
: BAD THEN ;                        \ Error: THEN: THEN without IF.
: BAD UNTIL ;                       \ Error: UNTIL: UNTIL without BEGIN.
: BAD AGAIN ;                       \ Error: AGAIN: AGAIN without BEGIN.
: BAD WHILE ;                       \ Error: WHILE: WHILE without BEGIN.
: BAD BEGIN REPEAT ;                \ Error: REPEAT: REPEAT without WHILE.
: BAD LOOP ;                        \ Error: LOOP: LOOP without DO.
: BAD +LOOP ;                       \ Error: +LOOP: +LOOP without DO.
: BAD OF ;                          \ Error: OF: OF without CASE.
: BAD ENDOF ;                       \ Error: ENDOF: ENDOF without OF.
: BAD ENDCASE ;                     \ Error: ENDCASE: ENDCASE without CASE.
: BAD I ;                           \ Error: I: Only valid inside DO ... LOOP.
: BAD 1 0 DO J LOOP ;               \ Error: J: Only valid inside nested DO ... LOOPs.
: BAD LEAVE ;                       \ Error: LEAVE: Only valid inside DO ... LOOP.
: BAD [: ;                          \ Error: ;: Unclosed [:.
: BAD ;] ;                          \ Error: ;]: ;] without [:.
: BAD [: IF ;] ;                    \ Error: ;]: Unclosed IF.
: BAD {: A :} [: A ;] ;             \ Error: A: Unable to recognize word.
: BAD 1 0 DO [: I ;] LOOP ;         \ Error: I: Only valid inside DO ... LOOP.
: BAD 1 0 DO [: LEAVE ;] LOOP ;     \ Error: LEAVE: Only valid inside DO ... LOOP.
BAD                                 \ Error: BAD: Unable to recognize word.

: INNER 1 0 / ;
: OUTER INNER ;
: RETHROWS ['] INNER CATCH THROW ;
: STOPS ABORT" That's enough." ;
: EMPTY-IF IF THEN ;
: ENDLESS RECURSE ;
: QUOTED [: 1 0 / ;] EXECUTE ;
: REWORDS ['] OUTER CATCH ?DUP IF S" Unable to share the bill." THROW$ THEN ;
: SPLITS REWORDS ;
: SCOPED [: INNER ;] SCOPE-EXECUTE ;
: SLOW 1000 MS ;
: HURRIED 10 ['] SLOW TIMEOUT-EXECUTE ;
: READ-NOTES S" notes.txt" SLURP-FILE 2DROP ;
: FRESH ['] READ-NOTES MEMORY-SYSTEM-EXECUTE ;
: EACH-LETTER S" a" S>FILE [: 2DROP INNER ;] EACH-LINE ;
DEFER READING  ' INNER IS READING
: SHOW-READING READING ;
: CLOSED DROP INNER ;
: REGISTERED 0 ['] CLOSED EXECUTE-LATER DROP ;
: RELEASES ['] REGISTERED SCOPE-EXECUTE ;
4 MEMORY-PIPE VALUE CHOKED  DROP
: CHOKE S" too many bytes" CHOKED WRITE-FILE THROW ;

OUTER                               \ Error: OUTER: INNER: /: Division by zero.
RETHROWS                            \ Error: RETHROWS: INNER: /: Division by zero.
TRUE STOPS                          \ Error: STOPS: That's enough.
EMPTY-IF                            \ Error: EMPTY-IF: IF: Requires 1 value on the stack.
-10 THROW                           \ Error: Division by zero.
1234 THROW                          \ Error: Uncaught exception 1234.
-256 THROW                          \ Error: Invalid execution token.
-263 THROW                          \ Error: OPEN-DIR failed.
-268 THROW                          \ Error: Invalid pattern.
-269 THROW                          \ Error: Invalid handle.
-270 THROW                          \ Error: Invalid JSON.
-271 THROW                          \ Error: Invalid JSON path.
-272 THROW                          \ Error: JSON value not found.
-273 THROW                          \ Error: Invalid encoding.
-274 THROW                          \ Error: Network failure.
-275 THROW                          \ Error: Invalid request.
-276 THROW                          \ Error: Serial port failure.
-277 THROW                          \ Error: Requires a newer Ian's Forth.
-278 THROW                          \ Error: Unknown time zone.
-279 THROW                          \ Error: Assertion failed.
-280 THROW                          \ Error: Invalid XML.
-281 THROW                          \ Error: Invalid XML path.
-282 THROW                          \ Error: XML value not found.
-283 THROW                          \ Error: COPY-FILE failed.
-284 THROW                          \ Error: DELETE-TREE failed.
-285 THROW                          \ Error: FILE-MODIFIED failed.
-286 THROW                          \ Error: FILE-MODE failed.
-287 THROW                          \ Error: SET-FILE-MODE failed.
-288 THROW                          \ Error: Invalid compressed data.
-289 THROW                          \ Error: Invalid archive.
-290 THROW                          \ Error: COPY-FID failed.
-291 THROW                          \ Error: Unable to start a program.
-292 THROW                          \ Error: Time limit reached.
-293 THROW                          \ Error: Channel closed.
-294 THROW                          \ Error: Missing method.
-295 THROW                          \ Error: C function not found.
-296 THROW                          \ Error: No callbacks left.
-297 THROW                          \ Error: Library loaded twice.
-298 THROW                          \ Error: Method disagrees with its selector.
-299 THROW                          \ Error: Task cancelled.
-300 THROW                          \ Error: Registration already released.
-301 THROW                          \ Error: Registration not in this scope.
-302 THROW                          \ Error: Task isn't running.
-303 THROW                          \ Error: Uncaught exception -303.
-304 THROW                          \ Error: Uncaught exception -304.
-305 THROW                          \ Error: Word forgotten.
-306 THROW                          \ Error: Unable to read a folder.
-307 THROW                          \ Error: REPLACE-FILE failed.
-308 THROW                          \ Error: Standard output closed.
-309 THROW                          \ Error: Database failure.
-310 THROW                          \ Error: Unknown database driver.
S" Too cold." EXCEPTION THROW       \ Error: Too cold.
-24 S" Too windy." THROW$           \ Error: Too windy.
SPLITS                              \ Error: SPLITS: REWORDS: Unable to share the bill: OUTER: INNER: /: Division by zero.
-2049 THROW                         \ Error: Uncaught exception -2049.
QUOTED                              \ Error: QUOTED: /: Division by zero.
SCOPED                              \ Error: SCOPED: INNER: /: Division by zero.
HURRIED                             \ Error: HURRIED: SLOW: MS: Time limit reached.
FRESH                               \ Error: FRESH: READ-NOTES: SLURP-FILE: File not found: notes.txt
EACH-LETTER                         \ Error: EACH-LETTER: INNER: /: Division by zero.
' INNER EXECUTE                     \ Error: INNER: /: Division by zero.
SHOW-READING                        \ Error: SHOW-READING: READING: INNER: /: Division by zero.
RELEASES                            \ Error: RELEASES: SCOPE-EXECUTE: CLOSED: INNER: /: Division by zero.
S" missing.txt" R/O ' DROP OPEN-FILE-EXECUTE \ Error: OPEN-FILE-EXECUTE: File not found: missing.txt
CHOKE                               \ Error: CHOKE: WRITE-FILE: No task can run: OPERATOR waits to receive.
ENDLESS                             \ Error: ... ENDLESS: ENDLESS: ENDLESS: ENDLESS: ENDLESS: ENDLESS: ENDLESS: ENDLESS: Return stack overflow.

CREATE WORKER /TASK ALLOT  WORKER CONSTRUCT
TASK SAMPLER  SAMPLER CONSTRUCT
: SAMPLE 1 0 / ;
: SAMPLES ['] SAMPLE CATCH ?DUP IF  S" Unable to read the porch station." THROW$  THEN ;
: JOINED ['] SAMPLE WORKER START-TASK  WORKER JOIN ;
: JOINED-NAMED ['] SAMPLE SAMPLER START-TASK  SAMPLER JOIN ;
: GROUPED [: ['] SAMPLES WORKER START-TASK ;] TASK-GROUP-EXECUTE ;
JOINED                              \ Error: JOINED: JOIN: SAMPLE: /: Division by zero.
JOINED-NAMED                        \ Error: JOINED-NAMED: JOIN: SAMPLER: SAMPLE: /: Division by zero.
GROUPED                             \ Error: GROUPED: TASK-GROUP-EXECUTE: SAMPLES: Unable to read the porch station: SAMPLE: /: Division by zero.
' SAMPLE WORKER START-TASK PAUSE    \ Error: SAMPLE: /: Division by zero.
' SAMPLE SAMPLER START-TASK PAUSE   \ Error: SAMPLER: SAMPLE: /: Division by zero.
' SAMPLES WORKER START-TASK PAUSE   \ Error: SAMPLES: Unable to read the porch station: SAMPLE: /: Division by zero.

ALSO JSON
S\" [1,\n 2" S>JSON                 \ Error: S>JSON: Invalid JSON at line 2, column 3: expected , or ] after the item.
S" a[0]" S\" {\"a\":[]}" S>JSON JSON@ \ Error: JSON@: Requires a[0] to exist, but a has 0 items.
PREVIOUS

ALSO XML
S\" <a>\n  <b></a>" S>XML           \ Error: S>XML: Invalid XML at line 2, column 6: expected </b>.
S" b[2]" S" <a><b/><b/></a>" S>XML XML$@ \ Error: XML$@: Requires b[2] to exist, but the root element has 2 b elements.
S" *[5]" S" <a><b/><c/></a>" S>XML XML$@ \ Error: XML$@: Requires *[5] to exist, but the root element has 2 elements.
S" b.c[1]" S" <a><b><c/></b></a>" S>XML XML$@ \ Error: XML$@: Requires b.c[1] to exist, but b has 1 c element.
S" b.d.e" S" <a><b/></a>" S>XML XML$@ \ Error: XML$@: Requires b.d to exist.
S" b.@c" S" <a/>" S>XML XML$@       \ Error: XML$@: Requires b to exist.
S" .@c" S" <a/>" S>XML XML$@        \ Error: XML$@: Requires a path like channel.item[0].title or link.@href, not .@c.
S" @c" S" <a/>" S>XML XML-COUNT     \ Error: XML-COUNT: Requires a path to elements, not to the attribute @c.
0 S" " S" <a/>" S>XML XML-NAME@     \ Error: XML-NAME@: Requires the root element to have an element inside it.
S" a" STDIN XML$@                   \ Error: XML$@: Requires XML from S>XML.
PREVIOUS

S" 4g" HEX>                          \ Error: HEX>: Requires hexadecimal digits, not g at index 1.
S" 486" HEX>                         \ Error: HEX>: Requires hexadecimal digits in pairs, but the one at index 2 has no partner.
S" Zm9vY" BASE64>                     \ Error: BASE64>: Requires base64 whose last character makes a whole byte, not the one at index 4.
S" MZX" BASE32>                       \ Error: BASE32>: Requires base32 whose last character makes a whole byte, not the one at index 2.
S" 日" SHA256                        \ Error: SHA256: Requires bytes from 0 to 255, not 26085 at index 0, so use >UTF8 first for text.
S" 100%" URL>                         \ Error: URL>: Requires two hexadecimal digits after the % at index 3, but the text ends at index 4.
S" a%C3x" URL>                        \ Error: URL>: Requires UTF-8, not the malformed character at index 1.
S" ab%E2%82" URL>                     \ Error: URL>: Requires the rest of the UTF-8 character that starts at index 2, but the text ends at index 8.
S" 63c328" HEX> UTF8>                 \ Error: UTF8>: Requires UTF-8, not the malformed character at index 1.
S" 63c3" HEX> UTF8>                   \ Error: UTF8>: Requires the rest of the UTF-8 character that starts at index 1, but the bytes end at index 2.
$D800 PAD ! PAD 1 >UTF8               \ Error: >UTF8: Requires Unicode characters, not 55296 at index 0.
CHAR a PAD ! -1 PAD CELL+ ! PAD 2 >URL \ Error: >URL: Requires Unicode characters, not -1 at index 1.
S" 410000dc" HEX> UTF16>              \ Error: UTF16>: Requires UTF-16, not the malformed character at index 2.
S" 41003dd8" HEX> UTF16>              \ Error: UTF16>: Requires the rest of the surrogate pair that starts at index 2, but the bytes end at index 4.
S" 410042" HEX> UTF16>                \ Error: UTF16>: Requires bytes in pairs for UTF-16, but the bytes end at index 3, partway through the unit at index 2.
S" 8080" HEX> VARINT@                 \ Error: VARINT@: Requires a varint that ends before the bytes do, but they end at index 2.
S" abc" 2 2 SLICE                     \ Error: SLICE: Requires 2 characters from index 2, but the string ends at index 3.
S" abc" 3 1 SLICE                     \ Error: SLICE: Requires 1 character from index 3, but the string ends at index 3.

256 FG                              \ Error: FG: Requires a color, such as RED or one from RGB, not 256.
16 BRIGHT                           \ Error: BRIGHT: Requires one of the colors from BLACK to WHITE, not 16.
255 256 0 RGB                       \ Error: RGB: Requires red, green and blue from 0 to 255, not 256.
0 40000 AT-DELTAXY                  \ Error: AT-DELTAXY: Requires a distance on the screen.
: NOTHING ( F: x -- y )  FDROP 0E 0E F/ ;
' NOTHING 0E 1E PLOT                \ Error: PLOT: Requires a word that leaves a finite number for some x from r1 to r2.

ALSO NET
S" localhost" 0 OPEN-SOCKET         \ Error: OPEN-SOCKET: Requires a port from 1 to 65535, not 0.
S" localhost" 1 OPEN-SOCKET         \ Error: OPEN-SOCKET: Unable to connect to localhost on port 1: Connection refused
S" localhost:80" HTTP-GET           \ Error: HTTP-GET: Unable to recognize word. HTTP-GET is in the net package, so REQUIRE net and ALSO NET first.
REQUIRE net
S" localhost:80" HTTP-GET           \ Error: HTTP-GET: net: Requires a URL that starts with http:// or https://, not localhost:80.
S" Accept" HTTP-HEADER              \ Error: HTTP-HEADER: net: Requires a header written as Name: value, not Accept.
STDIN ACCEPT-SOCKET                 \ Error: ACCEPT-SOCKET: Requires a server from CREATE-SERVER.
PREVIOUS

INTERFACE
SELECTOR GAUGE ( meter -- n )
END-INTERFACE METER
BEGIN-IMPLEMENTATION BLANK-METER
METER IMPLEMENTATION
END-IMPLEMENTATION                  \ Error: END-IMPLEMENTATION: BLANK-METER is missing GAUGE.
5 BLANK-METER GAUGE                 \ Error: GAUGE: BLANK-METER is missing GAUGE.
5 GAUGE                             \ Error: GAUGE: Requires a value of METER.
BEGIN-IMPLEMENTATION LOUD-METER
METER IMPLEMENTATION
: GAUGE ( n -- n n )  DUP ;
END-IMPLEMENTATION                  \ Error: END-IMPLEMENTATION: GAUGE in LOUD-METER takes 1 item and leaves 2, but its selector says ( meter -- n ).
5 LOUD-METER GAUGE                  \ Error: GAUGE: GAUGE in LOUD-METER left 1 more item than its selector ( meter -- n ) says.
METER IMPLEMENTATION                \ Error: IMPLEMENTATION: IMPLEMENTATION without BEGIN-IMPLEMENTATION.
END-IMPLEMENTATION                  \ Error: END-IMPLEMENTATION: END-IMPLEMENTATION without BEGIN-IMPLEMENTATION.
END-INTERFACE LOOSE                 \ Error: END-INTERFACE: END-INTERFACE without INTERFACE.
SELECTOR LOOSE ( x -- )             \ Error: SELECTOR: SELECTOR without INTERFACE.
INTERFACE
SELECTOR BARE                       \ Error: SELECTOR: Requires a stack comment that shows the value, as in SELECTOR BARE ( value -- ).
SELECTOR BARE ( xt -- )             \ Error: SELECTOR: Requires a stack comment that shows the value, as in SELECTOR BARE ( value -- ).
INTERFACE                           \ Error: INTERFACE: Cannot be used inside an interface.
BEGIN-IMPLEMENTATION INSIDE         \ Error: BEGIN-IMPLEMENTATION: Cannot be used inside an interface.
END-INTERFACE UNFINISHED
BEGIN-IMPLEMENTATION OPEN-METER
5 IMPLEMENTATION                    \ Error: IMPLEMENTATION: Requires an interface.
INTERFACE                           \ Error: INTERFACE: Cannot be used inside an implementation.
BEGIN-IMPLEMENTATION INSIDE         \ Error: BEGIN-IMPLEMENTATION: Cannot be used inside an implementation.
END-IMPLEMENTATION

FMEAN                               \ Error: FMEAN: Requires 2 values on the stack.
PAD 0 FPERCENTILE                   \ Error: FPERCENTILE: Requires 1 value on the float stack.
-1 5 FMEDIAN                        \ Error: FMEDIAN: Invalid address range.
PAD 0 FMEAN                         \ Error: FMEAN: Requires at least 1 number.
PAD 3 101E FPERCENTILE              \ Error: FPERCENTILE: Requires a percentage from 0 to 100, not 101.
PAD 3 -1E-5 FPERCENTILE             \ Error: FPERCENTILE: Requires a percentage from 0 to 100, not -1E-05.
: MIDDLE ( -- ) ( F: -- r )  PAD 0 FMEDIAN ;
MIDDLE                              \ Error: MIDDLE: FMEDIAN: Requires at least 1 number.

S" 1 0 /" EVALUATE                  \ Error: EVALUATE: /: Division by zero.
INCLUDE missing.fth                 \ Error: INCLUDE: File not found: missing.fth
INCLUDE included/broken.fth         \ Error: included/broken.fth:2:5: error: /: Division by zero. [-10]
INCLUDE included/words.fth
5 SHARE                             \ Error: SHARE: PORTION: /: Division by zero.
                                    \ Error:   at PORTION (included/words.fth:1:25)
                                    \ Error:   at SHARE (included/words.fth:2:21)
: SHARES ( -- n )  5 SHARE ;
SHARES                              \ Error: SHARES: SHARE: PORTION: /: Division by zero.
                                    \ Error:   at PORTION (included/words.fth:1:25)
                                    \ Error:   at SHARE (included/words.fth:2:21)

S" 1 0 /" 10 BLOCK SWAP MOVE
10 LOAD                             \ Error: Block 10: /: Division by zero.

CR .( End of error message tests) CR

\ Exports: OPEN-BASE64 OPEN-BASE64-EXECUTE OPEN-HEX OPEN-HEX-EXECUTE

12288 CONSTANT PIECE

: SMALLER ( u1 u2 -- u3 )  2DUP U< IF  DROP  ELSE  NIP  THEN ;

: SCOPED ( i*x fileid xt -- j*x )  SWAP DUP CLOSE-LATER DROP SWAP EXECUTE ;

: OPENED-EXECUTE ( i*x fileid xt -- j*x )  ['] SCOPED SCOPE-EXECUTE ;

: NAMED ( fileid -- addr u )
    DUP STDIN = IF  DROP S" STDIN" EXIT  THEN
    DUP STDOUT = IF  DROP S" STDOUT" EXIT  THEN
    DUP STDERR = IF  DROP S" STDERR" EXIT  THEN
    S" file id %d" FORMAT ;

: REFUSED ( fileid n addr u -- 0 n )  2>R SWAP NAMED 2R> FORMAT IOR$  0 SWAP ;

: CHECK-BYTES ( addr u -- )  ADLER32 DROP ;

: IN-PIECES ( addr u a-addr xt -- ior )
    2>R
    DUP PIECE U> IF  2DUP CHECK-BYTES  THEN
    BEGIN  DUP  WHILE
        2DUP PIECE SMALLER  TUCK  2R@ EXECUTE  ?DUP IF  NIP NIP NIP  2R> 2DROP  EXIT  THEN
        /STRING
    REPEAT
    2DROP  2R> 2DROP  0 ;

: CLOSING ( ior a-addr -- ior )  FREE  OVER IF  DROP  ELSE  NIP  THEN ;

: HELD ( a-addr -- c-addr )  2 CELLS + ;

: BASE64-PIECE ( addr u a-addr -- ior )
    {: addr u adapter :}
    adapter CELL+ @ {: kept :}
    addr  adapter HELD kept CHARS +  u MOVE
    kept u +  DUP DUP 3 MOD -  {: total whole :}
    adapter HELD whole CHARS +  total whole -  {: tail left :}
    tail left >BASE64 2DROP
    whole IF  adapter HELD whole >BASE64  adapter @ WRITE-FILE ?DUP IF  EXIT  THEN  THEN
    tail adapter HELD left CHARS MOVE  left adapter CELL+ !  0 ;

: BASE64-CLOSE ( a-addr -- ior )
    DUP CELL+ @ IF  DUP HELD OVER CELL+ @ >BASE64  2 PICK @ WRITE-FILE  ELSE  0  THEN
    SWAP CLOSING ;

BEGIN-IMPLEMENTATION BASE64-WRITER
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  ['] BASE64-PIECE IN-PIECES ;
    : FLUSH-FILE ( fileid -- ior )  @ FLUSH-FILE ;
    : CLOSE-FILE ( fileid -- ior )  BASE64-CLOSE ;
END-IMPLEMENTATION

: OPEN-BASE64 ( fileid1 -- fileid2 ior )
    DUP WRITER IMPLEMENTS? 0= IF  -269 S" Requires a value of WRITER, not %s." REFUSED EXIT  THEN
    PIECE 4 + CELLS ALLOCATE THROW  TUCK !  0 OVER CELL+ !  BASE64-WRITER 0 ;
\G Leaves a file id, fileid2, that writes what's written to it to fileid1 in base64, as >BASE64 writes a string, so a big file goes into an email, a JSON document or a web page without holding all of it in memory.
\G CLOSE-FILE on fileid2 writes the last characters, with the = that base64 can end with, so close it before fileid1:
\G
\G     STDOUT OPEN-BASE64 THROW VALUE ENCODED
\G     S" Hel" ENCODED WRITE-FILE THROW  S" lo" ENCODED WRITE-FILE THROW  ENCODED CLOSE-FILE THROW  \ SGVsbG8=
\G
\G Base64 is ASCII, so it writes characters to fileid1 itself, and they go in among the text written around them, as a picture does in a web page:
\G
\G     S" 89504e470d0a" HEX> S>FILE VALUE PICTURE
\G     : DATA-URL ( fileid -- )  STDOUT OPEN-BASE64 THROW  TUCK COPY-FID THROW  CLOSE-FILE THROW ;
\G     : IMG ( fileid -- )  S\" <img src=\"data:image/png;base64," STDOUT WRITE-FILE THROW  DATA-URL  S\" \">" STDOUT WRITE-FILE THROW ;
\G     PICTURE IMG  \ <img src="data:image/png;base64,iVBORw0K">
\G     PICTURE CLOSE-FILE THROW
\G
\G The characters are the ones >BASE64 gives for everything written, however the writes split it, with no line breaks.
\G Base64 writes 3 bytes as 4 characters, so up to 2 bytes wait in fileid2 for the next write or CLOSE-FILE, and FLUSH-FILE flushes fileid1 without them.
\G It's a value of WRITER and CLOSER, and each character written to it is a byte, so one above 255 throws exception -12 before any of the string goes out, and OPEN-TEXT over it writes text as UTF-8.
\G A write leaves the ior of the write to fileid1 if that fails.
\G The file id fileid1 stays yours and stays open, so close fileid2 first and then fileid1.
\G The ior is 0 if it worked, or -269 if fileid1 isn't open or isn't a WRITER, and then fileid2 is 0.
\G
\G OPEN-BASE64 isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-BASE64-EXECUTE, >BASE64, OPEN-HEX, COPY-FID

: OPEN-BASE64-EXECUTE ( i*x fileid1 xt -- j*x )  >R OPEN-BASE64 THROW R> OPENED-EXECUTE ;
\G Makes a file id that writes what's written to it to fileid1 in base64, as OPEN-BASE64 does, runs the word with the execution token xt with the new file id on top of the stack, and closes the new file id when xt ends, whether it returns or throws, which writes the last characters.
\G The word takes ( i*x fileid2 -- j*x ).
\G
\G     : CREDENTIALS ( fileid -- )  >R  S" ada" R@ WRITE-FILE THROW  S" :secret" R> WRITE-FILE THROW ;
\G     STDOUT ' CREDENTIALS OPEN-BASE64-EXECUTE  \ YWRhOnNlY3JldA==
\G
\G The file id fileid1 stays open, as it does for OPEN-BASE64.
\G It throws OPEN-BASE64's ior if it can't make the file id, and the ior of the last write if it fails as the file id closes.
\G
\G OPEN-BASE64-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-BASE64, SCOPE-EXECUTE

: HEX-PIECE ( addr u a-addr -- ior )  >R >HEX R> @ WRITE-FILE ;

BEGIN-IMPLEMENTATION HEX-WRITER
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  ['] HEX-PIECE IN-PIECES ;
    : FLUSH-FILE ( fileid -- ior )  @ FLUSH-FILE ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

: OPEN-HEX ( fileid1 -- fileid2 ior )
    DUP WRITER IMPLEMENTS? 0= IF  -269 S" Requires a value of WRITER, not %s." REFUSED EXIT  THEN
    1 CELLS ALLOCATE THROW  TUCK !  HEX-WRITER 0 ;
\G Leaves a file id, fileid2, that writes each byte written to it to fileid1 as two hexadecimal digits, in lowercase, as >HEX writes a string, so a dump of a big file doesn't hold all of it in memory.
\G
\G     STDOUT OPEN-HEX THROW VALUE DIGITS
\G     S" Hi" DIGITS WRITE-FILE THROW  S" !" DIGITS WRITE-FILE THROW  \ 486921
\G     DIGITS CLOSE-FILE THROW
\G
\G It writes as it goes, with nothing held back, so FLUSH-FILE flushes fileid1 and CLOSE-FILE writes nothing more.
\G It writes characters to fileid1 itself, so they go in among the text written around them.
\G It's a value of WRITER and CLOSER, and each character written to it is a byte, so one above 255 throws exception -12 before any of the string goes out, and OPEN-TEXT over it writes text as UTF-8.
\G A write leaves the ior of the write to fileid1 if that fails.
\G The file id fileid1 stays yours and stays open, so close fileid2 first and then fileid1.
\G The ior is 0 if it worked, or -269 if fileid1 isn't open or isn't a WRITER, and then fileid2 is 0.
\G
\G OPEN-HEX isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-HEX-EXECUTE, >HEX, OPEN-BASE64, OPEN-HASH

: OPEN-HEX-EXECUTE ( i*x fileid1 xt -- j*x )  >R OPEN-HEX THROW R> OPENED-EXECUTE ;
\G Makes a file id that writes each byte written to it to fileid1 as two hexadecimal digits, as OPEN-HEX does, runs the word with the execution token xt with the new file id on top of the stack, and closes the new file id when xt ends, whether it returns or throws.
\G The word takes ( i*x fileid2 -- j*x ).
\G
\G     : HEADER ( fileid -- )  >R  S" 89504e47" HEX> R> WRITE-FILE THROW ;
\G     STDOUT ' HEADER OPEN-HEX-EXECUTE  \ 89504e47
\G
\G The file id fileid1 stays open, as it does for OPEN-HEX.
\G It throws OPEN-HEX's ior if it can't make the file id.
\G
\G OPEN-HEX-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-HEX, SCOPE-EXECUTE

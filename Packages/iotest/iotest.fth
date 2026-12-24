\ Stream test kit: file ids that read and write a few characters at a time, wait, or fail, and checks that a reader, a writer or a file system keeps the stream contracts.
\ Exports: OPEN-TRICKLE OPEN-SLOW OPEN-FAILING CHECK-READER CHECK-WRITER CHECK-FILE-SYSTEM

PACKAGE IOTEST-PARTS

: FAIL ( i*x addr u -- )  FORMAT -279 -ROT THROW$ ;

: SIDES ( fileid -- n )  DUP READER IMPLEMENTS? 1 AND  SWAP WRITER IMPLEMENTS? 2 AND  OR ;

: WRAPPED ( fileid x1 x2 xt1 xt2 xt3 -- fileid2 ior )
    {: file one two reads writes both :}
    file SIDES ?DUP 0= IF  0 -269 EXIT  THEN
    3 CELLS ALLOCATE THROW  file OVER !  one OVER CELL+ !  two OVER 2 CELLS + !
    SWAP CASE
        1 OF  reads  ENDOF
        2 OF  writes  ENDOF
        both SWAP
    ENDCASE
    EXECUTE 0 ;

: PASS-FLUSH ( a-addr -- ior )  @ FLUSH-FILE ;

: TRICKLE-READ ( addr u a-addr -- u2 ior )  >R  R@ CELL+ @ MIN  R> @ READ-FILE ;

: TRICKLE-WRITE ( addr u a-addr -- ior )
    {: wrapped :}
    BEGIN  DUP  WHILE
        DUP wrapped CELL+ @ MIN
        2 PICK OVER wrapped @ WRITE-FILE ?DUP IF  >R 2DROP DROP R> EXIT  THEN
        /STRING
    REPEAT
    2DROP 0 ;

BEGIN-IMPLEMENTATION TRICKLING-READER
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  TRICKLE-READ ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION TRICKLING-WRITER
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  TRICKLE-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  PASS-FLUSH ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION TRICKLING-BOTH
    READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  TRICKLE-READ ;
    : WRITE-FILE ( addr u fileid -- ior )  TRICKLE-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  PASS-FLUSH ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

: SLOW-READ ( addr u a-addr -- u2 ior )  DUP CELL+ @ MS  @ READ-FILE ;

: SLOW-WRITE ( addr u a-addr -- ior )  DUP CELL+ @ MS  @ WRITE-FILE ;

BEGIN-IMPLEMENTATION SLOWED-READER
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  SLOW-READ ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION SLOWED-WRITER
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  SLOW-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  PASS-FLUSH ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION SLOWED-BOTH
    READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  SLOW-READ ;
    : WRITE-FILE ( addr u fileid -- ior )  SLOW-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  PASS-FLUSH ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

: FAILING-READ ( addr u a-addr -- u2 ior )
    {: wrapped :}
    wrapped CELL+ @ 0= IF  2DROP 0 wrapped 2 CELLS + @ EXIT  THEN
    wrapped CELL+ @ MIN  wrapped @ READ-FILE  OVER NEGATE wrapped CELL+ +! ;

: FAILING-WRITE ( addr u a-addr -- ior )
    {: wrapped :}
    DUP wrapped CELL+ @ U> IF
        DROP wrapped CELL+ @  0 wrapped CELL+ !
        wrapped @ WRITE-FILE ?DUP IF  EXIT  THEN
        wrapped 2 CELLS + @ EXIT
    THEN
    DUP NEGATE wrapped CELL+ +!  wrapped @ WRITE-FILE ;

BEGIN-IMPLEMENTATION FAILING-READER
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  FAILING-READ ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION FAILING-WRITER
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  FAILING-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  PASS-FLUSH ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION FAILING-BOTH
    READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  FAILING-READ ;
    : WRITE-FILE ( addr u fileid -- ior )  FAILING-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  PASS-FLUSH ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

CREATE PIECES  1 , 2 , 3 , 7 , 64 , 4096 ,
6 CONSTANT #PIECES

: ASCII? ( addr u -- flag )  TRUE -ROT  CHARS OVER + SWAP ?DO  I C@ 127 U> IF  DROP FALSE LEAVE  THEN  1 CHARS +LOOP ;

: GUARDED ( fileid -- fileid reg )  DUP CLOSER IMPLEMENTS? IF  DUP CLOSE-LATER  ELSE  0  THEN ;

: CLOSED ( fileid reg -- )
    ?DUP 0= IF  DROP EXIT  THEN
    DISMISS  CLOSE-FILE ?DUP IF  S" CLOSE-FILE left the ior %d." FAIL  THEN ;

: SAME ( addr1 u1 addr2 u2 addr3 u3 -- )
    2>R 2OVER 2OVER COMPARE IF  2R> FAIL  THEN  2R> 2DROP 2DROP 2DROP ;

: IN-PIECES ( xt addr u addr2 u2 -- )
    {: maker text size got piece :}
    maker EXECUTE GUARDED {: file reg :}
    got 0 file READ-FILE 2DUP OR IF  S" Reading 0 characters left %d and the ior %d, not 0 0." FAIL  THEN  2DROP
    0 BEGIN
        DUP size U> IF  piece size S" Reading %d at a time gave more than the %d characters it has." FAIL  THEN
        got OVER CHARS +  piece  file READ-FILE
        ?DUP IF  NIP piece SWAP ROT S" Reading %d at a time left the ior %d after %d characters." FAIL  THEN
        DUP piece U> IF  piece SWAP S" Reading %d at a time left %d characters." FAIL  THEN
        ?DUP
    WHILE
        +
    REPEAT
    >R  got R@ text size COMPARE IF  piece got R@ text size S" Reading %d at a time gave %.60q, not %.60q." FAIL  THEN  R> DROP
    got piece file READ-FILE 2DUP OR IF  piece -ROT S" Reading %d at a time, a read after the end left %d and the ior %d, not 0 0." FAIL  THEN  2DROP
    file reg CLOSED ;

: EXACTLY ( xt addr u addr2 -- )
    {: maker text size got :}
    maker EXECUTE GUARDED {: file reg :}
    got size file READ-EXACTLY  ?DUP IF  size -ROT S" READ-EXACTLY of all %d characters left %d and the ior %d." FAIL  THEN  DROP
    got size text size  S" READ-EXACTLY gave %.60q, not %.60q." SAME
    got 1 file READ-EXACTLY  -39 <> SWAP 0<> OR IF  S" READ-EXACTLY after the end didn't leave 0 and the ior -39." FAIL  THEN
    file SEEKER IMPLEMENTS?  text size ASCII?  AND IF
        file FILE-POSITION THROW  size 0 D= 0= IF  S" FILE-POSITION at the end wasn't the number of characters read." FAIL  THEN
        file FILE-SIZE THROW  size 0 D= 0= IF  S" FILE-SIZE wasn't the number of characters read." FAIL  THEN
        size 2/ 0 file REPOSITION-FILE ?DUP IF  S" REPOSITION-FILE to the middle left the ior %d." FAIL  THEN
        file FILE-POSITION THROW  size 2/ 0 D= 0= IF  S" FILE-POSITION after REPOSITION-FILE wasn't where it went." FAIL  THEN
        got size size 2/ - file READ-EXACTLY THROW
        got SWAP  text size size 2/ /STRING  S" Reading after REPOSITION-FILE gave %.60q, not %.60q." SAME
    THEN
    file reg CLOSED ;

: READER-CHECKS ( xt addr u addr2 -- )
    {: maker text size got :}
    #PIECES 0 DO
        maker text size got PIECES I CELLS + @  ['] IN-PIECES SCOPE-EXECUTE
    LOOP
    maker text size got ['] EXACTLY SCOPE-EXECUTE ;

: READS-ALIKE ( xt addr u -- )  DUP CHARS 4096 CHARS + 1 CHARS + ['] READER-CHECKS ALLOCATE-EXECUTE ;

: SENTENCE ( -- addr u )  S" The quick brown fox jumps over the lazy dog" ;

: WRITE-PIECES ( fileid -- )
    {: file :}
    SENTENCE DROP 0 file WRITE-FILE ?DUP IF  S" Writing 0 characters left the ior %d." FAIL  THEN
    0 1 BEGIN
        OVER SENTENCE NIP U<
    WHILE
        SENTENCE NIP 2 PICK - OVER MIN
        SENTENCE DROP 3 PICK CHARS + OVER file WRITE-FILE ?DUP IF  S" Writing %d characters left the ior %d." FAIL  THEN
        ROT + SWAP 1+
    REPEAT
    2DROP ;

: WRITER-CHECKS ( xt1 xt2 -- )
    {: maker written :}
    maker EXECUTE GUARDED {: file reg :}
    file WRITE-PIECES
    S" , and again." file WRITE-LINE ?DUP IF  S" WRITE-LINE left the ior %d." FAIL  THEN
    5000 CHARS ALLOCATE THROW  DUP FREE-LATER DROP  {: long :}
    5000 0 DO  I 10 MOD [CHAR] 0 + long I CHARS + C!  LOOP
    long 5000 file WRITE-FILE ?DUP IF  S" Writing 5000 characters left the ior %d." FAIL  THEN
    file FLUSH-FILE ?DUP IF  S" FLUSH-FILE left the ior %d." FAIL  THEN
    file SEEKER IMPLEMENTS? IF
        file FILE-POSITION THROW  SENTENCE NIP 13 + 5000 + 0 D= 0= IF  S" FILE-POSITION after the writes wasn't the number of characters written." FAIL  THEN
    THEN
    file reg CLOSED
    written EXECUTE {: addr u :}
    u SENTENCE NIP 13 + 5000 + <> IF  u S" The file id took %d characters, not 5056." FAIL  THEN
    addr SENTENCE NIP  SENTENCE  S" The file id took %.60q, not %.60q." SAME
    addr SENTENCE NIP CHARS + 13  S\" , and again.\n"  S" Then it took %q, not %q." SAME
    addr u 5000 - CHARS + 5000 long 5000  S" Then it took %.60q, not %.60q." SAME ;

VARIABLE WALKED
2VARIABLE WALKED-PATH
VARIABLE NAMES
DEFER VISITING

: OPEN-WALKED ( -- fileid )
    WALKED-PATH 2@ R/O WALKED @ FS-OPEN ?DUP IF  >R DROP WALKED-PATH 2@ R> S" FS-OPEN of %q left the ior %d." FAIL  THEN ;

: COLLECT ( addr u -- )
    2DUP [CHAR] / SCAN NIP IF  S" FS-DIR gave the name %q, which has a / in it." FAIL  THEN
    2DUP S" ." COMPARE 0= >R  2DUP S" .." COMPARE 0= R> OR  OVER 0= OR IF  S" FS-DIR gave the name %q." FAIL  THEN
    NAMES $+!  S" /" NAMES $+! ;

: LISTING ( addr u -- addr2 u2 )
    NAMES $FREE
    2DUP WALKED @ ['] COLLECT FS-DIR ?DUP IF  S" FS-DIR of %q left the ior %d, though FS-STATUS says it's a folder." FAIL  THEN
    2DROP NAMES $@ SAVE-MEM  NAMES $FREE ;

: CHILD ( addr1 u1 addr2 u2 -- addr3 u3 )
    2OVER S" ." COMPARE 0= IF  2SWAP 2DROP SAVE-MEM EXIT  THEN
    S" %s/%s" FORMAT SAVE-MEM ;

: WALK-NAME ( addr1 u1 addr2 u2 addr3 u3 -- addr1 u1 addr3 u3 )
    DUP 0= IF  2DROP EXIT  THEN
    2SWAP 2OVER COMPARE 0= IF  S" FS-DIR of %q gave %q twice." FAIL  THEN
    2OVER 2OVER CHILD  OVER FREE-LATER DROP  VISITING ;

: WALK ( addr u -- )
    2DUP LISTING  OVER FREE-LATER DROP
    0 0 2SWAP [CHAR] / ['] WALK-NAME SPLIT  2DROP 2DROP ;

: CHECK-FILE ( addr u -- )
    2DUP WALKED @ ['] 2DROP FS-DIR 0= IF  S" FS-DIR of the file %q left 0, as if it were a folder." FAIL  THEN
    2DUP WALKED-PATH 2!
    OPEN-WALKED  DUP SLURP-FID  ROT CLOSE-FILE THROW  OVER FREE-LATER DROP
    ['] OPEN-WALKED -ROT READS-ALIKE  2DROP ;

: VISIT ( addr u -- )
    2DUP WALKED @ FS-STATUS ?DUP IF  NIP S" FS-DIR listed %q, but FS-STATUS of it left the ior %d." FAIL  THEN
    IF  ['] WALK  ELSE  ['] CHECK-FILE  THEN  SCOPE-EXECUTE ;

' VISIT IS VISITING

PUBLIC

: OPEN-TRICKLE ( fileid1 u -- fileid2 ior )
    DUP 1 < IF  -24 S" Requires a u of at least 1." THROW$  THEN
    0 ['] TRICKLING-READER ['] TRICKLING-WRITER ['] TRICKLING-BOTH WRAPPED ;
\G Leaves a file id, fileid2, that reads and writes through fileid1 at most u characters at a time, so a test can check that a word copes with short reads, as a socket or a pipe gives them.
\G
\G     REQUIRE iotest
\G     S" Hello, world" S>FILE VALUE GREETING
\G     GREETING 3 OPEN-TRICKLE THROW VALUE SLOWLY
\G     PAD 80 SLOWLY READ-FILE THROW  PAD SWAP TYPE  \ Hel
\G     SLOWLY CLOSE-FILE THROW  GREETING CLOSE-FILE THROW
\G
\G A word that reads a fixed number of characters with READ-FILE alone gets fewer than it asked for, so this shows where it needs READ-EXACTLY.
\G A write goes to fileid1 as writes of u characters, so the other end of a pipe or a socket sees it in pieces.
\G It's a READER when fileid1 is, and a WRITER when fileid1 is.
\G The new file id is yours, and stays open until you close it with CLOSE-FILE.
\G The file id fileid1 stays yours and stays open, so close fileid2 first and then fileid1.
\G The ior is 0 if it worked, or -269 if fileid1 isn't open or is neither a READER nor a WRITER, and then fileid2 is 0.
\G It throws exception -24 if u is 0.
\G
\G OPEN-TRICKLE is in the iotest package, so REQUIRE iotest first.
\G It's the same as Go's iotest.OneByteReader when u is 1.
\G
\G See also: OPEN-SLOW, OPEN-FAILING, CHECK-READER, READ-EXACTLY

: OPEN-SLOW ( fileid1 u -- fileid2 ior )
    0 ['] SLOWED-READER ['] SLOWED-WRITER ['] SLOWED-BOTH WRAPPED ;
\G Leaves a file id, fileid2, that reads and writes through fileid1, and waits u milliseconds before each read and each write, as a slow network does.
\G Under FAKE-CLOCK-EXECUTE the waits take no time, so a test checks a timeout at once:
\G
\G     REQUIRE iotest
\G     S" Hello" S>FILE VALUE GREETING
\G     GREETING 5000 OPEN-SLOW THROW VALUE SLOW
\G     : FIRST ( -- )  PAD 80 SLOW READ-FILE THROW DROP ;
\G     : IMPATIENT ( -- )  1000 ['] FIRST TIMEOUT-EXECUTE ;
\G     : FAKED ( -- )  0 ['] IMPATIENT FAKE-CLOCK-EXECUTE ;
\G     ' FAKED CATCH .  \ -292
\G     SLOW CLOSE-FILE THROW  GREETING CLOSE-FILE THROW
\G
\G It's a READER when fileid1 is, and a WRITER when fileid1 is.
\G The new file id is yours, and stays open until you close it with CLOSE-FILE.
\G The file id fileid1 stays yours and stays open, so close fileid2 first and then fileid1.
\G The ior is 0 if it worked, or -269 if fileid1 isn't open or is neither a READER nor a WRITER, and then fileid2 is 0.
\G Other tasks take turns while it waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G OPEN-SLOW is in the iotest package, so REQUIRE iotest first.
\G
\G See also: OPEN-TRICKLE, OPEN-FAILING, FAKE-CLOCK-EXECUTE, TIMEOUT-EXECUTE, MS

: OPEN-FAILING ( fileid1 u n -- fileid2 ior )
    DUP 0= IF  -24 S" Requires an ior that isn't 0." THROW$  THEN
    ['] FAILING-READER ['] FAILING-WRITER ['] FAILING-BOTH WRAPPED ;
\G Leaves a file id, fileid2, that reads and writes the first u characters through fileid1, and then leaves the ior n, so a test can check what a word does when a stream fails partway.
\G
\G     REQUIRE iotest
\G     S" Hello, world" S>FILE VALUE GREETING
\G     GREETING 5 -70 OPEN-FAILING THROW VALUE BROKEN
\G     PAD 80 BROKEN READ-FILE . .  \ 0 5
\G     PAD 80 BROKEN READ-FILE . .  \ -70 0
\G     BROKEN CLOSE-FILE THROW  GREETING CLOSE-FILE THROW
\G
\G A write that goes past u characters writes the part up to u, and then leaves n.
\G It's a READER when fileid1 is, and a WRITER when fileid1 is.
\G The new file id is yours, and stays open until you close it with CLOSE-FILE.
\G The file id fileid1 stays yours and stays open, so close fileid2 first and then fileid1.
\G The ior is 0 if it worked, or -269 if fileid1 isn't open or is neither a READER nor a WRITER, and then fileid2 is 0.
\G It throws exception -24 if n is 0, since that would be an end, which OPEN-LIMIT gives.
\G
\G OPEN-FAILING is in the iotest package, so REQUIRE iotest first.
\G It's like Go's iotest.ErrReader and iotest.TimeoutReader.
\G
\G See also: OPEN-TRICKLE, OPEN-SLOW, OPEN-LIMIT

: CHECK-READER ( xt addr u -- )  READS-ALIKE ;
\G Checks that the file ids the word with the execution token xt makes read the string, and keep the stream contracts while they do, and throws exception -279 with what's wrong if they don't, as Go's iotest.TestReader does.
\G The word takes ( -- fileid ), and makes a new file id each time, which CHECK-READER closes.
\G
\G     REQUIRE iotest
\G     : SAMPLE ( -- fileid )  S" one line" S>FILE ;
\G     ' SAMPLE S" one line" CHECK-READER
\G     ' SAMPLE S" two lines" ' CHECK-READER CATCH .  \ -279
\G
\G It reads with READ-FILE 1, 2, 3, 7, 64 and 4096 characters at a time, and checks that each read leaves at most what it asked for, 0 only at the end, and 0 again after it, with an ior of 0.
\G Then it checks that READ-EXACTLY reads the string and then leaves -39.
\G For a SEEKER, it checks FILE-POSITION, FILE-SIZE and REPOSITION-FILE as well, when the string is ASCII, so that its characters and its bytes agree.
\G A package's own READER passes it when it's right, so a test of the package can use it as it uses T{ and }T.
\G
\G CHECK-READER is in the iotest package, so REQUIRE iotest first.
\G
\G See also: CHECK-WRITER, CHECK-FILE-SYSTEM, OPEN-TRICKLE, READER

: CHECK-WRITER ( xt1 xt2 -- )  ['] WRITER-CHECKS SCOPE-EXECUTE ;
\G Checks that a file id that the word with the execution token xt1 makes takes what's written to it, and throws exception -279 with what's wrong if it doesn't.
\G The word with xt1 takes ( -- fileid ), and the word with xt2 takes ( -- addr u ) and leaves what reached the file id's other end once it was closed.
\G
\G     REQUIRE iotest
\G     VARIABLE TAKEN
\G     : SINK ( -- fileid )  S" " TAKEN $!  TAKEN $>FILE ;
\G     : SUNK ( -- addr u )  TAKEN $@ ;
\G     ' SINK ' SUNK CHECK-WRITER
\G     TAKEN $FREE
\G
\G It writes with WRITE-FILE 0 characters and then pieces of 1, 2 and more, a line with WRITE-LINE, and 5000 characters at once, flushes it with FLUSH-FILE, and closes it with CLOSE-FILE, checking that each ior is 0.
\G For a SEEKER, it checks FILE-POSITION after the writes as well.
\G The text is ASCII, so it reads the same as bytes and as UTF-8.
\G
\G CHECK-WRITER is in the iotest package, so REQUIRE iotest first.
\G
\G See also: CHECK-READER, CHECK-FILE-SYSTEM, OPEN-BUFFERED, WRITER

: CHECK-FILE-SYSTEM ( fs -- )
    DUP FILE-SYSTEM IMPLEMENTS? 0= IF  -269 S" Requires a value of FILE-SYSTEM." THROW$  THEN
    WALKED !
    S" ." WALKED @ FS-STATUS ?DUP IF  S" FS-STATUS of the top folder left the ior %d." FAIL  THEN
    0= IF  S" FS-STATUS says the top folder is a file." FAIL  THEN
    S" iotest-missing.none" WALKED @ FS-STATUS NIP 0= IF  S" FS-STATUS of a missing file left 0." FAIL  THEN
    S" iotest-missing.none" R/O WALKED @ FS-OPEN NIP 0= IF  S" FS-OPEN of a missing file left 0." FAIL  THEN
    S" ." ['] WALK SCOPE-EXECUTE ;
\G Checks that the file system fs agrees with itself, and throws exception -279 with what's wrong if it doesn't, as Go's fstest.TestFS does.
\G
\G     REQUIRE iotest
\G     MEMORY-SYSTEM VALUE NOTES
\G     : SETUP ( -- )  S" todo" MAKE-DIR THROW  S" Buy milk" S" todo/today.txt" SPIT-FILE ;
\G     NOTES ' SETUP FILE-SYSTEM-EXECUTE
\G     NOTES CHECK-FILE-SYSTEM
\G     NOTES FREE THROW
\G
\G It lists each folder with FS-DIR from the top, and checks that the names are neither empty, . nor .., have no / in them and don't repeat.
\G It checks that FS-STATUS knows each name, that FS-DIR of a file fails, and that a missing file is missing.
\G Then it opens each file with FS-OPEN and checks it with CHECK-READER against what SLURP-FID reads from it.
\G So a FILE-SYSTEM written in Forth, or one from ZIP-SYSTEM or TAR-SYSTEM over a new archive, is checked by one word.
\G
\G CHECK-FILE-SYSTEM is in the iotest package, so REQUIRE iotest first.
\G
\G See also: CHECK-READER, FILE-SYSTEM, FS-DIR, FS-OPEN, FS-STATUS

END-PACKAGE

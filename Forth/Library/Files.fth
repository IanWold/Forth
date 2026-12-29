\ Exports: OPEN-LIMIT OPEN-LIMIT-EXECUTE OPEN-SLICE OPEN-SLICE-EXECUTE OPEN-CONCAT OPEN-CONCAT-EXECUTE OPEN-TEE OPEN-TEE-EXECUTE OPEN-FANOUT OPEN-FANOUT-EXECUTE OPEN-COUNTING OPEN-COUNTING-EXECUTE OPEN-BUFFERED OPEN-BUFFERED-EXECUTE COPY-EXACTLY MEMORY-PIPE

4096 CONSTANT CHUNK

: CELLS-ALLOCATED ( u -- a-addr )  CELLS ALLOCATE THROW ;

: SMALLER ( u1 u2 -- u3 )  2DUP U< IF  DROP  ELSE  NIP  THEN ;

: SCOPED ( i*x fileid xt -- j*x )  SWAP DUP CLOSE-LATER DROP SWAP EXECUTE ;

: OPENED-EXECUTE ( i*x fileid xt -- j*x )  ['] SCOPED SCOPE-EXECUTE ;

: NAMED ( fileid -- addr u )
    DUP STDIN = IF  DROP S" STDIN" EXIT  THEN
    DUP STDOUT = IF  DROP S" STDOUT" EXIT  THEN
    DUP STDERR = IF  DROP S" STDERR" EXIT  THEN
    S" file id %d" FORMAT ;

: REFUSED ( fileid n addr u -- 0 n )  2>R SWAP NAMED 2R> FORMAT IOR$  0 SWAP ;

: GATHER ( x1 ... xn n -- a-addr )
    DUP 0< IF  -24 S" Requires a count of at least 0." THROW$  THEN
    DUP 2 + CELLS-ALLOCATED {: n ids :}
    n ids !  0 ids CELL+ !
    n 0 ?DO  ids n 1+ I - CELLS + !  LOOP
    ids ;

: GATHERED ( a-addr1 u -- a-addr2 )  2 + CELLS + ;

: MISFIT ( a-addr interface -- fileid true | false )
    {: ids kind :}
    ids @ 0 ?DO
        ids I GATHERED @  DUP kind IMPLEMENTS? 0= IF  TRUE UNLOOP EXIT  THEN  DROP
    LOOP
    FALSE ;

: GATHERED-OPEN ( a-addr interface xt addr u -- fileid ior )
    2>R >R  OVER SWAP MISFIT IF  RDROP  SWAP FREE DROP  -269 2R> REFUSED EXIT  THEN
    R> 2R> 2DROP EXECUTE 0 ;

BEGIN-IMPLEMENTATION LIMITED
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )
        >R  R@ CELL+ @ SMALLER  DUP 0= IF  NIP RDROP 0 EXIT  THEN
        R@ @ READ-FILE  OVER NEGATE R> CELL+ +! ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

: OPEN-LIMIT ( fileid1 u -- fileid2 ior )
    OVER READER IMPLEMENTS? 0= IF  DROP -269 S" Requires a value of READER, not %s." REFUSED EXIT  THEN
    2 CELLS-ALLOCATED  TUCK CELL+ !  TUCK !  LIMITED 0 ;
\G Leaves a file id, fileid2, that reads what fileid1 reads and ends after u characters, as Go's io.LimitReader does.
\G
\G     S" Hello, world" S>FILE VALUE GREETING
\G     GREETING 5 OPEN-LIMIT THROW VALUE FIRST
\G     FIRST SLURP-FID  2DUP TYPE  DROP FREE THROW  \ Hello
\G     FIRST CLOSE-FILE THROW  GREETING CLOSE-FILE THROW
\G
\G It never asks fileid1 for more than u characters, so what's after them stays in fileid1 for the next read, and a program can read a part of known length, or keep a download or a log within a size it can hold.
\G It ends quietly at u, so use READ-EXACTLY or COPY-EXACTLY instead to fail when fileid1 ends first.
\G The file id fileid1 stays yours and stays open, so close fileid2 first and then fileid1.
\G The ior is 0 if it worked, or -269 if fileid1 isn't open or isn't a READER, and then fileid2 is 0.
\G
\G OPEN-LIMIT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-LIMIT-EXECUTE, OPEN-SLICE, READ-EXACTLY, COPY-EXACTLY, OPEN-CONCAT

: OPEN-LIMIT-EXECUTE ( i*x fileid1 u xt -- j*x )  >R OPEN-LIMIT THROW R> OPENED-EXECUTE ;
\G Makes a file id that ends after u characters of fileid1, as OPEN-LIMIT does, runs the word with the execution token xt with the new file id on top of the stack, and closes the new file id when xt ends, whether it returns or throws.
\G The word takes ( i*x fileid2 -- j*x ).
\G
\G     : .ALL ( fileid -- )  SLURP-FID  2DUP TYPE  DROP FREE THROW ;
\G     : .HEADER ( fileid -- )  4 ['] .ALL OPEN-LIMIT-EXECUTE ;
\G     S" GIF8 and the rest" ' .HEADER S>FILE-EXECUTE  \ GIF8
\G
\G The file id fileid1 stays open, as it does for OPEN-LIMIT.
\G It throws OPEN-LIMIT's ior if it can't make the file id.
\G
\G OPEN-LIMIT-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-LIMIT, SCOPE-EXECUTE

: SLICE-READ ( addr u a-addr -- u2 ior )
    {: addr u slice :}
    slice 2 CELLS + @  slice 3 CELLS + @  2DUP U> 0= IF  2DROP 0 0 EXIT  THEN
    - u SMALLER
    slice CELL+ @ slice 3 CELLS + @ +  0  slice @ REPOSITION-FILE ?DUP IF  NIP 0 SWAP EXIT  THEN
    addr SWAP slice @ READ-FILE ?DUP IF  EXIT  THEN
    DUP 0= IF  -39 S" Requires the rest of the slice, but the file has become shorter." IOR$ EXIT  THEN
    DUP slice 3 CELLS + +!  0 ;

BEGIN-IMPLEMENTATION SLICED
    READER IMPLEMENTATION
    SEEKER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  SLICE-READ ;
    : FILE-POSITION ( fileid -- ud ior )  3 CELLS + @ 0 0 ;
    : REPOSITION-FILE ( ud fileid -- ior )  SWAP IF  2DROP -73 S" Requires a position that fits in a cell." IOR$ EXIT  THEN  3 CELLS + !  0 ;
    : FILE-SIZE ( fileid -- ud ior )  2 CELLS + @ 0 0 ;
    : RESIZE-FILE ( ud fileid -- ior )  DROP 2DROP -74 S" Requires a file id that writes, but a slice only reads." IOR$ ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

: OPEN-SLICE ( fileid1 u1 u2 -- fileid2 ior )
    {: file start length :}
    file READER IMPLEMENTS?  file SEEKER IMPLEMENTS?  AND 0= IF  file -269 S" Requires a value of READER and SEEKER, not %s." REFUSED EXIT  THEN
    file FILE-SIZE ?DUP IF  NIP NIP 0 SWAP EXIT  THEN
    IF  DROP -1  THEN
    DUP start length + U< IF  length start ROT S" Requires %d characters from position %d, but the file has %d." FORMAT  -39 -ROT IOR$  0 SWAP EXIT  THEN  DROP
    4 CELLS-ALLOCATED  file OVER !  start OVER CELL+ !  length OVER 2 CELLS + !  0 OVER 3 CELLS + !
    SLICED 0 ;
\G Leaves a file id, fileid2, that reads the u2 characters of fileid1 from position u1, as Go's io.SectionReader does.
\G It's a value of SEEKER, with positions from 0 at u1 and a size of u2, so a format that keeps parts at known places, such as a file inside an archive, reads each part as a file of its own:
\G
\G     S" headerBODYtrailer" S>FILE VALUE PACKED
\G     PACKED 6 4 OPEN-SLICE THROW VALUE BODY
\G     BODY FILE-SIZE THROW D.  \ 4
\G     BODY SLURP-FID  2DUP TYPE  DROP FREE THROW  \ BODY
\G     BODY CLOSE-FILE THROW  PACKED CLOSE-FILE THROW
\G
\G Each read repositions fileid1 first, so other reads of fileid1, and other slices of it, can come between.
\G REPOSITION-FILE can go past the end, where reads leave 0, as they do in a file, and RESIZE-FILE leaves -74, since the slice only reads.
\G The file id fileid1 stays yours and stays open, so close fileid2 first and then fileid1.
\G The ior is 0 if it worked, -39 if the span goes past the end of fileid1, or -269 if fileid1 isn't open or isn't both a READER and a SEEKER, and then fileid2 is 0.
\G A read leaves -39 too if fileid1 has become shorter since.
\G
\G OPEN-SLICE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-SLICE-EXECUTE, OPEN-LIMIT, REPOSITION-FILE, SEEKER

: OPEN-SLICE-EXECUTE ( i*x fileid1 u1 u2 xt -- j*x )  >R OPEN-SLICE THROW R> OPENED-EXECUTE ;
\G Makes a file id that reads the u2 characters of fileid1 from u1, as OPEN-SLICE does, runs the word with the execution token xt with the new file id on top of the stack, and closes the new file id when xt ends, whether it returns or throws.
\G The word takes ( i*x fileid2 -- j*x ).
\G
\G     : .ALL ( fileid -- )  SLURP-FID  2DUP TYPE  DROP FREE THROW ;
\G     : .BODY ( fileid -- )  6 4 ['] .ALL OPEN-SLICE-EXECUTE ;
\G     S" headerBODYtrailer" ' .BODY S>FILE-EXECUTE  \ BODY
\G
\G The file id fileid1 stays open, as it does for OPEN-SLICE.
\G It throws OPEN-SLICE's ior if it can't make the file id.
\G
\G OPEN-SLICE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-SLICE, SCOPE-EXECUTE

: CONCAT-READ ( addr u a-addr -- u2 ior )
    {: addr u ids :}
    BEGIN  ids CELL+ @  ids @  <  WHILE
        addr u  ids DUP CELL+ @ GATHERED @  READ-FILE
        2DUP OR IF  EXIT  THEN  2DROP
        1 ids CELL+ +!
    REPEAT
    0 0 ;

BEGIN-IMPLEMENTATION CONCATENATED
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  CONCAT-READ ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

: OPEN-CONCAT ( fileid1 ... fileidn n -- fileid ior )  GATHER READER ['] CONCATENATED S" Requires values of READER, not %s." GATHERED-OPEN ;
\G Leaves a file id that reads the n file ids in turn, fileid1 first, each to its end, as Go's io.MultiReader does.
\G
\G     S" Hello, " S>FILE VALUE GREETING  S" world" S>FILE VALUE NAME
\G     GREETING NAME 2 OPEN-CONCAT THROW VALUE BOTH
\G     BOTH SLURP-FID  2DUP TYPE  DROP FREE THROW  \ Hello, world
\G     BOTH CLOSE-FILE THROW  NAME CLOSE-FILE THROW  GREETING CLOSE-FILE THROW
\G
\G So a program reads a set of rotated logs, or a header kept apart from a body, as one stream.
\G A read leaves characters from one file id at a time, so one that ends a line in the middle of it leaves the rest of the line for the next read, which READ-LINE and EACH-LINE put together.
\G A READ-FILE that crosses from one to the next leaves fewer characters than it asked for, so use READ-EXACTLY to fill the memory.
\G The file ids stay yours and stay open, so close fileid first and then them.
\G The ior is 0 if it worked, or -269 if one of them isn't open or isn't a READER, and then fileid is 0.
\G It throws exception -24 if n is negative.
\G
\G OPEN-CONCAT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-CONCAT-EXECUTE, OPEN-FANOUT, OPEN-GUNZIP, READ-EXACTLY

: OPEN-CONCAT-EXECUTE ( i*x fileid1 ... fileidn n xt -- j*x )  >R OPEN-CONCAT THROW R> OPENED-EXECUTE ;
\G Makes a file id that reads the n file ids in turn, as OPEN-CONCAT does, runs the word with the execution token xt with the new file id on top of the stack, and closes the new file id when xt ends, whether it returns or throws.
\G The word takes ( i*x fileid -- j*x ).
\G
\G     : .ALL ( fileid -- )  SLURP-FID  2DUP TYPE  DROP FREE THROW ;
\G     S" one " S>FILE VALUE FIRST  S" two" S>FILE VALUE SECOND
\G     FIRST SECOND 2 ' .ALL OPEN-CONCAT-EXECUTE  \ one two
\G     SECOND CLOSE-FILE THROW  FIRST CLOSE-FILE THROW
\G
\G The file ids stay open, as they do for OPEN-CONCAT.
\G It throws OPEN-CONCAT's ior if it can't make the file id.
\G
\G OPEN-CONCAT-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-CONCAT, SCOPE-EXECUTE

BEGIN-IMPLEMENTATION TEED
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )
        >R  OVER SWAP R@ @ READ-FILE  ?DUP IF  RDROP ROT DROP EXIT  THEN
        TUCK  R> CELL+ @ WRITE-FILE ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

: OPEN-TEE ( fileid1 fileid2 -- fileid3 ior )
    OVER READER IMPLEMENTS? 0= IF  DROP -269 S" Requires a value of READER as fileid1, not %s." REFUSED EXIT  THEN
    DUP WRITER IMPLEMENTS? 0= IF  NIP -269 S" Requires a value of WRITER as fileid2, not %s." REFUSED EXIT  THEN
    2 CELLS-ALLOCATED  TUCK CELL+ !  TUCK !  TEED 0 ;
\G Leaves a file id, fileid3, that reads what fileid1 reads and writes each part it reads to fileid2, as Go's io.TeeReader does.
\G So a program can keep a copy of what it reads, or hash it with OPEN-HASH, as it goes:
\G
\G     S" abc" S>FILE VALUE DOWNLOAD
\G     ' SHA256 OPEN-HASH VALUE HASHER
\G     DOWNLOAD HASHER OPEN-TEE THROW VALUE CHECKED
\G     CHECKED SLURP-FID  2DUP TYPE  DROP FREE THROW  \ abc
\G     HASHER DIGEST >HEX TYPE  \ ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad
\G     CHECKED CLOSE-FILE THROW  HASHER CLOSE-FILE THROW  DOWNLOAD CLOSE-FILE THROW
\G
\G It writes what each READ-FILE leaves before the read returns, so fileid2 has had all of it once fileid3 is read to its end.
\G READ-LINE and EACH-LINE read ahead in blocks, so through them fileid2 can be ahead of the lines they have given.
\G If the write fails, the read leaves the write's ior.
\G The file ids fileid1 and fileid2 stay yours and stay open, so close fileid3 first and then them.
\G The ior is 0 if it worked, or -269 if fileid1 isn't open or isn't a READER, or fileid2 isn't open or isn't a WRITER, and then fileid3 is 0.
\G
\G OPEN-TEE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-TEE-EXECUTE, OPEN-FANOUT, OPEN-HASH, OPEN-COUNTING, COPY-FID

: OPEN-TEE-EXECUTE ( i*x fileid1 fileid2 xt -- j*x )  >R OPEN-TEE THROW R> OPENED-EXECUTE ;
\G Makes a file id that reads fileid1 and writes what it reads to fileid2, as OPEN-TEE does, runs the word with the execution token xt with the new file id on top of the stack, and closes the new file id when xt ends, whether it returns or throws.
\G The word takes ( i*x fileid3 -- j*x ).
\G
\G     : .ALL ( fileid -- )  SLURP-FID  2DUP TYPE  DROP FREE THROW ;
\G     S" Hello" S>FILE VALUE GREETING
\G     ' MD5 OPEN-HASH VALUE HASHER
\G     GREETING HASHER ' .ALL OPEN-TEE-EXECUTE  \ Hello
\G     HASHER DIGEST >HEX TYPE  \ 8b1a9953c4611296a827abf8c47804d7
\G     HASHER CLOSE-FILE THROW  GREETING CLOSE-FILE THROW
\G
\G The file ids fileid1 and fileid2 stay open, as they do for OPEN-TEE.
\G It throws OPEN-TEE's ior if it can't make the file id.
\G
\G OPEN-TEE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-TEE, SCOPE-EXECUTE

: FANOUT-WRITE ( addr u a-addr -- ior )
    {: addr u ids :}
    ids @ 0 ?DO
        addr u ids I GATHERED @ WRITE-FILE ?DUP IF  UNLOOP EXIT  THEN
    LOOP
    0 ;

: FANOUT-FLUSH ( a-addr -- ior )
    {: ids :}  0
    ids @ 0 ?DO
        ids I GATHERED @ FLUSH-FILE  OVER IF  DROP  ELSE  NIP  THEN
    LOOP ;

BEGIN-IMPLEMENTATION FANNED
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  FANOUT-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  FANOUT-FLUSH ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

: OPEN-FANOUT ( fileid1 ... fileidn n -- fileid ior )  GATHER WRITER ['] FANNED S" Requires values of WRITER, not %s." GATHERED-OPEN ;
\G Leaves a file id that writes what's written to it to each of the n file ids, fileid1 first, as Go's io.MultiWriter does, and as the Unix tee command does with its files.
\G
\G     ' SHA1 OPEN-HASH VALUE HASHER
\G     STDOUT HASHER 2 OPEN-FANOUT THROW VALUE BOTH
\G     S" abc" BOTH WRITE-FILE THROW  \ abc
\G     HASHER DIGEST >HEX TYPE  \ a9993e364706816aba3e25717850c26c9cd0d89d
\G     BOTH CLOSE-FILE THROW  HASHER CLOSE-FILE THROW
\G
\G A write stops at the first file id that fails, and leaves that one's ior, so the ones after it don't get that string.
\G FLUSH-FILE flushes each of them, and leaves the first ior that isn't 0.
\G The file ids stay yours and stay open, so close fileid first and then them.
\G The ior is 0 if it worked, or -269 if one of them isn't open or isn't a WRITER, and then fileid is 0.
\G It throws exception -24 if n is negative.
\G
\G OPEN-FANOUT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-FANOUT-EXECUTE, OPEN-TEE, OPEN-CONCAT, OUTFILE-EXECUTE

: OPEN-FANOUT-EXECUTE ( i*x fileid1 ... fileidn n xt -- j*x )  >R OPEN-FANOUT THROW R> OPENED-EXECUTE ;
\G Makes a file id that writes to each of the n file ids, as OPEN-FANOUT does, runs the word with the execution token xt with the new file id on top of the stack, and closes the new file id when xt ends, whether it returns or throws.
\G The word takes ( i*x fileid -- j*x ).
\G
\G     : GREET ( -- )  ." Hello" CR ;
\G     : LOGGED ( fileid -- )  ['] GREET SWAP OUTFILE-EXECUTE ;
\G     ' MD5 OPEN-HASH VALUE HASHER
\G     STDOUT HASHER 2 ' LOGGED OPEN-FANOUT-EXECUTE  \ Hello
\G     HASHER DIGEST >HEX TYPE  \ 09f7e02f1290be211da707a266f153b3
\G     HASHER CLOSE-FILE THROW
\G
\G The file ids stay open, as they do for OPEN-FANOUT.
\G It throws OPEN-FANOUT's ior if it can't make the file id.
\G
\G OPEN-FANOUT-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-FANOUT, SCOPE-EXECUTE

: COUNTED-READ ( addr u a-addr -- u2 ior )  >R  R@ @ READ-FILE  OVER R> CELL+ @ +! ;

: COUNTED-WRITE ( addr u a-addr -- ior )
    2DUP 2>R  @ WRITE-FILE  DUP 0= IF  2R> CELL+ @ +!  ELSE  2R> 2DROP  THEN ;

BEGIN-IMPLEMENTATION COUNTING-READER
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  COUNTED-READ ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION COUNTING-WRITER
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  COUNTED-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  @ FLUSH-FILE ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION COUNTING-BOTH
    READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  COUNTED-READ ;
    : WRITE-FILE ( addr u fileid -- ior )  COUNTED-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  @ FLUSH-FILE ;
    : CLOSE-FILE ( fileid -- ior )  FREE ;
END-IMPLEMENTATION

: OPEN-COUNTING ( fileid1 a-addr -- fileid2 ior )
    OVER READER IMPLEMENTS?  2 PICK WRITER IMPLEMENTS?  2DUP OR 0= IF  2DROP DROP -269 S" Requires a value of READER or WRITER, not %s." REFUSED EXIT  THEN
    2>R  2 CELLS-ALLOCATED  TUCK CELL+ !  TUCK !  2R>
    IF  IF  COUNTING-BOTH  ELSE  COUNTING-WRITER  THEN  ELSE  DROP COUNTING-READER  THEN
    0 ;
\G Leaves a file id, fileid2, that reads and writes through fileid1, and adds the number of characters that pass to the cell at a-addr.
\G So a program can show how far a download has got, or say how much a log held:
\G
\G     VARIABLE READ-SO-FAR  0 READ-SO-FAR !
\G     S" Hello, world" S>FILE VALUE GREETING
\G     GREETING READ-SO-FAR OPEN-COUNTING THROW VALUE COUNTED
\G     PAD 5 COUNTED READ-FILE THROW .  \ 5
\G     READ-SO-FAR @ .  \ 5
\G     COUNTED CLOSE-FILE THROW  GREETING CLOSE-FILE THROW
\G
\G It's a READER when fileid1 is, and a WRITER when fileid1 is, so over a socket it counts both ways in the one cell.
\G It adds what each READ-FILE leaves, and what each WRITE-FILE writes once it's written.
\G READ-LINE and EACH-LINE read ahead in blocks, so through them the count can be ahead of the lines they have given.
\G The file id fileid1 stays yours and stays open, so close fileid2 first and then fileid1.
\G The ior is 0 if it worked, or -269 if fileid1 isn't open or is neither a READER nor a WRITER, and then fileid2 is 0.
\G
\G OPEN-COUNTING isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-COUNTING-EXECUTE, OPEN-TEE, OPEN-LIMIT

: OPEN-COUNTING-EXECUTE ( i*x fileid1 a-addr xt -- j*x )  >R OPEN-COUNTING THROW R> OPENED-EXECUTE ;
\G Makes a file id that counts what passes through fileid1 into the cell at a-addr, as OPEN-COUNTING does, runs the word with the execution token xt with the new file id on top of the stack, and closes the new file id when xt ends, whether it returns or throws.
\G The word takes ( i*x fileid2 -- j*x ).
\G
\G     : SKIM ( fileid -- )  SLURP-FID DROP FREE THROW ;
\G     VARIABLE SEEN  0 SEEN !
\G     S" Hello, world" S>FILE VALUE GREETING
\G     GREETING SEEN ' SKIM OPEN-COUNTING-EXECUTE
\G     SEEN @ .  \ 12
\G     GREETING CLOSE-FILE THROW
\G
\G The file id fileid1 stays open, as it does for OPEN-COUNTING.
\G It throws OPEN-COUNTING's ior if it can't make the file id.
\G
\G OPEN-COUNTING-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-COUNTING, SCOPE-EXECUTE

: SPILL ( a-addr -- ior )
    DUP CELL+ @ 0= IF  DROP 0 EXIT  THEN
    DUP 2 CELLS +  OVER CELL+ @  ROT  0 OVER CELL+ !  @ WRITE-FILE ;

: BUFFERED-WRITE ( addr u a-addr -- ior )
    {: addr u held :}
    held CELL+ @ u +  CHUNK U> IF  held SPILL ?DUP IF  EXIT  THEN  THEN
    u CHUNK U< IF
        addr  held 2 CELLS + held CELL+ @ CHARS +  u MOVE
        u held CELL+ +!  0 EXIT
    THEN
    addr u held @ WRITE-FILE ;

BEGIN-IMPLEMENTATION BUFFERED
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  BUFFERED-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  DUP SPILL ?DUP IF  NIP EXIT  THEN  @ FLUSH-FILE ;
    : CLOSE-FILE ( fileid -- ior )  DUP SPILL SWAP FREE  OVER IF  DROP  ELSE  NIP  THEN ;
END-IMPLEMENTATION

: OPEN-BUFFERED ( fileid1 -- fileid2 ior )
    DUP WRITER IMPLEMENTS? 0= IF  -269 S" Requires a value of WRITER, not %s." REFUSED EXIT  THEN
    DUP SEEKER IMPLEMENTS? IF  -21 S" Requires a file id that isn't a SEEKER, not %s." REFUSED EXIT  THEN
    CHUNK CHARS 2 CELLS + ALLOCATE THROW  TUCK !  0 OVER CELL+ !  BUFFERED 0 ;
\G Leaves a file id, fileid2, that holds what's written to it until it has 4096 characters, and then writes them to fileid1 in one write.
\G A socket or a program's pipe sends each write as it comes, so a program that writes many short strings, as . and TYPE do through OUTFILE-EXECUTE, makes a system call for each, and through OPEN-BUFFERED it makes one for each 4096 characters:
\G
\G     : NUMBERS ( -- )  10 0 DO  I .  LOOP ;
\G     STDOUT OPEN-BUFFERED THROW VALUE HELD
\G     ' NUMBERS HELD OUTFILE-EXECUTE
\G     HELD FLUSH-FILE THROW  \ 0 1 2 3 4 5 6 7 8 9
\G     HELD CLOSE-FILE THROW
\G
\G FLUSH-FILE writes what it holds and then flushes fileid1, so a program that writes a request flushes before it reads the answer.
\G CLOSE-FILE writes what it holds too, and leaves the write's ior, so close it before fileid1.
\G A string of 4096 characters or more goes straight to fileid1, after what was held.
\G A file holds what's written to it already, so OPEN-BUFFERED doesn't go over a SEEKER, where it would only add a copy.
\G The file id fileid1 stays yours and stays open, so close fileid2 first and then fileid1.
\G The ior is 0 if it worked, -21 if fileid1 is a SEEKER, such as a file, or -269 if fileid1 isn't open or isn't a WRITER, and then fileid2 is 0.
\G
\G OPEN-BUFFERED isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-BUFFERED-EXECUTE, FLUSH-FILE, OUTFILE-EXECUTE, OPEN-PROGRAM

: OPEN-BUFFERED-EXECUTE ( i*x fileid1 xt -- j*x )  >R OPEN-BUFFERED THROW R> OPENED-EXECUTE ;
\G Makes a file id that holds what's written to it and writes it to fileid1 in blocks, as OPEN-BUFFERED does, runs the word with the execution token xt with the new file id on top of the stack, and closes the new file id when xt ends, whether it returns or throws, which writes what it still holds.
\G The word takes ( i*x fileid2 -- j*x ).
\G
\G     : NUMBERS ( -- )  10 0 DO  I .  LOOP ;
\G     : PRINT-INTO ( fileid -- )  ['] NUMBERS SWAP OUTFILE-EXECUTE ;
\G     STDOUT ' PRINT-INTO OPEN-BUFFERED-EXECUTE  \ 0 1 2 3 4 5 6 7 8 9
\G
\G The file id fileid1 stays open, as it does for OPEN-BUFFERED.
\G It throws OPEN-BUFFERED's ior if it can't make the file id, and the ior of the last write if it fails as the file id closes.
\G
\G OPEN-BUFFERED-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-BUFFERED, SCOPE-EXECUTE

: COPYING ( fileid1 fileid2 u1 addr -- u2 ior )
    {: from into wanted room :}  0
    BEGIN  DUP wanted U<  WHILE
        room  wanted 2 PICK -  CHUNK SMALLER  from READ-FILE  ?DUP IF  NIP EXIT  THEN
        ?DUP 0= IF  wanted OVER S" Requires %d characters, but the file ended after %d." FORMAT  -39 -ROT IOR$ EXIT  THEN
        room OVER into WRITE-FILE  ?DUP IF  NIP EXIT  THEN
        +
    REPEAT
    0 ;

: COPY-EXACTLY ( fileid1 fileid2 u1 -- u2 ior )  DUP CHUNK SMALLER 1 MAX CHARS ['] COPYING ALLOCATE-EXECUTE ;
\G Copies the next u1 characters of fileid1 to fileid2, and leaves u2, the number it copied, which is u1 unless something went wrong, as Go's io.CopyN does.
\G
\G     S" Hello, world" S>FILE VALUE GREETING
\G     GREETING STDOUT 5 COPY-EXACTLY THROW DROP  \ Hello
\G     GREETING STDOUT 100 COPY-EXACTLY SPACE . .  \ , world -39 7
\G     GREETING CLOSE-FILE THROW
\G
\G The ior is 0 if it copied all u1, -39 if fileid1 ended first, or the ior of the read or the write that failed.
\G It reads no more than u1 from fileid1, so what's after them stays there for the next read.
\G To copy at most u1 characters, and end quietly when fileid1 ends first, use OPEN-LIMIT and COPY-FID.
\G
\G COPY-EXACTLY isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: COPY-FID, READ-EXACTLY, OPEN-LIMIT

: PIPE-SIZE ( a-addr1 -- a-addr2 )  ;
: PIPE-HEAD ( a-addr1 -- a-addr2 )  CELL+ ;
: PIPE-COUNT ( a-addr1 -- a-addr2 )  2 CELLS + ;
: PIPE-READER-CLOSED ( a-addr1 -- a-addr2 )  3 CELLS + ;
: PIPE-WRITER-CLOSED ( a-addr1 -- a-addr2 )  4 CELLS + ;
: PIPE-READABLE ( a-addr1 -- a-addr2 )  5 CELLS + ;
: PIPE-WRITABLE ( a-addr1 -- a-addr2 )  6 CELLS + ;
: PIPE-READING ( a-addr1 -- a-addr2 )  7 CELLS + ;
: PIPE-WRITING ( a-addr1 -- a-addr2 )  8 CELLS + ;
: PIPE-ENDS ( a-addr1 -- a-addr2 )  9 CELLS + ;
: PIPE-DATA ( a-addr -- c-addr )  10 CELLS + ;

: AWAIT ( a-addr1 a-addr2 -- )  TRUE ROT !  @ RECEIVE 2DROP ;

: WAKE ( a-addr1 a-addr2 -- )  OVER @ IF  0 ROT !  0 SWAP @ SEND  ELSE  2DROP  THEN ;

: RING-OUT ( addr u a-addr -- u2 )
    {: addr u pipe :}
    u  pipe PIPE-COUNT @ SMALLER  pipe PIPE-SIZE @ pipe PIPE-HEAD @ - SMALLER
    pipe PIPE-DATA pipe PIPE-HEAD @ CHARS +  addr  2 PICK  MOVE
    DUP NEGATE pipe PIPE-COUNT +!
    DUP pipe PIPE-HEAD @ +  pipe PIPE-SIZE @ MOD  pipe PIPE-HEAD ! ;

: RING-IN ( addr u a-addr -- u2 )
    {: addr u pipe :}
    pipe PIPE-HEAD @ pipe PIPE-COUNT @ +  pipe PIPE-SIZE @ MOD
    u  pipe PIPE-SIZE @ pipe PIPE-COUNT @ - SMALLER  pipe PIPE-SIZE @ 2 PICK - SMALLER
    SWAP CHARS pipe PIPE-DATA +  addr SWAP  2 PICK MOVE
    DUP pipe PIPE-COUNT +! ;

: PIPE-READ ( addr u a-addr -- u2 ior )
    {: addr u pipe :}
    BEGIN  pipe PIPE-COUNT @ 0=  WHILE
        pipe PIPE-READER-CLOSED @ IF  0 -37 S" Requires the MEMORY-PIPE's reading end, but it's closed." IOR$ EXIT  THEN
        pipe PIPE-WRITER-CLOSED @ IF  0 0 EXIT  THEN
        pipe PIPE-READING pipe PIPE-READABLE AWAIT
    REPEAT
    addr u pipe RING-OUT  addr OVER CHARS +  u 2 PICK -  pipe RING-OUT +
    pipe PIPE-WRITING pipe PIPE-WRITABLE WAKE
    0 ;

: PIPE-WRITE ( addr u a-addr -- ior )
    {: pipe :}
    BEGIN  DUP  WHILE
        pipe PIPE-READER-CLOSED @ IF  2DROP -76 S" Requires the MEMORY-PIPE's reading end, but it's closed." IOR$ EXIT  THEN
        pipe PIPE-COUNT @ pipe PIPE-SIZE @ = IF
            pipe PIPE-WRITING pipe PIPE-WRITABLE AWAIT
        ELSE
            2DUP pipe RING-IN /STRING
            pipe PIPE-READING pipe PIPE-READABLE WAKE
        THEN
    REPEAT
    2DROP 0 ;

: LAST-END? ( a-addr -- flag )  PIPE-ENDS  -1 OVER +!  @ 0= ;

: PIPE-FREE ( a-addr -- ior )
    DUP PIPE-READABLE @ FREE DROP  DUP PIPE-WRITABLE @ FREE DROP  FREE ;

: CLOSE-READING ( a-addr -- ior )
    TRUE OVER PIPE-READER-CLOSED !  0 OVER PIPE-COUNT !
    DUP LAST-END? IF  PIPE-FREE EXIT  THEN
    DUP PIPE-WRITING SWAP PIPE-WRITABLE WAKE
    0 ;

: CLOSE-WRITING ( a-addr -- ior )
    TRUE OVER PIPE-WRITER-CLOSED !
    DUP LAST-END? IF  PIPE-FREE EXIT  THEN
    DUP PIPE-READING SWAP PIPE-READABLE WAKE
    0 ;

BEGIN-IMPLEMENTATION PIPE-READER
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u fileid -- u2 ior )  PIPE-READ ;
    : CLOSE-FILE ( fileid -- ior )  CLOSE-READING ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION PIPE-WRITER
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : WRITE-FILE ( addr u fileid -- ior )  PIPE-WRITE ;
    : FLUSH-FILE ( fileid -- ior )  DROP 0 ;
    : CLOSE-FILE ( fileid -- ior )  CLOSE-WRITING ;
END-IMPLEMENTATION

: MEMORY-PIPE ( u -- fileid1 fileid2 )
    DUP 1 < IF  -24 S" Requires a pipe that holds at least 1 character." THROW$  THEN
    DUP CHARS PIPE-DATA ALLOCATE THROW
    DUP 0 PIPE-DATA ERASE
    TUCK PIPE-SIZE !  2 OVER PIPE-ENDS !
    1 CHANNEL OVER PIPE-READABLE !  1 CHANNEL OVER PIPE-WRITABLE !
    DUP PIPE-READER  SWAP PIPE-WRITER ;
\G Leaves two file ids joined in memory, so that what's written to fileid2 is read from fileid1, as Go's io.Pipe does, and one task can write what another reads.
\G The pipe holds u characters, as they are, and then WRITE-FILE waits until a task reads, while READ-FILE waits until a task writes, if the pipe is empty:
\G
\G     64 MEMORY-PIPE VALUE INTO VALUE FROM
\G     : PRODUCE ( -- )  3 0 DO  S" tick" INTO WRITE-LINE THROW  LOOP  INTO CLOSE-FILE THROW ;
\G     TASK MAKER  MAKER CONSTRUCT
\G     ' PRODUCE MAKER START-TASK
\G     : .LINE ( addr u -- )  TYPE SPACE ;
\G     FROM ' .LINE EACH-LINE  \ tick tick tick
\G     FROM CLOSE-FILE THROW
\G
\G Closing fileid2 ends the stream, so fileid1 reads what's left and then ends.
\G Closing fileid1 drops what's left, and a write to fileid2 after that leaves -76, as a write to a socket whose other end has closed does.
\G The waits are a channel's, so the other tasks take turns, Ctrl+C, TIMEOUT-EXECUTE and KILL can stop them, and a task that waits when no other task could ever read or write throws exception -261.
\G Since the two ends usually belong to two tasks, each task closes its own, and the pipe's memory goes back once both are closed.
\G There's no way to close it with an error, so a reader that needs to know that the writer finished checks something the writer sends, such as a count or a hash.
\G It throws exception -24 if u is 0.
\G
\G MEMORY-PIPE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: CHANNEL, START-TASK, OPEN-PIPE, S>FILE

\ Readings: a weather station's readings, kept a day to a file as gzipped CSV.
\ Exports: READINGS-PATH WRITE-READING APPEND-READINGS EACH-READING BAD-READING STATION-NAME?

PACKAGE READINGS-HELPERS

PUBLIC

S" Requires a reading: a time, a station's name and a humidity." EXCEPTION CONSTANT BAD-READING ( -- n )
\G The exception that EACH-READING throws for a row of a file that isn't a reading, such as one with a time it can't read, a humidity that isn't a whole number from 0 to 100, or the wrong number of fields.
\G Its message says which row of which file it was.
\G
\G See also: EACH-READING

: STATION-NAME? ( addr u -- flag )  S" ^[a-z0-9][a-z0-9-]{0,31}$" MATCH? ;
\G Leaves -1 if the string is a station's name that WRITE-READING takes, or 0 if it isn't.
\G A name has from 1 to 32 lowercase letters, digits and hyphens, and starts with a letter or a digit, so it never needs quotes in CSV, and it can go in a file's name or a web address as it is.
\G
\G     S" back-garden" STATION-NAME? .  \ -1
\G     S" Back Garden" STATION-NAME? .  \ 0
\G
\G See also: WRITE-READING

PRIVATE

: HEADER ( -- addr u )  S" time,station,humidity" ;

: COPIED ( fileid1 fileid2 -- flag )
    DUP FILE-SIZE THROW D0= IF  2DROP TRUE EXIT  THEN
    SWAP COPY-FID THROW  FALSE ;

: ADD-MEMBER ( addr1 u1 addr2 u2 fileid -- )
    {: rows len path plen new :}
    path plen FILE-EXISTS? IF  new path plen R/O BIN ['] COPIED OPEN-FILE-EXECUTE  ELSE  TRUE  THEN
    rows len ROT  new [: {: rows len fresh packed :}
        fresh IF  HEADER packed WRITE-LINE THROW  THEN
        rows len packed WRITE-FILE THROW ;] OPEN-GZIP-EXECUTE ;

: HUMIDITY? ( addr u -- n flag )
    2DUP S" ^\d{1,3}$" MATCH? 0= IF  2DROP 0 FALSE EXIT  THEN
    S>N? DROP  DUP 101 < ;

: READING? ( addr1 u1 addr2 u2 addr3 u3 -- n1 n2 addr2 u2 flag )
    {: when wlen name nlen value vlen :}
    when wlen S>TIME?  value vlen HUMIDITY?  ROT AND  name nlen STATION-NAME? AND
    name nlen ROT ;

BEGIN-STRUCTURE PASS
    FIELD: PASS.XT
    FIELD: PASS.ROW
    2 CELLS +FIELD PASS.PATH
END-STRUCTURE

: NOT-A-READING ( pass -- )
    BAD-READING  OVER PASS.ROW @  ROT PASS.PATH 2@  S" Row %d of %s isn't a reading." FORMAT THROW$ ;

: HEADER? ( addr u pass -- flag )  PASS.ROW @ 1 =  -ROT S" time" COMPARE 0=  AND ;

: READ-ROW ( pass addr1 u1 ... addrn un n -- pass )
    DUP 2* 1+ PICK {: pass :}
    1 pass PASS.ROW +!
    DUP 3 <> IF  0 ?DO  2DROP  LOOP  pass NOT-A-READING  THEN  DROP
    5 PICK 5 PICK pass HEADER? IF  2DROP 2DROP 2DROP EXIT  THEN
    READING? 0= IF  2DROP 2DROP  pass NOT-A-READING  THEN
    4 ROLL DUP >R  PASS.XT @ EXECUTE  R> ;

: READ-ROWS ( pass fileid -- pass )  ['] READ-ROW EACH-ROW ;

: READ-PACKED ( pass fileid -- pass )  ['] READ-ROWS OPEN-GUNZIP-EXECUTE ;

: READ-READINGS ( addr u xt pass -- )
    {: path len xt pass :}
    xt pass PASS.XT !  0 pass PASS.ROW !  path len pass PASS.PATH 2!
    path len R/O BIN OPEN-FILE ?DUP IF  NIP path len S" Unable to read %s." FORMAT THROW$  THEN
    pass SWAP  DUP CLOSE-LATER DROP  READ-PACKED DROP ;

PUBLIC

: READINGS-PATH ( n addr1 u1 -- addr2 u2 )  ROT S" %F.csv.gz" TIME>S  PATH-JOIN ;
\G Leaves the path of the file in the folder addr1 u1 that keeps the readings of the day, in UTC, that the Unix time n falls on.
\G The string is short-lived, and lasts until this task runs another word that may make a short-lived string, or ends.
\G
\G     S" 2026-12-14T09:30:00Z" S>TIME? DROP  S" readings" READINGS-PATH TYPE  \ readings/2026-12-14.csv.gz
\G
\G A day's file is named for its date, so a folder of them lists in order, and a program can find a day's readings without reading any others.
\G
\G See also: APPEND-READINGS, EACH-READING

: WRITE-READING ( n1 n2 addr u fileid -- ior )
    {: when humidity name len out :}
    name len STATION-NAME? 0= IF  -24 name len S" Requires a station's name of lowercase letters, digits and hyphens, not %s." FORMAT THROW$  THEN
    humidity 0 101 WITHIN 0= IF  -24 humidity S" Requires a humidity from 0 to 100, not %d." FORMAT THROW$  THEN
    when S" " TIME>S  name len  humidity  S" %s,%s,%d" FORMAT  out WRITE-LINE ;
\G Writes a reading to the open file fileid as a row of CSV: the time n1, the station's name addr u, and the humidity n2 in percent.
\G The ior is WRITE-LINE's, 0 if it worked.
\G
\G     VARIABLE BATCH
\G     BATCH $>FILE VALUE ROWS
\G     S" 2026-12-14T09:30:00Z" S>TIME? DROP  52 S" garden" ROWS WRITE-READING THROW
\G     ROWS CLOSE-FILE THROW  BATCH $@ TYPE  \ 2026-12-14T09:30:00Z,garden,52
\G     BATCH $FREE
\G
\G A program collects the rows of several readings this way, in a string, and APPEND-READINGS adds them to the day's file in one go.
\G It throws exception -24 for a name that STATION-NAME? refuses, or for a humidity that isn't from 0 to 100, and EACH-READING refuses them too.
\G
\G See also: APPEND-READINGS, EACH-READING

: APPEND-READINGS ( addr1 u1 addr2 u2 -- )
    {: rows len path plen :}
    len 0= IF  EXIT  THEN
    rows len path plen  path plen W/O BIN  ['] ADD-MEMBER REPLACE-FILE-EXECUTE ;
\G Adds the rows of CSV in addr1 u1, as WRITE-READING writes them, to the file of readings named by addr2 u2, compressed with gzip, and starts the file with a header row if it's new.
\G Each call adds a gzip member of its own after the ones already in the file, which gunzip, zcat and EACH-READING read as one stream.
\G
\G     S\" 2026-12-14T09:30:00Z,garden,52\n" S" today.csv.gz" APPEND-READINGS
\G     S\" 2026-12-14T09:31:00Z,garden,54\n" S" today.csv.gz" APPEND-READINGS
\G     S" zcat today.csv.gz" SYSTEM
\G     \ time,station,humidity
\G     \ 2026-12-14T09:30:00Z,garden,52
\G     \ 2026-12-14T09:31:00Z,garden,54
\G
\G It writes a new file beside the old one and renames it over the old one, as REPLACE-FILE-EXECUTE does, so a program reading the day's readings at the same time finds them all as they were before or all as they are after, never a member cut short, and a station stopped partway leaves the file as it was.
\G Copying the old file's bytes takes time that grows through the day, so a station gathers its readings and appends them every few minutes rather than one at a time.
\G It does nothing when addr1 u1 is empty.
\G It throws the exceptions of REPLACE-FILE-EXECUTE when it can't write the file.
\G
\G See also: WRITE-READING, EACH-READING, READINGS-PATH

: EACH-READING ( addr u xt -- )  PASS [: ['] READ-READINGS SCOPE-EXECUTE ;] ALLOCATE-EXECUTE ;
\G Reads the file of readings named by addr u, and runs the word with the execution token xt on each reading in it, oldest first.
\G The word gets the time n1 as Unix time, the humidity n2 in percent, and the station's name, so it takes ( n1 n2 addr u -- ).
\G The name is EACH-READING's, and lasts until the word finishes.
\G
\G     S\" 2026-12-14T09:30:00Z,garden,52\n" S" today.csv.gz" APPEND-READINGS
\G     : .READING ( n1 n2 addr u -- )  TYPE SPACE . ." % at " S" %R" TIME>S TYPE ;
\G     S" today.csv.gz" ' .READING EACH-READING  \ garden 52 % at 09:30
\G
\G The word can use what's under the time on the stack, as EACH-LINE's can, so this counts the readings:
\G
\G     : COUNTED ( u1 n1 n2 addr u -- u2 )  2DROP 2DROP 1+ ;
\G     0 S" today.csv.gz" ' COUNTED EACH-READING .  \ 1
\G
\G It reads the file a row at a time through OPEN-GUNZIP, so a day's readings never have to fit in memory at once.
\G It throws BAD-READING for a row that isn't a reading, with the row's number and the file's name in the message, -37 for a file that isn't gzip, and -39 for one that ends partway through, as OPEN-GUNZIP explains.
\G When the file isn't there, it throws the ior of OPEN-FILE, with a message that names the file.
\G
\G See also: APPEND-READINGS, READINGS-PATH, BAD-READING

END-PACKAGE

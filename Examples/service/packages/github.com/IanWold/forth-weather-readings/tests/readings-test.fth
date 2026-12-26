REQUIRE ../readings.fth

S" 2026-12-14T09:30:00Z" S>TIME? DROP CONSTANT MORNING
VARIABLE BATCH
VARIABLE SEEN
: BATCHED ( n1 n2 addr u -- )  [: BATCH $>FILE  DUP CLOSE-LATER DROP  WRITE-READING THROW ;] SCOPE-EXECUTE ;
: NOTE-READING ( n1 n2 addr u -- )  {: when humidity name len :}  when S" " TIME>S  name len  humidity  S" %s %s %d|" FORMAT SEEN $+! ;
: READINGS-OF ( addr u -- addr2 u2 )  SEEN $FREE  ['] NOTE-READING EACH-READING  SEEN $@ ;
: GZIPPED ( addr1 u1 addr2 u2 -- )  W/O BIN CREATE-FILE THROW  >R GZIP R@ WRITE-FILE THROW  R> CLOSE-FILE THROW ;
: UNPACKED ( addr u -- addr2 u2 )  R/O BIN OPEN-FILE THROW  DUP SLURP-FID  ROT CLOSE-FILE THROW  OVER >R GUNZIP SEEN $!  R> FREE THROW  SEEN $@ ;

TESTING READINGS-PATH

T{ MORNING S" readings" READINGS-PATH S" readings/2026-12-14.csv.gz" COMPARE -> 0 }T
T{ S" 2026-12-14T23:59:59Z" S>TIME? DROP  S" /var/lib/weather" READINGS-PATH S" /var/lib/weather/2026-12-14.csv.gz" COMPARE -> 0 }T
T{ MORNING 86400 + S" readings" READINGS-PATH S" readings/2026-12-15.csv.gz" COMPARE -> 0 }T

TESTING STATION-NAME?

T{ S" garden" STATION-NAME? S" roof-2" STATION-NAME? S" 7" STATION-NAME? -> TRUE TRUE TRUE }T
T{ S" abcdefghijklmnopqrstuvwxyz012345" STATION-NAME? -> TRUE }T
T{ S" abcdefghijklmnopqrstuvwxyz0123456" STATION-NAME? -> FALSE }T
T{ S" " STATION-NAME? S" -roof" STATION-NAME? S" Garden" STATION-NAME? S" back yard" STATION-NAME? -> FALSE FALSE FALSE FALSE }T

TESTING WRITE-READING

T{ MORNING 52 S" garden" BATCHED  BATCH $@ S\" 2026-12-14T09:30:00Z,garden,52\n" COMPARE -> 0 }T
T{ MORNING 60 + 0 S" roof-2" BATCHED  BATCH $@ S\" 2026-12-14T09:30:00Z,garden,52\n2026-12-14T09:31:00Z,roof-2,0\n" COMPARE -> 0 }T
T{ MORNING 52 S" Garden" ' BATCHED CATCH NIP NIP NIP NIP -> -24 }T
T{ -24 ERROR$ S" Requires a station's name of lowercase letters, digits and hyphens, not Garden." COMPARE -> 0 }T
T{ MORNING 52 S" back,yard" ' BATCHED CATCH NIP NIP NIP NIP -> -24 }T
T{ MORNING 101 S" garden" ' BATCHED CATCH NIP NIP NIP NIP -> -24 }T
T{ -24 ERROR$ S" Requires a humidity from 0 to 100, not 101." COMPARE -> 0 }T
T{ MORNING -1 S" garden" ' BATCHED CATCH NIP NIP NIP NIP -> -24 }T

TESTING APPEND-READINGS and EACH-READING

MEMORY-SYSTEM VALUE DISKLESS
: APPEND-TWICE ( -- )
    BATCH $@ S" 2026-12-14.csv.gz" APPEND-READINGS
    S\" 2026-12-14T09:32:00Z,garden,57\n" S" 2026-12-14.csv.gz" APPEND-READINGS ;
DISKLESS ' APPEND-TWICE FILE-SYSTEM-EXECUTE
: UNPACK-DAY ( -- addr u )  S" 2026-12-14.csv.gz" UNPACKED ;
T{ DISKLESS ' UNPACK-DAY FILE-SYSTEM-EXECUTE S\" time,station,humidity\n2026-12-14T09:30:00Z,garden,52\n2026-12-14T09:31:00Z,roof-2,0\n2026-12-14T09:32:00Z,garden,57\n" COMPARE -> 0 }T
: READ-DAY ( -- addr u )  S" 2026-12-14.csv.gz" READINGS-OF ;
T{ DISKLESS ' READ-DAY FILE-SYSTEM-EXECUTE S" 2026-12-14T09:30:00Z garden 52|2026-12-14T09:31:00Z roof-2 0|2026-12-14T09:32:00Z garden 57|" COMPARE -> 0 }T
: COUNTED ( u1 n1 n2 addr u -- u2 )  2DROP 2DROP 1+ ;
: COUNT-DAY ( -- u )  0 S" 2026-12-14.csv.gz" ['] COUNTED EACH-READING ;
T{ DISKLESS ' COUNT-DAY FILE-SYSTEM-EXECUTE -> 3 }T
: APPEND-NOTHING ( -- flag )  S" " S" 2026-12-15.csv.gz" APPEND-READINGS  S" 2026-12-15.csv.gz" FILE-EXISTS? ;
T{ DISKLESS ' APPEND-NOTHING FILE-SYSTEM-EXECUTE -> FALSE }T

TESTING files that aren't readings

: MISSING ( -- )  S" 2026-12-16.csv.gz" READINGS-OF 2DROP ;
T{ DISKLESS ' MISSING ' FILE-SYSTEM-EXECUTE CATCH NIP NIP -> -69 }T
T{ -69 ERROR$ S" Unable to read 2026-12-16.csv.gz." COMPARE -> 0 }T

: GARBLE ( -- )
    S\" time,station,humidity\n2026-12-14T09:30:00Z,garden,52\n2026-12-14T09:31:00Z,garden,wet\n" S" wet.csv.gz" GZIPPED
    S\" 2026-12-14T09:30:00Z,garden\n" S" short.csv.gz" GZIPPED
    S\" 2026-12-14T09:30:00Z,garden,52\nyesterday,garden,52\n" S" when.csv.gz" GZIPPED
    S\" 2026-12-14T09:30:00Z,Garden,52\n" S" named.csv.gz" GZIPPED
    S\" 2026-12-14T09:30:00Z,garden,520\n" S" high.csv.gz" GZIPPED
    S" time,station,humidity" S" plain.csv.gz" SPIT-FILE
    S\" time,station,humidity\n2026-12-14T09:30:00Z,garden,52\n" GZIP 12 - S" cut.csv.gz" W/O BIN CREATE-FILE THROW >R R@ WRITE-FILE THROW R> CLOSE-FILE THROW ;
DISKLESS ' GARBLE FILE-SYSTEM-EXECUTE
: FAILS ( addr u -- n )  DISKLESS [: ['] READINGS-OF CATCH  NIP NIP ;] FILE-SYSTEM-EXECUTE ;
T{ S" wet.csv.gz" FAILS -> BAD-READING }T
T{ BAD-READING ERROR$ S" Row 3 of wet.csv.gz isn't a reading." COMPARE -> 0 }T
T{ SEEN $@ S" 2026-12-14T09:30:00Z garden 52|" COMPARE -> 0 }T
T{ S" short.csv.gz" FAILS -> BAD-READING }T
T{ BAD-READING ERROR$ S" Row 1 of short.csv.gz isn't a reading." COMPARE -> 0 }T
T{ S" when.csv.gz" FAILS -> BAD-READING }T
T{ BAD-READING ERROR$ S" Row 2 of when.csv.gz isn't a reading." COMPARE -> 0 }T
T{ S" named.csv.gz" FAILS -> BAD-READING }T
T{ S" high.csv.gz" FAILS -> BAD-READING }T
T{ S" plain.csv.gz" FAILS -> -37 }T
T{ S" cut.csv.gz" FAILS -> -37 }T
T{ -37 ERROR$ S" Unable to read the file: Requires the rest of the compressed data, but it ends at byte 61." COMPARE -> 0 }T

TESTING a word that fails

: REFUSE ( n1 n2 addr u -- )  2DROP 2DROP 7 THROW ;
: REFUSED ( -- n )  S" 2026-12-14.csv.gz" ['] REFUSE ['] EACH-READING CATCH  NIP NIP NIP ;
T{ DISKLESS ' REFUSED FILE-SYSTEM-EXECUTE -> 7 }T

DISKLESS FREE THROW
BATCH $FREE  SEEN $FREE

REQUIRE ../dashboard.fth

: TEST-PAGE-FILE ( -- addr u )  S" ../templates/page.html" ;
TEST-PAGE-FILE TO PAGE-FILE
LOAD-TEMPLATES

S" 2026-12-14T09:30:00Z" S>TIME? DROP CONSTANT MORNING
: GARDEN ( sites -- )
    S" garden" NEW-SITE SITE.RECENT @ >R
    MORNING 52 R@ REMEMBER  MORNING 60 + 59 R@ REMEMBER  MORNING 120 + 66 R> REMEMBER ;
: SHED ( sites -- )  S" shed" NEW-SITE DROP ;
VARIABLE OUT
: WRITTEN ( sites xt -- addr u )  OUT $FREE  [: OUT $>FILE  DUP CLOSE-LATER DROP  SWAP EXECUTE ;] SCOPE-EXECUTE  OUT $@ ;
: CONTAINS? ( addr1 u1 addr2 u2 -- flag )  SEARCH NIP NIP ;

TESTING WRITE-STATIONS-JSON

: JSON-OF-TWO ( -- addr u )  [: 2 NEW-SITES  DUP GARDEN  DUP SHED  ['] WRITE-STATIONS-JSON WRITTEN ;] SCOPE-EXECUTE ;
T{ JSON-OF-TWO S\" {\"stations\":[{\"name\":\"garden\",\"latest\":{\"time\":\"2026-12-14T09:32:00Z\",\"humidity\":66},\"recent\":[{\"time\":\"2026-12-14T09:30:00Z\",\"humidity\":52},{\"time\":\"2026-12-14T09:31:00Z\",\"humidity\":59},{\"time\":\"2026-12-14T09:32:00Z\",\"humidity\":66}]},{\"name\":\"shed\",\"latest\":null,\"recent\":[]}]}\n" STR= -> TRUE }T
: JSON-OF-NONE ( -- addr u )  [: 0 NEW-SITES  ['] WRITE-STATIONS-JSON WRITTEN ;] SCOPE-EXECUTE ;
T{ JSON-OF-NONE S\" {\"stations\":[]}\n" STR= -> TRUE }T

TESTING WRITE-PAGE

VARIABLE PAGE-TEXT
: PAGE-OF-TWO ( -- addr u )  [: 2 NEW-SITES  DUP GARDEN  DUP SHED  ['] WRITE-PAGE WRITTEN PAGE-TEXT $! ;] SCOPE-EXECUTE  PAGE-TEXT $@ ;
T{ PAGE-OF-TWO S" <!DOCTYPE html>" STRING-PREFIX? -> TRUE }T
T{ PAGE-TEXT $@ S" <h2>garden</h2>" CONTAINS? -> TRUE }T
T{ PAGE-TEXT $@ S" <p>66% at 09:32 UTC on 2026-12-14</p>" CONTAINS? -> TRUE }T
T{ PAGE-TEXT $@ S\" <polyline points=\"0,96 300,82 600,68\"/>" CONTAINS? -> TRUE }T
T{ PAGE-TEXT $@ S" <h2>shed</h2>" CONTAINS? -> TRUE }T
T{ PAGE-TEXT $@ S" <p>No readings yet</p>" CONTAINS? -> TRUE }T
T{ PAGE-TEXT $@ S\" <polyline points=\"\"/>" CONTAINS? -> TRUE }T

OUT $FREE
PAGE-TEXT $FREE

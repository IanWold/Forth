: REQUEST? ( addr u -- flag )  S" ^(\S+) (\S+) [A-Z]+ (/\S*) ([1-5]\d\d) \d+ (\d{1,9})ms$" MATCH? ;
: REQUEST-TIME ( -- n flag )  1 GROUP S>TIME? ;
: REQUEST-CLIENT ( -- addr u )  2 GROUP ;
: REQUEST-PATH ( -- addr u )  3 GROUP ;
: REQUEST-STATUS ( -- n )  4 GROUP S>N? DROP ;
: REQUEST-MS ( -- n )  5 GROUP S>N? DROP ;

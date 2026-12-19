TESTING definitions that come from another file

REQUIRE included/units.fth
REQUIRE included/units.fth
T{ 80 KM>MI UNITS-LOADED @ -> 50 1 }T

TESTING a file included again, which defines its words twice

: OLD-MM>IN ( mm -- in )  MM>IN ;
INCLUDE included/units.fth
S" included/units.fth" INCLUDED
T{ 254 MM>IN 254 OLD-MM>IN UNITS-LOADED @ -> 10 10 3 }T

T{ DEPTH FDEPTH -> 0 0 }T

CR .( End of including corpus) CR

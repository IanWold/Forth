-2 WARNINGS !
REQUIRE turtle
: FORWARD ( n -- )  DROP ;
ALSO TURTLE DEFINITIONS
: FORWARD ( n -- )  DROP ;
PREVIOUS DEFINITIONS
: FORWARD ( n -- )  2 * DROP ;
\ Error: redefined-package.fth:5:1: warning: FORWARD replaces the definition at turtle/turtle.fth:252. [redefined]
\ Error: redefined-package.fth:7:1: warning: FORWARD replaces the definition at redefined-package.fth:3. [redefined]

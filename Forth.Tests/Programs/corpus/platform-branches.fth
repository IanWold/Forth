\ Error: platform-branches.fth:41:5: warning: SNOWFALL says ( mm -- n ) but leaves 2 items. [stack-comment]
TESTING branches of [IF] that only another platform takes, which --check reads as well as the one that runs

S" PLATFORM" ENVIRONMENT? DROP 2DUP S" freebsd-" STRING-PREFIX? CONSTANT FREEBSD?
S" win-" STRING-PREFIX? CONSTANT WINDOWS?

FREEBSD? [IF]
    : SENSOR ( -- addr u )  S" /dev/ttyU0" DUP ;
    : SPEED ( -- n )  SYSCTL-BAUD DUP ;
[ELSE]
    WINDOWS? [IF]
        : SENSOR ( -- addr u )  S" COM3" ;
    [ELSE]
        : SENSOR ( -- addr u )  S" /dev/ttyUSB0" ;
    [THEN]
    : SPEED ( -- n )  9600 ;
[THEN]
T{ SENSOR NIP 0> SPEED -> TRUE 9600 }T

S" PLATFORM" ENVIRONMENT? DROP S" freebsd-" STRING-PREFIX? [IF]
    : PORTS ( -- addr u )  S" /dev/cuaU*" 1 ;
[THEN]

FREEBSD? [IF]
    : HUBS ( -- n )  1 ;
[THEN]
[DEFINED] HUBS [IF]
    : HUB-PORTS ( -- n )  4 DUP ;
[ELSE]
    : HUB-PORTS ( -- n )  0 ;
[THEN]
T{ HUB-PORTS -> 0 }T

TESTING branches of [IF] whose flag --check can work out, of which it reads only the one that runs

0 CONSTANT METRIC
METRIC [IF]
    : RAINFALL ( mm -- mm )  DUP ;
[ELSE]
    : RAINFALL ( mm -- n )  1000 * 254 / ;
    : SNOWFALL ( mm -- n )  100 * 254 / DUP ;
[THEN]
T{ 254 RAINFALL -> 1000 }T

0 VALUE VERBOSE
VERBOSE [IF]
    : NOTE ( addr u -- )  TYPE CR DUP ;
[ELSE]
    : NOTE ( addr u -- )  2DROP ;
[THEN]
T{ S" Gusting" NOTE -> }T

S" MAX-N" ENVIRONMENT? DROP 0< [IF]
    : WIND ( -- n )  DUP ;
[THEN]

TESTING branches of [IF] whose flag --check can't work out, of which it reads every one

VARIABLE IMPERIAL
IMPERIAL @ [IF]
    : GAUGE ( mm -- n )  254 / DUP ;
[ELSE]
    : GAUGE ( mm -- n )  ;
[THEN]
T{ 12 GAUGE -> 12 }T

T{ DEPTH FDEPTH -> 0 0 }T

CR .( End of platform branches corpus) CR

\ Check: platform-branches.fth:8:5: warning: SENSOR says ( -- addr u ) but leaves 3 items. [stack-comment]
\ Check: platform-branches.fth:21:5: warning: PORTS says ( -- addr u ) but leaves 3 items. [stack-comment]
\ Check: platform-branches.fth:28:5: warning: HUB-PORTS says ( -- n ) but leaves 2 items. [stack-comment]
\ Check: platform-branches.fth:41:5: warning: SNOWFALL says ( mm -- n ) but leaves 2 items. [stack-comment]
\ Check: platform-branches.fth:61:5: warning: GAUGE says ( mm -- n ) but leaves 2 items. [stack-comment]
\ Format: platform-branches.fth:38:1: note: Left as written, since the [IF] on line 37 skips it. [format]
\ Format: platform-branches.fth:47:1: note: Left as written, since the [IF] on line 46 skips it. [format]
\ Format: platform-branches.fth:54:1: note: Left as written, since the [IF] on line 53 skips it. [format]

REQUIRE ../sites.fth

TESTING CHECK-STATIONS

T{ S" garden" CHECK-STATIONS -> }T
T{ S" garden,shed=/dev/ttyUSB0" CHECK-STATIONS -> }T
T{ S"  garden , shed = /dev/ttyUSB0 " CHECK-STATIONS -> }T
T{ S" Garden" ' CHECK-STATIONS CATCH NIP NIP -> -24 }T
T{ -24 ERROR$ S" Requires stations named with lowercase letters, digits and hyphens, not Garden." COMPARE -> 0 }T
T{ S" garden,shed,garden=/dev/ttyUSB0" ' CHECK-STATIONS CATCH NIP NIP -> -24 }T
T{ -24 ERROR$ S" Requires a different name for each station, not garden twice." COMPARE -> 0 }T
T{ S" garden," ' CHECK-STATIONS CATCH NIP NIP -> -24 }T
T{ -24 ERROR$ S" Requires a name for each station." COMPARE -> 0 }T
T{ S" " ' CHECK-STATIONS CATCH NIP NIP -> -24 }T
T{ S" =/dev/ttyUSB0" ' CHECK-STATIONS CATCH NIP NIP -> -24 }T

TESTING CONNECTED

: .SITE ( site -- )  DUP SITE.NAME 2@ TYPE SPACE  SITE.STATION @ HUMIDITY . ;
: .SITES ( sites -- )  ['] .SITE EACH-SITE ;
VARIABLE KEPT
: SHOWN ( addr u -- addr2 u2 )  9600 [: ['] .SITES >STRING-EXECUTE ;] CONNECTED  OVER >R KEPT $!  R> FREE THROW  KEPT $@ ;
T{ S" garden" SHOWN S" garden 52 " COMPARE -> 0 }T
T{ S" garden, shed ,roof-2" SHOWN S" garden 52 shed 63 roof-2 61 " COMPARE -> 0 }T
T{ S" garden" 9600 ' #SITES CONNECTED -> 1 }T
T{ S" a,b,c,d" 9600 ' #SITES CONNECTED -> 4 }T
KEPT $FREE

T{ S" garden,porch=/dev/no-such-station" 9600 ' #SITES ' CONNECTED CATCH NIP NIP NIP NIP -> -276 }T
T{ -276 ERROR$ S" Unable to connect to the porch station: " STRING-PREFIX? -> TRUE }T

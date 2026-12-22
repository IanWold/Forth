TASK DEFINER  DEFINER CONSTRUCT                                       \ ok
: DEFINE-IN-TASK ( -- )  S" : FROM-TASK ( -- n )  9 ;" EVALUATE ;     \ ok
' DEFINE-IN-TASK DEFINER START-TASK                                   \ ok
: TYPED ( -- n )                                                      \ compiled : TYPED
  4 [ PAUSE STATE @ ] LITERAL                                         \ compiled : TYPED
  + ;                                                                 \ ok
TYPED FROM-TASK                                                       \ ok <2> 4 9

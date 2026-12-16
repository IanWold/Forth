\ ok
1 -2                                \ ok <2> 1 -2
2DROP 1.5E                          \ ok F: <1> 1.5
FDROP 7 1E 2.5E                     \ ok <1> 7 F: <2> 1. 2.5
BIG 1 BIG -2                        \ ok <1> 7 F: <2> 1. 2.5 B: <2> 1 -2
NONSENSE                            \ Error: NONSENSE: Unable to recognize word.
\ ok
BIG 255 HEX                         \ ok hex B: <1> FF
DECIMAL BDROP BIG 2 100 B**         \ ok B: <1> 1267650600...(31 digits)
BDROP BIG -2 101 B**                \ ok B: <1> -253530120...(31 digits)
BDROP BIG 2 2000000 B**             \ ok B: <1> (2000001 bits)
BDROP 31 -10 HEX                    \ ok hex <2> 1F -A
DECIMAL 2DROP 5 2 BASE !            \ ok base 2 <1> 101
DECIMAL DROP 5 99 BASE !            \ ok base 99 <1> 5
DECIMAL DROP                        \ ok
: UP-TO 1+ 1 DO I LOOP ;            \ ok
100 UP-TO                           \ ok <100> ... 88 89 90 91 92 93 94 95 96 97 98 99 100
NONSENSE                            \ Error: NONSENSE: Unable to recognize word.
: SQUARE                            \ compiled : SQUARE
DUP * ;                             \ ok
:NONAME 10 0 DO I IF                \ compiled :NONAME DO IF
THEN LOOP ; DROP                    \ ok
: WAIT BEGIN DUP WHILE CASE 1 OF    \ compiled : WAIT BEGIN WHILE CASE OF
ENDOF ENDCASE REPEAT ;              \ ok
: OUTER [: BEGIN                    \ compiled : OUTER [: BEGIN
AGAIN ;] DROP ;                     \ ok
5 : LATER                           \ compiled <1> 5 | : LATER
;                                   \ ok <1> 5
1 2 . .                             \ ok <1> 5

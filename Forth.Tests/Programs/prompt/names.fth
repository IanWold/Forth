include ../tester.fth

testing names typed in any case find the built-in words, which show in lowercase

: shows? ( addr1 u1 addr2 u2 -- flag )  2swap ['] evaluate >string-execute 2swap search nip nip ;

t{ s" SEE DUP" s" dup is built in." shows? -> true }t
t{ s" HELP Swap" s" swap ( x1 x2 -- x2 x1 )" shows? -> true }t
t{ s" DUP" find-name name>string s" dup" compare -> 0 }t
t{ s" Dup" find-name name>string s" dup" compare -> 0 }t

: Twice ( x -- x x x )  Dup DUP ;
T{ 3 Twice -> 3 3 3 }T
T{ $FF 1.5E3 F>S -> 255 1500 }T

: emptied ( x x -- )  drop drop ;
1 emptied  \ Error: emptied: drop: Requires 1 value on the stack.

cr .( End of prompt name tests) cr

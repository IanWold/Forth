: RUNG30 ( -- )  1 0 / DROP ;
: RUNG29 ( -- )  RUNG30 ;
: RUNG28 ( -- )  RUNG29 ;
: RUNG27 ( -- )  RUNG28 ;
: RUNG26 ( -- )  RUNG27 ;
: RUNG25 ( -- )  RUNG26 ;
: RUNG24 ( -- )  RUNG25 ;
: RUNG23 ( -- )  RUNG24 ;
: RUNG22 ( -- )  RUNG23 ;
: RUNG21 ( -- )  RUNG22 ;
: RUNG20 ( -- )  RUNG21 ;
: RUNG19 ( -- )  RUNG20 ;
: RUNG18 ( -- )  RUNG19 ;
: RUNG17 ( -- )  RUNG18 ;
: RUNG16 ( -- )  RUNG17 ;
: RUNG15 ( -- )  RUNG16 ;
: RUNG14 ( -- )  RUNG15 ;
: RUNG13 ( -- )  RUNG14 ;
: RUNG12 ( -- )  RUNG13 ;
: RUNG11 ( -- )  RUNG12 ;
: RUNG10 ( -- )  RUNG11 ;
: RUNG9 ( -- )  RUNG10 ;
: RUNG8 ( -- )  RUNG9 ;
: RUNG7 ( -- )  RUNG8 ;
: RUNG6 ( -- )  RUNG7 ;
: RUNG5 ( -- )  RUNG6 ;
: RUNG4 ( -- )  RUNG5 ;
: RUNG3 ( -- )  RUNG4 ;
: RUNG2 ( -- )  RUNG3 ;
: RUNG1 ( -- )  RUNG2 ;
: CLIMB ( n -- )  ?DUP IF 1- RECURSE ELSE RUNG1 THEN ;
50 CLIMB
\ Error: trace-recursion-at-limit.fth:32:4: error: /: Division by zero. [-10]
\ Error:   at RUNG30 (trace-recursion-at-limit.fth:1:22)
\ Error:   at RUNG29 (trace-recursion-at-limit.fth:2:18)
\ Error:   at RUNG28 (trace-recursion-at-limit.fth:3:18)
\ Error:   at RUNG27 (trace-recursion-at-limit.fth:4:18)
\ Error:   at RUNG26 (trace-recursion-at-limit.fth:5:18)
\ Error:   at RUNG25 (trace-recursion-at-limit.fth:6:18)
\ Error:   at RUNG24 (trace-recursion-at-limit.fth:7:18)
\ Error:   at RUNG23 (trace-recursion-at-limit.fth:8:18)
\ Error:   at RUNG22 (trace-recursion-at-limit.fth:9:18)
\ Error:   at RUNG21 (trace-recursion-at-limit.fth:10:18)
\ Error:   at RUNG20 (trace-recursion-at-limit.fth:11:18)
\ Error:   at RUNG19 (trace-recursion-at-limit.fth:12:18)
\ Error:   at RUNG18 (trace-recursion-at-limit.fth:13:18)
\ Error:   at RUNG17 (trace-recursion-at-limit.fth:14:18)
\ Error:   at RUNG16 (trace-recursion-at-limit.fth:15:18)
\ Error:   at RUNG15 (trace-recursion-at-limit.fth:16:18)
\ Error:   at RUNG14 (trace-recursion-at-limit.fth:17:18)
\ Error:   at RUNG13 (trace-recursion-at-limit.fth:18:18)
\ Error:   at RUNG12 (trace-recursion-at-limit.fth:19:18)
\ Error:   at RUNG11 (trace-recursion-at-limit.fth:20:18)
\ Error:   at RUNG10 (trace-recursion-at-limit.fth:21:18)
\ Error:   at RUNG9 (trace-recursion-at-limit.fth:22:17)
\ Error:   at RUNG8 (trace-recursion-at-limit.fth:23:17)
\ Error:   at RUNG7 (trace-recursion-at-limit.fth:24:17)
\ Error:   at RUNG6 (trace-recursion-at-limit.fth:25:17)
\ Error:   at RUNG5 (trace-recursion-at-limit.fth:26:17)
\ Error:   at RUNG4 (trace-recursion-at-limit.fth:27:17)
\ Error:   at RUNG3 (trace-recursion-at-limit.fth:28:17)
\ Error:   at RUNG2 (trace-recursion-at-limit.fth:29:17)
\ Error:   at RUNG1 (trace-recursion-at-limit.fth:30:17)
\ Error:   at CLIMB (trace-recursion-at-limit.fth:31:43)
\ Error:   at CLIMB (trace-recursion-at-limit.fth:31:30), 50 times
\ Error:   ...
\ Exit code: 1

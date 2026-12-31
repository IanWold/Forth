DEFER BOUNCE
: PING ( n -- )  DUP 0= IF 1 SWAP / THEN 1- BOUNCE ;
: PONG ( n -- )  PING ;
' PONG IS BOUNCE
20 PONG
\ Error: trace-alternating.fth:5:4: error: /: Division by zero. [-10]
\ Error:   at PING (trace-alternating.fth:2:35)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   at BOUNCE (trace-alternating.fth:1)
\ Error:   at PING (trace-alternating.fth:2:45)
\ Error:   at PONG (trace-alternating.fth:3:18)
\ Error:   ...
\ Exit code: 1

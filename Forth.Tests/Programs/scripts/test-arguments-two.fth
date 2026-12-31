\ Command line: ians-forth --test test-arguments.fth test-arguments-two.fth
.( ARGC @ ) ARGC @ .  .( 1 ARG ) 1 ARG . .  .( NEXT-ARG ) NEXT-ARG . . CR
\ Output: ARGC @ 1 1 ARG 0 0 NEXT-ARG 0 0
\ Output: ARGC @ 1 1 ARG 0 0 NEXT-ARG 0 0
\ Output: No tests ran.

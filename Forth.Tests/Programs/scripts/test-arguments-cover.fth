\ Command line: ians-forth --test --cover test-arguments-cover.fth
.( ARGC @ ) ARGC @ .  .( 1 ARG ) 1 ARG . .  .( NEXT-ARG ) NEXT-ARG . . CR
\ Output: ARGC @ 1 1 ARG 0 0 NEXT-ARG 0 0
\ Output: No tests ran.
\ Output: There are no definitions to check.

\ Command line: ians-forth -e "VARIABLE STEPS 1 STEPS ! 40" code.fth -e "STEPS ? 2 + . NEXT-ARG TYPE" last
\ Output: 1 2 42 last
STEPS ? 2 STEPS !

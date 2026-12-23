\ Command line: ians-forth --check library-contracts.fth
\ The checker reads both stack comments of each word written in Forth.
: TYPICAL ( addr u -- )  FMEAN ;
: SPREAD ( addr u -- ) ( F: -- r )  FPERCENTILE ;
: MIDDLE ( addr u -- ) ( F: -- r )  FMEDIAN ;
: SLOWEST ( addr u -- ) ( F: -- r )  95E FPERCENTILE ;
\ Error: library-contracts.fth:3:1: warning: TYPICAL says ( addr u -- ) but leaves 1 item on the floating-point stack. [stack-comment]
\ Error: library-contracts.fth:4:1: warning: SPREAD says ( addr u -- ) ( F: -- r ) but takes 1 item and leaves 1 on the floating-point stack. [stack-comment]

\ Sizes: 1 10
\ Forths: ians-forth gforth-fast pforth

100 CONSTANT N
N N * CELLS ALLOCATE THROW CONSTANT A
N N * CELLS ALLOCATE THROW CONSTANT B
N N * CELLS ALLOCATE THROW CONSTANT C

: ENTRY ( row column matrix -- addr )  >R SWAP N * + CELLS R> + ;
: FILL-A ( -- )  N 0 DO  N 0 DO  J I +  J I A ENTRY !  LOOP  LOOP ;
: FILL-B ( -- )  N 0 DO  N 0 DO  J I -  J I B ENTRY !  LOOP  LOOP ;
: STEP ( addr1 addr2 -- addr3 addr4 )  SWAP CELL+  SWAP N CELLS + ;
: DOT ( addr1 addr2 -- n )  0  N 0 DO  >R  OVER @ OVER @ *  R> +  >R STEP R>  LOOP  NIP NIP ;
: MULTIPLY ( -- )  N 0 DO  N 0 DO  J 0 A ENTRY  0 I B ENTRY  DOT  J I C ENTRY !  LOOP  LOOP ;
: TOTAL ( -- n )  0  N N * 0 DO  I CELLS C + @ +  LOOP ;
: SQUARES ( -- n )  N 1- N * N 2* 1- * 6 / ;
: EXPECTED ( -- n )  N N * SQUARES *  N 1- N * 2/ DUP * N * - ;
: BENCHMARK ( n -- )
    FILL-A FILL-B
    0 ?DO  MULTIPLY  TOTAL EXPECTED <> ABORT" Wrong product"  LOOP ;

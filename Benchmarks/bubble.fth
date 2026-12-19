\ Sizes: 1 20
\ Forths: ians-forth gforth-fast pforth

1000 CONSTANT #ITEMS
CREATE ITEMS #ITEMS CELLS ALLOT
VARIABLE SEED

: RANDOM ( -- n )  SEED @ 1309 * 13849 + 65535 AND  DUP SEED ! ;
: ITEM ( i -- addr )  CELLS ITEMS + ;
: SHUFFLE ( -- )  74755 SEED !  #ITEMS 0 DO  RANDOM I ITEM !  LOOP ;
: ORDER-PAIR ( addr -- )  DUP 2@ < IF  DUP 2@ SWAP ROT 2!  ELSE  DROP  THEN ;
: PASS ( n -- )  0 ?DO  I ITEM ORDER-PAIR  LOOP ;
: SORT ( -- )  1 #ITEMS 1- DO  I PASS  -1 +LOOP ;
: SORTED? ( -- flag )  TRUE  #ITEMS 1- 0 DO  I ITEM 2@ < IF  DROP FALSE  THEN  LOOP ;
: BENCHMARK ( n -- )
  0 ?DO  SHUFFLE SORT  SORTED? 0= ABORT" Not sorted"  LOOP ;

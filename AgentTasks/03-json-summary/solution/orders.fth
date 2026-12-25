ALSO JSON

0 VALUE ORDERS
VARIABLE BOOKS
VARIABLE TOTAL

: REJECT ( addr u -- )  S" %s isn't valid JSON." FORMAT STDERR WRITE-LINE THROW  1 (BYE) ;
: PARSE ( addr u -- j flag )  ['] S>JSON CATCH IF  2DROP 0 FALSE  ELSE  TRUE  THEN ;

: LOAD ( addr u -- )
    2DUP SLURP-FILE  2DUP PARSE  2SWAP DROP FREE THROW
    IF  TO ORDERS 2DROP  ELSE  DROP REJECT  THEN ;

: ITEM-FIELD ( addr u addr2 u2 -- n )  S" %s.%s" FORMAT  ORDERS JSON@ ;

: ADD-ITEM ( addr u -- )
    2DUP S" quantity" ITEM-FIELD  DUP BOOKS +!
    -ROT S" price" ITEM-FIELD *  TOTAL +! ;

: ADD-ORDER ( addr u -- )  S" %s.items" FORMAT  ORDERS ['] ADD-ITEM EACH-JSON ;

: .MONEY ( cents -- )  0 <# # # '.' HOLD #S #> TYPE ;

: SUMMARY ( -- )
    ." Orders: " S" orders" ORDERS JSON-COUNT 0 .R CR
    ." Books: " BOOKS @ 0 .R CR
    ." Total: " TOTAL @ .MONEY CR ;

NEXT-ARG LOAD
S" orders" ORDERS ' ADD-ORDER EACH-JSON
SUMMARY
ORDERS FREE THROW

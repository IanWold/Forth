8 CONSTANT TAX-RATE
6000 CONSTANT HOURLY-RATE

VARIABLE SUBTOTAL

: PERCENT ( n percent -- n2 )  * 100 / ;
: LINE ( price quantity -- cents )  TUCK * SWAP 3 >= IF  DUP 10 PERCENT -  THEN ;

: NEW-RECEIPT ( -- )  0 SUBTOTAL ! ;
: ITEM ( price quantity -- )  LINE SUBTOTAL +! ;
: LABOUR ( minutes -- )  HOURLY-RATE * 60 / SUBTOTAL +! ;

: TAX ( -- cents )  SUBTOTAL @ TAX-RATE PERCENT ;
: TOTAL ( -- cents )  SUBTOTAL @ TAX + ;

: .AMOUNT ( cents -- )  0 <# # # '.' HOLD #S #>  10 OVER - SPACES TYPE ;

: .RECEIPT ( -- )
    ." Subtotal" SUBTOTAL @ .AMOUNT CR
    ." Tax     " TAX .AMOUNT CR
    ." Total   " TOTAL .AMOUNT CR ;

# A receipt that comes out short

This task is for Ian's Forth 0.11.0.

`receipt.fth` works out receipts for a bike repair shop, with prices in cents.
Labour is 60.00 an hour, tax is 8%, and three or more of the same item get 10% off.

Some receipts have been coming out lower than they should.
Yesterday's was for 45 minutes of labour, two brake cables at 6.50 each and one inner tube at 8.50, which the program works out like this:

```forth
INCLUDE receipt.fth
NEW-RECEIPT  45 LABOUR  650 2 ITEM  850 1 ITEM  .RECEIPT
```

It printed this:

```
Subtotal     64.35
Tax           5.14
Total        69.49
```

The total should have been 71.82.
There's one mistake in `receipt.fth`.
Find it and fix it, changing as little as you can.

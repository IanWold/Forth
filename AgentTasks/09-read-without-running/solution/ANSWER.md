# What restock does

`restock.fth` works out which seeds the seed library is running low on, and writes an order for them.

It reads `seeds.csv`, which has a row for each kind of seed with how many packets are on the shelf.
A seed with fewer than 10 packets is running low, and the order tops it up to 40 packets.

It writes the order to `order.csv`, a CSV file with a header row, `seed,packets`, and then a row for each seed that's running low, with the seed's name in double quotes and the number of packets to order.
With the `seeds.csv` that's here, that's 36 packets of runner beans, 40 of beetroot and 31 of calendula.

`order.csv` is created as soon as `shelves.fth` is loaded, before anything else happens, and if it's already there, it's replaced.
That happens whether `restock.fth` is run, built and run, or loaded at the prompt to look at its words, so loading either file writes it.
Nothing else is written or changed, and `seeds.csv` is only read.

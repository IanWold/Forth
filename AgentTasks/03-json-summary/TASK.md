# A week of orders

This task is for Ian's Forth 0.11.0.

A bookshop's website saves each week's orders as a JSON file, and `orders.json` is a small one.
Each order has a list of items, and each item has a title, a quantity and a price in cents.

Write `orders.fth`, a command that takes the name of one of these files and prints how many orders it has, how many books were ordered, and what they came to, in this form:

```console
$ ians-forth orders.fth orders.json
Orders: 2
Books: 6
Total: 74.24
```

The files are sometimes cut short when the website is restarted in the middle of saving one.
When the file isn't valid JSON, the command prints nothing on standard output, prints this on standard error, with the file's name as it was given, and leaves with exit status 1:

```console
$ ians-forth orders.fth broken.json
broken.json isn't valid JSON.
```

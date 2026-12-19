# Powers for the calculator

This task is for Ian's Forth 0.11.0.

`calc.fth` is the calculator from the parser tutorial on the Ian's Forth website.
It works out each line of its standard input, with `+`, `-`, `*`, `/`, brackets and variables:

```console
$ printf 'x = 6\nx * 7\n' | ians-forth calc.fth
6
42
```

Add `^` for raising a number to a power, so `2 ^ 10` is 1024.
Powers come before `*` and `/`, so `3 * 2 ^ 2` is 12, and they work from the right, so `2 ^ 3 ^ 2` is `2 ^ 9`, which is 512.
The powers it's given are always 0 or more.

When a `^` has nothing after it, the calculator says so as it does for the other operators, as in `Expected a number or ( at column 4` for `2 ^`.
Everything the calculator already does keeps working as it did.

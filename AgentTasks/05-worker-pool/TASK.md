# Thumbnails, a few at a time

This task is for Ian's Forth 0.11.0.

`photos.fth` makes thumbnails for a photography club's gallery, one photo at a time.
That's slow, and when one photo is corrupt, as photo 13 is, the program stops and the photos after it never get thumbnails.

Write a pool of workers in `pool.fth`, as `POOL ( u limit xt -- failures )`.
It runs the word xt, which takes ( n -- ), once for each n from 1 to u, in tasks that run side by side, with no more than `limit` of them running at once.
A run that throws an exception counts as a failure, and the others carry on.
`POOL` returns once every run has finished, and leaves how many of them failed.
It has to work when it's used more than once in a program.

Then change `photos.fth` to make its 20 thumbnails with `POOL`, four at a time, and to print how many it made and how many failed at the end, after the lines it already prints:

```
19 made, 1 failed.
```

# Finishing times

This task is for Ian's Forth 0.11.0.

`timer.fth` prints the finishing times of a fun run, which the timing mat records as a number of seconds.
`.TIME` prints a time as hours, minutes and seconds, such as `1:02:05`, but it uses a word that hasn't been written yet, `HMS`.

Write `HMS ( seconds -- hours minutes seconds )` in `timer.fth`, so that `.TIME` works.
It splits a number of seconds into hours, minutes and seconds, leaving the seconds on top, so `3725 HMS` leaves `1 2 5`.
A time is never negative, and the hours don't wrap round after a day, so `90061 HMS` leaves `25 1 1`.

Don't change `.TIME` or `.2DIGITS`.

# Slow requests

This task is for Ian's Forth 0.11.0.

A ferry company's booking site writes a line to its log for each request it answers, and `sample.log` has the first few lines of one.
Each line has the time, the method, the path, the status and how long the request took, with a space between each, as in:

```
2026-12-14T09:30:02Z POST /bookings 201 845ms
```

Write `slow.fth`, a program that takes a log's file name and a number of milliseconds, and prints every line of the log for a request that took at least that long, as it is in the log.
After them, it prints how many requests that was out of how many there were in all, in this form:

```console
$ ians-forth slow.fth sample.log 500
2026-12-14T09:30:02Z POST /bookings 201 845ms
2026-12-14T09:30:05Z GET /timetable 200 1204ms
2026-12-14T09:30:11Z POST /bookings 500 30012ms
2026-12-14T09:30:15Z DELETE /bookings/1499 204 501ms
4 of 10 requests took 500ms or more.
```

The real logs run to gigabytes, far too much to hold in memory at once, so the program has to work through a log without reading all of it in.

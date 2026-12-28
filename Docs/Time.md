Ian's Forth keeps three kinds of time apart, since mixing them up is where code that works with dates usually goes wrong. An instant is a moment, the same everywhere, which `NOW` leaves as Unix time. A duration is a length of time in milliseconds, which is what every word that waits or sets a limit takes, such as `MS` and `TIMEOUT-EXECUTE`. And a date and time in a zone is what a clock on the wall shows, which jumps when summer time starts or ends, so a day in a zone isn't always 86,400 seconds. [Three kinds of time](Design.md#three-kinds-of-time) says more about why.

To measure how long something takes, `COUNTER` leaves milliseconds from a clock that only goes forward, so changing the computer's clock doesn't upset it, as [How long something takes](#how-long-something-takes) shows. Tickers, which tick on a schedule, and alarms, which go off once, are channels that tasks wait on, so they're in [Keeping time](Tasks.md#keeping-time).

## Reading and writing dates

`NOW` leaves the current time as Unix time, the number of seconds since the start of 1970 in UTC. It's a single number that means the same moment everywhere, so times are easy to store, compare and subtract. `S>TIME?` reads a date written as ISO 8601, the way JSON, logs and most web services write them, and `TIME>S` writes one, as ISO 8601 when its pattern is empty:

```forth
S" 2026-12-14T09:30:00Z" S>TIME? . .  \ -1 1797240600
1797240600 S" " TIME>S TYPE  \ 2026-12-14T09:30:00Z
```

Like `S>N?`, `S>TIME?` leaves a flag that says whether the string was a date. It reads an offset from UTC at the end of a time, such as `+01:00`, and takes a time without one as UTC. It also reads the dates in HTTP headers, so `S" Last-Modified" HTTP-HEADER@ S>TIME?`, with `HTTP-HEADER@` from the [net package](Networking.md#web-pages), says when a web page last changed. A date written another way, such as day first, isn't guessed at, so it leaves false:

```forth
S" 14/12/2026" S>TIME? . .  \ 0 0
```

`TIME>S` takes the placeholders that the `date` command and C's `strftime` use, such as `%Y` for the year and `%B` for the name of the month. A `-` after the `%` leaves out a leading zero:

```forth
1797240600 S" %A %-d %B %Y, %H:%M" TIME>S TYPE  \ Monday 14 December 2026, 09:30
```

`TIME>DATE` takes a time apart into the second, minute, hour, day, month and year, in the order that `TIME&DATE` leaves them, and `DATE>TIME` puts them back together. A number past the end of its range carries over, so month 13 is January of the next year:

```forth
: NEXT-MONTH ( n -- n2 )  TIME>DATE 1 UNDER+ DATE>TIME ;
1797240600 NEXT-MONTH S" %F" TIME>S TYPE  \ 2027-01-14
```

`DAY-OF-WEEK` leaves the day of the week, from 0 for Sunday to 6 for Saturday, as C and .NET number them, and `%A` in `TIME>S` writes its name. It goes by the day in UTC, so for a day in a zone, add the zone's offset first, as [Time zones](#time-zones) does:

```forth
: WEEKEND? ( n -- flag )  DAY-OF-WEEK  DUP 0=  SWAP 6 =  OR ;
1797240600 WEEKEND? .  1797240600 5 86400 * + WEEKEND? .  \ 0 -1
```

## Time zones

All of these work in UTC. `UTC-OFFSET` leaves how many seconds the computer's time zone is ahead of UTC at a given time, so adding it gives the local time, and `ZONE-OFFSET` does the same for a zone that you name. The offset changes with summer time, so it depends on the time as well as the zone:

```forth
1797240600 DUP S" Asia/Tokyo" ZONE-OFFSET + S" %H:%M in Tokyo" TIME>S TYPE  \ 18:30 in Tokyo
```

Zones have names such as `Asia/Tokyo` and `Europe/Paris` on Linux and macOS, while Windows has names of its own, such as `Tokyo Standard Time`. An empty name means the computer's own zone, the one `UTC-OFFSET` uses, and a name that the computer doesn't know throws -278:

```forth
1797240600 S" Asia/Tokio" ZONE-OFFSET  \ ZONE-OFFSET: Unable to find the time zone Asia/Tokio.
```

`TIME>ZONE-DATE` takes a time apart as a clock in a zone shows it, and `ZONE-DATE>TIME` puts a date and time in a zone back together, carrying over as `DATE>TIME` does. Between them, you can add days, months and years in a zone. That keeps the time on the clock when summer time starts or ends along the way, where adding the seconds in a month doesn't:

```forth
: NEW-YORK ( -- addr u )  S" America/New_York" ;
: .NEW-YORK ( n -- )  DUP NEW-YORK ZONE-OFFSET +  S" %F %R" TIME>S TYPE ;
: MONTH-LATER ( n -- n2 )  NEW-YORK TIME>ZONE-DATE  1 UNDER+  NEW-YORK ZONE-DATE>TIME ;
S" 2027-03-01T09:30:00-05:00" S>TIME? DROP CONSTANT LESSON
LESSON MONTH-LATER .NEW-YORK  \ 2027-04-01 09:30
LESSON 31 86400 * + .NEW-YORK  \ 2027-04-01 10:30
```

A month after January 31 is March 3, since February 31 carries over into March:

```forth
0 30 9 31 1 2027 NEW-YORK ZONE-DATE>TIME MONTH-LATER .NEW-YORK  \ 2027-03-03 09:30
```

When the clocks go forward, the times that they skip never happen, so `ZONE-DATE>TIME` moves one of them forward by as much as the clocks went forward, and half past two on the morning that summer time starts is half past three. When the clocks go back, the times that they repeat happen twice, and it takes the earlier one, from before the clocks went back. Either way, every date and time in a zone means one moment:

```forth
0 30 2 14 3 2027 NEW-YORK ZONE-DATE>TIME .NEW-YORK  \ 2027-03-14 03:30
0 30 1 7 11 2027 NEW-YORK ZONE-DATE>TIME S" %R UTC" TIME>S TYPE  \ 05:30 UTC
```

## Durations

`S>DURATION?` reads a duration such as `1h30m` or `250ms`, as Go writes them, and leaves it in milliseconds, which is what `MS` and `HTTP-TIMEOUT` take. `DURATION>S` writes one. A Unix time counts seconds, so multiply the difference between two times by 1000 to write it as a duration:

```forth
S" 1h30m" S>DURATION? . .  \ -1 5400000
S" 90 minutes" S>DURATION? . .  \ 0 0
S" 2026-12-25" S>TIME? DROP  S" 2026-12-14T09:30:00Z" S>TIME? DROP  -  1000 * DURATION>S TYPE  \ 10d14h30m
```

## How long something takes

`COUNTER` leaves a number of milliseconds, counted from some time in the past, so what matters is the difference between two of them. `TIMER` takes the number that `COUNTER` left before, and prints how many milliseconds have gone by since, which makes a word that times any other:

```forth
: TIME-IT ( xt -- )  COUNTER >R  EXECUTE  R> TIMER ." ms" ;
```

`' SOME-WORD TIME-IT` prints something like `79 ms`, and a slightly different number each time, since whatever else the computer is doing slows it down too, so time it a few times before you trust the number. `NOW` won't do for this, since it counts whole seconds by the computer's clock, which can be changed while the word runs. `UTIME` counts microseconds since 1970, for a time too short for milliseconds, but by the computer's clock too.

`COUNTER` follows the fake clock under `FAKE-CLOCK-EXECUTE`, so a test of a word that measures gets the same number every time:

```forth
: NAP ( -- )  250 MS ;
' NAP  0 ' TIME-IT FAKE-CLOCK-EXECUTE  \ 250 ms
```

`REAL-COUNTER` always counts the real time, even under the fake clock, so a deadline on a wait for the outside world, such as a socket or another program, still runs out in a test, as [Testing with time](Testing.md#testing-with-time) explains.

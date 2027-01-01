using System.Security;
using System.Text;

namespace Forth;

internal static partial class Words {
    private static readonly string[] MonthNames = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    private static readonly string[] DayNames = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    private static readonly (string Unit, long Size)[] DurationUnits = [("d", 86_400_000), ("h", 3_600_000), ("m", 60_000), ("s", 1000), ("ms", 1)];

    private static WordSet DateWords() => new("Dates and times") {
        ["now", """
            ( -- n )

            Leaves the current time as Unix time, the number of seconds since the start of 1970 in UTC.

                : SINCE ( n -- n2 )  NOW SWAP - ;
                S" 2000-01-01" S>TIME? DROP SINCE 86400 / 9000 > .  \ -1

            Unix time is the same everywhere, whatever the time zone, so it's easy to store, compare and subtract.
            TIME>S writes it as text, TIME>DATE takes it apart, and UTIME times something to the microsecond.

            NOW isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TIME>S, TIME>DATE, S>TIME?, UTIME, TIME&DATE
            """
        ] =
            new(state => {
                state.Stack.Push(Clock.Seconds(state.Job.Clock));
                return Result.Ok;
            }),

        ["time&date", """
            ( -- n1 n2 n3 n4 n5 n6 )

            Leaves the current time and date.
            From the top of the stack down, the numbers are the year, month, day, hour, minute and second.

                : .DATE ( -- )  TIME&DATE . . . 2DROP DROP ;

            The time is the computer's local time.
            NOW leaves the time as Unix time, in UTC, which is easier to store and compare, and TIME>S writes it as text.

            See also: NOW, TIME>DATE, TIME>ZONE-DATE, TIME>S, MS
            """
        ] =
            new(state => {
                var now = Clock.Local(state.Job.Clock);
                state.Stack.Push(now.Second, now.Minute, now.Hour, now.Day, now.Month, now.Year);
                return Result.Ok;
            }),

        ["s>time?", """
            ( addr u -- n flag )

            Reads a date, or a date and a time, from the string, and leaves it as Unix time and -1, or 0 and 0 if the string isn't one.

                S" 2026-12-14T09:30:00Z" S>TIME? . .  \ -1 1797240600
                S" 2026-12-14" S>TIME? DROP S" " TIME>S TYPE  \ 2026-12-14T00:00:00Z

            It reads dates as ISO 8601 and RFC 3339 write them, which is how JSON, logs and most APIs write them.
            A time can end with Z for UTC, or with an offset such as +01:00 or -05:00.
            A time with neither is taken as UTC, so a program gives the same answer on every computer.

                S" 2026-12-14T10:30:00+01:00" S>TIME? DROP S" " TIME>S TYPE  \ 2026-12-14T09:30:00Z

            The T between the date and the time can be a space, the seconds can be left out, and a fraction of a second is dropped.
            It also reads the dates in HTTP and email headers, such as the Date and Last-Modified headers that HTTP-HEADER@ leaves:

                S" Sun, 06 Nov 1994 08:49:37 GMT" S>TIME? DROP S" " TIME>S TYPE  \ 1994-11-06T08:49:37Z

            A day that the month doesn't have, such as February 30, makes it fail, and so do spaces before or after the date, so use TRIM first if there might be some.

            S>TIME? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TIME>S, DATE>TIME, S>DURATION?, S>N?, HTTP-HEADER@
            """
        ] =
            Text((state, text) => {
                var at = 0;

                bool Is(char expected) {
                    if (at < text.Length && text[at] == expected) {
                        at++;
                        return true;
                    }

                    return false;
                }

                bool Digits(int count, out int value) {
                    value = 0;

                    for (var end = at + count; at < end; at++) {
                        if (at == text.Length || !char.IsAsciiDigit(text[at])) {
                            return false;
                        }

                        value = value * 10 + text[at] - '0';
                    }

                    return true;
                }

                bool Name(string[] names, out int index) {
                    for (index = 0; index < names.Length; index++) {
                        if (at + 3 <= text.Length && text.AsSpan(at, 3).Equals(names[index].AsSpan(0, 3), StringComparison.OrdinalIgnoreCase)) {
                            at += 3;
                            return true;
                        }
                    }

                    return false;
                }

                bool Iso(out int year, out int month, out int day, out int hour, out int minute, out int second, out int offset) {
                    year = month = day = hour = minute = second = offset = 0;
                    at = 0;

                    if (!Digits(4, out year) || !Is('-') || !Digits(2, out month) || !Is('-') || !Digits(2, out day)) {
                        return false;
                    }

                    if (at == text.Length) {
                        return true;
                    }

                    if (!(Is('T') || Is('t') || Is(' ')) || !Digits(2, out hour) || !Is(':') || !Digits(2, out minute)) {
                        return false;
                    }

                    if (Is(':')) {
                        if (!Digits(2, out second)) {
                            return false;
                        }

                        if (Is('.')) {
                            var start = at;

                            while (at < text.Length && char.IsAsciiDigit(text[at])) {
                                at++;
                            }

                            if (at == start) {
                                return false;
                            }
                        }
                    }

                    if (Is('Z') || Is('z') || at == text.Length) {
                        return at == text.Length;
                    }

                    var sign = Is('-') ? -1 : Is('+') ? 1 : 0;

                    if (sign == 0 || !Digits(2, out var hours) || !Is(':') || !Digits(2, out var minutes) || hours > 23 || minutes > 59) {
                        return false;
                    }

                    offset = sign * (hours * 3600 + minutes * 60);

                    return at == text.Length;
                }

                bool Http(out int year, out int month, out int day, out int hour, out int minute, out int second, out int offset) {
                    year = month = day = hour = minute = second = offset = 0;
                    at = 0;

                    if (Name(DayNames, out _) && !(Is(',') && Is(' '))) {
                        return false;
                    }

                    if (!Digits(1, out day)) {
                        return false;
                    }

                    if (at < text.Length && char.IsAsciiDigit(text[at])) {
                        day = day * 10 + text[at++] - '0';
                    }

                    if (!Is(' ') || !Name(MonthNames, out month) || !Is(' ') || !Digits(4, out year) || !Is(' ')) {
                        return false;
                    }

                    month++;

                    if (!Digits(2, out hour) || !Is(':') || !Digits(2, out minute) || !Is(':') || !Digits(2, out second) || !Is(' ')) {
                        return false;
                    }

                    var zone = text.AsSpan(at);

                    if (zone is "GMT" or "UTC") {
                        return true;
                    }

                    var sign = Is('-') ? -1 : Is('+') ? 1 : 0;

                    if (sign == 0 || !Digits(2, out var hours) || !Digits(2, out var minutes) || hours > 23 || minutes > 59) {
                        return false;
                    }

                    offset = sign * (hours * 3600 + minutes * 60);

                    return at == text.Length;
                }

                var valid = Iso(out var year, out var month, out var day, out var hour, out var minute, out var second, out var offset)
                    || Http(out year, out month, out day, out hour, out minute, out second, out offset);

                valid = valid && month is >= 1 and <= 12 && day >= 1 && day <= DaysInMonth(year, month) && hour <= 23 && minute <= 59 && second <= 59;

                state.Stack.Push(valid ? DaysFromCivil(year, month, day) * 86400 + hour * 3600 + minute * 60 + second - offset : 0, Flag(valid));

                return Result.Ok;
            }),

        ["time>s", """
            ( n addr u -- addr2 u2 )

            Writes the Unix time n as text, using the pattern in the string, and leaves the text.
            With an empty pattern, it writes the time as ISO 8601 does, in UTC.

                0 S" " TIME>S TYPE  \ 1970-01-01T00:00:00Z
                1797240600 S" %d %B %Y" TIME>S TYPE  \ 14 December 2026

            The placeholders in the pattern are the ones that C's strftime and the date command use:

            - %Y for the year, and %y for its last two digits
            - %m for the month, from 01 to 12, %B for its name, and %b for the first three letters of it
            - %d for the day of the month, from 01 to 31, and %e for the same with a space in place of a leading 0
            - %j for the day of the year, from 001 to 366
            - %H for the hour, from 00 to 23, %I for the hour from 01 to 12, and %p for AM or PM
            - %M for the minute and %S for the second
            - %A for the name of the day, %a for the first three letters of it, %u for its number from 1 for Monday to 7 for Sunday, and %w for its number from 0 for Sunday to 6
            - %V for the ISO 8601 week, from 01 to 53, and %G for the year that the week belongs to
            - %F for %Y-%m-%d, %T for %H:%M:%S and %R for %H:%M
            - %s for the Unix time itself
            - %% for a percent sign

            A - after the % leaves out a leading 0 or space, so %-d writes 6 rather than 06.

                1797240600 S" %A %-d %B, %-I:%M %p" TIME>S TYPE  \ Monday 14 December, 9:30 AM

            The names are in English.
            TIME>S writes the time in UTC.
            To write the local time instead, add UTC-OFFSET to it first, and leave Z out of the pattern:

                : .LOCAL ( n -- )  DUP UTC-OFFSET +  S" %F %T" TIME>S TYPE ;

            It throws exception -24 if a % in the pattern isn't followed by one of those letters.

            TIME>S isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>TIME?, TIME>DATE, NOW, UTC-OFFSET, FORMAT
            """,
            Lifetime.ShortLived()
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var time = stateStack.Pop();
                ReadOnlySpan<char> pattern = length == 0 ? "%Y-%m-%dT%H:%M:%SZ" : ReadText(state, address, length);
                var days = Days(time);
                var seconds = time - days * 86400;
                var (year, month, day) = CivilFromDays(days);
                var hour = (int)(seconds / 3600);
                var minute = (int)(seconds / 60 % 60);
                var second = (int)(seconds % 60);
                var weekday = (int)((days % 7 + 11) % 7);
                var text = new StringBuilder();
                var padded = true;

                void Number(long value, int width, char pad = '0') {
                    if (value < 0) {
                        text.Append('-');
                        value = -value;
                    }

                    var digits = value.ToString();

                    if (padded) {
                        text.Append(pad, Math.Max(width - digits.Length, 0));
                    }

                    text.Append(digits);
                }

                for (var i = 0; i < pattern.Length; i++) {
                    if (pattern[i] != '%') {
                        text.Append(pattern[i]);
                        continue;
                    }

                    padded = i + 1 >= pattern.Length || pattern[i + 1] != '-';

                    if (!padded) {
                        i++;
                    }

                    switch (++i < pattern.Length ? pattern[i] : '\0') {
                        case 'Y':
                            Number(year, 4);
                            break;
                        case 'y':
                            Number((year % 100 + 100) % 100, 2);
                            break;
                        case 'm':
                            Number(month, 2);
                            break;
                        case 'B':
                            text.Append(MonthNames[month - 1]);
                            break;
                        case 'b':
                            text.Append(MonthNames[month - 1], 0, 3);
                            break;
                        case 'd':
                            Number(day, 2);
                            break;
                        case 'e':
                            Number(day, 2, ' ');
                            break;
                        case 'j':
                            Number(days - DaysFromCivil(year, 1, 1) + 1, 3);
                            break;
                        case 'H':
                            Number(hour, 2);
                            break;
                        case 'I':
                            Number((hour + 11) % 12 + 1, 2);
                            break;
                        case 'p':
                            text.Append(hour < 12 ? "AM" : "PM");
                            break;
                        case 'M':
                            Number(minute, 2);
                            break;
                        case 'S':
                            Number(second, 2);
                            break;
                        case 'A':
                            text.Append(DayNames[weekday]);
                            break;
                        case 'a':
                            text.Append(DayNames[weekday], 0, 3);
                            break;
                        case 'u':
                            Number(weekday == 0 ? 7 : weekday, 1);
                            break;
                        case 'w':
                            Number(weekday, 1);
                            break;
                        case 'V' or 'G':
                            var thursday = days - (weekday + 6) % 7 + 3;
                            var weekYear = CivilFromDays(thursday).Year;

                            if (pattern[i] == 'G') {
                                Number(weekYear, 4);
                            }
                            else {
                                Number((thursday - DaysFromCivil(weekYear, 1, 1)) / 7 + 1, 2);
                            }

                            break;
                        case 'F':
                            Number(year, 4);
                            text.Append('-');
                            Number(month, 2);
                            text.Append('-');
                            Number(day, 2);
                            break;
                        case 'T' or 'R':
                            Number(hour, 2);
                            text.Append(':');
                            Number(minute, 2);

                            if (pattern[i] == 'T') {
                                text.Append(':');
                                Number(second, 2);
                            }

                            break;
                        case 's':
                            text.Append(time);
                            break;
                        case '%':
                            text.Append('%');
                            break;
                        default:
                            return Errors.Argument("Requires a, A, b, B, d, e, F, G, H, I, j, m, M, p, R, s, S, T, u, V, w, y, Y or % after each % and its optional -.");
                    }
                }

                return PushText(state, text.ToString());
            }),

        ["time>date", """
            ( n1 -- n2 n3 n4 n5 n6 n7 )

            Takes the Unix time n1 apart into the second n2, minute n3, hour n4, day n5, month n6 and year n7, in UTC.
            They're in the order that TIME&DATE leaves them, with the year on top.

                1797240600 TIME>DATE . . . . . .  \ 2026 12 14 9 30 0

            Months count from 1 for January, and hours from 0 to 23.
            TIME>ZONE-DATE takes it apart in a time zone instead, such as the computer's own.

            TIME>DATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DATE>TIME, TIME>ZONE-DATE, DAY-OF-WEEK, TIME>S, TIME&DATE
            """
        ] =
            Require((s, time) => PushDate(s, time, 0)),

        ["date>time", """
            ( n1 n2 n3 n4 n5 n6 -- n7 )

            Leaves the Unix time n7 of a date and time in UTC, given as the second n1, minute n2, hour n3, day n4, month n5 and year n6, the order that TIME&DATE leaves them in.

                0 30 9 14 12 2026 DATE>TIME .  \ 1797240600

            A number outside its usual range carries over into the next part, as in Go's time.Date, so the 32nd of October is the 1st of November, and month 13 is January of the next year.
            That makes it easy to count days from a date:

                0 0 0 14 100 + 12 2026 DATE>TIME S" %F" TIME>S TYPE  \ 2027-03-24

            ZONE-DATE>TIME does the same for a date and time in a time zone.
            It throws exception -11 if the time is too far from 1970 for a number to hold.

            DATE>TIME isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TIME>DATE, ZONE-DATE>TIME, S>TIME?, TIME&DATE
            """
        ] =
            new(state => state.Stack.Count < 6 ? Errors.Underflow(6) : PopDate(state.Stack, null)),

        ["day-of-week", """
            ( n -- u )

            Leaves the day of the week of the Unix time n in UTC, from 0 for Sunday to 6 for Saturday, as C and .NET number them.

                1797240600 DAY-OF-WEEK .  \ 1

            TIME>S's %A writes the name of the day.

            DAY-OF-WEEK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TIME>DATE, TIME>S
            """
        ] =
            Require((s, time) => s.Push((Days(time) % 7 + 11) % 7)),

        ["utc-offset", """
            ( n -- n2 )

            Leaves how many seconds the computer's time zone is ahead of UTC at the Unix time n, which is negative west of Greenwich.
            Adding it to a time gives the local time, for TIME>S and TIME>DATE to write or take apart.

                : .LOCAL ( n -- )  DUP UTC-OFFSET +  S" %F %R" TIME>S TYPE ;

            The offset depends on the time, because of summer time: in Paris it's 3600 in winter and 7200 in summer.
            On Linux and macOS the time zone comes from the TZ variable, if it's set, and otherwise from the system's settings.

            UTC-OFFSET isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ZONE-OFFSET, TIME>ZONE-DATE, TIME>S, TIME&DATE
            """
        ] =
            Require((s, time) => s.Push(ZoneOffset(TimeZoneInfo.Local, time))),

        ["zone-offset", """
            ( n addr u -- n2 )

            Leaves how many seconds the time zone named in the string is ahead of UTC at the Unix time n.

                1797240600 S" Europe/Paris" ZONE-OFFSET .  \ 3600
                1797240600 S" America/New_York" ZONE-OFFSET .  \ -18000

            The names are the ones in the IANA database that Linux and macOS use, such as Europe/Paris, Asia/Tokyo and UTC.
            On Windows, only Windows's own names work, such as Romance Standard Time for Paris.
            An empty string means the computer's own time zone, so S" " ZONE-OFFSET leaves what UTC-OFFSET does.
            It throws exception -278 if it can't find the time zone.

            ZONE-OFFSET isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UTC-OFFSET, TIME>ZONE-DATE, ZONE-DATE>TIME, TIME>S
            """
        ] =
            new(state => {
                if (PopZone(state, 3, out var zone) is Error error) {
                    return error;
                }

                var stateStack = state.Stack;
                stateStack.Push(ZoneOffset(zone, stateStack.Pop()));

                return Result.Ok;
            }),

        ["time>zone-date", """
            ( n addr u -- n2 n3 n4 n5 n6 n7 )

            Takes the Unix time n apart into the second n2, minute n3, hour n4, day n5, month n6 and year n7 that a clock shows at that moment in the time zone named in the string.
            They're in the order that TIME&DATE leaves them, with the year on top.

                1797240600 S" Europe/Paris" TIME>ZONE-DATE . . . . . .  \ 2026 12 14 10 30 0
                1797240600 S" America/Chicago" TIME>ZONE-DATE . . . . . .  \ 2026 12 14 3 30 0

            ZONE-DATE>TIME puts the parts back together, so between them they add days, months and years to a time in a zone, keeping the time on the clock.
            The names are the ones that ZONE-OFFSET takes, and an empty string means the computer's own time zone, the one that TIME&DATE shows.
            It throws exception -278 if it can't find the time zone.

            TIME>ZONE-DATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ZONE-DATE>TIME, TIME>DATE, ZONE-OFFSET, TIME&DATE
            """
        ] =
            new(state => {
                if (PopZone(state, 3, out var zone) is Error error) {
                    return error;
                }

                var stateStack = state.Stack;
                var time = stateStack.Pop();

                PushDate(stateStack, time, ZoneOffset(zone, time));

                return Result.Ok;
            }),

        ["zone-date>time", """
            ( n1 n2 n3 n4 n5 n6 addr u -- n7 )

            Leaves the Unix time n7 at which a clock in the time zone named in the string shows the second n1, minute n2, hour n3, day n4, month n5 and year n6, the order that TIME&DATE leaves them in.

                0 30 10 14 12 2026 S" Europe/Paris" ZONE-DATE>TIME .  \ 1797240600

            A number outside its usual range carries over into the next part, as it does for DATE>TIME, so adding 1 to the month of January 31 gives March 3, or March 2 in a leap year.
            With TIME>ZONE-DATE, that adds days, months and years to a time, and keeps the time on the clock when summer time starts or ends in between, as adding seconds doesn't:

                : .PARIS ( n -- )  DUP S" Europe/Paris" ZONE-OFFSET +  S" %F %R" TIME>S TYPE ;
                : MONTH-LATER ( n -- n2 )  S" Europe/Paris" TIME>ZONE-DATE  1 UNDER+  S" Europe/Paris" ZONE-DATE>TIME ;
                S" 2027-03-14T09:30:00+01:00" S>TIME? DROP CONSTANT MARKET-DAY
                MARKET-DAY MONTH-LATER .PARIS  \ 2027-04-14 09:30
                MARKET-DAY 31 86400 * + .PARIS  \ 2027-04-14 10:30

            When the clocks go forward, the times that they skip never happen, so a time among them moves forward by as much as the clocks went forward.
            When the clocks go back, the times that they repeat happen twice, and a time among them is the earlier of the two, before the clocks went back:

                0 30 2 28 3 2027 S" Europe/Paris" ZONE-DATE>TIME .PARIS  \ 2027-03-28 03:30
                0 30 2 31 10 2027 S" Europe/Paris" ZONE-DATE>TIME S" %R UTC" TIME>S TYPE  \ 00:30 UTC

            The names are the ones that ZONE-OFFSET takes, and an empty string means the computer's own time zone, the one that TIME&DATE shows.
            It throws exception -278 if it can't find the time zone, and exception -11 if the time is too far from 1970 for a number to hold.

            ZONE-DATE>TIME isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TIME>ZONE-DATE, DATE>TIME, ZONE-OFFSET, TIME&DATE
            """
        ] =
            new(state => PopZone(state, 8, out var zone) is Error error ? error : PopDate(state.Stack, zone)),

        ["duration>s", """
            ( n -- addr u )

            Writes a duration of n milliseconds as text, in days, hours, minutes, seconds and milliseconds.

                5400000 DURATION>S TYPE  \ 1h30m
                90061001 DURATION>S TYPE  \ 1d1h1m1s1ms
                1500 DURATION>S TYPE  \ 1s500ms

            The largest units come first, and parts that are 0 are left out, though 0 itself is 0s.
            S>DURATION? reads the text back.

            DURATION>S isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>DURATION?, MS, TIME>S
            """,
            Lifetime.ShortLived()
        ] =
            Take((state, duration) => PushText(state, FormatDuration(duration))),

        ["s>duration?", """
            ( addr u -- n flag )

            Reads a duration from the string, and leaves it in milliseconds and -1, or 0 and 0 if the string isn't one.

                S" 1h30m" S>DURATION? . .  \ -1 5400000
                S" 250ms" S>DURATION? DROP MS

            A duration is one or more numbers, each followed by its unit: d for days, h for hours, m for minutes, s for seconds and ms for milliseconds.
            A number can have a fraction, as in 1.5h, a - in front makes the duration negative, and 0 needs no unit.
            These are the durations that Go reads, with days added and the units below a millisecond left out.

            Durations suit command-line options and settings, and they count milliseconds, as MS and HTTP-TIMEOUT do.
            Divide one by 1000 to add it to a Unix time:

                : TOMORROW ( -- n )  NOW S" 1d" S>DURATION? DROP 1000 / + ;

            S>DURATION? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DURATION>S, MS, HTTP-TIMEOUT, S>TIME?
            """
        ] =
            Text((state, text) => {
                var valid = TryParseDuration(text, out var duration);

                state.Stack.Push(duration, Flag(valid));

                return Result.Ok;
            }),

        ["ms", """
            ( u -- )

            Waits for at least u milliseconds.
            There are 1000 milliseconds in a second.

                : COUNTDOWN ( -- )  0 3 DO I . 1000 MS -1 +LOOP ;

            0 MS does the same thing as PAUSE.
            S>DURATION? reads a duration such as 1m30s in milliseconds, ready for MS.

            See also: TIME&DATE, S>DURATION?, TICKER, KEY?, PAUSE, FAKE-CLOCK-EXECUTE
            """,
            Waiting.Always
        ] =
            Take((state, milliseconds) => {
                state.Output.Flush();
                return milliseconds > 0 ? state.Scheduler.Sleep(milliseconds) : state.Scheduler.Pause();
            }),

        ["utime", """
            ( -- ud )

            Leaves the number of microseconds since the start of 1970, as a double-cell number.
            There are a million microseconds in a second.

                : SECONDS ( -- n )  UTIME 1000000 UM/MOD NIP ;

            The number fits in one cell, so UTIME DROP leaves it as an ordinary number.
            Subtract one time from another to find out how long something took.

            UTIME is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COUNTER, NOW, TIME&DATE, MS
            """
        ] =
            new(state => {
                state.Stack.Push(Clock.Microseconds(state.Job.Clock), 0);
                return Result.Ok;
            }),

        ["counter", """
            ( -- n )

            Leaves the number of milliseconds since some time in the past, for measuring how long something takes.
            There are 1000 milliseconds in a second.

                : BENCHMARK ( -- )  COUNTER  1000000 0 DO LOOP  TIMER ." ms" ;

            The count never goes backwards, even if the computer's clock is changed, so it's better than UTIME for timing.
            Under FAKE-CLOCK-EXECUTE it counts the fake clock's time, and REAL-COUNTER counts the real time.

            COUNTER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TIMER, UTIME, MS, REAL-COUNTER
            """
        ] =
            new(state => {
                state.Stack.Push(Clock.Now(state.Job.Clock) / Clock.PerMillisecond);
                return Result.Ok;
            }),

        ["real-counter", """
            ( -- n )

            Leaves the number of milliseconds since some time in the past, as COUNTER does, but by the real clock even under FAKE-CLOCK-EXECUTE, where COUNTER follows the fake one.
            There are 1000 milliseconds in a second.

                : STEEP ( -- n1 n2 )  COUNTER REAL-COUNTER  4 60 * 1000 * MS  REAL-COUNTER SWAP -  COUNTER ROT - ;
                S" 2026-12-14T09:30:00Z" S>TIME? DROP  ' STEEP FAKE-CLOCK-EXECUTE  . 1000 < .  \ 240000 -1

            The fake four minutes take no real time, so REAL-COUNTER moves by much less than COUNTER does.
            On the real clock it leaves the same number as COUNTER, and it never goes backwards either, even if the computer's clock is changed.
            It suits limits on waits on the outside world, such as sockets and programs, which take their real time while a fake clock stands still, so a deadline that it counts still runs out under FAKE-CLOCK-EXECUTE, as the limits of SET-SOCKET-TIMEOUT and READ-WITHIN do.
            Reading it isn't a wait, so it doesn't move the fake clock.

            REAL-COUNTER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COUNTER, FAKE-CLOCK-EXECUTE, READ-WITHIN, TIMER
            """
        ] =
            new(state => {
                state.Stack.Push(Clock.Now(null) / Clock.PerMillisecond);
                return Result.Ok;
            }),

        ["timer", """
            ( n -- )

            Prints how many milliseconds have gone by since COUNTER left n.

                : BENCHMARK ( -- )  COUNTER  1000000 0 DO LOOP  TIMER ." ms" ;

            TIMER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COUNTER, UTIME, .
            """
        ] =
            Take((state, start) => PrintNumber(state, Clock.Now(state.Job.Clock) / Clock.PerMillisecond - start, unsigned: false)),

        ["ticker", """
            ( u -- channel )

            Makes a channel that receives the time every u milliseconds, as the Unix time that NOW leaves.
            A task waits for the next tick with RECEIVE, or with WAIT-CHANNELS beside other channels:

                : THREE-TICKS ( channel -- )  3 0 DO  DUP RECEIVE DROP  S" %T " TIME>S TYPE  LOOP  DROP ;
                : CHIMES ( -- )  1000 TICKER  DUP THREE-TICKS  FREE THROW ;
                S" 2026-12-14T09:30:00Z" S>TIME? DROP  ' CHIMES FAKE-CLOCK-EXECUTE  \ 09:30:01 09:30:02 09:30:03

            The ticks keep to their schedule, every u milliseconds from when TICKER made the channel, so they don't drift as MS after each piece of work does.
            The channel holds one tick, and a tick that comes while it's still full is dropped, as Go's time.Ticker drops them.
            So a task that's slow gets the tick that's waiting straight away, and the next one on time, rather than a backlog:

                : SLOW ( channel -- )  4 0 DO  DUP RECEIVE DROP  S" %T " TIME>S TYPE  2400 MS  LOOP  DROP ;
                : SLOW-CHIMES ( -- )  1000 TICKER  DUP SLOW  FREE THROW ;
                S" 2026-12-14T09:30:00Z" S>TIME? DROP  ' SLOW-CHIMES FAKE-CLOCK-EXECUTE  \ 09:30:01 09:30:02 09:30:04 09:30:06

            CLOSE-CHANNEL stops the ticks, and RECEIVE then leaves the tick that's waiting, if there is one, and then false.
            Only the clock sends down the channel, so SEND throws exception -24, and so does TICKER if u is 0.

            TICKER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TICKER-EXECUTE, ALARM, RECEIVE, WAIT-CHANNELS, MS, FAKE-CLOCK-EXECUTE
            """,
            Lifetime.Caller("The channel", "free")
        ] =
            Take((state, milliseconds) => {
                if (milliseconds == 0) {
                    return Errors.Argument("Requires a number of milliseconds between ticks above 0.");
                }

                var clock = state.Job.Clock;
                var due = Clock.Later(clock, (long)Math.Min((ulong)milliseconds, long.MaxValue));

                state.Stack.Push(state.Memory.Hand(Channel.Timer(clock, due, due - Clock.Now(clock))));

                return Result.Ok;
            }),

        ["ticker-execute", """
            ( i*x u xt -- j*x )

            Makes a channel that receives the time every u milliseconds, as TICKER does, runs the word with the execution token xt with the channel on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x channel -- j*x ).

                : THREE-TICKS ( channel -- )  3 0 DO  DUP RECEIVE DROP  S" %T " TIME>S TYPE  LOOP  DROP ;
                : CHIMES ( -- )  1000 ['] THREE-TICKS TICKER-EXECUTE ;
                S" 2026-12-14T09:30:00Z" S>TIME? DROP  ' CHIMES FAKE-CLOCK-EXECUTE  \ 09:30:01 09:30:02 09:30:03

            TICKER-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TICKER, ALARM-EXECUTE, CHANNEL-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("channel", "freed")
        ] =
            Scoped("ticker", Releasing("ticker-execute", "free"), ior: false),

        ["alarm", """
            ( n -- channel )

            Makes a channel that receives the time once, n milliseconds from now, as the Unix time that NOW leaves, and then closes.
            It gives WAIT-CHANNELS a deadline, so a task can wait for other channels until a time it chooses:

                1 CHANNEL VALUE ORDERS
                : NEXT-ORDER ( alarm -- )  ORDERS OVER 2 -1 WAIT-CHANNELS  = IF ." Closing time" ELSE ." An order" THEN ;
                : SHIFT ( -- )  8 60 * 60 * 1000 * ALARM  DUP NEXT-ORDER  FREE THROW ;
                S" 2026-12-14T09:00:00Z" S>TIME? DROP  ' SHIFT FAKE-CLOCK-EXECUTE  \ Closing time

            Once it has rung, the channel stays closed, so WAIT-CHANNELS always finds it ready, and RECEIVE leaves the time and true once, and then 0 and false.
            With an n of 0 or less it rings straight away, so a deadline that has already passed is ready at once.
            One alarm can be the deadline for several waits in a row, where TIMEOUT-EXECUTE limits a word.

            CLOSE-CHANNEL stops it before it rings, and does nothing once it has.
            Only the clock sends down the channel, so SEND throws exception -24.

            ALARM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ALARM-EXECUTE, TICKER, WAIT-CHANNELS, TIMEOUT-EXECUTE, FAKE-CLOCK-EXECUTE
            """,
            Lifetime.Caller("The channel", "free")
        ] =
            Take((state, milliseconds) => {
                var clock = state.Job.Clock;

                state.Stack.Push(state.Memory.Hand(Channel.Timer(clock, Clock.Later(clock, milliseconds), 0)));

                return Result.Ok;
            }),

        ["alarm-execute", """
            ( i*x n xt -- j*x )

            Makes a channel that receives the time once, n milliseconds from now, as ALARM does, runs the word with the execution token xt with the channel on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x channel -- j*x ).

                1 CHANNEL VALUE ORDERS
                : NEXT-ORDER ( alarm -- )  ORDERS OVER 2 -1 WAIT-CHANNELS  = IF ." Closing time" ELSE ." An order" THEN ;
                : SHIFT ( -- )  8 60 * 60 * 1000 * ['] NEXT-ORDER ALARM-EXECUTE ;
                S" 2026-12-14T09:00:00Z" S>TIME? DROP  ' SHIFT FAKE-CLOCK-EXECUTE  \ Closing time

            ALARM-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ALARM, TICKER-EXECUTE, CHANNEL-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("channel", "freed")
        ] =
            Scoped("alarm", Releasing("alarm-execute", "free"), ior: false),

        ["fake-clock-execute", """
            ( i*x n xt -- j*x )

            Runs the word with the execution token xt on a fake clock that starts at the Unix time n, for testing words that wait or read the time.
            Time stands still while xt and its tasks work, and jumps straight to the next thing they wait for once they all wait, so a long wait takes no time:

                : STEEP ( -- )  4 60 * 1000 * MS  ." Tea's ready at " NOW S" %R" TIME>S TYPE ;
                S" 2026-12-14T09:30:00Z" S>TIME? DROP  ' STEEP FAKE-CLOCK-EXECUTE  \ Tea's ready at 09:34

            The fake clock is for xt, the tasks that it starts, and the ones that those start in turn, all the way down.
            They read it wherever they read the time: NOW, UTIME, TIME&DATE, COUNTER and TIMER, the time at the start of a log line and inside UUID7, and the waits of MS, TIMEOUT-EXECUTE, WAIT-CHANNELS, TICKER and ALARM.
            Every other task keeps the real clock.

            The clock jumps only once every task on it waits and the other tasks have each had a turn, so a task off the clock can answer one on it first.
            It never jumps while one of them waits on the outside world, such as a socket, an HTTP request, a program, a serial port, a key, a C function declared BLOCKING, or a TICKER or ALARM made before FAKE-CLOCK-EXECUTE, which keeps the real clock.
            Those take their real time while the fake clock stands still, so a TIMEOUT-EXECUTE on the fake clock can't stop them.
            A server waiting for its next connection is such a wait, so while one runs under FAKE-CLOCK-EXECUTE the clock never moves: serve outside it, or test serving on the real clock.
            REAL-COUNTER counts the real time that such waits take, and so do the limits of SET-SOCKET-TIMEOUT, SET-CONNECT-TIMEOUT and READ-WITHIN, so those limits still run out.
            A loop that only PAUSEs never sees the time move, and a TIMEOUT-EXECUTE around a loop that never waits never runs out, so wait with MS instead.

            As TASK-GROUP-EXECUTE does, it waits for the tasks that xt starts, and if one of them throws an exception that it doesn't catch, it cancels the rest and throws that exception.
            A TIMEOUT-EXECUTE around FAKE-CLOCK-EXECUTE keeps to the real clock, so it still stops a test that never ends.

            It throws exception -24 if the task is already on a fake clock, or if n is outside the years 1 to 9999.

            FAKE-CLOCK-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.
            Go's testing/synctest works the same way.

            See also: TIMEOUT-EXECUTE, MS, NOW, TICKER, ALARM, TASK-GROUP-EXECUTE, REAL-COUNTER
            """,
            Waiting.When("It waits once xt has finished, until the tasks that it started have.")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                var start = stateStack.Pop();

                if (start is < Clock.Earliest or > Clock.Latest) {
                    return Errors.Argument("Requires a Unix time from the year 1 to the year 9999.");
                }

                return state.Scheduler.Group(word, start);
            }),
    };

    private static string FormatDuration(long duration) {
        var text = new StringBuilder(duration < 0 ? "-" : "");
        var rest = duration < 0 ? 0UL - (ulong)duration : (ulong)duration;

        foreach (var (unit, size) in DurationUnits) {
            if (rest >= (ulong)size) {
                text.Append(rest / (ulong)size).Append(unit);
                rest %= (ulong)size;
            }
        }

        return duration == 0 ? "0s" : text.ToString();
    }

    private static bool TryParseDuration(string text, out long duration) {
        var negative = text.StartsWith('-');
        var at = negative || text.StartsWith('+') ? 1 : 0;
        var valid = at < text.Length;
        var total = Int128.Zero;
        var limit = (Int128)long.MaxValue + 1;
        var zero = text.AsSpan(at) is "0";

        while (valid && !zero && at < text.Length) {
            var digits = 0;
            var whole = Int128.Zero;
            var fraction = Int128.Zero;
            var scale = Int128.One;

            for (; at < text.Length && char.IsAsciiDigit(text[at]); at++, digits++) {
                whole = Int128.Min(whole * 10 + text[at] - '0', limit);
            }

            if (at < text.Length && text[at] == '.') {
                for (at++; at < text.Length && char.IsAsciiDigit(text[at]); at++, digits++) {
                    if (scale < 1_000_000_000_000_000_000) {
                        fraction = fraction * 10 + text[at] - '0';
                        scale *= 10;
                    }
                }
            }

            var (matched, size) = ("", 0L);

            foreach (var (unit, unitSize) in DurationUnits) {
                if (text.AsSpan(at).StartsWith(unit) && unit.Length > matched.Length) {
                    (matched, size) = (unit, unitSize);
                }
            }

            at += matched.Length;
            total += whole * size + fraction * size / scale;
            valid = digits > 0 && size > 0 && total <= limit;
        }

        var signed = negative ? -total : total;
        valid = valid && signed >= long.MinValue && signed <= long.MaxValue;
        duration = valid ? (long)signed : 0;

        return valid;
    }

    private static long Days(long time) =>
        time / 86400 - (time % 86400 < 0 ? 1 : 0);

    private static long DaysFromCivil(long year, long month, long day) {
        checked {
            year -= month <= 2 ? 1 : 0;
            var era = (year >= 0 ? year : year - 399) / 400;
            var yearOfEra = year - era * 400;
            var dayOfYear = (153 * (month > 2 ? month - 3 : month + 9) + 2) / 5 + day - 1;

            return era * 146097 + yearOfEra * 365 + yearOfEra / 4 - yearOfEra / 100 + dayOfYear - 719468;
        }
    }

    private static (long Year, int Month, int Day) CivilFromDays(long days) {
        days += 719468;
        var era = (days >= 0 ? days : days - 146096) / 146097;
        var dayOfEra = days - era * 146097;
        var yearOfEra = (dayOfEra - dayOfEra / 1460 + dayOfEra / 36524 - dayOfEra / 146096) / 365;
        var dayOfYear = dayOfEra - (365 * yearOfEra + yearOfEra / 4 - yearOfEra / 100);
        var shifted = (5 * dayOfYear + 2) / 153;
        var month = (int)(shifted < 10 ? shifted + 3 : shifted - 9);

        return (yearOfEra + era * 400 + (month <= 2 ? 1 : 0), month, (int)(dayOfYear - (153 * shifted + 2) / 5 + 1));
    }

    private static int DaysInMonth(int year, int month) =>
        month == 2 ? (year % 4 == 0 && (year % 100 != 0 || year % 400 == 0) ? 29 : 28) : 30 + ((month + month / 8) & 1);

    private static void PushDate(Stack<long> stack, long time, long offset) {
        var days = Days(time);
        var seconds = time - days * 86400 + offset;
        var carried = Days(seconds);
        var (year, month, day) = CivilFromDays(days + carried);

        seconds -= carried * 86400;

        stack.Push(seconds % 60, seconds / 60 % 60, seconds / 3600, day, month, year);
    }

    private static Result PopDate(Stack<long> stack, TimeZoneInfo? zone) {
        var year = stack.Pop();
        var month = stack.Pop();
        var day = stack.Pop();
        var hour = stack.Pop();
        var minute = stack.Pop();
        var second = stack.Pop();

        Int128 time;

        try {
            checked {
                var months = month - 1;
                var years = months / 12 - (months % 12 < 0 ? 1 : 0);

                time = ((Int128)DaysFromCivil(year + years, months - years * 12 + 1, 1) + day - 1) * 86400 + (Int128)hour * 3600 + (Int128)minute * 60 + second;

                if (zone is not null) {
                    var before = ZoneOffset(zone, time - 86400);
                    var after = ZoneOffset(zone, time + 86400);

                    time -= ZoneOffset(zone, time - before) != before && ZoneOffset(zone, time - after) == after ? after : before;
                }
            }
        }
        catch (OverflowException) {
            time = Int128.MaxValue;
        }

        if (time < long.MinValue || time > long.MaxValue) {
            return new Error(Errors.OutOfRange, "Requires a date and time that Unix time can hold in a cell.");
        }

        stack.Push((long)time);

        return Result.Ok;
    }

    private static Result PopZone(State state, int depth, out TimeZoneInfo zone) {
        zone = TimeZoneInfo.Utc;

        if (state.Stack.Count < depth) {
            return Errors.Underflow(depth);
        }

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        if (length == 0) {
            zone = TimeZoneInfo.Local;
            return Result.Ok;
        }

        var name = ReadText(state, address, length).ToString();

        try {
            zone = TimeZoneInfo.FindSystemTimeZoneById(name);
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException or SecurityException or IOException or UnauthorizedAccessException) {
            return new Error(Errors.UnknownZone, $"Unable to find the time zone {name}.");
        }

        return Result.Ok;
    }

    private static long ZoneOffset(TimeZoneInfo zone, Int128 time) =>
        (long)zone.GetUtcOffset(DateTimeOffset.FromUnixTimeSeconds((long)Int128.Clamp(time, Clock.Earliest, Clock.Latest))).TotalSeconds;
}

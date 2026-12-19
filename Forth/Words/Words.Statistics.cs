using System.Runtime.InteropServices;

namespace Forth;

public static partial class Words {
    private static WordSet StatisticWords() => new("Statistics") {
        ["FSUM", """
            ( addr u -- ) ( F: -- r )

            Adds up the u floating-point numbers in the cells starting at addr.

                VECTOR VALUE PRICES
                0.1E PRICES FPUSH  0.2E PRICES FPUSH  0.3E PRICES FPUSH
                PRICES CELL+ PRICES @ FSUM F.  \ 0.6

            It adds them exactly and rounds only the total, as Python's math.fsum does, so the total is as close as a floating-point number can be.
            Adding them one at a time with F+ rounds after each one, and the errors can build up:

                PRICES CELL+ PRICES @ FSUM  0.6E F= .  \ -1
                0.1E 0.2E F+ 0.3E F+  0.6E F= .  \ 0

            A vector from FPUSH holds floating-point numbers, as that example shows, and its items start at the cell after its address.
            The sum of no numbers is 0.
            If one of the numbers is NaN, the sum is NaN, and infinities add up as F+ adds them.

            FSUM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FMEAN, FPUSH, F+
            """
        ] =
            Region((state, address, length) =>
                state.Floats.Push(Sum(MemoryMarshal.Cast<long, double>(state.Memory.Span(address, length))))),

        ["FMEAN", """
            ( addr u -- ) ( F: -- r )

            Leaves the mean of the u floating-point numbers in the cells starting at addr, which is their sum divided by u.

                VECTOR VALUE TIMES
                2.5E TIMES FPUSH  3.5E TIMES FPUSH  4.5E TIMES FPUSH
                TIMES CELL+ TIMES @ FMEAN F.  \ 3.5

            It adds them up as FSUM does, so it's the same as Python's statistics.fmean.
            It throws exception -24 if u is 0, since nothing has no mean.

            FMEAN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FMEDIAN, FSTDDEV, FSUM, FPUSH
            """
        ] =
            Region((state, address, length) => {
                if (length == 0) {
                    return Errors.Argument("Requires at least 1 number.");
                }

                state.Floats.Push(Sum(MemoryMarshal.Cast<long, double>(state.Memory.Span(address, length))) / length);

                return Result.Ok;
            }),

        ["FMEDIAN", """
            ( addr u -- ) ( F: -- r )

            Leaves the median of the u floating-point numbers in the cells starting at addr: the middle one once they're sorted, or halfway between the middle two when u is even.

                VECTOR VALUE TIMES
                3E TIMES FPUSH  1E TIMES FPUSH  100E TIMES FPUSH  2E TIMES FPUSH
                TIMES CELL+ TIMES @ FMEDIAN F.  \ 2.5
                TIMES CELL+ TIMES @ FMEAN F.  \ 26.5

            A few numbers far from the rest, such as the 100 there, move the mean a long way but the median hardly at all, so the median is the better middle for things such as times and prices.
            It's the same as 50E FPERCENTILE, and as Python's statistics.median.
            It sorts a copy of the numbers, so they stay in their order, and it leaves NaN if any of them is NaN.

            It throws exception -24 if u is 0.

            FMEDIAN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FPERCENTILE, FMEAN, FSORT
            """
        ] =
            Region((state, address, length) => {
                if (length == 0) {
                    return Errors.Argument("Requires at least 1 number.");
                }

                state.Floats.Push(Percentile(state.Memory.Span(address, length), 50));

                return Result.Ok;
            }),

        ["FSTDDEV", """
            ( addr u -- ) ( F: -- r )

            Leaves the standard deviation of the u floating-point numbers in the cells starting at addr, which says how far they usually are from their mean.

                VECTOR VALUE SCORES
                : SCORE ( F: r -- )  SCORES FPUSH ;
                2E SCORE 4E SCORE 4E SCORE 4E SCORE 5E SCORE 5E SCORE 7E SCORE 9E SCORE
                SCORES CELL+ SCORES @ FSTDDEV F.  \ 2.1380899352994

            It's the sample standard deviation, which divides by u - 1, as STDEV does in spreadsheets and statistics.stdev in Python.
            That suits numbers that are a sample of something larger, such as the times of a few runs of a program.
            For the population standard deviation, which divides by u, multiply by the square root of (u - 1) / u:

                SCORES CELL+ SCORES @ FSTDDEV  7E 8E F/ FSQRT F*  F.  \ 2.

            It throws exception -24 if u is less than 2.

            FSTDDEV isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FMEAN, FPERCENTILE, FSQRT
            """
        ] =
            Region((state, address, length) => {
                if (length < 2) {
                    return Errors.Argument("Requires at least 2 numbers.");
                }

                var values = MemoryMarshal.Cast<long, double>(state.Memory.Span(address, length));
                var largest = 0.0;

                foreach (var value in values) {
                    largest = Math.Max(largest, Math.Abs(value));
                }

                if (largest == 0 || !double.IsFinite(largest)) {
                    state.Floats.Push(largest == 0 ? 0 : double.NaN);
                    return Result.Ok;
                }

                var exponent = Math.ILogB(largest);
                var scaled = new double[length];

                for (var i = 0; i < length; i++) {
                    scaled[i] = Math.ScaleB(values[i], -exponent);
                }

                var mean = Sum(scaled) / length;

                for (var i = 0; i < length; i++) {
                    scaled[i] -= mean;
                }

                var offset = Sum(scaled);

                for (var i = 0; i < length; i++) {
                    scaled[i] *= scaled[i];
                }

                state.Floats.Push(Math.ScaleB(Math.Sqrt(Math.Max(0, Sum(scaled) - offset * offset / length) / (length - 1)), exponent));

                return Result.Ok;
            }),

        ["FPERCENTILE", """
            ( addr u -- ) ( F: r1 -- r2 )

            Leaves the r1th percentile of the u floating-point numbers in the cells starting at addr: the number that r1 percent of them are below, for r1 from 0 to 100.

                VECTOR VALUE TIMES
                : TIME ( F: r -- )  TIMES FPUSH ;
                120E TIME 80E TIME 95E TIME 300E TIME 101E TIME
                TIMES CELL+ TIMES @ 90E FPERCENTILE F.  \ 228.

            0E leaves the smallest number, 100E the largest, and 50E the median.
            Between two of the numbers, it goes the right part of the way from one to the other, as NumPy's percentile and PERCENTILE.INC in spreadsheets do.
            That example falls 60% of the way from 120 to 300.
            It sorts a copy of the numbers, so they stay in their order, and it leaves NaN if any of them is NaN.

            It throws exception -24 if u is 0, or if r1 is below 0, above 100, or NaN.

            FPERCENTILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FMEDIAN, HISTOGRAM, FSORT
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (length == 0) {
                    return Errors.Argument("Requires at least 1 number.");
                }

                if (state.Floats.Peek() is not (>= 0.0 and <= 100.0)) {
                    return Errors.Argument($"Requires a percentage from 0 to 100, not {state.Floats.Peek()}.");
                }

                state.Floats.Push(Percentile(state.Memory.Span(address, length), state.Floats.Pop()));

                return Result.Ok;
            }),

        ["FSORT", """
            ( addr u -- )

            Sorts the u floating-point numbers in the cells starting at addr, from the smallest to the largest.

                VECTOR VALUE PRICES
                : PRICE ( F: r -- )  PRICES FPUSH ;
                9.5E PRICE 2.25E PRICE -1E PRICE 4E PRICE
                PRICES CELL+ PRICES @ FSORT
                : .PRICES ( -- )  PRICES @ 0 DO  I PRICES NTH F@ F.  LOOP ;
                .PRICES  \ -1. 2.25 4. 9.5

            SORT compares cells as whole numbers, which puts negative floating-point numbers in the wrong order, so use FSORT for them.
            NaN goes last, and -0E goes before 0E.

            FSORT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SORT, FMEDIAN, FPERCENTILE
            """
        ] =
            Region((state, address, length) => SortFloats(state.Memory.Span(address, length))),
    };

    private static double Sum(ReadOnlySpan<double> values) {
        Span<double> partials = stackalloc double[64];
        var count = 0;
        var special = 0.0;
        var finite = true;

        foreach (var value in values) {
            if (!double.IsFinite(value)) {
                special += value;
                finite = false;
                
                continue;
            }

            var x = value;
            var kept = 0;

            for (var i = 0; i < count; i++) {
                var y = partials[i];

                if (Math.Abs(x) < Math.Abs(y)) {
                    (x, y) = (y, x);
                }

                var high = x + y;
                var low = y - (high - x);

                if (low != 0) {
                    partials[kept++] = low;
                }

                x = high;
            }

            if (!double.IsFinite(x)) {
                special += x;
                finite = false;
                count = 0;
            }
            else if (x != 0) {
                partials[kept++] = x;
                count = kept;
            }
            else {
                count = kept;
            }
        }

        if (!finite) {
            return special;
        }

        if (count == 0) {
            return 0;
        }

        var total = partials[--count];
        var rest = 0.0;

        while (count > 0) {
            var x = total;
            var y = partials[--count];

            total = x + y;
            rest = y - (total - x);

            if (rest != 0) {
                break;
            }
        }

        if (count > 0 && (rest < 0 && partials[count - 1] < 0 || rest > 0 && partials[count - 1] > 0)) {
            var y = rest * 2;
            var x = total + y;

            if (y == x - total) {
                total = x;
            }
        }

        return total;
    }

    private static double Percentile(ReadOnlySpan<long> cells, double percent) {
        var sorted = cells.ToArray();
        SortFloats(sorted);

        var values = MemoryMarshal.Cast<long, double>(sorted.AsSpan());

        if (double.IsNaN(values[^1])) {
            return double.NaN;
        }

        var position = percent / 100 * (values.Length - 1);
        var index = (int)Math.Floor(position);
        var fraction = position - index;
        var a = values[index];
        var b = values[Math.Min(index + 1, values.Length - 1)];

        if (fraction == 0 || a == b) {
            return a;
        }

        if (fraction == 0.5) {
            return double.IsFinite((a + b) / 2) ? (a + b) / 2 : a / 2 + b / 2;
        }

        var value = fraction < 0.5 ? a + (b - a) * fraction : b - (b - a) * (1 - fraction);

        return double.IsFinite(value) || !double.IsFinite(a) || !double.IsFinite(b) ? value : a * (1 - fraction) + b * fraction;
    }

    private static void SortFloats(Span<long> cells) {
        static long Key(long cell) =>
            cell < 0 ? cell ^ long.MaxValue : cell;

        long[]? nans = null;
        var count = 0;
        var nanCount = 0;

        foreach (var cell in cells) {
            if (double.IsNaN(BitConverter.Int64BitsToDouble(cell))) {
                (nans ??= new long[cells.Length])[nanCount++] = cell;
            }
            else {
                cells[count++] = Key(cell);
            }
        }

        cells[..count].Sort();

        for (var i = 0; i < count; i++) {
            cells[i] = Key(cells[i]);
        }

        nans?.AsSpan(0, nanCount).CopyTo(cells[count..]);
    }
}

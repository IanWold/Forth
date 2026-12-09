using System.Buffers;
using System.Text;

namespace Forth;

public static class Number {
    private const string Digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const double CellRange = 18446744073709551616.0;

    public static bool TryParse(ReadOnlySpan<char> token, int radix, out double value) {
        if (token is ['\'', .. var inner, '\''] && Rune.DecodeFromUtf16(inner, out var rune, out var consumed) == OperationStatus.Done && consumed == inner.Length) {
            value = rune.Value;
            return true;
        }

        var prefixed = token switch {
            ['#', ..] => 10,
            ['$', ..] => 16,
            ['%', ..] => 2,
            _ => 0,
        };

        if (prefixed > 0) {
            return TryParseInteger(token[1..], prefixed, out value);
        }

        return radix == 10 ? double.TryParse(token, out value) : TryParseInteger(token, radix, out value);
    }

    public static bool TryGetDigit(double character, int radix, out int digit) {
        var code = double.IsInteger(character) && character is >= 0 and <= char.MaxValue ? (char)character : '\0';

        digit = code switch {
            >= '0' and <= '9' => code - '0',
            >= 'A' and <= 'Z' => code - 'A' + 10,
            >= 'a' and <= 'z' => code - 'a' + 10,
            _ => radix,
        };

        return digit < radix;
    }

    public static string Format(double value, int radix) =>
        radix == 10 || !double.IsInteger(value) || Math.Abs(value) >= CellRange
            ? value.ToString()
            : (value < 0 ? "-" : "") + Format((ulong)Math.Abs(value), radix);

    public static string Format(ulong value, int radix) {
        Span<char> digits = stackalloc char[64];
        var start = digits.Length;

        do {
            digits[--start] = Digits[(int)(value % (uint)radix)];
            value /= (uint)radix;
        } while (value != 0);

        return digits[start..].ToString();
    }

    public static char Digit(int value) =>
        Digits[value];

    private static bool TryParseInteger(ReadOnlySpan<char> token, int radix, out double value) {
        var negative = token.StartsWith('-');
        var digits = negative ? token[1..] : token;
        value = 0;

        if (digits.IsEmpty) {
            return false;
        }

        UInt128 magnitude = 0;
        foreach (var character in digits) {
            if (!TryGetDigit(character, radix, out var digit) || magnitude > (UInt128.MaxValue - (uint)digit) / (uint)radix) {
                return false;
            }

            magnitude = magnitude * (uint)radix + (uint)digit;
        }

        value = negative ? -(double)magnitude : (double)magnitude;
        return true;
    }
}

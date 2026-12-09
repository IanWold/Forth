using System.Buffers;
using System.Globalization;
using System.Text;

namespace Forth;

public enum NumberKind {
    None,
    Cell,
    DoubleCell,
    Float,
}

public static class Number {
    private const string Digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public static NumberKind TryParse(ReadOnlySpan<char> token, int radix, out Int128 integer, out double real) {
        real = 0;

        if (token is ['\'', .. var inner, '\''] && Rune.DecodeFromUtf16(inner, out var rune, out var consumed) == OperationStatus.Done && consumed == inner.Length) {
            integer = rune.Value;
            return NumberKind.Cell;
        }

        var prefixed = token switch {
            ['#', ..] => 10,
            ['$', ..] => 16,
            ['%', ..] => 2,
            _ => 0,
        };

        if (prefixed > 0) {
            return TryParseInteger(token[1..], prefixed, out integer);
        }

        if (radix < 2) {
            integer = 0;
            return NumberKind.None;
        }

        var kind = TryParseInteger(token, radix, out integer);
        return kind == NumberKind.None && radix == 10 && TryParseFloat(token, out real) ? NumberKind.Float : kind;
    }

    public static bool TryGetDigit(long character, int radix, out int digit) {
        var code = character is >= 0 and <= char.MaxValue ? (char)character : '\0';

        digit = code switch {
            >= '0' and <= '9' => code - '0',
            >= 'A' and <= 'Z' => code - 'A' + 10,
            >= 'a' and <= 'z' => code - 'a' + 10,
            _ => radix,
        };

        return digit < radix;
    }

    public static string Format(long value, int radix) =>
        value < 0 ? "-" + Format((ulong)-value, radix) : Format((ulong)value, radix);

    public static string Format(UInt128 value, int radix) {
        Span<char> digits = stackalloc char[128];
        var start = digits.Length;

        do {
            digits[--start] = Digits[(int)(value % (uint)radix)];
            value /= (uint)radix;
        } while (value != 0);

        return digits[start..].ToString();
    }

    public static string FormatFixed(double value, int precision) {
        if (!double.IsFinite(value)) {
            return double.IsNaN(value) ? "NaN" : value < 0 ? "-Inf" : "Inf";
        }

        var scientific = Math.Abs(value).ToString($"E{precision - 1}", CultureInfo.InvariantCulture);
        var exponentAt = scientific.IndexOf('E');
        var digits = scientific[..exponentAt].Replace(".", "").TrimEnd('0');
        var exponent = value == 0 ? 0 : int.Parse(scientific.AsSpan(exponentAt + 1), CultureInfo.InvariantCulture);
        var text = new StringBuilder();

        if (double.IsNegative(value)) {
            text.Append('-');
        }

        if (exponent < 0) {
            text.Append("0.").Append('0', -exponent - 1).Append(digits);
        }
        else if (digits.Length <= exponent + 1) {
            text.Append(digits).Append('0', exponent + 1 - digits.Length).Append('.');
        }
        else {
            text.Append(digits.AsSpan(0, exponent + 1)).Append('.').Append(digits.AsSpan(exponent + 1));
        }

        return text.ToString();
    }

    public static char Digit(int value) =>
        Digits[value];

    private static NumberKind TryParseInteger(ReadOnlySpan<char> token, int radix, out Int128 value) {
        var negative = token is ['-', ..];
        var digits = negative ? token[1..] : token;
        value = 0;

        if (digits.IsEmpty || digits[0] == '.') {
            return NumberKind.None;
        }

        UInt128 magnitude = 0;
        var limit = UInt128.MaxValue / (uint)radix;
        var isDouble = false;

        foreach (var character in digits) {
            if (character == '.') {
                isDouble = true;
                continue;
            }

            if (!TryGetDigit(character, radix, out var digit) || magnitude > limit) {
                return NumberKind.None;
            }

            magnitude *= (uint)radix;
            if (magnitude > UInt128.MaxValue - (uint)digit) {
                return NumberKind.None;
            }

            magnitude += (uint)digit;
        }

        if (!isDouble && magnitude > ulong.MaxValue) {
            return NumberKind.None;
        }

        value = negative ? -(Int128)magnitude : (Int128)magnitude;
        return isDouble ? NumberKind.DoubleCell : NumberKind.Cell;
    }

    private static bool TryParseFloat(ReadOnlySpan<char> token, out double value) {
        value = 0;

        var exponentAt = token.IndexOfAny('E', 'e');
        if (exponentAt < 0) {
            return false;
        }

        var significand = token[..exponentAt];
        var exponent = token[(exponentAt + 1)..];
        var unsigned = significand is ['+' or '-', ..] ? significand[1..] : significand;
        var point = unsigned.IndexOf('.');
        var whole = point < 0 ? unsigned : unsigned[..point];
        var fraction = point < 0 ? [] : unsigned[(point + 1)..];
        var power = exponent is ['+' or '-', ..] ? exponent[1..] : exponent;

        if (whole.IsEmpty || whole.ContainsAnyExceptInRange('0', '9') || fraction.ContainsAnyExceptInRange('0', '9') || power.ContainsAnyExceptInRange('0', '9')) {
            return false;
        }

        var text = $"{significand}E{exponent}{(power.IsEmpty ? "0" : "")}";
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}

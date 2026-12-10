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
    public const int MaxLength = 129;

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
        Format(value, radix, stackalloc char[MaxLength]).ToString();

    public static ReadOnlySpan<char> Format(long value, int radix, Span<char> buffer) =>
        Format(value < 0 ? (ulong)-value : (ulong)value, value < 0, radix, buffer);

    public static ReadOnlySpan<char> Format(UInt128 value, bool negative, int radix, Span<char> buffer) {
        var start = buffer.Length;

        while (value > ulong.MaxValue) {
            buffer[--start] = Digits[(int)(value % (uint)radix)];
            value /= (uint)radix;
        }

        var rest = (ulong)value;

        do {
            buffer[--start] = Digits[(int)(rest % (uint)radix)];
            rest /= (uint)radix;
        } while (rest != 0);

        if (negative) {
            buffer[--start] = '-';
        }

        return buffer[start..];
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

    public static string FormatScientific(double value, int precision, bool engineering) {
        if (!double.IsFinite(value)) {
            return double.IsNaN(value) ? "NaN" : value < 0 ? "-Inf" : "Inf";
        }

        var (digits, exponent) = Represent(value, precision);
        digits = digits.TrimEnd('0');
        exponent--;

        if (value == 0) {
            exponent = 0;
        }

        var whole = 1;
        if (engineering) {
            var shift = (int)((exponent % 3 + 3) % 3);
            exponent -= shift;
            whole += shift;
        }

        digits = digits.PadRight(whole, '0');
        var sign = double.IsNegative(value) ? "-" : "";
        return $"{sign}{digits[..whole]}.{digits[whole..]}E{exponent}";
    }

    public static (string Digits, long Exponent) Represent(double value, int length) {
        if (!double.IsFinite(value)) {
            return ((double.IsNaN(value) ? "NaN" : "Inf").PadRight(length)[..Math.Max(length, 0)], 0);
        }

        var scientific = Math.Abs(value).ToString($"E{Math.Max(length - 1, 0)}", CultureInfo.InvariantCulture);
        var exponentAt = scientific.IndexOf('E');
        var digits = scientific[..exponentAt].Replace(".", "");
        var exponent = int.Parse(scientific.AsSpan(exponentAt + 1), CultureInfo.InvariantCulture) + 1;
        return (length > 0 ? digits : "", exponent);
    }

    public static bool TryConvertFloat(ReadOnlySpan<char> text, out double value) {
        value = 0;
        if (!text.ContainsAnyExcept(' ')) {
            return true;
        }

        var i = 0;
        var negative = text[0] == '-';
        if (text[0] is '+' or '-') {
            i++;
        }

        var whole = Run(text, ref i);
        var fraction = ReadOnlySpan<char>.Empty;
        if (i < text.Length && text[i] == '.') {
            i++;
            fraction = Run(text, ref i);
        }

        if (whole.IsEmpty && fraction.IsEmpty) {
            return false;
        }

        var exponentSign = '+';
        var power = ReadOnlySpan<char>.Empty;
        if (i < text.Length) {
            if (text[i] is 'E' or 'e' or 'D' or 'd') {
                i++;
            }
            else if (text[i] is not ('+' or '-')) {
                return false;
            }

            if (i < text.Length && text[i] is '+' or '-') {
                exponentSign = text[i++];
            }

            power = Run(text, ref i);
        }

        if (i != text.Length) {
            return false;
        }

        Span<char> buffer = text.Length <= 64 ? stackalloc char[72] : new char[text.Length + 8];
        buffer.TryWrite($"{(negative ? "-" : "")}{(whole.IsEmpty ? "0" : whole)}.{(fraction.IsEmpty ? "0" : fraction)}E{exponentSign}{(power.IsEmpty ? "0" : power)}", out var length);
        
        return double.TryParse(buffer[..length], NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    public static char Digit(int value) =>
        Digits[value];

    private static ReadOnlySpan<char> Run(ReadOnlySpan<char> text, scoped ref int index) {
        var start = index;
        while (index < text.Length && char.IsAsciiDigit(text[index])) {
            index++;
        }

        return text[start..index];
    }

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

        return double.TryParse(power.IsEmpty ? significand : token, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}

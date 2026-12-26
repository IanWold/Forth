namespace Forth;

internal static class IpText {
    public static bool TryParse(ReadOnlySpan<long> text, Span<byte> address, out bool six, out bool zoned) {
        six = zoned = false;

        foreach (var code in text) {
            switch (code) {
                case '.':
                    return Four(text, address);
                case ':':
                    six = true;
                    return Six(text, address, out zoned);
                case '%':
                    return false;
            }
        }

        return false;
    }

    public static bool TryParseRange(ReadOnlySpan<long> text, Span<byte> address, out bool six, out int bits) {
        bits = 0;
        six = false;

        var slash = text.LastIndexOf('/');

        if (slash < 0 || !TryParse(text[..slash], address, out six, out var zoned) || zoned) {
            return false;
        }

        var digits = text[(slash + 1)..];

        if (digits.IsEmpty || digits.Length > 3 || digits.Length > 1 && digits[0] is < '1' or > '9') {
            return false;
        }

        foreach (var digit in digits) {
            if (digit is < '0' or > '9') {
                return false;
            }

            bits = bits * 10 + (int)(digit - '0');
        }

        return bits <= (six ? 128 : 32);
    }

    public static bool Contains(ReadOnlySpan<byte> range, int bits, ReadOnlySpan<byte> address) {
        var whole = bits / 8;

        if (!range[..whole].SequenceEqual(address[..whole])) {
            return false;
        }

        if (bits % 8 == 0) {
            return true;
        }

        var mask = (byte)(0xFF << (8 - bits % 8));

        return (range[whole] & mask) == (address[whole] & mask);
    }

    private static bool Four(ReadOnlySpan<long> text, Span<byte> fields) {
        var value = 0;
        var position = 0;
        var digits = 0;

        for (var i = 0; i < text.Length; i++) {
            var code = text[i];

            if (code is >= '0' and <= '9') {
                if (digits == 1 && value == 0) {
                    return false;
                }

                value = value * 10 + (int)(code - '0');
                digits++;

                if (value > 255) {
                    return false;
                }
            }
            else if (code == '.') {
                if (i == 0 || i == text.Length - 1 || text[i - 1] == '.' || position == 3) {
                    return false;
                }

                fields[position++] = (byte)value;
                value = digits = 0;
            }
            else {
                return false;
            }
        }

        if (position < 3) {
            return false;
        }

        fields[3] = (byte)value;

        return true;
    }

    private static bool Six(ReadOnlySpan<long> text, Span<byte> address, out bool zoned) {
        var percent = text.IndexOf('%');

        zoned = percent >= 0;

        if (zoned) {
            if (percent == text.Length - 1) {
                return false;
            }

            text = text[..percent];
        }

        address[..16].Clear();

        var ellipsis = -1;

        if (text.Length >= 2 && text[0] == ':' && text[1] == ':') {
            ellipsis = 0;
            text = text[2..];

            if (text.IsEmpty) {
                return true;
            }
        }

        var filled = 0;

        while (filled < 16) {
            var length = 0;
            var group = 0;

            for (; length < text.Length; length++) {
                var code = text[length];
                var digit = code switch {
                    >= '0' and <= '9' => (int)(code - '0'),
                    >= 'a' and <= 'f' => (int)(code - 'a' + 10),
                    >= 'A' and <= 'F' => (int)(code - 'A' + 10),
                    _ => -1,
                };

                if (digit < 0) {
                    break;
                }

                if (length > 3) {
                    return false;
                }

                group = group << 4 | digit;
            }

            if (length == 0) {
                return false;
            }

            if (length < text.Length && text[length] == '.') {
                if (ellipsis < 0 && filled != 12 || filled + 4 > 16 || !Four(text, address.Slice(filled, 4))) {
                    return false;
                }

                text = [];
                filled += 4;
                break;
            }

            address[filled] = (byte)(group >> 8);
            address[filled + 1] = (byte)group;
            filled += 2;
            text = text[length..];

            if (text.IsEmpty) {
                break;
            }

            if (text[0] != ':' || text.Length == 1) {
                return false;
            }

            text = text[1..];

            if (text[0] == ':') {
                if (ellipsis >= 0) {
                    return false;
                }

                ellipsis = filled;
                text = text[1..];

                if (text.IsEmpty) {
                    break;
                }
            }
        }

        if (!text.IsEmpty) {
            return false;
        }

        if (filled == 16) {
            return ellipsis < 0;
        }

        if (ellipsis < 0) {
            return false;
        }

        var shift = 16 - filled;

        address[ellipsis..filled].CopyTo(address[(ellipsis + shift)..]);
        address.Slice(ellipsis, shift).Clear();

        return true;
    }
}

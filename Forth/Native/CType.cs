using System.Runtime.InteropServices;

namespace Forth;

internal record CType(CKind Kind, bool Out = false, bool Release = false, HandleType? Handle = null) {
    public static readonly CType Void = new(CKind.Void);

    public bool IsFloat => !Out && Kind is CKind.Float or CKind.Double;

    public int Size => Out ? IntPtr.Size : ValueSize;

    public int ValueSize => Kind switch {
        CKind.Int8 or CKind.UInt8 or CKind.Bool => 1,
        CKind.Int16 or CKind.UInt16 => 2,
        CKind.Int32 or CKind.UInt32 or CKind.Float => 4,
        CKind.Int64 or CKind.UInt64 or CKind.Double => 8,
        _ => IntPtr.Size,
    };

    public int Cells => Out || IsFloat ? 0 : Kind switch {
        CKind.Void or CKind.Null => 0,
        CKind.String or CKind.WideString or CKind.Bytes => 2,
        _ => 1,
    };

    public int ResultCells => Kind switch {
        CKind.Void => 0,
        CKind.Float or CKind.Double => 0,
        CKind.String or CKind.WideString => 2,
        _ => 1,
    };

    public int ResultFloats => Kind is CKind.Float or CKind.Double ? 1 : 0;

    public string Item => Kind switch {
        CKind.Int8 or CKind.Int16 or CKind.Int32 or CKind.Int64 => "n",
        CKind.UInt8 or CKind.UInt16 or CKind.UInt32 or CKind.UInt64 => "u",
        CKind.Bool => "flag",
        CKind.Float or CKind.Double => "r",
        CKind.String or CKind.WideString or CKind.Bytes => "addr u",
        CKind.Handle => Handle!.Name.ToLowerInvariant(),
        CKind.Address => "a",
        _ => "",
    };

    public static CType? Parse(string token, CLibrary? library) {
        if (token.Length > 1 && token[0] is '*' or '~') {
            var inner = Parse(token[1..], library);

            return token[0] == '*'
                ? inner is { Out: false, Release: false, Kind: not (CKind.Void or CKind.Null or CKind.String or CKind.WideString or CKind.Bytes) } ? inner with { Out = true } : null
                : inner is { Out: false, Release: false, Kind: CKind.Handle } ? inner with { Release = true } : null;
        }

        var windows = OperatingSystem.IsWindows() || !Platform.Is64Bit;

        CKind? kind = token.ToLowerInvariant() switch {
            "n" => Platform.Is64Bit ? CKind.Int64 : CKind.Int32,
            "u" => Platform.Is64Bit ? CKind.UInt64 : CKind.UInt32,
            "int" or "int32" => CKind.Int32,
            "uint" or "uint32" => CKind.UInt32,
            "long" => windows ? CKind.Int32 : CKind.Int64,
            "ulong" => windows ? CKind.UInt32 : CKind.UInt64,
            "int8" => CKind.Int8,
            "uint8" => CKind.UInt8,
            "int16" => CKind.Int16,
            "uint16" => CKind.UInt16,
            "int64" => CKind.Int64,
            "uint64" => CKind.UInt64,
            "bool" => CKind.Bool,
            "r" => CKind.Double,
            "float" => CKind.Float,
            "a" or "func" => CKind.Address,
            "0" => CKind.Null,
            "s" => CKind.String,
            "ws" => CKind.WideString,
            "b" => CKind.Bytes,
            "void" => CKind.Void,
            _ => null,
        };

        if (kind is { } found) {
            return new CType(found);
        }

        return library?.FindType(token) is { } type ? new CType(CKind.Handle, Handle: type) : null;
    }

    public long Narrow(long value) => Kind switch {
        CKind.Int8 => (sbyte)value,
        CKind.UInt8 => (byte)value,
        CKind.Int16 => (short)value,
        CKind.UInt16 => (ushort)value,
        CKind.Int32 => (int)value,
        CKind.UInt32 => (uint)value,
        CKind.Bool => value != 0 ? 1 : 0,
        CKind.Address or CKind.Handle or CKind.Null => Platform.Is64Bit ? value : (uint)value,
        _ => value,
    };

    public long Widen(long value) => Kind == CKind.Bool ? (value & 0xFF) != 0 ? -1 : 0 : Narrow(value);

    public unsafe long Read(nint address) {
        var pointer = (byte*)address;

        return Kind switch {
            CKind.Int8 => *(sbyte*)pointer,
            CKind.UInt8 => *pointer,
            CKind.Bool => *pointer != 0 ? -1 : 0,
            CKind.Int16 => *(short*)pointer,
            CKind.UInt16 => *(ushort*)pointer,
            CKind.Int32 => *(int*)pointer,
            CKind.UInt32 or CKind.Float => *(uint*)pointer,
            CKind.Int64 or CKind.UInt64 or CKind.Double => *(long*)pointer,
            _ => Platform.Is64Bit ? *(long*)pointer : *(uint*)pointer,
        };
    }

    public static string Text(nint address) =>
        Marshal.PtrToStringUTF8(address) ?? "";

    public static string WideText(nint address) {
        if (OperatingSystem.IsWindows()) {
            return Marshal.PtrToStringUni(address) ?? "";
        }

        var text = new System.Text.StringBuilder();

        unsafe {
            for (var pointer = (int*)address; *pointer != 0; pointer++) {
                text.Append(char.ConvertFromUtf32(*pointer is < 0 or > 0x10FFFF or (>= 0xD800 and <= 0xDFFF) ? 0xFFFD : *pointer));
            }
        }

        return text.ToString();
    }
}

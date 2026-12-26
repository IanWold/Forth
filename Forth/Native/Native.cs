using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Forth;

internal static unsafe class Native {
    private const long Lowest = 65536;

    private static readonly ulong Highest = Platform.Is64Bit
        ? Platform.Abi is Abi.SystemV or Abi.Windows64 ? 1UL << 47 : 1UL << 48
        : 1UL << 32;

    public static bool Outside(long address, long count = 1) =>
        (ulong)address < Lowest || (ulong)address >= Highest || (ulong)count > Highest - (ulong)address;

    public static long Allocate(long size) {
        try {
            return size < 0 ? 0 : (long)NativeMemory.AllocZeroed((nuint)Math.Max(size, 1));
        }
        catch (OutOfMemoryException) {
            return 0;
        }
    }

    public static void Free(long address) =>
        NativeMemory.Free((void*)address);

    public static Result Narrow(ReadOnlySpan<long> cells, nint bytes) {
        var wide = MemoryMarshal.Cast<long, Vector128<ulong>>(cells);
        var any = Vector128<ulong>.Zero;

        foreach (var vector in wide) {
            any |= vector;
        }

        var all = any[0] | any[1];

        foreach (var cell in cells[(wide.Length * 2)..]) {
            all |= (ulong)cell;
        }

        if (all > 255) {
            return new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255, not {cells[cells.IndexOfAnyExceptInRange(0, 255)]}.");
        }

        var target = new Span<byte>((void*)bytes, cells.Length);
        var narrow = MemoryMarshal.Cast<byte, Vector128<byte>>(target);

        for (var i = 0; i < narrow.Length; i++) {
            var group = wide.Slice(i * 8, 8);

            narrow[i] = Vector128.Narrow(
                Vector128.Narrow(Vector128.Narrow(group[0], group[1]), Vector128.Narrow(group[2], group[3])),
                Vector128.Narrow(Vector128.Narrow(group[4], group[5]), Vector128.Narrow(group[6], group[7]))
            );
        }

        for (var i = narrow.Length * 16; i < cells.Length; i++) {
            target[i] = (byte)cells[i];
        }

        return Result.Ok;
    }

    public static void Widen(nint bytes, Span<long> cells) {
        var source = new ReadOnlySpan<byte>((void*)bytes, cells.Length);
        var narrow = MemoryMarshal.Cast<byte, Vector128<byte>>(source);
        var wide = MemoryMarshal.Cast<long, Vector128<ulong>>(cells);

        for (var i = 0; i < narrow.Length; i++) {
            var group = wide.Slice(i * 8, 8);
            var (low, high) = Vector128.Widen(narrow[i]);
            var (first, second) = Vector128.Widen(low);
            var (third, fourth) = Vector128.Widen(high);

            (group[0], group[1]) = Vector128.Widen(first);
            (group[2], group[3]) = Vector128.Widen(second);
            (group[4], group[5]) = Vector128.Widen(third);
            (group[6], group[7]) = Vector128.Widen(fourth);
        }

        for (var i = narrow.Length * 16; i < cells.Length; i++) {
            cells[i] = source[i];
        }
    }

    public static Result Push(State state, CType type, long raw) {
        switch (type.Kind) {
            case CKind.Void:
                return Result.Ok;

            case CKind.Float:
                state.Floats.Push(BitConverter.Int32BitsToSingle((int)raw));
                return Result.Ok;

            case CKind.Double:
                state.Floats.Push(BitConverter.Int64BitsToDouble(raw));
                return Result.Ok;

            case CKind.String or CKind.WideString:
                var pointer = (nint)type.Narrow(raw);

                if (pointer == 0) {
                    state.Stack.Push(0, 0);
                    return Result.Ok;
                }

                if (Outside(pointer)) {
                    return Errors.Address();
                }

                if (state.Transient(type.Kind == CKind.String ? CType.Text(pointer) : CType.WideText(pointer), out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);
                return Result.Ok;

            case CKind.Handle:
                state.Stack.Push(Wrap(state, type.Handle!, (nint)type.Narrow(raw)));
                return Result.Ok;

            default:
                state.Stack.Push(type.Widen(raw));
                return Result.Ok;
        }
    }

    public static Result Pop(State state, CType type, out long raw) {
        raw = 0;

        switch (type.Kind) {
            case CKind.Void:
                return Result.Ok;

            case CKind.Float or CKind.Double:
                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                var value = state.Floats.Pop();
                raw = Platform.Abi == Abi.X86 || type.Kind == CKind.Double
                    ? BitConverter.DoubleToInt64Bits(type.Kind == CKind.Float ? (float)value : value)
                    : (uint)BitConverter.SingleToInt32Bits((float)value);

                return Result.Ok;

            case CKind.Handle:
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (Unwrap(state, type, state.Stack.Pop(), out var pointer) is Error error) {
                    return error;
                }

                raw = pointer;
                return Result.Ok;

            default:
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                raw = type.Narrow(state.Stack.Pop());
                return Result.Ok;
        }
    }

    public static long Wrap(State state, HandleType type, nint pointer) {
        if (pointer == 0) {
            return 0;
        }

        if (type.Live.TryGetValue(pointer, out var handle)) {
            return handle;
        }

        handle = state.Memory.Attach(new NativeHandle(type, pointer));
        type.Live[pointer] = handle;

        return handle;
    }

    public static Result Unwrap(State state, CType type, long value, out nint pointer) {
        pointer = 0;

        if (value == 0) {
            return Result.Ok;
        }

        if (!state.Memory.TryGetHandle<NativeHandle>(value, out var handle) || !ReferenceEquals(handle.Type, type.Handle)) {
            return new Error(Errors.InvalidHandle, $"Requires a {type.Handle!.Name} from {type.Handle.Owner.Name}.");
        }

        pointer = handle.Pointer;
        return Result.Ok;
    }

    public static void Release(State state, long value) {
        if (value == 0 || !state.Memory.TryGetHandle<NativeHandle>(value, out var handle)) {
            return;
        }

        state.Memory.TryFree(value);
        handle.Type.Live.Remove(handle.Pointer);
    }
}

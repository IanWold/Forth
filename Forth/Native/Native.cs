using System.Runtime.InteropServices;

namespace Forth;

internal static unsafe class Native {
    public const long Lowest = 65536;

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

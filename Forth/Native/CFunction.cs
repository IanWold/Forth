using System.Runtime.InteropServices;
using System.Text;

namespace Forth;

internal record CFunction : Word {
    public CFunction(Signature signature, nint function, bool pointer) : base((Instruction)null!) {
        Signature = signature;
        Function = function;
        Pointer = pointer;
        Action = Invoke;

        var comment = signature.Comment(pointer);

        Description = comment;
        Effect = Contract.Parse(comment);
        Lifetime = signature.Result.Kind is CKind.String or CKind.WideString ? Lifetime.ShortLived() : null;
    }

    public Signature Signature { get; }
    public nint Function { get; }
    public bool Pointer { get; }
    public bool Blocking { get; set; }

    private unsafe Result Invoke(State state) {
        if (state.Inspecting) {
            return Errors.Inspecting();
        }

        var signature = Signature;
        var arguments = signature.Arguments;
        var count = arguments.Length;
        var stack = state.Stack;
        var floats = state.Floats;
        var cells = signature.Takes + (Pointer ? 1 : 0);

        if (stack.Count < cells) {
            return Errors.Underflow(cells);
        }

        if (floats.Count < signature.FloatsTaken) {
            return Errors.FloatsUnderflow(signature.FloatsTaken);
        }

        var function = Function;

        if (Pointer) {
            var address = stack.Pop();

            if ((ulong)address < Native.Lowest) {
                return Errors.Address();
            }

            function = (nint)address;
        }

        var values = stackalloc long[count];
        var handles = stackalloc long[count];
        var outs = stackalloc long[count];
        var copies = stackalloc nint[count];
        var copied = 0;

        try {
            for (var i = count - 1; i >= 0; i--) {
                var argument = arguments[i];
                var passed = signature.Passed(i);

                if (argument.Out) {
                    outs[i] = 0;
                    values[i] = (long)(outs + i);
                    continue;
                }

                switch (argument.Kind) {
                    case CKind.Null:
                        values[i] = 0;
                        break;

                    case CKind.Float or CKind.Double:
                        var value = floats.Pop();
                        values[i] = passed.Kind == CKind.Double
                            ? BitConverter.DoubleToInt64Bits(argument.Kind == CKind.Float ? (float)value : value)
                            : (uint)BitConverter.SingleToInt32Bits((float)value);
                        break;

                    case CKind.String or CKind.WideString or CKind.Bytes:
                        var length = stack.Pop();
                        var address = stack.Pop();

                        if (!state.Memory.Contains(address, length)) {
                            return Errors.Range();
                        }

                        if (Copy(state.Memory.Span(address, (int)length), argument.Kind, out var copy) is Error invalid) {
                            return invalid;
                        }

                        copies[copied++] = copy;
                        values[i] = copy;
                        break;

                    case CKind.Handle:
                        handles[i] = stack.Pop();

                        if (Native.Unwrap(state, argument, handles[i], out var pointer) is Error wrong) {
                            return wrong;
                        }

                        values[i] = pointer;
                        break;

                    default:
                        values[i] = passed.Narrow(stack.Pop());
                        break;
                }
            }

            if (Blocking && state.Interrupted && CallContext.Stopped(state) is Error stopped) {
                return stopped;
            }

            var context = CallContext.Enter(state, Blocking);
            var signals = Signals.Received;
            long raw;
            int error;

            try {
                context.Release();
                raw = Call(signature, function, values, out error);
                Signals.Land(signals, error);
                context.Reclaim();
            }
            finally {
                context.Leave();
            }

            state.Job.Errno = error;

            for (var i = 0; i < count; i++) {
                if (arguments[i].Release) {
                    Native.Release(state, handles[i]);
                }
            }

            if (context.Finish() is Error failed) {
                return failed;
            }

            for (var i = 0; i < count; i++) {
                var argument = arguments[i];

                if (argument.Out) {
                    var plain = argument with { Out = false };

                    if (Native.Push(state, plain, plain.Read((nint)(outs + i))) is Error error2) {
                        return error2;
                    }
                }
            }

            return Native.Push(state, signature.Result, raw);
        }
        finally {
            for (var i = 0; i < copied; i++) {
                NativeMemory.Free((void*)copies[i]);
            }
        }
    }

    public static unsafe long Call(Signature signature, nint function, long* values, out int error) {
        var ints = stackalloc long[8];
        var floats = stackalloc double[8];
        var stack = stackalloc long[Signature.MostSlots];
        var places = signature.Places;
        long raw;

        Marshal.SetLastSystemError(0);

        switch (Platform.Abi) {
            case Abi.X86:
                for (var i = 0; i < places.Length; i++) {
                    Write((byte*)stack + places[i].Index, places[i].Size, values[i]);
                }

                var slots = (int*)stack;

                if (signature.CallStdcall) {
                    raw = signature.Returns switch {
                        ReturnKind.Long => Calls.X86StdcallLong(function, slots, signature.Bucket),
                        ReturnKind.Float => Bits(signature.Result, Calls.X86StdcallFloat(function, slots, signature.Bucket)),
                        _ => Calls.X86Stdcall(function, slots, signature.Bucket),
                    };
                }
                else {
                    raw = signature.Returns switch {
                        ReturnKind.Long => Calls.X86Long(function, slots, signature.Bucket),
                        ReturnKind.Float => Bits(signature.Result, Calls.X86Float(function, slots, signature.Bucket)),
                        _ => Calls.X86(function, slots, signature.Bucket),
                    };
                }

                break;

            case Abi.Windows64:
                for (var i = 0; i < places.Length; i++) {
                    if (places[i].Where == Place.Stack) {
                        *(long*)((byte*)stack + places[i].Index) = values[i];
                    }
                    else {
                        ints[places[i].Index] = values[i];
                    }
                }

                raw = signature.Returns == ReturnKind.Float
                    ? BitConverter.DoubleToInt64Bits(Calls.Windows64Float(function, signature.Mask, ints, stack, signature.Bucket))
                    : Calls.Windows64(function, signature.Mask, ints, stack, signature.Bucket);
                break;

            default:
                for (var i = 0; i < places.Length; i++) {
                    var place = places[i];

                    switch (place.Where) {
                        case Place.Int:
                            ints[place.Index] = values[i];
                            break;
                        case Place.Float:
                            floats[place.Index] = BitConverter.Int64BitsToDouble(values[i]);
                            break;
                        default:
                            Write((byte*)stack + place.Index, place.Size, values[i]);
                            break;
                    }
                }

                var target = function;

                if (signature.Thunked) {
                    stack[signature.BucketSize - 1] = function;
                    target = Thunks.Variadic(signature.Bucket);
                }

                if (Platform.Abi == Abi.SystemV) {
                    raw = signature.Returns == ReturnKind.Float
                        ? BitConverter.DoubleToInt64Bits(Calls.SystemVFloat(target, ints, floats, stack, signature.Bucket))
                        : Calls.SystemV(target, ints, floats, stack, signature.Bucket);
                }
                else {
                    raw = signature.Returns == ReturnKind.Float
                        ? BitConverter.DoubleToInt64Bits(Calls.Arm64Float(target, ints, floats, stack, signature.Bucket))
                        : Calls.Arm64(target, ints, floats, stack, signature.Bucket);
                }

                break;
        }

        error = Marshal.GetLastSystemError();

        return raw;
    }

    private static long Bits(CType type, double value) =>
        type.Kind == CKind.Float ? (uint)BitConverter.SingleToInt32Bits((float)value) : BitConverter.DoubleToInt64Bits(value);

    private static unsafe void Write(byte* address, int size, long value) {
        switch (size) {
            case 1:
                *address = (byte)value;
                break;
            case 2:
                *(short*)address = (short)value;
                break;
            case 4:
                *(int*)address = (int)value;
                break;
            default:
                *(long*)address = value;
                break;
        }
    }

    public static unsafe Result Copy(ReadOnlySpan<long> codes, CKind kind, out nint copy) {
        copy = 0;

        if (kind == CKind.Bytes) {
            var bytes = (byte*)NativeMemory.Alloc((nuint)Math.Max(codes.Length, 1));

            if (Native.Narrow(codes, (nint)bytes) is Error wrong) {
                NativeMemory.Free(bytes);
                return wrong;
            }

            copy = (nint)bytes;
            return Result.Ok;
        }

        var text = new StringBuilder(codes.Length);

        foreach (var code in codes) {
            text.Append(code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code) ? new Rune((int)code).ToString() : "\uFFFD");
        }

        var unit = kind == CKind.String ? 1 : OperatingSystem.IsWindows() ? 2 : 4;
        var encoded = kind == CKind.String ? Encoding.UTF8.GetBytes(text.ToString())
            : unit == 2 ? Encoding.Unicode.GetBytes(text.ToString())
            : Encoding.UTF32.GetBytes(text.ToString());
        var native = (byte*)NativeMemory.AllocZeroed((nuint)(encoded.Length + unit));

        encoded.CopyTo(new Span<byte>(native, encoded.Length));
        copy = (nint)native;

        return Result.Ok;
    }
}

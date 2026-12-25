namespace Forth;

internal static unsafe partial class Callbacks {
    private static readonly Lock Gate = new();
    private static readonly Callback?[]?[] Pools = new Callback?[]?[32];

    public static int PoolSize(int shape) =>
        Platform.Abi == Abi.Windows64 && shape >= 2 ? SmallPool : Pool;

    public static nint Make(Callback callback) {
        var signature = callback.Signature;
        var shape = signature.CallbackShape;

        lock (Gate) {
            var pool = Pools[shape] ??= new Callback?[PoolSize(shape)];
            var index = Array.FindIndex(pool, made => made is { Removed: false } && ReferenceEquals(made.State, callback.State) && ReferenceEquals(made.Signature, signature) && ReferenceEquals(made.Word, callback.Word));

            if (index < 0) {
                index = Array.IndexOf(pool, null);

                if (index < 0) {
                    index = Array.FindIndex(pool, made => made!.Removed);
                }

                if (index < 0) {
                    return 0;
                }

                pool[index] = callback;
                callback.State.Native.Callbacks.Add(callback);
            }

            return Platform.Abi switch {
                Abi.SystemV => SystemVEntry(shape, index),
                Abi.Windows64 => Windows64Entry(shape, index),
                Abi.X86 => Thunks.X86(shape, index, signature.CallStdcall ? signature.StackBytes : 0),
                _ => Arm64Entry(shape, index),
            };
        }
    }

    private static long Enter(int shape, int index, long* ints, double* floats, long* stack) {
        var callback = Find(shape, index);
        var signature = callback.Signature;
        var state = callback.State;
        var context = Check(callback);

        context.Reclaim();

        var values = stackalloc long[signature.Arguments.Length];

        for (var i = 0; i < signature.Arguments.Length; i++) {
            var place = signature.Places[i];

            values[i] = place.Where switch {
                Place.Int => ints[place.Index],
                Place.Float when floats is null => ints[place.Index],
                Place.Float => BitConverter.DoubleToInt64Bits(floats[place.Index]),
                _ => Read((byte*)stack + place.Index, place.Size),
            };
        }

        var result = Run(callback, context, new ReadOnlySpan<long>(values, signature.Arguments.Length));

        context.Release();

        return result;
    }

    private static long EnterX86(int shape, int index, int* stack) {
        var callback = Find(shape, index);
        var signature = callback.Signature;
        var context = Check(callback);

        context.Reclaim();

        var values = stackalloc long[signature.Arguments.Length];

        for (var i = 0; i < signature.Arguments.Length; i++) {
            var place = signature.Places[i];
            values[i] = Read((byte*)stack + place.Index, place.Size);
        }

        var result = Run(callback, context, new ReadOnlySpan<long>(values, signature.Arguments.Length));

        context.Release();

        return result;
    }

    private static Callback Find(int shape, int index) =>
        Pools[shape]?[index] ?? Fail<Callback>("A C function called a callback that Ian's Forth never made.");

    private static CallContext Check(Callback callback) {
        if (callback.Removed && !callback.Forgotten) {
            return Fail<CallContext>($"A C function called a callback that {callback.Name} made for {Label(callback)}, which MARKER removed.", callback.State);
        }

        if (CallContext.Current is not { } context || !ReferenceEquals(context.State, callback.State)) {
            return Fail<CallContext>($"A C function called a callback that {callback.Name} made for {Label(callback)} on a thread that isn't in a call from Ian's Forth to C, so it can't run.", callback.State);
        }

        return context;
    }

    private static string Label(Callback callback) =>
        callback.Word.Label is { Length: > 0 } label ? label : "a word";

    private static long Read(byte* address, int size) => size switch {
        1 => *address,
        2 => *(ushort*)address,
        4 => *(uint*)address,
        _ => *(long*)address,
    };

    private static long Run(Callback callback, CallContext context, ReadOnlySpan<long> values) {
        var state = callback.State;
        var signature = callback.Signature;

        try {
            for (var i = 0; i < values.Length; i++) {
                if (Native.Push(state, signature.Arguments[i], values[i]) is Error error) {
                    context.Error ??= error;
                    return 0;
                }
            }

            if (callback.Word.Call(state) is Error failed) {
                context.Error ??= failed;
                return 0;
            }

            if (Native.Pop(state, signature.Result, out var result) is Error wrong) {
                context.Error ??= wrong;
                return 0;
            }

            return result;
        }
        catch (OutOfMemoryException) {
            context.Error ??= Errors.OutOfMemory().Within(callback.Word);
            return 0;
        }
        catch (Exception exception) {
            context.Error ??= new Error(Errors.Unsupported, $"Internal error: {exception.Message}");
            return 0;
        }
    }

    private static T Fail<T>(string message, State? state = null) where T : class {
        state?.Output.Flush();
        state?.FlushFiles();
        Console.Out.Flush();
        Console.Error.WriteLine(message);
        Environment.Exit(1);

        return null!;
    }
}

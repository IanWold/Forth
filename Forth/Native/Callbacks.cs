namespace Forth;

internal static unsafe partial class Callbacks {
    private static readonly Lock Gate = new();
    private static readonly Callback?[]?[] Pools = new Callback?[]?[32];
    private static readonly (string Message, TextWriter? Output, long Thrown)?[]?[] Ended = new (string, TextWriter?, long)?[]?[32];

    public static int PoolSize(int shape) =>
        Platform.Abi == Abi.Windows64 && shape >= 2 ? SmallPool : Pool;

    public static nint Make(Callback callback) {
        var signature = callback.Signature;
        var shape = signature.CallbackShape;

        lock (Gate) {
            var pool = Pools[shape] ??= new Callback?[PoolSize(shape)];
            var ended = Ended[shape] ??= new (string, TextWriter?, long)?[pool.Length];
            var index = Array.FindIndex(pool, made => made is { Removed: false } && ReferenceEquals(made.State, callback.State) && ReferenceEquals(made.Signature, signature) && ReferenceEquals(made.Word, callback.Word));

            if (index < 0) {
                index = Vacant(pool, ended);

                if (index < 0) {
                    return 0;
                }

                pool[index] = callback;
                ended[index] = null;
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

    public static void GiveBack(State state) {
        var output = state.Output.IsStandard ? state.Output.Writer : null;

        lock (Gate) {
            for (var shape = 0; shape < Pools.Length; shape++) {
                if (Pools[shape] is not { } pool) {
                    continue;
                }

                for (var index = 0; index < pool.Length; index++) {
                    if (pool[index] is { } callback && ReferenceEquals(callback.State, state)) {
                        Ended[shape]![index] = ($"A C function called a callback that {callback.Name} made for {Label(callback)} in an interpreter that has ended.", output, callback.Signature.Thrown);
                        pool[index] = null;
                    }
                }
            }
        }
    }

    private static int Vacant(Callback?[] pool, (string, TextWriter?, long)?[] ended) {
        var freed = -1;

        for (var index = 0; index < pool.Length; index++) {
            if (pool[index] is null && ended[index] is null) {
                return index;
            }

            if (freed < 0 && pool[index] is null or { Removed: true }) {
                freed = index;
            }
        }

        return freed;
    }

    private static long Enter(int shape, int index, long* ints, double* floats, long* stack) {
        if (Find(shape, index, out var thrown) is not { } callback) {
            return thrown;
        }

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
        if (Find(shape, index, out var thrown) is not { } callback) {
            return thrown;
        }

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

    private static Callback? Find(int shape, int index, out long thrown) {
        thrown = 0;

        if (Pools[shape]?[index] is { } callback) {
            return callback;
        }

        (string Message, TextWriter? Output, long Thrown)? ended;

        lock (Gate) {
            if (Pools[shape]?[index] is { } made) {
                return made;
            }

            ended = Ended[shape]?[index];
        }

        if (ended is not { } given) {
            return Fail<Callback>("A C function called a callback that Ian's Forth never made.");
        }

        if (CallContext.Current is not { } context) {
            given.Output?.Flush();
            return Fail<Callback>(given.Message);
        }

        context.Error ??= new Error(Errors.Forgotten, given.Message);
        thrown = given.Thrown;

        return null;
    }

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
        var depth = state.Stack.Count;
        var floats = state.Floats.Count;
        var returns = state.ReturnStack.Count;
        var loops = state.Loops.Count;
        var frame = state.LocalBase;
        var top = state.LocalTop;

        long Failed(Error error) {
            context.Error ??= error;

            state.Stack.Resize(depth);
            state.Floats.Resize(floats);
            state.ReturnStack.Resize(returns);

            state.Loops.Count = loops;
            state.LocalBase = frame;
            state.LocalTop = top;

            return signature.Thrown;
        }

        try {
            for (var i = 0; i < values.Length; i++) {
                if (Native.Push(state, signature.Arguments[i], values[i]) is Error error) {
                    return Failed(error);
                }
            }

            if (callback.Word.CallHeld(state) is Error failed) {
                return Failed(failed);
            }

            if (Native.Pop(state, signature.Result, out var result) is Error wrong) {
                return Failed(wrong);
            }

            return result;
        }
        catch (OutOfMemoryException) {
            return Failed(Errors.OutOfMemory().Within(callback.Word));
        }
        catch (Exception exception) {
            return Failed(new Error(Errors.Unsupported, $"Internal error: {exception.Message}"));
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

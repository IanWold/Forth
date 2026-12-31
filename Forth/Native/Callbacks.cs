namespace Forth;

internal static unsafe partial class Callbacks {
    private static readonly Lock Gate = new();
    private static readonly Callback?[]?[] Pools = new Callback?[]?[32];
    private static readonly Vacated?[]?[] Vacancies = new Vacated?[]?[32];

    public static int PoolSize(int shape) =>
        Platform.Abi == Abi.Windows64 && shape >= 2 ? SmallPool : Pool;

    public static nint Make(Callback callback) {
        var signature = callback.Signature;
        var shape = signature.CallbackShape;
        var state = callback.State;

        lock (Gate) {
            var pool = Pools[shape] ??= new Callback?[PoolSize(shape)];
            var vacancies = Vacancies[shape] ??= new Vacated?[pool.Length];

            if (Array.Find(pool, made => made is { Removed: false } && ReferenceEquals(made.State, state) && ReferenceEquals(made.Signature, signature) && ReferenceEquals(made.Word, callback.Word)) is { } same) {
                same.Made++;
                return same.Address;
            }

            var index = Vacant(pool, vacancies);

            if (index < 0) {
                return 0;
            }

            callback.Address = Platform.Abi switch {
                Abi.SystemV => SystemVEntry(shape, index),
                Abi.Windows64 => Windows64Entry(shape, index),
                Abi.X86 => Thunks.X86(shape, index, signature.CallStdcall ? signature.StackBytes : 0),
                _ => Arm64Entry(shape, index),
            };
            callback.Shape = shape;
            callback.Index = index;
            callback.Number = state.Native.Made++;
            callback.Made = 1;

            pool[index] = callback;
            vacancies[index] = null;
            state.Native.Callbacks.Add(callback);

            return callback.Address;
        }
    }

    public static Error? Free(State state, long address) {
        var output = Writer(state);

        lock (Gate) {
            if (state.Native.Callbacks.Find(made => made.Address == address) is not { } callback) {
                return Unfreed(state, address);
            }

            if (--callback.Made > 0) {
                return null;
            }

            Pools[callback.Shape]![callback.Index] = null;
            Vacancies[callback.Shape]![callback.Index] = new(callback.Address, $"A C function called a callback that {callback.Name} made for {Label(callback)} after FREE-CALLBACK freed it.", output, callback.Signature.Thrown, Reusable: true);
            
            state.Native.Callbacks.RemoveAll(made => ReferenceEquals(made, callback));

            return null;
        }
    }

    public static void Remove(State state, int since) {
        var output = Writer(state);

        lock (Gate) {
            foreach (var callback in state.Native.Callbacks) {
                if (callback.Number < since) {
                    continue;
                }

                callback.Removed = true;

                if (!callback.Forgotten) {
                    Pools[callback.Shape]![callback.Index] = null;
                    Vacancies[callback.Shape]![callback.Index] = new(callback.Address, GivenBack(callback), output, callback.Signature.Thrown, Reusable: false);
                }
            }

            state.Native.Callbacks.RemoveAll(callback => callback.Number >= since);
        }
    }

    public static void Retire(State state) {
        var output = Writer(state);

        lock (Gate) {
            for (var shape = 0; shape < Pools.Length; shape++) {
                if (Pools[shape] is not { } pool) {
                    continue;
                }

                for (var index = 0; index < pool.Length; index++) {
                    if (pool[index] is { } callback && ReferenceEquals(callback.State, state)) {
                        Vacancies[shape]![index] = new(callback.Address, $"A C function called a callback that {callback.Name} made for {Label(callback)} in an interpreter that has ended.", output, callback.Signature.Thrown, Reusable: false);
                        pool[index] = null;
                    }
                }
            }

            state.Native.Callbacks.Clear();
        }
    }

    private static Error Unfreed(State state, long address) {
        foreach (var pool in Pools) {
            if (pool?.FirstOrDefault(made => made?.Address == address) is not { } other) {
                continue;
            }

            return ReferenceEquals(other.State, state)
                ? new Error(Errors.InvalidAddress, "Requires a callback from C-CALLBACK, but this one was given back already.")
                : new Error(Errors.InvalidAddress, "Requires a callback that this interpreter made, not one from another interpreter.");
        }

        foreach (var vacancies in Vacancies) {
            if (vacancies?.FirstOrDefault(vacated => vacated?.Address == address) is { } vacated) {
                return vacated.Reusable
                    ? new Error(Errors.InvalidAddress, "Requires a callback from C-CALLBACK, but this one was freed already.")
                    : new Error(Errors.InvalidAddress, "Requires a callback from C-CALLBACK, but this one was given back already.");
            }
        }

        return new Error(Errors.InvalidAddress, $"Requires a callback from C-CALLBACK, not {address}.");
    }

    private static int Vacant(Callback?[] pool, Vacated?[] vacancies) {
        var freed = -1;

        for (var index = 0; index < pool.Length; index++) {
            if (pool[index] is not null) {
                continue;
            }

            if (vacancies[index] is null) {
                return index;
            }

            if (freed < 0 && vacancies[index] is { Reusable: true }) {
                freed = index;
            }
        }

        return freed;
    }

    private static TextWriter? Writer(State state) =>
        state.Output.IsStandard ? state.Output.Writer : null;

    private static string GivenBack(Callback callback) =>
        $"A C function called a callback that {callback.Name} made for {Label(callback)}, which MARKER gave back.";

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

        Vacated? vacated;

        lock (Gate) {
            if (Pools[shape]?[index] is { } made) {
                return made;
            }

            vacated = Vacancies[shape]?[index];
        }

        if (vacated is null) {
            return Fail<Callback>("A C function called a callback that Ian's Forth never made.");
        }

        if (CallContext.Current is not { } context) {
            vacated.Output?.Flush();
            return Fail<Callback>(vacated.Message);
        }

        context.Error ??= new Error(Errors.Forgotten, vacated.Message);
        thrown = vacated.Thrown;

        return null;
    }

    private static CallContext Check(Callback callback) {
        if (CallContext.Current is not { } context) {
            return Fail<CallContext>($"A C function called a callback that {callback.Name} made for {Label(callback)} on a thread that isn't in a call from Ian's Forth to C, so it can't run.", callback.State);
        }

        if (!ReferenceEquals(context.State, callback.State)) {
            return Fail<CallContext>($"A C function called a callback that {callback.Name} made for {Label(callback)} during another interpreter's call to C, so it can't run.", callback.State);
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
        var bigs = state.Bigs.Count;
        var returns = state.ReturnStack.Count;
        var loops = state.Loops.Count;
        var frame = state.LocalBase;
        var top = state.LocalTop;

        long Failed(Error error) {
            context.Error ??= error;

            state.Stack.Resize(depth);
            state.Floats.Resize(floats);
            state.Bigs.Resize(bigs);
            state.ReturnStack.Resize(returns);

            state.Loops.Count = loops;
            state.LocalBase = frame;
            state.LocalTop = top;

            return signature.Thrown;
        }

        if (callback.Removed && !callback.Forgotten) {
            return Failed(new Error(Errors.Forgotten, GivenBack(callback)));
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

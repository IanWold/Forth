namespace Forth;

internal class Signature {
    public const int MostSlots = 32;
    public const int MostCallbackBytes = Callbacks.Slots * 8;
    public const int MostX86CallbackBytes = Callbacks.X86Slots * 4;

    private static readonly int[] BucketSizes = [0, 8, MostSlots];

    private bool stdcall;

    public Signature(IReadOnlyList<CType> arguments, CType result, int variadic) {
        Arguments = [.. arguments];
        Result = result;
        Variadic = variadic;
        Places = new Placement[arguments.Count];

        foreach (var argument in arguments) {
            Takes += argument.Cells;
            FloatsTaken += argument.IsFloat ? 1 : 0;

            if (argument.Out) {
                if (argument.Kind is CKind.Float or CKind.Double) {
                    FloatsLeft++;
                }
                else {
                    Leaves++;
                }
            }
        }

        Leaves += result.ResultCells;
        FloatsLeft += result.ResultFloats;
        Plan();
    }

    public CType[] Arguments { get; }
    public CType Result { get; }
    public int Variadic { get; }
    public int Takes { get; }
    public int FloatsTaken { get; }
    public int Leaves { get; }
    public int FloatsLeft { get; }
    public Placement[] Places { get; }
    public int StackBytes { get; private set; }
    public int Mask { get; private set; }
    public int Bucket { get; private set; }
    public int Slots { get; private set; }
    public ReturnKind Returns { get; private set; }
    public bool Thunked { get; private set; }
    public long Thrown { get; set; }

    public bool Stdcall {
        get => stdcall;
        set {
            stdcall = value;
            Plan();
        }
    }

    public bool CallStdcall => stdcall && Platform.Abi == Abi.X86 && Variadic < 0;

    public bool Fits => Slots <= MostSlots;

    public bool FitsCallback => Platform.Abi == Abi.X86 ? StackBytes <= MostX86CallbackBytes : StackBytes <= MostCallbackBytes;

    public int CallbackShape => Platform.Abi switch {
        Abi.Windows64 => Mask * 2 + (Returns == ReturnKind.Float ? 1 : 0),
        Abi.X86 => Returns switch { ReturnKind.Int => 0, ReturnKind.Long => 1, _ => 2 },
        _ => Returns == ReturnKind.Float ? 1 : 0,
    };

    public CType Passed(int index) {
        var argument = Arguments[index];

        if (Variadic < 0 || index < Variadic || argument.Out) {
            return argument;
        }

        return argument.Kind switch {
            CKind.Float => argument with { Kind = CKind.Double },
            CKind.Int8 or CKind.Int16 or CKind.Bool => argument with { Kind = CKind.Int32 },
            CKind.UInt8 or CKind.UInt16 => argument with { Kind = CKind.UInt32 },
            _ => argument,
        };
    }

    public string Comment(bool pointer = false) {
        var taken = new List<string>();
        var left = new List<string>();
        var floatsTaken = new List<string>();
        var floatsLeft = new List<string>();

        foreach (var argument in Arguments) {
            if (argument.Out) {
                (argument.Kind is CKind.Float or CKind.Double ? floatsLeft : left).Add(argument.Item);
            }
            else if (argument.IsFloat) {
                floatsTaken.Add("r");
            }
            else if (argument.Cells > 0) {
                taken.Add(argument.Item);
            }
        }

        if (pointer) {
            taken.Add("a");
        }

        if (Result.ResultFloats > 0) {
            floatsLeft.Add("r");
        }
        else if (Result.ResultCells > 0) {
            left.Add(Result.Item);
        }

        var comment = $"( {Join(taken)}-- {Join(left)})";

        return floatsTaken.Count + floatsLeft.Count > 0 ? $"{comment} ( F: {Join(floatsTaken)}-- {Join(floatsLeft)})" : comment;

        static string Join(List<string> items) =>
            items.Count == 0 ? "" : $"{string.Join(' ', items)} ";
    }

    private void Plan() {
        var abi = Platform.Abi;
        var variadic = Variadic >= 0;
        var ints = 0;
        var floats = 0;
        var offset = 0;

        Mask = 0;

        for (var i = 0; i < Arguments.Length; i++) {
            var argument = Passed(i);
            var spread = variadic && i >= Variadic;
            var isFloat = argument.IsFloat;
            var size = argument.Size;

            Places[i] = abi switch {
                Abi.SystemV => isFloat && floats < 8 ? new(Place.Float, floats++, size)
                    : !isFloat && ints < 6 ? new(Place.Int, ints++, size)
                    : Stack(ref offset, 8, 8),
                Abi.Arm64 => Arm64(),
                Abi.WindowsArm64 when variadic => ints < 8 ? new(Place.Int, ints++, size) : Stack(ref offset, 8, 8),
                Abi.WindowsArm64 => Arm64(),
                Abi.Apple when spread => Stack(ref offset, 8, 8),
                Abi.Apple => isFloat && floats < 8 ? new(Place.Float, floats++, size)
                    : !isFloat && ints < 8 ? new(Place.Int, ints++, size)
                    : Stack(ref offset, size, size),
                Abi.Windows64 when i < 4 => Windows(i, isFloat && !spread),
                Abi.Windows64 => Stack(ref offset, 8, 8),
                _ => Stack(ref offset, size <= 4 ? 4 : 8, 4),
            };

            Placement Arm64() =>
                isFloat && floats < 8 ? new(Place.Float, floats++, size)
                : !isFloat && ints < 8 ? new(Place.Int, ints++, size)
                : Stack(ref offset, 8, 8);
        }

        StackBytes = offset;
        Thunked = abi == Abi.SystemV && variadic;
        Returns = Result.Kind is CKind.Float or CKind.Double ? ReturnKind.Float
            : abi == Abi.X86 && Result.Kind is CKind.Int64 or CKind.UInt64 ? ReturnKind.Long
            : ReturnKind.Int;

        if (abi == Abi.X86) {
            Slots = offset / 4;
            Bucket = CallStdcall ? Slots : BucketOf(Slots);
            return;
        }

        Slots = (offset + 7) / 8 + (Thunked ? 1 : 0);
        Bucket = BucketOf(Slots);
    }

    public int BucketSize => BucketSizes[Bucket];

    private Placement Windows(int position, bool isFloat) {
        if (isFloat) {
            Mask |= 1 << position;
        }

        return new(isFloat ? Place.Float : Place.Int, position, 8);
    }

    private static Placement Stack(ref int offset, int size, int alignment) {
        offset = (offset + alignment - 1) / alignment * alignment;

        var placement = new Placement(Place.Stack, offset, size);
        offset += size;

        return placement;
    }

    private static int BucketOf(int slots) =>
        slots == 0 ? 0 : slots <= BucketSizes[1] ? 1 : 2;
}

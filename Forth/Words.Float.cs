namespace Forth;

public static partial class Words {
    private static Dictionary<string, Word> FloatWords() => new(StringComparer.OrdinalIgnoreCase) {
        // Float stack
        ["FDROP"] = RequireFloats((f, _) => { }),
        ["FDUP"] = RequireFloats((f, r) => f.Push(r, r)),
        ["FSWAP"] = RequireFloats((f, b, a) => f.Push(b, a)),
        ["FOVER"] = RequireFloats((f, b, a) => f.Push(a, b, a)),
        ["FROT"] = RequireFloats((f, c, b, a) => f.Push(b, c, a)),
        ["FDEPTH"] = new(state => {
            state.Stack.Push(state.Floats.Count);
            return Result.Ok;
        }),

        // Float output
        ["F."] = TakeFloat((state, r) => state.Output.Write($"{Number.FormatFixed(r, state.Precision)} ")),
        ["FS."] = TakeFloat((state, r) => state.Output.Write($"{Number.FormatScientific(r, state.Precision, engineering: false)} ")),
        ["FE."] = TakeFloat((state, r) => state.Output.Write($"{Number.FormatScientific(r, state.Precision, engineering: true)} ")),

        ["PRECISION"] = new(state => {
            state.Stack.Push(state.Precision);
            return Result.Ok;
        }),

        ["SET-PRECISION"] = Take((state, n) => {
            if (n is < 1 or > 17) {
                return Errors.Argument("Requires a precision from 1 to 17.");
            }

            state.Precision = (int)n;
            return Result.Ok;
        }),

        ["REPRESENT"] = new(state => {
            if (state.Floats.Count < 1) {
                return Errors.FloatsUnderflow(1);
            }

            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            if (!TryPopRegion(state, out var address, out var length)) {
                return Errors.Range();
            }

            var r = state.Floats.Pop();
            var (digits, exponent) = Number.Represent(r, length);
            TryPlace(state, address, length, digits, out _);
            state.Stack.Push(exponent, Flag(double.IsNegative(r)), Flag(double.IsFinite(r)));
            return Result.Ok;
        }),

        [">FLOAT"] = Text((state, text) => {
            if (Number.TryConvertFloat(text, out var r)) {
                state.Floats.Push(r);
                state.Stack.Push(Flag(true));
            }
            else {
                state.Stack.Push(Flag(false));
            }

            return Result.Ok;
        }),

        // Constants
        ["PI"] = FloatConstant(Math.PI),
        ["E"] = FloatConstant(Math.E),

        // Floating point
        ["F+"] = FloatOperator((a, b) => a + b),
        ["F-"] = FloatOperator((a, b) => a - b),
        ["F*"] = FloatOperator((a, b) => a * b),
        ["F/"] = FloatOperator((a, b) => a / b),
        ["FNEGATE"] = FloatOperator(a => -a),
        ["FABS"] = FloatOperator(Math.Abs),
        ["FMIN"] = FloatOperator(Math.Min),
        ["FMAX"] = FloatOperator(Math.Max),

        ["F0="] = FloatPredicate(a => a == 0),
        ["F0<"] = FloatPredicate(a => a < 0),
        ["F<"] = FloatPredicate((a, b) => a < b),
        ["F>"] = FloatPredicate((a, b) => a > b),
        ["F<="] = FloatPredicate((a, b) => a <= b),
        ["F>="] = FloatPredicate((a, b) => a >= b),
        ["F="] = FloatPredicate((a, b) => a == b),
        ["F<>"] = FloatPredicate((a, b) => a != b),
        ["F0>"] = FloatPredicate(a => a > 0),
        ["F0<="] = FloatPredicate(a => a <= 0),
        ["F0>="] = FloatPredicate(a => a >= 0),
        ["F0<>"] = FloatPredicate(a => a != 0),

        ["F~"] = new(state => {
            var f = state.Floats;
            if (f.Count < 3) {
                return Errors.FloatsUnderflow(3);
            }

            var tolerance = f.Pop();
            var b = f.Pop();
            var a = f.Pop();
            var equal = tolerance switch {
                > 0 => Math.Abs(a - b) < tolerance,
                0 => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b),
                _ => Math.Abs(a - b) < -tolerance * (Math.Abs(a) + Math.Abs(b)),
            };

            state.Stack.Push(Flag(equal));
            return Result.Ok;
        }),

        ["S>F"] = Take((state, n) => state.Floats.Push(n)),
        ["D>F"] = new(state => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            var high = state.Stack.Pop();
            state.Floats.Push((double)Signed(state.Stack.Pop(), high));
            return Result.Ok;
        }),

        ["F>S"] = TakeFloat((state, r) => {
            if (!(r >= long.MinValue && r < -(double)long.MinValue)) {
                return new Error(Errors.OutOfRange, "Requires a value in the range of a cell.");
            }

            state.Stack.Push((long)r);
            return Result.Ok;
        }),

        ["F>D"] = TakeFloat((state, r) => {
            if (!(r >= (double)Int128.MinValue && r < -(double)Int128.MinValue)) {
                return new Error(Errors.OutOfRange, "Requires a value in the range of a double cell.");
            }

            PushDoubleCell(state.Stack, (Int128)r);
            return Result.Ok;
        }),

        // Math
        ["FSQRT"] = FloatOperator(Math.Sqrt),
        ["F**"] = FloatOperator(Math.Pow),
        ["HYPOT"] = FloatOperator(double.Hypot),
        ["FSIN"] = FloatOperator(Math.Sin),
        ["FCOS"] = FloatOperator(Math.Cos),
        ["FTAN"] = FloatOperator(Math.Tan),
        ["FSINCOS"] = RequireFloats((f, a) => f.Push(Math.Sin(a), Math.Cos(a))),
        ["FASIN"] = FloatOperator(Math.Asin),
        ["FACOS"] = FloatOperator(Math.Acos),
        ["FATAN"] = FloatOperator(Math.Atan),
        ["FATAN2"] = FloatOperator(Math.Atan2),
        ["FSINH"] = FloatOperator(Math.Sinh),
        ["FCOSH"] = FloatOperator(Math.Cosh),
        ["FTANH"] = FloatOperator(Math.Tanh),
        ["FASINH"] = FloatOperator(Math.Asinh),
        ["FACOSH"] = FloatOperator(Math.Acosh),
        ["FATANH"] = FloatOperator(Math.Atanh),
        ["FLOOR"] = FloatOperator(Math.Floor),
        ["CEIL"] = FloatOperator(Math.Ceiling),
        ["FROUND"] = FloatOperator(a => Math.Round(a)),
        ["FTRUNC"] = FloatOperator(Math.Truncate),
        ["SIGNUM"] = FloatOperator(a => double.IsNaN(a) ? double.NaN : Math.Sign(a)),
        ["FEXP"] = FloatOperator(Math.Exp),
        ["FEXPM1"] = FloatOperator(a => Math.Abs(a) < 1e-5 ? a + a * a / 2 + a * a * a / 6 : Math.Exp(a) - 1),
        ["FALOG"] = FloatOperator(a => Math.Pow(10, a)),
        ["FLN"] = FloatOperator(a => Math.Log(a)),
        ["FLNP1"] = FloatOperator(a => Math.Abs(a) < 1e-5 ? a - a * a / 2 + a * a * a / 3 : Math.Log(1 + a)),
        ["FLOG"] = FloatOperator(Math.Log10),

        // Float memory
        ["F@"] = Address((state, address) => state.Floats.Push(BitConverter.Int64BitsToDouble(state.Memory[address]))),
        ["F!"] = FloatStore(r => BitConverter.DoubleToInt64Bits(r)),
        ["DF@"] = Address((state, address) => state.Floats.Push(BitConverter.Int64BitsToDouble(state.Memory[address]))),
        ["DF!"] = FloatStore(r => BitConverter.DoubleToInt64Bits(r)),
        ["SF@"] = Address((state, address) => state.Floats.Push(BitConverter.Int32BitsToSingle((int)state.Memory[address]))),
        ["SF!"] = FloatStore(r => (uint)BitConverter.SingleToInt32Bits((float)r)),

        ["FLOATS"] = Operator(a => a),
        ["FLOAT+"] = Operator(a => a + 1),
        ["DFLOATS"] = Operator(a => a),
        ["DFLOAT+"] = Operator(a => a + 1),
        ["SFLOATS"] = Operator(a => a),
        ["SFLOAT+"] = Operator(a => a + 1),
        ["FALIGN"] = new(_ => Result.Ok),
        ["FALIGNED"] = Operator(a => a),
        ["DFALIGN"] = new(_ => Result.Ok),
        ["DFALIGNED"] = Operator(a => a),
        ["SFALIGN"] = new(_ => Result.Ok),
        ["SFALIGNED"] = Operator(a => a),

        // Float definitions
        ["FVARIABLE"] = Defining((state, name) => {
            state.Define(name, new Created(state.Memory.Here) { Source = $"FVARIABLE {name}" });
            state.Memory.Add(0);
        }),

        ["FCONSTANT"] = Defining((state, name) => {
            if (state.Floats.Count < 1) {
                return Errors.FloatsUnderflow(1);
            }

            var value = state.Floats.Pop();
            state.Define(name, FloatConstant(value) with { Source = $"{Number.FormatScientific(value, 17, engineering: false)} FCONSTANT {name}" });
            return Result.Ok;
        }),

        ["FVALUE"] = Defining((state, name) => {
            if (state.Floats.Count < 1) {
                return Errors.FloatsUnderflow(1);
            }

            state.Define(name, new FloatValue(state.Memory.Here) { Source = $"FVALUE {name}" });
            state.Memory.Add(BitConverter.DoubleToInt64Bits(state.Floats.Pop()));
            return Result.Ok;
        }),

        ["FLITERAL"] = Compiling(state => {
            if (state.Floats.Count < 1) {
                return Errors.FloatsUnderflow(1);
            }

            state.Compile(FloatLiteral(state.Floats.Pop()));
            return Result.Ok;
        }),
    };

    private static Word FloatStore(Func<double, long> encode) => Address((state, address) => {
        if (state.Floats.Count < 1) {
            return Errors.FloatsUnderflow(1);
        }

        state.Memory[address] = encode(state.Floats.Pop());
        return Result.Ok;
    });
}

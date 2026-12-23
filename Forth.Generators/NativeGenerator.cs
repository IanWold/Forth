using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Forth.Generators;

[Generator]
public class NativeGenerator : IIncrementalGenerator {
    public const int Pool = 16;
    public const int SmallPool = 4;
    public const int CallbackSlots = 16;
    public const int X86CallbackSlots = 31;
    public const int MostSlots = 32;

    private static readonly int[] Buckets = [0, 8, MostSlots];

    public void Initialize(IncrementalGeneratorInitializationContext context) =>
        context.RegisterPostInitializationOutput(output => {
            output.AddSource("Calls.g.cs", Calls());
            output.AddSource("Entries.g.cs", Entries());
        });

    private static string Calls() {
        var text = new StringBuilder();

        text.AppendLine("namespace Forth;");
        text.AppendLine();
        text.AppendLine("internal static unsafe partial class Calls {");

        foreach (var (name, registers) in new[] { ("SystemV", 6), ("Arm64", 8) }) {
            foreach (var result in new[] { "long", "double" }) {
                var method = result == "long" ? name : $"{name}Float";

                text.AppendLine($"    public static {result} {method}(nint function, long* ints, double* floats, long* stack, int bucket) => bucket switch {{");

                for (var b = 0; b < Buckets.Length; b++) {
                    var types = Repeat("long", registers).Concat(Repeat("double", 8)).Concat(Repeat("long", Buckets[b]));
                    var values = Values("ints", registers).Concat(Values("floats", 8)).Concat(Values("stack", Buckets[b]));

                    text.AppendLine($"        {(b == Buckets.Length - 1 ? "_" : b.ToString())} => ((delegate* unmanaged[Cdecl]<{string.Join(", ", types)}, {result}>)function)({string.Join(", ", values)}),");
                }

                text.AppendLine("    };");
                text.AppendLine();
            }
        }

        foreach (var result in new[] { "long", "double" }) {
            var method = result == "long" ? "Windows64" : "Windows64Float";

            text.AppendLine($"    public static {result} {method}(nint function, int mask, long* registers, long* stack, int bucket) => (mask, bucket) switch {{");

            for (var mask = 0; mask < 16; mask++) {
                for (var b = 0; b < Buckets.Length; b++) {
                    var types = Enumerable.Range(0, 4).Select(p => (mask >> p & 1) != 0 ? "double" : "long").Concat(Repeat("long", Buckets[b]));
                    var values = Enumerable.Range(0, 4).Select(p => (mask >> p & 1) != 0 ? $"global::System.BitConverter.Int64BitsToDouble(registers[{p}])" : $"registers[{p}]").Concat(Values("stack", Buckets[b]));
                    var pattern = b == Buckets.Length - 1 ? $"({mask}, _)" : $"({mask}, {b})";
                    
                    text.AppendLine($"        {pattern} => ((delegate* unmanaged[Cdecl]<{string.Join(", ", types)}, {result}>)function)({string.Join(", ", values)}),");
                }
            }

            text.AppendLine("        _ => throw new global::System.ArgumentOutOfRangeException(nameof(mask)),");
            text.AppendLine("    };");
            text.AppendLine();
        }

        foreach (var result in new[] { "int", "long", "double" }) {
            var suffix = result switch { "int" => "", "long" => "Long", _ => "Float" };

            text.AppendLine($"    public static {result} X86{suffix}(nint function, int* stack, int bucket) => bucket switch {{");

            for (var b = 0; b < Buckets.Length; b++) {
                text.AppendLine($"        {(b == Buckets.Length - 1 ? "_" : b.ToString())} => ((delegate* unmanaged[Cdecl]<{Types("int", Buckets[b], result)}>)function)({string.Join(", ", Values("stack", Buckets[b]))}),");
            }

            text.AppendLine("    };");
            text.AppendLine();
            text.AppendLine($"    public static {result} X86Stdcall{suffix}(nint function, int* stack, int count) => count switch {{");

            for (var count = 0; count <= MostSlots; count++) {
                text.AppendLine($"        {(count == MostSlots ? "_" : count.ToString())} => ((delegate* unmanaged[Stdcall]<{Types("int", count, result)}>)function)({string.Join(", ", Values("stack", count))}),");
            }

            text.AppendLine("    };");
            text.AppendLine();
        }

        text.AppendLine("}");

        return text.ToString();
    }

    private static string Entries() {
        var text = new StringBuilder();
        var addresses = new List<string>();

        text.AppendLine("using System.Runtime.CompilerServices;");
        text.AppendLine("using System.Runtime.InteropServices;");
        text.AppendLine();
        text.AppendLine("namespace Forth;");
        text.AppendLine();
        text.AppendLine("internal static unsafe partial class Callbacks {");
        text.AppendLine($"    public const int Pool = {Pool};");
        text.AppendLine($"    public const int SmallPool = {SmallPool};");
        text.AppendLine($"    public const int Slots = {CallbackSlots};");
        text.AppendLine($"    public const int X86Slots = {X86CallbackSlots};");
        text.AppendLine();

        foreach (var (name, registers) in new[] { ("SystemV", 6), ("Arm64", 8) }) {
            var cases = new List<string>();

            for (var shape = 0; shape < 2; shape++) {
                var result = shape == 0 ? "long" : "double";

                for (var index = 0; index < Pool; index++) {
                    var method = $"{name}{shape}_{index}";
                    var parameters = Parameters("long", "i", registers).Concat(Parameters("double", "f", 8)).Concat(Parameters("long", "s", CallbackSlots));

                    text.AppendLine("    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]");
                    text.AppendLine($"    private static {result} {method}({string.Join(", ", parameters)}) {{");
                    text.AppendLine($"        var ints = stackalloc long[] {{ {string.Join(", ", Names("i", registers))} }};");
                    text.AppendLine($"        var floats = stackalloc double[] {{ {string.Join(", ", Names("f", 8))} }};");
                    text.AppendLine($"        var stack = stackalloc long[] {{ {string.Join(", ", Names("s", CallbackSlots))} }};");
                    text.AppendLine(result == "long"
                        ? $"        return Enter({shape}, {index}, ints, floats, stack);"
                        : $"        return global::System.BitConverter.Int64BitsToDouble(Enter({shape}, {index}, ints, floats, stack));");
                    text.AppendLine("    }");
                    text.AppendLine();

                    cases.Add($"({shape}, {index}) => (nint)(delegate* unmanaged[Cdecl]<{Types(registers, 8, CallbackSlots, result)}>)&{method},");
                }
            }

            addresses.Add($"    public static nint {name}Entry(int shape, int index) => (shape, index) switch {{");
            addresses.AddRange(cases.Select(line => $"        {line}"));
            addresses.Add("        _ => 0,");
            addresses.Add("    };");
            addresses.Add("");
        }

        var windows = new List<string>();

        for (var mask = 0; mask < 16; mask++) {
            for (var kind = 0; kind < 2; kind++) {
                var shape = mask * 2 + kind;
                var result = kind == 0 ? "long" : "double";
                var count = mask == 0 ? Pool : SmallPool;

                for (var index = 0; index < count; index++) {
                    var method = $"Windows64{shape}_{index}";
                    var registerTypes = Enumerable.Range(0, 4).Select(p => (mask >> p & 1) != 0 ? "double" : "long").ToList();
                    var parameters = registerTypes.Select((type, p) => $"{type} r{p}").Concat(Parameters("long", "s", CallbackSlots));
                    var registers = registerTypes.Select((type, p) => type == "double" ? $"global::System.BitConverter.DoubleToInt64Bits(r{p})" : $"r{p}");

                    text.AppendLine("    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]");
                    text.AppendLine($"    private static {result} {method}({string.Join(", ", parameters)}) {{");
                    text.AppendLine($"        var registers = stackalloc long[] {{ {string.Join(", ", registers)} }};");
                    text.AppendLine($"        var stack = stackalloc long[] {{ {string.Join(", ", Names("s", CallbackSlots))} }};");
                    text.AppendLine(result == "long"
                        ? $"        return Enter({shape}, {index}, registers, null, stack);"
                        : $"        return global::System.BitConverter.Int64BitsToDouble(Enter({shape}, {index}, registers, null, stack));");
                    text.AppendLine("    }");
                    text.AppendLine();

                    windows.Add($"({shape}, {index}) => (nint)(delegate* unmanaged[Cdecl]<{string.Join(", ", registerTypes.Concat(Repeat("long", CallbackSlots)))}, {result}>)&{method},");
                }
            }
        }

        addresses.Add("    public static nint Windows64Entry(int shape, int index) => (shape, index) switch {");
        addresses.AddRange(windows.Select(line => $"        {line}"));
        addresses.Add("        _ => 0,");
        addresses.Add("    };");
        addresses.Add("");

        var x86 = new List<string>();

        foreach (var (shape, result) in new[] { (0, "int"), (1, "long"), (2, "double") }) {
            for (var index = 0; index < Pool; index++) {
                var method = $"X86{shape}_{index}";
                var parameters = new[] { "int back" }.Concat(Parameters("int", "s", X86CallbackSlots));

                text.AppendLine("    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]");
                text.AppendLine($"    private static {result} {method}({string.Join(", ", parameters)}) {{");
                text.AppendLine($"        var stack = stackalloc int[] {{ {string.Join(", ", Names("s", X86CallbackSlots))} }};");
                text.AppendLine(result switch {
                    "int" => $"        return (int)EnterX86({shape}, {index}, stack);",
                    "long" => $"        return EnterX86({shape}, {index}, stack);",
                    _ => $"        return global::System.BitConverter.Int64BitsToDouble(EnterX86({shape}, {index}, stack));",
                });
                text.AppendLine("    }");
                text.AppendLine();
                
                x86.Add($"({shape}, {index}) => (nint)(delegate* unmanaged[Cdecl]<{Types("int", X86CallbackSlots + 1, result)}>)&{method},");
            }
        }

        addresses.Add("    public static nint X86Entry(int shape, int index) => (shape, index) switch {");
        addresses.AddRange(x86.Select(line => $"        {line}"));
        addresses.Add("        _ => 0,");
        addresses.Add("    };");

        foreach (var line in addresses) {
            text.AppendLine(line);
        }

        text.AppendLine("}");

        return text.ToString();
    }

    private static IEnumerable<string> Repeat(string type, int count) =>
        Enumerable.Repeat(type, count);

    private static IEnumerable<string> Values(string array, int count) =>
        Enumerable.Range(0, count).Select(i => $"{array}[{i}]");

    private static IEnumerable<string> Names(string prefix, int count) =>
        Enumerable.Range(0, count).Select(i => $"{prefix}{i}");

    private static IEnumerable<string> Parameters(string type, string prefix, int count) =>
        Enumerable.Range(0, count).Select(i => $"{type} {prefix}{i}");

    private static string Types(string type, int count, string result) =>
        string.Join(", ", Repeat(type, count).Append(result));

    private static string Types(int registers, int floats, int stack, string result) =>
        string.Join(", ", Repeat("long", registers).Concat(Repeat("double", floats)).Concat(Repeat("long", stack)).Append(result));
}

namespace Forth;

public static class Checker {
    public static Effect EffectOf(Word word) => word.Effect ??= word switch {
        Value or Created => Effect.Push,
        DoubleValue => Effect.PushPair,
        FloatValue => Effect.PushFloat,
        Deferred => Effect.Unknown,
        { Description.Length: 0 } => Effect.Unknown,
        { Name: "ABORT" or "QUIT" or "BYE" or "(BYE)" } => Effect.Ends,
        { Name: "THROW" } => Effect.Throws,
        { Description: var description } => Parse(description.IndexOf('\n') is var end and >= 0 ? description.AsSpan(0, end) : description) ?? Effect.Unknown,
    };

    public static void Note(State state, ReadOnlySpan<char> text) {
        if (!state.IsCompiling || state.Compiler.Definition is not { Here: 0 } definition || text.IndexOf("--") < 0) {
            return;
        }

        var start = definition.Locate(state.Source, state.TokenStart);
        var end = definition.Locate(state.Source, state.Tokens.End + 1);

        if (start < 0 || end < start) {
            return;
        }

        if (definition.CommentStart < 0) {
            definition.CommentStart = start;
        }

        definition.CommentEnd = end;
    }

    public static void Check(State state, Definition definition, Body body) {
        var word = definition.Word;
        var comment = definition.CommentStart < 0 ? []
            : definition.Enclosing is null && word.Source is { } source && definition.CommentEnd <= source.Length ? source.AsSpan(definition.CommentStart..definition.CommentEnd)
            : definition.Text.ToString(definition.CommentStart, definition.CommentEnd - definition.CommentStart).AsSpan();
        Effect? declared = null;

        if (!comment.IsEmpty) {
            if (!state.Compiler.Declarations.TryGetValue(comment, out var parsed)) {
                parsed = Parse(comment) ?? Effect.Unknown;
                state.Compiler.Declarations.TryAdd(comment, parsed);
            }

            declared = parsed == Effect.Unknown ? null : parsed;
        }

        word.Effect = declared ?? Effect.Unknown;

        var inferred = Infer(body.Code, 0);

        if (definition.Does is { } entry) {
            definition.Made = entry < 0 ? Effect.Unknown : Effect.Push.Then(Infer(body.Code, entry));
        }

        if (declared is null || !inferred.Known || declared.Otherwise is not null) {
            word.Effect = declared ?? inferred;
            word.Verdict = comment.IsEmpty ? Verdict.Uncommented : Verdict.Unchecked;
            return;
        }

        word.Verdict = Verdict.Agreed;

        if (!declared.Floats && (inferred.FloatsTaken > 0 || inferred.FloatsLeft > 0) && Problem(declared.Takes, declared.Leaves, inferred.Takes + inferred.FloatsTaken, inferred.Leaves + inferred.FloatsLeft, "") is null) {
            word.Effect = inferred;
            return;
        }

        var cells = Problem(declared.Takes, declared.Leaves, inferred.Takes, inferred.Leaves, "");
        var reals = Problem(declared.FloatsTaken, declared.FloatsLeft, inferred.FloatsTaken, inferred.FloatsLeft, " on the floating-point stack");

        if (cells is null && reals is null) {
            return;
        }

        var label = definition.Enclosing is null ? Name(word) : $"The quotation in {Name(definition.Owner)}";

        var (warning, sentence) = (cells, reals) switch {
            ({ } data, { } floats) => ($"{data.Warning}, and {floats.Warning}", $"{data.Sentence}, and says {floats.Sentence}"),
            ({ } data, null) => data,
            (null, { } floats) => floats,
            _ => ("", ""),
        };

        word.Verdict = new(VerdictKind.Disagreed, $"Its stack comment says {sentence}.");
        state.Warn($"{label} says {string.Join(' ', comment.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))} but {warning}.", "stack-comment", definition.Owner.Line, definition.Column);

        static string Name(Word word) =>
            word.Name.Length > 0 ? word.Name : ":NONAME";

        static (string Warning, string Sentence)? Problem(int saysTakes, int saysLeaves, int takes, int leaves, string where) {
            if (takes > saysTakes) {
                return (
                    $"takes {Items(takes)} and leaves {Count(leaves)}{where}",
                    leaves == saysLeaves
                        ? $"it takes {Items(saysTakes)}{where}, but its code takes {Count(takes)}"
                        : $"it takes {Items(saysTakes)} and leaves {Count(saysLeaves)}{where}, but its code takes {Count(takes)} and leaves {Count(leaves)}"
                );
            }

            var left = saysTakes - takes + leaves;

            return left == saysLeaves ? null : ($"leaves {Items(left)}{where}", $"it leaves {Items(saysLeaves)}{where}, but its code leaves {Count(left)}");
        }

        static string Items(int count) => count switch {
            0 => "no items",
            1 => "1 item",
            _ => $"{count} items",
        };

        static string Count(int count) =>
            count == 0 ? "none" : $"{count}";
    }

    public static Effect Infer(Word[] code, int start) {
        var length = code.Length;
        Span<int> depths = length < 64 ? stackalloc int[2 * (length + 1)] : new int[2 * (length + 1)];
        var depth = 0;
        var floats = 0;
        var lowest = 0;
        var lowestFloats = 0;
        var reachable = true;
        var failed = int.MinValue;
        var failedFloats = 0;

        depths.Fill(int.MinValue);

        for (var i = start; i <= length; i++) {
            var landed = depths[2 * i] != int.MinValue;

            if (landed) {
                if (reachable && (depths[2 * i] != depth || depths[2 * i + 1] != floats)) {
                    return Effect.Unknown;
                }

                depth = depths[2 * i];
                floats = depths[2 * i + 1];
                reachable = true;
            }
            else if (reachable) {
                depths[2 * i] = depth;
                depths[2 * i + 1] = floats;
            }

            if (!reachable || i == length) {
                continue;
            }

            var word = code[i];
            var effect = word.Immediate ? Effect.Unknown : word.Effect ?? EffectOf(word);

            if (effect == Effect.Jump) {
                var branch = (Branch)word;
                depth -= branch.Kind switch {
                    Jump.Unless or Jump.PlusLoop => 1,
                    Jump.Of or Jump.QuestionDo => 2,
                    _ => 0,
                };
                lowest = Math.Min(lowest, depth);

                var target = branch.Target;
                var jumped = branch.Kind == Jump.Of ? depth + 1 : depth;
                var jumpedFloats = floats;

                if (failed != int.MinValue) {
                    jumped = failed - 1;
                    jumpedFloats = failedFloats;
                    failed = int.MinValue;
                    lowest = Math.Min(lowest, jumped);
                }

                if (depths[2 * target] == int.MinValue) {
                    if (target <= i) {
                        return Effect.Unknown;
                    }

                    depths[2 * target] = jumped;
                    depths[2 * target + 1] = jumpedFloats;
                }
                else if (depths[2 * target] != jumped || depths[2 * target + 1] != jumpedFloats) {
                    return Effect.Unknown;
                }

                reachable = branch.Kind is not (Jump.Always or Jump.Leave);
                continue;
            }

            if (effect == Effect.Unknown) {
                return Effect.Unknown;
            }

            if (effect == Effect.Ends || effect == Effect.Throws && i > start && !landed && code[i - 1].Effect == Effect.Nonzero) {
                reachable = false;
                continue;
            }

            if (effect.Otherwise is { } otherwise) {
                if (i + 1 == length || code[i + 1] is not Branch { Kind: Jump.Unless } || depths[2 * (i + 1)] != int.MinValue) {
                    return Effect.Unknown;
                }

                failed = depth - otherwise.Takes + otherwise.Leaves;
                failedFloats = floats - otherwise.FloatsTaken + otherwise.FloatsLeft;
            }

            depth -= effect.Takes;
            floats -= effect.FloatsTaken;
            lowest = Math.Min(lowest, depth);
            lowestFloats = Math.Min(lowestFloats, floats);
            depth += effect.Leaves;
            floats += effect.FloatsLeft;
        }

        return reachable ? new(-lowest, depth - lowest, -lowestFloats, floats - lowestFloats) : Effect.Ends;
    }

    public static Effect? Parse(ReadOnlySpan<char> text) {
        const int Most = 8;
        Span<int> takes = stackalloc int[2];
        Span<int> leaves = stackalloc int[2 * Most];
        Span<int> alternatives = [1, 1];
        Span<bool> zero = stackalloc bool[Most];
        Span<int> groupTakes = stackalloc int[2];
        Span<int> groupLeaves = stackalloc int[2 * Most];
        Span<bool> groupZero = stackalloc bool[Most];
        var declared = 0;

        while (text.IndexOf('(') is var start and >= 0) {
            text = text[(start + 1)..];

            var end = text.IndexOf(')');
            if (end < 0) {
                break;
            }

            var group = text[..end];
            text = text[(end + 1)..];

            var dashes = 0;
            var scan = group;

            while (Token(ref scan) is { IsEmpty: false } token) {
                dashes += token is "--" ? 1 : 0;
            }

            if (dashes == 0) {
                continue;
            }

            if (dashes > 1) {
                return null;
            }

            var rest = group;
            var initial = Token(ref group) is [var letter, ':'] ? Stack(letter) : 0;
            var stack = initial;
            var mentioned = 1 << initial;
            var results = false;
            var alternative = 0;

            groupTakes.Clear();
            groupLeaves.Clear();
            groupZero.Clear();

            while (Token(ref rest) is { IsEmpty: false } token) {
                if (token is "--") {
                    results = true;
                    stack = initial;
                    continue;
                }

                if (token is [_, ':']) {
                    stack = Stack(token[0]);
                    mentioned |= 1 << stack;
                    continue;
                }

                if (token is "|") {
                    if (!results || ++alternative == Most) {
                        return Effect.Unknown;
                    }

                    stack = initial;
                    continue;
                }

                if (token[0] == '"') {
                    while (token is not [_, .., '"'] && !rest.IsEmpty) {
                        token = Token(ref rest);
                    }

                    continue;
                }

                if (token.Contains("..", StringComparison.Ordinal) || token is ['i' or 'j' or 'k' or 'I' or 'J' or 'K', '*', 'x' or 'X']) {
                    return Effect.Unknown;
                }

                if (stack > 1) {
                    continue;
                }

                var cells = stack == 0 ? Kinds.Cells(token) : 1;

                if (!results) {
                    groupTakes[stack] += cells;
                }
                else {
                    groupLeaves[2 * alternative + stack] += cells;

                    if (stack == 0) {
                        groupZero[alternative] = token is "0" || token.Equals("false", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }

            for (var each = 0; each < 2; each++) {
                if ((mentioned & ~declared & 1 << each) == 0) {
                    continue;
                }

                takes[each] = groupTakes[each];
                alternatives[each] = alternative + 1;

                for (var i = 0; i <= alternative; i++) {
                    leaves[2 * i + each] = groupLeaves[2 * i + each];

                    if (each == 0) {
                        zero[i] = groupZero[i];
                    }
                }

                declared |= 1 << each;
            }

            declared |= mentioned & 4;
        }

        if (declared == 0) {
            return null;
        }

        if (alternatives[0] > 1 && alternatives[1] > 1 && alternatives[0] != alternatives[1]) {
            return Effect.Unknown;
        }

        var floats = (declared & 2) != 0;
        Effect? succeeded = null;
        Effect? failed = null;

        for (var i = 0; i < Math.Max(alternatives[0], alternatives[1]); i++) {
            var cells = leaves[2 * (alternatives[0] > 1 ? i : 0)];
            var reals = leaves[2 * (alternatives[1] > 1 ? i : 0) + 1];
            ref var effect = ref (alternatives[0] > 1 && zero[i] ? ref failed : ref succeeded);

            if (effect is null) {
                effect = new(takes[0], cells, takes[1], reals, floats);
            }
            else if (effect.Leaves != cells || effect.FloatsLeft != reals) {
                return Effect.Unknown;
            }
        }

        return succeeded is null ? failed
            : failed is null || failed.Leaves == succeeded.Leaves && failed.FloatsLeft == succeeded.FloatsLeft ? succeeded
            : new(takes[0], succeeded.Leaves, takes[1], succeeded.FloatsLeft, floats, failed);

        static int Stack(char letter) => char.ToUpperInvariant(letter) switch {
            'S' => 0,
            'F' => 1,
            _ => 2,
        };

        static ReadOnlySpan<char> Token(ref ReadOnlySpan<char> text) {
            text = text.TrimStart(' ');

            var end = text.IndexOf(' ');
            var token = end < 0 ? text : text[..end];

            text = end < 0 ? [] : text[end..];

            return token;
        }
    }
}

namespace Forth;

public class Effect(int takes, int leaves, int floatsTaken = 0, int floatsLeft = 0, bool floats = false) {
    public static readonly Effect Unknown = new(0, 0);
    public static readonly Effect Ends = new(0, 0);
    public static readonly Effect Jump = new(0, 0);
    public static readonly Effect None = new(0, 0);
    public static readonly Effect Push = new(0, 1);
    public static readonly Effect Nonzero = new(0, 1);
    public static readonly Effect PushPair = new(0, 2);
    public static readonly Effect Pop = new(1, 0);
    public static readonly Effect PopPair = new(2, 0);
    public static readonly Effect PushFloat = new(0, 0, 0, 1);
    public static readonly Effect Throws = new(1, 0);

    public int Takes => takes;
    public int Leaves => leaves;
    public int FloatsTaken => floatsTaken;
    public int FloatsLeft => floatsLeft;
    public bool Floats => floats;
    public bool Known => this != Unknown && this != Ends;

    public Effect Then(Effect next) {
        if (!next.Known) {
            return next;
        }

        var depth = leaves - takes - next.Takes;
        var floats = floatsLeft - floatsTaken - next.FloatsTaken;
        var lowest = Math.Min(-takes, depth);
        var lowestFloats = Math.Min(-floatsTaken, floats);

        return new(-lowest, depth + next.Leaves - lowest, -lowestFloats, floats + next.FloatsLeft - lowestFloats);
    }
}

public static class Checker {
    public static Effect EffectOf(Word word) => word.Effect ??= word switch {
        Value or Created => Effect.Push,
        DoubleValue => Effect.PushPair,
        FloatValue => Effect.PushFloat,
        Deferred => Effect.Unknown,
        { Description.Length: 0 } => Effect.Unknown,
        { Name: "EXECUTE" or "CATCH" or "PROFILE" or "EVALUATE" or "INCLUDE" or "INCLUDED" or "INCLUDE-FILE" or "REQUIRE" or "REQUIRED" or "LOAD" or "THRU" } => Effect.Unknown,
        { Name: "ABORT" or "QUIT" or "BYE" or "(BYE)" } => Effect.Ends,
        { Name: "THROW" } => Effect.Throws,
        { Description: var description } => Parse(description.IndexOf('\n') is var end and >= 0 ? description.AsSpan(0, end) : description) ?? Effect.Unknown,
    };

    public static void Note(State state, ReadOnlySpan<char> text) {
        if (!state.IsCompiling || state.Definition is not { Here: 0 } definition || text.IndexOf("--") < 0) {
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
            if (!state.Declarations.TryGetValue(comment, out var parsed)) {
                parsed = Parse(comment) ?? Effect.Unknown;
                state.Declarations.TryAdd(comment, parsed);
            }

            declared = parsed == Effect.Unknown ? null : parsed;
        }

        word.Effect = declared ?? Effect.Unknown;

        var inferred = Infer(body.Code, 0);

        if (definition.Does is { } entry) {
            definition.Made = entry < 0 ? Effect.Unknown : Effect.Push.Then(Infer(body.Code, entry));
        }

        if (declared is null || !inferred.Known) {
            word.Effect = declared ?? inferred;
            return;
        }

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

        state.Warn($"{label} says {string.Join(' ', comment.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))} but {(cells is null ? reals : reals is null ? cells : $"{cells}, and {reals}")}.", definition.Owner.Line);

        static string Name(Word word) =>
            word.Name.Length > 0 ? word.Name : ":NONAME";

        static string? Problem(int saysTakes, int saysLeaves, int takes, int leaves, string where) {
            if (takes > saysTakes) {
                return $"takes {Items(takes)} and leaves {(leaves == 0 ? "none" : leaves)}{where}";
            }

            var left = saysTakes - takes + leaves;

            return left == saysLeaves ? null : $"leaves {Items(left)}{where}";
        }

        static string Items(int count) => count switch {
            0 => "no items",
            1 => "1 item",
            _ => $"{count} items",
        };
    }

    public static Effect Infer(Word[] code, int start) {
        var length = code.Length;
        Span<int> depths = length < 64 ? stackalloc int[2 * (length + 1)] : new int[2 * (length + 1)];
        var depth = 0;
        var floats = 0;
        var lowest = 0;
        var lowestFloats = 0;
        var reachable = true;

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

                if (depths[2 * target] == int.MinValue) {
                    if (target <= i) {
                        return Effect.Unknown;
                    }

                    depths[2 * target] = jumped;
                    depths[2 * target + 1] = floats;
                }
                else if (depths[2 * target] != jumped || depths[2 * target + 1] != floats) {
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
        Span<int> counts = stackalloc int[4];
        Span<int> found = stackalloc int[4];
        var declared = 0;

        while (text.IndexOf('(') is var start and >= 0) {
            text = text[(start + 1)..];

            var end = text.IndexOf(')');
            if (end < 0) {
                break;
            }

            var group = text[..end];
            text = text[(end + 1)..];

            var dashes = Dashes(group);
            if (dashes == -1) {
                continue;
            }

            var rest = group;
            var first = Token(ref rest);
            var initial = first is [_, ':'] ? Stack(first[0]) : 0;
            var mentioned = 0;

            found.Clear();

            if (dashes < 0 || !Side(group[..dashes], initial, found[..2], ref mentioned) || !Side(group[(dashes + 2)..], initial, found[2..], ref mentioned)) {
                return null;
            }

            for (var stack = 0; stack < 2; stack++) {
                if ((mentioned & ~declared & 1 << stack) != 0) {
                    counts[2 * stack] = found[stack];
                    counts[2 * stack + 1] = found[2 + stack];
                    declared |= 1 << stack;
                }
            }
        }

        return declared switch {
            0 => null,
            1 => new(counts[0], counts[1]),
            _ => new(counts[0], counts[1], counts[2], counts[3], floats: true),
        };

        static int Stack(char letter) => char.ToUpperInvariant(letter) switch {
            'S' => 0,
            'F' => 1,
            _ => -1,
        };

        static int Dashes(ReadOnlySpan<char> group) {
            var found = -1;

            for (var i = group.IndexOf("--"); i >= 0;) {
                var end = i + 2;

                if ((i == 0 || group[i - 1] == ' ') && (end == group.Length || group[end] == ' ')) {
                    if (found >= 0) {
                        return -2;
                    }

                    found = i;
                }

                var next = group[end..].IndexOf("--");
                i = next < 0 ? -1 : end + next;
            }

            return found;
        }

        static bool Side(ReadOnlySpan<char> side, int initial, Span<int> found, ref int mentioned) {
            Span<int> alternative = [-1, -1];
            var stack = initial;

            if (initial >= 0) {
                mentioned |= 1 << initial;
            }

            while (Token(ref side) is { IsEmpty: false } token) {
                if (token is [_, ':']) {
                    stack = Stack(token[0]);

                    if (stack >= 0) {
                        mentioned |= 1 << stack;
                    }

                    continue;
                }

                if (token is "|") {
                    if (!Agree(found, alternative)) {
                        return false;
                    }

                    found.CopyTo(alternative);
                    found.Clear();

                    stack = initial;

                    continue;
                }

                if (token[0] == '"') {
                    while (token is not [_, .., '"'] && !side.IsEmpty) {
                        token = Token(ref side);
                    }

                    continue;
                }

                if (stack < 0) {
                    continue;
                }

                if (token.Contains("..", StringComparison.Ordinal) || token is ['i' or 'j' or 'k' or 'I' or 'J' or 'K', '*', 'x' or 'X']) {
                    return false;
                }

                found[stack] += stack == 0 && Double(token) ? 2 : 1;
            }

            return Agree(found, alternative);

            static bool Agree(Span<int> found, Span<int> alternative) =>
                alternative[0] < 0 || alternative[0] == found[0] && alternative[1] == found[1];
        }

        static ReadOnlySpan<char> Token(ref ReadOnlySpan<char> text) {
            text = text.TrimStart(' ');

            var end = text.IndexOf(' ');
            var token = end < 0 ? text : text[..end];

            text = end < 0 ? [] : text[end..];

            return token;
        }

        static bool Double(ReadOnlySpan<char> token) {
            token = token.TrimEnd('\'');

            if (token is ['u' or 'U' or 'x' or 'X', 'd' or 'D', ..]) {
                token = token[1..];
            }

            return token is ['d' or 'D', .. var digits] && !digits.ContainsAnyExceptInRange('0', '9');
        }
    }
}

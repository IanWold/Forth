namespace Forth;

public static partial class Words {
    private static Dictionary<string, Word> CompilerWords() => new(StringComparer.OrdinalIgnoreCase) {
        // Definitions
        [":"] = new(state => {
            if (state.IsDefining) {
                return new Error(Errors.CompilerNesting, "Cannot be used inside a definition.");
            }

            return ReadName(state, out var name) is Error error ? error : Begin(state, name);
        }),

        [":NONAME"] = new(state =>
            state.IsDefining ? new Error(Errors.CompilerNesting, "Cannot be used inside a definition.") : Begin(state, "")),

        [";"] = Compiling(state => {
            var definition = state.Definition!;
            if (state.Control is not [.., ColonSys colon] || colon.Definition != definition) {
                return Unclosed(state);
            }

            state.Control.RemoveAt(state.Control.Count - 1);

            var code = definition.Seal();
            var word = definition.Word;

            word.Action = definition.UsesLocals || definition.UsesLoops ? Entry(definition, 0) : s => Run(code, 0, s);
            word.Source = definition.Named ? $": {definition.Finish(state.Source, state.Tokens.End)}" : null;
            state.Definition = null;
            state.IsCompiling = false;

            if (definition.Named) {
                state.Define(word.Name, word);
            }
            else {
                state.Stack.Push(state.ExecutionToken(word));
            }

            return Result.Ok;
        }),

        ["VARIABLE"] = Defining((state, name) => {
            state.Define(name, new Created(state.Memory.Here) { Source = $"VARIABLE {name}" });
            state.Memory.Add(0);
        }),

        ["CONSTANT"] = Defining((state, name) => {
            if (state.Stack.Count < 1) {
                return Errors.Underflow(1);
            }

            var value = state.Stack.Pop();
            state.Define(name, Constant(value) with { Source = $"{value} CONSTANT {name}" });
            return Result.Ok;
        }),

        ["VALUE"] = Defining((state, name) => {
            if (state.Stack.Count < 1) {
                return Errors.Underflow(1);
            }

            state.Define(name, new Value(state.Memory.Here) { Source = $"VALUE {name}" });
            state.Memory.Add(state.Stack.Pop());

            return Result.Ok;
        }),

        ["TO"] = Immediate(state => {
            var name = state.Tokens.Next();
            if (name.IsEmpty) {
                return Errors.Name();
            }

            if (state.IsCompiling && state.Definition!.TryGetLocal(name, out var index)) {
                state.Compile(state => {
                    if (state.Stack.Count < 1) {
                        return Errors.Underflow(1);
                    }

                    state.Locals[state.LocalBase + index] = state.Stack.Pop();
                    return Result.Ok;
                });

                return Result.Ok;
            }

            if (!state.TryFind(name, out var word)) {
                return Errors.Unknown(name);
            }

            Instruction? store = word switch {
                Value value => Store(value.Address),
                FloatValue value => state => {
                    if (state.Floats.Count < 1) {
                        return Errors.FloatsUnderflow(1);
                    }

                    state.Memory[value.Address] = BitConverter.DoubleToInt64Bits(state.Floats.Pop());

                    return Result.Ok;
                },
                DoubleValue value => state => {
                    if (state.Stack.Count < 2) {
                        return Errors.Underflow(2);
                    }

                    state.Memory[value.Address] = state.Stack.Pop();
                    state.Memory[value.Address + 1] = state.Stack.Pop();

                    return Result.Ok;
                },
                _ => null,
            };

            return store is null ? new Error(Errors.InvalidName, $"{word.Name} is not a VALUE.") : Perform(state, store);
        }),

        ["DEFER"] = Defining((state, name) => {
            state.Define(name, new Deferred(state.Memory.Here) { Source = $"DEFER {name}" });
            state.Memory.Add(0);
        }),

        ["IS"] = Accessing<Deferred>("DEFER", Store),
        ["ACTION-OF"] = Accessing<Deferred>("DEFER", Fetch),

        ["DEFER!"] = Resolving((state, word) => {
            if (word is not Deferred deferred) {
                return new Error(Errors.InvalidName, $"{word.Name} is not a DEFER.");
            }

            return Store(deferred.Address)(state);
        }),

        ["DEFER@"] = Resolving((state, word) =>
            word is Deferred deferred ? Fetch(deferred.Address)(state) : new Error(Errors.InvalidName, $"{word.Name} is not a DEFER.")),

        ["CREATE"] = Defining((state, name) => state.Define(name, new Created(state.Memory.Here) { Source = $"CREATE {name}" })),

        ["BUFFER:"] = Defining((state, name) => {
            if (state.Stack.Count < 1) {
                return Errors.Underflow(1);
            }

            var address = state.Memory.Here;

            if (!state.Memory.TryAllot(state.Stack.Pop())) {
                return new Error(Errors.DictionaryOverflow, "Not enough memory.");
            }

            state.Define(name, new Created(address) { Source = $"BUFFER: {name}" });

            return Result.Ok;
        }),

        ["DOES>"] = Compiling(state => {
            var definition = state.Definition!;
            if (state.Control is not [.., ColonSys]) {
                return Unclosed(state);
            }

            var entry = definition.Here + 1;

            state.Compile(state => {
                if (state.Latest is not Created created) {
                    return new Error(Errors.NotCreated, "Requires a word made with CREATE.");
                }

                var run = Entry(definition, entry);
                var address = created.Address;

                created.Action = state => {
                    state.Stack.Push(address);
                    return run(state);
                };

                return definition.Exit;
            });

            definition.ResetLocals();
            return Result.Ok;
        }),

        ["MARKER"] = Defining((state, name) => {
            var snapshot = state.Snapshot();

            state.Define(
                name,
                new Word(s => {
                    s.Restore(snapshot);
                    return Result.Ok;
                }) {
                    Source = $"MARKER {name}"
                }
            );
        }),

        // Execution tokens
        ["'"] = new(state => Find(state, word => Literal(state.ExecutionToken(word))(state))),

        ["[']"] = Compiling(state => Find(state, word => {
            state.Compile(Literal(state.ExecutionToken(word)));
            return Result.Ok;
        })),

        ["EXECUTE"] = Resolving((state, word) => word.Call(state)),
        ["COMPILE,"] = Resolving(CompileCall),
        [">BODY"] = Resolving((state, word) =>
            word is Data data ? Literal(data.Address)(state) : new Error(Errors.NotCreated, "Requires a word made with CREATE.")),

        ["FIND"] = Address((state, address) => {
            var length = state.Memory[address];

            if (!state.Memory.Contains(address + 1, length)) {
                return Errors.Range();
            }

            var name = ReadText(state, address + 1, (int)length);

            if (name.Length > 0 && state.TryFind(name, out var word)) {
                state.Stack.Push(state.ExecutionToken(word), word.Immediate ? 1 : -1);
            }
            else {
                state.Stack.Push(address, 0);
            }

            return Result.Ok;
        }),

        // Compilation
        ["IMMEDIATE"] = new(state => {
            if (state.Latest is not { } latest) {
                return new Error(Errors.NoDefinition, "Requires a definition.");
            }

            latest.Immediate = true;
            return Result.Ok;
        }),

        ["STATE"] = Constant(State.Compiling),

        ["["] = Compiling(state => state.IsCompiling = false),

        ["]"] = Immediate(state => {
            if (!state.IsDefining) {
                return Errors.Mismatch("] without [.");
            }

            state.IsCompiling = true;

            return Result.Ok;
        }),

        ["LITERAL"] = Compiling(state => {
            if (state.Stack.Count < 1) {
                return Errors.Underflow(1);
            }

            state.Compile(Literal(state.Stack.Pop()));

            return Result.Ok;
        }),

        ["POSTPONE"] = Compiling(state => Find(state, word => {
            state.Compile(word.Immediate ? word.Call : s => CompileCall(s, word));
            return Result.Ok;
        })),

        ["[COMPILE]"] = Compiling(state => Find(state, word => {
            state.Compile(word.Call);
            return Result.Ok;
        })),

        ["RECURSE"] = Compiling(state => state.Compile(state.Definition!.Word.Call)),

        // Control flow
        ["IF"] = Compiling(state => Forward(state, "IF", branch => JumpUnless(branch, "IF"))),
        ["AHEAD"] = Compiling(state => Forward(state, "AHEAD", branch => _ => branch)),

        ["ELSE"] = Compiling(state => {
            if (state.Control is not [.., Orig orig]) {
                return Errors.Mismatch("ELSE without IF.");
            }

            state.Control.RemoveAt(state.Control.Count - 1);
            Forward(state, "ELSE", branch => _ => branch);

            orig.Branch.Target = state.Definition!.Here;

            return Result.Ok;
        }),

        ["THEN"] = Compiling(state => {
            if (state.Control is not [.., Orig orig]) {
                return Errors.Mismatch("THEN without IF.");
            }

            state.Control.RemoveAt(state.Control.Count - 1);

            orig.Branch.Target = state.Definition!.Here;

            return Result.Ok;
        }),

        ["BEGIN"] = Compiling(state => state.Control.Add(new Dest("BEGIN", state.Definition!.Here))),
        ["UNTIL"] = Backward("UNTIL", branch => JumpUnless(branch, "UNTIL")),
        ["AGAIN"] = Backward("AGAIN", branch => _ => branch),

        ["WHILE"] = Compiling(state => {
            if (state.Control is not [.., Dest dest]) {
                return Errors.Mismatch("WHILE without BEGIN.");
            }

            var branch = new Branch();

            state.Compile(JumpUnless(branch, "WHILE"));
            state.Control.Insert(state.Control.Count - 1, new Orig("WHILE", branch));

            return Result.Ok;
        }),

        ["REPEAT"] = Compiling(state => {
            if (state.Control is not [.., Orig orig, Dest dest]) {
                return Errors.Mismatch("REPEAT without WHILE.");
            }

            state.Control.RemoveRange(state.Control.Count - 2, 2);

            var start = new Branch
            {
                Target = dest.Target
            };

            state.Compile(_ => start);

            orig.Branch.Target = state.Definition!.Here;

            return Result.Ok;
        }),

        ["DO"] = Compiling(state => {
            state.Definition!.UsesLoops = true;
            state.Compile(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2).Within("DO");
                }

                var index = stateStack.Pop();

                state.Loops.Push(index, stateStack.Pop());

                return Result.Ok;
            });

            state.Control.Add(new DoSys(state.Definition!.Here, []));
        }),

        ["?DO"] = Compiling(state => {
            var skip = new Branch();
            state.Definition!.UsesLoops = true;
            state.Compile(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2).Within("?DO");
                }

                var index = stateStack.Pop();
                var limit = stateStack.Pop();

                if (index == limit) {
                    return skip;
                }

                state.Loops.Push(index, limit);

                return Result.Ok;
            });

            state.Control.Add(new DoSys(state.Definition!.Here, [skip]));
        }),

        ["LOOP"] = Looping("LOOP", body => state => {
            var loops = state.Loops;
            if (loops.Count < 1) {
                return Errors.Thrown(Errors.LoopUnavailable).Within("LOOP");
            }

            ref var frame = ref loops.Top;

            if (++frame.Index != frame.Limit) {
                return body;
            }

            loops.Count--;

            return Result.Ok;
        }),

        ["+LOOP"] = Looping("+LOOP", body => state => {
            if (state.Stack.Count < 1) {
                return Errors.Underflow(1).Within("+LOOP");
            }

            var loops = state.Loops;
            if (loops.Count < 1) {
                return Errors.Thrown(Errors.LoopUnavailable).Within("+LOOP");
            }

            var step = state.Stack.Pop();
            ref var frame = ref loops.Top;
            var offset = frame.Index - frame.Limit;
            frame.Index += step;

            if (((offset ^ (offset + step)) & (offset ^ step)) >= 0) {
                return body;
            }

            loops.Count--;

            return Result.Ok;
        }),

        ["LEAVE"] = InLoop(1, state => {
            var loop = state.Control.OfType<DoSys>().Last();
            var exit = new Branch();

            loop.Exits.Add(exit);

            return s => {
                if (s.Loops.Count < 1) {
                    return Errors.Thrown(Errors.LoopUnavailable).Within("LEAVE");
                }

                s.Loops.Count--;

                return exit;
            };
        }),

        ["UNLOOP"] = InLoop(1, _ => state => {
            if (state.Loops.Count < 1) {
                return Errors.Thrown(Errors.LoopUnavailable).Within("UNLOOP");
            }

            state.Loops.Count--;

            return Result.Ok;
        }),

        ["I"] = InLoop(1, _ => state => {
            if (state.Loops.Count < 1) {
                return Errors.Thrown(Errors.LoopUnavailable).Within("I");
            }

            state.Stack.Push(state.Loops.Index(1));

            return Result.Ok;
        }),

        ["J"] = InLoop(2, _ => state => {
            if (state.Loops.Count < 2) {
                return Errors.Thrown(Errors.LoopUnavailable).Within("J");
            }

            state.Stack.Push(state.Loops.Index(2));

            return Result.Ok;
        }),

        ["CASE"] = Compiling(state => state.Control.Add(new CaseSys([]))),

        ["OF"] = Compiling(state => {
            if (state.Control is not [.., CaseSys]) {
                return Errors.Mismatch("OF without CASE.");
            }

            var next = new Branch();

            state.Compile(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2).Within("OF");
                }

                var candidate = stateStack.Pop();
                if (stateStack.Peek() != candidate) {
                    return next;
                }

                stateStack.Pop();

                return Result.Ok;
            });

            state.Control.Add(new OfSys(next));

            return Result.Ok;
        }),

        ["ENDOF"] = Compiling(state => {
            if (state.Control is not [.., CaseSys selection, OfSys of]) {
                return Errors.Mismatch("ENDOF without OF.");
            }

            state.Control.RemoveAt(state.Control.Count - 1);

            var exit = new Branch();

            state.Compile(_ => exit);
            selection.Exits.Add(exit);

            of.Branch.Target = state.Definition!.Here;

            return Result.Ok;
        }),

        ["ENDCASE"] = Compiling(state => {
            if (state.Control is not [.., CaseSys selection]) {
                return Errors.Mismatch("ENDCASE without CASE.");
            }

            state.Control.RemoveAt(state.Control.Count - 1);
            state.Compile(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1).Within("ENDCASE");
                }

                state.Stack.Pop();
                return Result.Ok;
            });

            Resolve(selection.Exits, state.Definition!.Here);

            return Result.Ok;
        }),

        ["EXIT"] = Compiling(state => {
            var exit = state.Definition!.Exit;
            state.Compile(_ => exit);
        }),

        ["CS-PICK"] = Take((state, n) => {
            if (!state.IsDefining) {
                return new Error(Errors.CompileOnly, "Only valid inside a definition.");
            }

            if (n < 0 || n >= state.Control.Count || state.Control[^(int)(n + 1)] is not (Orig or Dest)) {
                return Errors.Mismatch("Requires an IF, AHEAD, WHILE or BEGIN.");
            }

            state.Control.Add(state.Control[^(int)(n + 1)]);

            return Result.Ok;
        }),

        ["CS-ROLL"] = Take((state, n) => {
            if (!state.IsDefining) {
                return new Error(Errors.CompileOnly, "Only valid inside a definition.");
            }

            if (n < 0 || n >= state.Control.Count || state.Control[^(int)(n + 1)..].Any(entry => entry is not (Orig or Dest))) {
                return Errors.Mismatch("Requires IFs, AHEADs, WHILEs or BEGINs.");
            }

            var index = state.Control.Count - 1 - (int)n;
            var entry = state.Control[index];

            state.Control.RemoveAt(index);
            state.Control.Add(entry);

            return Result.Ok;
        }),

        // Locals
        ["{:"] = Compiling(state => {
            List<string> arguments = [];
            List<string> values = [];
            var names = arguments;
            var comment = false;

            while (true) {
                var token = state.Tokens.Next();
                if (token.IsEmpty) {
                    if (!state.Refill()) {
                        return Errors.Mismatch("{: without :}.");
                    }

                    continue;
                }

                if (token is ":}") {
                    break;
                }

                if (comment) {
                    continue;
                }

                if (token is "--") {
                    comment = true;
                }
                else if (token is "|") {
                    names = values;
                }
                else {
                    names.Add(token.ToString());
                }
            }

            Declare(state, [.. arguments, .. values], arguments.Count, lastOnTop: true);
            return Result.Ok;
        }),

        ["LOCALS|"] = Compiling(state => {
            List<string> names = [];

            while (true) {
                var token = state.Tokens.Next();
                if (token.IsEmpty) {
                    return Errors.Mismatch("LOCALS| without |.");
                }

                if (token is "|") {
                    break;
                }

                names.Add(token.ToString());
            }

            Declare(state, names, names.Count, lastOnTop: false);

            return Result.Ok;
        }),

        ["(LOCAL)"] = Region((state, address, length) => {
            if (!state.IsDefining) {
                return new Error(Errors.CompileOnly, "Only valid inside a definition.");
            }

            var pending = state.Definition!.Pending;

            if (length > 0) {
                pending.Add(ReadText(state, address, length));
                return Result.Ok;
            }

            Declare(state, pending, pending.Count, lastOnTop: false);
            pending.Clear();

            return Result.Ok;
        }),

        // Exceptions
        ["CATCH"] = Resolving((state, word) => {
            var depth = state.Stack.Count;
            var floats = state.Floats.Count;
            var returns = state.ReturnStack.Count;
            var loops = state.Loops.Count;
            var frame = state.LocalBase;
            var top = state.LocalTop;
            var result = word.Call(state);

            if (result is Ok) {
                state.Stack.Push(0);
                return Result.Ok;
            }

            if (result is not Error error) {
                return result;
            }

            Resize(state.Stack, depth);
            Resize(state.Floats, floats);
            Resize(state.ReturnStack, returns);

            state.Loops.Count = loops;
            state.LocalBase = frame;
            state.LocalTop = top;
            state.Caught = error;

            state.Stack.Push(error.Code);

            return Result.Ok;
        }),

        ["THROW"] = Take((state, code) => code switch {
            0 => Result.Ok,
            _ when state.Caught is { } caught && caught.Code == code => caught,
            _ => Errors.Thrown(code),
        }),

        ["ABORT"] = new(_ => Errors.Thrown(Errors.Abort)),

        ["ABORT\""] = Compiling(state => {
            var message = state.Tokens.ReadUntil('"', out _).ToString();

            state.Compile(s => {
                if (s.Stack.Count < 1) {
                    return Errors.Underflow(1).Within("ABORT\"");
                }

                return s.Stack.Pop() == 0 ? Result.Ok : new Error(Errors.AbortMessage, message);
            });
        }),

        ["QUIT"] = new(_ => new Error(Errors.Quit, "")),
    };

    private static Result Begin(State state, string name) {
        var word = new Word(_ => new Error(Errors.Unsupported, "Definition is not finished.")) { Name = name };
        var definition = new Definition(word, named: name.Length > 0);

        definition.Record(state.Source, state.Tokens.Line, state.Tokens.Start);

        state.Definition = definition;

        state.Control.Clear();
        state.Control.Add(new ColonSys(definition));

        state.IsCompiling = true;

        return Result.Ok;
    }

    private static Result Unclosed(State state) =>
        Errors.Mismatch($"Unclosed {state.Control.LastOrDefault()?.Opener ?? "definition"}.");

    private static Word Accessing<T>(string kind, Func<long, Instruction> access) where T : Data => Immediate(state =>
        Find(state, word => word is T data ? Perform(state, access(data.Address)) : new Error(Errors.InvalidName, $"{word.Name} is not a {kind}.")));

    private static Result CompileCall(State state, Word word) {
        if (!state.IsDefining) {
            return new Error(Errors.CompileOnly, "Only valid inside a definition.");
        }

        state.Compile(word.Call);
        return Result.Ok;
    }

    private static Result Forward(State state, string opener, Func<Branch, Instruction> jump) {
        var branch = new Branch();

        state.Compile(jump(branch));
        state.Control.Add(new Orig(opener, branch));

        return Result.Ok;
    }

    private static Word Backward(string closer, Func<Branch, Instruction> jump) => Compiling(state => {
        if (state.Control is not [.., Dest dest]) {
            return Errors.Mismatch($"{closer} without BEGIN.");
        }

        state.Control.RemoveAt(state.Control.Count - 1);
        state.Compile(jump(new Branch { Target = dest.Target }));

        return Result.Ok;
    });

    private static Word Looping(string closer, Func<Branch, Instruction> loop) => Compiling(state => {
        if (state.Control is not [.., DoSys block]) {
            return Errors.Mismatch($"{closer} without DO.");
        }

        state.Control.RemoveAt(state.Control.Count - 1);
        state.Compile(loop(new Branch
        {
            Target = block.Body
        }));

        Resolve(block.Exits, state.Definition!.Here);

        return Result.Ok;
    });

    private static Word InLoop(int depth, Func<State, Instruction> instruction) => Compiling(state => {
        if (state.Control.Count(entry => entry is DoSys) < depth) {
            return new Error(Errors.LoopUnavailable, depth == 1 ? "Only valid inside DO ... LOOP." : "Only valid inside nested DO ... LOOPs.");
        }

        state.Compile(instruction(state));

        return Result.Ok;
    });

    private static void Resolve(List<Branch> branches, int target) {
        foreach (var branch in branches) {
            branch.Target = target;
        }
    }

    private static void Declare(State state, List<string> names, int initialized, bool lastOnTop) {
        var definition = state.Definition!;
        var first = definition.LocalCount;
        var count = names.Count;

        foreach (var name in names) {
            definition.AddLocal(name);
        }

        state.Compile(state => {
            var stateStack = state.Stack;

            if (stateStack.Count < initialized) {
                return Errors.Underflow(initialized);
            }

            var frame = state.LocalBase + first;
            state.ReserveLocals(frame + count);
            var locals = state.Locals;

            for (var i = 0; i < initialized; i++) {
                locals[frame + (lastOnTop ? initialized - 1 - i : i)] = stateStack.Pop();
            }

            Array.Clear(locals, frame + initialized, count - initialized);
            return Result.Ok;
        });
    }

    private static Instruction JumpUnless(Branch branch, string name) => state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1).Within(name);
        }

        return stateStack.Pop() == 0 ? branch : Result.Ok;
    };

    public static Instruction Local(int index) => state => {
        state.Stack.Push(state.Locals[state.LocalBase + index]);
        return Result.Ok;
    };

    private static Instruction Fetch(long address) => state => {
        state.Stack.Push(state.Memory[address]);
        return Result.Ok;
    };

    private static Instruction Store(long address) => state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        state.Memory[address] = state.Stack.Pop();
        return Result.Ok;
    };

    private static void Resize<T>(Stack<T> stack, int depth) {
        while (stack.Count > depth) {
            stack.Pop();
        }

        while (stack.Count < depth) {
            stack.Push(default!);
        }
    }
}

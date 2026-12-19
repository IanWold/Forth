namespace Forth;

public static partial class Words {
    private static WordSet InterfaceWords() => new("Interfaces") {
        ["INTERFACE", """
            ( -- )

            Starts an interface, which is a set of words called selectors that different kinds of value can each do in their own way.
            SELECTOR declares each one, and END-INTERFACE names the interface.
            BEGIN-IMPLEMENTATION then defines what the selectors do for one kind of value:

                INTERFACE
                  SELECTOR AREA ( shape -- n )
                END-INTERFACE SHAPE
                BEGIN-IMPLEMENTATION SQUARE
                  SHAPE IMPLEMENTATION
                  : AREA ( side -- n )  DUP * ;
                END-IMPLEMENTATION
                BEGIN-IMPLEMENTATION CIRCLE
                  SHAPE IMPLEMENTATION
                  : AREA ( radius -- n )  DUP * 355 113 */ ;
                END-IMPLEMENTATION
                3 SQUARE AREA .  \ 9
                2 CIRCLE AREA .  \ 12

            A word that uses AREA works on any shape, so a program can choose a kind of value while it runs, and a test can give its words a stand-in.

            It throws exception -29 inside another interface or an implementation.

            INTERFACE isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth has it in objects.fs, where it goes with classes.

            See also: SELECTOR, END-INTERFACE, BEGIN-IMPLEMENTATION, IMPLEMENTS?
            """
        ] =
            new(state => {
                if (state.Declaring is not null) {
                    return new Error(Errors.CompilerNesting, "Cannot be used inside an interface.");
                }

                if (state.Implementing is not null) {
                    return new Error(Errors.CompilerNesting, "Cannot be used inside an implementation.");
                }

                var declared = new Interface();

                state.Place(declared);
                state.Interfaces.Add(declared);
                state.Declaring = declared;

                return Result.Ok;
            }),

        ["SELECTOR", """
            ( "name" -- )

            Declares a selector, which is a word of the interface between INTERFACE and END-INTERFACE.
            Its stack comment has to follow the name, since it says where the value goes and what the selector does to the stack:

                INTERFACE
                  SELECTOR AREA ( shape -- n )
                  SELECTOR EACH-CORNER ( shape xt -- )
                END-INTERFACE SHAPE

            The value is the top item, or the item below it when the last item before the dashes is an xt, so the xt goes last as it does in EACH-LINE.
            The selector runs the word of the same name that the value's implementation defined, with the implementation's own item in place of the value.

            It throws exception -269 if what's in the value's place isn't a value of the interface.
            When the last item after the dashes is an ior, it leaves zeros and an ior of -269 instead, as the file words do for a file that isn't open.

            The stack comment is what the stack-effect checker uses for the words that use the selector, as it uses the comments of other words.

            SELECTOR isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth has it in objects.fs, without the stack comment, and with the object always on top.

            See also: INTERFACE, END-INTERFACE, BEGIN-IMPLEMENTATION, WARNINGS
            """
        ] =
            Defining((state, name) => {
                static List<string> Cells(string[] side) {
                    var cells = new List<string>();
                    var data = true;

                    foreach (var token in side) {
                        if (token is [_, ':']) {
                            data = token[0] is 'S' or 's';
                        }
                        else if (data && token[0] != '"') {
                            cells.Add(token);
                        }
                    }

                    return cells;
                }

                if (state.Declaring is not { } owner) {
                    return Errors.Mismatch("SELECTOR without INTERFACE.");
                }

                var missing = Errors.Argument($"Requires a stack comment that shows the value, as in SELECTOR {name} ( value -- ).");

                if (state.Tokens.Next() is not "(") {
                    return missing;
                }

                var tokens = state.Tokens.ReadUntil(')', out var closed).ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                var dashes = Array.IndexOf(tokens, "--");

                if (!closed || dashes < 0) {
                    return missing;
                }

                var taken = Cells(tokens[..dashes]);
                var left = Cells(tokens[(dashes + 1)..]);
                var position = taken is [.., var last] && last.StartsWith("xt", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

                if (taken.Count <= position) {
                    return missing;
                }

                var comment = $"( {string.Join(' ', tokens)} )";
                var effect = Checker.Parse(comment) ?? Effect.Unknown;
                var ior = left is [.., "ior" or "IOR"] && effect.Known && effect.Leaves > 0;
                var selector = new Selector(owner, owner.Selectors.Count, comment, taken[^(position + 1)], position, ior, effect) {
                    Description = $"{comment}\n\nA selector.",
                };

                state.Define(name, selector);
                selector.Source = $"SELECTOR {name} {comment}";
                owner.Selectors.Add(selector);

                return Result.Ok;
            }),

        ["END-INTERFACE", """
            ( "name" -- )

            Ends the interface that INTERFACE started, and names it.
            The name leaves the interface, for IMPLEMENTATION and IMPLEMENTS?:

                INTERFACE
                  SELECTOR AREA ( shape -- n )
                END-INTERFACE SHAPE
                HELP SHAPE
                \ SHAPE ( -- interface )
                \ INTERFACE
                \   SELECTOR AREA ( shape -- n )
                \ END-INTERFACE SHAPE
                \ Nothing implements it yet.

            HELP on an interface lists its selectors and the implementations that have been defined, and HELP on a selector shows its stack comment and its interface.

            It throws exception -22 without INTERFACE.

            END-INTERFACE isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth has it in objects.fs.

            See also: INTERFACE, SELECTOR, IMPLEMENTATION, HELP
            """
        ] =
            Defining((state, name) => {
                if (state.Declaring is not { } declared) {
                    return Errors.Mismatch("END-INTERFACE without INTERFACE.");
                }

                var (file, line) = (declared.File, declared.Line);

                state.Declaring = null;
                declared.Address = state.Memory.Attach(declared);

                declared.Finish(name);
                state.Define(name, declared);

                (declared.File, declared.Line) = (file, line);

                return Result.Ok;
            }),

        ["BEGIN-IMPLEMENTATION", """
            ( "name" -- )

            Starts an implementation, which defines what the selectors of one or more interfaces do for one kind of value.
            IMPLEMENTATION names each interface, and the definitions up to END-IMPLEMENTATION whose names are selectors of them are its methods:

                INTERFACE
                  SELECTOR AREA ( shape -- n )
                END-INTERFACE SHAPE
                BEGIN-IMPLEMENTATION SQUARE
                  SHAPE IMPLEMENTATION
                  : AREA ( side -- n )  DUP * ;
                END-IMPLEMENTATION
                3 SQUARE VALUE TILE
                TILE AREA .  \ 9

            The name takes x, which is the implementation's own item, and leaves a value of its interfaces.
            Each selector then gives x to the method in place of the value, so SQUARE's AREA gets the side.
            When a value needs more than one item, make x the address of a structure.

            The methods don't replace the selectors outside the implementation, but inside it the methods can use the ones defined before them, which take x just as they do.
            Other definitions between them are ordinary words.

            The value is a handle, which only selectors and IMPLEMENTS? can use, and FREE gives it back without changing x.
            Values work from any task.

            It throws exception -29 inside an interface or another implementation.

            BEGIN-IMPLEMENTATION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: IMPLEMENTATION, END-IMPLEMENTATION, INTERFACE, IMPLEMENTS?, FREE
            """
        ] =
            Defining((state, name) => {
                if (state.Declaring is not null) {
                    return new Error(Errors.CompilerNesting, "Cannot be used inside an interface.");
                }

                if (state.Implementing is not null) {
                    return new Error(Errors.CompilerNesting, "Cannot be used inside an implementation.");
                }

                var implementation = new Implementation(state.CreateWordList(name));

                state.Define(name, implementation);

                implementation.Describe();
                implementation.Source = $"BEGIN-IMPLEMENTATION {name}\nEND-IMPLEMENTATION";

                state.Implementations.Add(implementation);
                state.Implementing = implementation;
                state.SetOrder([implementation.List, .. state.Order]);

                return Result.Ok;
            }),

        ["IMPLEMENTATION", """
            ( interface -- )

            Says that the implementation that's being defined implements interface, so its methods are the definitions with the names of interface's selectors.

                INTERFACE
                  SELECTOR AREA ( shape -- n )
                END-INTERFACE SHAPE
                INTERFACE
                  SELECTOR SIDES ( polygon -- n )
                END-INTERFACE POLYGON
                BEGIN-IMPLEMENTATION SQUARE
                  SHAPE IMPLEMENTATION
                  POLYGON IMPLEMENTATION
                  : AREA ( side -- n )  DUP * ;
                  : SIDES ( side -- n )  DROP 4 ;
                END-IMPLEMENTATION
                3 SQUARE DUP AREA . SIDES .  \ 9 4

            An implementation can implement as many interfaces as it likes, and a method whose name is a selector of two of them is the method of both.
            Put IMPLEMENTATION before the methods, since only the definitions after it become methods.

            It throws exception -22 outside an implementation, and -269 if interface isn't an interface.

            IMPLEMENTATION isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth has it in objects.fs, where it goes in a class.

            See also: BEGIN-IMPLEMENTATION, END-IMPLEMENTATION, INTERFACE
            """
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var address = state.Stack.Pop();

                if (state.Implementing is not { } implementing) {
                    return Errors.Mismatch("IMPLEMENTATION without BEGIN-IMPLEMENTATION.");
                }

                if (!state.Memory.TryGetHandle<Interface>(address, out var owner) || owner.Removed) {
                    return new Error(Errors.InvalidHandle, "Requires an interface.");
                }

                implementing.Implement(owner);

                return Result.Ok;
            }),

        ["END-IMPLEMENTATION", """
            ( -- )

            Ends the implementation that BEGIN-IMPLEMENTATION started.
            The implementation has to define every selector of its interfaces, so this one needs both AREA and SIDES:

                INTERFACE
                  SELECTOR AREA ( shape -- n )
                  SELECTOR SIDES ( shape -- n )
                END-INTERFACE SHAPE
                BEGIN-IMPLEMENTATION SQUARE
                  SHAPE IMPLEMENTATION
                  : AREA ( side -- n )  DUP * ;
                  : SIDES ( side -- n )  DROP 4 ;
                END-IMPLEMENTATION
                3 SQUARE SIDES .  \ 4

            It throws exception -294 if the implementation doesn't define every selector of its interfaces, and the message names the ones it's missing.
            A selector whose method is missing throws -294 too.

            While WARNINGS is on, it warns about a method that takes or leaves a different number of items from what its selector's stack comment says.

            It throws exception -22 without BEGIN-IMPLEMENTATION.

            END-IMPLEMENTATION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BEGIN-IMPLEMENTATION, IMPLEMENTATION, WARNINGS
            """
        ] =
            new(state => {
                static string Counts(int takes, int leaves) =>
                    $"takes {(takes == 1 ? "1 item" : $"{takes} items")} and leaves {(leaves == 0 ? "none" : leaves)}";

                if (state.Implementing is not { } implementing) {
                    return Errors.Mismatch("END-IMPLEMENTATION without BEGIN-IMPLEMENTATION.");
                }

                state.Implementing = null;
                state.SetOrder([.. state.Order.Where(list => list != implementing.List)]);
                implementing.Finish();

                var missing = new List<string>();

                foreach (var (selector, method) in implementing.Methods()) {
                    if (method is null) {
                        missing.Add(selector.Name);
                        continue;
                    }

                    var said = selector.Effect!;
                    var has = Checker.EffectOf(method);

                    if (!said.Known || !has.Known || said.Otherwise is not null || has.Otherwise is not null) {
                        continue;
                    }

                    var agree = said.Floats || has.Floats
                        ? said.Takes == has.Takes && said.Leaves == has.Leaves && said.FloatsTaken == has.FloatsTaken && said.FloatsLeft == has.FloatsLeft
                        : said.Takes + said.FloatsTaken == has.Takes + has.FloatsTaken && said.Leaves + said.FloatsLeft == has.Leaves + has.FloatsLeft;

                    if (!agree) {
                        var floats = has.FloatsTaken + has.FloatsLeft > 0 ? $", and {Counts(has.FloatsTaken, has.FloatsLeft)} on the floating-point stack" : "";

                        state.Warn($"{method.Name} in {implementing.Name} {Counts(has.Takes, has.Leaves)}{floats}, but its selector says {selector.Comment}.", method.Line);
                    }
                }

                return missing.Count == 0 ? Result.Ok : new Error(Errors.MissingMethod, $"{implementing.Name} is missing {Interface.Join(missing)}.");
            }),

        ["IMPLEMENTS?", """
            ( value interface -- flag )

            Leaves true if value is a value of an implementation of interface, and false if it isn't, or isn't a value at all.

                INTERFACE
                  SELECTOR AREA ( shape -- n )
                END-INTERFACE SHAPE
                BEGIN-IMPLEMENTATION SQUARE
                  SHAPE IMPLEMENTATION
                  : AREA ( side -- n )  DUP * ;
                END-IMPLEMENTATION
                3 SQUARE SHAPE IMPLEMENTS? .  \ -1
                3 SHAPE IMPLEMENTS? .  \ 0

            A word can check for an interface before it uses one of its selectors, so it can do something extra for the values that have it.
            File ids are values of READER, WRITER, CLOSER and SEEKER when they can do what those interfaces do:

                STDIN READER IMPLEMENTS? .  \ -1
                STDIN SEEKER IMPLEMENTS? .  \ 0

            DISK and the file systems from MEMORY-SYSTEM, ZIP-SYSTEM and TAR-SYSTEM are values of FILE-SYSTEM:

                DISK FILE-SYSTEM IMPLEMENTS? .  \ -1

            It throws exception -269 if interface isn't an interface.

            IMPLEMENTS? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: IMPLEMENTATION, BEGIN-IMPLEMENTATION, INTERFACE
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var address = state.Stack.Pop();
                var value = state.Stack.Pop();

                if (!state.Memory.TryGetHandle<Interface>(address, out var owner) || owner.Removed) {
                    return new Error(Errors.InvalidHandle, "Requires an interface.");
                }

                state.Stack.Push(Flag(state.Memory.TryGetHandle<Instance>(value, out var instance)
                    ? !instance.Implementation.Removed && instance.Implementation.MethodsOf(owner) is not null
                    : state.Memory.TryGetHandle<FileSystem>(value, out _) ? ReferenceEquals(owner, Interface.FileSystem)
                    : state.TryGetFile(value, out var file) && file.Implements(owner)));

                return Result.Ok;
            }),
    };
}

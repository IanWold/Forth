using System.Runtime.InteropServices;

namespace Forth;

internal static partial class Words {
    private static WordSet CLibraryWords() => new("C libraries") {
        ["c-library", """
            ( "name" -- )

            Starts a set of declarations of a C library's functions, which END-C-LIBRARY ends.
            ADD-LIB names the library, and C-FUNCTION defines a word for each function:

                C-LIBRARY math
                C-FUNCTION HYPOTENUSE hypot r r -- r
                END-C-LIBRARY
                3e 4e HYPOTENUSE F.  \ 5.

            The words go in the current word list, as other definitions do, so a package can keep them PRIVATE and make PUBLIC only words that check their arguments first.
            Handle types that C-HANDLE makes belong to the set they're made in.

            It throws exception -29 inside another C-LIBRARY.

            C-LIBRARY is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth compiles a C file for each set with the system's C compiler, where Ian's Forth calls the functions from the declared types, so nothing is compiled.

            See also: END-C-LIBRARY, ADD-LIB, C-FUNCTION, C-HANDLE
            """
        ] =
            Defining((state, name) => {
                if (state.Compiler.CLibrary is { } open) {
                    return new Error(Errors.CompilerNesting, $"Cannot be used inside c-library {open.Name}.");
                }

                state.Compiler.CLibrary = new CLibrary(name);
                return Result.Ok;
            }),

        ["end-c-library", """
            ( -- )

            Ends the set of declarations that C-LIBRARY started.
            The words it declared keep working afterwards:

                C-LIBRARY math
                C-FUNCTION CUBE-ROOT cbrt r -- r
                END-C-LIBRARY
                27e CUBE-ROOT F.  \ 3.

            It throws exception -22 without a C-LIBRARY, and after an OPTIONAL that no declaration followed.

            END-C-LIBRARY is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-LIBRARY, C-FUNCTION
            """
        ] =
            new(state => {
                if (state.Compiler.CLibrary is not { } library) {
                    return Errors.Mismatch("end-c-library without c-library.");
                }

                state.Compiler.CLibrary = null;
                return Unmarked(library, "end-c-library");
            }),

        ["add-lib", """
            ( addr u -- )

            Names a library that the declarations after it look in, in the order they were named.
            A bare name such as sqlite3 means libsqlite3.so on Linux, libsqlite3.dylib on macOS or sqlite3.dll on Windows.
            It's looked for first in lib/linux-x64/ beside the file that's loading, or the folder named for the platform you're on, which S" PLATFORM" ENVIRONMENT? leaves, then where the system looks, and on macOS in Homebrew's /opt/homebrew/lib.
            A name with a dot or a slash is used as it is, such as libsqlite3.so.0.

            A library that can't be found is skipped, and LIB-ERROR says why, so a package names each platform's:

                C-LIBRARY sqlite
                S" libsqlite3.so.0" ADD-LIB
                S" sqlite3" ADD-LIB
                S" winsqlite3" ADD-LIB
                END-C-LIBRARY

            After the libraries it names, the declarations look in C's standard library, which Ian's Forth has already loaded, so functions such as strlen and sqrt need no ADD-LIB.

            A library stays loaded until the program ends, since C may still hold callbacks into Forth.
            It remembers libraries by file name, so loading a library again gives the same one, and it throws exception -297 for a library with the same file name in another folder, since two copies of the same code in one program can do harm.

            ADD-LIB is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-LIBRARY, C-FUNCTION, OPEN-LIB, LIB-ERROR
            """
        ] =
            Text((state, name) => {
                if (state.Compiler.CLibrary is not { } library) {
                    return Errors.Mismatch("add-lib without c-library.");
                }

                if (Unmarked(library, "add-lib") is Error marked) {
                    return marked;
                }

                if (OpenLibrary(state, name) is Error error) {
                    return error;
                }

                library.Libraries.Add((name, (nint)state.Stack.Pop()));
                return Result.Ok;
            }),

        ["c-handle", """
            ( "name" -- )

            Makes a type of handle in the current C-LIBRARY, for the declarations after it, which use it for a pointer that C gives back and only C uses:

                C-LIBRARY stdio
                C-HANDLE stream
                C-FUNCTION OPEN-STREAM fopen s s -- stream
                C-FUNCTION PUT-STRING fputs s stream -- int
                C-FUNCTION CLOSE-STREAM fclose ~stream -- int
                END-C-LIBRARY
                S" note.txt" S" w" OPEN-STREAM CONSTANT NOTE
                S" Hello" NOTE PUT-STRING DROP
                NOTE CLOSE-STREAM .  \ 0
                S" note.txt" SLURP-FILE TYPE  \ Hello

            As a result, the type leaves a new handle for the pointer, or 0 for NULL, and the same pointer gives the same handle.
            As an argument, it takes a handle of that type and passes its pointer.
            With ~ in front, as in ~stream, it passes the pointer and releases the handle when the function returns, for a function that closes or frees what the pointer points to.
            With * in front, it's an out-parameter, as for a function that gives the pointer through a pointer to a pointer.

            A handle of another type, another C-LIBRARY's, a released one, or a number that was never a handle throws exception -269, so the commonest mistakes with pointers throw rather than crash.
            NOTE CLOSE-STREAM again would throw, for example, since the first one released NOTE.

            Its name is looked for in the declarations without regard to case.
            It throws exception -22 without a C-LIBRARY.

            C-HANDLE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-LIBRARY, C-FUNCTION
            """
        ] =
            Defining((state, name) => {
                if (state.Compiler.CLibrary is not { } library) {
                    return Errors.Mismatch("c-handle without c-library.");
                }

                if (Unmarked(library, "c-handle") is Error marked) {
                    return marked;
                }

                if (CType.Parse(name, null) is not null || name.Equals("va", StringComparison.OrdinalIgnoreCase)) {
                    return Errors.Argument($"{name} is already a C type.");
                }

                library.HandleTypes.RemoveAll(type => type.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                library.HandleTypes.Add(new HandleType(name, library));

                return Result.Ok;
            }),

        ["c-function", """
            ( "forth-name" "c-name" "{type}" "--" "type" -- )

            Defines forth-name, which takes its arguments from the stacks, calls the C function c-name, and leaves the values of any out-parameters, then the result.
            The types of the arguments come before the dashes, and the type of the result after them:

                C-LIBRARY text
                C-FUNCTION STRING-LENGTH strlen s -- n
                C-FUNCTION SPLIT-FLOAT frexp r *int -- r
                END-C-LIBRARY
                S" héllo" STRING-LENGTH .  \ 6
                8e SPLIT-FLOAT . F.  \ 4 0.5

            The declaration has to fit on one line.
            The types are:
            - n and u: an integer the size of a pointer.
            - int and uint: 32 bits.
            - long and ulong: C's long, which is 32 bits on Windows and 64 bits elsewhere.
            - int8, uint8, int16, uint16, int32, uint32, int64 and uint64.
            - bool, which leaves a flag.
            - r, C's double, and float, which are on the floating-point stack.
            - a: a native address, as a number, which the native words read and write. func is the same, for a function pointer.
            - 0: NULL, which takes nothing from the stack.
            - s: a string, which C gets as a zero-terminated UTF-8 copy. As a result, it leaves a short-lived copy of the string C gives back, as NATIVE>STRING does, or 0 0 for NULL.
            - ws: the same in wchar_t, which is UTF-16 on Windows, for Windows' own functions.
            - b: a string of bytes, one per cell as BIN reads them, which C gets a copy of. It throws exception -12 for a cell above 255.
            - A type of handle that C-HANDLE made.
            - *type: an out-parameter, for numbers, floats, a and handles. C gets the address of a place for one, and its value is left after the call.
            - void, as a result, leaves nothing.
            - va: the arguments after it are the variable ones of a function like printf.

            Arguments are cut to their type's size as C converts them, and results are sign- or zero-extended by their type, so an int's -1 is -1.
            C mustn't keep the pointer to an s or b argument after it returns, so give a library that keeps one memory from NATIVE-ALLOCATE.

            The function is looked up at once, so a misspelled name fails when the declaration is loaded.
            It throws exception -295 when none of the libraries has it, naming the libraries it looked in, unless OPTIONAL comes before it, and exception -22 without a C-LIBRARY.

            Nothing checks a declaration against the library's header, so a wrong one crashes rather than throws: test every declaration.

            C-FUNCTION is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's C compiler reads each function's prototype, so its n becomes whatever C's type is, but here a declaration has to say an int is 32 bits.
            Gforth's d and ud aren't needed, since every C integer fits a cell here.

            See also: C-LIBRARY, ADD-LIB, C-HANDLE, C-FUNPTR, C-CALLBACK, BLOCKING, OPTIONAL
            """
        ] =
            Defining((state, name) => {
                if (state.Compiler.CLibrary is not { } library) {
                    return Errors.Mismatch("c-function without c-library.");
                }

                var optional = library.Optional;
                var symbol = state.Tokens.Next().ToString();

                library.Optional = false;

                if (symbol.Length == 0) {
                    return Errors.Argument("Requires the name of a C function.");
                }

                if (ReadSignature(state, out var signature, out var types) is Error error) {
                    return error;
                }

                nint address = 0;

                if (!state.Inspecting) {
                    address = library.Find(symbol);

                    if (address == 0 && Platform.Abi == Abi.X86) {
                        address = library.Find($"_{symbol}@{signature.StackBytes}") is var decorated and not 0 ? decorated : library.Find($"{symbol}@{signature.StackBytes}");
                    }

                    if (address == 0 && !optional) {
                        return Missing(library, symbol);
                    }
                }

                var word = new CFunction(signature, address, pointer: false);

                state.Define(name, word);

                if (address == 0 && !state.Inspecting) {
                    var missing = Missing(library, symbol);

                    word.Action = _ => missing;
                    word.Description += $"\n\nWould call {symbol} in C, but throws exception -295, since {symbol} isn't in {library.Searched()}.";
                }
                else {
                    word.Description += $"\n\nCalls {symbol} in C.";
                }

                word.Source = $"c-function {name} {symbol} {types}";
                state.Compiler.LastFunction = word;
                state.Compiler.LastSignature = signature;
                state.Compiler.LastCallback = null;

                return Result.Ok;
            }),

        ["c-funptr", """
            ( "forth-name" "{type}" "--" "type" -- )

            Defines forth-name, which calls the C function whose pointer is on top of the stack, such as one from LIB-SYM or a struct.
            Its types are the same as C-FUNCTION's, and the pointer goes after the arguments:

                C-FUNPTR CALL-INT int -- int
                C-CALLBACK INT-CALLBACK int -- int
                :NONAME ( n -- n*2 )  2* ; INT-CALLBACK CONSTANT DOUBLER
                21 DOUBLER CALL-INT .  \ 42
                DOUBLER FREE-CALLBACK

            It doesn't need a C-LIBRARY, unless it uses a type of handle.
            It throws exception -9 for a pointer that no function can be at, such as one below 65,536, but any other bad pointer crashes.

            C-FUNPTR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's C typecast in braces isn't needed.

            See also: C-FUNCTION, LIB-SYM, C-CALLBACK
            """
        ] =
            Defining((state, name) => {
                if (state.Compiler.CLibrary is { } library && Unmarked(library, "c-funptr") is Error marked) {
                    return marked;
                }

                if (ReadSignature(state, out var signature, out var types) is Error error) {
                    return error;
                }

                var word = new CFunction(signature, 0, pointer: true);

                state.Define(name, word);
                word.Description += "\n\nCalls the C function at a.";
                word.Source = $"c-funptr {name} {types}";
                state.Compiler.LastFunction = word;
                state.Compiler.LastSignature = signature;
                state.Compiler.LastCallback = null;

                return Result.Ok;
            }),

        ["c-value", """
            ( "forth-name" "c-name" "--" "type" -- )

            Defines forth-name, which leaves the value of the C global variable c-name, of one of C-FUNCTION's types:

                C-LIBRARY process
                C-VALUE ENVIRONMENT environ -- a
                END-C-LIBRARY
                ENVIRONMENT NATIVE@ NATIVE>STRING S" =" SEARCH NIP NIP .  \ -1

            It reads the variable each time it runs, so it sees what C changed.
            The type can't be an out-parameter, b, 0 or void.

            The variable is looked up at once, and it throws exception -295 when none of the libraries has it, unless OPTIONAL comes before it, and exception -22 without a C-LIBRARY.

            C-VALUE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-VARIABLE, C-FUNCTION, C-LIBRARY, OPTIONAL
            """
        ] =
            Defining((state, name) => {
                if (state.Compiler.CLibrary is not { } library) {
                    return Errors.Mismatch("c-value without c-library.");
                }

                var optional = library.Optional;
                var symbol = state.Tokens.Next().ToString();
                var dashes = state.Tokens.Next();
                var token = state.Tokens.Next().ToString();

                library.Optional = false;

                if (symbol.Length == 0 || dashes is not "--" || CType.Parse(token, library) is not { Out: false, Release: false, Kind: not (CKind.Void or CKind.Null or CKind.Bytes) } type) {
                    return Errors.Argument($"Requires a C name, -- and a type, as in c-value {name} errno -- int.");
                }

                var address = state.Inspecting ? 0 : library.Find(symbol);
                var missing = address == 0 && !state.Inspecting ? Missing(library, symbol) : null;

                if (missing is not null && !optional) {
                    return missing;
                }

                var comment = $"( -- {(type.ResultFloats > 0 ? "" : $"{type.Item} ")})";

                if (type.ResultFloats > 0) {
                    comment += " ( F: -- r )";
                }

                state.Define(name, new Word(s => s.Inspecting ? Errors.Inspecting() : missing ?? Native.Push(s, type, type.Read(address))) {
                    Description = $"{comment}\n\nThe value of {symbol} in C.",
                    Source = $"c-value {name} {symbol} -- {token}",
                    Lifetime = type.Kind is CKind.String or CKind.WideString ? Lifetime.ShortLived() : null,
                });

                return Result.Ok;
            }),

        ["c-variable", """
            ( "forth-name" "c-name" -- )

            Defines forth-name, which leaves the native address of the C global variable c-name, for the native words to read and write:

                C-LIBRARY process
                C-VARIABLE ENVIRONMENT environ
                END-C-LIBRARY
                ENVIRONMENT NATIVE@ NATIVE@ NATIVE>STRING S" =" SEARCH NIP NIP .  \ -1

            The variable is looked up at once, and it throws exception -295 when none of the libraries has it, unless OPTIONAL comes before it, and exception -22 without a C-LIBRARY.

            C-VARIABLE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-VALUE, NATIVE@, NATIVE!, C-LIBRARY, OPTIONAL
            """
        ] =
            Defining((state, name) => {
                if (state.Compiler.CLibrary is not { } library) {
                    return Errors.Mismatch("c-variable without c-library.");
                }

                var optional = library.Optional;
                var symbol = state.Tokens.Next().ToString();

                library.Optional = false;

                if (symbol.Length == 0) {
                    return Errors.Argument("Requires the name of a C variable.");
                }

                var address = state.Inspecting ? 0 : library.Find(symbol);
                var missing = address == 0 && !state.Inspecting ? Missing(library, symbol) : null;

                if (missing is not null && !optional) {
                    return missing;
                }

                state.Define(name, new Word(missing is null ? Literal(address) : _ => missing) {
                    Description = $"( -- a )\n\nThe native address of {symbol} in C.",
                    Source = $"c-variable {name} {symbol}",
                    Effect = Effect.Nonzero,
                });

                return Result.Ok;
            }),

        ["optional", """
            ( -- )

            Makes the C-FUNCTION, C-VALUE or C-VARIABLE after it define its word even when none of the libraries has what it names, for a function that only newer versions of a library have.
            The word throws exception -295 when it runs, rather than the declaration throwing it as it's loaded:

                C-LIBRARY text
                OPTIONAL C-FUNCTION NEWER-LENGTH no_such_strlen s -- n
                C-FUNCTION STRING-LENGTH strlen s -- n
                END-C-LIBRARY
                S" hello" STRING-LENGTH .  \ 5
                S" hello" ' NEWER-LENGTH CATCH . 2DROP  \ -295

            So a package that binds a newer function still loads with an older library, and only the words that need the function fail.
            To find out whether the library has it, CATCH the -295, or look for the function with LIB-SYM in the library that OPEN-LIB loads.

            It marks only the declaration right after it.
            It throws exception -22 without a C-LIBRARY, and when the next declaration is one it can't mark, such as C-HANDLE or ADD-LIB, that declaration throws -22.

            OPTIONAL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-FUNCTION, C-VALUE, C-VARIABLE, LIB-SYM
            """
        ] =
            new(state => {
                if (state.Compiler.CLibrary is not { } library) {
                    return Errors.Mismatch("optional without c-library.");
                }

                library.Optional = true;
                return Result.Ok;
            }),

        ["c-callback", """
            ( "forth-name" "{type}" "--" "type" -- )

            Defines forth-name ( xt -- a ), which leaves a function pointer that runs xt when C calls it, with the arguments on the stacks and the result left there as C-FUNCTION's are.
            Here qsort sorts three ints in native memory with a word that compares two of them:

                C-LIBRARY sorting
                C-FUNCTION QSORT qsort a n n func -- void
                END-C-LIBRARY
                C-CALLBACK COMPARISON a a -- int
                : BY-SIZE ( a1 a2 -- n )  SWAP NATIVE-L@ L>S SWAP NATIVE-L@ L>S - ;
                12 NATIVE-ALLOCATE THROW CONSTANT NUMBERS
                3 NUMBERS NATIVE-L!  1 NUMBERS 4 + NATIVE-L!  2 NUMBERS 8 + NATIVE-L!
                ' BY-SIZE COMPARISON CONSTANT SORTER
                NUMBERS 3 4 SORTER QSORT  SORTER FREE-CALLBACK
                NUMBERS NATIVE-L@ . NUMBERS 4 + NATIVE-L@ . NUMBERS 8 + NATIVE-L@ .  \ 1 2 3

            The pointers come from a pool compiled into Ian's Forth.
            The whole process has 16 for each kind of result, or 4 for some on Windows.
            Making one for the same xt again gives the same pointer, so a word can make one each time it runs, and running out throws exception -296.
            MARKER retires the ones made since it.
            An interpreter retires all of its own when it ends.
            Each file that --test runs has an interpreter of its own.
            C can still call a retired one.
            Its pointer never goes to another callback.
            Once C has let go of one, FREE-CALLBACK frees its slot for another callback.
            Callbacks can't take out-parameters, b or 0, or give back s or ws.

            The xt runs in the task whose call into C is on the same thread.
            A THROW out of it can't pass through C, so the callback puts the stacks back as CATCH does and gives back 0, or the value that ON-THROW declared, and the THROW happens when the C function that called it returns to Forth.
            If C calls it again before then, the xt runs again, and the first THROW is the one that happens.
            A callback has to come during its own interpreter's call to C, on the thread that made the call.
            Anywhere else, such as on a library's own thread or during another interpreter's call, it ends the program with a message.
            Forth can't run there to give C the value it's waiting for.
            A retired one gives back 0, or ON-THROW's value.
            The C function that called it then throws exception -305 when it returns.
            One that FREE-CALLBACK freed does the same until another callback takes its slot.

            C-CALLBACK is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-FUNCTION, C-FUNPTR, ON-THROW, FREE-CALLBACK, MARKER
            """
        ] =
            Defining((state, name) => {
                if (state.Compiler.CLibrary is { } library && Unmarked(library, "c-callback") is Error marked) {
                    return marked;
                }

                if (ReadSignature(state, out var signature, out var types) is Error error) {
                    return error;
                }

                if (signature.Arguments.FirstOrDefault(argument => argument.Out || argument.Kind is CKind.Bytes or CKind.Null) is { } refused) {
                    return Errors.Argument($"A callback can't take {(refused.Out ? "an out-parameter" : refused.Kind == CKind.Bytes ? "b" : "0")}.");
                }

                if (signature.Result.Kind is CKind.String or CKind.WideString) {
                    return Errors.Argument("A callback can't give back a string.");
                }

                if (!signature.FitsCallback) {
                    return Errors.Argument("Too many arguments for a callback.");
                }

                state.Define(name, new Word(s => {
                    if (s.Inspecting) {
                        return Errors.Inspecting();
                    }

                    if (s.Stack.Count < 1) {
                        return Errors.Underflow(1);
                    }

                    if (!s.TryGetWord(s.Stack.Pop(), out var target)) {
                        return Errors.Token();
                    }

                    if (target is Forgotten forgotten) {
                        return forgotten.Fail();
                    }

                    nint pointer;

                    try {
                        pointer = Callbacks.Make(new Callback(s, signature, name, target));
                    }
                    catch (Interruption interruption) {
                        return interruption.Error;
                    }

                    if (pointer == 0) {
                        return new Error(Errors.NoCallbacks, $"No callbacks left for {name}.");
                    }

                    s.Stack.Push(pointer);
                    return Result.Ok;
                }) {
                    Description = "( xt -- a )\n\nLeaves a C function pointer that runs xt.",
                    Source = $"c-callback {name} {types}",
                });

                state.Compiler.LastFunction = null;
                state.Compiler.LastSignature = signature;
                state.Compiler.LastCallback = signature;

                return Result.Ok;
            }),

        ["on-throw", """
            ( x -- )

            Makes the callback that C-CALLBACK just declared give back x to C when its word throws, for a library that stops at a value of its own.
            Here ftw walks a folder, and stops as soon as its callback gives back anything but 0:

                C-LIBRARY files
                C-FUNCTION WALK ftw s func int -- int
                END-C-LIBRARY
                C-CALLBACK VISITOR s a int -- int
                -1 ON-THROW
                VARIABLE VISITS
                : VISIT ( addr u a n -- n )  2DROP 2DROP  1 VISITS +!  100 THROW ;
                ' VISIT VISITOR CONSTANT VISITING
                : WALK-HERE ( -- n )  S" ." VISITING 4 WALK ;
                ' WALK-HERE CATCH . VISITS ?  \ 100 1
                VISITING FREE-CALLBACK

            A THROW can't pass through C, so the callback gives back x instead, and the THROW happens when the C function that called it returns to Forth.
            Without ON-THROW it gives back 0, which ftw takes to mean go on, so VISIT would run for every file in the folder and the walk would only stop at the end.
            Libraries differ in the value they stop at: libcurl's read callback gives back CURL_READFUNC_ABORT, which is $10000000, and SQLite's progress handler gives back anything but 0.

            x is cut to the size of the callback's result, as a result is.
            It throws exception -24 for a callback that gives back void, a float or a handle, which give back nothing, 0e or NULL when their word throws, and exception -22 if the last C declaration wasn't C-CALLBACK.

            ON-THROW isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-CALLBACK, THROW, CATCH
            """
        ] =
            Take((state, value) => {
                if (state.Compiler.LastCallback is not { } signature) {
                    return Errors.Mismatch("on-throw without c-callback.");
                }

                if (signature.Result.Kind is CKind.Void or CKind.Float or CKind.Double or CKind.Handle) {
                    return Errors.Argument("Only a callback that gives back an integer, a flag or an address can give back a value of its own when its word throws.");
                }

                signature.Thrown = signature.Result.Narrow(value);
                return Result.Ok;
            }),

        ["free-callback", """
            ( a -- )

            Frees a callback from a word that C-CALLBACK defined.
            Its slot can then go to another callback.
            Here SORTER is made twice, and freed twice once qsort is done with it:

                C-LIBRARY sorting
                C-FUNCTION QSORT qsort a n n func -- void
                END-C-LIBRARY
                C-CALLBACK COMPARISON a a -- int
                : BY-SIZE ( a1 a2 -- n )  SWAP NATIVE-L@ L>S SWAP NATIVE-L@ L>S - ;
                12 NATIVE-ALLOCATE THROW CONSTANT NUMBERS
                3 NUMBERS NATIVE-L!  1 NUMBERS 4 + NATIVE-L!  2 NUMBERS 8 + NATIVE-L!
                ' BY-SIZE COMPARISON CONSTANT SORTER
                ' BY-SIZE COMPARISON SORTER = .  \ -1
                NUMBERS 3 4 SORTER QSORT
                SORTER FREE-CALLBACK  SORTER FREE-CALLBACK
                NUMBERS NATIVE-L@ .  \ 1

            Many libraries keep a callback for longer than qsort does.
            SQLite keeps a progress handler until its database is closed.
            Making a callback again for the same xt gives the same pointer.
            Each time needs a FREE-CALLBACK of its own.
            The slot is free once they all have one.
            Freeing one that C still holds is like freeing memory that's still in use.
            C may then run whichever callback takes the slot.
            MARKER and the end of an interpreter retire the callbacks that weren't freed.
            A retired callback's slot is never used again.

            It throws exception -9 for an address that isn't a callback that this interpreter made and still has.

            FREE-CALLBACK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-CALLBACK, MARKER, NATIVE-FREE
            """
        ] =
            Take((state, address) => {
                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                return Callbacks.Free(state, address) is { } error ? error : Result.Ok;
            }),

        ["blocking", """
            ( -- )

            Marks the last word C-FUNCTION or C-FUNPTR defined as one whose function can wait, so other tasks run while it's in C:

                C-LIBRARY clock
                C-FUNCTION SLEEP sleep uint -- uint
                BLOCKING
                END-C-LIBRARY
                0 SLEEP .  \ 0

            Only one task runs at a time, so a C function that waits stops them all, as a word in a tight loop does.
            A BLOCKING function gives the other tasks the turn while it's in C, and takes it back when it returns, which waits for the task that has it to PAUSE.
            Nothing can stop a C function partway, so Ctrl+C while one is in C throws exception -28 as it returns, and a TIMEOUT-EXECUTE whose time runs out throws -292 then, whether or not it's BLOCKING.
            A callback it calls can stop it sooner, with STOP-POINT and ON-THROW, when the library stops at a value the callback gives back.
            KILL throws -299 as a BLOCKING one returns, and the other tasks keep running until then.
            When Ctrl+C has come and its -28 hasn't been thrown yet, or the time is up, a BLOCKING function isn't called at all, and the exception is thrown instead, so a program that's stopping doesn't start a wait that might never end.
            On Linux and macOS, a signal can make a function that waits return early, as usleep does with EINTR, and Ctrl+C, SIGTERM or SIGHUP throws -28 then too.

            Another task can then call into C at the same time, so use it only for libraries that allow calls from several threads at once.
            It isn't the default because taking the turn back would slow a loop of short calls.

            It throws exception -22 if the last C declaration wasn't C-FUNCTION or C-FUNPTR.

            BLOCKING isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-FUNCTION, PAUSE, KILL, STDCALL, STOP-POINT
            """
        ] =
            new(state => {
                if (state.Compiler.LastFunction is not { } function) {
                    return Errors.Mismatch("blocking without c-function or c-funptr.");
                }

                function.Blocking = true;
                return Result.Ok;
            }),

        ["stdcall", """
            ( -- )

            Marks the last word C-FUNCTION, C-FUNPTR or C-CALLBACK defined as one whose function uses stdcall, as Windows' own functions do on 32-bit Windows:

                C-FUNPTR CALL-WINDOW-PROC a uint n n -- n
                STDCALL

            It changes nothing elsewhere, so a package declares the same functions for every platform.
            A function with va can't use stdcall.
            Compilers often export a stdcall function under a decorated name, such as _area@8 for area, so on 32-bit Windows C-FUNCTION looks for that name when it can't find the plain one.

            It throws exception -22 if there's no C declaration to mark.

            STDCALL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-FUNCTION, C-CALLBACK, BLOCKING
            """
        ] =
            new(state => {
                if (state.Compiler.LastSignature is not { } signature) {
                    return Errors.Mismatch("stdcall without c-function, c-funptr or c-callback.");
                }

                if (signature.Variadic >= 0) {
                    return Errors.Argument("A function with va can't use stdcall.");
                }

                signature.Stdcall = true;
                return Result.Ok;
            }),

        ["open-lib", """
            ( addr u -- lib )

            Loads a library as ADD-LIB finds them, and leaves its handle for LIB-SYM, or 0 if it can't be found, and why in LIB-ERROR:

                S" no-such-library" OPEN-LIB .  \ 0
                LIB-ERROR NIP 0> .  \ -1

            The library stays loaded until the program ends.

            OPEN-LIB is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LIB-SYM, LIB-ERROR, ADD-LIB
            """
        ] =
            Text(OpenLibrary),

        ["lib-sym", """
            ( addr u lib -- a )

            Leaves the address of the function or variable named addr u in the library from OPEN-LIB, or 0 if it doesn't have it, and why in LIB-ERROR.
            On Linux, for example:

                S" libm.so.6" OPEN-LIB CONSTANT LIBM
                C-FUNPTR CALL-MATH r -- r
                16e S" sqrt" LIBM LIB-SYM CALL-MATH F.  \ 4.
                S" no_such_function" LIBM LIB-SYM .  \ 0

            It throws exception -9 for a lib of 0.

            LIB-SYM is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-LIB, LIB-ERROR, C-FUNPTR
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var library = state.Stack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (library == 0) {
                    return Errors.Address();
                }

                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                var name = ReadText(state, address, length).ToString();
                var found = Loader.Symbol((nint)library, name);

                state.Native.LibraryError = found == 0 ? $"{name} isn't in the library." : "";
                state.Stack.Push(found);

                return Result.Ok;
            }),

        ["lib-error", """
            ( -- addr u )

            Leaves why the last library that ADD-LIB or OPEN-LIB couldn't load, or the last symbol LIB-SYM couldn't find, wasn't found:

                S" no-such-library" OPEN-LIB DROP
                LIB-ERROR NIP 0> .  \ -1


            LIB-ERROR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-LIB, LIB-SYM, ADD-LIB
            """,
            Lifetime.ShortLived()
        ] =
            new(state => PushText(state, state.Native.LibraryError)),

        ["errno", """
            ( -- n )

            Leaves the error that the last C function this task called left, from errno on Linux and macOS and GetLastError on Windows, which is read as soon as the function returns:

                C-LIBRARY stdio
                C-FUNCTION OPEN-STREAM fopen s s -- a
                END-C-LIBRARY
                S" missing.txt" S" r" OPEN-STREAM .  \ 0
                ERRNO .  \ 2

            Functions set it only when they fail, so read it only after one says it did.

            ERRNO is in Gforth's unix/libc.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C-FUNCTION
            """
        ] =
            new(state => {
                state.Stack.Push(state.Job.Errno);
                return Result.Ok;
            }),

        ["native-allocate", """
            ( u -- a ior )

            Allocates u bytes of native memory, which C can use, and sets them to zero.
            Memory here is cells, one character to a cell, so a Forth address can't be given to C, but a native one can:

                8 NATIVE-ALLOCATE THROW CONSTANT PAIR
                -1 PAIR NATIVE-L!
                PAIR NATIVE-L@ .  \ 4294967295
                PAIR NATIVE-FREE .  \ 0

            The ior is 0 if it worked or -59 if it didn't.
            Nothing frees it for you.

            NATIVE-ALLOCATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-FREE, NATIVE@, >NATIVE, ALLOCATE
            """,
            Lifetime.Caller("The memory", "native-free")
        ] =
            Take((state, size) => {
                if (size < 0) {
                    state.Stack.Push(0, state.Ior(-59, $"Requires a size of at least 0 bytes, not {size}."));
                    return Result.Ok;
                }

                var address = Native.Allocate(size);

                state.Stack.Push(address, address == 0 ? state.Ior(-59, $"Unable to allocate {size} bytes of native memory.") : 0);
                return Result.Ok;
            }),
        ["native-allocate-execute", """
            ( i*x u xt -- j*x )

            Allocates u bytes of native memory, as NATIVE-ALLOCATE does, runs the word with the execution token xt with its native address on top of the stack, and frees it with NATIVE-FREE when xt ends, whether it returns or throws.
            The word takes ( i*x a -- j*x ).

                : ROUND-TRIP ( a -- u )  100000 OVER NATIVE-L!  NATIVE-L@ ;
                4 ' ROUND-TRIP NATIVE-ALLOCATE-EXECUTE .  \ 100000

            It throws NATIVE-ALLOCATE's ior if it can't allocate the memory.
            C mustn't keep the address once xt ends.

            NATIVE-ALLOCATE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-ALLOCATE, NATIVE-FREE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("native memory", "given back")
        ] =
            Scoped("native-allocate", Releasing("native-allocate-execute", "native-free")),

        ["native-free", """
            ( a -- ior )

            Frees native memory that NATIVE-ALLOCATE allocated:

                16 NATIVE-ALLOCATE THROW NATIVE-FREE .  \ 0

            The ior is always 0, and 0 frees nothing.
            Freeing anything else, or freeing the same memory twice, crashes, as it does in C.

            NATIVE-FREE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-ALLOCATE, FREE
            """
        ] =
            Take((state, address) => {
                if (address != 0 && Native.Outside(address)) {
                    return Errors.Address();
                }

                Native.Free(address);
                state.Stack.Push(0);

                return Result.Ok;
            }),

        ["native@", """
            ( a -- x )

            Leaves the pointer at the native address a, which is 8 bytes, or 4 on 32-bit Windows.
            Use it to follow a pointer that C gave back, or one in a struct:

                C-LIBRARY process
                C-VARIABLE ENVIRONMENT environ
                END-C-LIBRARY
                ENVIRONMENT NATIVE@ NATIVE@ NATIVE>STRING NIP 0> .  \ -1

            It throws exception -9 for an address that no memory can be at.
            That's one below 65,536, such as NULL plus a field's offset, or one past the highest address a program can have, which is 128 TiB on x64, 256 TiB on ARM64 and 4 GiB on 32-bit Windows, where a number that was never an address usually is.
            Any other bad address crashes, as it does in C.

            NATIVE@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE!, NATIVE-X@, NATIVE-ALLOCATE
            """
        ] =
            NativeFetch(address => Platform.Is64Bit ? Marshal.ReadInt64(address) : (uint)Marshal.ReadInt32(address)),

        ["native!", """
            ( x a -- )

            Stores the pointer x at the native address a, as 8 bytes, or 4 on 32-bit Windows:

                16 NATIVE-ALLOCATE THROW CONSTANT LINK
                LINK LINK 8 + NATIVE!
                LINK 8 + NATIVE@ LINK = .  \ -1

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE@, NATIVE-X!, NATIVE-CELL+
            """
        ] =
            NativeStore((address, value) => {
                if (Platform.Is64Bit) {
                    Marshal.WriteInt64(address, value);
                }
                else {
                    Marshal.WriteInt32(address, (int)value);
                }
            }),

        ["native-cells", """
            ( n1 -- n2 )

            Leaves the size of n1 native pointers, which are 8 bytes each, or 4 on 32-bit Windows, as CELLS does for Forth's cells.
            Use it to find a pointer in a C array of them, such as environ, which lists the program's environment variables:

                C-LIBRARY process
                C-VARIABLE ENVIRONMENT environ
                END-C-LIBRARY
                : SETTING ( n -- a )  NATIVE-CELLS ENVIRONMENT NATIVE@ + NATIVE@ ;
                0 SETTING NATIVE>STRING NIP 0> .  \ -1

            Forth's cells are 8 bytes on every platform, so CELLS gives the size of pointers only on 64-bit ones.

            NATIVE-CELLS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-CELL+, NATIVE@, CELLS
            """
        ] =
            Take((state, count) => state.Stack.Push(count * IntPtr.Size)),

        ["native-cell+", """
            ( a1 -- a2 )

            Adds the size of a native pointer to a1, which is 8 bytes, or 4 on 32-bit Windows, as CELL+ does for Forth's cells.
            Use it to step through a C array of pointers, such as environ, which ends with NULL:

                C-LIBRARY process
                C-VARIABLE ENVIRONMENT environ
                END-C-LIBRARY
                : SETTINGS ( -- n )  0 ENVIRONMENT NATIVE@ BEGIN DUP NATIVE@ WHILE NATIVE-CELL+ 1 UNDER+ REPEAT DROP ;
                SETTINGS 0> .  \ -1

            NATIVE-CELL+ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-CELLS, NATIVE@, CELL+
            """
        ] =
            Take((state, address) => state.Stack.Push(address + IntPtr.Size)),

        ["native-c@", """
            ( a -- u )

            Leaves the byte at the native address a:

                4 NATIVE-ALLOCATE THROW CONSTANT FIELD
                255 FIELD NATIVE-C!
                FIELD NATIVE-C@ .  \ 255
                FIELD NATIVE-C@ C>S .  \ -1

            The byte is zero-extended, so use C>S after it for a signed one.
            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-C@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-C!, C>S, NATIVE-W@
            """
        ] =
            NativeFetch(address => Marshal.ReadByte(address)),

        ["native-w@", """
            ( a -- u )

            Leaves the 16 bits at the native address a:

                4 NATIVE-ALLOCATE THROW CONSTANT FIELD
                -2 FIELD NATIVE-W!
                FIELD NATIVE-W@ .  \ 65534
                FIELD NATIVE-W@ W>S .  \ -2

            The value is zero-extended, as Gforth's W@ is, so use W>S after it for a signed one.
            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-W@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-W!, W>S, NATIVE-L@
            """
        ] =
            NativeFetch(address => (ushort)Marshal.ReadInt16(address)),

        ["native-l@", """
            ( a -- u )

            Leaves the 32 bits at the native address a, which is the size of C's int:

                4 NATIVE-ALLOCATE THROW CONSTANT FIELD
                -5 FIELD NATIVE-L!
                FIELD NATIVE-L@ .  \ 4294967291
                FIELD NATIVE-L@ L>S .  \ -5

            The value is zero-extended, as Gforth's L@ is, so use L>S after it for a signed one.
            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-L@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-L!, L>S, NATIVE-X@
            """
        ] =
            NativeFetch(address => (uint)Marshal.ReadInt32(address)),

        ["native-x@", """
            ( a -- x )

            Leaves the 64 bits at the native address a:

                8 NATIVE-ALLOCATE THROW CONSTANT FIELD
                -7 FIELD NATIVE-X!
                FIELD NATIVE-X@ .  \ -7

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-X@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-X!, NATIVE@, NATIVE-L@
            """
        ] =
            NativeFetch(address => Marshal.ReadInt64(address)),

        ["native-c!", """
            ( x a -- )

            Stores the low 8 bits of x at the native address a:

                4 NATIVE-ALLOCATE THROW CONSTANT FIELD
                258 FIELD NATIVE-C!
                FIELD NATIVE-C@ .  \ 2

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-C! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-C@, NATIVE-W!
            """
        ] =
            NativeStore((address, value) => Marshal.WriteByte(address, (byte)value)),

        ["native-w!", """
            ( x a -- )

            Stores the low 16 bits of x at the native address a:

                4 NATIVE-ALLOCATE THROW CONSTANT FIELD
                1000 FIELD NATIVE-W!
                FIELD NATIVE-W@ .  \ 1000

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-W! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-W@, NATIVE-L!
            """
        ] =
            NativeStore((address, value) => Marshal.WriteInt16(address, (short)value)),

        ["native-l!", """
            ( x a -- )

            Stores the low 32 bits of x at the native address a, which is the size of C's int:

                4 NATIVE-ALLOCATE THROW CONSTANT FIELD
                100000 FIELD NATIVE-L!
                FIELD NATIVE-L@ .  \ 100000

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-L! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-L@, NATIVE-X!
            """
        ] =
            NativeStore((address, value) => Marshal.WriteInt32(address, (int)value)),

        ["native-x!", """
            ( x a -- )

            Stores the 64 bits of x at the native address a:

                8 NATIVE-ALLOCATE THROW CONSTANT FIELD
                123456789012 FIELD NATIVE-X!
                FIELD NATIVE-X@ .  \ 123456789012

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-X! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-X@, NATIVE!
            """
        ] =
            NativeStore((address, value) => Marshal.WriteInt64(address, value)),

        ["native-sf@", """
            ( a -- ) ( F: -- r )

            Leaves the 32-bit float at the native address a, which is C's float, on the floating-point stack:

                4 NATIVE-ALLOCATE THROW CONSTANT FIELD
                1.5e FIELD NATIVE-SF!
                FIELD NATIVE-SF@ F.  \ 1.5

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-SF@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-SF!, NATIVE-DF@
            """
        ] =
            Take((state, address) => {
                if (Native.Outside(address)) {
                    return Errors.Address();
                }

                state.Floats.Push(BitConverter.Int32BitsToSingle(Marshal.ReadInt32((nint)address)));
                return Result.Ok;
            }),

        ["native-df@", """
            ( a -- ) ( F: -- r )

            Leaves the 64-bit float at the native address a, which is C's double, on the floating-point stack:

                8 NATIVE-ALLOCATE THROW CONSTANT FIELD
                0.1e FIELD NATIVE-DF!
                FIELD NATIVE-DF@ F.  \ 0.1

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-DF@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-DF!, NATIVE-SF@
            """
        ] =
            Take((state, address) => {
                if (Native.Outside(address)) {
                    return Errors.Address();
                }

                state.Floats.Push(BitConverter.Int64BitsToDouble(Marshal.ReadInt64((nint)address)));
                return Result.Ok;
            }),

        ["native-sf!", """
            ( a -- ) ( F: r -- )

            Stores r at the native address a as a 32-bit float, which is C's float:

                4 NATIVE-ALLOCATE THROW CONSTANT FIELD
                2.5e FIELD NATIVE-SF!
                FIELD NATIVE-SF@ F.  \ 2.5

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-SF! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-SF@, NATIVE-DF!
            """
        ] =
            Take((state, address) => {
                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                var value = state.Floats.Pop();

                if (Native.Outside(address)) {
                    return Errors.Address();
                }

                Marshal.WriteInt32((nint)address, BitConverter.SingleToInt32Bits((float)value));
                return Result.Ok;
            }),

        ["native-df!", """
            ( a -- ) ( F: r -- )

            Stores r at the native address a as a 64-bit float, which is C's double:

                8 NATIVE-ALLOCATE THROW CONSTANT FIELD
                2.25e FIELD NATIVE-DF!
                FIELD NATIVE-DF@ F.  \ 2.25

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE-DF! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE-DF@, NATIVE-SF!
            """
        ] =
            Take((state, address) => {
                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                var value = state.Floats.Pop();

                if (Native.Outside(address)) {
                    return Errors.Address();
                }

                Marshal.WriteInt64((nint)address, BitConverter.DoubleToInt64Bits(value));
                return Result.Ok;
            }),

        [">native", """
            ( addr a u -- )

            Copies u cells from addr in Forth's memory to u bytes at the native address a, one byte per cell, as MOVE copies:

                4 NATIVE-ALLOCATE THROW CONSTANT SCRATCH
                S" hi" SCRATCH SWAP >NATIVE
                SCRATCH NATIVE>STRING TYPE  \ hi

            Use it for bytes, such as the ones BIN reads, and give text that isn't ASCII to a C function as an s argument, which converts it to UTF-8.
            It throws exception -12 for a cell above 255, and exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            >NATIVE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE>, NATIVE>STRING, MOVE
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var count = state.Stack.Pop();
                var native = state.Stack.Pop();
                var address = state.Stack.Pop();

                if (!state.Memory.Contains(address, count)) {
                    return Errors.Range();
                }

                if (count > 0 && Native.Outside(native, count)) {
                    return Errors.Address();
                }

                return Native.Narrow(state.Memory.Span(address, (int)count), (nint)native);
            }),

        ["native>", """
            ( a addr u -- )

            Copies u bytes at the native address a to u cells at addr in Forth's memory, one byte per cell, as MOVE copies:

                4 NATIVE-ALLOCATE THROW CONSTANT SCRATCH
                200 SCRATCH NATIVE-C!
                SCRATCH PAD 1 NATIVE>
                PAD @ .  \ 200

            It throws exception -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >NATIVE, NATIVE>STRING, MOVE
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var count = state.Stack.Pop();
                var address = state.Stack.Pop();
                var native = state.Stack.Pop();

                if (!state.Memory.Contains(address, count)) {
                    return Errors.Range();
                }

                if (count > 0 && Native.Outside(native, count)) {
                    return Errors.Address();
                }

                Native.Widen((nint)native, state.Memory.Span(address, (int)count));

                return Result.Ok;
            }),

        ["native>string", """
            ( a -- addr u )

            Leaves a copy of the zero-terminated UTF-8 string at the native address a, such as one in a struct that C filled:

                8 NATIVE-ALLOCATE THROW CONSTANT SCRATCH
                S" ok" SCRATCH SWAP >NATIVE
                SCRATCH NATIVE>STRING TYPE  \ ok

            It throws exception -9 for an address that no memory can be at: one below 65,536, or one past the highest address a program can have, where a number that was never an address usually is, as NATIVE@ says.
            Any other bad address crashes, as it does in C.
            A function declared to give back s does the same with the pointer it gives back.

            NATIVE>STRING isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE>, >NATIVE, NATIVE>TEXT
            """,
            Lifetime.ShortLived()
        ] =
            Take((state, address) =>
                Native.Outside(address) ? Errors.Address() : PushText(state, CType.Text((nint)address))),

        ["native>bytes", """
            ( a u -- addr u )

            Leaves a copy of the u bytes at the native address a, one byte to a character.
            It reads what a C function wrote, such as into memory from NATIVE-ALLOCATE:

                4 NATIVE-ALLOCATE THROW CONSTANT SCRATCH
                $01020304 SCRATCH NATIVE-L!
                SCRATCH 4 NATIVE>BYTES >HEX TYPE  \ 04030201
                SCRATCH NATIVE-FREE DROP

            It does what NATIVE> does without a buffer of your own, and the copy suits the words that work on bytes, such as >HEX and SHA256.
            Text that C wrote with a length rather than a zero at its end comes back with UTF8> after it, or UTF16> for Windows' wide characters.
            It throws exception -24 if u is negative, -59 if u is more than a string can hold, and -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE>BYTES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE>, NATIVE>STRING, NATIVE>TEXT, UTF8>, UTF16>
            """,
            Lifetime.ShortLived("The copy")
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var count = state.Stack.Pop();
                var native = state.Stack.Pop();

                if (count < 0) {
                    return Errors.Argument($"Requires a count of at least 0, not {count}.");
                }

                if (count > Memory.Limit) {
                    return Errors.TooLong();
                }

                if (count > 0 && Native.Outside(native, count)) {
                    return Errors.Address();
                }

                var bytes = new byte[count];

                if (count > 0) {
                    Marshal.Copy((nint)native, bytes, 0, (int)count);
                }

                return PushBytes(state, bytes);
            }),

        ["native>text", """
            ( a u -- addr u2 )

            Leaves the text in the u bytes at the native address a, read as UTF-8, for text that C gives with a length rather than a zero at its end:

                8 NATIVE-ALLOCATE THROW CONSTANT SCRATCH
                S" café" >UTF8 SCRATCH SWAP >NATIVE
                SCRATCH 5 NATIVE>TEXT TYPE  \ café
                SCRATCH 5 NATIVE>TEXT NIP .  \ 4
                SCRATCH NATIVE-FREE DROP

            It reads UTF-8 as a file opened without BIN does, so a bad character becomes the replacement character, $FFFD, rather than throwing, since text from a library, such as a column of an SQLite database, isn't always valid.
            A zero byte stays in the text as the character 0, rather than ending it.
            NATIVE>STRING reads text that ends with a zero instead, and NATIVE>BYTES then UTF8> reads it strictly, throwing for bytes that aren't UTF-8.

            It throws exception -24 if u is negative, -59 if u is more than a string can hold, and -9 for an address that no memory can be at, such as one below 65,536, but any other bad address crashes.

            NATIVE>TEXT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NATIVE>STRING, NATIVE>BYTES, UTF8>
            """,
            Lifetime.ShortLived()
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var count = state.Stack.Pop();
                var native = state.Stack.Pop();

                if (count < 0) {
                    return Errors.Argument($"Requires a count of at least 0, not {count}.");
                }

                if (count > Memory.Limit) {
                    return Errors.TooLong();
                }

                if (count > 0 && Native.Outside(native, count)) {
                    return Errors.Address();
                }

                return PushText(state, count == 0 ? "" : Marshal.PtrToStringUTF8((nint)native, (int)count));
            }),

        ["c>s", """
            ( x -- n )

            Sign-extends the low 8 bits of x, for a signed byte from NATIVE-C@:

                255 C>S .  \ -1
                127 C>S .  \ 127

            C>S is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: W>S, L>S, NATIVE-C@
            """
        ] =
            Take((state, value) => state.Stack.Push((sbyte)value)),

        ["w>s", """
            ( x -- n )

            Sign-extends the low 16 bits of x, for a signed field from NATIVE-W@:

                65535 W>S .  \ -1
                1000 W>S .  \ 1000

            W>S is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C>S, L>S, NATIVE-W@
            """
        ] =
            Take((state, value) => state.Stack.Push((short)value)),

        ["l>s", """
            ( x -- n )

            Sign-extends the low 32 bits of x, for a signed field from NATIVE-L@, such as C's int:

                4294967295 L>S .  \ -1
                100000 L>S .  \ 100000

            L>S is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: C>S, W>S, NATIVE-L@
            """
        ] =
            Take((state, value) => state.Stack.Push((int)value)),
    };

    private static Error Missing(CLibrary library, string symbol) =>
        new(Errors.MissingFunction, $"C function not found: {symbol} isn't in {library.Searched()}.");

    private static Result Unmarked(CLibrary library, string word) {
        if (!library.Optional) {
            return Result.Ok;
        }

        library.Optional = false;
        return Errors.Mismatch("optional without c-function, c-value or c-variable after it.");
    }

    private static Result ReadSignature(State state, out Signature signature, out string types) {
        var arguments = new List<CType>();
        var variadic = -1;
        var tokens = new List<string>();

        signature = null!;
        types = "";

        while (true) {
            var token = state.Tokens.Next();

            if (token.IsEmpty) {
                return Errors.Argument("Requires --, then the type of the result, on the same line.");
            }

            tokens.Add(token.ToString());

            if (token is "--") {
                break;
            }

            if (token.Equals("va", StringComparison.OrdinalIgnoreCase)) {
                if (variadic >= 0) {
                    return Errors.Argument("Requires one va at most.");
                }

                variadic = arguments.Count;
                continue;
            }

            if (CType.Parse(tokens[^1], state.Compiler.CLibrary) is not { Kind: not CKind.Void } type) {
                return Errors.Argument($"Unknown C type: {token}.");
            }

            arguments.Add(type);
        }

        var last = state.Tokens.Next().ToString();

        if (CType.Parse(last, state.Compiler.CLibrary) is not { Out: false, Release: false, Kind: not (CKind.Null or CKind.Bytes) } result) {
            return Errors.Argument(last.Length == 0 ? "Requires the type of the result after --." : $"Unknown C type for a result: {last}.");
        }

        tokens.Add(last);
        
        signature = new Signature(arguments, result, variadic);
        types = string.Join(' ', tokens);

        return signature.Fits ? Result.Ok : Errors.Argument("Too many arguments for a C function.");
    }

    private static Result OpenLibrary(State state, string name) {
        if (state.Inspecting) {
            return Errors.Inspecting();
        }

        var folder = ".";
        Func<string, string?> extract = _ => null;

        for (var i = state.Sources.Count - 1; i >= 0; i--) {
            if (state.Sources[i] is FileSource file) {
                if (file.FileSystem is null) {
                    folder = file.Folder;

                    if (file.Bundled && state.Bundle is { } bundle) {
                        extract = bundle.Library;
                    }
                }

                break;
            }
        }

        nint handle;

        try {
            handle = Loader.Load(name, folder, extract, out var reason);
            state.Native.LibraryError = handle == 0 ? $"Library not found: {name} ({reason})." : "";
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            handle = 0;
            state.Native.LibraryError = $"Unable to load {name}: {exception.Message}";
        }

        state.Stack.Push(handle);
        return Result.Ok;
    }

    private static Word NativeFetch(Func<nint, long> fetch) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        var address = state.Stack.Pop();

        if (Native.Outside(address)) {
            return Errors.Address();
        }

        state.Stack.Push(fetch((nint)address));
        return Result.Ok;
    });

    private static Word NativeStore(Action<nint, long> store) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        var address = state.Stack.Pop();
        var value = state.Stack.Pop();

        if (Native.Outside(address)) {
            return Errors.Address();
        }

        store((nint)address, value);
        return Result.Ok;
    });
}

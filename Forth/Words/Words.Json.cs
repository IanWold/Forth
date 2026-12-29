using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace Forth;

internal static partial class Words {
    private enum JsonPart {
        Value,
        Key,
        Object,
        Array,
        EndObject,
        EndArray,
    }

    private static WordSet JsonWords() => new("JSON", "JSON") {
        ["JSON", """
            ( -- )

            Replaces the first word list in the search order with the JSON word list, which holds the words that read and write JSON.
            Use it after ALSO, so the words in FORTH can still be found:

                ALSO JSON ORDER
                \ Search order: JSON FORTH
                \ Compilation: FORTH

            PREVIOUS takes the JSON word list out of the search order again.
            HELP explains the words in it even when it isn't in the search order.

            It throws exception -50 if the search order is empty.

            JSON isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>JSON, JSON{, ALSO, PREVIOUS, VOCABULARY
            """
        ] =
            new(state => Replace(state, state.WordLists.First(list => list.Name == "JSON"))),

        ["S>JSON", """
            ( addr u -- json )

            Reads the JSON text in the string, and leaves a handle to what it read.
            The words that read JSON take a path to the value they read, and the handle on top of it:

                S\" {\"name\":\"Ada\",\"langs\":[\"en\",\"fr\"]}" S>JSON VALUE DOC
                S" name" DOC JSON$@ TYPE  \ Ada
                S" langs[1]" DOC JSON$@ TYPE  \ fr

            A path goes from the outside in.
            A key in an object comes after a dot, except at the start of the path, and an index in an array goes in brackets, counting from 0.
            The empty path is the whole document.
            A key with a dot or a bracket in it goes in brackets and double quotes, as in ["a.b"], with a \ before any " or \ in the key.

            FORMAT can put an index in a path, to go through an array:

                : .LANGS ( -- )  S" langs" DOC JSON-COUNT 0 ?DO  I S" langs[%d]" FORMAT DOC JSON$@ TYPE SPACE  LOOP ;
                .LANGS  \ en fr

            The handle works like a table's, and the JSON is kept outside Forth's memory.
            To read JSON from a file, read the file into a string with SLURP-FILE first, or with SLURP-FID for standard input, or read it a value at a time with READ-JSON, EACH-JSON-VALUE or EACH-JSON-ITEM.
            If an object has the same key twice, the second value replaces the first.
            It reads arrays and objects nested up to 1000 deep.
            It throws exception -270 if the text isn't valid JSON, with a message that gives the line and column of the problem.

            S>JSON is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON@, JSON$@, JSON?, JSON-COUNT, JSON>S, JSON{, SLURP-FILE, EACH-JSON-VALUE, FREE
            """,
            Lifetime.Caller("The handle", "FREE")
        ] =
            Region((state, address, length) => {
                if (Json.Parse(ReadText(state, address, length), out var value) is Error error) {
                    return error;
                }

                state.Stack.Push(state.Memory.Hand(new Json(value)));

                return Result.Ok;
            }),
        ["S>JSON-EXECUTE", """
            ( i*x addr u xt -- j*x )

            Reads the JSON text in the string, as S>JSON does, runs the word with the execution token xt with the handle on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x json -- j*x ).

                : .NAME ( json -- )  S" name" ROT JSON$@ TYPE ;
                S\" {\"name\":\"Ada\"}" ' .NAME S>JSON-EXECUTE  \ Ada

            S>JSON-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>JSON, JSON$@, SCOPE-EXECUTE
            """,
            Lifetime.Lent("JSON", "freed")
        ] =
            Scoped("S>JSON", Releasing("S>JSON-EXECUTE", "FREE"), ior: false),

        ["JSON@", """
            ( addr u json -- n )

            Leaves the number at the path addr u in the JSON, or -1 for true and 0 for false.

                S\" {\"size\":12,\"done\":true}" S>JSON VALUE DOC
                S" size" DOC JSON@ .  \ 12
                S" done" DOC JSON@ .  \ -1

            A number written with a fraction or an exponent works if it's a whole number, so 1e3 gives 1000.
            It throws exception -12 if the value is a string, an array, an object, null, or a number with a fraction, which JSONF@ reads.
            It throws -11 if the number doesn't fit in a cell, and JSON>S gives its text, which S>B? reads as a big integer.
            It throws -11 at once for a number written with more than 4,300 digits, as Python does, since working out what a number that long stands for takes seconds.
            It throws -272 if there's no value at the path, and -271 if the path isn't written the way S>JSON explains.

            JSON@ is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSONF@, JSON$@, JSON?, JSON-TYPE, S>JSON
            """
        ] =
            Reading(3, (state, value, path) => {
                if (value is bool flag) {
                    state.Stack.Push(Flag(flag));
                    return Result.Ok;
                }

                if (value is not JsonNumber number) {
                    return new Error(Errors.TypeMismatch, $"Requires {Json.Where(path)} to be a number, not {Json.Describe(value)}.");
                }

                if (long.TryParse(number.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer)) {
                    state.Stack.Push(integer);
                    return Result.Ok;
                }

                if (TooManyDigits(path, number) is { } tooMany) {
                    return tooMany;
                }

                var text = number.Text;
                var e = text.IndexOfAny(['e', 'E']);
                var mantissa = e < 0 ? text : text[..e];
                var dot = mantissa.IndexOf('.');
                var digits = BigInteger.Parse(mantissa.Replace(".", ""), CultureInfo.InvariantCulture);
                var exponent = e < 0 ? 0 : long.TryParse(text.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var written) ? written : text[e + 1] == '-' ? -int.MaxValue : int.MaxValue;
                var scale = exponent - (dot < 0 ? 0 : mantissa.Length - dot - 1);

                if (!digits.IsZero && scale < 0) {
                    if (-scale > mantissa.Length || !(digits % BigInteger.Pow(10, (int)-scale)).IsZero) {
                        return new Error(Errors.TypeMismatch, $"Requires {Json.Where(path)} to be a whole number, not {text}.");
                    }

                    digits /= BigInteger.Pow(10, (int)-scale);
                }
                else if (!digits.IsZero && scale > 0) {
                    digits *= BigInteger.Pow(10, (int)Math.Min(scale, 20));
                }

                if (digits < long.MinValue || digits > long.MaxValue) {
                    return new Error(Errors.OutOfRange, $"Requires {Json.Where(path)} to fit in a cell, not {text}.");
                }

                state.Stack.Push((long)digits);

                return Result.Ok;
            }),

        ["JSONF@", """
            ( addr u json -- ) ( F: -- r )

            Puts the number at the path addr u in the JSON on the float stack.

                S\" {\"price\":2.5}" S>JSON VALUE DOC
                S" price" DOC JSONF@ F.  \ 2.5

            It throws exception -12 if the value isn't a number, -11 if it's written with more than 4,300 digits, -272 if there's no value at the path, and -271 if the path isn't written the way S>JSON explains.

            JSONF@ is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON@, JSON$@, S>JSON
            """
        ] =
            Reading(3, (state, value, path) => {
                if (value is not JsonNumber number) {
                    return new Error(Errors.TypeMismatch, $"Requires {Json.Where(path)} to be a number, not {Json.Describe(value)}.");
                }

                if (TooManyDigits(path, number) is { } tooMany) {
                    return tooMany;
                }

                state.Floats.Push(double.Parse(number.Text, CultureInfo.InvariantCulture));

                return Result.Ok;
            }),

        ["JSON$@", """
            ( addr u json -- addr2 u2 )

            Leaves the string at the path addr u in the JSON.

                S\" {\"city\":\"Paris\"}" S>JSON VALUE DOC
                S" city" DOC JSON$@ TYPE  \ Paris

            Escapes in the JSON, such as \n and \u00e9, are already turned into the characters they stand for.

            It throws exception -12 if the value isn't a string, and JSON>S gives the text of any value.
            It throws -272 if there's no value at the path, and -271 if the path isn't written the way S>JSON explains.

            JSON$@ is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON@, JSON>S, JSON-KEY@, S>JSON
            """,
            Lifetime.ShortLived()
        ] =
            Reading(3, (state, value, path) => {
                if (value is not string text) {
                    return new Error(Errors.TypeMismatch, $"Requires {Json.Where(path)} to be a string, not {Json.Describe(value)}.");
                }

                if (state.Transient(text, out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["JSON?", """
            ( addr u json -- flag )

            Leaves true if the JSON has a value at the path addr u, or false if it doesn't.

                S\" {\"name\":\"Ada\",\"email\":null}" S>JSON VALUE DOC
                S" email" DOC JSON? .  \ -1
                S" phone" DOC JSON? .  \ 0

            A value of null is there, so JSON? leaves true for it, and JSON-TYPE tells it apart.
            It throws exception -271 if the path isn't written the way S>JSON explains.

            JSON? is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-TYPE, JSON@, S>JSON
            """
        ] =
            Document(3, (state, json, path) => {
                var result = json.Find(path, out _);

                if (result is Error { Code: not Errors.JsonNotFound } error) {
                    return error;
                }

                state.Stack.Push(Flag(result is Ok));

                return Result.Ok;
            }),

        ["JSON-COUNT", """
            ( addr u json -- u2 )

            Leaves how many items the array at the path addr u in the JSON holds, or how many keys the object there has.

                S\" {\"langs\":[\"en\",\"fr\",\"de\"]}" S>JSON VALUE DOC
                S" langs" DOC JSON-COUNT .  \ 3
                S" " DOC JSON-COUNT .  \ 1

            It throws exception -12 if the value is neither an array nor an object.
            It throws -272 if there's no value at the path, and -271 if the path isn't written the way S>JSON explains.

            JSON-COUNT is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-KEY@, JSON-TYPE, S>JSON
            """
        ] =
            Reading(3, (state, value, path) => {
                switch (value) {
                    case List<object?> items:
                        state.Stack.Push(items.Count);
                        return Result.Ok;

                    case OrderedDictionary<string, object?> members:
                        state.Stack.Push(members.Count);
                        return Result.Ok;

                    default:
                        return new Error(Errors.TypeMismatch, $"Requires {Json.Where(path)} to be an array or an object, not {Json.Describe(value)}.");
                }
            }),

        ["JSON-KEY@", """
            ( n addr u json -- addr2 u2 )

            Leaves key n of the object at the path addr u in the JSON, counting from 0 in the order the keys were written.

                S\" {\"red\":1,\"green\":2}" S>JSON VALUE DOC
                1 S" " DOC JSON-KEY@ TYPE  \ green

            With JSON-COUNT, it goes through an object whose keys you don't know.
            For an object at the top, each key is also the path to its value:

                : .PAIRS ( -- )  S" " DOC JSON-COUNT 0 ?DO  I S" " DOC JSON-KEY@ 2DUP TYPE ." =" DOC JSON@ . LOOP ;
                .PAIRS  \ red=1 green=2


            It throws exception -24 if the object doesn't have a key n, and -12 if the value isn't an object.
            It throws -272 if there's no value at the path, and -271 if the path isn't written the way S>JSON explains.

            JSON-KEY@ is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-COUNT, JSON$@, S>JSON
            """,
            Lifetime.ShortLived()
        ] =
            Reading(4, (state, value, path) => {
                var n = state.Stack.Pop();

                if (value is not OrderedDictionary<string, object?> members) {
                    return new Error(Errors.TypeMismatch, $"Requires {Json.Where(path)} to be an object, not {Json.Describe(value)}.");
                }

                if (members.Count == 0) {
                    return Errors.Argument("Requires an object with at least 1 key.");
                }

                if ((ulong)n >= (ulong)members.Count) {
                    return Errors.Argument($"Requires an index from 0 to {members.Count - 1}.");
                }

                if (state.Transient(members.GetAt((int)n).Key, out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["EACH-JSON", """
            ( addr u json xt -- )

            Runs the word with the execution token xt on the path to each item of the array, or each value in the object, at the path addr u in the JSON.
            The word takes ( addr2 u2 -- ), and each path starts from the outside of the document, ready for the other JSON words:

                S\" {\"langs\":[\"en\",\"fr\"],\"sizes\":{\"s\":1,\"m\":2}}" S>JSON VALUE DOC
                : .PATH ( addr u -- )  TYPE SPACE ;
                S" langs" DOC ' .PATH EACH-JSON  \ langs[0] langs[1]
                S" sizes" DOC ' .PATH EACH-JSON  \ sizes.s sizes.m

            With a quotation, it goes through an array without FORMAT or JSON-COUNT:

                : .LANGS ( -- )  S" langs" DOC [: DOC JSON$@ TYPE SPACE ;] EACH-JSON ;
                .LANGS  \ en fr

            A key with a dot or a bracket in it goes in brackets and double quotes in its path, as S>JSON explains.
            The word can also use what's under the path on the stack, as with EACH-LINE.

            It throws exception -12 if the value is neither an array nor an object.
            It throws -272 if there's no value at the path, and -271 if the path isn't written the way S>JSON explains.

            EACH-JSON is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-COUNT, JSON-KEY@, S>JSON, EACH-KEY
            """,
            Lifetime.Owner("The path", "EACH-JSON's", "the word finishes, since EACH-JSON uses the same memory for the next path")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                var handle = stateStack.Pop();
                var valid = TryPopRegion(state, out var address, out var length);

                if (!state.Memory.TryGetHandle<Json>(handle, out var json)) {
                    return new Error(Errors.InvalidHandle, "Requires JSON from S>JSON.");
                }

                if (!valid) {
                    return Errors.Range();
                }

                var path = ReadText(state, address, length).ToString();

                if (json.Find(path, out var value) is Error missing) {
                    return missing;
                }

                var members = value as OrderedDictionary<string, object?>;
                var count = value is List<object?> items ? items.Count : members?.Count ?? -1;

                if (count < 0) {
                    return new Error(Errors.TypeMismatch, $"Requires {Json.Where(path)} to be an array or an object, not {Json.Describe(value)}.");
                }

                return EachText(state, Enumerable.Range(0, count).Select(i => members?.GetAt(i).Key is { } key
                    ? key.Length == 0 || key.AsSpan().IndexOfAny('.', '[') >= 0
                        ? $"{path}[\"{key.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"]"
                        : path.Length == 0
                            ? key
                            : $"{path}.{key}"
                    : $"{path}[{i}]"), visit);
            }),

        ["READ-JSON", """
            ( fileid -- json flag )

            Reads the next JSON value from the open file fileid, and leaves a handle to it, as S>JSON does, and true, or 0 and false at the end of the file.
            It reads up to the end of the value and no further, so a file of JSON lines, or any run of values, is read a value at a time:

                S\" {\"station\":\"ws-07\",\"temp\":21}\n{\"station\":\"ws-12\",\"temp\":-3}\n" S>FILE VALUE READINGS
                READINGS READ-JSON . VALUE FIRST  \ -1
                S" station" FIRST JSON$@ TYPE  \ ws-07
                READINGS READ-JSON . VALUE SECOND  \ -1
                S" temp" SECOND JSON@ .  \ -3
                READINGS READ-JSON . .  \ 0 0
                FIRST FREE THROW  SECOND FREE THROW  READINGS CLOSE-FILE THROW

            What comes after the value stays in the file, so a program can read some of a file as JSON and the rest another way, or stop as soon as it has what it needs.
            The spaces and line breaks before a value are skipped, and so is a byte order mark at the start.
            It reads the characters that fileid gives, so a file opened without BIN is read as UTF-8, while a socket, a pipe or OPEN-GUNZIP gives bytes, and needs OPEN-TEXT over it first, as EACH-LINE does.
            It reads arrays and objects nested up to 1000 deep, as S>JSON does.
            It throws exception -270 if the text isn't valid JSON, with the line and column counted from where it started reading, -39 if the file ends partway through a value, and -59 if one value is longer than a string can hold.
            It throws exception -37 if it can't read the file.

            READ-JSON is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-JSON-VALUE, EACH-JSON-ITEM, S>JSON, OPEN-TEXT, FREE
            """,
            Lifetime.Caller("The handle", "FREE"),
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var id = state.Stack.Pop();

                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
                }

                if (new JsonStream(state, file).Next(out var value, out var found) is Error error) {
                    return error;
                }

                state.Stack.Push(found ? state.Memory.Hand(new Json(value)) : 0, Flag(found));

                return Result.Ok;
            }),

        ["EACH-JSON-VALUE", """
            ( fileid xt -- )

            Reads the rest of the open file fileid as a run of JSON values, such as a file of JSON lines, and runs the word with the execution token xt on each.
            The word takes ( json -- ), a handle to the value like the one S>JSON leaves:

                S\" {\"station\":\"ws-07\",\"temp\":21}\n{\"station\":\"ws-12\",\"temp\":-3}\n" S" readings.jsonl" SPIT-FILE
                : .READING ( json -- )  S" station" 2 PICK JSON$@ TYPE ." : " S" temp" ROT JSON@ . CR ;
                S" readings.jsonl" R/O OPEN-FILE THROW VALUE READINGS
                READINGS ' .READING EACH-JSON-VALUE
                \ ws-07: 21
                \ ws-12: -3
                READINGS CLOSE-FILE THROW

            It holds one value at a time, so a file of any size needs only as much memory as its biggest value.
            The word can also use what's under the handle on the stack, as with EACH-LINE, so this adds up the temperatures:

                : ADD-TEMP ( n1 json -- n2 )  S" temp" ROT JSON@ + ;
                S" readings.jsonl" R/O OPEN-FILE THROW TO READINGS
                0 READINGS ' ADD-TEMP EACH-JSON-VALUE .  \ 18
                READINGS CLOSE-FILE THROW

            It reads each value as READ-JSON does, and the line and column in an error count from where it started reading, so for a whole file they're the file's own.
            It throws the exceptions that READ-JSON throws.

            EACH-JSON-VALUE is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-JSON, EACH-JSON-ITEM, EACH-LINE, S>JSON
            """,
            Lifetime.Lent("JSON", "freed"),
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stack = state.Stack;

                if (stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var token = stack.Pop();
                var id = stack.Pop();

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
                }

                return new JsonStream(state, file).Each(visit);
            }),

        ["EACH-JSON-ITEM", """
            ( addr u fileid xt -- )

            Reads the rest of the open file fileid as JSON, and runs the word with the execution token xt on each item of the array, or each value in the object, at the path addr u, without holding the rest of the file.
            The word takes ( addr2 u2 json -- ), the path to the item from the outside of the value, as EACH-JSON gives it, and a handle to the item, whose own paths start inside it:

                S\" {\"station\":\"ws-07\",\"readings\":[{\"temp\":21},{\"temp\":-3},{\"temp\":17}]}" S" year.json" SPIT-FILE
                : .READING ( addr u json -- )  >R TYPE ." : " S" temp" R> JSON@ . CR ;
                S" year.json" R/O OPEN-FILE THROW VALUE YEAR
                S" readings" YEAR ' .READING EACH-JSON-ITEM
                \ readings[0]: 21
                \ readings[1]: -3
                \ readings[2]: 17
                YEAR CLOSE-FILE THROW

            So a document too big to read whole, such as a year of readings from a weather station, is read an item at a time, and the rest of it is checked as it's read but not kept.
            The path is written as S>JSON explains, and [*] in it stands for each item of an array, so this goes through the readings of every station in a list of them:

                S\" [{\"readings\":[{\"temp\":4}]},{\"readings\":[{\"temp\":9},{\"temp\":12}]}]" S" network.json" SPIT-FILE
                S" network.json" R/O OPEN-FILE THROW TO YEAR
                S" [*].readings" YEAR ' .READING EACH-JSON-ITEM
                \ [0].readings[0]: 4
                \ [1].readings[0]: 9
                \ [1].readings[1]: 12
                YEAR CLOSE-FILE THROW

            A file of JSON lines is a run of values, and the word runs on the items at the path in each of them, as READ-JSON reads them.
            If an object has the same key twice, it goes through what each of them holds.
            It throws exception -272 if a value has nothing at the path, -12 if what's there is neither an array nor an object, and -271 if the path isn't written the way S>JSON explains.
            It throws the exceptions that READ-JSON throws as well, and an item, like a value, can be at most as long as a string.

            EACH-JSON-ITEM is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-JSON, EACH-JSON-VALUE, READ-JSON, S>JSON
            """,
            Lifetime.Lent(("path", "lasts until the word ends"), ("JSON", "is freed as the word ends")),
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stack = state.Stack;

                if (stack.Count < 4) {
                    return Errors.Underflow(4);
                }

                var token = stack.Pop();
                var id = stack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
                }

                return new JsonStream(state, file).Items(ReadText(state, address, length).ToString(), visit);
            }),

        ["JSON-TYPE", """
            ( addr u json -- n )

            Leaves a number for the kind of value at the path addr u in the JSON: JSON-NULL, JSON-BOOLEAN, JSON-NUMBER, JSON-STRING, JSON-ARRAY or JSON-OBJECT.

                S\" {\"id\":7,\"tags\":[]}" S>JSON VALUE DOC
                S" id" DOC JSON-TYPE JSON-NUMBER = .  \ -1

            CASE can choose what to do for each kind:

                : KIND ( addr u -- )  DOC JSON-TYPE CASE  JSON-NUMBER OF ." a number" ENDOF  JSON-ARRAY OF ." an array" ENDOF  ." something else"  ENDCASE ;
                S" tags" KIND  \ an array

            It throws exception -272 if there's no value at the path, and -271 if the path isn't written the way S>JSON explains.

            JSON-TYPE is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON?, JSON-NULL, JSON-BOOLEAN, JSON-NUMBER, JSON-STRING, JSON-ARRAY, JSON-OBJECT
            """
        ] =
            Reading(3, (state, value, _) => {
                state.Stack.Push(value switch {
                    null => 1,
                    bool => 2,
                    JsonNumber => 3,
                    string => 4,
                    List<object?> => 5,
                    _ => 6,
                });

                return Result.Ok;
            }),

        ["JSON-NULL", """
            ( -- n )

            Leaves the number that JSON-TYPE gives for null, which is 1.

                S" [0]" S" [null]" S>JSON JSON-TYPE JSON-NULL = .  \ -1

            JSON-NULL is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-TYPE
            """
        ] =
            Constant(1),

        ["JSON-BOOLEAN", """
            ( -- n )

            Leaves the number that JSON-TYPE gives for true and false, which is 2.

                S" [0]" S" [false]" S>JSON JSON-TYPE JSON-BOOLEAN = .  \ -1

            JSON@ reads true as -1 and false as 0.

            JSON-BOOLEAN is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-TYPE, JSON@
            """
        ] =
            Constant(2),

        ["JSON-NUMBER", """
            ( -- n )

            Leaves the number that JSON-TYPE gives for a number, which is 3.

                S" [0]" S" [4.5]" S>JSON JSON-TYPE JSON-NUMBER = .  \ -1

            JSON@ reads whole numbers, and JSONF@ reads any number.

            JSON-NUMBER is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-TYPE, JSON@, JSONF@
            """
        ] =
            Constant(3),

        ["JSON-STRING", """
            ( -- n )

            Leaves the number that JSON-TYPE gives for a string, which is 4.

                S" [0]" S\" [\"hi\"]" S>JSON JSON-TYPE JSON-STRING = .  \ -1

            JSON-STRING is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-TYPE, JSON$@
            """
        ] =
            Constant(4),

        ["JSON-ARRAY", """
            ( -- n )

            Leaves the number that JSON-TYPE gives for an array, which is 5.

                S" [0]" S" [[]]" S>JSON JSON-TYPE JSON-ARRAY = .  \ -1

            JSON-ARRAY is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-TYPE, JSON-COUNT
            """
        ] =
            Constant(5),

        ["JSON-OBJECT", """
            ( -- n )

            Leaves the number that JSON-TYPE gives for an object, which is 6.

                S" [0]" S" [{}]" S>JSON JSON-TYPE JSON-OBJECT = .  \ -1

            JSON-OBJECT is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON-TYPE, JSON-COUNT, JSON-KEY@
            """
        ] =
            Constant(6),

        ["JSON>S", """
            ( addr u json -- addr2 u2 )

            Leaves the value at the path addr u in the JSON as JSON text, without spaces or line breaks.

                S\" { \"point\": { \"x\": 1, \"y\": 2 } }" S>JSON VALUE DOC
                S" point" DOC JSON>S TYPE  \ {"x":1,"y":2}

            Numbers keep the text they had, so a number too big for JSON@ comes out whole, ready for S>B?:

                S" [0]" S" [123456789012345678901234567890]" S>JSON JSON>S TYPE  \ 123456789012345678901234567890

            JSON-TEXT adds the text to JSON that you're writing.
            It throws exception -272 if there's no value at the path, and -271 if the path isn't written the way S>JSON explains.

            JSON>S is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>JSON, JSON$@, JSON-TEXT
            """,
            Lifetime.ShortLived()
        ] =
            Reading(3, (state, value, _) => {
                var builder = new StringBuilder();

                if (!Json.TryWrite(builder, value)) {
                    return Errors.Overflow();
                }

                if (state.Transient(builder.ToString(), out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["JSON{", """
            ( $addr -- )

            Starts an object at the end of the string kept in the variable at $addr, which works like the ones $! and $+! keep.
            JSON-KEY gives each value in the object its key, and }JSON ends it:

                VARIABLE OUT
                OUT JSON{  S" name" OUT JSON-KEY S" Ada" OUT JSON$  S" born" OUT JSON-KEY 1815 OUT JSON#  OUT }JSON
                OUT $@ TYPE  \ {"name":"Ada","born":1815}

            The words that write JSON put in the commas, and keep track of the arrays and objects that are still open.
            They throw exception -270 if what they'd add doesn't belong there, such as a value in an object without a key, or }JSON where an array has to end.
            The string holds one value outside of any array or object, unless a line break comes before the next one.
            Give back its memory with $FREE when you've finished with it.
            To write a document too big for a string, WRITE-JSON writes what's built so far to a file and empties the variable, and the words go on from where they were.

            JSON{ is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: }JSON, JSON-KEY, JSON[, JSON$, JSON#, WRITE-JSON, $@, $FREE
            """
        ] =
            Take((state, variable) => Emit(state, variable, JsonPart.Object, "{")),

        ["}JSON", """
            ( $addr -- )

            Ends the object that JSON{ started in the string kept in the variable at $addr.

                VARIABLE OUT
                OUT JSON{ OUT }JSON
                OUT $@ TYPE  \ {}

            It throws exception -270 if an array has to end first, if no object is open, or if the last key has no value yet.

            }JSON is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON{, ]JSON
            """
        ] =
            Take((state, variable) => Emit(state, variable, JsonPart.EndObject, "}")),

        ["JSON[", """
            ( $addr -- )

            Starts an array at the end of the string kept in the variable at $addr.
            The words that write values add its items, and ]JSON ends it:

                VARIABLE OUT
                OUT JSON[  1 OUT JSON#  2 OUT JSON#  S" three" OUT JSON$  OUT ]JSON
                OUT $@ TYPE  \ [1,2,"three"]

            It throws exception -270 if an array can't go there, as JSON{ explains.

            JSON[ is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ]JSON, JSON{, JSON$, JSON#
            """
        ] =
            Take((state, variable) => Emit(state, variable, JsonPart.Array, "[")),

        ["]JSON", """
            ( $addr -- )

            Ends the array that JSON[ started in the string kept in the variable at $addr.

                VARIABLE OUT
                OUT JSON[ OUT ]JSON
                OUT $@ TYPE  \ []

            It throws exception -270 if an object has to end first, or if no array is open.

            ]JSON is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON[, }JSON
            """
        ] =
            Take((state, variable) => Emit(state, variable, JsonPart.EndArray, "]")),

        ["JSON-KEY", """
            ( addr u $addr -- )

            Adds a key to the object that's open in the string kept in the variable at $addr.
            The next value in the object goes with that key:

                VARIABLE OUT
                OUT JSON{  S" ok" OUT JSON-KEY TRUE OUT JSON-FLAG  OUT }JSON
                OUT $@ TYPE  \ {"ok":true}

            It writes the key the way JSON$ writes a string.
            It throws exception -270 if no object is open, or if the key before it has no value yet.

            JSON-KEY is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON{, JSON$, JSON-KEY@
            """
        ] =
            Quoted(JsonPart.Key, ":"),

        ["JSON$", """
            ( addr u $addr -- )

            Adds the string addr u, as a JSON string, to the JSON in the string kept in the variable at $addr.

                VARIABLE OUT
                OUT JSON[  S\" say \"hi\"" OUT JSON$  OUT ]JSON
                OUT $@ TYPE  \ ["say \"hi\""]

            It puts a \ before " and \, and writes line breaks, tabs and the other control characters as escapes such as \n.
            Other characters, such as é, go in as they are.
            It throws exception -270 if a value can't go there, as JSON{ explains.

            JSON$ is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON#, JSON-KEY, JSON$@, JSON{, JSON[
            """
        ] =
            Quoted(JsonPart.Value, ""),

        ["JSON#", """
            ( n $addr -- )

            Adds the number n to the JSON in the string kept in the variable at $addr.

                VARIABLE OUT
                OUT JSON[  -3 OUT JSON#  OUT ]JSON
                OUT $@ TYPE  \ [-3]

            It writes the number in decimal whatever BASE is, because numbers in JSON are decimal.
            It throws exception -270 if a value can't go there, as JSON{ explains.

            JSON# is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSONF#, JSON$, JSON-FLAG, JSON@
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var variable = state.Stack.Pop();

                return Emit(state, variable, JsonPart.Value, state.Stack.Pop().ToString(CultureInfo.InvariantCulture));
            }),

        ["JSONF#", """
            ( $addr -- ) ( F: r -- )

            Adds the number r from the float stack to the JSON in the string kept in the variable at $addr.

                VARIABLE OUT
                OUT JSON[  2.5E0 OUT JSONF#  1E100 OUT JSONF#  OUT ]JSON
                OUT $@ TYPE  \ [2.5,1E+100]

            It writes as few digits as JSONF@ needs to read back the same number.
            It throws exception -270 for NaN and infinity, which JSON doesn't have, or if a value can't go there, as JSON{ explains.

            JSONF# is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON#, JSONF@
            """
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                var variable = state.Stack.Pop();
                var number = state.Floats.Pop();

                if (!double.IsFinite(number)) {
                    return new Error(Errors.InvalidJson, "Requires a finite number, because JSON has no NaN or infinity.");
                }

                return Emit(state, variable, JsonPart.Value, number.ToString("R", CultureInfo.InvariantCulture));
            }),

        ["JSON-FLAG", """
            ( flag $addr -- )

            Adds true or false to the JSON in the string kept in the variable at $addr: false if the flag is 0, and true if it's anything else.

                VARIABLE OUT
                OUT JSON[  TRUE OUT JSON-FLAG  0 OUT JSON-FLAG  OUT ]JSON
                OUT $@ TYPE  \ [true,false]

            It throws exception -270 if a value can't go there, as JSON{ explains.

            JSON-FLAG is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON#, JSON$, JSON@
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var variable = state.Stack.Pop();

                return Emit(state, variable, JsonPart.Value, state.Stack.Pop() == 0 ? "false" : "true");
            }),

        ["JSON-TEXT", """
            ( addr u $addr -- )

            Adds the JSON text in the string addr u, as one value, to the JSON in the string kept in the variable at $addr.
            It writes null, a number too big for a cell, or a part of other JSON that JSON>S gave:

                VARIABLE OUT
                OUT JSON[  S" null" OUT JSON-TEXT  S\" {\"x\": 1}" OUT JSON-TEXT  OUT ]JSON
                OUT $@ TYPE  \ [null,{"x": 1}]

            It leaves out the spaces and line breaks at the start and end of the text, but keeps the ones inside it.
            It throws exception -270 if the text isn't one valid JSON value, or if a value can't go there, as JSON{ explains.

            JSON-TEXT is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON>S, JSON$, JSON{
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var variable = state.Stack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var text = ReadText(state, address, length);

                if (Json.Parse(text, out _) is Error error) {
                    return error;
                }

                return Emit(state, variable, JsonPart.Value, text.Trim(" \t\n\r\uFEFF").ToString());
            }),

        ["WRITE-JSON", """
            ( $addr fileid -- ior )

            Writes the JSON built so far in the string kept in the variable at $addr to the open file fileid, and empties the variable, so the words that write JSON go on from where they were.
            A document too big for a string is written a part at a time as it's built:

                VARIABLE OUT
                S" readings.json" W/O CREATE-FILE THROW VALUE SAVED
                : READING ( n -- )  OUT JSON{  S" temp" OUT JSON-KEY OUT JSON#  OUT }JSON  OUT SAVED WRITE-JSON THROW ;
                OUT JSON[  21 READING  -3 READING  OUT ]JSON  OUT SAVED WRITE-JSON THROW
                SAVED CLOSE-FILE THROW
                S" readings.json" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ [{"temp":21},{"temp":-3}]

            When what it writes ends a value that isn't inside an array or an object, it writes a line feed after it, and the next value can start, so values written one after another make a file of JSON lines, as Go's json.Encoder writes them:

                S" readings.jsonl" W/O CREATE-FILE THROW TO SAVED
                21 READING  -3 READING
                SAVED CLOSE-FILE THROW
                S" readings.jsonl" SLURP-FILE  2DUP TYPE  DROP FREE THROW
                \ {"temp":21}
                \ {"temp":-3}
                OUT $FREE

            The ior is 0 if it worked or -75 if it didn't, as WRITE-FILE's is, and when it isn't 0 the variable keeps what it held.
            WRITE-JSON keeps track of the arrays and objects that are still open, so change the variable only with the words that write JSON between writes.

            WRITE-JSON is in the JSON word list, so type ALSO JSON before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JSON{, JSON[, WRITE-FILE, READ-JSON, $FREE
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stack = state.Stack;

                if (stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var id = stack.Pop();
                var variable = stack.Pop();
                var memory = state.Memory;

                if (!memory.Contains(variable)) {
                    return Errors.Address();
                }

                if (GetStringBuffer(state, variable, out var buffer, out _) is Error invalid) {
                    return invalid;
                }

                var length = buffer == 0 ? 0 : (int)memory[buffer];

                if (buffer == 0 || !memory.TryGetHandle<JsonWriter>(buffer, out var writer) || writer.Length > length) {
                    writer = new JsonWriter();
                }

                if (length > writer.Length) {
                    writer.Scan(memory.Span(buffer + 1 + writer.Length, (int)(length - writer.Length)));
                }

                var ended = writer.Ended;
                var ior = -75L;

                if (state.TryGetFile(id, out var file)) {
                    var cells = ended ? ArrayPool<long>.Shared.Rent(length + 1) : null;

                    try {
                        if (cells is not null) {
                            memory.Span(buffer + 1, length).CopyTo(cells);
                            cells[length] = '\n';
                            file.Write(cells.AsSpan(0, length + 1));
                        }
                        else if (length > 0) {
                            file.Write(memory.Span(buffer + 1, length));
                        }

                        ior = 0;
                    }
                    catch (Refusal refusal) {
                        ior = state.Ior(refusal.Error);
                    }
                    catch (Interruption interruption) {
                        return interruption.Error;
                    }
                    catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException or ObjectDisposedException) {
                        ior = state.Ior(Transfer(-75, id, file, writes: true, exception));
                    }
                    finally {
                        if (cells is not null) {
                            ArrayPool<long>.Shared.Return(cells);
                        }
                    }
                }
                else {
                    ior = state.Ior(state.Unopened(-75, id));
                }

                if (ior == 0 && buffer != 0) {
                    memory[buffer] = 0;
                    writer.Drain(ended);
                    memory.Attach(buffer, writer);
                }

                stack.Push(ior);

                return Result.Ok;
            }),
    };

    [Inline]
    private static Word Document(int depth, Func<State, Json, string, Result> action) => new(state =>
        PopDocument(state, depth, out var json, out var path) is Error error ? error : action(state, json, path));

    [Inline]
    private static Word Reading(int depth, Func<State, object?, string, Result> action) => new(state => {
        if (PopDocument(state, depth, out var json, out var path) is Error error) {
            return error;
        }

        return json.Find(path, out var value) is Error missing ? missing : action(state, value, path);
    });

    private static Result PopDocument(State state, int depth, out Json json, out string path) {
        json = null!;
        path = "";

        if (state.Stack.Count < depth) {
            return Errors.Underflow(depth);
        }

        var handle = state.Stack.Pop();
        var valid = TryPopRegion(state, out var address, out var length);

        if (!state.Memory.TryGetHandle<Json>(handle, out var found)) {
            return new Error(Errors.InvalidHandle, "Requires JSON from S>JSON.");
        }

        if (!valid) {
            return Errors.Range();
        }

        json = found;
        path = ReadText(state, address, length).ToString();

        return Result.Ok;
    }

    private static Error? TooManyDigits(string path, JsonNumber number) {
        var text = number.Text;

        if (text.Length <= Json.MaxDigits) {
            return null;
        }

        var digits = 0;

        foreach (var c in text) {
            digits += char.IsAsciiDigit(c) ? 1 : 0;
        }

        return digits > Json.MaxDigits ? new Error(Errors.OutOfRange, $"Requires {Json.Where(path)} to have at most {Json.MaxDigits} digits, not {digits}.") : null;
    }

    private static Word Quoted(JsonPart part, string after) => new(state => {
        if (state.Stack.Count < 3) {
            return Errors.Underflow(3);
        }

        var variable = state.Stack.Pop();

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        var builder = new StringBuilder();

        Json.Quote(builder, ReadText(state, address, length));

        return Emit(state, variable, part, builder.Append(after).ToString());
    });

    private static Result Emit(State state, long variable, JsonPart part, string text) {
        var memory = state.Memory;

        if (!memory.Contains(variable)) {
            return Errors.Address();
        }

        if (GetStringBuffer(state, variable, out var buffer, out var size) is Error invalid) {
            return invalid;
        }

        var length = buffer == 0 ? 0 : memory[buffer];

        if (buffer == 0 || !memory.TryGetHandle<JsonWriter>(buffer, out var writer) || writer.Length > length) {
            writer = new JsonWriter();
        }

        if (length > writer.Length) {
            writer.Scan(memory.Span(buffer + 1 + writer.Length, (int)(length - writer.Length)));
        }

        var open = writer.Open.Count > 0 ? writer.Open.Peek() : '\0';
        var value = part is JsonPart.Value or JsonPart.Object or JsonPart.Array;
        var problem = part switch {
            JsonPart.Key when open != '{' => "Requires JSON{ before JSON-KEY, because keys go in objects.",
            JsonPart.Key or JsonPart.EndObject when writer.Significant == ':' => "Requires a value after each key.",
            JsonPart.EndObject when open != '{' => open == '[' ? "Requires ]JSON to end the array first." : "Requires JSON{ before }JSON.",
            JsonPart.EndArray when open != '[' => open == '{' ? "Requires }JSON to end the object first." : "Requires JSON[ before ]JSON.",
            _ when value && open == '{' && writer.Significant != ':' => "Requires JSON-KEY before each value in an object.",
            _ when value && open == '\0' && length > 0 && writer.Last is not (' ' or '\t' or '\n' or '\r') => "Requires an array or an object to hold more than one value.",
            _ => null,
        };

        if (problem is not null) {
            return new Error(Errors.InvalidJson, problem);
        }

        var comma = open != '\0' && part is not (JsonPart.EndObject or JsonPart.EndArray) && writer.Significant is not ('[' or '{' or ':' or ',');

        if (Reserve(state, variable, ref buffer, size, 2 + length + text.Length) is Error full) {
            return full;
        }

        var start = buffer + 1 + length;
        var added = 0L;

        if (comma) {
            memory[start + added++] = ',';
        }

        added += memory.Store(start + added, text);
        memory[buffer] = length + added;

        writer.Scan(memory.Span(start, (int)added));
        memory.Attach(buffer, writer);

        return Result.Ok;
    }
}

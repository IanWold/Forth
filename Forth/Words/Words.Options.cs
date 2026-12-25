using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet OptionWords() => new("Options") {
        ["SWITCH", """
            ( addr1 u1 addr2 u2 "name" -- )

            Declares a command-line option that turns something on, such as -v for more detail, and makes a word that leaves -1 once PARSE-OPTIONS has found the option, or 0 if it hasn't.
            The first string says what the option is for, and the second has its forms, with spaces between them.

                S" Print more detail" S" -v --verbose" SWITCH VERBOSE
                PARSE-OPTIONS
                VERBOSE .  \ 0

            When you run ians-forth tool.fth -v or ians-forth tool.fth --verbose, VERBOSE leaves -1 in tool.fth.
            Forms usually follow the style of GNU's tools, with a - and a letter, or -- and a word, and an option can have as many as it needs.
            What the option is for is what --help prints beside its forms.
            It throws exception -24 if a form doesn't start with -, or has = in it.

            SWITCH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PARSE-OPTIONS, NUMBER-OPTION, TEXT-OPTION, DURATION-OPTION, .USAGE
            """
        ] =
            Defining((state, name) => DeclareOption(state, name, OptionKind.Switch)),

        ["NUMBER-OPTION", """
            ( addr1 u1 n addr2 u2 "name" -- )

            Declares a command-line option that takes a number, and makes a word that leaves the number, or n if the option isn't given.
            The first string says what the option is for, and the second has its forms, with spaces between them.

                S" Port to listen on" 8080 S" -p --port" NUMBER-OPTION PORT
                PARSE-OPTIONS
                PORT .  \ 8080

            When you run ians-forth server.fth --port 9000, PORT leaves 9000 in server.fth.
            The number follows the option after a space, or after an = as in --port=9000.
            It's read as S>N? reads numbers, so -5 and $FF work too, but always in decimal, whatever BASE is.
            PARSE-OPTIONS stops the program if what follows the option isn't a number.
            It throws exception -24 if a form doesn't start with -, or has = in it.

            NUMBER-OPTION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PARSE-OPTIONS, SWITCH, DURATION-OPTION, TEXT-OPTION, S>N?
            """
        ] =
            Defining((state, name) => DeclareOption(state, name, OptionKind.Number)),

        ["DURATION-OPTION", """
            ( addr1 u1 n addr2 u2 "name" -- )

            Declares a command-line option that takes a duration, such as 30s or 1h30m, and makes a word that leaves it in milliseconds, or n if the option isn't given.
            The first string says what the option is for, and the second has its forms, with spaces between them.

                S" How long to wait for an answer" 30000 S" -w --wait" DURATION-OPTION WAIT
                PARSE-OPTIONS
                WAIT .  \ 30000

            When you run ians-forth fetch.fth --wait 2m, WAIT leaves 120000 in fetch.fth.
            The duration is read as S>DURATION? reads it, and --help shows the default as DURATION>S writes it.
            Milliseconds are what MS waits for, and what HTTP-TIMEOUT counts in.
            PARSE-OPTIONS stops the program if what follows the option isn't a duration, or is one below zero, such as -5s.
            It throws exception -24 if a form doesn't start with -, or has = in it.

            DURATION-OPTION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PARSE-OPTIONS, NUMBER-OPTION, S>DURATION?, DURATION>S
            """
        ] =
            Defining((state, name) => DeclareOption(state, name, OptionKind.Duration)),

        ["TEXT-OPTION", """
            ( addr1 u1 addr2 u2 addr3 u3 "name" -- )

            Declares a command-line option that takes text, and makes a word that leaves the text, or the second string if the option isn't given.
            The first string says what the option is for, and the third has its forms, with spaces between them.

                S" Greeting to use" S" Hello" S" -g --greeting" TEXT-OPTION GREETING
                PARSE-OPTIONS
                GREETING TYPE  \ Hello

            When you run ians-forth greet.fth --greeting Hi, GREETING leaves Hi in greet.fth.
            The text follows the option after a space, or after an = as in --greeting=Hi.
            It lasts as long as the program does, so there's no need to copy it.
            It throws exception -24 if a form doesn't start with -, or has = in it.

            TEXT-OPTION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PARSE-OPTIONS, SWITCH, NUMBER-OPTION
            """
        ] =
            Defining((state, name) => DeclareOption(state, name, OptionKind.Text)),

        ["PARSE-OPTIONS", """
            ( -- )

            Reads the options that SWITCH, NUMBER-OPTION, DURATION-OPTION and TEXT-OPTION declared from the command-line arguments, and uses them up, leaving the other arguments for NEXT-ARG.

                S" Print more detail" S" -v --verbose" SWITCH VERBOSE
                S" Port to listen on" 8080 S" -p --port" NUMBER-OPTION PORT
                PARSE-OPTIONS
                VERBOSE . PORT .  \ 0 8080

            When you run ians-forth server.fth notes.txt --port=9000 -v, VERBOSE leaves -1 and PORT leaves 9000 in server.fth, and NEXT-ARG leaves notes.txt.
            Options can come before, between or after the other arguments, and everything after -- is left for NEXT-ARG, even if it starts with -.
            When an option is given twice, the last one counts.
            Each option needs a - of its own, so -v -q can't be written as -vq.
            Once it has run, the arguments that are left are the program's, so Ian's Forth doesn't run them as programs after the program ends, as a built command doesn't.

            With -h or --help, it prints the usage, as .USAGE does, and leaves Ian's Forth with exit status 0.
            For options that weren't declared, values that are missing or wrong, or an option that MANDATORY marked and that isn't given, it prints each problem and then the usage on standard error, and leaves with exit status 2, as other command-line programs do.
            A program that declares -h or --help itself gets them instead, so it can print more, such as what its other arguments are, before .USAGE.

            PARSE-SETTINGS reads settings from a file and environment variables too, and PARSE-OPTIONS does what it does with neither.

            PARSE-OPTIONS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SWITCH, NUMBER-OPTION, DURATION-OPTION, TEXT-OPTION, PARSE-SETTINGS, MANDATORY, .USAGE, NEXT-ARG
            """
        ] =
            new(state => ParseSettings(state, "", "")),

        ["PARSE-SETTINGS", """
            ( addr1 u1 addr2 u2 -- )

            Reads the settings that SWITCH, NUMBER-OPTION, DURATION-OPTION and TEXT-OPTION declared from the JSON file that the first string names, then from environment variables whose names start with the second, and then from the command line, as PARSE-OPTIONS does, each overriding the one before.

                S" How many days to show" 3 S" -d --days" NUMBER-OPTION DAYS
                S" tides.json" S" TIDES" PARSE-SETTINGS
                DAYS .  \ 3

            A setting's name comes from its long form, so --days is "days" in the file and TIDES_DAYS in the environment.
            With {"days": 7} in tides.json, DAYS leaves 7, with TIDES_DAYS=2 as well it leaves 2, and with --days 5 too it leaves 5.
            An option with only short forms, such as -v, comes from the command line alone.

            In the file, a number is a JSON number, a switch is true or false, a duration is a string such as "30m", text is a string, and null counts as not given.
            Keys that aren't settings are left alone, so a newer file still works with an older program.
            In the environment, a switch is 1, 0, true or false, and a variable that's empty counts as not given.

            It adds a --config option, as it adds --help, which names a file to read instead, as TIDES_CONFIG does.
            It's fine for tides.json not to be there, but the file that --config names has to be.
            The file can be at most 1 MiB, 1,048,576 bytes, and one that's bigger is a problem with the settings, as a wrong value is, rather than something to read into memory.
            An empty string for the file reads no file and adds no --config, and an empty prefix reads no environment variables.

            It uses up the options and answers --help as PARSE-OPTIONS does.
            For values that are wrong in the file, the environment or the command line, or an option that MANDATORY marked and that none of them gives, it prints each problem and then the usage on standard error, and leaves with exit status 2.

            PARSE-SETTINGS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PARSE-OPTIONS, MANDATORY, USAGE-ERROR, .USAGE, CONFIG-DIR
            """
        ] =
            Regions((state, file, fileLength, prefix, prefixLength) =>
                ParseSettings(state, ReadText(state, file, fileLength).ToString(), ReadText(state, prefix, prefixLength).ToString())),

        ["MANDATORY", """
            ( -- )

            Marks the option declared last as one that has to be given, so PARSE-OPTIONS or PARSE-SETTINGS stops the program if it isn't.

                S" The tide station's id, such as 9414290" S" " S" -s --station" TEXT-OPTION STATION  MANDATORY

            When you run ians-forth tides.fth without --station, PARSE-OPTIONS prints Requires --station. and then the usage on standard error, and leaves with exit status 2.
            With PARSE-SETTINGS, the file or an environment variable can give it instead.
            The usage says (required) beside the option rather than its default.
            It throws exception -24 if no option has been declared yet, or if the last one is a SWITCH, which is never required.

            MANDATORY isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PARSE-OPTIONS, PARSE-SETTINGS, TEXT-OPTION, NUMBER-OPTION, DURATION-OPTION
            """
        ] =
            new(state => {
                if (state.Options is not [.., var last]) {
                    return Errors.Argument("Requires an option to mark, declared before MANDATORY.");
                }

                if (last.Kind == OptionKind.Switch) {
                    return Errors.Argument("Requires an option that takes a value, since a switch is never required.");
                }

                last.Mandatory = true;

                return Result.Ok;
            }),

        ["USAGE-ERROR", """
            ( addr u -- )

            Prints the string and then the usage that .USAGE prints on standard error, and leaves Ian's Forth with exit status 2, as PARSE-OPTIONS does when an option is wrong.

                S" How many days to show" 3 S" -d --days" NUMBER-OPTION DAYS
                PARSE-OPTIONS
                : CHECK-DAYS ( -- )  DAYS 1 15 WITHIN 0= IF DAYS S" --days needs a number from 1 to 14, not %d." FORMAT USAGE-ERROR THEN ;
                CHECK-DAYS

            It's for what the options can't check themselves, such as a number that's out of range, or an argument that's missing or that the program doesn't expect.
            Exit status 2 is what command-line programs leave when they're used wrongly, so a script that runs the program can tell a mistake in how it was run from a failure.

            USAGE-ERROR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: .USAGE, PARSE-OPTIONS, PARSE-SETTINGS, (BYE)
            """
        ] =
            Text((state, message) => {
                state.WriteErrors([message, "", .. Usage(state)]);
                return new Bye(2);
            }),

        ["EXECUTABLE-PATH", """
            ( -- addr u )

            Leaves the full path of what's running the program: ians-forth itself, or the command that ians-forth --build made.

                EXECUTABLE-PATH NIP 0> .  \ -1

            A program's tests use it to run the program with arguments, as someone would, and to check what it prints.
            In tides-test.fth, EXECUTABLE-PATH S" tides.fth" PROGRAM-PATH S" --days=5" 3 RUN runs tides.fth with --days=5, and leaves what it printed.
            In a built command, the command runs its own program, so its tests give it only the arguments.

            EXECUTABLE-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RUN, RUN-ERRORS, PROGRAM-PATH, ARG
            """,
            Lifetime.Permanent()
        ] =
            new(state => {
                var address = state.Permanent(Environment.ProcessPath ?? "", out var length);
                state.Stack.Push(address, length);
                return Result.Ok;
            }),

        [".USAGE", """
            ( -- )

            Prints the options that SWITCH, NUMBER-OPTION, DURATION-OPTION and TEXT-OPTION declared, with what each one is for and its default, as --help does.

                S" Print more detail" S" -v --verbose" SWITCH VERBOSE
                S" Port to listen on" 8080 S" -p --port" NUMBER-OPTION PORT
                .USAGE  \ Options:
                \   -v, --verbose  Print more detail
                \   -p, --port=N   Port to listen on (default 8080)
                \   -h, --help     Print this help

            N stands for a number, DURATION for a duration and TEXT for text, and defaults of 0 or empty text aren't shown.

            PARSE-OPTIONS prints the usage itself for --help, and when an option is wrong.
            To say more with --help, such as what a program's other arguments are, declare -h and --help yourself and print the rest before .USAGE:

                S" Print this help" S" -h --help" SWITCH HELP?
                : USAGE ( -- )  ." Usage: greet [options] NAME..." CR CR .USAGE ;
                PARSE-OPTIONS  HELP? [IF] USAGE BYE [THEN]

            .USAGE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PARSE-OPTIONS, SWITCH, NUMBER-OPTION, DURATION-OPTION, TEXT-OPTION
            """
        ] =
            new(state => {
                foreach (var line in Usage(state)) {
                    state.Output.WriteLine(line);
                }

                return Result.Ok;
            }),
    };

    private static Result DeclareOption(State state, string name, OptionKind kind) {
        var depth = kind switch {
            OptionKind.Switch => 4,
            OptionKind.Text => 6,
            _ => 5,
        };

        if (state.Stack.Count < depth) {
            return Errors.Underflow(depth);
        }

        var forms = PopText(state);
        var text = kind == OptionKind.Text ? PopText(state) : "";
        var number = kind is OptionKind.Number or OptionKind.Duration ? state.Stack.Pop() : 0;
        var description = PopText(state);

        if (forms is null || text is null || description is null) {
            return Errors.Range();
        }

        var split = forms.Replace(',', ' ').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (split.Length == 0) {
            return Errors.Argument("Requires at least one form for the option, such as -v or --verbose.");
        }

        foreach (var form in split) {
            if (form is not ['-', _, ..] or "--" || form.Contains('=')) {
                return Errors.Argument($"Requires forms that start with - and have no = in them, such as -v or --verbose, not {form}.");
            }
        }

        var address = state.Memory.Here;
        var source = $"{kind switch {
            OptionKind.Switch => "SWITCH",
            OptionKind.Number => "NUMBER-OPTION",
            OptionKind.Duration => "DURATION-OPTION",
            _ => "TEXT-OPTION",
        }} {name}";

        if (kind == OptionKind.Text) {
            var placed = state.Permanent(text, out var length);

            state.Define(name, new DoubleValue(address) { Source = source });
            state.Memory.Add(length);
            state.Memory.Add(placed);
        }
        else {
            state.Define(name, new Value(address) { Source = source });
            state.Memory.Add(number);
        }

        var shown = kind switch {
            OptionKind.Number when number != 0 => Number.Format(number, 10),
            OptionKind.Duration when number != 0 => FormatDuration(number),
            OptionKind.Text => text,
            _ => "",
        };

        state.Options.Add(new(kind, split, description, shown, address));

        return Result.Ok;
    }

    private const int MaxSettings = 1 << 20;

    private static Result ParseSettings(State state, string file, string prefix) {
        state.SettingsFile = file;
        state.SettingsPrefix = prefix;
        var arguments = state.Arguments;
        var config = file.Length > 0 && FindOption(state, "--config") is null;
        List<string> rest = [];
        List<Func<string?>> typed = [];
        string? named = null;
        var help = false;

        for (var i = 1; i < arguments.Count; i++) {
            var argument = arguments[i];

            if (argument == "--") {
                rest.AddRange(arguments.Skip(i + 1));
                break;
            }

            if (argument is not ['-', _, ..]) {
                rest.Add(argument);
                continue;
            }

            var equals = argument.IndexOf('=');
            var form = equals < 0 ? argument : argument[..equals];
            var value = equals < 0 ? null : argument[(equals + 1)..];
            var option = FindOption(state, form);

            if (option is null && !(config && form == "--config") && form is not ("-h" or "--help")) {
                typed.Add(() => $"Unknown option {form}.");
                continue;
            }

            if (option is { Kind: OptionKind.Switch } || option is null && form != "--config") {
                if (value is not null) {
                    typed.Add(() => $"{form} doesn't take a value.");
                }
                else if (option is null) {
                    help = true;
                }
                else {
                    typed.Add(() => {
                        state.Memory[option.Address] = -1;
                        option.Given = true;
                        return null;
                    });
                }

                continue;
            }

            if (value is null && i + 1 < arguments.Count) {
                value = arguments[++i];
            }

            if (value is null) {
                typed.Add(() => $"{form} needs a value.");
            }
            else if (option is null) {
                named = value;
            }
            else {
                typed.Add(() => Stored(state, option, value, form, json: false));
            }
        }

        if (help) {
            foreach (var line in Usage(state)) {
                state.Output.WriteLine(line);
            }

            return Result.Bye;
        }

        List<string> problems = [];
        var path = named ?? (config ? Variable("CONFIG") : null) ?? (file.Length > 0 ? file : null);

        if (path is not null) {
            string? text = null;

            var read = Reading(state, path, opened => {
                if (opened.CanSeek && opened.Length - opened.Position > MaxSettings) {
                    return new Error(Errors.AllocateFailed, $"{path}: Requires a settings file of at most {MaxSettings} bytes, not {opened.Length - opened.Position}");
                }

                var builder = new StringBuilder();
                var count = 0;

                for (var code = opened.Read(); code >= 0; code = opened.Read()) {
                    if (++count > MaxSettings) {
                        return new Error(Errors.AllocateFailed, $"{path}: Requires a settings file of at most {MaxSettings} characters");
                    }

                    builder.Append(code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code) ? new Rune((int)code) : Rune.ReplacementChar);
                }

                text = builder.ToString();

                return Result.Ok;
            });

            if (read is Error failed) {
                if (failed.Code != Errors.MissingFile || path != file) {
                    problems.Add(failed.Text.EndsWith('.') ? failed.Text : $"{failed.Text}.");
                }
            }
            else if (Json.Parse(text, out var root) is Error invalid) {
                problems.Add($"{path}: {invalid.Text}");
            }
            else if (root is not OrderedDictionary<string, object?> members) {
                problems.Add($"{path} needs a JSON object, with a key for each setting, not {Json.Describe(root)}.");
            }
            else {
                foreach (var option in state.Options) {
                    if (Setting(state, option) is { } name && members.TryGetValue(name, out var value) && value is not null && Stored(state, option, value, $"\"{name}\" in {path}", json: true) is { } problem) {
                        problems.Add(problem);
                    }
                }
            }
        }

        if (prefix.Length > 0) {
            foreach (var option in state.Options) {
                if (Setting(state, option) is { } name && Variable(Environmental(name)) is { } value && Stored(state, option, value, $"{prefix}_{Environmental(name)}", json: false) is { } problem) {
                    problems.Add(problem);
                }
            }
        }

        foreach (var apply in typed) {
            if (apply() is { } problem) {
                problems.Add(problem);
            }
        }

        foreach (var option in state.Options) {
            if (option.Mandatory && !option.Given && Shown(state, option) is { } form) {
                List<string> places = [form];
                var name = Setting(state, option);

                if (name is not null && prefix.Length > 0) {
                    places.Add($"{prefix}_{Environmental(name)}");
                }

                if (name is not null && path is not null) {
                    places.Add($"\"{name}\" in {path}");
                }

                problems.Add($"Requires {places.Count switch {
                    1 => places[0],
                    2 => $"{places[0]} or {places[1]}",
                    _ => $"{string.Join(", ", places[..^1])}, or {places[^1]}",
                }}.");
            }
        }

        if (problems.Count > 0) {
            state.WriteErrors([.. problems, "", .. Usage(state)]);
            return new Bye(2);
        }

        state.ReplaceArguments(rest);
        state.OptionsParsed = true;

        return Result.Ok;

        string? Variable(string name) =>
            prefix.Length > 0 && Environment.GetEnvironmentVariable($"{prefix}_{name}") is { Length: > 0 } value ? value : null;

        static string Environmental(string name) =>
            name.ToUpperInvariant().Replace('-', '_');
    }

    private static string? Stored(State state, Option option, object value, string name, bool json) {
        var memory = state.Memory;
        var text = value as string;

        switch (option.Kind) {
            case OptionKind.Switch when json ? value is bool : text?.ToLowerInvariant() is "1" or "true" or "0" or "false":
                memory[option.Address] = value is true || text?.ToLowerInvariant() is "1" or "true" ? -1 : 0;
                break;

            case OptionKind.Text when text is not null:
                memory[option.Address + 1] = state.Permanent(text, out var length);
                memory[option.Address] = length;
                break;

            case OptionKind.Number when (json ? (value as JsonNumber)?.Text : text) is { } digits && Number.TryParse(digits, 10, out var integer, out _) == NumberKind.Cell:
                memory[option.Address] = (long)integer;
                break;

            case OptionKind.Duration when text is not null && TryParseDuration(text, out var duration) && duration >= 0:
                memory[option.Address] = duration;
                break;

            default:
                var wanted = option.Kind switch {
                    OptionKind.Switch => json ? "true or false" : "1, 0, true or false",
                    OptionKind.Number => "a number",
                    OptionKind.Duration => json ? "a duration such as \"30s\"" : "a duration such as 30s",
                    _ => "a string",
                };

                return $"{name} needs {wanted}, not {Described(value, json)}.";
        }

        option.Given = true;

        return null;
    }

    private static string Described(object? value, bool json) {
        if (!json) {
            return value is string { Length: > 0 } text ? text : "an empty string";
        }

        if (value is not string quoted) {
            return Json.Describe(value);
        }

        var builder = new StringBuilder();
        Json.Quote(builder, quoted);

        return builder.ToString();
    }

    private static string? Setting(State state, Option option) {
        foreach (var form in option.Forms) {
            if (form.StartsWith("--", StringComparison.Ordinal) && FindOption(state, form) == option) {
                return form[2..];
            }
        }

        return null;
    }

    private static string? Shown(State state, Option option) {
        string? shown = null;

        foreach (var form in option.Forms) {
            if (FindOption(state, form) == option && (shown is null || form.StartsWith("--", StringComparison.Ordinal) && !shown.StartsWith("--", StringComparison.Ordinal))) {
                shown = form;
            }
        }

        return shown;
    }

    private static string? PopText(State state) =>
        TryPopRegion(state, out var address, out var length) ? ReadText(state, address, length).ToString() : null;

    private static Option? FindOption(State state, string form) {
        for (var i = state.Options.Count - 1; i >= 0; i--) {
            if (Array.IndexOf(state.Options[i].Forms, form) >= 0) {
                return state.Options[i];
            }
        }

        return null;
    }

    private static List<string> Usage(State state) {
        List<string> forms = [];
        List<string> texts = [];

        foreach (var option in state.Options) {
            var shown = new StringBuilder();
            var last = "";

            foreach (var form in option.Forms) {
                if (FindOption(state, form) == option) {
                    shown.Append(shown.Length > 0 ? ", " : "").Append(form);
                    last = form;
                }
            }

            if (shown.Length == 0) {
                continue;
            }

            var placeholder = option.Kind switch {
                OptionKind.Number => "N",
                OptionKind.Duration => "DURATION",
                OptionKind.Text => "TEXT",
                _ => "",
            };

            if (placeholder.Length > 0) {
                shown.Append(last.StartsWith("--", StringComparison.Ordinal) ? '=' : ' ').Append(placeholder);
            }

            forms.Add(shown.ToString());
            texts.Add(option.Mandatory ? $"{option.Description} (required)".TrimStart()
                : option.Default.Length == 0 ? option.Description
                : $"{option.Description} (default {option.Default})".TrimStart());
        }

        var file = state.SettingsFile;

        if (file.Length > 0 && FindOption(state, "--config") is null) {
            forms.Add("--config=FILE");
            texts.Add($"Where to read settings from (default {file})");
        }

        var shortHelp = FindOption(state, "-h") is null;
        var longHelp = FindOption(state, "--help") is null;

        if (shortHelp || longHelp) {
            forms.Add(shortHelp && longHelp ? "-h, --help" : shortHelp ? "-h" : "--help");
            texts.Add("Print this help");
        }

        var width = 0;

        foreach (var form in forms) {
            width = Math.Max(width, form.Length);
        }

        List<string> lines = ["Options:"];

        for (var i = 0; i < forms.Count; i++) {
            lines.Add($"  {forms[i].PadRight(width)}  {texts[i]}".TrimEnd());
        }

        List<string> sources = [];

        if (file.Length > 0) {
            sources.Add(file);
        }

        if (state.SettingsPrefix is { Length: > 0 } prefix && state.Options.Select(option => Setting(state, option)).FirstOrDefault(name => name is not null) is { } example) {
            sources.Add($"environment variables such as {prefix}_{example.ToUpperInvariant().Replace('-', '_')}");
        }

        if (sources.Count > 0) {
            lines.Add("");
            lines.Add($"Settings come from {string.Join(", then ", sources)}, then these options, each overriding the one before.");
        }

        return lines;
    }
}

using System.Text;

namespace Forth;

public static partial class Words {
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
            PARSE-OPTIONS stops the program if what follows the option isn't a duration.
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

            With -h or --help, it prints the usage, as .USAGE does, and leaves Ian's Forth with exit status 0.
            For an option that wasn't declared, or a value that's missing or wrong, it prints what's wrong and the usage on standard error, and leaves with exit status 2, as other command-line programs do.
            A program that declares -h or --help itself gets them instead, so it can print more, such as what its other arguments are, before .USAGE.

            PARSE-OPTIONS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SWITCH, NUMBER-OPTION, DURATION-OPTION, TEXT-OPTION, .USAGE, NEXT-ARG
            """
        ] =
            new(state => {
                var arguments = state.Arguments;
                List<string> rest = [];

                for (var i = 1; i < arguments.Count; i++) {
                    var argument = arguments[i];

                    if (argument == "--") {
                        for (i++; i < arguments.Count; i++) {
                            rest.Add(arguments[i]);
                        }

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

                    if (option is null && form is not ("-h" or "--help")) {
                        return Misused($"Unknown option {form}.");
                    }

                    if (option is null or { Kind: OptionKind.Switch }) {
                        if (value is not null) {
                            return Misused($"{form} doesn't take a value.");
                        }

                        if (option is null) {
                            foreach (var line in Usage(state)) {
                                state.Output.WriteLine(line);
                            }

                            return Result.Bye;
                        }

                        state.Memory[option.Address] = -1;
                        continue;
                    }

                    if (value is null && i + 1 < arguments.Count) {
                        value = arguments[++i];
                    }

                    if (value is null) {
                        return Misused($"{form} needs a value.");
                    }

                    switch (option.Kind) {
                        case OptionKind.Text:
                            state.Memory[option.Address + 1] = state.Permanent(value, out var length);
                            state.Memory[option.Address] = length;
                            break;

                        case OptionKind.Number when Number.TryParse(value, 10, out var integer, out _) == NumberKind.Cell:
                            state.Memory[option.Address] = (long)integer;
                            break;

                        case OptionKind.Duration when TryParseDuration(value, out var duration):
                            state.Memory[option.Address] = duration;
                            break;

                        default:
                            return Misused($"{form} needs {(option.Kind == OptionKind.Number ? "a number" : "a duration such as 30s")}, not {(value.Length == 0 ? "an empty string" : value)}.");
                    }
                }

                state.ReplaceArguments(rest);

                return Result.Ok;

                Result Misused(string message) {
                    state.WriteErrors([message, "", .. Usage(state)]);
                    return new Bye(2);
                }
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
                shown.Append(last.StartsWith("--") ? '=' : ' ').Append(placeholder);
            }

            forms.Add(shown.ToString());
            texts.Add(option.Default.Length == 0 ? option.Description : $"{option.Description} (default {option.Default})".TrimStart());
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

        return lines;
    }
}

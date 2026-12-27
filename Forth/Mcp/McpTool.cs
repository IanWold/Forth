namespace Forth;

internal record McpTool(
    string Name,
    string Title,
    string Description,
    bool Runs,
    OrderedDictionary<string, object?> Input,
    OrderedDictionary<string, object?> Output,
    Func<OrderedDictionary<string, object?>, string[]> Command
) {
    public OrderedDictionary<string, object?> Json() =>
        McpTools.Of(
            ("name", Name),
            ("title", Title),
            ("description", Description),
            ("inputSchema", Input),
            ("outputSchema", Output),
            ("annotations", Runs
                ? McpTools.Of(("readOnlyHint", false), ("destructiveHint", true), ("idempotentHint", false), ("openWorldHint", true))
                : McpTools.Of(("readOnlyHint", true), ("openWorldHint", false)))
        );

    public string? Problem(OrderedDictionary<string, object?> arguments) {
        var properties = (OrderedDictionary<string, object?>)Input["properties"]!;
        var given = new List<string>();

        foreach (var (key, value) in arguments) {
            if (value is not null) {
                given.Add(key);
            }
        }

        if (given.FirstOrDefault(key => !properties.ContainsKey(key)) is { } unknown) {
            return properties.Count == 1
                ? $"{Name} takes only {properties.Keys.First()}, not {unknown}."
                : $"{Name} takes {Listed(properties.Keys, "and")}, not {unknown}.";
        }

        if (Names(Input.GetValueOrDefault("required")).FirstOrDefault(key => !given.Contains(key)) is { } missing) {
            return $"{Name} needs {missing}, {Kind((OrderedDictionary<string, object?>)properties[missing]!)}.";
        }

        foreach (var key in given) {
            var schema = (OrderedDictionary<string, object?>)properties[key]!;
            var value = arguments[key];
            var fits = schema["type"] switch {
                "string" => value is string,
                "boolean" => value is bool,
                _ => value is List<object?> items && items.All(item => item is string),
            };

            if (!fits) {
                return $"{Name}'s {key} has to be {Kind(schema)}.";
            }

            if (value is string text && string.IsNullOrWhiteSpace(text) || value is List<object?> { Count: 0 }) {
                return $"{Name}'s {key} can't be empty.";
            }
        }

        if (Input.GetValueOrDefault("oneOf") is List<object?> branches) {
            var choices = branches.Select(branch => Names(((OrderedDictionary<string, object?>)branch!)["required"])[0]).ToList();
            var chosen = choices.Count(given.Contains);

            if (chosen != 1) {
                return chosen == 0
                    ? $"{Name} needs {Listed(choices, "or")}."
                    : $"{Name} takes {Listed(choices, "or")}, not both.";
            }
        }

        if (Input.GetValueOrDefault("dependentRequired") is OrderedDictionary<string, object?> dependent) {
            foreach (var (key, needed) in dependent) {
                if (given.Contains(key) && Names(needed).FirstOrDefault(name => !given.Contains(name)) is { } absent) {
                    return $"{Name} takes {key} only with {absent}.";
                }
            }
        }

        return null;
    }

    private static List<string> Names(object? value) =>
        value is List<object?> items ? [.. items.OfType<string>()] : [];

    private static string Kind(OrderedDictionary<string, object?> schema) =>
        schema["type"] switch {
            "string" => "a string",
            "boolean" => "true or false",
            _ => "a list of strings",
        };

    private static string Listed(IEnumerable<string> names, string last) {
        var all = names.ToList();

        return all.Count == 1 ? all[0] : $"{string.Join(", ", all[..^1])} {last} {all[^1]}";
    }
}

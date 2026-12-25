using System.Diagnostics;

namespace Forth;

internal record ProgramSetting(string? Folder, string? Name, string? Value, ProgramSetting? Outer) {
    private static readonly StringComparison Names = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public string? JoinedFolder {
        get {
            string? folder = null;

            for (var setting = this; setting is not null && (folder is null || !Path.IsPathRooted(folder)); setting = setting.Outer) {
                if (setting.Folder is { Length: > 0 } inner) {
                    folder = folder is null ? inner : Path.Combine(inner, folder);
                }
            }

            return folder;
        }
    }

    public bool TryGetVariable(string name, out string? value) {
        for (var setting = this; setting is not null; setting = setting.Outer) {
            if (setting.Name is { } named && string.Equals(named, name, Names)) {
                value = setting.Value is { Length: > 0 } text ? text : null;
                return true;
            }
        }

        value = null;
        return false;
    }

    public void Apply(ProcessStartInfo start) {
        if (JoinedFolder is { } folder) {
            start.WorkingDirectory = folder;
        }

        if (HasVariables) {
            Set(start.Environment);
        }
    }

    private bool HasVariables =>
        Name is not null || Outer is { HasVariables: true };

    private void Set(IDictionary<string, string?> environment) {
        Outer?.Set(environment);

        if (Name is null) {
            return;
        }

        if (Value is { Length: > 0 }) {
            environment[Name] = Value;
        }
        else {
            environment.Remove(Name);
        }
    }
}

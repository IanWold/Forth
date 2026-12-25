namespace Forth;

internal record Finding(
    string Name,
    Origin Origin,
    string File,
    int Line,
    int Start,
    int End,
    string Message,
    string? Package = null,
    string? Platform = null,
    string? Note = null,
    bool Loads = false
);

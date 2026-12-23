namespace Forth;

internal enum Role {
    Plain,
    Immediate,
    Parsing,
    Name,
    Number,
    Text,
    Comment,
    Unknown,
    Heading,
    Faint,
    Error,
    Warning,
    Selected,
    Prompt,
    Item,
}

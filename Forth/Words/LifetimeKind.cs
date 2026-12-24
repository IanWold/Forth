namespace Forth;

internal enum LifetimeKind {
    Caller,
    Owner,
    ShortLived,
    Literal,
    View,
    Lent,
    Registered,
    Permanent,
}

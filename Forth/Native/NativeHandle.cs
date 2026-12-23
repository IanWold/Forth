namespace Forth;

internal class NativeHandle(HandleType type, nint pointer) {
    public HandleType Type { get; } = type;
    public nint Pointer { get; } = pointer;
}

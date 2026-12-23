namespace Forth;

internal enum TaskState {
    Made = 1,
    Running,
    Waiting,
    Ended,
    Failed,
    Cancelled,
}

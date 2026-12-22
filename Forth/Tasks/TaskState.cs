namespace Forth;

public enum TaskState {
    Made = 1,
    Running,
    Waiting,
    Ended,
    Failed,
    Cancelled,
}

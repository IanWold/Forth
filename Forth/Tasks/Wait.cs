namespace Forth;

internal enum Wait {
    None,
    Sleep,
    Stop,
    Mutex,
    Network,
    Blocking,
    Channel,
    Ready,
}

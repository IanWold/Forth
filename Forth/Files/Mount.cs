namespace Forth;

internal record Mount(FileSystem System, long Address, Mount? Outer);

namespace Forth;

internal record Mount(FileSystem System, Mount? Outer);

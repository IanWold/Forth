namespace Forth;

public record Mount(FileSystem System, Mount? Outer);

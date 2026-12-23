namespace Forth;

internal class Graphics {
    public Turtle Turtle { get; } = new();
    public Picture? Chart { get; set; }
}

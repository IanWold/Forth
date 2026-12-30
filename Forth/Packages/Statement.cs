namespace Forth;

internal class Statement(string directive, int line, int column, string[] arguments, int[] columns) {
    public string Directive => directive;
    public int Line => line;
    public int Column => column;
    public string[] Arguments => arguments;
    public int[] Columns => columns;
}

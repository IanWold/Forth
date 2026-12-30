namespace Forth;

internal class Directive(string needs, bool repeats, Func<Project, string, string?>?[] checks, Action<Project, Statement> apply) {
    public string Needs => needs;
    public bool Repeats => repeats;
    public Func<Project, string, string?>?[] Checks => checks;
    public Action<Project, Statement> Apply => apply;
}

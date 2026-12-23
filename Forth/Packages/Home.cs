namespace Forth;

internal class Home(string start, string? folder, bool user, bool bundled, string packages, Scope scope, Dictionary<string, Locked> locked, DateTime projectTime, DateTime lockTime) {
    public string Start => start;
    public string? Folder => folder;
    public bool User => user;
    public bool Bundled => bundled;
    public string Packages => packages;
    public Scope Scope => scope;
    public Dictionary<string, Locked> Lock => locked;
    public DateTime ProjectTime => projectTime;
    public DateTime LockTime => lockTime;
}

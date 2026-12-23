namespace Forth;

internal class Locked(string name, string url, string tag, string commit, string hash) {
    public string Name => name;
    public string Url => url;
    public string Tag => tag;
    public string Commit => commit;
    public string Hash => hash;
}

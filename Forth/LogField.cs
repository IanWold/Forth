namespace Forth;

internal class LogField(string key, string value, bool number) {
    public string Key => key;
    public string Value => value;
    public bool Number => number;
}

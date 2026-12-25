namespace Forth;

internal class DocumentSource(string path, string[] lines, FileSystem? system = null) : FileSource(0, path, Stream.Null, system is null ? null : FileSystem.Parent(path), system) {
    private int line;

    public override int Line => line;

    public override bool Refill() {
        if (line >= lines.Length) {
            return false;
        }

        Load(line == 0 && lines[0].StartsWith("#!", StringComparison.Ordinal) ? "" : lines[line]);
        line++;

        return true;
    }

    public override bool TrySeek(long target) {
        if (target < 1 || target > lines.Length) {
            return false;
        }

        line = (int)target - 1;

        return Refill();
    }
}

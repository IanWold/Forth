using System.Text;

namespace Forth;

internal class FileSource(long id, string path, Stream stream, string? folder = null, FileSystem? system = null) : Source {
    private readonly long start = stream.CanSeek ? stream.Position : 0;
    private StreamReader reader = Open(stream);
    private int line;

    public override long Id => id;
    public override int Line => line;
    public string Path => path;
    public string FullPath { get; } = folder is null ? System.IO.Path.GetFullPath(path) : path;
    public string Folder { get; } = folder ?? System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)) ?? "";
    public bool Bundled { get; } = folder is not null && system is null;
    public FileSystem? FileSystem { get; } = system;

    public override bool Refill() {
        if (reader.ReadLine() is not string text) {
            return false;
        }

        line++;
        Load(line == 1 && start == 0 && text.StartsWith("#!", StringComparison.Ordinal) ? "" : text);
        return true;
    }

    public override bool TrySeek(long target) {
        if (target == line) {
            return true;
        }

        if (target < 1 || !stream.CanSeek) {
            return false;
        }

        if (target < line) {
            stream.Position = start;
            reader = Open(stream);
            line = 0;
        }

        while (line < target) {
            if (!Refill()) {
                return false;
            }
        }

        return true;
    }

    private static StreamReader Open(Stream stream) =>
        new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 16384, leaveOpen: true);
}

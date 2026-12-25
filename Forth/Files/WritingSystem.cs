using System.Text;

namespace Forth;

internal abstract class WritingSystem : FileSystem {
    public const int NameLimit = 65535;

    private readonly State state;
    private readonly Fid file;
    private readonly Dictionary<string, ArchiveEntry> entries = new(StringComparer.Ordinal);
    private readonly HashSet<string> folders = new(StringComparer.Ordinal) { "" };
    private readonly string kind;
    private readonly string reader;
    private readonly string maker;
    private ArchiveEntry? open;
    private Exception? failure;
    private bool finished;

    protected WritingSystem(State state, Fid file, string kind, string reader, string maker) {
        this.state = state;
        this.file = file;
        this.kind = kind;
        this.reader = reader;
        this.maker = maker;

        Opened = state.Opening();
    }

    public long Opened { get; }

    protected long Offset { get; private set; }

    protected bool Finished => finished;

    public override long Open(string path, bool binary) =>
        throw Unreadable();

    public override Stream Read(string path) =>
        throw Unreadable();

    public override IReadOnlyList<string> List(string folder) {
        var clean = Inside(folder);

        return folders.Contains(clean)
            ? Children(entries.Keys.Concat(folders), clean)
            : throw (entries.ContainsKey(clean) ? new IOException($"Requires a folder, but {folder} is a file.") : new DirectoryNotFoundException());
    }

    public override PathKind Status(string path) {
        var clean = Inside(path);

        return folders.Contains(clean)
            ? PathKind.Folder
            : entries.ContainsKey(clean)
                ? PathKind.File
                : PathKind.None;
    }

    public override Stream Create(string path, FileMode mode, FileAccess access) {
        if (mode == FileMode.Open) {
            throw new IOException($"Requires CREATE-FILE, since {maker} writes each file once and can't open it again.");
        }

        var name = Named(path, folder: false);

        Ready();

        if (folders.Contains(name)) {
            throw new IOException($"Requires a file, but {path} is a folder.");
        }

        if (entries.ContainsKey(name)) {
            throw new IOException($"Requires a new name, but {path} is already in the {kind}.");
        }

        Through(name);

        var entry = new ArchiveEntry(name, folder: false, Clock.Seconds(state.Job.Clock));

        try {
            Settle();
            Start(entry);
        }
        catch (Exception exception) {
            throw Unfinished(exception);
        }

        entries[name] = entry;
        AddFolders(folders, Parent(name));
        open = entry;

        return new EntryWriter(this, entry);
    }

    public override void MakeFolder(string path) {
        var name = Named(path, folder: true);

        Ready();

        if (entries.TryGetValue(name, out var found)) {
            if (found.Folder) {
                return;
            }

            throw new IOException($"Requires a folder, but {path} is a file.");
        }

        Through(name);

        var entry = new ArchiveEntry(name, folder: true, Clock.Seconds(state.Job.Clock)) { Ended = true };

        try {
            Settle();
            Add(entry);
        }
        catch (Exception exception) {
            throw Unfinished(exception);
        }

        entries[name] = entry;
        AddFolders(folders, name);
    }

    public override void SetMode(string path, long mode) {
        var name = Inside(path);

        if (mode is < 0 or > 0x1FF) {
            throw new IOException(mode is >= 0 and <= 0xFFF
                ? $"Requires permissions without setuid, setgid or sticky, not {Convert.ToString(mode, 8)} in octal."
                : $"Requires permissions from 0 to 777 in octal, not {mode}.");
        }

        if (finished) {
            throw new IOException($"Requires an unfinished {kind}, but FREE has finished it.");
        }

        if (!entries.TryGetValue(name, out var entry)) {
            throw folders.Contains(name) ? new IOException($"Requires a folder from MAKE-DIR, but {path} is only in the names of the files in it.") : new FileNotFoundException();
        }

        if (!Changeable(entry)) {
            throw new IOException($"Requires SET-FILE-MODE before {path} is written to the {kind}.");
        }

        entry.Mode = mode;
    }

    public override void Delete(string path) =>
        throw Unchangeable();

    public override void Rename(string from, string to) =>
        throw Unchangeable();

    public override void Replace(string from, string to) =>
        throw Unchangeable();

    public override (Stream Stream, string Temporary, string Target) Beside(string path, FileAccess access) =>
        throw Unchangeable();

    public override void DeleteFolder(string path, bool recursive) =>
        throw Unchangeable();

    public override void Copy(string from, string to) =>
        throw Unreadable();

    public void Write(ArchiveEntry entry, ReadOnlySpan<byte> bytes) {
        Usable(entry);

        if (entry.Declared is { } size && entry.Written + bytes.Length > size) {
            throw new IOException($"Requires at most {size} bytes in {entry.Name}, the size RESIZE-FILE gave it.");
        }

        if (bytes.IsEmpty) {
            return;
        }

        try {
            Store(entry, bytes);
        }
        catch (Exception exception) {
            throw Fail(exception);
        }

        entry.Written += bytes.Length;
    }

    public void Write(ArchiveEntry entry, HeldBytes held) =>
        held.CopyTo(bytes => Write(entry, bytes), Checking());

    public void Declare(ArchiveEntry entry, long size) {
        Usable(entry);

        if (entry.Written > 0 || entry.Started) {
            throw new IOException($"Requires RESIZE-FILE before anything is written to {entry.Name}.");
        }

        entry.Declared = size;
    }

    public void Flush(ArchiveEntry entry) {
        Usable(entry);

        try {
            file.Flush();
        }
        catch (Exception exception) {
            throw Fail(exception);
        }
    }

    public void Close(ArchiveEntry entry) {
        if (entry.Ended) {
            return;
        }

        entry.Ended = true;
        open = null;

        if (failure is not null) {
            throw failure;
        }

        try {
            if (entry.Declared is { } size && entry.Written < size) {
                var zeros = new byte[(int)Math.Min(size - entry.Written, 1 << 16)];
                var check = Checking();

                while (entry.Written < size) {
                    check();

                    var count = (int)Math.Min(size - entry.Written, zeros.Length);

                    Store(entry, zeros.AsSpan(0, count));
                    entry.Written += count;
                }
            }

            End(entry);
        }
        catch (Exception exception) {
            throw Fail(exception);
        }
    }

    public long Finish() {
        if (finished) {
            return 0;
        }

        finished = true;

        try {
            if (open is { } entry) {
                Close(entry);
            }

            if (failure is not null) {
                throw failure;
            }

            try {
                Settle();
                Complete();
            }
            catch (Exception exception) {
                throw Fail(exception);
            }

            return 0;
        }
        catch (Refusal refusal) {
            return refusal.Error.Code;
        }
        catch (IOException exception) when (exception is not Interruption) {
            return -75;
        }
        finally {
            foreach (var entry in entries.Values) {
                entry.Held?.Dispose();
                entry.Held = null;
            }
        }
    }

    protected void Put(ReadOnlySpan<byte> bytes) {
        file.WriteBytes(bytes);
        Offset += bytes.Length;
    }

    protected Action Checking() =>
        TarReader.Checking(state);

    protected virtual void Settle() { }

    protected abstract void Start(ArchiveEntry entry);

    protected abstract void Store(ArchiveEntry entry, ReadOnlySpan<byte> bytes);

    protected abstract void End(ArchiveEntry entry);

    protected abstract void Add(ArchiveEntry folder);

    protected abstract void Complete();

    protected abstract bool Changeable(ArchiveEntry entry);

    private string Named(string path, bool folder) {
        var name = folder && path.EndsWith('/') ? path[..^1] : path;
        string? problem;

        if (name.Length == 0) {
            problem = "Requires a name, not an empty string.";
        }
        else if (name.Contains('\0')) {
            problem = "Requires a name without NUL in it.";
        }
        else if (name.Contains('\\')) {
            problem = $"Requires / between folders, not \\, in {path}.";
        }
        else if (name.StartsWith('/')) {
            problem = $"Requires a name inside the {kind}, which doesn't start with /, not {path}.";
        }
        else if (name.Length >= 2 && char.IsAsciiLetter(name[0]) && name[1] == ':') {
            problem = $"Requires a name without a drive letter, not {path}.";
        }
        else if (name.Split('/').Any(part => part is "" or "." or "..")) {
            problem = $"Requires a name without an empty part, . or .., not {path}.";
        }
        else if (Encoding.UTF8.GetByteCount(name) + (folder ? 1 : 0) is > NameLimit and var bytes) {
            problem = $"Requires a name of at most {NameLimit} bytes in UTF-8, not {bytes}.";
        }
        else {
            problem = null;
        }

        return problem is null ? name : throw new IOException(problem);
    }

    private void Through(string name) {
        for (var end = name.IndexOf('/'); end > 0; end = name.IndexOf('/', end + 1)) {
            if (entries.TryGetValue(name[..end], out var entry) && !entry.Folder) {
                throw new IOException($"Requires a folder, but {name[..end]} is a file.");
            }
        }
    }

    private void Ready() {
        if (finished) {
            throw new IOException($"Requires an unfinished {kind}, but FREE has finished it.");
        }

        if (failure is not null) {
            throw new IOException(failure.Message, failure);
        }

        if (open is { } entry) {
            throw new IOException($"Requires one file at a time, so close {entry.Name} first.");
        }
    }

    private void Usable(ArchiveEntry entry) {
        if (entry.Ended) {
            throw new IOException(finished ? $"Requires an unfinished {kind}, but FREE has finished it." : $"Requires {entry.Name} to be open, but it's been closed.");
        }

        if (failure is not null) {
            throw failure;
        }
    }

    private Exception Unfinished(Exception exception) {
        var failed = Fail(exception);

        return failed is Interruption and not Refusal ? failed : new IOException(failed.Message, failed);
    }

    private Exception Fail(Exception exception) {
        var kept = exception switch {
            Refusal => exception,
            Interruption => new IOException($"Unable to finish the {kind}, since writing it stopped: {exception.Message}"),
            ObjectDisposedException => new IOException($"Requires the file the {kind} is written to to stay open."),
            IOException => exception,
            _ => new IOException(exception.Message, exception),
        };

        failure ??= kept;

        return exception is Interruption and not Refusal ? exception : kept;
    }

    private UnauthorizedAccessException Unreadable() =>
        new($"Requires {reader} to read the {kind} once FREE has finished it, since {maker} only writes.");

    private UnauthorizedAccessException Unchangeable() =>
        new($"Requires DISK or MEMORY-SYSTEM, since {maker} only adds files to the {kind}.");
}

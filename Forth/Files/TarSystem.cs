namespace Forth;

internal class TarSystem : FileSystem {
    private readonly State state;
    private readonly long id;
    private readonly HashSet<string> files = [];
    private readonly HashSet<string> folders = [""];

    public TarSystem(State state, long id, Fid file) {
        this.state = state;
        this.id = id;

        using var stream = TarReader.Open(Rewound(file));
        var reader = new TarReader(stream, TarReader.Checking(state));

        while (reader.Next()) {
            if (Clean(reader.Name) is not { Length: > 0 } name) {
                continue;
            }

            if (reader.IsFile) {
                files.Add(name);
                AddFolders(folders, Parent(name));
            }
            else if (reader.IsFolder) {
                AddFolders(folders, name);
            }
        }
    }

    public override long Open(string path, bool binary) =>
        state.OpenFile(Fid.Of(Read(path), binary));

    public override Stream Read(string path) {
        var clean = Inside(path);

        if (!files.Contains(clean)) {
            throw folders.Contains(clean) ? new UnauthorizedAccessException($"Requires a file, but {path} is a folder.") : new FileNotFoundException();
        }

        if (!state.TryGetFile(id, out var file)) {
            throw new IOException("Requires the tar file to be open, but it's been closed.");
        }

        using var stream = TarReader.Open(Rewound(file));
        var reader = new TarReader(stream, TarReader.Checking(state));
        byte[]? data = null;

        while (reader.Next()) {
            if (!reader.IsFile || Clean(reader.Name) != clean) {
                continue;
            }

            if (reader.Size > Memory.Limit) {
                throw new InsufficientMemoryException($"Requires a file of at most {Memory.Limit} bytes, but {path} has {reader.Size}.");
            }

            data = reader.Data(reader.Size);
        }

        return new MemoryStream(data ?? throw new FileNotFoundException(), writable: false);
    }

    public override IReadOnlyList<string> List(string folder) {
        var clean = Inside(folder);

        return folders.Contains(clean)
            ? Children(files.Concat(folders), clean)
            : throw (files.Contains(clean) ? new IOException($"Requires a folder, but {folder} is a file.") : new DirectoryNotFoundException());
    }

    public override PathKind Status(string path) {
        var clean = Inside(path);

        return files.Contains(clean) ? PathKind.File : folders.Contains(clean) ? PathKind.Folder : PathKind.None;
    }

    private static FidStream Rewound(Fid file) =>
        new(file.Beneath, () => { }) { Position = 0 };
}

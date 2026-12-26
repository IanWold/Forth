namespace Forth;

internal class TarSystem : FileSystem {
    public const int MaxEntries = Zip.MaxEntries;
    public const long MaxNames = Zip.MaxList;

    private readonly State state;
    private readonly long id;
    private readonly bool gzipped;
    private readonly Dictionary<string, (long Start, long Size)> files = [];
    private readonly HashSet<string> folders = [""];

    public TarSystem(State state, long id, Fid file) {
        this.state = state;
        this.id = id;

        var check = TarReader.Checking(state);
        using var stream = TarReader.Open(Rewound(file), check);
        var reader = new TarReader(stream, check);

        gzipped = stream is GunzipStream;

        var entries = 0;
        var names = 0L;

        while (reader.Next()) {
            if (++entries > MaxEntries) {
                throw reader.Invalid($"Requires a tar file of at most {MaxEntries} entries");
            }

            if (Clean(reader.Name) is not { Length: > 0 } name) {
                continue;
            }

            if (reader.IsFile) {
                names += name.Length;
                names += AddFolders(folders, Parent(name), MaxNames - names);
            }
            else if (reader.IsFolder) {
                names += AddFolders(folders, name, MaxNames - names);
            }

            if (names > MaxNames) {
                throw reader.Invalid($"Requires a tar file whose names and the folders in them take at most {MaxNames} characters");
            }

            if (reader.IsFile) {
                files[name] = (reader.Start, reader.Size);
            }
        }
    }

    public override long Open(string path, bool binary) =>
        state.OpenFile(Fid.Of(Read(path), binary));

    public override Stream Read(string path) {
        var clean = Inside(path);

        if (!files.TryGetValue(clean, out var entry)) {
            throw folders.Contains(clean) ? new UnauthorizedAccessException($"Requires a file, but {path} is a folder.") : new FileNotFoundException();
        }

        if (!state.TryGetFile(id, out var file)) {
            throw new IOException("Requires the tar file to be open, but it's been closed.");
        }

        var archive = new FidStream(file.Beneath, () => { });
        var cut = $"Requires a tar file that doesn't end in the middle of a file, at byte {entry.Start - 512}.";

        return gzipped
            ? new GzippedTarEntry(archive, entry.Start, entry.Size, TarReader.Checking(state), cut)
            : new Window(archive, entry.Start, entry.Size, cut);
    }

    public override IReadOnlyList<string> List(string folder) {
        var clean = Inside(folder);

        return folders.Contains(clean)
            ? Children(files.Keys.Concat(folders), clean)
            : throw (files.ContainsKey(clean)
                ? new IOException($"Requires a folder, but {folder} is a file.")
                : new DirectoryNotFoundException());
    }

    public override PathKind Status(string path) {
        var clean = Inside(path);

        return files.ContainsKey(clean) ? PathKind.File : folders.Contains(clean) ? PathKind.Folder : PathKind.None;
    }

    private static FidStream Rewound(Fid file) =>
        new(file.Beneath, () => { }) { Position = 0 };
}

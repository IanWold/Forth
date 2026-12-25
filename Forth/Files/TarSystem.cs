namespace Forth;

internal class TarSystem : FileSystem {
    private readonly State state;
    private readonly long id;
    private readonly bool gzipped;
    private readonly Dictionary<string, (long Start, long Size)> files = [];
    private readonly HashSet<string> folders = [""];

    public TarSystem(State state, long id, Fid file) {
        this.state = state;
        this.id = id;

        using var stream = TarReader.Open(Rewound(file));
        var reader = new TarReader(stream, TarReader.Checking(state));

        gzipped = stream is GunzipStream;

        while (reader.Next()) {
            if (Clean(reader.Name) is not { Length: > 0 } name) {
                continue;
            }

            if (reader.IsFile) {
                files[name] = (reader.Start, reader.Size);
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

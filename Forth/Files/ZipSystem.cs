namespace Forth;

internal class ZipSystem : FileSystem {
    private readonly State state;
    private readonly long id;
    private readonly Dictionary<string, ZipEntry> files = [];
    private readonly HashSet<string> folders = [""];

    public ZipSystem(State state, long id, Fid file) {
        this.state = state;
        this.id = id;

        foreach (var entry in Zip.Entries(new FidStream(file.Beneath, () => { }))) {
            if (Clean(entry.Name) is not { Length: > 0 } name) {
                continue;
            }

            if (entry.Name.EndsWith('/')) {
                AddFolders(folders, name);
            }
            else {
                files[name] = entry;
                AddFolders(folders, Parent(name));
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
            throw new IOException("Requires the zip file to be open, but it's been closed.");
        }

        return new MemoryStream(Zip.Extract(new FidStream(file.Beneath, () => { }), entry, Memory.Limit), writable: false);
    }

    public override IReadOnlyList<string> List(string folder) {
        var clean = Inside(folder);

        return folders.Contains(clean)
            ? Children(files.Keys.Concat(folders), clean)
            : throw (files.ContainsKey(clean) ? new IOException($"Requires a folder, but {folder} is a file.") : new DirectoryNotFoundException());
    }

    public override PathKind Status(string path) {
        var clean = Inside(path);

        return files.ContainsKey(clean) ? PathKind.File : folders.Contains(clean) ? PathKind.Folder : PathKind.None;
    }
}

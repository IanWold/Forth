namespace Forth;

internal class ZipSystem : FileSystem {
    private readonly State state;
    private readonly long id;
    private readonly Dictionary<string, ZipEntry> files = [];
    private readonly HashSet<string> folders = [""];

    public ZipSystem(State state, long id, Fid file) {
        this.state = state;
        this.id = id;

        var names = 0L;

        foreach (var entry in Zip.Entries(new FidStream(file.Beneath, () => { }))) {
            if (Clean(entry.Name) is not { Length: > 0 } name) {
                continue;
            }

            var folder = entry.Name.EndsWith('/');

            if (!folder) {
                names += name.Length;
            }

            names += AddFolders(folders, folder ? name : Parent(name), Zip.MaxList - names);

            if (names > Zip.MaxList) {
                throw new Corrupt($"Requires a zip file whose names and the folders in them take at most {Zip.MaxList} characters.");
            }

            if (!folder) {
                files[name] = entry;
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

        return Zip.Open(new FidStream(file.Beneath, () => { }), entry, TarReader.Checking(state));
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

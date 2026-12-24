using System.Text;

namespace Forth;

internal class FirstPartySystem(State state) : FileSystem {
    private static readonly HashSet<string> folders = ["", .. FirstParty.Files.Select(file => Parent(file.Path))];

    public override long Open(string path, bool binary) =>
        state.OpenFile(Fid.Of(Read(path), binary, path));

    public override Stream Read(string path) =>
        FirstParty.Text(Inside(path)) is string text
            ? new MemoryStream(Encoding.UTF8.GetBytes(text), writable: false)
            : throw (folders.Contains(Inside(path)) ? new UnauthorizedAccessException($"Requires a file, but {path} is a folder.") : new FileNotFoundException());

    public override IReadOnlyList<string> List(string folder) =>
        folders.Contains(Inside(folder))
            ? Children(FirstParty.Files.Select(file => file.Path).Concat(folders), Inside(folder))
            : throw (FirstParty.Text(Inside(folder)) is not null ? new IOException($"Requires a folder, but {folder} is a file.") : new DirectoryNotFoundException());

    public override PathKind Status(string path) =>
        FirstParty.Text(Inside(path)) is not null
        ? PathKind.File
        : folders.Contains(Inside(path))
            ? PathKind.Folder
            : PathKind.None;
}

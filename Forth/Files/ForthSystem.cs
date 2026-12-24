using System.Text;

namespace Forth;

internal class ForthSystem(State state, Instance instance) : FileSystem {
    private readonly List<List<string>> listings = [];
    private Word? collector;

    public bool Implemented => instance.Methods(Interface.FileSystem) is not null;

    public override long Open(string path, bool binary) {
        Call(0, 1, path, binary ? 4 : 0);

        var id = state.Stack.Pop();

        return state.TryGetFile(id, out _)
            ? id
            : throw new Interruption(Errors.Argument($"FS-OPEN in {instance.Implementation.Name} left {id}, which isn't a file id."));
    }

    public override Stream Read(string path) {
        var id = Open(path, binary: true);
        state.TryGetFile(id, out var file);

        if (file!.CanSeek) {
            return new FidStream(file.Beneath, () => state.CloseFile(id));
        }

        var copy = new MemoryStream();

        try {
            new FidStream(file.Beneath, () => { }).CopyTo(copy);
        }
        finally {
            state.CloseFile(id);
        }

        copy.Position = 0;

        return copy;
    }

    public override IReadOnlyList<string> List(string folder) {
        collector ??= new Word(Collect);

        var names = new List<string>();
        listings.Add(names);

        try {
            Call(1, 0, folder, state.ExecutionToken(collector));
        }
        finally {
            listings.RemoveAt(listings.Count - 1);
        }

        names.Sort(StringComparer.Ordinal);

        return names;
    }

    public override PathKind Status(string path) {
        Call(2, 1, path);

        return state.Stack.Pop() != 0 ? PathKind.Folder : PathKind.File;
    }

    private void Call(int index, int results, string path, params ReadOnlySpan<long> extra) {
        var clean = Inside(path);
        var text = clean.Length == 0 ? "." : clean;
        var memory = state.Memory;
        var job = state.Job;
        var mount = job.Mount;

        var address = memory.Allocate(text.Length);

        if (mount is not null && ReferenceEquals(mount.System, this)) {
            job.Mount = mount.Outer;
        }

        try {
            var length = memory.Store(address, text);
            instance.Call(state, Interface.FileSystem, index, results, [address, length, .. extra]);
        }
        finally {
            job.Mount = mount;
            memory.TryFree(address);
        }
    }

    private Result Collect(State state) {
        var stack = state.Stack;

        if (stack.Count < 2) {
            return Errors.Underflow(2);
        }

        var length = stack.Pop();
        var address = stack.Pop();

        if (length < 0 || !state.Memory.Contains(address, length)) {
            return Errors.Address();
        }

        var name = new StringBuilder();

        foreach (var code in state.Memory.Span(address, (int)length)) {
            name.Append(code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code) ? new Rune((int)code) : Rune.ReplacementChar);
        }

        if (listings.Count > 0) {
            listings[^1].Add(name.ToString());
        }

        return Result.Ok;
    }
}

namespace Forth;

public class Leaks(State state) {
    private readonly Dictionary<long, (long Order, string Place)> blocks = [];
    private readonly Dictionary<long, (long Order, string Place)> files = [];
    private long order;

    public void Made(long address) =>
        blocks[address] = (order++, Place());

    public void Freed(long address) =>
        blocks.Remove(address);

    public void Opened(long id) =>
        files[id] = (order++, Place());

    public List<string> Describe(string name) {
        var memory = blocks.Where(block => state.Memory.IsHanded(block.Key)).Select(block => block.Value).ToList();
        var open = files.Where(file => state.IsOpen(file.Key)).Select(file => file.Value).ToList();

        if (memory.Count + open.Count == 0) {
            return [];
        }

        List<string> parts = [];

        if (memory.Count > 0) {
            parts.Add($"{memory.Count} {(memory.Count == 1 ? "block" : "blocks")} of memory allocated");
        }

        if (open.Count > 0) {
            parts.Add($"{open.Count} {(open.Count == 1 ? "file" : "files")} open");
        }

        return [$"{name} left {string.Join(" and ", parts)}:", .. memory.Concat(open).OrderBy(left => left.Order).Select(left => left.Place)];
    }

    private string Place() {
        var sources = state.Sources;
        var task = state.Job == state.Scheduler.Operator ? "" : $" in task {state.Job.Name}";

        for (var i = sources.Count - 1; i >= 0; i--) {
            if (sources[i] is FileSource file) {
                return $"{Words.Shown(file.FullPath)}:{file.Line}: {Token(file.Text, i == sources.Count - 1 ? state.TokenStart : file.TokenStart)}{task}";
            }

            if (sources[i] is not StringSource) {
                break;
            }
        }

        return $"{Token(state.Source.Text, state.TokenStart)}{task}";
    }

    private static string Token(string text, int start) {
        if ((uint)start >= (uint)text.Length) {
            return "";
        }

        var end = start;

        while (end < text.Length && !char.IsWhiteSpace(text[end])) {
            end++;
        }

        return text[start..end];
    }
}

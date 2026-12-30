namespace Forth;

internal static partial class Packages {
    public static bool Absent(string folder, Dependency dependency) =>
        Local(dependency.Url) && !Directory.Exists(Path.GetFullPath(dependency.Url, folder));

    public static void Unready(string folder, List<Dependency> dependencies, Action<Dependency, string> report) {
        var user = folder == UserFolder;
        var packages = Path.Combine(folder, Folder);
        var locked = ReadLock(Path.Combine(folder, LockFile));

        foreach (var dependency in dependencies) {
            var key = Key(dependency.Url);

            if (key is null || locked.Find(entry => Key(entry.Url) == key && Satisfies(entry.Tag, dependency.Tag)) is not { } entry) {
                report(dependency, Unlocked(user, null, dependency));
                continue;
            }

            var root = Path.Combine(packages, key);
            var shown = Shown(user, packages, key);

            try {
                if (!Directory.Exists(root)) {
                    report(dependency, Missing(user, dependency.Name, shown));
                }
                else if (Hash(root) != entry.Hash) {
                    report(dependency, Changed(user, dependency.Name, entry.Tag, shown));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                report(dependency, $"Unable to read {shown}: {exception.Message}");
            }
        }
    }
}

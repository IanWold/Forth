namespace Forth;

internal static class PackageReader {
    public static List<SetRecord> Read(string folder, IReadOnlyList<string> names) {
        var main = Path.Combine(Path.GetFullPath(folder), ".ians-forth-words.fth");
        string[] lines = [.. names.Select(name => $"require {name}")];
        var analysis = new Reader(path => path == main ? lines : LanguageServer.Disk(path)).Read(main);
        var state = analysis.State;
        List<SetRecord> read = [];

        for (var i = 0; i < names.Count; i++) {
            var name = names[i];
            var problem = analysis.Diagnostics.FirstOrDefault(diagnostic => diagnostic.File == main && diagnostic.Line == i && diagnostic.Severity == Severity.Error);
            var root = state.PackageScopes.FirstOrDefault(pair => pair.Value.Name == name).Key;

            if (problem is not null || root is null || !state.PackageLists.TryGetValue(root, out var list)) {
                var message = problem?.Message is { } said && said.StartsWith("require: ", StringComparison.OrdinalIgnoreCase) ? said["require: ".Length..] : problem?.Message;

                read.Add(new(name, Layers.Package, name, name, [], message ?? $"Unable to read the {name} package.", problem?.Code));
                continue;
            }

            read.Add(new(name, Layers.Package, list.Name, name, [.. state.Contents(list).Where(word => word is not PackageWord).Reverse().Select(word => Catalog.FromProject(word, name, list.Name))]));
        }

        return read;
    }

    public static SetRecord? Own(string name) {
        if (Packages.FindProject(WorkingFolder.Current) is not { } folder || Packages.Read(folder).Project is not { Main: { } main } project) {
            return null;
        }

        var package = Path.GetFileNameWithoutExtension(main);

        if (!package.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase) || !Project.IsName(package)) {
            return null;
        }

        var scope = new Scope(package, folder, project.Dependencies.ToDictionary(dependency => dependency.Name), main);
        var state = new Reader(LanguageServer.Disk).Read(Path.Combine(folder, main), package: scope).State;

        if (!state.PackageLists.TryGetValue(folder, out var list)) {
            return new(package, Layers.Package, package, package, [], $"Unable to read the {package} package.");
        }

        var words = state.Contents(list).Where(word => word is not PackageWord).Reverse().Select(word => Catalog.FromProject(word, package, list.Name));

        return new(package, Layers.Package, list.Name, package, [.. words]);
    }

    public static List<SetRecord> InProject() {
        if (Packages.FindProject(WorkingFolder.Current) is not { } folder) {
            return [];
        }

        var (project, error) = Packages.Read(folder);

        if (project is null) {
            return [new(Project.FileName, Layers.Package, "", null, [], error, null)];
        }

        return Read(folder, [.. project.Dependencies.Select(dependency => dependency.Name)]);
    }
}

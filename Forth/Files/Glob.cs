namespace Forth;

internal static class Glob {
    public static SortedSet<string> Find(string pattern, string start, Func<bool> stop) {
        var root = Path.GetPathRoot(pattern) ?? "";
        var segments = Split(pattern[root.Length..]);
        var options = new EnumerationOptions { AttributesToSkip = 0 };
        var found = new SortedSet<string>(StringComparer.Ordinal);
        var stopped = false;

        if (segments.Length > 0) {
            Walk(root.Length > 0 ? root : start, root, 0);
        }

        return found;

        void Walk(string folder, string prefix, int index) {
            if (stopped || (stopped = stop())) {
                return;
            }

            var segment = segments[index];
            var last = index == segments.Length - 1;

            if (segment == "**") {
                if (!last) {
                    Walk(folder, prefix, index + 1);
                }

                foreach (var entry in Entries(folder)) {
                    if (entry.Name.StartsWith('.')) {
                        continue;
                    }

                    if (last) {
                        found.Add(prefix + entry.Name);
                    }

                    if (entry is DirectoryInfo && entry.LinkTarget is null) {
                        Walk(entry.FullName, $"{prefix}{entry.Name}/", index);
                    }
                }
            }
            else if (segment.AsSpan().IndexOfAny('*', '?') < 0) {
                var path = Path.Combine(folder, segment);

                if (last && Path.Exists(path)) {
                    found.Add(prefix + segment);
                }
                else if (!last && Directory.Exists(path)) {
                    Walk(path, $"{prefix}{segment}/", index + 1);
                }
            }
            else {
                foreach (var entry in Entries(folder)) {
                    if ((entry.Name.StartsWith('.') && !segment.StartsWith('.')) || !Matches(entry.Name, segment)) {
                        continue;
                    }

                    if (last) {
                        found.Add(prefix + entry.Name);
                    }
                    else if (entry is DirectoryInfo) {
                        Walk(entry.FullName, $"{prefix}{entry.Name}/", index + 1);
                    }
                }
            }
        }

        FileSystemInfo[] Entries(string folder) {
            try {
                return new DirectoryInfo(folder).GetFileSystemInfos("*", options);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                return [];
            }
        }
    }

    public static bool Matches(string[] path, int at, string[] segments, int index) {
        if (index == segments.Length) {
            return at == path.Length;
        }

        var segment = segments[index];

        if (segment == "**") {
            if (index == segments.Length - 1) {
                for (var next = at; next < path.Length; next++) {
                    if (path[next].StartsWith('.')) {
                        return false;
                    }
                }

                return at < path.Length;
            }

            for (var next = at; next <= path.Length; next++) {
                if (Matches(path, next, segments, index + 1)) {
                    return true;
                }

                if (next < path.Length && path[next].StartsWith('.')) {
                    return false;
                }
            }

            return false;
        }

        if (at == path.Length) {
            return false;
        }

        var name = path[at];
        var matched = segment.AsSpan().IndexOfAny('*', '?') < 0
            ? name == segment
            : !(name.StartsWith('.') && !segment.StartsWith('.')) && Matches(name, segment);

        return matched && Matches(path, at + 1, segments, index + 1);
    }

    public static bool Matches(ReadOnlySpan<char> name, ReadOnlySpan<char> pattern) {
        var n = 0;
        var p = 0;
        var star = -1;
        var resume = 0;

        while (n < name.Length) {
            if (p < pattern.Length && pattern[p] == '*') {
                star = ++p;
                resume = n;
            }
            else if (p < pattern.Length && pattern[p] == '?') {
                p++;
                n += Width(name, n);
            }
            else if (p < pattern.Length && pattern[p] == name[n]) {
                p++;
                n++;
            }
            else if (star >= 0) {
                p = star;
                resume += Width(name, resume);
                n = resume;
            }
            else {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == '*') {
            p++;
        }

        return p == pattern.Length;

        static int Width(ReadOnlySpan<char> text, int index) =>
            index + 1 < text.Length && char.IsSurrogatePair(text[index], text[index + 1]) ? 2 : 1;
    }

    public static string[] Split(string path) =>
        path.Split(OperatingSystem.IsWindows() ? ['/', '\\'] : ['/'], StringSplitOptions.RemoveEmptyEntries);
}

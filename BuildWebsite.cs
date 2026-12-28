#:package Metalsharp@1.1.0
#:package Metalsharp.LiquidTemplates@1.1.0
#:project ./Forth/Forth.csproj
#:property PublishAot=false

using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Forth;
using Metalsharp;
using Metalsharp.LiquidTemplates;

Directory.SetCurrentDirectory((string)AppContext.GetData("EntryPointFileDirectoryPath")!);

var release = args switch {
    [] => null,
    [var tag] when Release.Parse(tag, tagged: false) is { } parsed => parsed.ToString(),
    _ => null,
};

var link = new Regex(@"\]\((\w+)\.md(#[\w-]*)?\)");
var block = new Regex(@"<pre><code(?: class=""language-(?<language>[\w-]+)"")?>(?<code>[^<]*)</code></pre>");
var stack = new Regex(@"\S+");
var fenced = new Regex(@"^```[\s\S]*?^```", RegexOptions.Multiline);
var markdownLink = new Regex(@"\]\((?<target>[^)#\s]*)[^)]*\)");
var heading = new Regex(@"<h(?<level>[1-6])>(?<text>.*?)</h\k<level>>");
var capital = new Regex(@"\B[A-Z]");
var address = new Regex(@"\b(?:href|src)=""(?<target>[^""]*)""");
var identifier = new Regex(@"\bid=""(?<id>[^""]*)""");
var external = new Regex(@"^(?:[a-z][a-z0-9+.-]*:|//)", RegexOptions.IgnoreCase);
var version = new Regex(@"(?<=^\$ ians-forth --version\n)Ian's Forth .*$", RegexOptions.Multiline);

new MetalsharpProject(clearOutputDirectory: true, outputDirectory: "WebsiteOutput")
    .AddInput("Docs", "./")
    .AddOutput("Forth/icon.ico", "./")
    .Use(project => {
        foreach (var file in project.InputFiles.Where(f => f.Name.Contains("logo", StringComparison.InvariantCultureIgnoreCase))) {
            project.AddOutput(file);
        }
    })
    .Use(project => {
        foreach (var file in project.InputFiles) {
            file.Metadata["title"] = capital.Replace(file.Name, " $0");
            file.Name = file.Name switch {
                "README" => "index",
                var name => name.ToLowerInvariant()
            };
            var text = release is null ? file.Text : version.Replace(file.Text, $"Ian's Forth {release}");

            file.Contents = Encoding.UTF8.GetBytes(link.Replace(text, match => $"]({match.Groups[1].Value.ToLowerInvariant()}.html{match.Groups[2].Value})"));
        }
    })
    .Use(project => {
        SetPage[] sets = [
            .. Catalog.BuiltIn.Concat(Catalog.Official)
                .Select(set => new SetPage(
                    set.Name,
                    set.Label,
                    Words.Page(set.Name),
                    set.Layer,
                    set.Package is null && set.WordList != "FORTH" || set.Package is { } named && set.WordList != named ? set.WordList : null,
                    set.Package,
                    [.. set.Words.Select(record => new Entry(record.Name, record.Written, record.Reference![Words.Site.Length..]))],
                    set
                )),
        ];

        var links = sets
            .SelectMany(set => set.Entries)
            .ToDictionary(entry => entry.Name, entry => entry.Link);

        var places = sets
            .SelectMany(set => set.Entries.Select(entry => (entry.Name, set.Page)))
            .ToDictionary(entry => entry.Name, entry => entry.Page);

        project.AddOutput(new MetalsharpFile("", "./reference.html", new() {
            ["title"] = "Reference",
            ["template"] = "reference",
            ["layers"] = sets
                .GroupBy(set => set.Layer)
                .Select(layer => new Layer(Layers.Heading(layer.Key), Anchor(Layers.Heading(layer.Key)), [.. layer]))
                .ToArray(),
        }));

        foreach (var set in sets) {
            var entryHtmls = set.Entries.Select(entry => {
                var name = WebUtility.HtmlEncode(entry.Name);
                var blocks = entry.Help[(entry.Name.Length + 1)..].Split("\n\n");
                var blockHtmls = blocks.Skip(1).Select(block => {
                    var lines = block.Split('\n');

                    if (block.StartsWith("    ")) {
                        return $"<pre><code class=\"language-forth\">{WebUtility.HtmlEncode(string.Join('\n', lines.Select(line => line[4..])))}</code></pre>";
                    }

                    if (block.StartsWith("- ")) {
                        return $"<ul>{string.Concat(lines.Select(line => $"<li>{WebUtility.HtmlEncode(line[2..])}</li>"))}</ul>";
                    }

                    if (block.StartsWith("See also")) {
                        return $"<p>See also: {string.Join(", ", block[10..].Split(", ").Select(name => $"<a href=\"{links[name]}\"><code>{WebUtility.HtmlEncode(name)}</code></a>"))}</p>";
                    }

                    return $"<p>{WebUtility.HtmlEncode(block)}</p>";
                });

                return $"""
                    <hr>
                    <article id="{name}">
                    <h3><code>{name}</code></h3>
                    <p><samp>{WebUtility.HtmlEncode(blocks[0])}</samp></p>
                    {string.Join('\n', blockHtmls)}
                    </article>
                    """;
            });

            var note = (set.List, set.Package) switch {
                ({ } list, null) => $"<p>Apart from <code>{list}</code> itself, these words are in the {list} word list, so type <code>ALSO {list}</code> before using them.</p>",
                ({ } list, { } package) => $"<p>These words are in the {package} package, which comes with Ian's Forth, and go in the {list} word list, so type <code>REQUIRE {package}</code> and <code>ALSO {list}</code> before using them.</p>",
                (null, { } package) => $"<p>These words are in the {package} package, which comes with Ian's Forth, so type <code>REQUIRE {package}</code> before using them.</p>",
                _ => "",
            };

            project.AddOutput(new MetalsharpFile(
                $"""
                <h2>{set.Heading}</h2>
                {note}
                {string.Join('\n', entryHtmls)}
                """
                ,
                $"./{set.Page}.html",
                new() {
                    ["title"] = set.Heading,
                    ["markdown"] = $"{set.Page}.md",
                }
            ));

            project.AddOutput(new MetalsharpFile(ReferencePage.Write(set.Set, name => $"{places[name]}.md"), $"./{set.Page}.md"));
        }
    })
    .UseMarkdown()
    .Use(project => {
        var written = project.InputFiles.Where(file => file.Extension == ".md").Select(file => file.Name).ToHashSet();

        foreach (var file in project.OutputFiles.Where(file => file.Extension == ".html" && written.Contains(file.Name))) {
            var html = file.Text.Replace($"href=\"{Words.Site}", "href=\"");
            var seen = new Dictionary<string, int>();

            html = heading.Replace(html, match => {
                var level = match.Groups["level"].Value;
                var text = match.Groups["text"].Value;
                var anchor = Anchor(text);
                var count = seen.GetValueOrDefault(anchor);

                seen[anchor] = count + 1;

                return $"<h{level} id=\"{(count == 0 ? anchor : $"{anchor}-{count}")}\">{text}</h{level}>";
            });

            file.Contents = Encoding.UTF8.GetBytes(html);
        }
    })
    .Use(project => {
        var state = new State(new Output(TextWriter.Null), new Input(TextReader.Null), [], TextWriter.Null);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        state.SetOrder(state.WordLists);

        foreach (var file in project.OutputFiles.Where(file => file.FilePath.EndsWith(".html"))) {
            names.Clear();
            file.Contents = Encoding.UTF8.GetBytes(block.Replace(file.Text, match => {
                var lines = WebUtility.HtmlDecode(match.Groups["code"].Value).Split('\n');
                var reading = new Reading(names) { Lines = match.Groups["language"].Value == "forth" };
                var html = match.Groups["language"].Value switch {
                    "forth" => lines.Select(line => Painted(line, reading)),
                    "prompt" or "" when lines[0].StartsWith("||>") => lines.Select(line => line switch {
                        ['|', '|', '>', .. var code] => Span("||>", Role.Prompt) + Painted(code, reading),
                        ['.', '.', '.', .. var code] => Span("...", Role.Faint) + Painted(code, reading),
                        ['<', ..] => stack.Replace(line, item => Span(item.Value, item.Value is ['<', ..] or [_, ':'] or "..." or "hex" or "base" ? Role.Faint : Role.Item)),
                        _ => WebUtility.HtmlEncode(line),
                    }),
                    "console" or "" when lines[0].StartsWith("$ ") => lines.Select(line => line switch {
                        ['$', ' ', .. var command] => $"{Span("$", Role.Prompt)} {WebUtility.HtmlEncode(command)}",
                        "" => "",
                        _ => Span(line, Role.Faint),
                    }),
                    _ => null,
                };

                return html is null ? match.Value : $"<pre><code>{string.Join('\n', html)}</code></pre>";
            }));
        }

        string Painted(string line, Reading reading) {
            var html = new StringBuilder();
            var at = 0;

            foreach (var mark in Highlighter.Scan(state, line, reading).Where(mark => mark.Role is not (Role.Plain or Role.Unknown))) {
                html.Append(WebUtility.HtmlEncode(line[at..mark.Start])).Append(Span(line[mark.Start..mark.End], mark.Role));
                at = mark.End;
            }

            return html.Append(WebUtility.HtmlEncode(line[at..])).ToString();
        }

        static string Span(string text, Role role) =>
            $"<span class=\"{role.ToString().ToLowerInvariant()}\">{WebUtility.HtmlEncode(text)}</span>";
    })
    .Use(project => {
        var guides = link.Matches(File.ReadAllText("Docs/Guides.md"))
            .Select(match => match.Groups[1].Value.ToLowerInvariant())
            .ToHashSet();

        foreach (var file in project.OutputFiles.Where(file => file.FilePath.EndsWith(".html"))) {
            file.Metadata["page"] = file.Name;
            file.Metadata["guide"] = guides.Contains(file.Name);

            if (release is null) {
                file.Metadata["unreleased"] = true;
            }

            if (file.Name == "index") {
                file.Contents = Encoding.UTF8.GetBytes(file.Text.Replace("<!-- version -->", release is null ? "main" : $"v{release}"));
            }
        }
    })
    .AddInput(new MetalsharpFile(
        filePath: "templates/layout.liquid",
        text: """
            <!doctype html>
            <html lang="en">
            <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>{% if page != "index" %}{{ title | escape }} | {% endif %}Ian's Forth</title>
                {% if unreleased %}<meta name="robots" content="noindex">{% endif %}
                <link rel="icon" href="icon.ico" sizes="32x32">
                <link rel="icon" href="logo.svg" type="image/svg+xml">
                {% if markdown %}<link rel="alternate" type="text/markdown" href="{{ markdown }}">{% endif %}
                <link rel="stylesheet" href="https://fonts.googleapis.com/css?family=Roboto:300,300italic,700,700italic&amp;display=swap">
                <link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Fira+Code:wght@300..700&amp;display=swap">
                <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/normalize.css@8.0.1/normalize.min.css">
                <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/milligram@1.4.1/dist/milligram.min.css">
                <style>
                    html { scroll-padding-top: 7rem; }
                    body { display: flex; flex-direction: column; min-height: 100dvh; }
                    main { flex-grow: 1; }
                    code, pre, samp { font-family: "Fira Code", monospace; font-variant-ligatures: contextual; font-feature-settings: "calt" 1; }
                    pre { background: #303030; color: #f8f8f2; border: none;
                        code { background: none; }
                        .immediate { color: #f92672; }
                        .parsing, .prompt { color: #a6e22e; }
                        .name { color: #66d9ef; }
                        .number { color: #ae81ff; }
                        .text { color: #e6db74; }
                        .comment, .faint { color: #AAA; }
                        .item { padding: 0 1ch; background: #666; color: white; }
                    }
                    pre { position: relative; }
                    pre .copy { position: absolute; top: 0.5rem; right: 0.5rem; height: auto; margin: 0; padding: 0 1rem; border: none; border-radius: 0.3rem; background: #4a4a4a; color: #ddd; font-size: 1.2rem; font-weight: normal; line-height: 2.4rem; letter-spacing: normal; text-transform: none; user-select: none; opacity: 0; }
                    pre:hover .copy, pre .copy:focus-visible { opacity: 1; }
                    pre .copy:hover { background: #5a5a5a; color: white; }
                    @media (hover: none) { pre .copy { opacity: 1; } }
                    header { position: sticky; top: 0; z-index: 1; margin-bottom: 3rem; border-bottom: 0.1rem solid whitesmoke; background: white; }
                    a { color: #88bc20; code { color: dimgray; } }
                    a:hover>code { color: #88bc20; }
                    header nav { display: flex; flex-wrap: wrap; justify-content: space-between; column-gap: 3rem;
                        ul, li { margin: 0; }
                        ul { display: flex; flex-wrap: wrap; column-gap: 3rem; list-style: none; }
                        a { display: block; color: #606c76; line-height: 6rem; white-space: nowrap; }
                        a:hover, a[aria-current] { color: #88bc20; }
                    }
                    @media (max-width: 40rem) {
                        header { position: static; }
                        header nav { a { line-height: 4rem; } ul { column-gap: 2rem; } }
                    }
                    .unreleased { margin: 0; padding: 1rem; background: #f4f5f6; text-align: center; }
                    footer { border-top: 0.1rem solid whitesmoke;
                        p { margin: 0; color: #606c76; line-height: 6rem; }
                    }
                </style>
            </head>
            <body>

            {% if unreleased %}<p class="unreleased">These pages are for main, which has changes that no release has yet. <a href="https://ian.wold.guru/Forth/">The latest release's pages</a> describe what the install commands install.</p>{% endif %}
            <header>
                <nav class="container">
                    <a href="index.html"><img src="./logo.svg" height="18" style="margin-bottom: -3px">&nbsp;&nbsp;Ian's Forth</a>
                    <ul>
                        <li><a {% if page == "getstarted" %}aria-current="page" {% elsif page == "install" %}aria-current="true" {% endif %}href="getstarted.html">Get Started</a></li>
                        <li><a {% if page == "guides" %}aria-current="page" {% elsif guide %}aria-current="true" {% endif %}href="guides.html">Guides</a></li>
                        <li><a {% if page == "reference" %}aria-current="page" {% elsif page contains "reference" %}aria-current="true" {% endif %}href="reference.html">Reference</a></li>
                        <li><a href="https://github.com/IanWold/Forth">GitHub</a></li>
                    </ul>
                </nav>
            </header>
            <main class="container">{{ content }}</main>
            <footer>
                <div class="container">
                    <p>Ian's Forth is released under the <a href="https://github.com/IanWold/Forth/blob/main/LICENSE">MIT License</a>.</p>
                </div>
            </footer>
            <script>
                for (const pre of document.querySelectorAll("pre")) {
                    const button = document.createElement("button");

                    button.type = "button";
                    button.className = "copy";
                    button.textContent = "Copy";
                    button.addEventListener("click", async () => {
                        const lines = pre.querySelector("code").textContent.split("\n");
                        const prompt = lines[0].startsWith("||>") ? /^(?:\|\|>|\.\.\.) ?/ : lines[0].startsWith("$ ") ? /^\$ / : null;
                        const typed = prompt ? lines.filter(line => prompt.test(line)).map(line => line.replace(prompt, "")).filter(line => line.trim()) : lines;

                        await navigator.clipboard.writeText(typed.join("\n").trimEnd());
                        button.textContent = "Copied";
                        setTimeout(() => button.textContent = "Copy", 1500);
                    });
                    pre.append(button);
                }
            </script>
            </body>
            </html>
            """
    ))
    .AddInput(new MetalsharpFile(
        filePath: "templates/reference.liquid",
        text: """
            <input type="search" aria-label="Filter words" placeholder="Filter words, like DUP or &gt;R" autocomplete="off" autocapitalize="none" spellcheck="false">
            <p class="empty" role="status" hidden>No words match.</p>

            {% for layer in layers %}
            <section class="layer">
                <h2 id="{{ layer.Id }}">{{ layer.Heading }}</h2>
                {% for set in layer.Sets %}
                <section class="set">
                    <h3><a href="{{ set.Page }}.html">{{ set.Label }}</a></h3>
                    <p>
                    {% for entry in set.Entries %}
                        <a href="{{ entry.Link | escape }}"><code>{{ entry.Name | escape }}</code></a>
                    {% endfor %}
                    </p>
                </section>
                {% endfor %}
            </section>
            {% endfor %}

            <script>
                const filter = document.querySelector("input");
                const empty = document.querySelector(".empty");
                const layers = [...document.querySelectorAll(".layer")];

                filter.addEventListener("input", () => {
                    const query = filter.value.trim().toUpperCase();

                    for (const layer of layers) {
                        const sets = [...layer.querySelectorAll(".set")];

                        for (const set of sets) {
                            const words = [...set.querySelectorAll("p a")];

                            for (const word of words) {
                                word.hidden = !word.textContent.includes(query);
                            }

                            set.hidden = words.every(word => word.hidden);
                        }

                        layer.hidden = sets.every(set => set.hidden);
                    }

                    empty.hidden = layers.some(layer => !layer.hidden);
                });
            </script>
            """
    ))
    .UseLiquidTemplates("templates", loadFromFilesystem: false)
    .Use(project => {
        var files = project.OutputFiles.Select(file => Path.GetFileName(file.FilePath)).ToHashSet();
        var ids = project.OutputFiles
            .Where(file => file.FilePath.EndsWith(".html"))
            .ToDictionary(file => Path.GetFileName(file.FilePath), file => identifier.Matches(file.Text).Select(match => WebUtility.HtmlDecode(match.Groups["id"].Value)).ToHashSet());

        var broken = project.OutputFiles
            .Where(file => file.FilePath.EndsWith(".md"))
            .SelectMany(file => markdownLink.Matches(fenced.Replace(file.Text, ""))
                .Select(match => match.Groups["target"].Value)
                .Where(target => !files.Contains(target))
                .Select(target => $"{Path.GetFileName(file.FilePath)} links to {target}, which isn't on the site."))
            .Concat(project.OutputFiles
                .Where(file => file.FilePath.EndsWith(".html"))
                .SelectMany(file => address.Matches(file.Text)
                    .Select(match => WebUtility.HtmlDecode(match.Groups["target"].Value))
                    .Where(target => !external.IsMatch(target) && Missing(target, Path.GetFileName(file.FilePath)) is not null)
                    .Select(target => $"{Path.GetFileName(file.FilePath)} links to {target}, {Missing(target, Path.GetFileName(file.FilePath))}.")))
            .Distinct()
            .ToList();

        if (broken.Count > 0) {
            Console.Error.WriteLine(string.Join('\n', broken));
            Environment.Exit(1);
        }

        string? Missing(string target, string from) {
            var hash = target.IndexOf('#');
            var page = hash < 0 ? target : target[..hash];
            var file = page.Length == 0 ? from : page.StartsWith("./") ? page[2..] : page;

            if (!files.Contains(file)) {
                return "which isn't on the site";
            }

            return hash < 0 || ids.TryGetValue(file, out var there) && there.Contains(Uri.UnescapeDataString(target[(hash + 1)..]))
                ? null
                : $"but {file} has no {Uri.UnescapeDataString(target[hash..])}";
        }
    })
    .Build();

static string Anchor(string html) =>
    Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", "")).Trim().ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-');

record SetPage(string Heading, string Label, string Page, string Layer, string? List, string? Package, Entry[] Entries, SetRecord Set);

record Entry(string Name, string Help, string Link);

record Layer(string Heading, string Id, SetPage[] Sets);

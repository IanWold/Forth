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

var link = new Regex(@"\]\((\w+)\.md(#[\w-]*)?\)");
var block = new Regex(@"<pre><code(?: class=""language-(?<language>[\w-]+)"")?>(?<code>[^<]*)</code></pre>");
var stack = new Regex(@"\S+");
var misread = new Regex(@"^(?:>|#{1,6}(?: |$)|[+*](?: |$)|-$|```|~~~|<[A-Za-z/!?]|[-*_=](?: *[-*_=]){2,} *$|=+ *$)");
var numbered = new Regex(@"^(\d{1,9})([.)])(?= |$)");
var fenced = new Regex(@"^```[\s\S]*?^```", RegexOptions.Multiline);
var markdownLink = new Regex(@"\]\((?<target>[^)#\s]*)[^)]*\)");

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
            file.Name = file.Name switch {
                "README" => "index",
                var name => name.ToLowerInvariant()
            };
            file.Contents = Encoding.UTF8.GetBytes(link.Replace(file.Text, match => $"]({match.Groups[1].Value.ToLowerInvariant()}.html{match.Groups[2].Value})"));
        }
    })
    .Use(project => {
        var sections = Words.Sets()
            .Select(set => {
                var page = $"reference-{set.Heading.ToLowerInvariant().Replace(' ', '-')}";
                var aliases = Words.Aliases
                    .Where(alias => set.Words.Any(word => word.Name == alias.Name))
                    .Select(alias => Words.Dictionary[alias.Alias]);

                return new Section(set.Heading, page, set.List, null, [
                    .. set.Words.Concat(aliases).Select(word => new Entry(
                        word.Name,
                        word.Help.ReplaceLineEndings("\n"),
                        $"{page}.html#{Uri.EscapeDataString(word.Name)}"
                    )),
                ]);
            })
            .Concat(FirstParty.Sets().Select(set => {
                var page = $"reference-{set.Heading.ToLowerInvariant().Replace(' ', '-')}";

                return new Section(set.Heading, page, null, set.Package, [
                    .. set.Words.Select(word => new Entry(
                        word.Name,
                        word.Help.ReplaceLineEndings("\n"),
                        $"{page}.html#{Uri.EscapeDataString(word.Name)}"
                    )),
                ]);
            }))
            .OrderBy(s => s.Heading)
            .ToArray();

        var links = sections
            .SelectMany(section => section.Entries)
            .ToDictionary(entry => entry.Name, entry => entry.Link);

        var pages = sections
            .SelectMany(section => section.Entries.Select(entry => (entry.Name, section.Page)))
            .ToDictionary(entry => entry.Name, entry => entry.Page);

        project.AddOutput(new MetalsharpFile("", "./reference.html", new() {
            ["template"] = "reference",
            ["sections"] = sections,
        }));

        foreach (var section in sections) {
            var entryHtmls = section.Entries.Select(entry => {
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

            project.AddOutput(new MetalsharpFile(
                $"""
                <h2>{section.Heading}</h2>
                {(section.List is { } list ? $"<p>Apart from <code>{list}</code> itself, these words are in the {list} word list, so type <code>ALSO {list}</code> before using them.</p>" : "")}
                {(section.Package is { } package ? $"<p>These words are in the {package} package, which comes with Ian's Forth, so type <code>REQUIRE {package}</code> before using them.</p>" : "")}
                {string.Join('\n', entryHtmls)}
                """
                ,
                $"./{section.Page}.html",
                new() {
                    ["parent"] = "Reference",
                    ["markdown"] = $"{section.Page}.md",
                }
            ));

            var markdown = new StringBuilder($"# {section.Heading}\n\nThese are the words in the {section.Heading} word set of Ian's Forth, with the help that `ians-forth --help` prints for each one.\n");

            if (section.List is { } named) {
                markdown.Append($"\nApart from `{named}` itself, these words are in the {named} word list, so type `ALSO {named}` before using them.\n");
            }

            if (section.Package is { } required) {
                markdown.Append($"\nThese words are in the {required} package, which comes with Ian's Forth, so type `REQUIRE {required}` before using them.\n");
            }

            foreach (var entry in section.Entries) {
                var blocks = entry.Help[(entry.Name.Length + 1)..].Split("\n\n");

                markdown.Append($"\n## `{entry.Name} {blocks[0]}`\n");

                foreach (var block in blocks.Skip(1)) {
                    var lines = block.Split('\n');

                    markdown.Append('\n').Append(block switch {
                        ['-', ' ', ..] => block,
                        _ when block.StartsWith("    ") => $"```forth\n{string.Join('\n', lines.Select(line => line[4..]))}\n```",
                        _ when block.StartsWith("See also") => $"See also: {string.Join(", ", block[10..].Split(", ").Select(name => $"[`{name}`]({pages[name]}.md)"))}",
                        _ => string.Join('\n', lines.Select(line => numbered.Replace(misread.IsMatch(line) ? $"\\{line}" : line, "$1\\$2"))),
                    }).Append('\n');
                }
            }

            project.AddOutput(new MetalsharpFile(markdown.ToString(), $"./{section.Page}.md"));
        }
    })
    .UseMarkdown()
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
                    "" when lines[0].StartsWith("||>") => lines.Select(line => line switch {
                        ['|', '|', '>', .. var code] => Span("||>", Role.Prompt) + Painted(code, reading),
                        ['.', '.', '.', .. var code] => Span("...", Role.Faint) + Painted(code, reading),
                        ['<', ..] => stack.Replace(line, item => Span(item.Value, item.Value is ['<', ..] or [_, ':'] or "..." or "hex" or "base" ? Role.Faint : Role.Item)),
                        _ => WebUtility.HtmlEncode(line),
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
            .Append("guides")
            .ToHashSet();

        foreach (var file in project.OutputFiles) {
            file.Metadata["page"] = file.Name;
            file.Metadata["guide"] = guides.Contains(file.Name);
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
                <title>Ian's Forth</title>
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
                    header { position: sticky; top: 0; z-index: 1; margin-bottom: 3rem; border-bottom: 0.1rem solid whitesmoke; background: white; }
                    a { color: #88bc20; }
                    nav { display: flex; justify-content: space-between;
                        ul, li { margin: 0; }
                        ul { display: flex; gap: 3rem; list-style: none; }
                        a { display: block; color: #606c76; line-height: 6rem; }
                        a:hover, a[aria-current] { color: #88bc20; }
                    }
                    footer { border-top: 0.1rem solid whitesmoke;
                        p { margin: 0; color: #606c76; line-height: 6rem; }
                    }
                </style>
            </head>
            <body>

            <header>
                <nav class="container">
                    <a href="index.html"><img src="./logo.svg" height="18" style="margin-bottom: -3px">&nbsp;&nbsp;Ian's Forth</a>
                    <ul>
                        <li><a {% if page == "install" %}aria-current="page" {% endif %}href="install.html">Install</a></li>
                        <li><a {% if guide %}aria-current="page" {% endif %}href="guides.html">Guides</a></li>
                        <li><a {% if page contains "reference" %}aria-current="page" {% endif %}href="reference.html">Reference</a></li>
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
            </body>
            </html>
            """
    ))
    .AddInput(new MetalsharpFile(
        filePath: "templates/reference.liquid",
        text: """
            <input type="search" aria-label="Filter words" placeholder="Filter words, like DUP or &gt;R" autocomplete="off" autocapitalize="none" spellcheck="false">
            <p class="empty" role="status" hidden>No words match.</p>

            {% for section in sections %}
            <section>
                <h2>{{ section.Heading }}</h2>
                <p>
                {% for entry in section.Entries %}
                    <a href="{{ entry.Link | escape }}"><code>{{ entry.Name | escape }}</code></a>
                {% endfor %}
                </p>
            </section>
            {% endfor %}

            <script>
                const filter = document.querySelector("input");
                const empty = document.querySelector(".empty");
                const sections = [...document.querySelectorAll("section")];

                filter.addEventListener("input", () => {
                    const query = filter.value.trim().toUpperCase();

                    for (const section of sections) {
                        const words = [...section.querySelectorAll("a")];

                        for (const word of words) {
                            word.hidden = !word.textContent.includes(query);
                        }

                        section.hidden = words.every(word => word.hidden);
                    }

                    empty.hidden = sections.some(section => !section.hidden);
                });
            </script>
            """
    ))
    .UseLiquidTemplates("templates", loadFromFilesystem: false)
    .Use(project => {
        var files = project.OutputFiles.Select(file => Path.GetFileName(file.FilePath)).ToHashSet();
        var broken = project.OutputFiles
            .Where(file => file.FilePath.EndsWith(".md"))
            .SelectMany(file => markdownLink.Matches(fenced.Replace(file.Text, ""))
                .Select(match => match.Groups["target"].Value)
                .Where(target => !files.Contains(target))
                .Select(target => $"{Path.GetFileName(file.FilePath)} links to {target}, which isn't on the site."))
            .ToList();

        if (broken.Count > 0) {
            Console.Error.WriteLine(string.Join('\n', broken));
            Environment.Exit(1);
        }
    })
    .Build();

record Section(string Heading, string Page, string? List, string? Package, Entry[] Entries);

record Entry(string Name, string Help, string Link);

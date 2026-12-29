#:package Metalsharp@1.1.0
#:package Metalsharp.LiquidTemplates@1.1.0
#:project ./Forth/Forth.csproj
#:property PublishAot=false

using System.Net;
using System.Text;
using System.Text.Json;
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
var inline = new Regex(@"<pre\b[\s\S]*?</pre>|<a\b[\s\S]*?</a>|<code>(?<name>[^<]*)</code>");
var titled = new Regex(@"^#+ \[(?<title>[^\]]+)\]\((?<page>\w+)\.md\)", RegexOptions.Multiline);
var section = new Regex(@"<h(?<level>[1-6]) id=""(?<id>[^""]*)"">(?<text>.*?)</h\k<level>>");
var only = new Regex(@"^<a href=""(?<target>[^""]*)"">[^<]*</a>$");
var quoted = new Regex(@"`([^`]*)`");

SetPage[] sets = [
    .. Catalog.BuiltIn.Concat(Catalog.Official)
        .Select(set => new SetPage(
            set.Name,
            set.Label,
            Words.Page(set.Name),
            set.Layer,
            set.Package is null && set.WordList != "FORTH" || set.Package is { } named && set.WordList != named ? set.WordList : null,
            set.Package,
            [.. set.Words.Select(record => new Entry(record.Name, record.Written, $"{Words.Page(set.Name)}.html#{Uri.EscapeDataString(record.Name)}", record.From, record.Effect ?? "", record.About))],
            set
        )),
];

var links = sets
    .SelectMany(set => set.Entries)
    .ToDictionary(entry => entry.Name, entry => entry.Link);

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
                        return $"<p>See also: {string.Join(", ", block[10..].Split(", ").Select(name => $"<a href=\"{Address(name)}\"><code>{WebUtility.HtmlEncode(name)}</code></a>"))}</p>";
                    }

                    return $"<p>{WebUtility.HtmlEncode(block)}</p>";
                });

                return $"""
                    <hr>
                    <article id="{name}">
                    <h3><code>{name}</code></h3>
                    <p><samp>{WebUtility.HtmlEncode(blocks[0])}</samp><br>{quoted.Replace(WebUtility.HtmlEncode(entry.From), "<code>$1</code>")}</p>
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

            html = inline.Replace(html, match => match.Groups["name"].Success && WebUtility.HtmlDecode(match.Groups["name"].Value) is var name && links.ContainsKey(name)
                ? $"<a href=\"{Address(name)}\">{match.Value}</a>"
                : match.Value
            );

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

            foreach (var mark in Highlighter.Scan(state, line, reading)) {
                var text = line[mark.Start..mark.End];
                var name = mark.Role == Role.Unknown && FirstParty.TryGetWord(text, out var packaged, out _)
                    ? packaged.Name
                    : mark.Word?.Name;
                var painted = mark.Role is Role.Plain or Role.Unknown ? WebUtility.HtmlEncode(text) : Span(text, mark.Role);

                if (name is not null && links.ContainsKey(name)) {
                    painted = $"<a href=\"{Address(name)}\" tabindex=\"-1\">{painted}</a>";
                }
                else if (mark.Role is Role.Plain or Role.Unknown) {
                    continue;
                }

                html.Append(WebUtility.HtmlEncode(line[at..mark.Start])).Append(painted);
                at = mark.End;
            }

            return html.Append(WebUtility.HtmlEncode(line[at..])).ToString();
        }

        static string Span(string text, Role role) =>
            $"<span class=\"{role.ToString().ToLowerInvariant()}\">{WebUtility.HtmlEncode(text)}</span>";
    })
    .Use(project => {
        var titles = titled.Matches(File.ReadAllText("Docs/Guides.md"))
            .ToDictionary(match => match.Groups["page"].Value.ToLowerInvariant(), match => match.Groups["title"].Value);

        var written = project.InputFiles.Where(file => file.Extension == ".md").Select(file => file.Name).ToHashSet();

        var words = sets.SelectMany(set => set.Entries.Select(entry => (string[])[entry.Name, entry.Effect, set.Label, entry.About, entry.Link]));

        var pages = project.OutputFiles
            .Where(file => file.Extension == ".html" && written.Contains(file.Name))
            .SelectMany(file => section.Matches(file.Text).Select(match => (string[])[
                Plain(match.Groups["text"].Value),
                file.Name == "index"
                    ? "Ian's Forth"
                    : titles.GetValueOrDefault(file.Name) ?? (string)file.Metadata["title"],
                only.Match(match.Groups["text"].Value) is { Success: true } page
                    ? page.Groups["target"].Value
                    : $"{file.Name}.html#{match.Groups["id"].Value}",
            ]))
            .Concat(sets.Select(set => (string[])[set.Heading, "Reference", $"{set.Page}.html"]));

        project.AddOutput(new MetalsharpFile(
            $$"""
            const index = {{JsonSerializer.Serialize(new { words, pages })}};
            const box = document.querySelector(".search");
            const input = box.querySelector("input");
            const list = box.querySelector("ol");
            const small = new Set(["a", "an", "the", "of", "to", "in", "on", "is", "it", "its", "and", "or", "for", "from", "with", "by", "at", "as", "be", "that", "this", "how", "do", "does", "what"]);
            const tokens = text => text.toLowerCase().match(/[\p{L}\p{N}]+/gu) ?? [];
            const same = (token, term) => token.startsWith(term) && token.length - term.length <= 3;
            const escape = text => text.replace(/[&<>"]/g, character => `&#${character.charCodeAt(0)};`);

            const entries = [
                ...index.words.map(([name, effect, where, about, href]) => ({ name, effect, where, about, href, word: 1 })),
                ...index.pages.map(([name, where, href]) => ({ name, effect: "", where, about: "", href, word: 0 })),
            ].map(entry => ({ ...entry, key: entry.name.toLowerCase(), names: tokens(entry.name), text: tokens(`${entry.effect} ${entry.where} ${entry.about}`) }));

            function find(query) {
                const terms = tokens(query).filter(term => term.length > 1);
                const asked = terms.some(term => !small.has(term)) ? terms.filter(term => !small.has(term)) : terms;
                const found = [];

                for (const entry of entries) {
                    const tier = entry.key === query ? 0 : entry.key.startsWith(query) ? 1 : 2;
                    const places = tier < 2 ? [] : asked.map(term => entry.names.some(token => same(token, term)) ? 3 : entry.text.some(token => same(token, term)) ? 1 : 0);
                    const matched = places.filter(place => place > 0).length;

                    if (tier < 2 || matched > 0) {
                        found.push({ entry, tier, matched, score: places.reduce((sum, place) => sum + place, 0) });
                    }
                }

                return found
                    .sort((a, b) => a.tier - b.tier || b.matched - a.matched || b.score - a.score || b.entry.word - a.entry.word || a.entry.name.length - b.entry.name.length)
                    .slice(0, 10)
                    .map(match => match.entry);
            }

            function show() {
                const query = input.value.trim().toLowerCase();
                const found = query ? find(query) : [];

                list.innerHTML = found
                    .map(entry => `<li><a href="${escape(entry.href)}">${entry.word ? `<code>${escape(entry.name)}</code> <samp>${escape(entry.effect)}</samp>` : `<strong>${escape(entry.name)}</strong>`} <small>${escape(entry.where)}</small><span>${escape(entry.about)}</span></a></li>`)
                    .join("") || "<li>Nothing matches.</li>";

                list.hidden = !query;
            }

            input.addEventListener("input", show);
            input.addEventListener("focus", show);

            box.addEventListener("keydown", event => {
                const stops = [input, ...list.querySelectorAll("a")];
                const at = stops.indexOf(document.activeElement);

                if (event.key === "Enter" && at === 0 && stops.length > 1) {
                    stops[1].click();
                }
                else if (event.key === "ArrowDown" || event.key === "ArrowUp") {
                    event.preventDefault();
                    stops[(at + (event.key === "ArrowDown" ? 1 : stops.length - 1)) % stops.length].focus();
                }
                else if (event.key === "Escape") {
                    input.focus();
                    list.hidden = true;
                }
            });

            document.addEventListener("click", event => {
                if (!box.contains(event.target)) {
                    list.hidden = true;
                }
            });

            show();
            """
            ,
            "./search.js"
        ));
    })
    .Use(project => {
        var guides = link.Matches(File.ReadAllText("Docs/Guides.md"))
            .Select(match => match.Groups[1].Value.ToLowerInvariant())
            .ToHashSet();

        foreach (var file in project.OutputFiles.Where(file => file.FilePath.EndsWith(".html"))) {
            file.Metadata["page"] = file.Name;
            file.Metadata["guide"] = guides.Contains(file.Name);
            file.Metadata["tool"] = ((string[])["language", "errors", "commandline", "jsonclioutput", "projects", "platforms", "conformance", "glossary"]).Contains(file.Name);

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
                    main { flex-grow: 1; overflow-wrap: anywhere;
                        ul { text-indent: -1.5em; padding-left: 2.5em; ul { font-size: 100%; margin-left: 0; } }
                    }
                    code { white-space: normal; }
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
                        a, a:hover { color: inherit; }
                        a:hover { text-decoration: underline; }
                    }
                    pre { position: relative; }
                    pre .copy { position: absolute; top: 0.5rem; right: 0.5rem; height: auto; margin: 0; padding: 0 1rem; border: none; border-radius: 0.3rem; background: #4a4a4a; color: #ddd; font-size: 1.2rem; font-weight: normal; line-height: 2.4rem; letter-spacing: normal; text-transform: none; user-select: none; opacity: 0; }
                    pre:hover .copy, pre .copy:focus-visible { opacity: 1; }
                    pre .copy:focus-visible { outline: auto; }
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
                    header .search { flex-grow: 1; align-self: center; position: relative;
                        @media (max-width: 40rem) { flex-basis: 100%; max-width: none; }
                        input { margin: 0; }
                        input:focus { border-color: #88bc20; }
                        ol { position: absolute; z-index: 2; left: 0; width: auto; max-height: 70vh; overflow-y: auto; margin: -3px 0 0; list-style: none; background: white; border: 0.1rem solid #88bc20; border-top: 0; border-radius: 0 0 0.4rem 0.4rem; }
                        li { margin: 0; padding: 0.8rem 1.2rem; }
                        li:has(a) { padding: 0; }
                        a { display: block; padding: 0.8rem 1.2rem; color: #606c76; line-height: 1.5; white-space: normal; }
                        a:hover, a:focus { background: #f4f5f6; color: #606c76; }
                        samp, small { color: #9b9b9b; }
                        span { display: block; }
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
                    <a href="index.html"><img src="./logo.svg" alt="" height="18" style="margin-bottom: -3px">&nbsp;&nbsp;Ian's Forth</a>
                    <div class="search">
                        <input type="search" aria-label="Search the words and pages" placeholder="Search the documentation..." autocomplete="off" autocapitalize="none" spellcheck="false">
                        <ol hidden></ol>
                    </div>
                    <ul>
                        <li><a {% if page == "getstarted" %}aria-current="page" {% elsif page == "install" %}aria-current="true" {% endif %}href="getstarted.html">Get Started</a></li>
                        <li><a {% if page == "guides" %}aria-current="page" {% elsif guide %}aria-current="true" {% endif %}href="guides.html">Guides</a></li>
                        <li><a {% if page == "reference" %}aria-current="page" {% elsif page contains "reference" or tool %}aria-current="true" {% endif %}href="reference.html">Reference</a></li>
                    </ul>
                </nav>
            </header>
            <main class="container">{{ content }}</main>
            <footer>
                <div class="container" style="text-align: center;">
                    <p>Ian's Forth and this website are hosted on <a href="https://github.com/IanWold/Forth">GitHub</a> • <a href="https://github.com/IanWold/Forth/releases">Releases</a> • <a href="https://github.com/IanWold/Forth?tab=contributing-ov-file#contributing">Contributing</a> • <a href="https://github.com/IanWold/Forth?tab=security-ov-file#security">Security</a> • <a href="https://github.com/IanWold/Forth/blob/main/LICENSE">MIT License</a>.</p>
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

                document.querySelector(".search input").addEventListener("focus", () => document.body.append(Object.assign(document.createElement("script"), { src: "search.js" })), { once: true });
            </script>
            </body>
            </html>
            """
    ))
    .AddInput(new MetalsharpFile(
        filePath: "templates/reference.liquid",
        text: """
            {% for layer in layers %}
            <section class="layer">
                <h2 id="{{ layer.Id }}">{{ layer.Heading }}</h2>
                {% for set in layer.Sets %}
                <section class="set">
                    <h3><a href="{{ set.Page }}.html">{{ set.Label }}</a></h3>
                    <p>
                    {% for entry in set.Entries %}
                        <a id="{{ entry.Name | escape }}" href="{{ entry.Link | escape }}"><code>{{ entry.Name | escape }}</code></a>
                    {% endfor %}
                    </p>
                </section>
                {% endfor %}
            </section>
            {% endfor %}
            <section class="layer">
                <h2 id="the-language-and-tools">The language and tools</h2>
                <section class="set">
                    <h3><a href="language.html">The Language</a></h3>
                    <p>How text is read and compiled, numbers, strings, memory, the stacks, word lists, control structures, locals, exceptions, the notation of stack effects, and the limits.</p>
                </section>
                <section class="set">
                    <h3><a href="errors.html">Errors</a></h3>
                    <p>Every exception, with the message it prints, what causes it, and what to do about it.</p>
                </section>
                <section class="set">
                    <h3><a href="commandline.html">The Command Line</a></h3>
                    <p>Every option of <code>ians-forth</code>, its exit statuses, and the environment variables it reads.</p>
                </section>
                <section class="set">
                    <h3><a href="jsonclioutput.html">JSON Output of the Command Line</a></h3>
                    <p>The documents that <code>--json</code> prints, member by member.</p>
                </section>
                <section class="set">
                    <h3><a href="projects.html">Projects and Packages</a></h3>
                    <p>Project files, <code>project.lock</code>, where <code>REQUIRE</code> looks, how <code>--get</code> chooses versions, and what a built program carries.</p>
                </section>
                <section class="set">
                    <h3><a href="platforms.html">Platforms</a></h3>
                    <p>What a release needs, and what differs between Linux, macOS and Windows.</p>
                </section>
                <section class="set">
                    <h3><a href="conformance.html">Standard Conformance</a></h3>
                    <p>Every choice that the Forth 2012 standard leaves to each system, and what Ian's Forth does.</p>
                </section>
                <section class="set">
                    <h3><a href="glossary.html">Glossary</a></h3>
                    <p>The terms these pages use, and what other languages call them.</p>
                </section>
            </section>

            <script>
                function forward() {
                    const name = decodeURIComponent(location.hash.slice(1));
                    const word = document.getElementById(name) ?? document.getElementById(name.toUpperCase());

                    if (word?.matches(".set a")) {
                        location.replace(word.href);
                    }
                }

                window.addEventListener("hashchange", forward);
                forward();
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
    Regex.Replace(Plain(html).ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-');

static string Plain(string html) =>
    WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", "")).Trim();

static string Address(string name) =>
    $"reference.html#{Uri.EscapeDataString(name)}";

record SetPage(string Heading, string Label, string Page, string Layer, string? List, string? Package, Entry[] Entries, SetRecord Set);

record Entry(string Name, string Help, string Link, string From, string Effect, string About);

record Layer(string Heading, string Id, SetPage[] Sets);

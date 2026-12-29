<div align="center">

<h1><img src="Docs/logo.svg" height="24">&nbsp;&nbsp;Ian's Forth</h1>

<a href="https://github.com/IanWold/Forth/releases"><img src="https://img.shields.io/github/v/release/ianwold/forth?include_prereleases&style=for-the-badge" /></a>

A modern, general-purpose [Forth](https://en.wikipedia.org/wiki/Forth_(programming_language)) for everyday programming

[Install](https://github.com/IanWold/Forth/releases) • [Guides](Docs/Guides.md) • [Reference](https://ian.wold.guru/Forth/reference.html)

</div>

---

Ian's Forth implements the [Forth 2012 Standard](https://forth-standard.org/standard/index) and extends it with [practical facilities](https://ian.wold.guru/Forth/extensions.html) for concurrency, packages, scripting, and application development. It comes with [modern developer tooling](https://ian.wold.guru/Forth/editing.html) to support modern development activities, and thorough, fully tested [documentation for every word](https://ian.wold.guru/Forth/reference.html).

This is a whole web server, which greets whoever's name is in the path:

```forth hello.fth
ALSO NET
: GREET ( addr u -- )  S" Hello, %s!" FORMAT 200 RESPOND ;
: HELLO ( -- )  REQUEST-PATH S" ^/(\w+)$" MATCH? IF  1 GROUP GREET  THEN ;
8080 ' HELLO HTTP-SERVE
```

Save this as `hello.fth`, run `ians-forth hello.fth`, and visit `http://localhost:8080/Ian` to see `Hello, Ian!`.

## Getting Started

**On Linux or macOS:**

```
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
```

**On Windows, in PowerShell:**

```
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

Once installed, `ians-forth` starts the prompt and `ians-forth my-program.fth` runs a program. From here, visit:

* [**Getting Started**](https://ian.wold.guru/Forth/getstarted.html) fully walks through installation and running Ian's Forth for the first time.
* [**Forth's Model**](https://ian.wold.guru/Forth/tutorial.html) tutorial introduces Forth from the ground up.
* [**Writing a Package**](https://ian.wold.guru/Forth/writepackage.html) introduces the package system: creating, testing, and consuming packages.
* [**Idiomatic Ian's Forth**](https://ian.wold.guru/Forth/guides.html#idiomatic-ians-forth) thoroughly covers best practices to write clear, concise Forth.

## Principles

* **Stay true to Forth.** Build on the standard and preserve the language's simplicity, interactivity, and extensibility.
* **Favor composition.** Provide small, orthogonal words and consistent abstractions that work together.
* **Make programming pleasant and practical.** Maintain comprehensiveness, leave specialized needs to external packages.
* **Make behavior explicit.** Keep control flow, resource ownership, and failure visible and predictable.
* **Make the language learnable and dependable.** Treat documentation, tooling, and tests as essential parts of the language.

## Contributing

If you'd like to work on Ian's Forth itself, [CONTRIBUTING.md](CONTRIBUTING.md) covers building from source, running the tests, and guidelines. [Design.md](Docs/Design.md) explains the decisions behind the language.

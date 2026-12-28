<div align="center">

<h1><img src="Docs/logo.svg" height="24">&nbsp;&nbsp;Ian's Forth</h1>

<a href="https://github.com/IanWold/Forth/releases"><img src="https://img.shields.io/github/v/release/ianwold/forth?include_prereleases&style=for-the-badge" /></a>

A modern, general-purpose [Forth](https://en.wikipedia.org/wiki/Forth_(programming_language)) for everyday programming

[Install](https://github.com/IanWold/Forth/releases) • [Guides](Docs/Guides.md) • [Reference](https://ian.wold.guru/Forth/reference.html)

</div>

---

Ian's Forth combines standard Forth with practical facilities for concurrency, modularity, scripting, and application development. Underneath, it's compliant with the [2012 Forth Standard](https://forth-standard.org/standard/index) and verified directly against the [standard's test suite](https://github.com/Forth-Standard/forth-standard-test-suite), and every word explains itself, with help whose examples are tested.

## Getting Started

You can download and install the binaries manually [from the releases page](https://github.com/IanWold/Forth/releases), but I also have install scripts for Linux, Windows, and macOS to simplify things:

**On Linux or macOS:**

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
```

**On Windows (PowerShell):**

```powershell
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

Then `ians-forth` starts the prompt, and `ians-forth my-program.fth` runs a program. [Get Started](Docs/GetStarted.md) goes on from there: checking that it installed, a first session at the prompt, a first program, and where to go next. The [full installation documentation](Docs/Install.md) covers specific versions, other folders, and uninstalling.

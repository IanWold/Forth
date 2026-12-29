<section class="container" style="text-align: center; padding-block: 10rem">
    <h1><img src="./logo.svg" alt="" width="42" style="margin-bottom: -5px;"> Ian's Forth</h1>
    <p>
        A modern, general-purpose Forth for everyday programming
        <br/>
        <small><!-- version --></small>
    </p>
</section>

Ian's Forth combines standard Forth with practical facilities for concurrency, modularity, scripting, and application development. Underneath, it's compliant with the [2012 Forth Standard](https://forth-standard.org/standard/index) and verified directly against the [standard's test suite](https://github.com/Forth-Standard/forth-standard-test-suite), and every word explains itself, with help whose examples are tested.

This is a whole web server, which greets whoever's name is in the path:

```forth hello.fth
ALSO NET
: GREET ( addr u -- )  S" Hello, %s!" FORMAT 200 RESPOND ;
: HELLO ( -- )  REQUEST-PATH S" ^/(\w+)$" MATCH? IF  1 GROUP GREET  THEN ;
8080 ' HELLO HTTP-SERVE
```

Save this as `hello.fth`, run `ians-forth hello.fth`, and visit [http://localhost:8080/Ian](http://localhost:8080/Ian). Change `Ian` to `Ada` in the URL and the greeting changes from `Hello, Ian!` to `Hello, Ada!`. Press Ctrl+C in the terminal to stop the server.

## Why Ian's Forth?

Ian's Forth is guided by simple principles intended to achieve the best development experience (IMHO) for Forth:

* **Stay true to Forth.** Build on the standard and preserve the language's simplicity, interactivity, and extensibility.
* **Favor composition.** Provide small, orthogonal words and consistent abstractions that work together.
* **Make programming pleasant and practical.** Maintain comprehensiveness, leave specialized needs to external packages.
* **Make behavior explicit.** Keep control flow, resource ownership, and failure visible and predictable.
* **Make the language learnable and dependable.** Treat documentation, tooling, and tests as essential parts of the language.

### Try a piece of a program on its own

Suppose you'd like the server to say good morning. At the prompt, try the part of `GREET` that puts a name in the message.

```forth
S" Ada" S" Good morning, %s!" FORMAT TYPE  \ Good morning, Ada!
```

Type `HELP FORMAT` for more examples. The same examples appear in the [Reference](reference.html), and the test suite runs them. [Building a Web App](WebApp.md) takes this a step further. You'll add pages to a running server and try each one without restarting it.

### Write two programs that share a package

The [weather station](WeatherStation.md) uses a task for each sensor and saves the readings in a compressed file each day. You can run it with simulated sensors on your own computer. The [network service](ReadingsService.md) answers questions about those readings over TCP. The two programs share a [package](https://github.com/IanWold/Forth/tree/main/Examples/readings), so the code that reads and writes the files lives in one place.

### Take a program from the prompt to an executable

The same `ians-forth` command that starts the prompt can [check and format your code](Editing.md), [run your tests](Testing.md), and build a standalone executable. [A Real Program](WeatherSummary.md) walks through the whole process for a command that summarizes a CSV file.

## Install

### Linux or macOS

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
```

### Windows (PowerShell)

```powershell
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

Open a new terminal and run `ians-forth` to get the prompt. [Get Started](GetStarted.md) walks you through your first session. For a specific version or a manual installation, see [Installing Ian's Forth](Install.md).

## Where to Start

* [**Forth's Model**](https://ian.wold.guru/Forth/tutorial.html) tutorial introduces Forth from the ground up.
* [**Ian's Forth for Forth Programmers**](https://ian.wold.guru/Forth/next/extensions.html) covers all the extra goodies in Ian's Forth.
* [**Writing a Package**](https://ian.wold.guru/Forth/writepackage.html) introduces the package system: creating, testing, and consuming packages.
* [**Idiomatic Ian's Forth**](https://ian.wold.guru/Forth/guides.html#idiomatic-ians-forth) thoroughly covers best practices to write clear, concise Forth.
* [**The Reference**](https://ian.wold.guru/Forth/next/reference.html) explains every word in the language, standard library, and packages.

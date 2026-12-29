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

Save this as `hello.fth`, run `ians-forth hello.fth`, and visit `http://localhost:8080/Ian` to see `Hello, Ian!`.

## Install

On Linux or macOS:

```sh
curl -fsSL https://github.com/IanWold/Forth/releases/latest/download/install.sh | sh
```

On Windows, in PowerShell:

```powershell
irm https://github.com/IanWold/Forth/releases/latest/download/install.ps1 | iex
```

[Get Started](GetStarted.md) goes on from there, with a first session at the prompt and a first program.

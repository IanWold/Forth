Ian's Forth can fetch web pages, talk to web services, and make TCP connections and servers of its own. The words for these are in the `NET` word list, so put it in the search order first with `ALSO NET`. This guide assumes you've read the [tutorial](Tutorial.md), and it reads JSON the way that [Text and Data](Data.md) shows.

The examples ask a test server on port 8765, which Ian's Forth's tests start. To try them, put the address of a real server in place of `http://localhost:8765`.

## Web pages

`HTTP-GET` asks a web server for a page, and leaves the page as a string and the HTTP status. The page is in memory reserved by `ALLOCATE`, so give it back with `FREE`. A status of 400 or above, such as 404 for a missing page, isn't an exception, so check it:

```forth
ALSO NET
S" http://localhost:8765/hello" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 Hello, world!
S" http://localhost:8765/missing" HTTP-GET .  DROP FREE THROW  \ 404
```

`HTTP-GET` reads the page as text, which won't do for a picture, so `HTTP-SAVE` downloads a file byte for byte, straight to the disk. HTTPS works too, with the certificates that the computer trusts.

A request that takes longer than `HTTP-TIMEOUT`, which is 100 seconds at first, throws exception -274, as it does when the server can't be reached. Ctrl+C stops a request that's waiting.

## Web services

Most web services answer with JSON, which `S>JSON` reads:

```forth
ALSO JSON
S" http://localhost:8765/json" HTTP-GET DROP  2DUP S>JSON VALUE PERSON  DROP FREE THROW
PERSON S" name" JSON$@ TYPE  \ Ada
PREVIOUS
```

`HTTP-POST` sends a string to a web service. `HTTP-PUT`, `HTTP-PATCH` and `HTTP-DELETE` use the methods they're named for, and `HTTP-REQUEST` takes the name of any other method.

`HTTP-HEADER` adds a header to the next request, such as the Content-Type that most services want with JSON, and `HTTP-HEADER@` reads a header of the answer:

```forth
S" Content-Type: application/json" HTTP-HEADER
S\" {\"name\":\"Ada\"}" S" http://localhost:8765/echo" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 POST {"name":"Ada"}
S" Content-Type" HTTP-HEADER@ TYPE  \ text/plain; charset=utf-8
```

`>URL` writes text so it can go in a URL, and `FORMAT` puts it there:

```forth
S" café & co" >URL S" http://localhost:8765/search?q=%s" FORMAT HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 café & co
```

## Sockets

`OPEN-SOCKET` connects over TCP to a port of a computer, and leaves a number that the file words read and write like a file. This one asks the test server for a page by hand:

```forth
S" localhost" 8765 OPEN-SOCKET VALUE WEB
S\" GET /hello HTTP/1.0\r\nHost: localhost\r\n\r\n" WEB WRITE-SOCKET
PAD 80 WEB READ-LINE THROW DROP  PAD SWAP TYPE  \ HTTP/1.1 200 OK
WEB CLOSE-SOCKET
```

## Servers

`CREATE-SERVER` listens on a port, and `ACCEPT-SOCKET` waits for a connection to it. `SERVE` does both, and runs a word on each connection, one after another, closing it afterwards, so a server can be a few lines:

```forth server.fth
ALSO NET
: GREET ( n -- )  S" Hello from Forth" ROT WRITE-LINE THROW ;
' GREET 8080 SERVE
```

While `ians-forth server.fth` runs, `nc localhost 8080` prints the greeting, until Ctrl+C stops the server.

Other tasks get a turn while a network word waits, so a task can run a server, or wait for a page, while the rest of the program goes on.

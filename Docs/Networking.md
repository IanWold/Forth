Ian's Forth can fetch web pages, talk to web services, serve pages and APIs of its own, make TCP connections and servers, and send and receive UDP datagrams. It can also talk to a board such as an Arduino over a serial port. The words for the network are in the `NET` word list, so put it in the search order first with `ALSO NET`. The ones that talk to web servers, such as `HTTP-GET`, come from the `net` package, which comes with Ian's Forth, so `REQUIRE net` loads them without fetching anything. This guide assumes you've read the [tutorial](Tutorial.md), and it reads JSON the way that [Text and Data](Data.md) shows.

The examples ask a test server on port 8765, which Ian's Forth's tests start. To try them, put the address of a real server in place of `http://localhost:8765`.

## Web pages

`HTTP-GET` asks a web server for a page, and leaves the page as a string and the HTTP status. The page is in memory reserved by `ALLOCATE`, so give it back with `FREE`. A status of 400 or above, such as 404 for a missing page, isn't an exception, so check it:

```forth
REQUIRE net
ALSO NET
S" http://localhost:8765/hello" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 Hello, world!
S" http://localhost:8765/missing" HTTP-GET .  DROP FREE THROW  \ 404
```

`HTTP-GET` reads the page as text, which won't do for a picture, so `HTTP-SAVE` downloads a file byte for byte, straight to the disk. HTTPS works too, with the certificates that the computer trusts, since the package goes through the system's HTTP library: libcurl on Linux and macOS, and WinHTTP on Windows.

A request that takes longer than `HTTP-TIMEOUT`, which is 100 seconds at first, throws exception -292, the same exception `TIMEOUT-EXECUTE` throws, so a program can tell it from a server that can't be reached, which throws -274. Ctrl+C stops a request that's waiting. On Windows, WinHTTP waits in calls that can't be stopped partway, so Ctrl+C, `TIMEOUT-EXECUTE` and `KILL` stop a request once the call it's in returns, which is within `HTTP-TIMEOUT`.

## Web services

Most web services answer with JSON, which `S>JSON` reads:

```forth
ALSO JSON
S" http://localhost:8765/json" HTTP-GET DROP  2DUP S>JSON VALUE PERSON  DROP FREE THROW
S" name" PERSON JSON$@ TYPE  \ Ada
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

## Linux without libcurl

On Linux, the `net` package needs libcurl, which Fedora, openSUSE and Arch have from the start. Debian's and Ubuntu's container images don't, and there `REQUIRE net` fails with a message that names the command for each distribution, such as `apt-get install libcurl4` on Debian and Ubuntu, or `apk add libcurl-openssl4` on Wolfi. The web server, sockets and servers below are built in, so they work either way.

Images with no package manager, such as Google's distroless images and Ubuntu's chiseled .NET images, can't install it, so copy it in from a build stage of the same distribution instead, such as debian:12 for distroless's debian12 images or ubuntu:24.04 for the chiseled noble ones. Copy libcurl.so.4 and the libraries that `ldd` lists for it into the final image's /usr/lib, leaving out the C library's, which the image already has.

## Serving HTTP

`HTTP-SERVE` makes a web server out of a word. It listens on a port and runs the word for each request, and the word reads the request with `REQUEST-PATH` and the other `REQUEST-` words, and answers it with `RESPOND`, which takes the body and the status:

```forth
: BIRDS ( -- )
    REQUEST-PATH S" /birds" COMPARE 0= IF  S" robin, wren, blue tit" 200 RESPOND  THEN ;
```

`8080 ' BIRDS HTTP-SERVE` serves it until Ctrl+C stops the program, and a browser at http://localhost:8080/birds shows the list. A request that the word doesn't answer gets 404, so the word only has to deal with the paths it knows. `HTTP-SERVE` doesn't return while it serves, so to try a server from the prompt or from the program itself, run it in a task. The rest of the program goes on, here asking the server for pages with `HTTP-GET`, and `KILL` stops it:

```forth
: OPEN-BIRDS ( -- )  8851 ['] BIRDS HTTP-SERVE ;
TASK BIRD-SERVER  BIRD-SERVER CONSTRUCT  ' OPEN-BIRDS BIRD-SERVER START-TASK  PAUSE
S" http://localhost:8851/birds" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 robin, wren, blue tit
S" http://localhost:8851/cats" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 404 Not Found
BIRD-SERVER KILL
```

Each connection gets a task of its own, named after the word, which answers that connection's requests in turn, so a slow request holds up only its own connection. Cancelling `HTTP-SERVE`, as `KILL` does here, cancels the requests it's answering too, and their scopes run, so what they opened gets closed. When the word throws, the request gets 500 Internal Server Error, the error goes to standard error with the lines that say where it happened, as an error in a task does, and the server goes on to the next request.

`REQUEST-QUERY` reads a value from the query, the part of the URL after the `?`, and `REQUEST-HEADER@` reads a header. `REQUEST-BODY` leaves the body as text, which `S>JSON` reads when it's JSON, and `REQUEST-FORM` reads a field of a form that a browser sent. `RESPONSE-HEADER` adds a header to the answer before `RESPOND` sends it, such as a Content-Type, which is `text/plain` unless a header says otherwise. `>HTML` keeps what the request sent from being read as HTML:

```forth
: SEEN ( -- )
    S" Content-Type: text/html; charset=utf-8" RESPONSE-HEADER
    S" bird" REQUEST-QUERY >HTML S" <p>You saw a %s.</p>" FORMAT 200 RESPOND ;
: OPEN-SEEN ( -- )  8851 ['] SEEN HTTP-SERVE ;
' OPEN-SEEN BIRD-SERVER START-TASK  PAUSE
S" http://localhost:8851/?bird=blue+tit" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 <p>You saw a blue tit.</p>
S" http://localhost:8851/?bird=<b>owl</b>" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 <p>You saw a &lt;b&gt;owl&lt;/b&gt;.</p>
BIRD-SERVER KILL
```

A test, or a program that runs beside others, can't count on a port such as 8851 being free. Port 0 asks the system for one that is, so make the server with `0 CREATE-SERVER`, ask `SERVER-PORT` which port it got, and serve on it with `HTTP-SERVE-ON`, which takes the server in place of a port. Two servers made on port 0 never get the same one, so tests that run at the same time don't trip over each other. The server stays the program's, and `CLOSE-SERVER` makes `HTTP-SERVE-ON` cancel the requests it's answering and return, so the task ends without a `KILL`:

```forth
0 CREATE-SERVER VALUE BIRD-SITE
: BIRD-URL ( addr u -- addr2 u2 )  BIRD-SITE SERVER-PORT -ROT S" http://localhost:%d%s" FORMAT ;
: OPEN-BIRD-SITE ( -- )  BIRD-SITE ['] BIRDS HTTP-SERVE-ON ;
' OPEN-BIRD-SITE BIRD-SERVER START-TASK
S" /birds" BIRD-URL HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 robin, wren, blue tit
BIRD-SITE CLOSE-SERVER  BIRD-SERVER JOIN
```

The server is listening before the task starts, so there's no `PAUSE` this time: a request that arrives first waits for the task to take it.

`RESPOND-FILE` answers with a file, with a Content-Type from its extension, such as `text/css` for a style sheet, and `SAVE-UPLOAD` saves a file that a form uploaded. A body can be up to `REQUEST-LIMIT` bytes, which is 1 MiB at first, and a longer one gets 413 without the word running, so a form that uploads photos needs a bigger limit. A request that stalls partway gets 408 Request Timeout, if its headers take more than 10 seconds or its body goes quiet for 5, so a client can't hold a connection open by sending slowly. And a request for a path with `.` or `..` in it, such as `/notes/../secret.txt`, is sent on to its cleaned path, `/secret.txt`, before the word sees it, so `REQUEST-PATH` never has a `..` in it, and one with a `\` in it gets 400, since Windows reads a `\` as a `/`. `HTTP-SERVE` doesn't serve HTTPS, so a server that needs it can run behind one that does, such as Caddy or nginx. [Building a Web App](WebApp.md) puts these together into a small site with a page, a form and a JSON API.

## Sockets

`OPEN-SOCKET` connects over TCP to a port of a computer, and leaves a number that the file words read and write like a file. This one asks the test server for a page by hand:

```forth
S" localhost" 8765 OPEN-SOCKET VALUE WEB
S\" GET /hello HTTP/1.0\r\nHost: localhost\r\n\r\n" WEB WRITE-SOCKET
PAD 80 WEB READ-LINE THROW DROP  PAD SWAP TYPE  \ HTTP/1.1 200 OK
WEB CLOSE-SOCKET
```

A socket carries bytes, each one a character from 0 to 255, so ASCII text such as this request goes as it is. `OPEN-TEXT` puts a layer of UTF-8 text over a socket for text that isn't ASCII, and since the layer never reads ahead, the headers can be read through it too. This asks the test server to search for café, and reads the answer's body as text:

```forth
S" localhost" 8765 OPEN-SOCKET TO WEB
S\" GET /search?q=caf%C3%A9 HTTP/1.0\r\nHost: localhost\r\n\r\n" WEB WRITE-SOCKET
WEB UTF8 OPEN-TEXT THROW VALUE REPLY
: SKIP-HEADERS ( fileid -- )  BEGIN PAD 80 2 PICK READ-LINE THROW AND WHILE REPEAT DROP ;
REPLY SKIP-HEADERS  REPLY SLURP-FID  2DUP TYPE  DROP FREE THROW  \ café
REPLY CLOSE-FILE THROW  WEB CLOSE-SOCKET
```

Without the layer, the body would be the five bytes of café. Closing the layer leaves the socket open, so close the socket afterwards.

## Servers

`CREATE-SERVER` listens on a port, and `ACCEPT-SOCKET` waits for a connection to it. `SERVE` does both, and runs a word on each connection, one after another, closing it afterwards, so a server can be a few lines:

```forth server.fth
ALSO NET
: GREET ( n -- )  S" Hello from Forth" ROT WRITE-LINE THROW ;
8080 ' GREET SERVE
```

While `ians-forth server.fth` runs, `nc localhost 8080` prints the greeting, until Ctrl+C stops the server. `SERVE-ON` does the same on a server from `CREATE-SERVER`, so a server on port 0 works as it does for [`HTTP-SERVE-ON`](#serving-http).

`SERVE` suits a protocol of your own, and `HTTP-SERVE` suits HTTP, which it reads and writes for you. Other tasks get a turn while a network word waits, so a task can run a server, or wait for a page, while the rest of the program goes on. Each task has its own headers for `HTTP-HEADER` and `HTTP-HEADER@`, so tasks that make requests at the same time don't mix them up.

## Datagrams

UDP sends separate messages, called datagrams, rather than a stream, and nothing connects first, so it suits small messages such as a sensor's readings, where a lost one matters less than a slow one. `CREATE-UDP-SERVER` receives the datagrams sent to a port, and `OPEN-UDP-SOCKET` makes a socket that sends them to one. Each `WRITE-SOCKET` sends one datagram, and `READ-SOCKET-FROM` reads one and remembers who sent it, so a `WRITE-SOCKET` on the server answers them:

```forth
8715 CREATE-UDP-SERVER VALUE STATION
S" localhost" 8715 OPEN-UDP-SOCKET VALUE SENSOR
S" 21.5" SENSOR WRITE-SOCKET
STATION PAD 80 READ-SOCKET-FROM TYPE  \ 21.5
S" ok" STATION WRITE-SOCKET
SENSOR PAD 80 READ-SOCKET TYPE  \ ok
```

A datagram can be lost on the way without either end hearing of it, so a program that waits for an answer shouldn't wait for ever. `SET-SOCKET-TIMEOUT` makes `READ-SOCKET` and `READ-SOCKET-FROM` give up after a number of milliseconds and leave an empty string:

```forth
100 SET-SOCKET-TIMEOUT
SENSOR PAD 80 READ-SOCKET NIP .  \ 0
0 SET-SOCKET-TIMEOUT
SENSOR CLOSE-SOCKET  STATION CLOSE-SERVER
```

The timeout works on a connection from `OPEN-SOCKET` too, where an empty string can also mean that the other end closed it. It covers those two words only, as in Gforth, so `READ-LINE` and `EACH-LINE` still wait until something arrives, and `TIMEOUT-EXECUTE` limits them instead. Each task has its own timeout, so a task that asks a sensor for a reading can give up quickly while another serves connections that wait as long as they need to.

A station that tells its sensors where to send doesn't need a port of its own choosing, so `0 CREATE-UDP-SERVER` lets the system choose one that's free, and `SERVER-PORT` says which:

```forth
0 CREATE-UDP-SERVER TO STATION
S" localhost" STATION SERVER-PORT OPEN-UDP-SOCKET TO SENSOR
S" 19.0" SENSOR WRITE-SOCKET
STATION PAD 80 READ-SOCKET-FROM TYPE  \ 19.0
SENSOR CLOSE-SOCKET  STATION CLOSE-SERVER
```

## Addresses

`SOCKET-PEER` gives the address and port at the other end of a connection, or of the last datagram's sender, and `IP-IN?` checks an address against a range of them written in CIDR form, such as `10.0.0.0/8`, so a server can tell a computer on its own network from one outside it:

```forth
8716 CREATE-UDP-SERVER TO STATION
S" 127.0.0.1" 8716 OPEN-UDP-SOCKET TO SENSOR
S" 21.5" SENSOR WRITE-SOCKET
STATION PAD 80 READ-SOCKET-FROM 2DROP
STATION SOCKET-PEER DROP  S" 127.0.0.0/8" IP-IN? .  \ -1
SENSOR CLOSE-SOCKET  STATION CLOSE-SERVER
```

`LOOKUP-HOST` runs a word on each address that a name stands for, IPv4 and IPv6, in the order the system gives them, and an address stands for itself. `IP?` tells an address from a name:

```forth
: .ADDRESS ( addr u -- )  TYPE SPACE ;
S" 192.168.1.20" ' .ADDRESS LOOKUP-HOST  \ 192.168.1.20
S" weather.example" IP? .  \ 0
```

`IP?` and `IP-IN?` don't use the network, so they're in the `FORTH` word list rather than `NET`, for a program that reads addresses from a log, say, and never opens a socket.

## Serial ports

A microcontroller board, such as an Arduino, usually talks to the computer over a serial port. The words for serial ports are in the `serial` package, which comes with Ian's Forth, so `REQUIRE serial` loads them without fetching anything. `OPEN-SERIAL` opens one at a speed in baud, which has to match the board's, and leaves a number that the file words read and write, as they do a socket. The port carries bytes, as a socket does, so the ASCII lines that most boards send read as they are, and `OPEN-TEXT` reads and writes UTF-8 text through it. Opening the port restarts many Arduino boards, so open it once and keep it in a value:

```forth
REQUIRE serial
0 VALUE BOARD
: ASK ( addr u -- )  BOARD WRITE-LINE THROW  PAD 80 BOARD READ-LINE THROW DROP  PAD SWAP TYPE ;
```

Open the port with `S" /dev/ttyACM0" 115200 OPEN-SERIAL TO BOARD`, and give the board a moment to start. Then `S" led on" ASK` sends a line and prints the line the board answers with. `READ-LINE` understands the line ends that Arduino's `println` sends, and doesn't wait for more after a carriage return, so a board that ends its lines with one is answered at once.

Ports have names such as `/dev/ttyACM0` on Linux, `/dev/cu.usbmodem101` on macOS and `COM3` on Windows. `:NONAME TYPE CR ; EACH-SERIAL-PORT` prints the names of the ports the computer has, and the board's is the one that appears when you plug it in. On Linux, you usually need to be in the `dialout` group to use them.

Some boards send lines of their own, such as sensor readings. A task can print them as they arrive while you go on typing at the prompt, because other tasks get a turn while a word waits for the port:

```forth
: SHOW-BOARD ( -- )  BEGIN PAD 80 BOARD READ-LINE THROW WHILE PAD SWAP TYPE CR REPEAT DROP ;
TASK LISTENER  LISTENER CONSTRUCT
```

`' SHOW-BOARD LISTENER START-TASK` starts it. Ctrl+C stops a word that waits for the port, as it does for a socket.

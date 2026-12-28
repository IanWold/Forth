Ian's Forth can fetch web pages, talk to web services, serve pages and APIs of its own, make TCP connections and servers, encrypt the connections it makes with TLS, open WebSockets, and send and receive UDP datagrams. Talking to a board such as an Arduino over a serial port has a guide of its own, [Serial Ports and Devices](SerialPorts.md). The words for the network are in the `NET` word list, so put it in the search order first with `ALSO NET`. The ones that talk to web servers, such as `HTTP-GET`, and the ones that use TLS come from the `net` package, which comes with Ian's Forth, so `REQUIRE net` loads them without fetching anything. This guide assumes you've read [Learning Forth](Tutorial.md), and it reads JSON the way that [Data Formats](Data.md) shows.

The examples ask a test server on port 8765, and TLS ones on ports 8766 and 8767, which Ian's Forth's tests start. To try them, put the address of a real server in place of `http://localhost:8765`.

## Web pages

`HTTP-GET` asks a web server for a page, and leaves the page as a string and the HTTP status. The page is in memory reserved by `ALLOCATE`, so give it back with `FREE`. A status of 400 or above, such as 404 for a missing page, isn't an exception, so check it:

```forth
REQUIRE net
ALSO NET
S" http://localhost:8765/hello" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 Hello, world!
S" http://localhost:8765/missing" HTTP-GET .  DROP FREE THROW  \ 404
```

`HTTP-GET` reads the page as text, which won't do for a picture, so `HTTP-SAVE` downloads a file byte for byte, straight to the disk. HTTPS works too, with the certificates that the computer trusts, since the package goes through the system's HTTP library: libcurl on Linux and macOS, and WinHTTP on Windows. On Linux and macOS, the `SSL_CERT_FILE` environment variable can name a file of certificates to trust instead, such as one with a test server's own. Requests ask for the page compressed, which saves time on a slow connection, and unpack it as it arrives, except for `HTTP-SAVE`, which saves the file just as the server has it.

`HTTP-OPEN` leaves a file id that reads the answer as it arrives, for one too big to keep in memory, or one that never ends, such as a stream of server-sent events. The test server's /events page sends a line every tenth of a second:

```forth
S" " S" http://localhost:8765/events" S" GET" HTTP-OPEN .  VALUE EVENTS  \ 200
PAD 80 EVENTS READ-LINE THROW DROP  PAD SWAP TYPE  \ event 1
PAD 80 EVENTS READ-LINE THROW DROP  PAD SWAP TYPE  \ event 2
EVENTS CLOSE-FILE THROW
```

The file id carries bytes, as a socket does, so `UTF8 OPEN-TEXT` reads text through it, and closing it ends the answer, even one that would go on for ever. `HTTP-TIMEOUT` limits how long the headers take, and after them `READ-FILE` and `READ-LINE` wait for as long as the server takes, so `TIMEOUT-EXECUTE` limits them instead, or `READ-WITHIN` reads with a limit, as [Datagrams](#datagrams) shows.

A request that takes longer than `HTTP-TIMEOUT`, which is 100 seconds at first, throws exception -292, the same exception `TIMEOUT-EXECUTE` throws, so you can tell it from a server that can't be reached, which throws -274. Each message names the URL, and then says why: "Timed out after 100000 ms, which HTTP-TIMEOUT sets." for -292, and for -274 the reason that libcurl or WinHTTP gave, such as libcurl's "Could not connect to server." when nothing listens on the port. Ctrl+C stops a request that's waiting. On Windows, WinHTTP waits in calls that can't be stopped partway, so Ctrl+C, `TIMEOUT-EXECUTE` and `KILL` stop a request once the call it's in returns, which is within `HTTP-TIMEOUT`.

An answer longer than `HTTP-LIMIT`, which is 16 MiB at first, throws exception -59, so a server can't fill the memory with a page that never ends. `HTTP-SAVE` and `HTTP-OPEN` don't keep the answer in memory, so the limit leaves them alone, and `HTTP-SAVE` writes to a new file that replaces the old one only once the whole file has arrived. An answer that's wrong, such as one that ends partway or has more headers than libcurl takes, throws -274, as a server that can't be reached does, which leaves -275 for a URL that the program got wrong. The words follow up to 50 redirects, and one to another server leaves behind the `Authorization`, `Proxy-Authorization`, `Cookie` and `Host` headers that `HTTP-HEADER` added, so a token for one site isn't sent to another, and nothing that started on `https://` goes on without TLS.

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

A service that logs in with a cookie wants it back with each request after. `HTTP-COOKIES` is `FALSE` at first, and while it's `TRUE`, requests keep the cookies that servers set and send them back, as a browser does, until `CLEAR-COOKIES` forgets them. The test server's /cookies/set page sets one, and its /cookies page answers with the ones it was sent:

```forth
TRUE TO HTTP-COOKIES
S" http://localhost:8765/cookies/set?station=7" HTTP-GET .  DROP FREE THROW  \ 200
S" http://localhost:8765/cookies" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 station=7
CLEAR-COOKIES  FALSE TO HTTP-COOKIES
```

The cookies are kept in memory and never saved, so a script that logs in does it each time it runs.

## Uploads and forms

`HTTP-UPLOAD` sends a file, byte for byte, which suits pictures and archives. It reads the file as it sends it, so a big one doesn't have to fit in memory. The test server's /upload page answers with what it got:

```forth
S" 12.5,13.1,12.8" S" readings.csv" SPIT-FILE
S" readings.csv" S" http://localhost:8765/upload" S" PUT" HTTP-UPLOAD .  2DUP TYPE  DROP FREE THROW  \ 200 PUT 14 bytes of application/octet-stream
```

A form on a web page that uploads a file sends it a different way, as `multipart/form-data`, with the form's other fields beside it. `HTTP-FIELD` and `HTTP-FILE-FIELD` add fields to such a form, and the next request sends it in place of its string, which has to be empty:

```forth
S" station" S" 7" HTTP-FIELD
S" readings" S" readings.csv" HTTP-FILE-FIELD
S" " S" http://localhost:8765/form" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 station=7, readings=readings.csv (14 bytes)
```

The request forgets the fields once it has sent them, and each task has its own, as it has its own headers.

## Linux without libcurl

On Linux, the `net` package needs libcurl, which Debian's and Ubuntu's container images don't have, and there `REQUIRE net` fails with a message that names the command to install it, such as `apt-get install libcurl4`. [Linux without libcurl](Platforms.md#linux-without-libcurl) says what each distribution needs, and what to do in an image with no package manager. The web server, sockets and servers below are built in, so they work either way.

## Serving HTTP

`HTTP-SERVE` makes a web server out of a word. It listens on a port and runs the word for each request, and the word reads the request with `REQUEST-PATH` and the other `REQUEST-` words, and answers it with `RESPOND`, which takes the body and the status:

```forth
: BIRDS ( -- )
    REQUEST-PATH S" /birds" STR= IF  S" robin, wren, blue tit" 200 RESPOND  THEN ;
```

`8080 ' BIRDS HTTP-SERVE` serves it until Ctrl+C stops the program, and a browser at http://localhost:8080/birds shows the list. A request that the word doesn't answer gets 404, so the word only has to deal with the paths it knows. `HTTP-SERVE` doesn't return while it serves, so to try a server from the prompt or from the program itself, run it in a task.

A test, or a program that runs beside others, can't count on a port such as 8080 being free, though. Port 0 asks the system for one that is, so make the server with `0 CREATE-SERVER`, ask `SERVER-PORT` which port it got, and serve on it with `HTTP-SERVE-ON`, which takes the server in place of a port. Two servers made on port 0 never get the same one, so tests that run at the same time don't trip over each other. The rest of the program goes on, here asking the server for pages with `HTTP-GET`, and `KILL` stops it:

```forth
0 CREATE-SERVER VALUE BIRD-SITE
: BIRD-URL ( addr u -- addr2 u2 )  BIRD-SITE SERVER-PORT -ROT S" http://localhost:%d%s" FORMAT ;
: OPEN-BIRDS ( -- )  BIRD-SITE ['] BIRDS HTTP-SERVE-ON ;
TASK BIRD-SERVER  BIRD-SERVER CONSTRUCT  ' OPEN-BIRDS BIRD-SERVER START-TASK
S" /birds" BIRD-URL HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 robin, wren, blue tit
S" /cats" BIRD-URL HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 404 Not Found
BIRD-SERVER KILL
```

The server is listening before the task starts, so a request that arrives first waits for the task to take it.

Each connection gets a task of its own, named after the word, which answers that connection's requests in turn, so a slow request holds up only its own connection. Cancelling `HTTP-SERVE`, as `KILL` does here, cancels the requests it's answering too, and their scopes run, so what they opened gets closed. When the word throws, the request gets 500 Internal Server Error, the error goes to standard error with the lines that say where it happened, as an error in a task does, and the server goes on to the next request. It answers up to 256 connections at once and turns one more away with 503 Service Unavailable, and it closes a connection whose client takes nothing of an answer for 10 seconds, so a crowd or a client that stops reading can't stop it serving the rest. `HTTP-SERVE`'s help lists its other limits, and the requests it refuses with 400 before the word runs.

`REQUEST-QUERY` reads a value from the query, the part of the URL after the `?`, and `REQUEST-HEADER@` reads a header. `REQUEST-BODY` leaves the body as text, which `S>JSON` reads when it's JSON, and `REQUEST-FORM` reads a field of a form that a browser sent. `RESPONSE-HEADER` adds a header to the answer before `RESPOND` sends it, such as a Content-Type, which is `text/plain` unless a header says otherwise. `>HTML` keeps what the request sent from being read as HTML:

```forth
: SEEN ( -- )
    S" Content-Type: text/html; charset=utf-8" RESPONSE-HEADER
    S" bird" REQUEST-QUERY >HTML S" <p>You saw a %s.</p>" FORMAT 200 RESPOND ;
```

The server stays the program's after `KILL`, so the same one can serve another word. `CLOSE-SERVER` makes `HTTP-SERVE-ON` cancel the requests it's answering and return, so the task ends without a `KILL`:

```forth
: OPEN-SEEN ( -- )  BIRD-SITE ['] SEEN HTTP-SERVE-ON ;
' OPEN-SEEN BIRD-SERVER START-TASK
S" /?bird=blue+tit" BIRD-URL HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 <p>You saw a blue tit.</p>
S" /?bird=<b>owl</b>" BIRD-URL HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 <p>You saw a &lt;b&gt;owl&lt;/b&gt;.</p>
BIRD-SITE CLOSE-SERVER  BIRD-SERVER JOIN
```

`RESPOND-FILE` answers with a file, with a Content-Type from its extension, such as `text/css` for a style sheet, and `SAVE-UPLOAD` saves a file that a form uploaded. A body can be up to `REQUEST-LIMIT` bytes, which is 1 MiB at first, and a longer one gets 413 without the word running, so a form that uploads photos needs a bigger limit. A request that stalls partway gets 408 Request Timeout, if its headers take more than 10 seconds or its body goes quiet for 5, so a client can't hold a connection open by sending slowly. And a request for a path with `.` or `..` in it, such as `/notes/../secret.txt`, is sent on to its cleaned path, `/secret.txt`, before the word sees it, so `REQUEST-PATH` never has a `..` in it. One with a `\` in it gets 400, since Windows reads a `\` as a `/`, and so does one whose `..` would climb above the top, such as `/../secret.txt`. [Building a Web App](WebApp.md) puts these together into a small site with a page, a form and a JSON API.

`HTTP-SERVE` doesn't serve HTTPS, so if your site needs it, run it behind a server that does, such as Caddy or nginx, which takes the HTTPS connections and passes each request on to the Forth server as plain HTTP on the same computer. Caddy gets the site's certificate by itself, and renews it, so a Caddyfile of three lines is all it takes for a server on port 8080:

```text
birds.example.com {
    reverse_proxy localhost:8080
}
```

The requests then all come from Caddy, which puts the browser's address in an `X-Forwarded-For` header that `REQUEST-HEADER@` reads.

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

`OPEN-SOCKET` waits to connect for as long as the system does, which can be minutes for a computer that never answers. `SET-CONNECT-TIMEOUT` sets a limit in milliseconds, after which it throws -292, while a computer that refuses the connection still makes it throw -274 at once:

```forth
5000 SET-CONNECT-TIMEOUT
S" localhost" 8765 OPEN-SOCKET TO WEB
0 SET-CONNECT-TIMEOUT
WEB CLOSE-SOCKET
S" localhost" 1 OPEN-SOCKET  \ OPEN-SOCKET: Unable to connect to localhost on port 1: Connection refused
```

The message gives the system's reason after the name and the port, here that nothing listens on port 1, and for a limit that runs out it says "Timed out after 5000 ms, which SET-CONNECT-TIMEOUT sets."

The limit covers looking up the name and trying each of its addresses, and `OPEN-TLS-SOCKET` keeps to it until its TLS handshake is done, while the HTTP words and `OPEN-WEBSOCKET` go by `HTTP-TIMEOUT` instead. Each task has its own, which starts at 0, for no limit, and it counts real time, so it still limits a connect under `FAKE-CLOCK-EXECUTE`, where the fake clock stands still while the connection is made.

## TLS

`OPEN-TLS-SOCKET` connects as `OPEN-SOCKET` does, and encrypts the connection with TLS, as HTTPS does. It checks the server's certificate against the ones the computer trusts, and the name on it against the name it was given, so nobody else can pose as the server. The test server on port 8766 sends back each line it's sent:

```forth
S" localhost" 8766 OPEN-TLS-SOCKET VALUE SAFE
S" Hello" SAFE WRITE-LINE THROW
PAD 80 SAFE READ-LINE THROW DROP  PAD SWAP TYPE  \ Hello
SAFE CLOSE-FILE THROW
```

A certificate that the computer doesn't trust, or one for another name, makes it throw -274, as a server that can't be reached does. The test server's certificate is for localhost, so asking for 127.0.0.1, the same computer by its address, fails:

```forth
S" 127.0.0.1" 8766 ' OPEN-TLS-SOCKET CATCH .  2DROP DROP  \ -274
```

The message names the server, "Unable to connect to 127.0.0.1 on port 8766:", and then gives the reason in libcurl's or Schannel's words, which with libcurl is "SSL: no alternative certificate subject name matches target ipv4 address '127.0.0.1'." here, and "SSL certificate problem: self-signed certificate." for a certificate that nothing the computer trusts has signed, such as one that a test server made for itself.

It suits protocols that start TLS as soon as they connect, such as mail sent on port 465. This script sends a weather station's frost warning through a mail server, with the password in an environment variable. Each line the server answers with starts with a code, and an answer of several lines has a `-` after the code on all but its last:

```forth mail.fth
REQUIRE net
ALSO NET
0 VALUE MAIL
: ANSWER ( -- )  BEGIN  PAD 200 MAIL READ-LINE THROW DROP  PAD SWAP 2DUP TYPE CR  DROP 3 CHARS + C@ [CHAR] - <>  UNTIL ;
: SAY ( addr u -- )  MAIL WRITE-FILE THROW  S\" \r\n" MAIL WRITE-FILE THROW  ANSWER ;
S" smtp.example.com" 465 OPEN-TLS-SOCKET TO MAIL  ANSWER
S" EHLO garden.example.com" SAY
S" station@example.com" S" MAIL_PASSWORD" GETENV S\" \z%s\z%s" FORMAT >BASE64 S" AUTH PLAIN %s" FORMAT SAY
S" MAIL FROM:<station@example.com>" SAY
S" RCPT TO:<gardener@example.com>" SAY
S" DATA" SAY
S\" Subject: Frost tonight\r\n\r\nThe garden is at 1 degree and falling.\r\n." SAY
S" QUIT" SAY
MAIL CLOSE-FILE THROW
```

Mail sent on port 587 starts in plain text and switches to TLS partway, with STARTTLS, which Ian's Forth can't do yet, so use port 465 with a server that offers it. There's no TLS for servers either, so `CREATE-SERVER` and `SERVE` speak plain TCP.

## WebSockets

A WebSocket is a connection that starts as an HTTP request and then stays open both ways, so a server can send whenever it has something to say, as chat services and live dashboards do. `OPEN-WEBSOCKET` opens one at a `ws://` URL, or a `wss://` one for TLS. Each `WRITE-FILE` sends one message, and `READ-FILE` reads one, or as much of it as fits. The test server's /socket page sends back each message it's sent:

```forth
S" ws://localhost:8765/socket" OPEN-WEBSOCKET VALUE CHAT
S" Frost at 6am" CHAT WRITE-FILE THROW
PAD 80 CHAT READ-FILE THROW  PAD SWAP TYPE  \ Frost at 6am
```

A read never goes past the end of a message, so a message longer than the space it's read into takes several reads, and `MESSAGE-END?` says whether the last one reached the end. This reads whole messages of any length:

```forth
VARIABLE MESSAGE
: WHOLE-MESSAGE ( -- addr u )
    S" " MESSAGE $!
    BEGIN  PAD 80 CHAT READ-FILE THROW  PAD SWAP MESSAGE $+!  CHAT MESSAGE-END?  UNTIL
    MESSAGE $@ ;
S" Frost at 6am, and 4 degrees by noon" CHAT WRITE-FILE THROW
WHOLE-MESSAGE TYPE  \ Frost at 6am, and 4 degrees by noon
CHAT CLOSE-FILE THROW
```

Ian's Forth answers the server's pings itself, so the connection stays open while the program has nothing to send. Once the server closes the WebSocket, a read leaves 0, as at the end of a file. A message goes as text unless `BINARY-MESSAGES` switches the file id to binary ones, for bytes that aren't UTF-8, and text that isn't ASCII goes through `UTF8 OPEN-TEXT`, as on a socket.

## Servers

`CREATE-SERVER` listens on a port, and `ACCEPT-SOCKET` waits for a connection to it. `SERVE` does both, and runs a word on each connection, one after another, closing it afterwards, so a server can be a few lines:

```forth server.fth
ALSO NET
: GREET ( n -- )  S" Hello from Forth" ROT WRITE-LINE THROW ;
8080 ' GREET SERVE
```

While `ians-forth server.fth` runs, `nc localhost 8080` prints the greeting, until Ctrl+C stops the server. `SERVE-ON` does the same on a server from `CREATE-SERVER`, so a server on port 0 works as it does for [`HTTP-SERVE-ON`](#serving-http).

`SERVE` suits a protocol of your own, and `HTTP-SERVE` suits HTTP, which it reads and writes for you. Other tasks get a turn while a network word waits, so a task can run a server, or wait for a page, while the rest of the program goes on. Each task has its own headers for `HTTP-HEADER` and `HTTP-HEADER@`, so tasks that make requests at the same time don't mix them up.

## Limits a server needs

Anything on the network can connect to a server, so it has to expect a client that sends too much, sends it too slowly or sends nothing at all, and a crowd of them at once, as [Data from outside can be wrong](Design.md#data-from-outside-can-be-wrong) explains. `HTTP-SERVE` has its limits built in, which [Serving HTTP](#serving-http) lists, and `REQUEST-LIMIT` is the one you're most likely to change. What it can't know is how long your own work should take, so when your word asks a slow database or another service, put a limit around that with `TIMEOUT-EXECUTE`, and answer 503 in good time rather than leave the client waiting. Only -292 is the word's to handle, so anything else, such as the task being cancelled, goes on up:

```forth
: SLOW-FORECAST ( -- addr u )  3000 MS  S" Sunny" ;
: FORECAST ( -- )
    250 ['] SLOW-FORECAST ['] TIMEOUT-EXECUTE CATCH
    DUP -292 = IF  DROP 2DROP  S" Too slow, so try again soon" 503 RESPOND  EXIT  THEN  THROW
    200 RESPOND ;
0 CREATE-SERVER VALUE FORECASTS
: OPEN-FORECASTS ( -- )  FORECASTS ['] FORECAST HTTP-SERVE-ON ;
TASK FORECASTER  FORECASTER CONSTRUCT  ' OPEN-FORECASTS FORECASTER START-TASK
FORECASTS SERVER-PORT S" http://localhost:%d/" FORMAT HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 503 Too slow, so try again soon
FORECASTS CLOSE-SERVER  FORECASTER JOIN
```

A server of your own, made with `SERVE` or `ACCEPT-SOCKET`, has none of these limits unless you give it them. `SERVE` answers one connection at a time, so a client that connects and says nothing holds up every client after it. `GREET-WITHIN` gives each conversation half a second, and closes one that runs out, without stopping the server, which `SERVE-ON` would do if the word threw. It reads the name into a buffer one character longer than the longest name it takes, so a name that's too long is told apart from one that just fits, and refused rather than cut short:

```forth
: READ-NAME ( fileid -- addr u flag )  PAD 41 ROT READ-LINE THROW  PAD -ROT ;
: GREET-NAME ( fileid -- )
    DUP READ-NAME 0= IF  2DROP DROP  EXIT  THEN
    DUP 40 > IF  2DROP S" Requires a name of at most 40 characters." ROT WRITE-LINE THROW  EXIT  THEN
    S" Hello, %s!" FORMAT ROT WRITE-LINE THROW ;
: GREET-WITHIN ( fileid -- )
    500 ['] GREET-NAME ['] TIMEOUT-EXECUTE CATCH  DUP -292 = IF  DROP 2DROP DROP  EXIT  THEN  THROW ;
0 CREATE-SERVER VALUE GREETER
:NONAME ( -- )  GREETER ['] GREET-WITHIN SERVE-ON ; FORECASTER START-TASK
```

Each client here sends a line, or nothing, and prints what comes back, until the server closes the connection:

```forth
: ASK-GREETER ( addr u -- )
    S" localhost" GREETER SERVER-PORT OPEN-SOCKET {: client :}
    client WRITE-SOCKET  client SLURP-FID  DUP 0= IF  ." (closed)"  THEN  2DUP TYPE  DROP FREE THROW  client CLOSE-SOCKET ;
S\" Ada\n" ASK-GREETER  \ Hello, Ada!
S" " ASK-GREETER  \ (closed)
S\" Grace Brewster Murray Hopper, Rear Admiral, US Navy\n" ASK-GREETER  \ Requires a name of at most 40 characters.
GREETER CLOSE-SERVER  FORECASTER JOIN
```

A server that gives each connection a task of its own, so that a slow client holds up only itself, also needs a limit on how many tasks it starts, since each one is a thread. [A conversation](ReadingsService.md#a-conversation) and [Many connections at once](ReadingsService.md#many-connections-at-once) build one, with a fixed number of tasks and an answer for the client that comes when they're all busy. `LISTEN` sets how many connections can wait for `ACCEPT-SOCKET`, though `CREATE-SERVER` already lets as many wait as the system allows, so only a server that wants fewer needs it. Gforth's servers don't listen until `LISTEN`, so a program from Gforth has it after `CREATE-SERVER`, where it does no harm.

## Datagrams

UDP sends separate messages, called datagrams, rather than a stream, and nothing connects first, so it suits small messages such as a sensor's readings, where a lost one matters less than a slow one. `CREATE-UDP-SERVER` receives the datagrams sent to a port, and `OPEN-UDP-SOCKET` makes a socket that sends them to one. Each `WRITE-SOCKET` sends one datagram, and `READ-SOCKET-FROM` reads one and remembers who sent it, so a `WRITE-SOCKET` on the server answers them. A station that tells its sensors where to send doesn't need a port of its own choosing, so `0 CREATE-UDP-SERVER` lets the system choose one that's free, and `SERVER-PORT` says which:

```forth
0 CREATE-UDP-SERVER VALUE STATION
S" localhost" STATION SERVER-PORT OPEN-UDP-SOCKET VALUE SENSOR
S" 21.5" SENSOR WRITE-SOCKET
STATION PAD 80 READ-SOCKET-FROM TYPE  \ 21.5
S" ok" STATION WRITE-SOCKET
SENSOR PAD 80 READ-SOCKET TYPE  \ ok
```

A datagram can be lost on the way without either end hearing of it, so if your program waits for an answer, it shouldn't wait for ever. `SET-SOCKET-TIMEOUT` makes `READ-SOCKET` and `READ-SOCKET-FROM` give up after a number of milliseconds and leave an empty string:

```forth
100 SET-SOCKET-TIMEOUT
SENSOR PAD 80 READ-SOCKET NIP .  \ 0
0 SET-SOCKET-TIMEOUT
SENSOR CLOSE-SOCKET  STATION CLOSE-SERVER
```

The timeout works on a connection from `OPEN-SOCKET` too, where an empty string can also mean that the other end closed it. It covers those two words only, as in Gforth, so `READ-LINE` and `EACH-LINE` still wait until something arrives, and `TIMEOUT-EXECUTE` limits them instead. Each task has its own timeout, so a task that asks a sensor for a reading can give up quickly while another serves connections that wait as long as they need to.

`READ-WITHIN` is `READ-FILE` with a limit of its own, in milliseconds, and it tells a quiet connection from a closed one: it leaves ior -292 when nothing arrives in time, and a count of 0 with an ior of 0 once the other end has closed the connection:

```forth
0 CREATE-SERVER VALUE DESK
S" localhost" DESK SERVER-PORT OPEN-SOCKET VALUE GAUGE
DESK ACCEPT-SOCKET VALUE LOGGER
PAD 80 100 LOGGER READ-WITHIN . .  \ -292 0
S" 3.5" GAUGE WRITE-SOCKET
PAD 80 5000 LOGGER READ-WITHIN THROW  PAD SWAP TYPE  \ 3.5
GAUGE CLOSE-SOCKET
PAD 80 5000 LOGGER READ-WITHIN . .  \ 0 0
LOGGER CLOSE-SOCKET  DESK CLOSE-SERVER
```

A limit of 0 waits for ever, and `-292 THROW` says "Time limit reached." It reads connections, UDP sockets and servers, and layers from `OPEN-TEXT` over them, which are values of the interface `TIMED-READER`. So are the net package's TLS sockets, WebSockets and `HTTP-OPEN` file ids, so `SET-SOCKET-TIMEOUT` and `READ-WITHIN` limit them too, and a read that runs out of time keeps whatever part of a message had arrived for the next one. Other file ids, such as files and pipes, leave ior -269. A file id made in Forth, as [File ids are values too](Interfaces.md#file-ids-are-values-too) makes one, can be one too. It's then read within the limit that `SET-SOCKET-TIMEOUT` sets whenever `READ-SOCKET` reads it, as the net package's TLS sockets and WebSockets are, and `HELP TIMED-READER` shows one that passes the limit on to a socket beneath it. Its `READ-WITHIN` leaves -292 when the time runs out, and keeps anything it had read partway for the next call, so the reader loses nothing.

## Addresses

`SOCKET-PEER` gives the address and port at the other end of a connection, or of the last datagram's sender, and `IP-IN?` checks an address against a range of them written in CIDR form, such as `10.0.0.0/8`, so a server can tell a computer on its own network from one outside it:

```forth
0 CREATE-UDP-SERVER TO STATION
S" 127.0.0.1" STATION SERVER-PORT OPEN-UDP-SOCKET TO SENSOR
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

## Retrying a request until a deadline

A service that's starting up or busy answers 503 for a moment, and one that's restarting can't be reached at all, so a program that depends on one should try again rather than fail the first time. We'll have it wait longer after each try, so a struggling service isn't swamped, and give up at a deadline, so it doesn't try for ever. This stand-in service, in a task, is busy for the first two requests:

```forth
VARIABLE ASKED
: BUSY-TWICE ( -- )
    1 ASKED +!  ASKED @ 3 < IF  S" Busy, so try again soon" 503 RESPOND  EXIT  THEN
    S" 21.5" 200 RESPOND ;
0 CREATE-SERVER VALUE WEATHER-SITE
: OPEN-WEATHER-SITE ( -- )  WEATHER-SITE ['] BUSY-TWICE HTTP-SERVE-ON ;
TASK WEATHER-SERVER  WEATHER-SERVER CONSTRUCT  ' OPEN-WEATHER-SITE WEATHER-SERVER START-TASK
: TEMPERATURE-URL ( -- addr u )  WEATHER-SITE SERVER-PORT S" http://localhost:%d/temperature" FORMAT ;
```

`TRY-TEMPERATURE` asks once, and leaves a flag that says whether it got an answer. A status other than 200 is worth another try, and so is -274, which a service that can't be reached throws. Anything else, such as Ctrl+C, goes on up. `FETCH-TEMPERATURE` tries until it gets an answer, waiting 100 milliseconds after the first try and twice as long after each one after that, and `TIMEOUT-EXECUTE` gives all the tries together a deadline:

```forth
: TRY-TEMPERATURE ( -- addr u flag )
    TEMPERATURE-URL ['] HTTP-GET CATCH  DUP -274 = IF  DROP 2DROP 0 0 FALSE  EXIT  THEN  THROW
    200 = IF  TRUE  EXIT  THEN
    DROP FREE THROW  0 0 FALSE ;
: FETCH-TEMPERATURE ( -- addr u )
    100 BEGIN  TRY-TEMPERATURE 0= WHILE  2DROP  DUP MS  2*  REPEAT  ROT DROP ;
: TEMPERATURE-WITHIN ( u -- addr u )  ['] FETCH-TEMPERATURE TIMEOUT-EXECUTE ;
5000 TEMPERATURE-WITHIN  2DUP TYPE SPACE  DROP FREE THROW  ASKED ?  \ 21.5 3
```

It got its answer on the third try, well within its 5 seconds. When the service stays busy, the deadline comes while `FETCH-TEMPERATURE` is waiting to try again, and `TIMEOUT-EXECUTE` throws -292:

```forth
-1000 ASKED !
500 ' TEMPERATURE-WITHIN CATCH ERROR$ TYPE  DROP  \ Time limit reached.
WEATHER-SITE CLOSE-SERVER  WEATHER-SERVER JOIN
```

When many programs retry the same service, a random part in each wait, such as `DUP DUP 2/ RANDOM + MS`, keeps them from all trying again at the same moment. A request that's still waiting when the deadline comes is stopped too, since `TIMEOUT-EXECUTE` stops a word wherever it waits.

The deadline covers everything inside it, and the network words have limits of their own for one step at a time, each of them in milliseconds. `HTTP-TIMEOUT` limits each HTTP request as a whole, from connecting to the end of the answer, and it's 100 seconds unless you change it. `SET-CONNECT-TIMEOUT` limits how long `OPEN-SOCKET` and `OPEN-TLS-SOCKET` take to connect, as [Sockets](#sockets) shows, and `SET-SOCKET-TIMEOUT` how long each `READ-SOCKET` and `READ-SOCKET-FROM` waits, and `READ-WITHIN` gives one read a limit of its own, as [Datagrams](#datagrams) shows. The first two throw -292 when the time is up, as `TIMEOUT-EXECUTE` does, while `READ-SOCKET` leaves an empty string and `READ-WITHIN` leaves ior -292, so a program can wait again. `SET-CONNECT-TIMEOUT` and `SET-SOCKET-TIMEOUT` are each task's own, and start at 0, for no limit, and `GET-CONNECT-TIMEOUT` and `GET-SOCKET-TIMEOUT` leave them, so a word that wants a limit of its own can put the task's back afterwards:

```forth
: OPEN-QUICKLY ( addr u n -- fileid )
    GET-CONNECT-TIMEOUT >R  500 SET-CONNECT-TIMEOUT  ['] OPEN-SOCKET CATCH  R> SET-CONNECT-TIMEOUT  THROW ;
S" localhost" 8765 OPEN-QUICKLY  CLOSE-SOCKET  GET-CONNECT-TIMEOUT .  \ 0
```

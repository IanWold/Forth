using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet NetWords() => new("Networking", "net") {
        ["net", """
            ( -- )

            Replaces the first word list in the search order with the NET word list, which holds the words that talk over a network.
            Use it after ALSO, so the words in FORTH can still be found:

                ALSO NET ORDER
                \ Search order: net forth
                \ Compilation: forth

            PREVIOUS takes the NET word list out of the search order again.
            HELP explains the words in it even when it isn't in the search order.
            Its sockets, servers and HTTP-SERVE are built in, and REQUIRE net adds HTTP-GET and the other words that talk to web servers, from the net package that comes with Ian's Forth.

            It throws exception -50 if the search order is empty.

            NET isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-GET, HTTP-SERVE, OPEN-SOCKET, SERVE, ALSO, PREVIOUS
            """
        ] =
            new(state => Replace(state, state.WordLists.First(list => list.Name == "net"))),

        ["open-socket", """
            ( addr u n -- fileid )

            Connects over TCP to port n of the computer named in the string, and leaves a file id, fileid, that stands for the connection.
            The file words use it like a file: READ-LINE, READ-FILE and EACH-LINE read what the other end sends, and WRITE-LINE and WRITE-FILE send to it.

                8701 CREATE-SERVER VALUE SERVER
                S" localhost" 8701 OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                S" Hello" CALLER WRITE-LINE THROW
                PAD 80 ANSWERER READ-LINE THROW DROP  PAD SWAP TYPE  \ Hello
                CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            The name can also be an address, such as 127.0.0.1 or ::1.
            What goes over the connection is bytes, one to a character, so a character from 128 to 255 goes as one byte, one above 255 throws exception -12, and UTF8 OPEN-TEXT puts a layer of UTF-8 text over the connection.
            SET-CONNECT-TIMEOUT limits how long it can take to connect, and without a limit it waits as long as the system does, which can be minutes for a computer that never answers.
            It throws exception -274 if it can't connect, as when nothing listens on the port, -292 if it runs out of the time that SET-CONNECT-TIMEOUT gives it, and -24 if n isn't from 1 to 65535.

            OPEN-SOCKET is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-SOCKET, CREATE-SERVER, ACCEPT-SOCKET, READ-SOCKET, WRITE-SOCKET, SET-CONNECT-TIMEOUT, OPEN-TEXT, HTTP-GET
            """,
            Lifetime.Caller("The connection", "close-socket"),
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var port = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (Port(port) is Error invalid) {
                    return invalid;
                }

                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                var host = ReadText(state, address, length).ToString();
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                var limit = (ulong)state.Job.ConnectTimeout;

                using var cancel = new CancellationTokenSource();

                if (limit is > 0 and < uint.MaxValue) {
                    cancel.CancelAfter(TimeSpan.FromMilliseconds(limit));
                }

                var connecting = socket.ConnectAsync(host, (int)port, cancel.Token).AsTask();
                var timedOut = $"Timed out after {limit} ms, which set-connect-timeout sets.";

                if (Await(state, connecting, cancel, $"Unable to connect to {host} on port {port}", timedOut) is Error error) {
                    socket.Dispose();
                    return error;
                }

                stateStack.Push(Connected(state, socket));

                return Result.Ok;
            }),

        ["create-server", """
            ( n -- server )

            Listens for TCP connections on port n of this computer, and leaves server, a number that stands for it.
            ACCEPT-SOCKET waits for a connection to it:

                8702 CREATE-SERVER VALUE SERVER
                S" localhost" 8702 OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                S" Hello" ANSWERER WRITE-LINE THROW
                PAD 80 CALLER READ-LINE THROW DROP  PAD SWAP TYPE  \ Hello
                CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            The system makes a connection as soon as OPEN-SOCKET asks for it, even before ACCEPT-SOCKET takes it, which is why one program can play both ends here.
            The server listens on every network the computer is on, for IPv4 and IPv6, so other computers can connect to it too.
            On port 0, the system chooses a port that's free, and SERVER-PORT gives it, so a test or a program that tells its clients where to connect never asks for a port that something else holds.
            Ports below 1024 usually need an administrator.
            In Gforth, a server doesn't listen until LISTEN, so Gforth programs use LISTEN after CREATE-SERVER, which works here too.
            It throws exception -274 if it can't listen, usually because another program already listens on the port, and -24 if n isn't from 0 to 65535.

            CREATE-SERVER is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ACCEPT-SOCKET, CLOSE-SERVER, SERVER-PORT, SERVE-ON, LISTEN, OPEN-SOCKET
            """,
            Lifetime.Caller("The server", "close-server")
        ] =
            Take((state, port) => {
                if (Listen(state, port, out var server) is Error error) {
                    return error;
                }

                state.Stack.Push(state.OpenFile(new ServerFid(server)));

                return Result.Ok;
            }),

        ["listen", """
            ( server n -- )

            Sets how many connections the server can hold for ACCEPT-SOCKET to take, to n.

                8703 CREATE-SERVER VALUE SERVER
                SERVER 10 LISTEN
                SERVER CLOSE-SERVER

            CREATE-SERVER already listens, with as many as the system allows, so a program only needs LISTEN to hold fewer.
            Gforth's servers don't listen until LISTEN, so Gforth programs use it after CREATE-SERVER.
            The system can round n up or down.
            It throws exception -269 if server isn't one from CREATE-SERVER.

            LISTEN is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-SERVER, ACCEPT-SOCKET
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var backlog = stateStack.Pop();

                if (Server(state, stateStack.Pop(), out var server) is Error error) {
                    return error;
                }

                server.Socket.Listen((int)Math.Clamp(backlog, 1, int.MaxValue));

                return Result.Ok;
            }),

        ["accept-socket", """
            ( server -- fileid )

            Waits for a connection to the server, and leaves a file id, fileid, that stands for the connection.
            The file words use it like a file, as they do a connection from OPEN-SOCKET:

                8704 CREATE-SERVER VALUE SERVER
                S" localhost" 8704 OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                S" Hello" CALLER WRITE-LINE THROW
                PAD 80 ANSWERER READ-LINE THROW DROP  PAD SWAP TYPE  \ Hello
                CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            SERVE takes connections one after another, and runs a word on each.
            It throws exception -269 if server isn't one from CREATE-SERVER.

            ACCEPT-SOCKET is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-SERVER, SERVE, CLOSE-SOCKET, OPEN-SOCKET
            """,
            Lifetime.Caller("The connection", "close-socket"),
            Waiting.Always
        ] =
            Take((state, id) => {
                if (Server(state, id, out var server) is Error error) {
                    return error;
                }

                if (Accept(state, server.Socket, out var connection) is Error failure) {
                    return failure;
                }

                state.Stack.Push(connection);

                return Result.Ok;
            }),

        ["close-server", """
            ( server -- )

            Stops the server listening, so nothing more can connect to it.
            Connections that ACCEPT-SOCKET has already taken stay open.

                8705 CREATE-SERVER CLOSE-SERVER

            Closing a server that SERVE-ON or HTTP-SERVE-ON serves on, from another task, makes it return, so it's how a program stops serving without stopping the task.
            It closes a server from CREATE-UDP-SERVER too.
            It throws exception -269 if server isn't one from CREATE-SERVER or CREATE-UDP-SERVER.

            CLOSE-SERVER is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-SERVER, CREATE-UDP-SERVER, CLOSE-SOCKET, SERVE-ON, HTTP-SERVE-ON
            """
        ] =
            Take((state, id) =>
                !state.TryGetFile(id, out var file) || file is not (ServerFid or DatagramFid { Datagrams.Server: true })
                ? new Error(Errors.InvalidHandle, "Requires a server from create-server or create-udp-server.")
                : state.CloseFile(id)
                    ? Result.Ok
                    : new Error(-62, $"Unable to close the server {id}.")
            ),

        ["server-port", """
            ( server -- n )

            Leaves the port n that the server listens on, which is the one the system chose when the server was made on port 0.
            A program or a test that only needs a port that's free makes its server on 0, then asks which one it got:

                0 CREATE-SERVER VALUE SERVER
                S" localhost" SERVER SERVER-PORT OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                S" Hello" CALLER WRITE-LINE THROW
                PAD 80 ANSWERER READ-LINE THROW DROP  PAD SWAP TYPE  \ Hello
                CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            Each server made on port 0 gets a port of its own, so two programs, or two tests that run at once, never get the same one.
            It gives the port of a server from CREATE-UDP-SERVER too, and for a server made on any other port, it leaves that port.
            SERVE-ON and HTTP-SERVE-ON serve on a server made this way, so a program can say where its web server is before it starts serving.
            It throws exception -269 if server isn't one from CREATE-SERVER or CREATE-UDP-SERVER, such as a connection from ACCEPT-SOCKET.

            SERVER-PORT isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's CREATE-SERVER takes port 0 too, but Gforth has no word that says which port it got.

            See also: CREATE-SERVER, CREATE-UDP-SERVER, SERVE-ON, HTTP-SERVE-ON, SOCKET-PEER
            """
        ] =
            Take((state, id) => {
                EndPoint? local = state.TryGetFile(id, out var file)
                    ? file switch {
                        ServerFid server => server.Socket.LocalEndPoint,
                        DatagramFid { Datagrams: { Server: true } datagrams } => datagrams.Local,
                        _ => null,
                    }
                    : null;

                if (local is not IPEndPoint point) {
                    return new Error(Errors.InvalidHandle, "Requires a server from create-server or create-udp-server.");
                }

                state.Stack.Push(point.Port);

                return Result.Ok;
            }),

        ["close-socket", """
            ( fileid -- )

            Closes the connection fileid from OPEN-SOCKET or ACCEPT-SOCKET, as CLOSE-FILE THROW does, and the other end then reads the end of the file.

                8706 CREATE-SERVER VALUE SERVER
                S" localhost" 8706 OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                CALLER CLOSE-SOCKET
                PAD 80 ANSWERER READ-LINE THROW . .  \ 0 0
                ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            It throws exception -62 if fileid isn't open.

            CLOSE-SOCKET is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-SOCKET, ACCEPT-SOCKET, CLOSE-SERVER, CLOSE-FILE
            """
        ] =
            Take((state, id) => {
                try {
                    return state.CloseFile(id) ? Result.Ok : state.Unopened(-62, id);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
            }),

        ["read-socket", """
            ( fileid addr u1 -- addr u2 )

            Waits until there's something to read from the connection fileid, then reads what has arrived, up to u1 characters, into memory at addr, and leaves it as a string.
            The string is empty when the other end has closed the connection.

                8707 CREATE-SERVER VALUE SERVER
                S" localhost" 8707 OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                S" Hi" CALLER WRITE-SOCKET
                ANSWERER PAD 80 READ-SOCKET TYPE  \ Hi
                CALLER CLOSE-SOCKET
                ANSWERER PAD 80 READ-SOCKET .  DROP  \ 0
                ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            It reads what has arrived, as READ-FILE does on a socket, so it suits messages that don't end with a line break.
            On a socket from OPEN-UDP-SOCKET or CREATE-UDP-SERVER, it reads one datagram, cut to u1 characters if it's longer.
            The connection comes first, as in Gforth.
            It waits until something arrives or the connection closes, unless SET-SOCKET-TIMEOUT has set a limit, and then it leaves an empty string if nothing arrives in time.
            Gforth's READ-SOCKET has a limit of 2 milliseconds at first, so a program from Gforth that relies on it sets one.
            The connection can be any file id that reads, such as a string from S>FILE, a layer from OPEN-TEXT or a file id made in Forth, and then it reads what one READ-FILE of it leaves, or what one READ-WITHIN leaves when a limit is set and the file id implements TIMED-READER.
            It throws exception -37 if it can't read from the connection.

            READ-SOCKET is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: WRITE-SOCKET, READ-SOCKET-FROM, SET-SOCKET-TIMEOUT, READ-LINE, READ-FILE, OPEN-SOCKET
            """,
            Waiting.Always
        ] =
            ReadingSocket(fromServer: false),

        ["write-socket", """
            ( addr u fileid -- )

            Sends the string over the connection fileid, as WRITE-FILE THROW does.

                8708 CREATE-SERVER VALUE SERVER
                S" localhost" 8708 OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                S" Hi" CALLER WRITE-SOCKET
                ANSWERER PAD 80 READ-SOCKET TYPE  \ Hi
                CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            It sends each character as a byte, as WRITE-FILE does, so put UTF8 OPEN-TEXT over the connection to send UTF-8 text, and it doesn't add a line break, so use WRITE-LINE for a line.
            On a socket from OPEN-UDP-SOCKET or CREATE-UDP-SERVER, it sends the string as one datagram.
            The connection can also be a file id made in Forth, a value of WRITER, and then it runs the value's WRITE-FILE and FLUSH-FILE.
            It throws exception -37 if it can't send, as when the connection has broken.
            Part of the string may have gone by then, as it may for WRITE-FILE.

            WRITE-SOCKET is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-SOCKET, WRITE-LINE, WRITE-FILE, OPEN-SOCKET
            """,
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var id = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
                }

                try {
                    file.Write(state.Memory.Span(address, length));
                    file.Flush();

                    return Result.Ok;
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or ObjectDisposedException) {
                    return new Error(Errors.FileError, $"Unable to write to the connection: {exception.Message}");
                }
            }),

        ["serve", """
            ( n xt -- )

            Listens on port n, as CREATE-SERVER does, and runs the word with the execution token xt on each connection, one at a time.
            The word gets the connection's file id, as ACCEPT-SOCKET leaves it, so it takes ( fileid -- ), and SERVE closes the connection when the word finishes:

                : GREET ( fileid -- )  S" Hello from Forth" ROT WRITE-LINE THROW ;

            Then 8080 ' GREET SERVE answers everything that connects to port 8080 with a line, so nc localhost 8080 prints it.
            SERVE goes on until the word throws or Ctrl+C stops it, so this one stops after the first connection, which a task makes:

                TASK VISITOR  VISITOR CONSTRUCT
                : VISIT ( -- )  S" localhost" 8709 OPEN-SOCKET  DUP SLURP-FID  2DUP TYPE  DROP FREE THROW  CLOSE-SOCKET ;
                : GREET-ONCE ( n -- )  GREET  1 THROW ;
                ' VISIT VISITOR START-TASK
                8709 ' GREET-ONCE ' SERVE CATCH .  2DROP  100 MS  \ 1 Hello from Forth

            Since other tasks take turns while SERVE waits for a connection, a task can run a server while the rest of the program goes on.
            On port 0, it serves on a port that the system chooses and nothing can find out, so a program that needs a free port makes its server with 0 CREATE-SERVER, asks SERVER-PORT, and serves on it with SERVE-ON.
            It throws exception -274 if it can't listen, usually because another program already listens on the port, and -24 if n isn't from 0 to 65535.

            SERVE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SERVE-ON, HTTP-SERVE, CREATE-SERVER, ACCEPT-SOCKET, START-TASK, CATCH
            """,
            Waiting.Always
        ] =
            Serving(onServer: false),

        ["serve-on", """
            ( server xt -- )

            Runs the word with the execution token xt on each connection to the server, one at a time, as SERVE does on a port.
            The word gets the connection's file id, so it takes ( fileid -- ), and SERVE-ON closes the connection when the word finishes.
            A server made on port 0 gets a port that's free, and SERVER-PORT says which, so a program can tell its clients where to connect before it starts serving:

                : GREET ( fileid -- )  S" Hello from Forth" ROT WRITE-LINE THROW ;
                0 CREATE-SERVER VALUE GREETER
                TASK DOOR  DOOR CONSTRUCT
                :NONAME ( -- )  GREETER ['] GREET SERVE-ON ; DOOR START-TASK
                S" localhost" GREETER SERVER-PORT OPEN-SOCKET  DUP SLURP-FID  2DUP TYPE  DROP FREE THROW  CLOSE-SOCKET  \ Hello from Forth
                GREETER CLOSE-SERVER  DOOR JOIN

            SERVE-ON goes on until the word throws, Ctrl+C or KILL stops it, or CLOSE-SERVER closes the server, as here.
            Closing the server makes SERVE-ON return once the word it's running has finished, since it runs the word itself rather than in a task.
            The server stays open when SERVE-ON returns or throws, since it's still its owner's to close.
            It throws exception -269 if server isn't one from CREATE-SERVER.

            SERVE-ON isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SERVE, CREATE-SERVER, SERVER-PORT, CLOSE-SERVER, HTTP-SERVE-ON
            """,
            Waiting.Always
        ] =
            Serving(onServer: true),

        ["http-serve", """
            ( n xt -- )

            Listens for HTTP requests on port n, and answers each one by running the word with the execution token xt.
            The word takes ( -- ), reads the request with REQUEST-PATH and the other REQUEST- words, and answers it with RESPOND:

                : HELLO ( -- )  S" Hello from Forth" 200 RESPOND ;

            Then 8080 ' HELLO HTTP-SERVE answers every request to port 8080 with that text, so a browser at http://localhost:8080 shows it.
            HTTP-SERVE goes on until Ctrl+C or SIGTERM stops the program, or KILL cancels the task it runs in, so here it runs in a task, the net package's HTTP-GET asks it for a page, and LOG-INFO writes a line for each request:

                REQUIRE net
                : SITE ( -- )  REQUEST-PATH S" path" LOG-FIELD  REQUEST-METHOD LOG-INFO  S" Hello from Forth" 200 RESPOND ;
                : OPEN-SITE ( -- )  8811 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" http://localhost:8811/hello" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 2026-12-14T09:30:00Z INFO GET task=SITE path=/hello
                \ 200 Hello from Forth
                WEB KILL

            A request that the word doesn't answer gets 404 Not Found, so a word that picks what to do by the path, with MATCH? or COMPARE, needs nothing for paths it doesn't know.
            If the word throws an exception, the request gets 500 Internal Server Error, the exception and where it happened are written on standard error, and HTTP-SERVE goes on serving.

            Each connection gets a task of its own, named after the word, which answers the connection's requests one after another, so a slow request holds up only its own connection.
            It answers up to 256 connections at once, and one more gets 503 Service Unavailable and is closed, as one is when the system won't make a thread for its task, while HTTP-SERVE goes on serving the others.
            The tasks are in a task group of HTTP-SERVE's own, as TASK-GROUP-EXECUTE makes one, so when KILL or a group around it cancels HTTP-SERVE, the requests it's answering are cancelled too, and their scopes run.
            A connection closes once it has waited 5 seconds for a request, or once an answer has gone 10 seconds without the client taking any more of it, so a client that stops reading doesn't keep its task.
            It reads HTTP/1.1 and HTTP/1.0, keeps connections open between requests, and takes bodies sent with a Content-Length or in chunks.
            A request with more than 1 MB in its first line and headers gets 431, one with a body longer than REQUEST-LIMIT gets 413, and one it can't make sense of gets 400, all without running the word.
            Each line has to end with CR LF, and a request also gets 400 for a header folded onto the next line, a space before a header's colon, a control character such as NUL, two Content-Lengths, or a Content-Length with a Transfer-Encoding.
            That's stricter than some servers are, so that a proxy in front of the program can't read a request as a different one.
            A request gets 408 Request Timeout, and its connection closes, if its first line and headers haven't all arrived 10 seconds after their first byte, or if its body goes 5 seconds without a byte, so a client can't hold a connection open by sending slowly.
            A path with . or .. segments or repeated slashes gets 301 Moved Permanently to its cleaned path, and one with a NUL, a backslash, or a .. that climbs above the top gets 400, as REQUEST-PATH says, also without running the word.
            It answers OPTIONS * itself, with 200 and no body, since it asks about the server rather than a path, and a target of * with any other method gets 400, so REQUEST-PATH always starts with a /.
            It doesn't serve HTTPS, so a program that needs it can run behind a server that does, such as Caddy or nginx.
            On port 0, it serves on a port that the system chooses and nothing can find out, so a program that needs a free port, as a test does, makes its server with 0 CREATE-SERVER, asks SERVER-PORT, and serves on it with HTTP-SERVE-ON.
            It throws exception -274 if it can't listen, usually because another program already listens on the port, and -24 if n isn't from 0 to 65535.

            HTTP-SERVE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE-ON, RESPOND, REQUEST-PATH, REQUEST-METHOD, RESPOND-FILE, REQUEST-LIMIT, SERVE, KILL
            """,
            Waiting.Always
        ] =
            HttpServing(onServer: false),

        ["http-serve-on", """
            ( server xt -- )

            Answers each HTTP request to the server by running the word with the execution token xt, as HTTP-SERVE does on a port.
            A server made on port 0 gets a port that's free, and SERVER-PORT says which, so a program can say where its web server is before it starts serving, as a test does here:

                REQUIRE net
                : HELLO ( -- )  S" Hello from Forth" 200 RESPOND ;
                0 CREATE-SERVER VALUE SITE
                : SITE-URL ( -- addr u )  SITE SERVER-PORT S" http://localhost:%d/" FORMAT ;
                TASK WEB  WEB CONSTRUCT
                :NONAME ( -- )  SITE ['] HELLO HTTP-SERVE-ON ; WEB START-TASK
                SITE-URL HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 Hello from Forth
                SITE CLOSE-SERVER  WEB JOIN

            It serves as HTTP-SERVE does in every other way, with a task for each connection, named after the word, and the same answers to requests that the word doesn't answer or that it can't make sense of.
            HTTP-SERVE-ON goes on until Ctrl+C or SIGTERM stops the program, KILL cancels the task it runs in, or CLOSE-SERVER closes the server, as here.
            Closing the server makes it return, cancelling the requests it's answering as KILL does, so their scopes run and their connections close.
            The server stays open when HTTP-SERVE-ON returns or throws, since it's still its owner's to close.
            It throws exception -269 if server isn't one from CREATE-SERVER.

            HTTP-SERVE-ON isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE, CREATE-SERVER, SERVER-PORT, CLOSE-SERVER, RESPOND, SERVE-ON
            """,
            Waiting.Always
        ] =
            HttpServing(onServer: true),

        ["request-method", """
            ( -- addr u )

            Leaves the method of the request that HTTP-SERVE is answering, such as GET or POST, as the client sent it.

                REQUIRE net
                : SITE ( -- )  REQUEST-METHOD 200 RESPOND ;
                : OPEN-SITE ( -- )  8812 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" Ada" S" http://localhost:8812/" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 POST
                WEB KILL

            A request for HEAD runs the word as GET would, and HTTP-SERVE leaves out the body that RESPOND gives it, since an answer to HEAD has none.
            It throws exception -21 outside the word that HTTP-SERVE runs, and in other tasks, since the request belongs to the task that answers it.

            REQUEST-METHOD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE, REQUEST-PATH, RESPOND
            """,
            Lifetime.Owner("The string", "the request's", "the word that HTTP-SERVE runs returns")
        ] =
            new(state => Requested(state, out var request) is Error error ? error : PushOwned(state, request, "method", () => request.Method)),

        ["request-path", """
            ( -- addr u )

            Leaves the path of the request that HTTP-SERVE is answering, without the query that comes after a ?.

                REQUIRE net
                : SITE ( -- )  REQUEST-PATH 200 RESPOND ;
                : OPEN-SITE ( -- )  8813 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" http://localhost:8813/birds/robin?season=winter" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 /birds/robin

            It's decoded, so %20 is a space, and the bytes are read as UTF-8, so /caf%C3%A9 is /café.
            A + stays a +, as it does in a path.
            A request whose path doesn't decode, has a NUL or a backslash in it once it's decoded, or has a .. that climbs above the top, as /birds/../../notes.txt does, gets 400 before the word runs, so a \ can't act as a folder's separator on Windows.

            A path with . or .. segments or repeated slashes once it's decoded, such as /birds/../notes.txt, gets 301 Moved Permanently to its cleaned path, /notes.txt, with the same query, as Go's ServeMux does, so the word never sees one.
            A %2F decodes to a /, so it's cleaned too, and HTTP-GET follows the 301, as it does here with the server above:

                S" http://localhost:8813/birds/wren%2F..%2Frobin" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 /birds/robin
                WEB KILL

            It throws exception -21 outside the word that HTTP-SERVE runs.

            REQUEST-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE, REQUEST-QUERY, MATCH?, PATH-JOIN
            """,
            Lifetime.Owner("The string", "the request's", "the word that HTTP-SERVE runs returns")
        ] =
            new(state => Requested(state, out var request) is Error error ? error : PushOwned(state, request, "path", () => request.Path)),

        ["request-query", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the value of the query parameter with the name in the string, from the part of the request's URL after the ?, or an empty string if there isn't one.

                REQUIRE net
                : SITE ( -- )  S" bird" REQUEST-QUERY 200 RESPOND ;
                : OPEN-SITE ( -- )  8814 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" http://localhost:8814/?bird=blue+tit" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 blue tit
                WEB KILL

            It's decoded as a browser encodes a form, so + is a space and %2B is a +, and the bytes are read as UTF-8.
            Upper and lower case are different in the name, and when the query has the name more than once, it leaves the first value.
            A request whose query doesn't decode gets 400 before the word runs.
            It throws exception -21 outside the word that HTTP-SERVE runs.

            REQUEST-QUERY isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE, REQUEST-PATH, REQUEST-FORM, URL>
            """,
            Lifetime.Owner("The string", "the request's", "the word that HTTP-SERVE runs returns")
        ] =
            Text((state, name) => Requested(state, out var request) is Error error ? error : PushOwned(state, request, $"query {name}", () => request.Asked(name))),

        ["request-header@", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the value of the header with the name in the string, from the request that HTTP-SERVE is answering, or an empty string if the request didn't have one.

                REQUIRE net
                : SITE ( -- )  S" Accept" REQUEST-HEADER@ 200 RESPOND ;
                : OPEN-SITE ( -- )  8815 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" Accept: text/csv" HTTP-HEADER
                S" http://localhost:8815/" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 text/csv
                WEB KILL

            Upper and lower case are the same in the name.
            When the request has the header more than once, the values come together, with a comma and a space between them, as HTTP-HEADER@ gives them for an answer.
            Each byte of the value is a character, as headers are sent.
            It throws exception -21 outside the word that HTTP-SERVE runs.

            REQUEST-HEADER@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE, RESPONSE-HEADER, HTTP-HEADER@
            """,
            Lifetime.Owner("The string", "the request's", "the word that HTTP-SERVE runs returns")
        ] =
            Text((state, name) => Requested(state, out var request) is Error error ? error : PushOwned(state, request, $"header {name.ToUpperInvariant()}", () => request.Header(name))),

        ["request-body", """
            ( -- addr u )

            Leaves the body of the request that HTTP-SERVE is answering, as text read from UTF-8, or an empty string if it has none.

                REQUIRE net
                : SITE ( -- )  REQUEST-BODY 200 RESPOND ;
                : OPEN-SITE ( -- )  8816 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S\" {\"bird\":\"wren\"}" S" http://localhost:8816/" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 {"bird":"wren"}
                WEB KILL

            So S>JSON reads a JSON body, and REQUEST-FORM reads the fields of a form.
            A byte that isn't part of UTF-8 comes out as the character U+FFFD.
            HTTP-SERVE reads the whole body before the word runs, sent with a Content-Length or in chunks, and a body longer than REQUEST-LIMIT gets 413 instead.
            It throws exception -21 outside the word that HTTP-SERVE runs.

            REQUEST-BODY isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE, REQUEST-FORM, REQUEST-LIMIT, S>JSON
            """,
            Lifetime.Owner("The string", "the request's", "the word that HTTP-SERVE runs returns")
        ] =
            new(state => Requested(state, out var request) is Error error ? error : PushOwned(state, request, "body", () => Encoding.UTF8.GetString(request.Body))),

        ["request-form", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the value of the field with the name in the string, from a form that the request sent, or an empty string if it didn't have one.

                REQUIRE net
                : SITE ( -- )  S" bird" REQUEST-FORM 200 RESPOND ;
                : OPEN-SITE ( -- )  8817 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" Content-Type: application/x-www-form-urlencoded" HTTP-HEADER
                S" bird=song+thrush&count=2" S" http://localhost:8817/" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 song thrush
                WEB KILL

            It reads the two kinds of form that browsers send: application/x-www-form-urlencoded, decoded as REQUEST-QUERY decodes a query, and multipart/form-data, which forms that upload files use.
            For a field that holds an uploaded file, it leaves the file's name as the browser sent it, and SAVE-UPLOAD saves the file.
            That name comes from the client and can hold folders and .. segments, so a program that makes a file's name from it checks where it leads first, with PATH-CLEAN, or with RELATIVE-PATH from the folder it saves to.
            Upper and lower case are different in the name, and when the form has the name more than once, it leaves the first value.
            A request whose form doesn't decode gets 400 before the word runs.
            A multipart form gets 400 if its boundary is longer than 70 characters or it has no final boundary, and 413 if it has more than 1,000 parts or a part with more than 16 KB of headers.
            It throws exception -21 outside the word that HTTP-SERVE runs.

            REQUEST-FORM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE, SAVE-UPLOAD, REQUEST-QUERY, REQUEST-BODY, PATH-CLEAN, RELATIVE-PATH
            """,
            Lifetime.Owner("The string", "the request's", "the word that HTTP-SERVE runs returns")
        ] =
            Text((state, name) => Requested(state, out var request) is Error error ? error : PushOwned(state, request, $"form {name}", () => request.Field(name))),

        ["save-upload", """
            ( addr1 u1 addr2 u2 -- ior )

            Saves the file uploaded in the form field named by the first string to the file named by the second, byte for byte, and leaves an ior, which is 0 if it worked.
            Here the net package's HTTP-POST sends a form with a file in it, as a browser would:

                REQUIRE net
                : SITE ( -- )  S" notes" S" saved.txt" SAVE-UPLOAD THROW  S" notes" REQUEST-FORM 200 RESPOND ;
                : OPEN-SITE ( -- )  8821 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" Content-Type: multipart/form-data; boundary=XYZ" HTTP-HEADER
                S\" --XYZ\mContent-Disposition: form-data; name=\"notes\"; filename=\"garden.txt\"\m\mRobin at the feeder\m--XYZ--\m"
                S" http://localhost:8821/" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 garden.txt
                S" saved.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Robin at the feeder
                WEB KILL

            The form has to be multipart/form-data, as a browser sends one with a file in it, and REQUEST-FORM leaves the name of the file as the browser sent it.
            It replaces anything that was in the file, and the file's name is the program's to choose, so take care with a name that came from the client.
            The ior is -38 if the form has no field with that name, and -37 if it can't write the file.
            It throws exception -21 outside the word that HTTP-SERVE runs.

            Under FILE-SYSTEM-EXECUTE, it saves the file to that file system instead of the disk, as CREATE-FILE does.

            SAVE-UPLOAD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: REQUEST-FORM, HTTP-SERVE, REQUEST-LIMIT, HTTP-SAVE
            """
        ] =
            Regions((state, field, fieldLength, path, pathLength) => {
                if (Requested(state, out var request) is Error error) {
                    return error;
                }

                var name = ReadText(state, field, fieldLength).ToString();
                var file = ReadText(state, path, pathLength).ToString();

                if (request.Parts.Find(part => part.Name == name) is not { } part) {
                    state.Stack.Push(state.Ior(Errors.MissingFile, $"Requires a field named {name} in the form, but it has none."));
                    return Result.Ok;
                }

                try {
                    using var stream = state.FileSystem.Create(file, FileMode.Create, FileAccess.Write);

                    stream.Write(request.Body, part.Start, part.Length);
                    state.Stack.Push(0);
                }
                catch (Refusal refusal) {
                    state.Stack.Push(state.Ior(refusal.Error));
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    state.Stack.Push(state.Ior(Errors.Unable(Errors.FileError, $"write {file}", exception)));
                }

                return Result.Ok;
            }),

        ["respond", """
            ( addr u n -- )

            Answers the request that HTTP-SERVE is answering with the string as the body and n as the HTTP status, such as 200 for OK or 404 for Not Found.

                REQUIRE net
                : SITE ( -- )  S" No birds yet" 200 RESPOND ;
                : OPEN-SITE ( -- )  8818 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" http://localhost:8818/" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 No birds yet
                S" Content-Type" HTTP-HEADER@ TYPE  \ text/plain; charset=utf-8
                WEB KILL

            The body goes as UTF-8, with a Content-Type of text/plain unless RESPONSE-HEADER gives another, such as text/html for a page or application/json for JSON.
            RESPONSE-HEADER adds headers before RESPOND, and a status of 303 with a Location header sends a browser to another page, as after a form.
            A request can be answered only once, and one that the word doesn't answer gets 404.
            RESPOND copies the string before it waits to send it, so the string can be one that other requests share, such as a variable's, if nothing waits between making it and RESPOND.
            It throws exception -24 if n isn't from 200 to 599, or if it's 204 or 304 and the string isn't empty, since those answers have no body, and -21 if the request has already been answered, or outside the word that HTTP-SERVE runs.

            RESPOND isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE, RESPONSE-HEADER, RESPOND-FILE, JSON>S, TEMPLATE-FILE
            """,
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var status = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (Unanswered(state, out var request) is Error error) {
                    return error;
                }

                if (status is < 200 or > 599) {
                    return Errors.Argument($"Requires a status from 200 to 599, not {status}.");
                }

                if (status is 204 or 304 && length > 0) {
                    return Errors.Argument($"Requires an empty body for status {status}, which has none.");
                }

                var body = ToUtf8(state.Memory.Span(address, length));
                var head = request.Answer((int)status, body.Length);

                request.Answered = true;

                return request.Connection.Send(state, request.Head ? head : [.. head, .. body]);
            }),

        ["response-header", """
            ( addr u -- )

            Adds the header in the string to the answer to the request that HTTP-SERVE is answering, written as a name, a colon and a value, as HTTP-HEADER takes one.

                REQUIRE net
                : SITE ( -- )  S" Content-Type: application/json" RESPONSE-HEADER  S\" {\"birds\":3}" 200 RESPOND ;
                : OPEN-SITE ( -- )  8819 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" http://localhost:8819/" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 {"birds":3}
                S" Content-Type" HTTP-HEADER@ TYPE  \ application/json
                WEB KILL

            Use it once for each header, before RESPOND or RESPOND-FILE.
            A Content-Type that it adds takes the place of the one that RESPOND or RESPOND-FILE would give, a Connection: close closes the connection after the answer, and other headers go as they are, so a Set-Cookie can go more than once.
            The value goes as UTF-8.
            It throws exception -275 if the string doesn't start with a name and a colon, or has a line break in it, -24 for a Content-Length or Transfer-Encoding, which RESPOND works out itself, and -21 if the request has already been answered, or outside the word that HTTP-SERVE runs.

            RESPONSE-HEADER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RESPOND, REQUEST-HEADER@, HTTP-HEADER
            """
        ] =
            Text((state, line) => {
                if (Unanswered(state, out var request) is Error error) {
                    return error;
                }

                var colon = line.IndexOf(':');
                var name = colon < 0 ? "" : line[..colon].Trim(' ', '\t');

                if (!Connection.Token(name) || line.AsSpan().IndexOfAny('\r', '\n', '\0') >= 0) {
                    return new Error(Errors.InvalidRequest, $"Requires a header written as Name: value, not {line}.");
                }

                if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) || name.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase)) {
                    return Errors.Argument($"Requires a header other than {name}, which respond works out itself.");
                }

                var value = line[(colon + 1)..].Trim(' ', '\t');

                if (name.Equals("Connection", StringComparison.OrdinalIgnoreCase) && value.Split(',').Any(part => part.Trim().Equals("close", StringComparison.OrdinalIgnoreCase))) {
                    request.Closing = true;
                }

                request.Add($"{name}: {value}");

                return Result.Ok;
            }),

        ["respond-file", """
            ( addr u -- )

            Answers the request that HTTP-SERVE is answering with the file named in the string, byte for byte, and the status 200.

                REQUIRE net
                S" body { color: green }" S" garden.css" SPIT-FILE
                : SITE ( -- )  S" garden.css" RESPOND-FILE ;
                : OPEN-SITE ( -- )  8820 ['] SITE HTTP-SERVE ;
                TASK WEB  WEB CONSTRUCT  ' OPEN-SITE WEB START-TASK  PAUSE
                S" http://localhost:8820/garden.css" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 body { color: green }
                S" Content-Type" HTTP-HEADER@ TYPE  \ text/css; charset=utf-8
                WEB KILL

            The Content-Type comes from the file's extension, as text/html for .html or image/png for .png, unless RESPONSE-HEADER gives one, and it's application/octet-stream for an extension it doesn't know.
            It knows .avif, .css, .csv, .gif, .htm, .html, .ico, .jpeg, .jpg, .js, .json, .mjs, .pdf, .png, .svg, .txt, .wasm, .webp, .woff, .woff2 and .xml.
            It sends the whole file, so it doesn't answer requests for part of one, and it reads the file as it sends it, so a big file doesn't have to fit in memory.
            The name is used as it is, as OPEN-FILE uses one, so the program decides which files it serves.
            REQUEST-PATH never has a . or .. segment, since HTTP-SERVE sends a request with one to the cleaned path, but a path can still name any file from the top of the disk, so a program that serves the files in a folder checks the path, as with MATCH?, before making a name from it.
            It throws exception -38 if the file doesn't exist, -37 if it can't read it, and -21 if the request has already been answered, or outside the word that HTTP-SERVE runs.

            Under FILE-SYSTEM-EXECUTE, it reads the file from that file system instead of the disk, as OPEN-FILE does.

            RESPOND-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RESPOND, HTTP-SERVE, RESPONSE-HEADER, FILE-EXISTS?, PATH-JOIN
            """,
            Waiting.Always
        ] =
            Text((state, path) => {
                if (Unanswered(state, out var request) is Error error) {
                    return error;
                }

                Stream stream;

                try {
                    stream = state.FileSystem.Read(path);

                    if (!stream.CanSeek) {
                        var copy = new MemoryStream();

                        using (stream) {
                            stream.CopyTo(copy);
                        }

                        copy.Position = 0;
                        stream = copy;
                    }
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException) {
                    return new Error(Errors.MissingFile, $"File not found: {path}");
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}");
                }

                using (stream) {
                    if (!request.Answers("Content-Type")) {
                        request.Add($"Content-Type: {MediaTypes.Of(path)}");
                    }

                    request.Answered = true;

                    var connection = request.Connection;

                    var sent = connection.Send(state, request.Answer(200, stream.Length - stream.Position));

                    if (sent is Error || request.Head) {
                        return sent;
                    }

                    var chunk = new byte[64 * 1024];

                    while (!connection.Broken) {
                        int read;

                        try {
                            read = stream.Read(chunk);
                        }
                        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException) {
                            request.Closing = true;
                            return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}");
                        }

                        if (read == 0) {
                            break;
                        }

                        if (connection.Send(state, chunk.AsMemory(0, read)) is Error interrupted) {
                            return interrupted;
                        }
                    }

                    return Result.Ok;
                }
            }),

        ["request-limit", """
            ( -- n )

            Leaves the most bytes that HTTP-SERVE takes in the body of a request, and a request with a longer body gets 413 Content Too Large without the word running.
            It's 1,048,576 at first, which is 1 MiB, and it's a VALUE, so TO changes it, as for a form that uploads photos:

                REQUEST-LIMIT .  \ 1048576
                20 1024 * 1024 * TO REQUEST-LIMIT
                REQUEST-LIMIT .  \ 20971520
                1024 1024 * TO REQUEST-LIMIT

            HTTP-SERVE holds a request's body in memory while the word runs, so the limit keeps a client from making it hold more than the program expects.
            A request that says how long its body is gets 413 before any of it is read, and HTTP-SERVE then closes the connection.
            It counts for each request as it arrives, so a change applies to the next request that any HTTP-SERVE reads.

            REQUEST-LIMIT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-SERVE, REQUEST-BODY, SAVE-UPLOAD, HTTP-TIMEOUT
            """
        ] =
            new Value(State.RequestLimit),

        ["hostname", """
            ( -- addr u )

            Leaves the name of this computer.

                HOSTNAME NIP 0> .  \ -1


            HOSTNAME is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-SERVER, LOOKUP-HOST, GETENV
            """,
            Lifetime.ShortLived()
        ] =
            new(state => PushText(state, Dns.GetHostName())),

        ["lookup-host", """
            ( addr u xt -- )

            Looks up the addresses of the computer named in the string, and runs the word with the execution token xt on each one.
            The word gets each address as text, so it takes ( addr u -- ):

                : .ADDRESS ( addr u -- )  TYPE SPACE ;
                S" 192.168.1.20" ' .ADDRESS LOOKUP-HOST  \ 192.168.1.20

            A name that's already an address gives that address, as here.
            The word can also use what's under the string on the stack, as with EACH-LINE, so this checks that localhost has an address on this computer, whether it's IPv4 or IPv6:

                : LOOPBACK? ( flag addr u -- flag )  2DUP S" 127.0.0.0/8" IP-IN? >R  S" ::1/128" IP-IN? R> OR OR ;
                FALSE S" localhost" ' LOOPBACK? LOOKUP-HOST .  \ -1

            It gives the addresses in the order the system gives them, as Go's net.LookupHost does, with IPv6 addresses such as 2001:db8::1 as text too.
            It finds them all before it runs the word.
            It throws exception -274 if the name doesn't resolve.

            LOOKUP-HOST isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HOSTNAME, IP?, IP-IN?, OPEN-SOCKET
            """,
            Lifetime.Owner("The address", "LOOKUP-HOST's", "the word finishes, since LOOKUP-HOST uses the same memory for the next address"),
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var token = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                var host = ReadText(state, address, length).ToString();

                if (Resolve(state, host, $"Unable to look up {host}", out var found) is Error error) {
                    return error;
                }

                var memory = state.Memory;
                var buffer = memory.Allocate(64);

                try {
                    foreach (var each in found) {
                        stateStack.Push(buffer, memory.Store(buffer, each.ToString()));

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }

                        if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                            return interrupted;
                        }
                    }

                    return Result.Ok;
                }
                finally {
                    memory.TryFree(buffer);
                }
            }),

        ["open-udp-socket", """
            ( addr u n -- fileid )

            Makes a UDP socket that sends datagrams to port n of the computer named in the string, and leaves a file id, fileid, that stands for it.
            Each WRITE-SOCKET sends one datagram, and each READ-SOCKET reads one that the computer sends back:

                8710 CREATE-UDP-SERVER VALUE STATION
                S" localhost" 8710 OPEN-UDP-SOCKET VALUE SENSOR
                S" 21.5" SENSOR WRITE-SOCKET
                STATION PAD 80 READ-SOCKET-FROM TYPE  \ 21.5
                S" ok" STATION WRITE-SOCKET
                SENSOR PAD 80 READ-SOCKET TYPE  \ ok
                SENSOR CLOSE-SOCKET  STATION CLOSE-SERVER

            UDP doesn't connect, so OPEN-UDP-SOCKET works even when nothing receives on the port, and a datagram can be lost on the way without either end hearing of it.
            SET-SOCKET-TIMEOUT keeps READ-SOCKET from waiting for ever for an answer that was lost.
            It reads only the datagrams that come from that computer and port.
            READ-FILE reads one datagram as READ-SOCKET does, while READ-LINE and EACH-LINE read the datagrams one after another as one stream of bytes, so they suit datagrams that each end with a line break, and WRITE-LINE sends the line and its end as one datagram.
            It carries bytes, as a connection from OPEN-SOCKET does, so UTF8 OPEN-TEXT puts a layer of UTF-8 text over it.
            The name can also be an address, and when it has several addresses, the socket sends to the first one the system gives.
            It throws exception -274 if the name doesn't resolve, and -24 if n isn't from 1 to 65535.

            OPEN-UDP-SOCKET is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-UDP-SERVER, READ-SOCKET, WRITE-SOCKET, CLOSE-SOCKET, SET-SOCKET-TIMEOUT, OPEN-SOCKET
            """,
            Lifetime.Caller("The socket", "close-socket"),
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var port = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (Port(port) is Error invalid) {
                    return invalid;
                }

                var host = ReadText(state, address, length).ToString();
                var failure = $"Unable to send to {host} on port {port}";

                if (Resolve(state, host, failure, out var found) is Error error) {
                    return error;
                }

                var socket = new Socket(found[0].AddressFamily, SocketType.Dgram, ProtocolType.Udp);

                try {
                    socket.Connect(new IPEndPoint(found[0], (int)port));
                }
                catch (SocketException exception) {
                    socket.Dispose();
                    return new Error(Errors.NetworkFailure, $"{failure}: {exception.Message}");
                }

                stateStack.Push(state.OpenFile(new DatagramFid(new DatagramStream(socket, state.Scheduler, server: false))));

                return Result.Ok;
            }),

        ["create-udp-server", """
            ( n -- server )

            Makes a UDP socket that receives the datagrams sent to port n of this computer, and leaves server, a number that stands for it.
            READ-SOCKET-FROM reads each datagram and remembers who sent it, so WRITE-SOCKET on the server answers them:

                8711 CREATE-UDP-SERVER VALUE STATION
                S" localhost" 8711 OPEN-UDP-SOCKET VALUE SENSOR
                S" 21.5" SENSOR WRITE-SOCKET
                STATION PAD 80 READ-SOCKET-FROM TYPE  \ 21.5
                S" ok" STATION WRITE-SOCKET
                SENSOR PAD 80 READ-SOCKET TYPE  \ ok
                SENSOR CLOSE-SOCKET  STATION CLOSE-SERVER

            It receives on every network the computer is on, for IPv4 and IPv6 at once, as CREATE-SERVER listens on both, so Gforth's CREATE-UDP-SERVER6 and CREATE-UDP-SERVER46 aren't needed.
            SOCKET-PEER gives the address and port of the last datagram's sender.
            On port 0, the system chooses a port that's free, and SERVER-PORT gives it, so a program can tell its senders where to send.
            WRITE-SOCKET throws exception -37 until the server has read a datagram, since there's no one to answer yet.
            It throws exception -274 if it can't receive on the port, usually because another program already uses it, and -24 if n isn't from 0 to 65535.

            CREATE-UDP-SERVER is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-SOCKET-FROM, OPEN-UDP-SOCKET, SOCKET-PEER, SERVER-PORT, CLOSE-SERVER, CREATE-SERVER
            """,
            Lifetime.Caller("The server", "close-server")
        ] =
            Take((state, port) => {
                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                if (ListeningPort(port) is Error invalid) {
                    return invalid;
                }

                var socket = new Socket(SocketType.Dgram, ProtocolType.Udp);

                try {
                    if (OperatingSystem.IsWindows()) {
                        socket.IOControl(UdpConnectionReset, [0, 0, 0, 0], null);
                    }

                    socket.Bind(new IPEndPoint(socket.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, (int)port));
                }
                catch (SocketException exception) {
                    socket.Dispose();
                    return new Error(Errors.NetworkFailure, $"Unable to receive on port {port}: {exception.Message}");
                }

                state.Stack.Push(state.OpenFile(new DatagramFid(new DatagramStream(socket, state.Scheduler, server: true))));

                return Result.Ok;
            }),

        ["read-socket-from", """
            ( server addr u1 -- addr u2 )

            Waits for a datagram to arrive at the server, from CREATE-UDP-SERVER, then stores it in memory at addr and leaves it as a string, cut to u1 characters if it's longer.
            It remembers who sent the datagram, so WRITE-SOCKET on the server answers them, and SOCKET-PEER gives their address:

                8712 CREATE-UDP-SERVER VALUE STATION
                S" 127.0.0.1" 8712 OPEN-UDP-SOCKET VALUE SENSOR
                S" 21.5" SENSOR WRITE-SOCKET
                STATION PAD 80 READ-SOCKET-FROM TYPE  \ 21.5
                STATION SOCKET-PEER DROP TYPE  \ 127.0.0.1
                SENSOR CLOSE-SOCKET  STATION CLOSE-SERVER

            The rest of a datagram longer than u1 is lost, as it is in Gforth and in C's recv.
            An empty datagram carries nothing to read, so it's skipped.
            READ-SOCKET and READ-FILE read from the server the same way, and remember the sender too.
            SET-SOCKET-TIMEOUT sets how long it waits, and then it leaves an empty string if nothing arrives in time.
            It throws exception -269 if server isn't one from CREATE-UDP-SERVER, and -37 if it can't read from it.

            READ-SOCKET-FROM is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-UDP-SERVER, READ-SOCKET, WRITE-SOCKET, SOCKET-PEER, SET-SOCKET-TIMEOUT
            """,
            Waiting.Always
        ] =
            ReadingSocket(fromServer: true),

        ["socket-peer", """
            ( fileid -- addr u n )

            Leaves the address and port n of the computer at the other end of the connection fileid, or for a server from CREATE-UDP-SERVER, of whoever sent the last datagram it read.

                8713 CREATE-SERVER VALUE SERVER
                S" 127.0.0.1" 8713 OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                CALLER SOCKET-PEER . TYPE  \ 8713 127.0.0.1
                ANSWERER SOCKET-PEER DROP TYPE  \ 127.0.0.1
                CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            The address is text, such as 192.168.1.20 or 2001:db8::1, which IP-IN? can check against a range.
            A server listens for IPv4 and IPv6 at once, and an IPv4 address that reaches it is given as IPv4 rather than as ::ffff:192.168.1.20.
            The file id can be a connection from OPEN-SOCKET or ACCEPT-SOCKET, a socket from OPEN-UDP-SOCKET, a server from CREATE-UDP-SERVER, or a layer from OPEN-TEXT over any of them.
            A server from CREATE-UDP-SERVER that hasn't read a datagram yet leaves an empty string and 0.
            It throws exception -269 if fileid isn't one of these.

            SOCKET-PEER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-SOCKET, ACCEPT-SOCKET, READ-SOCKET-FROM, IP-IN?
            """,
            Lifetime.ShortLived("The address")
        ] =
            Take((state, id) => {
                static Error NotSocket() =>
                    new(Errors.InvalidHandle, "Requires a socket from open-socket, accept-socket, open-udp-socket or create-udp-server.");
                    
                EndPoint? peer;

                if (!state.TryGetFile(id, out var file)) {
                    return NotSocket();
                }

                try {
                    switch (file.Beneath) {
                        case DatagramFid datagrams:
                            peer = datagrams.Datagrams.Peer;
                            break;
                        case StreamFid { Connection: { } connection }:
                            peer = connection.Peer;
                            break;
                        default:
                            return NotSocket();
                    }
                }
                catch (Exception exception) when (exception is SocketException or ObjectDisposedException) {
                    return new Error(Errors.FileError, $"Unable to find the other end of the connection: {exception.Message}");
                }

                var text = peer is IPEndPoint { Address: var ip }
                    ? (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString()
                    : "";

                if (PushText(state, text) is Error error) {
                    return error;
                }

                state.Stack.Push(peer is IPEndPoint point ? point.Port : 0);

                return Result.Ok;
            }),

        ["set-socket-timeout", """
            ( u -- )

            Makes READ-SOCKET and READ-SOCKET-FROM leave an empty string when nothing arrives within u milliseconds, rather than waiting for ever, so a lost datagram or a quiet connection doesn't hold the program up.

                8714 CREATE-UDP-SERVER VALUE STATION
                100 SET-SOCKET-TIMEOUT
                STATION PAD 80 READ-SOCKET-FROM NIP .  \ 0
                0 SET-SOCKET-TIMEOUT
                STATION CLOSE-SERVER

            0, the setting at first, waits for ever.
            On a connection from OPEN-SOCKET or ACCEPT-SOCKET, an empty string then means either that nothing arrived in time or that the other end closed the connection.
            The timeout covers READ-SOCKET and READ-SOCKET-FROM only, as in Gforth, so READ-LINE, READ-FILE and EACH-LINE still wait until something arrives, and TIMEOUT-EXECUTE limits them instead.
            It covers them on a connection, a UDP socket or server, a layer from OPEN-TEXT over one of them, and a file id made in Forth that implements TIMED-READER, such as a TLS socket or a WebSocket from the net package, while READ-SOCKET of any other file id waits as READ-FILE does.
            It doesn't limit how long OPEN-SOCKET waits to connect, which SET-CONNECT-TIMEOUT does.
            Each task has its own timeout, which starts at 0, so a task that reads with a timeout sets it itself.
            It counts real time, as waits for the network do under FAKE-CLOCK-EXECUTE.
            Gforth counts microseconds, so a program from Gforth may need its number divided by 1000.

            SET-SOCKET-TIMEOUT is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GET-SOCKET-TIMEOUT, READ-SOCKET, READ-SOCKET-FROM, SET-CONNECT-TIMEOUT, TIMEOUT-EXECUTE
            """
        ] =
            Take((state, milliseconds) => state.Job.SocketTimeout = milliseconds),

        ["get-socket-timeout", """
            ( -- u )

            Leaves how many milliseconds READ-SOCKET and READ-SOCKET-FROM wait for something to arrive, which SET-SOCKET-TIMEOUT sets, or 0 if they wait for ever.

                GET-SOCKET-TIMEOUT .  \ 0
                500 SET-SOCKET-TIMEOUT  GET-SOCKET-TIMEOUT .  \ 500
                0 SET-SOCKET-TIMEOUT

            Each task has its own timeout, which starts at 0.
            READ-SOCKET of a file id made in Forth waits as READ-FILE does, unless the file id implements TIMED-READER, which gets the timeout as READ-WITHIN's limit.
            Gforth counts microseconds, so a program from Gforth may need its number divided by 1000.

            GET-SOCKET-TIMEOUT is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SET-SOCKET-TIMEOUT, TIMED-READER
            """
        ] =
            new(state => {
                state.Stack.Push(state.Job.SocketTimeout);
                return Result.Ok;
            }),

        ["set-connect-timeout", """
            ( u -- )

            Makes OPEN-SOCKET throw exception -292 when it can't connect within u milliseconds, rather than waiting as long as the system does, which can be minutes for a computer that never answers.

                0 CREATE-SERVER VALUE SERVER
                2000 SET-CONNECT-TIMEOUT
                S" localhost" SERVER SERVER-PORT OPEN-SOCKET VALUE CALLER
                0 SET-CONNECT-TIMEOUT
                CALLER CLOSE-SOCKET  SERVER CLOSE-SERVER

            0, the setting at first, sets no limit of its own.
            The limit covers the whole of connecting, from looking up the name to trying each of its addresses, and the net package's OPEN-TLS-SOCKET keeps to it until the TLS handshake is done too.
            Its message names the limit, as in "Unable to connect to localhost on port 80: Timed out after 2000 ms, which SET-CONNECT-TIMEOUT sets.", while a computer that refuses the connection, or a system that gives up first, makes it throw -274.
            Each task has its own limit, which starts at 0, so a task that connects with a limit sets it itself.
            It counts real time, as SET-SOCKET-TIMEOUT does, so it still limits a connect under FAKE-CLOCK-EXECUTE, where the fake clock stands still while the connection is made.
            Other tasks take turns while OPEN-SOCKET waits, so Ctrl+C, TIMEOUT-EXECUTE and KILL can still stop it sooner.
            The net package's HTTP words and OPEN-WEBSOCKET go by HTTP-TIMEOUT instead.

            SET-CONNECT-TIMEOUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GET-CONNECT-TIMEOUT, OPEN-SOCKET, SET-SOCKET-TIMEOUT, TIMEOUT-EXECUTE, HTTP-TIMEOUT
            """
        ] =
            Take((state, milliseconds) => state.Job.ConnectTimeout = milliseconds),

        ["get-connect-timeout", """
            ( -- u )

            Leaves how many milliseconds OPEN-SOCKET can take to connect, which SET-CONNECT-TIMEOUT sets, or 0 if it has no limit of its own.

                GET-CONNECT-TIMEOUT .  \ 0
                2000 SET-CONNECT-TIMEOUT  GET-CONNECT-TIMEOUT .  \ 2000
                0 SET-CONNECT-TIMEOUT

            Each task has its own limit, which starts at 0.
            A word that connects within a limit of its own can put the task's back afterwards, as the net package's OPEN-WEBSOCKET does with HTTP-TIMEOUT:

                : CALL-QUICKLY ( addr u n -- fileid )  GET-CONNECT-TIMEOUT >R  500 SET-CONNECT-TIMEOUT  ['] OPEN-SOCKET CATCH  R> SET-CONNECT-TIMEOUT  THROW ;

            GET-CONNECT-TIMEOUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SET-CONNECT-TIMEOUT, OPEN-SOCKET
            """
        ] =
            new(state => {
                state.Stack.Push(state.Job.ConnectTimeout);
                return Result.Ok;
            }),

        ["read-within", """
            ( addr u1 n fileid -- u2 ior )

            Reads up to u1 characters from the connection fileid into memory at addr, as READ-FILE does, but waits at most n milliseconds for something to arrive.
            The number u2 is how many it read, and it's 0 with an ior of 0 when the other end has closed the connection.
            The ior is -292 if nothing arrived in time, so THROW says "Time limit reached.", and otherwise what READ-FILE leaves:

                0 CREATE-SERVER VALUE SERVER
                S" localhost" SERVER SERVER-PORT OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                PAD 80 100 ANSWERER READ-WITHIN . .  \ -292 0
                S" Hi" CALLER WRITE-SOCKET
                PAD 80 5000 ANSWERER READ-WITHIN THROW  PAD SWAP TYPE  \ Hi
                CALLER CLOSE-SOCKET
                PAD 80 5000 ANSWERER READ-WITHIN . .  \ 0 0
                ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            An n of 0 waits for ever, as SET-SOCKET-TIMEOUT's 0 does.
            It counts real time, as SET-SOCKET-TIMEOUT does, since waits for the network take their real time under FAKE-CLOCK-EXECUTE, and so do the net package's file ids.
            Unlike READ-SOCKET, it tells a quiet connection from a closed one, and it takes its limit from n rather than from SET-SOCKET-TIMEOUT.
            It reads a connection from OPEN-SOCKET or ACCEPT-SOCKET, a UDP socket or server, a layer from OPEN-TEXT over one of them, or a file id made in Forth that implements TIMED-READER, such as a TLS socket or a WebSocket from the net package.
            It leaves ior -269 for any other file id, such as a file on disk, a string from S>FILE or a pipe, which have no limit to wait within.

            READ-WITHIN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TIMED-READER, READ-SOCKET, SET-SOCKET-TIMEOUT, READ-FILE
            """,
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;

                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                var id = stateStack.Pop();
                var timeout = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetFile(id, out var file) || !file.CanWait) {
                    stateStack.Push(
                        0,
                        state.Ior(
                            file is null
                            ? state.Unopened(Errors.InvalidHandle, id)
                            : new Error(Errors.InvalidHandle, $"Requires a value of timed-reader, not {Errors.Fid(id)}.")
                        )
                    );
                    return Result.Ok;
                }

                try {
                    Patient(file, timeout);
                    stateStack.Push(Receive(state, file, address, length, exact: false), 0);
                }
                catch (SocketTimeout) {
                    stateStack.Push(0, Errors.TimeLimit);
                }
                catch (Refusal refusal) {
                    stateStack.Push(0, state.Ior(refusal.Error));
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException or ObjectDisposedException) {
                    stateStack.Push(0, state.Ior(Errors.Unable(-70, $"read {Errors.Fid(id)}", exception)));
                }
                finally {
                    Patient(file, null);
                }

                return Result.Ok;
            }),

        ["timed-reader", """
            ( -- interface )

            An interface for reading within a time limit, with READ-WITHIN as its selector.
            A connection from OPEN-SOCKET or ACCEPT-SOCKET, a UDP socket or server, and a layer from OPEN-TEXT over one of them are values of TIMED-READER, and so is a value of an implementation of it in Forth, which READ-SOCKET then reads within the limit that SET-SOCKET-TIMEOUT sets.

            This one gives what a connection reads in capitals, and passes the limit on to the connection:

                BEGIN-IMPLEMENTATION LOUD
                    READER IMPLEMENTATION
                    TIMED-READER IMPLEMENTATION
                    CLOSER IMPLEMENTATION
                    : READ-WITHIN ( addr u1 n fileid -- u2 ior )
                        {: addr u1 n file :}  addr u1 n file READ-WITHIN  OVER addr SWAP UPPER  addr SWAP MOVE ;
                    : READ-FILE ( addr u1 fileid -- u2 ior )  0 SWAP READ-WITHIN ;
                    : CLOSE-FILE ( fileid -- ior )  CLOSE-FILE ;
                END-IMPLEMENTATION
                0 CREATE-SERVER VALUE SERVER
                S" localhost" SERVER SERVER-PORT OPEN-SOCKET LOUD VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                100 SET-SOCKET-TIMEOUT
                CALLER PAD 80 READ-SOCKET NIP .  \ 0
                0 SET-SOCKET-TIMEOUT
                S" quiet, please" ANSWERER WRITE-SOCKET
                CALLER PAD 80 READ-SOCKET TYPE  \ QUIET, PLEASE
                CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            The method stores up to u1 characters at addr within n milliseconds, or waits for ever when n is 0, and leaves how many it stored, with 0 and an ior of 0 for the end.
            When nothing arrives in time it leaves 0 and ior -292, and keeps anything it has read partway, such as half of a message's header, for the next call, so a read that runs out of time loses nothing.
            A method that reads its connection more than once works out its deadline once, and passes each read the time that's left.
            A file id usually implements READER too, with a READ-FILE that waits for ever, so READ-FILE, READ-LINE and the other words that read files read it as well.
            READ-SOCKET reads with the method while SET-SOCKET-TIMEOUT has set a limit, and gives an empty string for its -292, and with READ-FILE while it hasn't.

            TIMED-READER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-WITHIN, READ-SOCKET, SET-SOCKET-TIMEOUT, READER, IMPLEMENTATION
            """
        ] =
            Interface.TimedReader,
    };

    private const int UdpConnectionReset = unchecked((int)0x9800000C);

    private static Word Serving(bool onServer) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var token = stateStack.Pop();
        var place = stateStack.Pop();

        if (!state.TryGetWord(token, out var visit)) {
            return Errors.Token();
        }

        if (Served(state, place, onServer, out var server) is Error error) {
            return error;
        }

        try {
            while (!server.Closed) {
                if (Accept(state, server.Socket, out var connection) is Error failure) {
                    return failure is { Code: Errors.NetworkFailure } && server.Closed ? Result.Ok : failure;
                }

                stateStack.Push(connection);

                var result = visit.Call(state);
                state.CloseFile(connection);

                if (result is not Ok) {
                    return result;
                }

                if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                    return interrupted;
                }
            }

            return Result.Ok;
        }
        finally {
            if (!onServer) {
                server.Close();
            }
        }
    });

    private static Result Served(State state, long place, bool onServer, out ServerFid server) {
        server = null!;

        if (onServer) {
            return Server(state, place, out server);
        }

        if (Listen(state, place, out var socket) is Error error) {
            return error;
        }

        server = new ServerFid(socket);

        return Result.Ok;
    }

    private static Word HttpServing(bool onServer) => new(state => {
        static Result Visit(State state, Connection connection, Word visit) {
            var job = state.Job;

            try {
                while (true) {
                    if (connection.Next(state, state.Memory[State.RequestLimit], out var request, out var refusal) is Error stopped) {
                        return stopped;
                    }

                    if (refusal != 0) {
                        return connection.Refuse(state, refusal);
                    }

                    if (request is null) {
                        return Result.Ok;
                    }

                    var answered = request.Moved is { } moved
                        ? Answer(state, request, 301, $"Location: {moved}")
                        : request.Target == "*"
                            ? connection.Send(state, request.Answer(200, 0, []))
                            : Run(state, job, request, visit);

                    if (answered is not Ok) {
                        return answered;
                    }

                    if (connection.Broken) {
                        return Result.Ok;
                    }

                    if (request.Closing || !request.KeepAlive) {
                        return connection.Linger(state);
                    }
                }
            }
            finally {
                connection.Close();
            }
        }

        static Result Run(State state, Job job, Request request, Word visit) {
            job.Request = request;

            var depth = OpenScope(job);
            var result = EndScope(state, depth, visit.Call(state));

            job.Request = null;

            if (result is Bye or Error { Code: Errors.Cancelled } or Error { Leaving: not null }) {
                request.Release(state);
                return result;
            }

            if (result is Error error) {
                state.Scheduler.Failed?.Invoke(job, error.Reworded($"{request.Method} {request.Target}"));
            }

            var answered = request.Answered ? Result.Ok : Answer(state, request, result is Error ? 500 : 404);

            request.Release(state);
            state.Stack.Clear();
            state.Floats.Clear();
            job.LogFields.Clear();

            return answered;
        }

        static Result Answer(State state, Request request, int status, params string[] lines) {
            var reason = Encoding.UTF8.GetBytes(Statuses.Reason(status));
            var head = request.Answer(status, reason.Length, [.. lines]);

            request.Answered = true;

            return request.Connection.Send(state, request.Head ? head : [.. head, .. reason]);
        }

        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var token = stateStack.Pop();
        var place = stateStack.Pop();

        if (!state.TryGetWord(token, out var visit)) {
            return Errors.Token();
        }

        if (visit is Forgotten forgotten) {
            return forgotten.Fail();
        }

        if (Served(state, place, onServer, out var server) is Error error) {
            return error;
        }

        var name = visit.Name.Length > 0
            ? visit.Name
            : onServer
                ? "http-serve-on"
                : "http-serve";
        List<long> tasks = [];
        List<(Socket Socket, Task Turning)> turned = [];

        var accepting = new Word(serving => {
            var scheduler = serving.Scheduler;

            void TurnAway(Socket socket) {
                turned.RemoveAll(away => away.Turning.IsCompleted);
                turned.Add((socket, Connection.TurnAway(socket, lingering: turned.Count < Connection.Most)));
            }

            while (true) {
                if (server.Closed) {
                    scheduler.CancelGroup();
                    return Result.Ok;
                }

                using var cancel = new CancellationTokenSource();
                var accept = server.Socket.AcceptAsync(cancel.Token).AsTask();

                if (scheduler.Await(accept, waits: "waits for a connection") is Error stopped) {
                    cancel.Cancel();
                    return stopped;
                }

                if (!accept.IsCompletedSuccessfully) {
                    if (server.Closed) {
                        continue;
                    }

                    return new Error(Errors.NetworkFailure, $"Unable to accept a connection: {accept.Exception?.GetBaseException().Message}");
                }

                if (serving.Interrupted && Interrupt(serving) is not Ok and var interrupted) {
                    accept.Result.Dispose();
                    return interrupted;
                }

                tasks.RemoveAll(task => {
                    if (scheduler.TryGet(task, out var job) && job.Running) {
                        return false;
                    }

                    scheduler.ForgetBlock(task);
                    serving.Memory.TryFree(task);

                    return true;
                });

                var socket = accept.Result;
                socket.NoDelay = true;

                if (tasks.Count >= Connection.Most) {
                    TurnAway(socket);
                    continue;
                }

                if (!serving.Memory.TryAllocate(State.UserSize, out var address)) {
                    socket.Dispose();
                    return Errors.NoBlocks();
                }

                var connection = new Connection(socket);

                scheduler.Name(address, name);
                scheduler.Construct(address);

                if (scheduler.Start(address, new Word(visiting => Visit(visiting, connection, visit))) is Error refused) {
                    scheduler.ForgetBlock(address);
                    serving.Memory.TryFree(address);

                    if (refused.Code != Errors.AllocateFailed) {
                        connection.Close();
                        return refused;
                    }

                    TurnAway(socket);
                    continue;
                }

                tasks.Add(address);
            }
        });

        try {
            return state.Scheduler.Group(accepting);
        }
        finally {
            if (!onServer) {
                server.Close();
            }

            foreach (var task in tasks) {
                if (!state.Scheduler.TryGet(task, out var job) || !job.Running) {
                    state.Scheduler.ForgetBlock(task);
                    state.Memory.TryFree(task);
                }
            }

            foreach (var (socket, _) in turned) {
                socket.Dispose();
            }
        }
    });

    private static Word ReadingSocket(bool fromServer) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        var id = stateStack.Pop();

        if (fromServer && (!state.TryGetFile(id, out var server) || server.Beneath is not DatagramFid { Datagrams.Server: true })) {
            return new Error(Errors.InvalidHandle, "Requires a server from create-udp-server.");
        }

        if (!state.TryGetFile(id, out var file)) {
            return state.Unopened(Errors.FileError, id);
        }

        if (!file.CanRead) {
            return Errors.Unreadable(Errors.FileError, id, file);
        }

        var timeout = state.Job.SocketTimeout;
        var count = 0;

        try {
            var codes = new long[Math.Min(length, 1 << 16)];

            Patient(file, timeout == 0 ? null : timeout);
            count = file.Read(codes);
            codes.AsSpan(0, count).CopyTo(state.Memory.Span(address, count));
        }
        catch (SocketTimeout) {
            count = 0;
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException or ObjectDisposedException) {
            return new Error(Errors.FileError, $"Unable to read from the connection: {exception.Message}");
        }
        finally {
            Patient(file, null);
        }

        stateStack.Push(address, count);

        return Result.Ok;
    });

    private static void Patient(Fid file, long? timeout) {
        switch (file.Beneath) {
            case DatagramFid datagrams:
                datagrams.Datagrams.Timeout = timeout ?? 0;
                break;
            case StreamFid { Connection: { } connection }:
                connection.Timeout = timeout ?? 0;
                break;
            case ForthFid forth:
                forth.Timeout = timeout;
                break;
        }
    }

    private static Result Resolve(State state, string host, string failure, out IPAddress[] found) {
        found = [];

        if (state.Inspecting) {
            return Errors.Inspecting();
        }

        if (host.Length == 0) {
            return new Error(Errors.NetworkFailure, "Unable to look up an empty host name.");
        }

        using var cancel = new CancellationTokenSource();
        var lookup = Dns.GetHostAddressesAsync(host, cancel.Token);

        if (Await(state, lookup, cancel, failure) is Error error) {
            return error;
        }

        if (lookup.Result.Length == 0) {
            return new Error(Errors.NetworkFailure, $"{failure}: The name has no addresses.");
        }

        found = lookup.Result;

        return Result.Ok;
    }

    private static Result Requested(State state, out Request request) {
        request = state.Job.Request!;

        return request is null
            ? new Error(Errors.Unsupported, "Requires a request, so use it in the word that http-serve runs.")
            : Result.Ok;
    }

    private static Result Unanswered(State state, out Request request) =>
        Requested(state, out request) is Error error
            ? error
            : request.Answered
                ? new Error(Errors.Unsupported, "Requires a request that hasn't been answered, but this one has.")
                : Result.Ok;

    private static Result PushOwned(State state, Request request, string key, Func<string> text) {
        if (request.Own(state, key, text, out var address, out var length) is Error error) {
            return error;
        }

        state.Stack.Push(address, length);

        return Result.Ok;
    }

    private static Result Await(State state, Task task, CancellationTokenSource cancel, string failure, string? timedOut = null) {
        if (state.Scheduler.Await(task, waits: "waits for the network") is Error error) {
            cancel.Cancel();
            return error;
        }

        return task.IsCompletedSuccessfully
            ? Result.Ok
            : timedOut is not null && cancel.IsCancellationRequested
                ? new Error(Errors.TimeLimit, $"{failure}: {timedOut}")
                : new Error(Errors.NetworkFailure, $"{failure}: {task.Exception?.GetBaseException().Message ?? "Cancelled."}");
    }

    private static Result Listen(State state, long port, out Socket server) {
        server = null!;

        if (state.Inspecting) {
            return Errors.Inspecting();
        }

        if (ListeningPort(port) is Error invalid) {
            return invalid;
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);

        try {
            socket.Bind(new IPEndPoint(socket.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, (int)port));
            socket.Listen();
        }
        catch (SocketException exception) {
            socket.Dispose();
            return new Error(Errors.NetworkFailure, $"Unable to listen on port {port}: {exception.Message}");
        }

        server = socket;

        return Result.Ok;
    }

    private static Result Accept(State state, Socket server, out long connection) {
        connection = 0;

        using var cancel = new CancellationTokenSource();
        var accept = server.AcceptAsync(cancel.Token).AsTask();

        if (Await(state, accept, cancel, "Unable to accept a connection") is Error error) {
            return error;
        }

        connection = Connected(state, accept.Result);

        return Result.Ok;
    }

    private static long Connected(State state, Socket socket) {
        socket.NoDelay = true;
        return state.OpenFile(new StreamFid(new SocketStream(socket, state.Scheduler)));
    }

    private static Result Server(State state, long id, out ServerFid server) {
        server = null!;

        if (!state.TryGetFile(id, out var file) || file is not ServerFid listener) {
            return new Error(Errors.InvalidHandle, "Requires a server from create-server.");
        }

        server = listener;

        return Result.Ok;
    }

    private static Result Port(long port) =>
        port is >= 1 and <= 65535 ? Result.Ok : Errors.Argument($"Requires a port from 1 to 65535, not {port}.");

    private static Result ListeningPort(long port) =>
        port is >= 0 and <= 65535 ? Result.Ok : Errors.Argument($"Requires a port from 0 to 65535, not {port}.");
}

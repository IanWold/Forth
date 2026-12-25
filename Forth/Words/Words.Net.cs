using System.Net;
using System.Net.Sockets;

namespace Forth;

internal static partial class Words {
    private static readonly Lazy<HttpClient> Web = new(() => new(new SocketsHttpHandler { UseCookies = false, ConnectCallback = Tls.Connect }) { Timeout = Timeout.InfiniteTimeSpan });

    private static WordSet NetWords() => new("Networking", "NET") {
        ["NET", """
            ( -- )

            Replaces the first word list in the search order with the NET word list, which holds the words that talk over a network.
            Use it after ALSO, so the words in FORTH can still be found:

                ALSO NET ORDER
                \ Search order: NET FORTH
                \ Compilation: FORTH

            PREVIOUS takes the NET word list out of the search order again.
            HELP explains the words in it even when it isn't in the search order.

            It throws exception -50 if the search order is empty.

            NET isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-GET, OPEN-SOCKET, SERVE, ALSO, PREVIOUS
            """
        ] =
            new(state => Replace(state, state.WordLists.First(list => list.Name == "NET"))),

        ["HTTP-GET", """
            ( addr1 u1 -- addr2 u2 n )

            Asks the web server at the URL in the string for a page, and leaves the page as a string and the HTTP status, such as 200 when it worked or 404 when there's no such page.

                S" http://localhost:8765/hello" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 Hello, world!

            The examples ask a test server on this computer, which Ian's Forth's tests start on port 8765.
            The URL has to start with http:// or https://.
            It reads the page as UTF-8 text, as READ-FILE does from a file opened without BIN, so use HTTP-SAVE for pictures and other files that aren't text.

            A status of 400 or above isn't an exception, so check it:

                S" http://localhost:8765/missing" HTTP-GET .  DROP FREE THROW  \ 404

            It follows redirects, and HTTP-HEADER adds headers to the request.
            It throws exception -274 if it can't reach the server, -292 if the server doesn't answer within HTTP-TIMEOUT, and -275 if the URL isn't right.
            HTTPS on Linux needs OpenSSL's libssl, which most systems have, and on a system without it, it throws -304 for an https:// URL or a redirect to one.

            HTTP-GET isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-POST, HTTP-HEADER, HTTP-HEADER@, HTTP-SAVE, HTTP-TIMEOUT, FREE
            """,
            Lifetime.Caller("The string", "FREE"),
            Waiting.Always
        ] =
            Http("GET", sending: false),

        ["HTTP-POST", """
            ( addr1 u1 addr2 u2 -- addr3 u3 n )

            Sends the first string to the URL in the second, and leaves the server's answer as a string and the HTTP status.

                S" Ada" S" http://localhost:8765/echo" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 POST Ada

            The test server's /echo page answers with the method and what it was sent.
            The string goes as UTF-8, without a Content-Type unless HTTP-HEADER adds one, which most servers want for JSON:

                S" Content-Type: application/json" HTTP-HEADER
                S\" {\"name\":\"Ada\"}" S" http://localhost:8765/echo" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 200 POST {"name":"Ada"}

            The rest works as it does for HTTP-GET, and a status of 400 or above isn't an exception.
            It throws exception -274 if it can't reach the server, -275 if the URL isn't right, and -304 for HTTPS on a Linux system without libssl, as HTTP-GET explains.

            HTTP-POST isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-GET, HTTP-PUT, HTTP-PATCH, HTTP-REQUEST, HTTP-HEADER, JSON{
            """,
            Lifetime.Caller("The string", "FREE"),
            Waiting.Always
        ] =
            Http("POST", sending: true),

        ["HTTP-PUT", """
            ( addr1 u1 addr2 u2 -- addr3 u3 n )

            Works like HTTP-POST, but sends the first string with the PUT method, which usually asks the server to put it at the URL in the second, in place of what was there.

                S" Ada" S" http://localhost:8765/echo" HTTP-PUT .  2DUP TYPE  DROP FREE THROW  \ 200 PUT Ada

            It leaves the server's answer as a string, and the HTTP status.
            It throws exception -274 if it can't reach the server, -275 if the URL isn't right, and -304 for HTTPS on a Linux system without libssl, as HTTP-GET explains.

            HTTP-PUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-POST, HTTP-PATCH, HTTP-DELETE, HTTP-REQUEST
            """,
            Lifetime.Caller("The string", "FREE"),
            Waiting.Always
        ] =
            Http("PUT", sending: true),

        ["HTTP-PATCH", """
            ( addr1 u1 addr2 u2 -- addr3 u3 n )

            Works like HTTP-POST, but sends the first string with the PATCH method, which usually asks the server to change part of what's at the URL in the second.

                S" Ada" S" http://localhost:8765/echo" HTTP-PATCH .  2DUP TYPE  DROP FREE THROW  \ 200 PATCH Ada

            It leaves the server's answer as a string, and the HTTP status.
            It throws exception -274 if it can't reach the server, -275 if the URL isn't right, and -304 for HTTPS on a Linux system without libssl, as HTTP-GET explains.

            HTTP-PATCH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-POST, HTTP-PUT, HTTP-REQUEST
            """,
            Lifetime.Caller("The string", "FREE"),
            Waiting.Always
        ] =
            Http("PATCH", sending: true),

        ["HTTP-DELETE", """
            ( addr1 u1 -- addr2 u2 n )

            Works like HTTP-GET, but asks the server to delete what's at the URL in the string.

                S" http://localhost:8765/echo" HTTP-DELETE .  2DUP TYPE  DROP FREE THROW  \ 200 DELETE

            It leaves the server's answer as a string, and the HTTP status.
            It throws exception -274 if it can't reach the server, -275 if the URL isn't right, and -304 for HTTPS on a Linux system without libssl, as HTTP-GET explains.

            HTTP-DELETE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-GET, HTTP-PUT, HTTP-REQUEST
            """,
            Lifetime.Caller("The string", "FREE"),
            Waiting.Always
        ] =
            Http("DELETE", sending: false),

        ["HTTP-REQUEST", """
            ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 n )

            Sends the first string to the URL in the second with the HTTP method named in the third, and leaves the server's answer as a string and the HTTP status.
            It's for methods that don't have a word of their own, such as OPTIONS and HEAD:

                S" " S" http://localhost:8765/echo" S" OPTIONS" HTTP-REQUEST .  2DUP TYPE  DROP FREE THROW  \ 200 OPTIONS

            HTTP-GET, HTTP-POST and the others work the same way, so S" PUT" HTTP-REQUEST does what HTTP-PUT does.
            It doesn't send an empty string, except with POST, PUT and PATCH.
            The answer to HEAD is always empty, and HTTP-HEADER@ reads its headers:

                S" " S" http://localhost:8765/hello" S" HEAD" HTTP-REQUEST .  DROP FREE THROW  \ 200
                S" Content-Length" HTTP-HEADER@ TYPE  \ 13

            It throws exception -274 if it can't reach the server, -275 if the URL isn't right or the method has characters other than letters in it, and -304 for HTTPS on a Linux system without libssl, as HTTP-GET explains.

            HTTP-REQUEST isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-GET, HTTP-POST, HTTP-HEADER@
            """,
            Lifetime.Caller("The string", "FREE"),
            Waiting.Always
        ] =
            new(state => {
                if (state.Stack.Count < 6) {
                    return Errors.Underflow(6);
                }

                var methodValid = TryPopRegion(state, out var method, out var methodLength);
                var urlValid = TryPopRegion(state, out var url, out var urlLength);
                var bodyValid = TryPopRegion(state, out var body, out var bodyLength);

                if (!methodValid || !urlValid || !bodyValid) {
                    return Errors.Range();
                }

                var verb = ReadText(state, method, methodLength).ToString();

                return Fetch(state, verb, ReadText(state, url, urlLength).ToString(), state.Memory.Span(body, bodyLength));
            }),

        ["HTTP-SAVE", """
            ( addr1 u1 addr2 u2 -- n )

            Gets the page at the URL in the first string, as HTTP-GET does, and writes it to the file named by the second, byte for byte, then leaves the HTTP status.

                S" http://localhost:8765/hello" S" hello.txt" HTTP-SAVE .  \ 200
                S" hello.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello, world!

            Use it for pictures, archives and other files that aren't text, which HTTP-GET can't keep exactly, and for big files, since it writes them as they arrive.
            It replaces anything that was in the file, and writes what the server sent whatever the status, so check that it's 200 before you use the file.
            HTTP-TIMEOUT limits the whole download, so make it 0 for a file that takes longer than that.
            It throws exception -274 if it can't reach the server, -275 if the URL isn't right, -37 if it can't write the file, and -304 for HTTPS on a Linux system without libssl, as HTTP-GET explains.

            Under FILE-SYSTEM-EXECUTE, it saves the file to that file system instead of the disk, which only works for DISK, MEMORY-SYSTEM, CREATE-ZIP-SYSTEM and CREATE-TAR-SYSTEM.

            HTTP-SAVE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-GET, HTTP-TIMEOUT, SLURP-FILE, BIN
            """,
            Waiting.Always
        ] =
            Regions((state, url, urlLength, file, fileLength) => {
                var address = ReadText(state, url, urlLength).ToString();
                var name = ReadText(state, file, fileLength).ToString();

                using var cancel = Deadline(state);

                if (Send(state, "GET", address, [], cancel, out var response) is Error error) {
                    return error;
                }

                using (response) {
                    Stream stream;

                    try {
                        stream = state.FileSystem.Create(name, FileMode.Create, FileAccess.Write);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                        return new Error(Errors.FileError, $"Unable to write {name}: {exception.Message}");
                    }

                    try {
                        using (stream) {
                            if (Await(state, response.Content.CopyToAsync(stream, cancel.Token), cancel, $"Unable to reach {address}") is Error failure) {
                                return failure;
                            }
                        }
                    }
                    catch (Interruption interruption) {
                        return interruption.Error;
                    }
                    catch (IOException exception) {
                        return new Error(Errors.FileError, $"Unable to write {name}: {exception.Message}");
                    }

                    state.Stack.Push((long)response.StatusCode);

                    return Result.Ok;
                }
            }),

        ["HTTP-HEADER", """
            ( addr u -- )

            Adds the header in the string to the next HTTP request, written as a name, a colon and a value, the way curl -H takes it.

                S" Accept: text/csv" HTTP-HEADER
                S" http://localhost:8765/header/Accept" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 text/csv

            The test server's /header/ pages answer with the value of the header named at the end of the URL.
            Use HTTP-HEADER once for each header, before the request.
            The request uses them all and forgets them, so the one after it has none of them.
            Each task has its own headers, so a header never goes with another task's request.
            FORMAT fills in values, such as a token for an API:

                S" secret" S" Authorization: Bearer %s" FORMAT HTTP-HEADER
                S" http://localhost:8765/header/Authorization" HTTP-GET .  2DUP TYPE  DROP FREE THROW  \ 200 Bearer secret

            Requests say they come from ians-forth in their User-Agent header, unless HTTP-HEADER gives another.
            It throws exception -275 if the string doesn't start with a name and a colon, or has a line break in it.

            HTTP-HEADER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-HEADER@, HTTP-GET, HTTP-POST, FORMAT
            """
        ] =
            Text((state, line) => {
                var colon = line.IndexOf(':');
                var name = colon > 0 ? line[..colon].Trim() : "";
                var value = line[(colon + 1)..].Trim();

                if (name.Length == 0 || !name.All(c => char.IsAsciiLetterOrDigit(c) || "!#$%&'*+-.^_`|~".Contains(c)) || value.AsSpan().ContainsAny('\r', '\n', '\0')) {
                    return new Error(Errors.InvalidRequest, $"Requires a header written as Name: value, not {line}.");
                }

                state.Job.RequestHeaders.Add((name, value));

                return Result.Ok;
            }),

        ["HTTP-HEADER@", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the value of the header with the name in the string, from the server's answer to the last HTTP request, or an empty string if the answer didn't have one.

                S" http://localhost:8765/hello" HTTP-GET 2DROP FREE THROW
                S" Content-Type" HTTP-HEADER@ TYPE  \ text/plain; charset=utf-8

            Upper and lower case are the same in the name.
            When the answer has the header more than once, the values come together, with a comma and a space between them.
            Each task reads the answer to its own last request.

            HTTP-HEADER@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-HEADER, HTTP-GET, HTTP-REQUEST
            """,
            Lifetime.ShortLived()
        ] =
            Text((state, name) => PushText(state, state.Job.ResponseHeaders.GetValueOrDefault(name, ""))),

        ["HTTP-TIMEOUT", """
            ( -- n )

            Leaves how many milliseconds an HTTP request can take before it throws exception -292.
            It's 100000 at first, which is 100 seconds, and it's a VALUE, so TO changes it.
            When it's 0, a request can take as long as it needs.

                200 TO HTTP-TIMEOUT
                S" http://localhost:8765/slow" ' HTTP-GET CATCH .  2DROP  \ -292
                100000 TO HTTP-TIMEOUT

            The test server's /slow page waits two seconds before it answers.
            The time counts from the start of the request to the end of what the server sends, so it includes downloading a file with HTTP-SAVE.
            Ctrl+C stops a request whatever HTTP-TIMEOUT is.

            HTTP-TIMEOUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-GET, HTTP-SAVE, CATCH
            """
        ] =
            new Value(State.HttpTimeout),

        ["OPEN-SOCKET", """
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
            It throws exception -274 if it can't connect, as when nothing listens on the port, and -24 if n isn't from 1 to 65535.

            OPEN-SOCKET is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-SOCKET, CREATE-SERVER, ACCEPT-SOCKET, READ-SOCKET, WRITE-SOCKET, OPEN-TEXT, HTTP-GET
            """,
            Lifetime.Caller("The connection", "CLOSE-SOCKET"),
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

                using var cancel = new CancellationTokenSource();

                if (Await(state, socket.ConnectAsync(host, (int)port, cancel.Token).AsTask(), cancel, $"Unable to connect to {host} on port {port}") is Error error) {
                    socket.Dispose();
                    return error;
                }

                stateStack.Push(Connected(state, socket));

                return Result.Ok;
            }),

        ["CREATE-SERVER", """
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
            Ports below 1024 usually need an administrator.
            In Gforth, a server doesn't listen until LISTEN, so Gforth programs use LISTEN after CREATE-SERVER, which works here too.
            It throws exception -274 if it can't listen, usually because another program already listens on the port, and -24 if n isn't from 1 to 65535.

            CREATE-SERVER is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ACCEPT-SOCKET, CLOSE-SERVER, SERVE, LISTEN, OPEN-SOCKET
            """,
            Lifetime.Caller("The server", "CLOSE-SERVER")
        ] =
            Take((state, port) => {
                if (Listen(state, port, out var server) is Error error) {
                    return error;
                }

                state.Stack.Push(state.OpenFile(new ServerFid(server)));

                return Result.Ok;
            }),

        ["LISTEN", """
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

                server.Listen((int)Math.Clamp(backlog, 1, int.MaxValue));

                return Result.Ok;
            }),

        ["ACCEPT-SOCKET", """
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
            Lifetime.Caller("The connection", "CLOSE-SOCKET"),
            Waiting.Always
        ] =
            Take((state, id) => {
                if (Server(state, id, out var server) is Error error) {
                    return error;
                }

                if (Accept(state, server, out var connection) is Error failure) {
                    return failure;
                }

                state.Stack.Push(connection);

                return Result.Ok;
            }),

        ["CLOSE-SERVER", """
            ( server -- )

            Stops the server listening, so nothing more can connect to it.
            Connections that ACCEPT-SOCKET has already taken stay open.

                8705 CREATE-SERVER CLOSE-SERVER

            It throws exception -269 if server isn't one from CREATE-SERVER.

            CLOSE-SERVER is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-SERVER, CLOSE-SOCKET
            """
        ] =
            Take((state, id) => Server(state, id, out _) is Error error ? error : state.CloseFile(id) ? Result.Ok : Errors.Thrown(-62)),

        ["CLOSE-SOCKET", """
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
                    return state.CloseFile(id) ? Result.Ok : Errors.Thrown(-62);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
            }),

        ["READ-SOCKET", """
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
            The connection comes first, as in Gforth.
            Gforth's READ-SOCKET gives up after a while and leaves an empty string, but this one waits until something arrives or the connection closes.
            The connection can be any file id that reads, such as a string from S>FILE, a layer from OPEN-TEXT or a file id made in Forth, and then it reads what one READ-FILE of it leaves.
            It throws exception -37 if it can't read from the connection.

            READ-SOCKET is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: WRITE-SOCKET, READ-LINE, READ-FILE, OPEN-SOCKET
            """,
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetFile(stateStack.Pop(), out var file) || !file.CanRead) {
                    return new Error(Errors.FileError, "Invalid file.");
                }

                var count = 0;

                try {
                    var codes = new long[Math.Min(length, 1 << 16)];

                    count = file.Read(codes);
                    codes.AsSpan(0, count).CopyTo(state.Memory.Span(address, count));
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or ObjectDisposedException) {
                    return new Error(Errors.FileError, $"Unable to read from the connection: {exception.Message}");
                }

                stateStack.Push(address, count);

                return Result.Ok;
            }),

        ["WRITE-SOCKET", """
            ( addr u fileid -- )

            Sends the string over the connection fileid, as WRITE-FILE THROW does.

                8708 CREATE-SERVER VALUE SERVER
                S" localhost" 8708 OPEN-SOCKET VALUE CALLER
                SERVER ACCEPT-SOCKET VALUE ANSWERER
                S" Hi" CALLER WRITE-SOCKET
                ANSWERER PAD 80 READ-SOCKET TYPE  \ Hi
                CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER

            It sends each character as a byte, as WRITE-FILE does, so put UTF8 OPEN-TEXT over the connection to send UTF-8 text, and it doesn't add a line break, so use WRITE-LINE for a line.
            The connection can also be a file id made in Forth, a value of WRITER, and then it runs the value's WRITE-FILE and FLUSH-FILE.
            It throws exception -37 if it can't send, as when the connection has broken.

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
                    return new Error(Errors.FileError, "Invalid file.");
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

        ["SERVE", """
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
            It throws exception -274 if it can't listen, usually because another program already listens on the port.

            SERVE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-SERVER, ACCEPT-SOCKET, START-TASK, CATCH
            """,
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var token = stateStack.Pop();
                var port = stateStack.Pop();

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                if (Listen(state, port, out var server) is Error error) {
                    return error;
                }

                using (server) {
                    while (true) {
                        if (Accept(state, server, out var connection) is Error failure) {
                            return failure;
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
                }
            }),

        ["HOSTNAME", """
            ( -- addr u )

            Leaves the name of this computer.

                HOSTNAME NIP 0> .  \ -1


            HOSTNAME is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-SERVER, GETENV
            """,
            Lifetime.ShortLived()
        ] =
            new(state => PushText(state, Dns.GetHostName())),
    };

    private static Word Http(string method, bool sending) => new(state => {
        var count = sending ? 4 : 2;
        if (state.Stack.Count < count) {
            return Errors.Underflow(count);
        }

        var urlValid = TryPopRegion(state, out var url, out var urlLength);
        long body = 0;
        var bodyLength = 0;
        var bodyValid = !sending || TryPopRegion(state, out body, out bodyLength);

        if (!urlValid || !bodyValid) {
            return Errors.Range();
        }

        return Fetch(state, method, ReadText(state, url, urlLength).ToString(), state.Memory.Span(body, bodyLength));
    });

    private static Result Fetch(State state, string method, string url, ReadOnlySpan<long> body) {
        using var cancel = Deadline(state);

        if (Send(state, method, url, body, cancel, out var response) is Error error) {
            return error;
        }

        using (response) {
            var read = response.Content.ReadAsByteArrayAsync(cancel.Token);

            if (Await(state, read, cancel, $"Unable to reach {url}") is Error failure) {
                return failure;
            }

            if (Slurp(state, Fid.Of(new MemoryStream(read.Result), binary: false)) is Error tooLong) {
                return tooLong;
            }

            state.Stack.Push((long)response.StatusCode);

            return Result.Ok;
        }
    }

    private static Result Send(State state, string method, string url, ReadOnlySpan<long> body, CancellationTokenSource cancel, out HttpResponseMessage response) {
        var job = state.Job;
        var headers = job.RequestHeaders.ToArray();
        response = null!;

        if (state.Inspecting) {
            return Errors.Inspecting();
        }

        job.RequestHeaders = [];
        job.ResponseHeaders.Clear();

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) {
            return new Error(Errors.InvalidRequest, $"Requires a URL that starts with http:// or https://, not {url}.");
        }

        if (method.Length == 0 || !method.All(char.IsAsciiLetter)) {
            return new Error(Errors.InvalidRequest, $"Requires a method such as GET or POST, not {method}.");
        }

        var verb = method.ToUpperInvariant();
        var request = new HttpRequestMessage(new HttpMethod(verb), uri);

        if (body.Length > 0 || verb is "POST" or "PUT" or "PATCH") {
            request.Content = new ByteArrayContent(ToUtf8(body));
        }

        foreach (var (name, value) in headers) {
            if (!request.Headers.TryAddWithoutValidation(name, value)) {
                request.Content ??= new ByteArrayContent([]);
                request.Content.Headers.TryAddWithoutValidation(name, value);
            }
        }

        if (!request.Headers.Contains("User-Agent")) {
            request.Headers.TryAddWithoutValidation("User-Agent", "ians-forth");
        }

        var send = Web.Value.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel.Token);

        if (Await(state, send, cancel, $"Unable to reach {url}") is Error error) {
            return error;
        }

        response = send.Result;

        foreach (var (name, values) in response.Headers.Concat(response.Content.Headers)) {
            job.ResponseHeaders[name] = string.Join(", ", values);
        }

        return Result.Ok;
    }

    private static CancellationTokenSource Deadline(State state) {
        var cancel = new CancellationTokenSource();
        var timeout = state.Memory[State.HttpTimeout];

        if (timeout > 0) {
            cancel.CancelAfter(TimeSpan.FromMilliseconds(Math.Min(timeout, int.MaxValue)));
        }

        return cancel;
    }

    private static Result Await(State state, Task task, CancellationTokenSource cancel, string failure) {
        if (state.Scheduler.Await(task, waits: "waits for the network") is Error error) {
            cancel.Cancel();
            return error;
        }

        return task.IsCompletedSuccessfully ? Result.Ok
            : task.IsCanceled ? new Error(Errors.TimeLimit, $"{failure}: Timed out after {state.Memory[State.HttpTimeout]} ms, which HTTP-TIMEOUT sets.")
            : task.Exception!.InnerException?.GetBaseException() is TlsUnavailableException missing ? new Error(Errors.TlsUnavailable, $"{failure}: {missing.Message}")
            : new Error(Errors.NetworkFailure, $"{failure}: {task.Exception!.GetBaseException().Message}");
    }

    private static Result Listen(State state, long port, out Socket server) {
        server = null!;

        if (state.Inspecting) {
            return Errors.Inspecting();
        }

        if (Port(port) is Error invalid) {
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

    private static Result Server(State state, long id, out Socket server) {
        server = null!;

        if (!state.TryGetFile(id, out var file) || file is not ServerFid listener) {
            return new Error(Errors.InvalidHandle, "Requires a server from CREATE-SERVER.");
        }

        server = listener.Socket;

        return Result.Ok;
    }

    private static Result Port(long port) =>
        port is >= 1 and <= 65535 ? Result.Ok : Errors.Argument($"Requires a port from 1 to 65535, not {port}.");
}

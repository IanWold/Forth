using System.Net;
using System.Net.Sockets;

namespace Forth;

internal static partial class Words {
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
            Its sockets and servers are built in, and REQUIRE net adds HTTP-GET and the other words that talk to web servers, from the net package that comes with Ian's Forth.

            It throws exception -50 if the search order is empty.

            NET isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTTP-GET, OPEN-SOCKET, SERVE, ALSO, PREVIOUS
            """
        ] =
            new(state => Replace(state, state.WordLists.First(list => list.Name == "NET"))),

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

    private static Result Await(State state, Task task, CancellationTokenSource cancel, string failure) {
        if (state.Scheduler.Await(task, waits: "waits for the network") is Error error) {
            cancel.Cancel();
            return error;
        }

        return task.IsCompletedSuccessfully
            ? Result.Ok
            : new Error(Errors.NetworkFailure, $"{failure}: {task.Exception?.GetBaseException().Message ?? "Cancelled."}");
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

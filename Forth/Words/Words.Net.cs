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

            It closes a server from CREATE-UDP-SERVER too.
            It throws exception -269 if server isn't one from CREATE-SERVER or CREATE-UDP-SERVER.

            CLOSE-SERVER is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-SERVER, CREATE-UDP-SERVER, CLOSE-SOCKET
            """
        ] =
            Take((state, id) =>
                !state.TryGetFile(id, out var file) || file is not (ServerFid or DatagramFid { Datagrams.Server: true })
                ? new Error(Errors.InvalidHandle, "Requires a server from CREATE-SERVER or CREATE-UDP-SERVER.")
                : state.CloseFile(id)
                    ? Result.Ok
                    : Errors.Thrown(-62)
            ),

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
            On a socket from OPEN-UDP-SOCKET or CREATE-UDP-SERVER, it reads one datagram, cut to u1 characters if it's longer.
            The connection comes first, as in Gforth.
            It waits until something arrives or the connection closes, unless SET-SOCKET-TIMEOUT has set a limit, and then it leaves an empty string if nothing arrives in time.
            Gforth's READ-SOCKET has a limit of 2 milliseconds at first, so a program from Gforth that relies on it sets one.
            The connection can be any file id that reads, such as a string from S>FILE, a layer from OPEN-TEXT or a file id made in Forth, and then it reads what one READ-FILE of it leaves.
            It throws exception -37 if it can't read from the connection.

            READ-SOCKET is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: WRITE-SOCKET, READ-SOCKET-FROM, SET-SOCKET-TIMEOUT, READ-LINE, READ-FILE, OPEN-SOCKET
            """,
            Waiting.Always
        ] =
            ReadingSocket(fromServer: false),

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
            On a socket from OPEN-UDP-SOCKET or CREATE-UDP-SERVER, it sends the string as one datagram.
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

            See also: CREATE-SERVER, LOOKUP-HOST, GETENV
            """,
            Lifetime.ShortLived()
        ] =
            new(state => PushText(state, Dns.GetHostName())),

        ["LOOKUP-HOST", """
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

        ["OPEN-UDP-SOCKET", """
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
            Lifetime.Caller("The socket", "CLOSE-SOCKET"),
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

        ["CREATE-UDP-SERVER", """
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
            WRITE-SOCKET throws exception -37 until the server has read a datagram, since there's no one to answer yet.
            It throws exception -274 if it can't receive on the port, usually because another program already uses it, and -24 if n isn't from 1 to 65535.

            CREATE-UDP-SERVER is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-SOCKET-FROM, OPEN-UDP-SOCKET, SOCKET-PEER, CLOSE-SERVER, CREATE-SERVER
            """,
            Lifetime.Caller("The server", "CLOSE-SERVER")
        ] =
            Take((state, port) => {
                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                if (Port(port) is Error invalid) {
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

        ["READ-SOCKET-FROM", """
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

        ["SOCKET-PEER", """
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
                    new(Errors.InvalidHandle, "Requires a socket from OPEN-SOCKET, ACCEPT-SOCKET, OPEN-UDP-SOCKET or CREATE-UDP-SERVER.");
                    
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

        ["SET-SOCKET-TIMEOUT", """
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
            It covers them on a connection, a UDP socket or server, and a layer from OPEN-TEXT over one of them, while READ-SOCKET of any other file id waits as READ-FILE does.
            Each task has its own timeout, which starts at 0, so a task that reads with a timeout sets it itself.
            It counts real time, as waits for the network do under FAKE-CLOCK-EXECUTE.
            Gforth counts microseconds, so a program from Gforth may need its number divided by 1000.

            SET-SOCKET-TIMEOUT is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GET-SOCKET-TIMEOUT, READ-SOCKET, READ-SOCKET-FROM, TIMEOUT-EXECUTE
            """
        ] =
            Take((state, milliseconds) => state.Job.SocketTimeout = milliseconds),

        ["GET-SOCKET-TIMEOUT", """
            ( -- u )

            Leaves how many milliseconds READ-SOCKET and READ-SOCKET-FROM wait for something to arrive, which SET-SOCKET-TIMEOUT sets, or 0 if they wait for ever.

                GET-SOCKET-TIMEOUT .  \ 0
                500 SET-SOCKET-TIMEOUT  GET-SOCKET-TIMEOUT .  \ 500
                0 SET-SOCKET-TIMEOUT

            Each task has its own timeout, which starts at 0.
            Gforth counts microseconds, so a program from Gforth may need its number divided by 1000.

            GET-SOCKET-TIMEOUT is in Gforth's unix/socket.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SET-SOCKET-TIMEOUT
            """
        ] =
            new(state => {
                state.Stack.Push(state.Job.SocketTimeout);
                return Result.Ok;
            }),
    };

    private const int UdpConnectionReset = unchecked((int)0x9800000C);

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
            return new Error(Errors.InvalidHandle, "Requires a server from CREATE-UDP-SERVER.");
        }

        if (!state.TryGetFile(id, out var file) || !file.CanRead) {
            return new Error(Errors.FileError, "Invalid file.");
        }

        var timeout = state.Job.SocketTimeout;
        var count = 0;

        try {
            var codes = new long[Math.Min(length, 1 << 16)];

            Patient(file, timeout);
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
            Patient(file, 0);
        }

        stateStack.Push(address, count);

        return Result.Ok;
    });

    private static void Patient(Fid file, long timeout) {
        switch (file.Beneath) {
            case DatagramFid datagrams:
                datagrams.Datagrams.Timeout = timeout;
                break;
            case StreamFid { Connection: { } connection }:
                connection.Timeout = timeout;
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

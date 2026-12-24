namespace Forth;

internal static partial class Words {
    private static WordSet SerialWords() => new("Serial ports") {
        ["OPEN-SERIAL", """
            ( addr u n -- fileid )

            Opens the serial port named in the string at a speed of n baud, and leaves a file id, fileid, that stands for the port.
            The file words use it like a file: READ-LINE and READ-FILE read what the device at the other end sends, and WRITE-LINE and WRITE-FILE send to it.

            This defines a word that asks a board for its version and prints the answer:

                : VERSION ( -- )
                    S" /dev/ttyACM0" 115200 OPEN-SERIAL {: board :}
                    S" version" board WRITE-LINE THROW
                    PAD 80 board READ-LINE THROW DROP  PAD SWAP TYPE
                    board CLOSE-FILE THROW ;

            Ports have names such as /dev/ttyUSB0 or /dev/ttyACM0 on Linux, /dev/cu.usbmodem101 on macOS, and COM3 on Windows, and EACH-SERIAL-PORT lists them.
            The speed has to match the device's, and 9600 and 115200 are the most common.
            The port carries 8 bits at a time, with no parity, one stop bit and no flow control, which is what most boards expect.
            What goes over it is bytes, one to a character, as on a socket, so the ASCII text that most boards send reads as it is, and UTF8 OPEN-TEXT puts a layer of UTF-8 text over the port for anything beyond ASCII.
            Opening the port restarts many Arduino boards, so they can take a moment to answer.

            While a word waits for the device, other tasks take turns, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
            It throws exception -276 if it can't open the port, as when the port isn't there, another program is using it, or you aren't allowed to use it, and -24 if n is below 1.
            On Linux, you usually need to be in the dialout group to use serial ports.

            OPEN-SERIAL isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth has it in unix/serial.fs, where the speed is a constant such as B115200 rather than the number.

            See also: EACH-SERIAL-PORT, CLOSE-FILE, READ-LINE, WRITE-LINE, READ-SOCKET, OPEN-TEXT
            """,
            Lifetime.Caller("The port", "CLOSE-FILE")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var baud = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (baud is < 1 or > int.MaxValue) {
                    return Errors.Argument($"Requires a speed of at least 1 baud, not {baud}.");
                }

                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                var name = ReadText(state, address, length).ToString();

                try {
                    stateStack.Push(state.OpenFile(new StreamFid(SerialStream.Open(name, (int)baud, state.Scheduler))));
                }
                catch (IOException exception) {
                    return new Error(Errors.SerialFailure, exception.Message);
                }

                return Result.Ok;
            }),

        ["EACH-SERIAL-PORT", """
            ( xt -- )

            Runs the word xt on the name of each serial port the computer has, in order, as a string ( addr u -- ).

            This defines a word that prints them, one to a line:

                : .PORTS ( -- )  [: TYPE CR ;] EACH-SERIAL-PORT ;

            On Linux the names are such as /dev/ttyUSB0 and /dev/ttyACM0, on macOS such as /dev/cu.usbmodem101, and on Windows such as COM3.
            A board that plugs in over USB shows up as a new port, so listing the ports before and after plugging it in finds its name.
            The word can also use what's under the string on the stack, as with EACH-LINE.

            EACH-SERIAL-PORT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-SERIAL, EACH-LINE
            """,
            Lifetime.ShortLived("The name")
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (!state.TryGetWord(state.Stack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                foreach (var name in SerialStream.Names()) {
                    if (PushText(state, name) is not Ok and var failed) {
                        return failed;
                    }

                    if (visit.Call(state) is not Ok and var result) {
                        return result;
                    }
                }

                return Result.Ok;
            }),
    };
}

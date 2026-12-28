To Ian's Forth, a serial port is a file id like any other, so `WRITE-LINE` and `READ-LINE` talk to a board on one as they would to a socket. What's different is that the board is a computer of its own. Many restart when the port opens, and they send when they're ready rather than when you ask, so a program opens the port once, and often reads it in a task of its own. This guide assumes you've read [Learning Forth](Tutorial.md).

## Talking to a board

A microcontroller board, such as an Arduino, usually talks to the computer over a serial port. The words for serial ports are in the `serial` package, which comes with Ian's Forth, so `REQUIRE serial` loads them without fetching anything. `OPEN-SERIAL` opens one at a speed in baud, which has to match the board's, and leaves a number that the file words read and write, as they do a socket. The port carries bytes, as a socket does, so the ASCII lines that most boards send read as they are, and `OPEN-TEXT` reads and writes UTF-8 text through it. Opening the port restarts many Arduino boards, so open it once and keep it in a value:

```forth
REQUIRE serial
0 VALUE BOARD
: ASK ( addr u -- )  BOARD WRITE-LINE THROW  PAD 80 BOARD READ-LINE THROW DROP  PAD SWAP TYPE ;
```

Open the port with `S" /dev/ttyACM0" 115200 OPEN-SERIAL TO BOARD`, and give the board a moment to start. Then `S" led on" ASK` sends a line and prints the line the board answers with. `READ-LINE` understands the line ends that Arduino's `println` sends, and doesn't wait for more after a carriage return, so a board that ends its lines with one is answered at once.

## Finding the port

Ports have names such as `/dev/ttyACM0` on Linux, `/dev/cu.usbmodem101` on macOS and `COM3` on Windows. `:NONAME TYPE CR ; EACH-SERIAL-PORT` prints the names of the ports the computer has, and the board's is the one that appears when you plug it in. On Linux, you usually need to be in the `dialout` group to use them.

## When the port isn't there

`OPEN-SERIAL` throws -276 when it can't open the port, with a message that says why. Most often the board isn't plugged in, or has a different name from the last time, and on Linux a port you aren't allowed to use says `Permission denied` until you're in the `dialout` group:

```forth
: OPEN-BOARD ( addr u -- fileid )  115200 OPEN-SERIAL ;
S" /dev/ttyACM9" ' OPEN-BOARD CATCH .  2DROP  \ -276
```

The message names the port it tried, followed by the system's reason, such as "serial: Unable to open /dev/ttyACM9: No such file or directory." on Linux, and a program that lists the ports there are with it, as `.PORTS` does, tells whoever runs it what to try instead:

```forth
: .PORTS ( -- )  ." Ports: "  [: TYPE SPACE ;] EACH-SERIAL-PORT  CR ;
```

With no board at all, a stand-in that answers as the board would lets you try the program, and lets its tests run on any computer. A serial port is a file id, as a socket is, so a task that serves on a socket can play the board, and `CONNECT` opens the port that the environment variable `BOARD_PORT` names, or a connection to the stand-in when it names none. [A station on a serial port](Interfaces.md#a-station-on-a-serial-port) chooses between a board and a simulation in the same way, for a program with more than one kind of station. This stand-in knows two commands:

```forth
ALSO NET
: BOARD-REPLY ( addr u -- addr2 u2 )
    2DUP S" led on" STR= IF  2DROP S" ok"  EXIT  THEN
    2DUP S" led off" STR= IF  2DROP S" ok"  EXIT  THEN
    S" unknown command: %s" FORMAT ;
: PLAY-BOARD ( fileid -- )
    BEGIN  PAD 80 2 PICK READ-LINE THROW  WHILE  PAD SWAP BOARD-REPLY  2 PICK WRITE-LINE THROW  REPEAT  2DROP ;
0 CREATE-SERVER VALUE PRETEND-PORT
TASK PRETEND-BOARD  PRETEND-BOARD CONSTRUCT
:NONAME ( -- )  PRETEND-PORT ['] PLAY-BOARD SERVE-ON ; PRETEND-BOARD START-TASK
: CONNECT ( -- fileid )
    S" BOARD_PORT" GETENV DUP IF  115200 OPEN-SERIAL  EXIT  THEN
    2DROP  S" localhost" PRETEND-PORT SERVER-PORT OPEN-SOCKET ;
```

`ASK` doesn't change at all, and neither does anything else that talks to `BOARD`:

```forth
CONNECT TO BOARD
S" led on" ASK  \ ok
S" fly" ASK  \ unknown command: fly
BOARD CLOSE-FILE THROW  PRETEND-PORT CLOSE-SERVER  PRETEND-BOARD JOIN
```

A stand-in answers at once and never restarts, so it won't find the mistakes that only a real board shows, such as a speed that doesn't match the board's, which garbles what comes back, or a board that's still starting up when the first command arrives.

## Reading what a board sends

Some boards send lines of their own, such as sensor readings. A task can print them as they arrive while you go on typing at the prompt, because other tasks get a turn while a word waits for the port:

```forth
: SHOW-BOARD ( -- )  BEGIN PAD 80 BOARD READ-LINE THROW WHILE PAD SWAP TYPE CR REPEAT DROP ;
TASK LISTENER  LISTENER CONSTRUCT
```

`' SHOW-BOARD LISTENER START-TASK` starts it. Ctrl+C stops a word that waits for the port, as it does for a socket.

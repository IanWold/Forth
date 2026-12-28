To Ian's Forth, a serial port is a file id like any other, so `WRITE-LINE` and `READ-LINE` talk to a board on one as they would to a socket. What's different is that the board is a computer of its own. Many restart when the port opens, and they send when they're ready rather than when you ask, so a program opens the port once, and often reads it in a task of its own. This guide assumes you've read the [tutorial](Tutorial.md).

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

## Reading what a board sends

Some boards send lines of their own, such as sensor readings. A task can print them as they arrive while you go on typing at the prompt, because other tasks get a turn while a word waits for the port:

```forth
: SHOW-BOARD ( -- )  BEGIN PAD 80 BOARD READ-LINE THROW WHILE PAD SWAP TYPE CR REPEAT DROP ;
TASK LISTENER  LISTENER CONSTRUCT
```

`' SHOW-BOARD LISTENER START-TASK` starts it. Ctrl+C stops a word that waits for the port, as it does for a socket.

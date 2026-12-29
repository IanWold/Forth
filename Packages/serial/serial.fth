\ Serial ports: a computer talks to a microcontroller board, such as an Arduino, over a serial port, which the file words read and write as they do a socket.
\ Exports: OPEN-SERIAL EACH-SERIAL-PORT

PACKAGE SERIAL-PARTS

S" PLATFORM" ENVIRONMENT? DROP  2DUP S" win-" STRING-PREFIX? CONSTANT WINDOWS  S" osx-" STRING-PREFIX? CONSTANT MACOS

4096 CONSTANT ROOM

: BUFFERED ( port -- a )  CELL+ @ 16 + ;

: TRIMMED ( addr u1 -- addr u2 )
    BEGIN  DUP  WHILE
        2DUP 1- CHARS + C@  DUP [CHAR] . =  SWAP BL 1+ < OR
    WHILE  1-  REPEAT  THEN ;

WINDOWS [IF]

    C-LIBRARY serial-windows
    S" kernel32.dll" ADD-LIB
    S" advapi32.dll" ADD-LIB
    C-FUNCTION CREATEFILE CreateFileW ws uint uint 0 uint uint 0 -- n
    STDCALL
    C-FUNCTION GETCOMMSTATE GetCommState n a -- int
    STDCALL
    C-FUNCTION SETCOMMSTATE SetCommState n a -- int
    STDCALL
    C-FUNCTION SETCOMMTIMEOUTS SetCommTimeouts n a -- int
    STDCALL
    C-FUNCTION CLEARCOMMERROR ClearCommError n *uint a -- int
    STDCALL
    C-FUNCTION READFILE ReadFile n a uint *uint 0 -- int
    STDCALL
    C-FUNCTION WRITEFILE WriteFile n b uint *uint 0 -- int
    STDCALL
    C-FUNCTION CLOSEHANDLE CloseHandle n -- int
    STDCALL
    C-FUNCTION FORMATMESSAGE FormatMessageW uint 0 uint uint a uint 0 -- uint
    STDCALL
    C-FUNCTION REGOPENKEYEX RegOpenKeyExW n ws uint uint *n -- int
    STDCALL
    C-FUNCTION REGENUMVALUE RegEnumValueW n uint a a 0 a a a -- int
    STDCALL
    C-FUNCTION REGCLOSEKEY RegCloseKey n -- int
    STDCALL
    END-C-LIBRARY

    : DESCRIBED ( n a -- addr u )
        {: code text :}
        $1200 code 0 text 512 FORMATMESSAGE  2* text SWAP NATIVE>BYTES UTF16>
        DUP 0= IF  2DROP code S" Windows error %d" FORMAT  THEN ;

    : REASON ( n -- addr u )  1024 ['] DESCRIBED NATIVE-ALLOCATE-EXECUTE TRIMMED ;

    : SHUT ( handle -- )  CLOSEHANDLE DROP ;

    : CONFIGURED ( n1 n2 a -- n3 n4 )
        {: baud port settings :}
        28 settings NATIVE-L!
        port settings GETCOMMSTATE 0= IF  0 2 EXIT  THEN
        baud settings 4 + NATIVE-L!  $1011 settings 8 + NATIVE-L!
        8 settings 18 + NATIVE-C!  0 settings 19 + NATIVE-C!  0 settings 20 + NATIVE-C!
        port settings SETCOMMSTATE 0= IF  ERRNO 3 EXIT  THEN
        -1 settings 32 + NATIVE-L!
        port settings 32 + SETCOMMTIMEOUTS 0= IF  ERRNO 4 EXIT  THEN
        0 0 ;

    : OPENED ( addr u -- n )
        2DUP S" \\" STRING-PREFIX? 0= IF  S" \\.\%s" FORMAT  THEN
        $C0000000 0 3 0 CREATEFILE ;

    : RECEIVED ( addr u port -- u2 n true | false )
        {: addr length port :}
        port @  port BUFFERED  length ROOM MIN  READFILE
        0= IF  DROP 0 ERRNO TRUE EXIT  THEN
        DUP 0= IF  DROP FALSE EXIT  THEN
        DUP port BUFFERED addr ROT NATIVE>  0 TRUE ;

    : AWAIT-INPUT ( port -- )
        BEGIN
            DUP @  OVER CELL+ @  CLEARCOMMERROR NIP
            0= IF  DROP EXIT  THEN
            DUP CELL+ @ 4 + NATIVE-L@ 0=
        WHILE
            10 MS
        REPEAT
        DROP ;

    : WRITE-PORT ( addr u port -- ior )
        {: port :}
        BEGIN  DUP  WHILE
            2DUP port @ -ROT DUP WRITEFILE
            0= IF  DROP 2DROP -75 ERRNO REASON S" Unable to write to the serial port: %s." FORMAT IOR$ EXIT  THEN
            DUP 0= IF  10 MS  THEN
            /STRING
        REPEAT
        2DROP 0 ;

    : ENTRY ( n1 n2 a -- n3 )
        {: key index entries :}
        16384 entries 32768 + NATIVE-L!  1024 entries 32776 + NATIVE-L!
        key index entries  entries 32768 +  entries 32772 +  entries 32780 +  entries 32776 +  REGENUMVALUE ;

    : UNPADDED ( addr u1 -- addr u2 )
        BEGIN  DUP  WHILE  2DUP 1- CHARS + C@ 0=  WHILE  1-  REPEAT  THEN ;

    : NAMED ( table a u -- table )
        NATIVE>BYTES ['] UTF16> CATCH IF  2DROP EXIT  THEN
        UNPADDED  0 -ROT 3 PICK TABLE! ;

    : ENUMERATED ( table n a -- table )
        {: table key entries :}
        0 BEGIN
            key OVER entries ENTRY
            DUP 0= OVER 234 = OR
        WHILE
            0= IF
                entries 32772 + NATIVE-L@ 1 3 WITHIN IF
                    table  entries 32780 +  entries 32776 + NATIVE-L@ -2 AND  NAMED DROP
                THEN
            THEN
            1+
        REPEAT
        2DROP table ;

    : GATHER ( table -- table )
        -2147483646 S" HARDWARE\DEVICEMAP\SERIALCOMM" 0 $20019 REGOPENKEYEX  IF  DROP EXIT  THEN
        {: table key :}
        table key 33808 ['] ENUMERATED ['] NATIVE-ALLOCATE-EXECUTE CATCH
        key REGCLOSEKEY DROP  THROW ;

[ELSE]

    C-LIBRARY serial-unix
    C-FUNCTION OPEN-PATH open s int -- int
    C-FUNCTION CLOSE-FD close int -- int
    C-FUNCTION READ-FD read int a u -- n
    C-FUNCTION WRITE-FD write int b u -- n
    C-FUNCTION POLL-FD poll a u int -- int
    BLOCKING
    C-FUNCTION IOCTL ioctl int ulong -- int
    C-FUNCTION TCGETATTR tcgetattr int a -- int
    C-FUNCTION TCSETATTR tcsetattr int int a -- int
    C-FUNCTION CFMAKERAW cfmakeraw a -- void
    C-FUNCTION CFSETSPEED cfsetspeed a u -- int
    C-FUNCTION STRERROR strerror int -- s
    END-C-LIBRARY

    MACOS [IF]
        2 4 OR $20000 OR $1000000 OR CONSTANT OPEN-FLAGS
        16 CONSTANT CONTROL-AT
        $8800 CONSTANT CONTROL-ON
        $30400 CONSTANT CONTROL-OFF
        $2000740D CONSTANT TIOCEXCL
        $2000740E CONSTANT TIOCNXCL
        35 CONSTANT EAGAIN
    [ELSE]
        2 $100 OR $800 OR $80000 OR CONSTANT OPEN-FLAGS
        8 CONSTANT CONTROL-AT
        $880 CONSTANT CONTROL-ON
        $80000040 CONSTANT CONTROL-OFF
        $540C CONSTANT TIOCEXCL
        $540D CONSTANT TIOCNXCL
        11 CONSTANT EAGAIN
    [THEN]
    4 CONSTANT EINTR
    5 CONSTANT EIO

    : REASON ( n -- addr u )  STRERROR TRIMMED ;

    : SHUT ( fd -- )  DUP TIOCNXCL IOCTL DROP  CLOSE-FD DROP ;

    : CONFIGURED ( n1 n2 a -- n3 n4 )
        {: baud port settings :}
        port settings TCGETATTR IF  0 2 EXIT  THEN
        settings CFMAKERAW
        settings CONTROL-AT +  DUP NATIVE-L@  CONTROL-ON OR  CONTROL-OFF INVERT AND  SWAP NATIVE-L!
        settings baud CFSETSPEED IF  ERRNO 3 EXIT  THEN
        port 0 settings TCSETATTR IF  ERRNO 3 EXIT  THEN
        port TIOCEXCL IOCTL DROP  0 0 ;

    : OPENED ( addr u -- n )  OPEN-FLAGS OPEN-PATH ;

    : RECEIVED ( addr u port -- u2 n true | false )
        {: addr length port :}
        port @  port BUFFERED  length ROOM MIN  READ-FD
        DUP 0< 0= IF  DUP port BUFFERED addr ROT NATIVE>  0 TRUE EXIT  THEN
        DROP ERRNO
        DUP EAGAIN = OVER EINTR = OR IF  DROP FALSE EXIT  THEN
        DUP EIO = IF  DROP 0 0  ELSE  0 SWAP  THEN  TRUE ;

    : AWAIT ( port u1 u2 -- )
        {: port at events :}
        port CELL+ @ at +
        port @ OVER NATIVE-L!  events OVER 4 + NATIVE-W!  0 OVER 6 + NATIVE-W!
        1 50 POLL-FD DROP ;

    : AWAIT-INPUT ( port -- )  0 1 AWAIT ;

    : WRITTEN ( addr u port -- n )  @ -ROT DUP WRITE-FD ;

    : ADVANCED ( addr1 u1 port n -- addr2 u2 ior )
        DUP 0> IF  NIP /STRING 0 EXIT  THEN
        0< IF
            ERRNO DUP EAGAIN = OVER EINTR = OR 0= IF  NIP REASON S" Unable to write to the serial port: %s." FORMAT  -75 -ROT IOR$ EXIT  THEN
            DROP
        THEN
        8 4 AWAIT 0 ;

    : WRITE-PORT ( addr u port -- ior )
        {: port :}
        BEGIN  DUP  WHILE
            2DUP ROOM MIN port WRITTEN  port SWAP ADVANCED
            ?DUP IF  NIP NIP EXIT  THEN
        REPEAT
        2DROP 0 ;

    MACOS [IF]

        : ADD-PORT ( table addr u -- table )  0 -ROT 3 PICK TABLE! ;

        : GATHER ( table -- table )  S" /dev/cu.*" ['] ADD-PORT GLOB ;

    [ELSE]

        : DEVICE? ( addr u -- flag )
            2DUP BASENAME S" ttyS" STRING-PREFIX? IF
                2DUP S" %s/device/id" FORMAT FILE-EXISTS? IF  2DROP TRUE EXIT  THEN
                S" %s/device/of_node" FORMAT DIR-EXISTS? EXIT
            THEN
            S" %s/device/tty" FORMAT DIR-EXISTS? ;

        : ADD-TTY ( table addr u -- table )
            2DUP DEVICE?  -ROT BASENAME ROT
            0= IF  2DUP S" /sys/bus/usb-serial/devices/%s" FORMAT DIR-EXISTS? 0= IF  2DROP EXIT  THEN  THEN
            S" /dev/%s" FORMAT  2DUP FILE-EXISTS? IF  0 -ROT 3 PICK TABLE!  ELSE  2DROP  THEN ;

        : GATHER ( table -- table )  S" /sys/class/tty/*" ['] ADD-TTY GLOB ;

    [THEN]

[THEN]

: KEPT ( x -- port )
    ROOM 16 + NATIVE-ALLOCATE ?DUP IF  NIP SWAP SHUT THROW  THEN
    2 CELLS ALLOCATE ?DUP IF  >R DROP NATIVE-FREE DROP SHUT R> THROW  THEN
    TUCK CELL+ !  TUCK ! ;

: OPEN-PORT ( addr u n1 -- port 0 | n2 n3 )
    -ROT OPENED
    DUP 0< IF  2DROP ERRNO 1 EXIT  THEN
    TUCK 256 ['] CONFIGURED NATIVE-ALLOCATE-EXECUTE
    ?DUP IF  ROT SHUT EXIT  THEN
    DROP KEPT 0 ;

: FAILURE ( addr u n1 n2 n3 -- addr2 u2 )
    CASE
        1 OF  NIP REASON S" Unable to open %s: %s." FORMAT  ENDOF
        2 OF  2DROP S" %s isn't a serial port." FORMAT  ENDOF
        3 OF  REASON S" Unable to set %s to %d baud: %s." FORMAT  ENDOF
        4 OF  NIP REASON S" Unable to set up %s: %s." FORMAT  ENDOF
    ENDCASE ;

: READ-PORT ( addr u port -- u2 ior )
    {: addr length port :}
    length 0= IF  0 0 EXIT  THEN
    BEGIN  addr length port RECEIVED 0=  WHILE  port AWAIT-INPUT  REPEAT
    DUP IF  REASON S" Unable to read the serial port: %s." FORMAT  -70 -ROT IOR$  THEN ;

: CLOSE-PORT ( port -- ior )  DUP @ SHUT  DUP CELL+ @ NATIVE-FREE DROP  FREE ;

BEGIN-IMPLEMENTATION SERIAL-PORT
    READER IMPLEMENTATION
    WRITER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u1 port -- u2 ior )  READ-PORT ;
    : WRITE-FILE ( addr u port -- ior )  WRITE-PORT ;
    : FLUSH-FILE ( port -- ior )  DROP 0 ;
    : CLOSE-FILE ( port -- ior )  CLOSE-PORT ;
END-IMPLEMENTATION

: LISTED ( a-addr addr u x -- a-addr )  DROP  2 PICK $+!  S\" \n" 2 PICK $+! ;

: LISTING ( -- fileid )
    TABLE DUP FREE-LATER DROP
    DISK ['] GATHER FILE-SYSTEM-EXECUTE  DUP SORT-KEYS
    1 CELLS ALLOCATE THROW  0 OVER !  DUP FREE-LATER DROP  DUP ['] $FREE EXECUTE-LATER DROP
    SWAP ['] LISTED EACH-KEY  $@ S>FILE ;

PUBLIC

: OPEN-SERIAL ( addr u n -- fileid )
    DUP 1 $80000000 WITHIN 0= IF  -24 OVER S" Requires a speed of at least 1 baud, not %d." FORMAT THROW$  THEN
    >R SAVE-MEM R> {: name length baud :}
    name length baud OPEN-PORT  ?DUP IF  name length baud 4 ROLL 4 ROLL FAILURE  name FREE DROP  -276 -ROT THROW$  THEN
    name FREE DROP  SERIAL-PORT ;
\G Opens the serial port named in the string at a speed of n baud, and leaves a file id, fileid, that stands for the port.
\G The file words use it like a file: READ-LINE and READ-FILE read what the device at the other end sends, and WRITE-LINE and WRITE-FILE send to it.
\G The port is yours, and stays open until you close it with CLOSE-FILE.
\G
\G This defines a word that asks a board for its version and prints the answer:
\G
\G     : VERSION ( -- )
\G         S" /dev/ttyACM0" 115200 OPEN-SERIAL {: board :}
\G         S" version" board WRITE-LINE THROW
\G         PAD 80 board READ-LINE THROW DROP  PAD SWAP TYPE
\G         board CLOSE-FILE THROW ;
\G
\G Ports have names such as /dev/ttyUSB0 or /dev/ttyACM0 on Linux, /dev/cu.usbmodem101 on macOS, and COM3 on Windows, and EACH-SERIAL-PORT lists them.
\G The speed has to match the device's, and 9600 and 115200 are the most common.
\G The port carries 8 bits at a time, with no parity, one stop bit and no flow control, which is what most boards expect.
\G What goes over it is bytes, one to a character, as on a socket, so the ASCII text that most boards send reads as it is, and UTF8 OPEN-TEXT puts a layer of UTF-8 text over the port for anything beyond ASCII.
\G Opening the port restarts many Arduino boards, so they can take a moment to answer.
\G
\G While a word waits for the device, other tasks take turns, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G It throws exception -276 if it can't open the port, as when the port isn't there, another program is using it, or you aren't allowed to use it, and -24 if n is below 1.
\G On Linux, you usually need to be in the dialout group to use serial ports.
\G
\G OPEN-SERIAL is in Gforth's unix/serial.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.
\G There the speed is a constant such as B115200 rather than the number.
\G
\G See also: EACH-SERIAL-PORT, CLOSE-FILE, READ-LINE, WRITE-LINE, READ-SOCKET, OPEN-TEXT

: EACH-SERIAL-PORT ( xt -- )
    ['] LISTING SCOPE-EXECUTE  {: visit ports :}
    ports visit ['] EACH-LINE CATCH  DUP IF  NIP NIP  THEN
    ports CLOSE-FILE DROP  THROW ;
\G Runs the word xt on the name of each serial port the computer has, in order, as a string ( addr u -- ).
\G The name is EACH-SERIAL-PORT's, and lasts until the word finishes, since EACH-SERIAL-PORT uses the same memory for the next name.
\G
\G This defines a word that prints them, one to a line:
\G
\G     : .PORTS ( -- )  [: TYPE CR ;] EACH-SERIAL-PORT ;
\G
\G On Linux the names are such as /dev/ttyUSB0 and /dev/ttyACM0, on macOS such as /dev/cu.usbmodem101, and on Windows such as COM3.
\G A board that plugs in over USB shows up as a new port, so listing the ports before and after plugging it in finds its name.
\G The word can also use what's under the string on the stack, as with EACH-LINE.
\G
\G EACH-SERIAL-PORT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-SERIAL, EACH-LINE

END-PACKAGE

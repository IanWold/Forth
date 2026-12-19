namespace Forth;

public static partial class Words {
    private static WordSet KeyboardWords() => new("Keyboard") {
        ["KEY", """
            ( -- char )

            Waits for a key to be pressed and leaves its character code.
            The character isn't shown on the screen.

                : WAIT-FOR-KEY ( -- )  ." Press any key" KEY DROP ;

            For keys that aren't characters, such as the arrow keys, use EKEY.

            If the input comes from a file or another program, KEY reads the next character from there.
            It throws exception -39 if there isn't one.

            Other tasks take turns while KEY waits.

            See also: KEY?, EKEY, ACCEPT, PAUSE
            """
        ] =
            new(state => state.Scheduler.AwaitKey(state.Input) is Error error ? error
                : state.Input.ReadKey() is int key ? Literal(key)(state)
                : new Error(Errors.EndOfFile, "End of input.")),

        ["KEY?", """
            ( -- flag )

            Tests whether a key has been pressed but not read yet.
            It leaves -1 if one has, so that KEY won't have to wait, or 0 if it hasn't.

            Use it to do something until a key is pressed:

                : WAIT ( -- )  BEGIN KEY? 0= WHILE ." ." 500 MS REPEAT KEY DROP ;

            It gives other tasks a turn before it looks.

            See also: KEY, EKEY?, MS, PAUSE
            """
        ] =
            new(state => {
                if (state.Scheduler.Pause() is Error error) {
                    return error;
                }

                state.Stack.Push(Flag(state.Input.KeyAvailable));
                return Result.Ok;
            }),

        ["ACCEPT", """
            ( addr u1 -- u2 )

            Waits for a line to be typed, and stores it in memory at addr.
            It stores up to u1 characters, ignoring any more, and u2 is the number that it stored.

            This asks for a name, then uses it:

                CREATE NAME 40 ALLOT
                : ASK ( -- )  ." What's your name? " NAME 40 ACCEPT ." Hello, " NAME SWAP TYPE ;

            If the input comes from a file or another program, ACCEPT reads the next line from there.
            It throws exception -39 if there isn't one.

            See also: KEY, REFILL, TYPE
            """
        ] =
            Region((state, address, capacity) => {
                if (state.Input.ReadLine() is not string line) {
                    return new Error(Errors.EndOfFile, "End of input.");
                }

                TryPlace(state, address, capacity, line, out var count);
                state.Stack.Push(count);

                return Result.Ok;
            }),

        ["EKEY?", """
            ( -- flag )

            Tests whether a key has been pressed but not read yet, including keys that aren't characters.
            It leaves -1 if one has, so that EKEY won't have to wait, or 0 if it hasn't.

                : CHECK-KEY ( -- )  EKEY? IF EKEY DROP ." You pressed a key" THEN ;

            It gives other tasks a turn before it looks.

            See also: EKEY, KEY?, PAUSE
            """
        ] =
            new(state => {
                if (state.Scheduler.Pause() is Error error) {
                    return error;
                }

                state.Stack.Push(Flag(state.Input.KeyAvailable));
                return Result.Ok;
            }),

        ["EKEY", """
            ( -- x )

            Waits for a key to be pressed, and leaves a number that stands for it.

            Unlike KEY, it can read keys that aren't characters, such as the arrow keys.
            Use EKEY>CHAR or EKEY>FKEY to find out which key it was:

                : .KEY ( -- )
                  EKEY EKEY>CHAR IF ." You pressed " EMIT EXIT THEN
                  EKEY>FKEY IF K-UP = IF ." You pressed the up arrow" THEN ELSE DROP THEN ;

            If the input comes from a file or another program, EKEY reads the next character from there.
            It throws exception -39 if there isn't one.

            Other tasks take turns while EKEY waits.

            See also: EKEY>CHAR, EKEY>FKEY, EKEY?, KEY
            """
        ] =
            new(state => state.Scheduler.AwaitKey(state.Input) is Error error ? error
                : state.Input.ReadEvent() is long key ? Literal(key)(state)
                : new Error(Errors.EndOfFile, "End of input.")),

        ["EKEY>CHAR", """
            ( x -- x false | char true )

            Tests whether a key that was read by EKEY is a character.
            If it is, it leaves the character and true.
            If it isn't, as with an arrow key, it leaves the same number and false.

                'A' EKEY>CHAR . EMIT  \ -1 A
                K-UP EKEY>CHAR . DROP  \ 0

            See also: EKEY, EKEY>FKEY, EKEY>XCHAR
            """
        ] =
            Require((s, key) => s.Push(key, Flag((key & Input.SpecialKey) == 0))),

        ["EKEY>FKEY", """
            ( x -- u flag )

            Tests whether a key that was read by EKEY is a special one, such as an arrow key.
            If it is, it leaves the number u of the key and true.
            If it isn't, it leaves the same number and false.

            Compare the number with the words that start with K- to find out which key it was:

                K-UP EKEY>FKEY . K-UP = .  \ -1 -1
                'A' EKEY>FKEY . DROP  \ 0

            If Shift, Ctrl or Alt was held down, the number also includes K-SHIFT-MASK, K-CTRL-MASK or K-ALT-MASK.

            See also: EKEY, EKEY>CHAR, K-UP, K-F1, K-SHIFT-MASK
            """
        ] =
            Require((s, key) => s.Push(key, Flag((key & Input.SpecialKey) != 0))),

        ["EKEY>XCHAR", """
            ( x -- xchar true | x false )

            Tests whether a key that was read by EKEY is a character.
            If it is, it leaves the character and true.
            If it isn't, as with an arrow key, it leaves the same number and false.

                'A' EKEY>XCHAR . EMIT  \ -1 A
                K-UP EKEY>XCHAR . DROP  \ 0

            See also: EKEY, EKEY>CHAR, EKEY>FKEY
            """
        ] =
            Require((s, key) => s.Push(key, Flag((key & Input.SpecialKey) == 0))),

        ["K-LEFT", """
            ( -- u )

            Leaves the number that stands for the left arrow key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : LEFT? ( n -- flag )  K-LEFT = ;
                K-LEFT LEFT? .  \ -1

            See also: EKEY, EKEY>FKEY, K-RIGHT, K-HOME
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.LeftArrow),

        ["K-RIGHT", """
            ( -- u )

            Leaves the number that stands for the right arrow key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : RIGHT? ( n -- flag )  K-RIGHT = ;
                K-RIGHT RIGHT? .  \ -1

            See also: EKEY, EKEY>FKEY, K-LEFT, K-END
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.RightArrow),

        ["K-UP", """
            ( -- u )

            Leaves the number that stands for the up arrow key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : UP? ( n -- flag )  K-UP = ;
                K-UP UP? .  \ -1

            See also: EKEY, EKEY>FKEY, K-DOWN, K-PRIOR
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.UpArrow),

        ["K-DOWN", """
            ( -- u )

            Leaves the number that stands for the down arrow key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : DOWN? ( n -- flag )  K-DOWN = ;
                K-DOWN DOWN? .  \ -1

            See also: EKEY, EKEY>FKEY, K-UP, K-NEXT
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.DownArrow),

        ["K-HOME", """
            ( -- u )

            Leaves the number that stands for the Home key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : HOME? ( n -- flag )  K-HOME = ;
                K-HOME HOME? .  \ -1

            See also: EKEY, EKEY>FKEY, K-END, K-LEFT
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.Home),

        ["K-END", """
            ( -- u )

            Leaves the number that stands for the End key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : END? ( n -- flag )  K-END = ;
                K-END END? .  \ -1

            See also: EKEY, EKEY>FKEY, K-HOME, K-RIGHT
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.End),

        ["K-PRIOR", """
            ( -- u )

            Leaves the number that stands for the Page Up key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : PRIOR? ( n -- flag )  K-PRIOR = ;
                K-PRIOR PRIOR? .  \ -1

            See also: EKEY, EKEY>FKEY, K-NEXT, K-UP
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.PageUp),

        ["K-NEXT", """
            ( -- u )

            Leaves the number that stands for the Page Down key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : NEXT? ( n -- flag )  K-NEXT = ;
                K-NEXT NEXT? .  \ -1

            See also: EKEY, EKEY>FKEY, K-PRIOR, K-DOWN
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.PageDown),

        ["K-INSERT", """
            ( -- u )

            Leaves the number that stands for the Insert key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : INSERT? ( n -- flag )  K-INSERT = ;
                K-INSERT INSERT? .  \ -1

            See also: EKEY, EKEY>FKEY, K-DELETE
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.Insert),

        ["K-DELETE", """
            ( -- u )

            Leaves the number that stands for the Delete key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : DELETE? ( n -- flag )  K-DELETE = ;
                K-DELETE DELETE? .  \ -1

            See also: EKEY, EKEY>FKEY, K-INSERT
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.Delete),

        ["K-F1", """
            ( -- u )

            Leaves the number that stands for the F1 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F1? ( n -- flag )  K-F1 = ;
                K-F1 F1? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F2
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F1),

        ["K-F2", """
            ( -- u )

            Leaves the number that stands for the F2 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F2? ( n -- flag )  K-F2 = ;
                K-F2 F2? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F1, K-F3
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F2),

        ["K-F3", """
            ( -- u )

            Leaves the number that stands for the F3 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F3? ( n -- flag )  K-F3 = ;
                K-F3 F3? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F2, K-F4
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F3),

        ["K-F4", """
            ( -- u )

            Leaves the number that stands for the F4 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F4? ( n -- flag )  K-F4 = ;
                K-F4 F4? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F3, K-F5
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F4),

        ["K-F5", """
            ( -- u )

            Leaves the number that stands for the F5 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F5? ( n -- flag )  K-F5 = ;
                K-F5 F5? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F4, K-F6
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F5),

        ["K-F6", """
            ( -- u )

            Leaves the number that stands for the F6 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F6? ( n -- flag )  K-F6 = ;
                K-F6 F6? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F5, K-F7
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F6),

        ["K-F7", """
            ( -- u )

            Leaves the number that stands for the F7 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F7? ( n -- flag )  K-F7 = ;
                K-F7 F7? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F6, K-F8
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F7),

        ["K-F8", """
            ( -- u )

            Leaves the number that stands for the F8 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F8? ( n -- flag )  K-F8 = ;
                K-F8 F8? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F7, K-F9
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F8),

        ["K-F9", """
            ( -- u )

            Leaves the number that stands for the F9 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F9? ( n -- flag )  K-F9 = ;
                K-F9 F9? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F8, K-F10
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F9),

        ["K-F10", """
            ( -- u )

            Leaves the number that stands for the F10 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F10? ( n -- flag )  K-F10 = ;
                K-F10 F10? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F9, K-F11
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F10),

        ["K-F11", """
            ( -- u )

            Leaves the number that stands for the F11 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F11? ( n -- flag )  K-F11 = ;
                K-F11 F11? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F10, K-F12
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F11),

        ["K-F12", """
            ( -- u )

            Leaves the number that stands for the F12 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F12? ( n -- flag )  K-F12 = ;
                K-F12 F12? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F11
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F12),

        ["K-SHIFT-MASK", """
            ( -- u )

            Leaves the bit that's included in the number that EKEY>FKEY leaves, if Shift was held down when the key was pressed.

            Use AND to test whether it's there:

                : SHIFT? ( n -- flag )  K-SHIFT-MASK AND 0<> ;
                K-F1 SHIFT? .  \ 0
                K-F1 K-SHIFT-MASK OR SHIFT? .  \ -1

            See also: EKEY>FKEY, K-CTRL-MASK, K-ALT-MASK, AND
            """
        ] =
            Constant(Input.ShiftMask),

        ["K-CTRL-MASK", """
            ( -- u )

            Leaves the bit that's included in the number that EKEY>FKEY leaves, if Ctrl was held down when the key was pressed.

            Use AND to test whether it's there:

                : CTRL? ( n -- flag )  K-CTRL-MASK AND 0<> ;
                K-F1 CTRL? .  \ 0
                K-F1 K-CTRL-MASK OR CTRL? .  \ -1

            See also: EKEY>FKEY, K-SHIFT-MASK, K-ALT-MASK, AND
            """
        ] =
            Constant(Input.ControlMask),

        ["K-ALT-MASK", """
            ( -- u )

            Leaves the bit that's included in the number that EKEY>FKEY leaves, if Alt was held down when the key was pressed.

            Use AND to test whether it's there:

                : ALT? ( n -- flag )  K-ALT-MASK AND 0<> ;
                K-F1 ALT? .  \ 0
                K-F1 K-ALT-MASK OR ALT? .  \ -1

            See also: EKEY>FKEY, K-SHIFT-MASK, K-CTRL-MASK, AND
            """
        ] =
            Constant(Input.AltMask),
    };
}

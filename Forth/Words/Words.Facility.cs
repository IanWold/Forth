using System.Diagnostics;

namespace Forth;

public static partial class Words {
    private static WordSet FacilityWords() => new("Facility") {
        // Facility
        ["PAGE", """
            ( -- )

            Clears the screen, and moves to the top left corner.

                : START ( -- )  PAGE ." Welcome!" ;

            See also: AT-XY, CR
            """
        ] =
            Write(state => state.Output.Clear()),

        ["AT-XY", """
            ( n1 n2 -- )

            Moves to column n1 and row n2 on the screen, so that the next thing that's printed goes there.
            The top left corner is column 0 and row 0.

                : TITLE ( -- )  PAGE 10 2 AT-XY ." Welcome!" ;

            It throws exception -24 if either number is negative or far too big for a screen.

            See also: PAGE, CR
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var row = state.Stack.Pop();
                var column = state.Stack.Pop();

                if (column is < 0 or > short.MaxValue || row is < 0 or > short.MaxValue) {
                    return Errors.Argument("Requires a position on the screen.");
                }

                state.Output.MoveTo((int)column, (int)row);

                return Result.Ok;
            }),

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
            ( x -- char -1 | x 0 )

            Tests whether a key that was read by EKEY is a character.
            If it is, it leaves the character and -1.
            If it isn't, as with an arrow key, it leaves the same number and 0.

                'A' EKEY>CHAR . EMIT  \ -1 A
                K-UP EKEY>CHAR . DROP  \ 0

            See also: EKEY, EKEY>FKEY, EKEY>XCHAR
            """
        ] =
            Require((s, key) => s.Push(key, Flag((key & Input.SpecialKey) == 0))),

        ["EKEY>FKEY", """
            ( x -- n -1 | x 0 )

            Tests whether a key that was read by EKEY is a special one, such as an arrow key.
            If it is, it leaves the number of the key and -1.
            If it isn't, it leaves the same number and 0.

            Compare the number with the words that start with K- to find out which key it was:

                K-UP EKEY>FKEY . K-UP = .  \ -1 -1
                'A' EKEY>FKEY . DROP  \ 0

            If Shift, Ctrl or Alt was held down, the number also includes K-SHIFT-MASK, K-CTRL-MASK or K-ALT-MASK.

            See also: EKEY, EKEY>CHAR, K-UP, K-F1, K-SHIFT-MASK
            """
        ] =
            Require((s, key) => s.Push(key, Flag((key & Input.SpecialKey) != 0))),

        ["EMIT?", """
            ( -- flag )

            Tests whether a character can be printed right away.

                EMIT? .  \ -1

            It's always true in Ian's Forth.

            See also: EMIT, KEY?
            """
        ] =
            Constant(Flag(true)),

        ["K-LEFT", """
            ( -- n )

            Leaves the number that stands for the left arrow key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : LEFT? ( n -- flag )  K-LEFT = ;
                K-LEFT LEFT? .  \ -1

            See also: EKEY, EKEY>FKEY, K-RIGHT, K-HOME
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.LeftArrow),

        ["K-RIGHT", """
            ( -- n )

            Leaves the number that stands for the right arrow key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : RIGHT? ( n -- flag )  K-RIGHT = ;
                K-RIGHT RIGHT? .  \ -1

            See also: EKEY, EKEY>FKEY, K-LEFT, K-END
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.RightArrow),

        ["K-UP", """
            ( -- n )

            Leaves the number that stands for the up arrow key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : UP? ( n -- flag )  K-UP = ;
                K-UP UP? .  \ -1

            See also: EKEY, EKEY>FKEY, K-DOWN, K-PRIOR
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.UpArrow),

        ["K-DOWN", """
            ( -- n )

            Leaves the number that stands for the down arrow key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : DOWN? ( n -- flag )  K-DOWN = ;
                K-DOWN DOWN? .  \ -1

            See also: EKEY, EKEY>FKEY, K-UP, K-NEXT
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.DownArrow),

        ["K-HOME", """
            ( -- n )

            Leaves the number that stands for the Home key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : HOME? ( n -- flag )  K-HOME = ;
                K-HOME HOME? .  \ -1

            See also: EKEY, EKEY>FKEY, K-END, K-LEFT
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.Home),

        ["K-END", """
            ( -- n )

            Leaves the number that stands for the End key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : END? ( n -- flag )  K-END = ;
                K-END END? .  \ -1

            See also: EKEY, EKEY>FKEY, K-HOME, K-RIGHT
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.End),

        ["K-PRIOR", """
            ( -- n )

            Leaves the number that stands for the Page Up key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : PRIOR? ( n -- flag )  K-PRIOR = ;
                K-PRIOR PRIOR? .  \ -1

            See also: EKEY, EKEY>FKEY, K-NEXT, K-UP
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.PageUp),

        ["K-NEXT", """
            ( -- n )

            Leaves the number that stands for the Page Down key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : NEXT? ( n -- flag )  K-NEXT = ;
                K-NEXT NEXT? .  \ -1

            See also: EKEY, EKEY>FKEY, K-PRIOR, K-DOWN
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.PageDown),

        ["K-INSERT", """
            ( -- n )

            Leaves the number that stands for the Insert key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : INSERT? ( n -- flag )  K-INSERT = ;
                K-INSERT INSERT? .  \ -1

            See also: EKEY, EKEY>FKEY, K-DELETE
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.Insert),

        ["K-DELETE", """
            ( -- n )

            Leaves the number that stands for the Delete key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : DELETE? ( n -- flag )  K-DELETE = ;
                K-DELETE DELETE? .  \ -1

            See also: EKEY, EKEY>FKEY, K-INSERT
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.Delete),

        ["K-F1", """
            ( -- n )

            Leaves the number that stands for the F1 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F1? ( n -- flag )  K-F1 = ;
                K-F1 F1? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F2
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F1),

        ["K-F2", """
            ( -- n )

            Leaves the number that stands for the F2 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F2? ( n -- flag )  K-F2 = ;
                K-F2 F2? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F1, K-F3
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F2),

        ["K-F3", """
            ( -- n )

            Leaves the number that stands for the F3 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F3? ( n -- flag )  K-F3 = ;
                K-F3 F3? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F2, K-F4
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F3),

        ["K-F4", """
            ( -- n )

            Leaves the number that stands for the F4 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F4? ( n -- flag )  K-F4 = ;
                K-F4 F4? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F3, K-F5
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F4),

        ["K-F5", """
            ( -- n )

            Leaves the number that stands for the F5 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F5? ( n -- flag )  K-F5 = ;
                K-F5 F5? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F4, K-F6
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F5),

        ["K-F6", """
            ( -- n )

            Leaves the number that stands for the F6 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F6? ( n -- flag )  K-F6 = ;
                K-F6 F6? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F5, K-F7
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F6),

        ["K-F7", """
            ( -- n )

            Leaves the number that stands for the F7 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F7? ( n -- flag )  K-F7 = ;
                K-F7 F7? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F6, K-F8
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F7),

        ["K-F8", """
            ( -- n )

            Leaves the number that stands for the F8 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F8? ( n -- flag )  K-F8 = ;
                K-F8 F8? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F7, K-F9
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F8),

        ["K-F9", """
            ( -- n )

            Leaves the number that stands for the F9 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F9? ( n -- flag )  K-F9 = ;
                K-F9 F9? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F8, K-F10
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F9),

        ["K-F10", """
            ( -- n )

            Leaves the number that stands for the F10 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F10? ( n -- flag )  K-F10 = ;
                K-F10 F10? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F9, K-F11
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F10),

        ["K-F11", """
            ( -- n )

            Leaves the number that stands for the F11 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F11? ( n -- flag )  K-F11 = ;
                K-F11 F11? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F10, K-F12
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F11),

        ["K-F12", """
            ( -- n )

            Leaves the number that stands for the F12 key.
            Compare it with the number that EKEY>FKEY leaves, to find out whether that key was pressed.

                : F12? ( n -- flag )  K-F12 = ;
                K-F12 F12? .  \ -1

            See also: EKEY, EKEY>FKEY, K-F11
            """
        ] =
            Constant(Input.SpecialKey | (long)ConsoleKey.F12),

        ["K-SHIFT-MASK", """
            ( -- n )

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
            ( -- n )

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
            ( -- n )

            Leaves the bit that's included in the number that EKEY>FKEY leaves, if Alt was held down when the key was pressed.

            Use AND to test whether it's there:

                : ALT? ( n -- flag )  K-ALT-MASK AND 0<> ;
                K-F1 ALT? .  \ 0
                K-F1 K-ALT-MASK OR ALT? .  \ -1

            See also: EKEY>FKEY, K-SHIFT-MASK, K-CTRL-MASK, AND
            """
        ] =
            Constant(Input.AltMask),

        ["MS", """
            ( u -- )

            Waits for at least u milliseconds.
            There are 1000 milliseconds in a second.

                : COUNTDOWN ( -- )  0 3 DO I . 1000 MS -1 +LOOP ;

            Other tasks take turns while MS waits, so 0 MS does the same thing as PAUSE.
            S>DURATION? reads a duration such as 1m30s in milliseconds, ready for MS.

            See also: TIME&DATE, S>DURATION?, KEY?, PAUSE
            """
        ] =
            Take((state, milliseconds) => {
                state.Output.Flush();
                return milliseconds > 0 ? state.Scheduler.Sleep(milliseconds) : state.Scheduler.Pause();
            }),

        ["TIME&DATE", """
            ( -- n1 n2 n3 n4 n5 n6 )

            Leaves the current time and date.
            From the top of the stack down, the numbers are the year, month, day, hour, minute and second.

                : .DATE ( -- )  TIME&DATE . . . 2DROP DROP ;

            The time is the computer's local time.
            NOW leaves the time as Unix time, in UTC, which is easier to store and compare, and TIME>S writes it as text.

            See also: NOW, TIME>DATE, TIME>S, MS
            """
        ] =
            new(state => {
                var now = DateTime.Now;
                state.Stack.Push(now.Second, now.Minute, now.Hour, now.Day, now.Month, now.Year);
                return Result.Ok;
            }),

        ["UTIME", """
            ( -- ud )

            Leaves the number of microseconds since the start of 1970, as a double-cell number.
            There are a million microseconds in a second.

                : SECONDS ( -- n )  UTIME 1000000 UM/MOD NIP ;

            The number fits in one cell, so UTIME DROP leaves it as an ordinary number.
            Subtract one time from another to find out how long something took.

            UTIME isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COUNTER, NOW, TIME&DATE, MS
            """
        ] =
            new(state => {
                state.Stack.Push((DateTime.UtcNow - DateTime.UnixEpoch).Ticks / 10, 0);
                return Result.Ok;
            }),

        ["COUNTER", """
            ( -- n )

            Leaves the number of milliseconds since some time in the past, for measuring how long something takes.
            There are 1000 milliseconds in a second.

                : BENCHMARK ( -- )  COUNTER  1000000 0 DO LOOP  TIMER ." ms" ;

            The count never goes backwards, even if the computer's clock is changed, so it's better than UTIME for timing.

            COUNTER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TIMER, UTIME, MS
            """
        ] =
            new(state => {
                state.Stack.Push(Stopwatch.GetTimestamp() / (Stopwatch.Frequency / 1000));
                return Result.Ok;
            }),

        ["TIMER", """
            ( n -- )

            Prints how many milliseconds have gone by since COUNTER left n.

                : BENCHMARK ( -- )  COUNTER  1000000 0 DO LOOP  TIMER ." ms" ;

            TIMER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COUNTER, UTIME, .
            """
        ] =
            Take((state, start) => PrintNumber(state, Stopwatch.GetTimestamp() / (Stopwatch.Frequency / 1000) - start, unsigned: false)),

        // Structures
        ["BEGIN-STRUCTURE", """
            ( "name" -- addr 0 )

            Starts to define a structure, which is a group of values that are kept together in memory.

            Each value is called a field, and has a name.
            Using the structure's own name leaves its size, so that you can reserve memory for it:

                BEGIN-STRUCTURE POINT
                  FIELD: POINT.X
                  FIELD: POINT.Y
                END-STRUCTURE
                CREATE START POINT ALLOT
                3 START POINT.X !
                4 START POINT.Y !
                START POINT.X @ START POINT.Y @ + .  \ 7

            The items that it leaves are for END-STRUCTURE.

            See also: END-STRUCTURE, FIELD:, +FIELD, ALLOT, ALLOCATE
            """
        ] =
            Defining((state, name) => {
                var address = state.Memory.Here;

                state.Memory.Add(0);
                state.Define(
                    name,
                    new Word(s => {
                        s.Stack.Push(s.Memory[address]);
                        return Result.Ok;
                    }) {
                        Source = $"BEGIN-STRUCTURE {name}",
                        Effect = Effect.Push
                    }
                );

                state.Stack.Push(address, 0);
            }),

        ["END-STRUCTURE", """
            ( addr n -- )

            Finishes defining a structure that was started with BEGIN-STRUCTURE.

                BEGIN-STRUCTURE POINT
                  FIELD: POINT.X
                  FIELD: POINT.Y
                END-STRUCTURE
                POINT .  \ 2

            See also: BEGIN-STRUCTURE, FIELD:
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var size = state.Stack.Pop();
                var address = state.Stack.Pop();

                if (!state.Memory.Contains(address)) {
                    return Errors.Address();
                }

                state.Memory[address] = size;
                return Result.Ok;
            }),

        ["+FIELD", """
            ( n1 n2 "name" -- n3 )

            Adds a field of any size to the structure that's being defined.
            The number n1 is the size of the structure so far, and comes from the word before.
            The number n2 is the size of the field, and n3 is the new size of the structure.

            Use it for a field that's bigger than a single number:

                BEGIN-STRUCTURE PERSON
                  20 CHARS +FIELD PERSON.NAME
                  FIELD: PERSON.AGE
                END-STRUCTURE
                PERSON .  \ 21

            See also: BEGIN-STRUCTURE, FIELD:, CFIELD:
            """
        ] =
            Defining((state, name) => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var size = state.Stack.Pop();
                return Field(state, name, size);
            }),

        ["FIELD:", """
            ( n1 "name" -- n2 )

            Adds a field to the structure that's being defined, with room for a number.
            The field's name changes the address of a structure into the address of the field, so use ! to store a number in it and @ to read it.

                BEGIN-STRUCTURE POINT
                  FIELD: POINT.X
                  FIELD: POINT.Y
                END-STRUCTURE
                CREATE START POINT ALLOT
                4 START POINT.Y !
                START POINT.Y @ .  \ 4

            The number n1 is the size of the structure so far, and n2 is its new size.

            See also: BEGIN-STRUCTURE, +FIELD, CFIELD:, FFIELD:
            """
        ] =
            Defining((state, name) => Field(state, name, 1)),

        ["CFIELD:", """
            ( n1 "name" -- n2 )

            Adds a field to the structure that's being defined, with room for a character.
            The field's name changes the address of a structure into the address of the field, so use C! to store a character in it and C@ to read it.

                BEGIN-STRUCTURE GRADE
                  FIELD: GRADE.STUDENT
                  CFIELD: GRADE.LETTER
                END-STRUCTURE
                CREATE ADA GRADE ALLOT
                'A' ADA GRADE.LETTER C!
                ADA GRADE.LETTER C@ EMIT  \ A

            The number n1 is the size of the structure so far, and n2 is its new size.

            See also: BEGIN-STRUCTURE, FIELD:, +FIELD
            """
        ] =
            Defining((state, name) => Field(state, name, 1)),

        ["FFIELD:", """
            ( n1 "name" -- n2 )

            Adds a field to the structure that's being defined, with room for a floating-point number.
            The field's name changes the address of a structure into the address of the field, so use F! to store a number in it and F@ to read it.

                BEGIN-STRUCTURE PRODUCT
                  FIELD: PRODUCT.CODE
                  FFIELD: PRODUCT.PRICE
                END-STRUCTURE
                CREATE TEA PRODUCT ALLOT
                9.5e TEA PRODUCT.PRICE F!
                TEA PRODUCT.PRICE F@ F.  \ 9.5

            The number n1 is the size of the structure so far, and n2 is its new size.

            See also: BEGIN-STRUCTURE, SFFIELD:, DFFIELD:, FIELD:
            """
        ] =
            Defining((state, name) => Field(state, name, 1)),

        ["SFFIELD:", """
            ( n1 "name" -- n2 )

            Adds a field to the structure that's being defined, with room for a 32-bit floating-point number.
            The field's name changes the address of a structure into the address of the field, so use SF! to store a number in it and SF@ to read it.

                BEGIN-STRUCTURE PRODUCT
                  FIELD: PRODUCT.CODE
                  SFFIELD: PRODUCT.PRICE
                END-STRUCTURE
                CREATE TEA PRODUCT ALLOT
                9.5e TEA PRODUCT.PRICE SF!
                TEA PRODUCT.PRICE SF@ F.  \ 9.5

            The number n1 is the size of the structure so far, and n2 is its new size.

            See also: BEGIN-STRUCTURE, FFIELD:, DFFIELD:, FIELD:
            """
        ] =
            Defining((state, name) => Field(state, name, 1)),

        ["DFFIELD:", """
            ( n1 "name" -- n2 )

            Adds a field to the structure that's being defined, with room for a 64-bit floating-point number.
            The field's name changes the address of a structure into the address of the field, so use DF! to store a number in it and DF@ to read it.

                BEGIN-STRUCTURE PRODUCT
                  FIELD: PRODUCT.CODE
                  DFFIELD: PRODUCT.PRICE
                END-STRUCTURE
                CREATE TEA PRODUCT ALLOT
                9.5e TEA PRODUCT.PRICE DF!
                TEA PRODUCT.PRICE DF@ F.  \ 9.5

            The number n1 is the size of the structure so far, and n2 is its new size.

            See also: BEGIN-STRUCTURE, FFIELD:, SFFIELD:, FIELD:
            """
        ] =
            Defining((state, name) => Field(state, name, 1)),
    };

    private static Result Field(State state, string name, long size) {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        var offset = state.Stack.Pop();
        state.Define(
            name,
            new Word(s => {
                if (s.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                s.Stack.Push(s.Stack.Pop() + offset);
                return Result.Ok;
            }) {
                Source = $"{offset} {size} +FIELD {name}",
                Effect = new(1, 1)
            }
        );

        state.Stack.Push(offset + size);
        
        return Result.Ok;
    }
}

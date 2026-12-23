namespace Forth;

internal static partial class Words {
    private static WordSet StructureWords() => new("Structures") {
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

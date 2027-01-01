namespace Forth;

internal static partial class Words {
    private static WordSet SqlWords() => new("Databases", "sql") {
        ["sql", """
            ( -- )

            Replaces the first word list in the search order with the SQL word list, which holds the words that use databases.
            Use it after ALSO, so the words in FORTH can still be found:

                ALSO SQL ORDER
                \ Search order: sql forth
                \ Compilation: forth

            PREVIOUS takes the SQL word list out of the search order again.
            HELP explains the words in it even when it isn't in the search order.
            Its words work with any driver, and REQUIRE sqlite adds the driver for SQLite, from the sqlite package that comes with Ian's Forth.

            It throws exception -50 if the search order is empty.

            SQL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DB, EXEC-SQL, PREPARE, OPEN-SQLITE, ALSO, PREVIOUS
            """
        ] =
            new(state => Replace(state, state.WordLists.First(list => list.Name == "sql"))),

        ["database", """
            ( -- interface )

            An interface for a connection to a database, with EXEC-SQL, PREPARE, CLOSE-DB, LAST-ROWID and CHANGES as its selectors, as Go's database/sql has a driver's connection.
            OPEN-DB leaves a value of it that the driver made, so the words that take one work the same whatever the driver:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                WEATHER DATABASE IMPLEMENTS? .  \ -1
                WEATHER CLOSE-DB

            A driver is a package that implements DATABASE for its connections and STATEMENT for its statements, and registers the word that opens a connection with SQL-DRIVER.
            Each method gets the implementation's item in place of the value, as any method does.
            The PREPARE method leaves a value of STATEMENT, and the CLOSE-DB method closes the connection after finalizing the statements that FINALIZE hasn't, after which CLOSE-DB gives back the value.
            A method that fails throws exception -309 with the database's own message, as the sqlite driver does.
            The Databases guide writes a small driver.

            DATABASE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STATEMENT, OPEN-DB, SQL-DRIVER, EXEC-SQL, PREPARE, CLOSE-DB, IMPLEMENTATION
            """
        ] =
            Interface.Database,

        ["statement", """
            ( -- interface )

            An interface for a statement that a database has prepared, with STEP, RESET-SQL, FINALIZE, the words that bind its parameters and the words that read its columns as its selectors.
            PREPARE leaves a value of it that the driver made:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 12.5" WEATHER PREPARE VALUE LATEST
                LATEST STATEMENT IMPLEMENTS? .  \ -1
                LATEST FINALIZE  WEATHER CLOSE-DB

            A driver's methods count parameters from 1 and columns from 0, as SQLite does, and throw exception -24 for a parameter or a column that the statement doesn't have.
            The COLUMN$@ method's string lasts until the next STEP, RESET-SQL or FINALIZE of the statement, so a program can read several columns of a row before it uses them.
            The COLUMN-TYPE method leaves SQL-INTEGER, SQL-FLOAT, SQL-TEXT, SQL-BLOB or SQL-NULL.
            FINALIZE gives back the value once its method has run.

            STATEMENT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DATABASE, PREPARE, STEP, BIND, COLUMN@, EACH-RESULT
            """
        ] =
            Interface.Statement,

        ["open-db", """
            ( addr1 u1 addr2 u2 -- db )

            Opens the database that the second string names, with the driver that the first string names, and leaves db, which stands for the connection to it, as Go's sql.Open does.
            The other words in the SQL word list then work the same whatever the driver:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" CREATE TABLE readings (station TEXT, celsius REAL)" WEATHER EXEC-SQL
                S" INSERT INTO readings VALUES ('Hilltop', 12.5)" WEATHER EXEC-SQL
                WEATHER CHANGES .  \ 1
                WEATHER CLOSE-DB

            What the second string means is up to the driver, as a data source name is in Go.
            The sqlite driver, which REQUIRE sqlite adds, takes the name of a file, which it makes if it isn't there, or :memory: for a database in memory that goes when it's closed, and OPEN-SQLITE says more.
            A driver is a word that SQL-DRIVER registered under the name, as the sqlite package registers OPEN-SQLITE under sqlite.

            It throws exception -310 if no driver has that name, and -269 if the driver doesn't leave a value of DATABASE.
            A driver that can't open the database throws, as the sqlite driver throws -309 with SQLite's message.

            OPEN-DB isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-DB, OPEN-DB-EXECUTE, SQL-DRIVER, EXEC-SQL, PREPARE, OPEN-SQLITE
            """,
            Lifetime.Caller("The database", "close-db")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                var length = stateStack.Pop();
                var address = stateStack.Pop();

                if (!TryPopRegion(state, out var named, out var size) || !state.Memory.Contains(address, length)) {
                    return Errors.Range();
                }

                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                var name = ReadText(state, named, size).ToString();

                if (!state.Drivers.TryGetValue(name, out var xt)) {
                    return new Error(
                        Errors.UnknownDriver,
                        FirstParty.IsPackage(name)
                            ? $"No database driver is named {name}, so require {name} first."
                            : $"No database driver is named {name}, so require the package that has it."
                    );
                }

                if (!state.TryGetWord(xt, out var driver)) {
                    return Errors.Token();
                }

                stateStack.Push(address, length);

                if (driver.CallHeld(state) is not Ok and var failed) {
                    return failed;
                }

                return Valued(state, Interface.Database, $"Requires the {name} driver to leave a value of database.");
            }),

        ["open-db-execute", """
            ( i*x addr1 u1 addr2 u2 xt -- j*x )

            Opens a database with a driver, as OPEN-DB does, runs the word with the execution token xt with the database on top of the stack, and closes the database with CLOSE-DB when xt ends, whether it returns or throws.
            The word takes ( i*x db -- j*x ).

                REQUIRE sqlite
                : FIRST-STATION ( db -- )
                    {: db :}  S" CREATE TABLE stations (name TEXT)" db EXEC-SQL
                    S" INSERT INTO stations VALUES ('Hilltop')" db EXEC-SQL  db LAST-ROWID . ;
                S" sqlite" S" :memory:" ' FIRST-STATION OPEN-DB-EXECUTE  \ 1

            It throws whatever OPEN-DB throws if it can't open the database.
            It closes the database as EXECUTE-LATER would in a SCOPE-EXECUTE, so a close that fails is reported as SCOPE-EXECUTE reports any release.

            OPEN-DB-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DB, CLOSE-DB, PREPARE-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("database", "closed")
        ] =
            Scoped("open-db", Closing("open-db-execute", "close-db"), ior: false),

        ["sql-driver", """
            ( addr u xt -- )

            Registers the word with the execution token xt as the driver named in the string, for OPEN-DB, as Go's sql.Register does.
            The word takes ( addr2 u2 -- db ), and opens the database that OPEN-DB's second string names:

                REQUIRE sqlite
                S" lite" ' OPEN-SQLITE SQL-DRIVER
                S" lite" S" :memory:" OPEN-DB VALUE SCRATCH
                SCRATCH DATABASE IMPLEMENTS? .  \ -1
                SCRATCH CLOSE-DB

            A driver's package registers its driver as it loads, as the sqlite package registers OPEN-SQLITE under sqlite, so REQUIRE is all a program needs.
            Upper and lower case differ in the name, as they do in Go.
            A name that's registered already gets the new driver, so loading a driver again at the prompt works.
            Each interpreter keeps its own drivers.

            It throws exception -256 if xt isn't a valid execution token, and -305 if MARKER has forgotten the word.

            SQL-DRIVER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DB, DATABASE, STATEMENT
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var xt = stateStack.Pop();

                if (!state.TryGetWord(xt, out var driver)) {
                    return Errors.Token();
                }

                if (driver is Forgotten forgotten) {
                    return forgotten.Fail();
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                state.Drivers[ReadText(state, address, length).ToString()] = xt;

                return Result.Ok;
            }),

        ["exec-sql", """
            ( addr u db -- )

            Runs the SQL statements in the string on the database db, one after another.
            It's for statements that leave no rows, such as CREATE TABLE and INSERT:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" CREATE TABLE readings (station TEXT, celsius REAL); INSERT INTO readings VALUES ('Hilltop', 12.5)" WEATHER EXEC-SQL
                WEATHER LAST-ROWID .  \ 1
                WEATHER CLOSE-DB

            Semicolons separate the statements, and any rows that one leaves are skipped, so use PREPARE and STEP to read rows.
            EXEC-SQL takes no parameters, so use PREPARE and BIND for a value that comes from outside the program, rather than putting it in the SQL with FORMAT, where it could change what the SQL does.
            Transactions are SQL too, so BEGIN and COMMIT make the changes between them happen together or not at all.

            It's the selector of DATABASE, so it runs SQL with any driver.
            It stops at the first statement that fails, and throws exception -309 with the database's message, as in no such table: rainfall, and the statements before it stay done.

            EXEC-SQL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PREPARE, OPEN-DB, LAST-ROWID, CHANGES
            """,
            Waiting.Always
        ] =
            Selected(Interface.Database, "exec-sql"),

        ["prepare", """
            ( addr u db -- stmt )

            Prepares the SQL statement in the string for the database db, and leaves stmt, which runs it.
            STEP runs it until it has a row, and the column words read the row:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 'Hilltop', 12.5" WEATHER PREPARE VALUE LATEST
                LATEST STEP .  \ -1
                0 LATEST COLUMN$@ TYPE SPACE  1 LATEST COLUMNF@ F.  \ Hilltop 12.5
                LATEST FINALIZE  WEATHER CLOSE-DB

            A ? in the SQL is a parameter, which BIND and the other binding words give a value, counting from 1:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT ? * 2" WEATHER PREPARE VALUE DOUBLED
                21 1 DOUBLED BIND  DOUBLED STEP DROP  0 DOUBLED COLUMN@ .  \ 42
                DOUBLED FINALIZE  WEATHER CLOSE-DB

            Use a parameter for anything that comes from outside the program, since a value that FORMAT puts in the SQL could change what the SQL does.
            A statement prepared once can run again and again with RESET-SQL and new values, which saves preparing it each time.

            The string holds one statement, and EXEC-SQL runs several.
            It's the selector of DATABASE, so it prepares a statement with any driver.
            It throws exception -309 with the database's message if the SQL is wrong, as in near "SELEC": syntax error at index 0, or if the string holds no statement or more than one, and -269 if the driver doesn't leave a value of STATEMENT.

            PREPARE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STEP, BIND, FINALIZE, PREPARE-EXECUTE, EACH-RESULT, EXEC-SQL
            """,
            Lifetime.Caller("The statement", "finalize"),
            Waiting.Always
        ] =
            new(state => SelectorOf(Interface.Database, "prepare").Action(state) is not Ok and var failed
                ? failed
                : Valued(state, Interface.Statement, "Requires the driver's prepare to leave a value of statement.")
            ),

        ["prepare-execute", """
            ( i*x addr u db xt -- j*x )

            Prepares a statement, as PREPARE does, runs the word with the execution token xt with the statement on top of the stack, and finalizes the statement with FINALIZE when xt ends, whether it returns or throws.
            The word takes ( i*x stmt -- j*x ).

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                : .ANSWER ( stmt -- )  DUP STEP DROP  0 SWAP COLUMN@ . ;
                S" SELECT 6 * 7" WEATHER ' .ANSWER PREPARE-EXECUTE  \ 42
                WEATHER CLOSE-DB

            It throws whatever PREPARE throws if it can't prepare the statement.
            It finalizes the statement as EXECUTE-LATER would in a SCOPE-EXECUTE, so one that fails is reported as SCOPE-EXECUTE reports any release.

            PREPARE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PREPARE, FINALIZE, EACH-RESULT, OPEN-DB-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("statement", "finalized")
        ] =
            Scoped("prepare", Closing("prepare-execute", "finalize"), ior: false),

        ["close-db", """
            ( db -- )

            Closes the connection to the database db, finalizing first any of its statements that FINALIZE hasn't, and gives back db.

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 12.5" WEATHER PREPARE VALUE LATEST
                WEATHER CLOSE-DB
                LATEST ' STEP CATCH . DROP  \ -269

            A statement or a database used after it's closed throws exception -269.
            A transaction that COMMIT hasn't ended is rolled back.

            It's the selector of DATABASE, so it closes a connection with any driver, and gives back the value once its method has run, so don't FREE it afterwards.

            CLOSE-DB isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DB, OPEN-DB-EXECUTE, FINALIZE
            """
        ] =
            Freeing(Interface.Database, "close-db"),

        ["last-rowid", """
            ( db -- n )

            Leaves the id of the row that the last INSERT on the database db added, which in SQLite is the rowid, the INTEGER PRIMARY KEY of a table that has one:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" CREATE TABLE stations (id INTEGER PRIMARY KEY, name TEXT)" WEATHER EXEC-SQL
                S" INSERT INTO stations (name) VALUES ('Hilltop'), ('Harbor')" WEATHER EXEC-SQL
                WEATHER LAST-ROWID .  \ 2
                WEATHER CLOSE-DB

            It's 0 before the first INSERT.

            It's the selector of DATABASE, so it works with any driver that has ids for its rows.

            LAST-ROWID isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CHANGES, EXEC-SQL, STEP
            """
        ] =
            Selected(Interface.Database, "last-rowid"),

        ["changes", """
            ( db -- n )

            Leaves how many rows the last INSERT, UPDATE or DELETE on the database db changed:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" CREATE TABLE readings (station TEXT, celsius REAL)" WEATHER EXEC-SQL
                S" INSERT INTO readings VALUES ('Hilltop', 12.5), ('Harbor', 9.0), ('Hilltop', 11.0)" WEATHER EXEC-SQL
                S" DELETE FROM readings WHERE station = 'Hilltop'" WEATHER EXEC-SQL
                WEATHER CHANGES .  \ 2
                WEATHER CLOSE-DB

            It's the selector of DATABASE, so it works with any driver.

            CHANGES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LAST-ROWID, EXEC-SQL, STEP
            """
        ] =
            Selected(Interface.Database, "changes"),

        ["step", """
            ( stmt -- flag )

            Runs the statement stmt until it has a row, and leaves true, or until it's done, and leaves false.
            The column words read the row, until the next STEP:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 'Hilltop' UNION ALL SELECT 'Harbor'" WEATHER PREPARE VALUE NAMES
                NAMES STEP .  0 NAMES COLUMN$@ TYPE  \ -1 Hilltop
                NAMES STEP .  0 NAMES COLUMN$@ TYPE  \ -1 Harbor
                NAMES STEP .  \ 0
                NAMES FINALIZE  WEATHER CLOSE-DB

            A statement that leaves no rows, such as INSERT, does all it does in its first STEP, which leaves false.
            The STEP after the one that left false runs the statement again from the start, with the same values for its parameters, and so does the next STEP after RESET-SQL.
            EACH-RESULT runs a word on each row instead.

            The sqlite driver waits while a long query runs, giving other tasks a turn as often as PROGRESS-STEPS says, and while another connection has the database locked, for as long as PATIENCE says.
            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -309 with the database's message when the statement fails, as in UNIQUE constraint failed: stations.name.

            STEP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-RESULT, RESET-SQL, COLUMN@, COLUMN$@, PREPARE
            """,
            Waiting.Always
        ] =
            Selected(Interface.Statement, "step"),

        ["reset-sql", """
            ( stmt -- )

            Takes the statement stmt back to its start, so the next STEP runs it again, and keeps the values its parameters were given.
            Reset a statement before giving its parameters new values, as for each row an INSERT adds:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" CREATE TABLE stations (name TEXT)" WEATHER EXEC-SQL
                S" INSERT INTO stations VALUES (?)" WEATHER PREPARE VALUE ADDING
                : ADD ( addr u -- )  ADDING RESET-SQL  1 ADDING BIND$  ADDING STEP DROP ;
                S" Hilltop" ADD  S" Harbor" ADD
                WEATHER LAST-ROWID .  \ 2
                ADDING FINALIZE  WEATHER CLOSE-DB

            A statement partway through its rows holds the database open for reading until it's reset, finalized or done, so a program that stops reading early resets it.

            It's the selector of STATEMENT, so it works with any driver.

            RESET-SQL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STEP, BIND, FINALIZE, EACH-RESULT
            """
        ] =
            Selected(Interface.Statement, "reset-sql"),

        ["finalize", """
            ( stmt -- )

            Frees the statement stmt, and gives back stmt, so a statement used afterwards throws exception -269:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 12.5" WEATHER PREPARE VALUE LATEST
                LATEST FINALIZE
                LATEST ' STEP CATCH . DROP  \ -269
                WEATHER CLOSE-DB

            CLOSE-DB finalizes the statements that FINALIZE hasn't, and PREPARE-EXECUTE finalizes its statement for you.

            It's the selector of STATEMENT, so it finalizes a statement with any driver, and gives back the value once its method has run, so don't FREE it afterwards.

            FINALIZE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PREPARE, PREPARE-EXECUTE, RESET-SQL, CLOSE-DB
            """
        ] =
            Freeing(Interface.Statement, "finalize"),

        ["bind", """
            ( n u stmt -- )

            Gives parameter u of the statement stmt the number n, counting the parameters from 1:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT ? + ?" WEATHER PREPARE VALUE SUM
                40 1 SUM BIND  2 2 SUM BIND
                SUM STEP DROP  0 SUM COLUMN@ .  \ 42
                SUM FINALIZE  WEATHER CLOSE-DB

            Give a statement its values before its first STEP, or after RESET-SQL.
            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -24 if the statement has no parameter u, and the sqlite driver throws -309 for a statement that has run and hasn't been reset.

            BIND isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BIND$, BINDF, BIND-BYTES, BIND-NULL, RESET-SQL, PREPARE
            """
        ] =
            Selected(Interface.Statement, "bind"),

        ["bind$", """
            ( addr1 u1 u2 stmt -- )

            Gives parameter u2 of the statement stmt the text in the string, counting the parameters from 1:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT upper(?)" WEATHER PREPARE VALUE LOUDER
                S" café" 1 LOUDER BIND$
                LOUDER STEP DROP  0 LOUDER COLUMN$@ TYPE  \ CAFé
                LOUDER FINALIZE  WEATHER CLOSE-DB

            The statement keeps a copy of the text, so the string can go once BIND$ returns.
            SQLite's upper changes only ASCII letters, which is why the é stays as it was.
            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -24 if the statement has no parameter u2.

            BIND$ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BIND, BIND-BYTES, COLUMN$@, PREPARE
            """
        ] =
            Selected(Interface.Statement, "bind$"),

        ["bind-bytes", """
            ( addr1 u1 u2 stmt -- )

            Gives parameter u2 of the statement stmt the bytes in the string, one to a cell as BIN reads them, as a BLOB, counting the parameters from 1:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT hex(?)" WEATHER PREPARE VALUE SHOWN
                S\" \x00\xff" 1 SHOWN BIND-BYTES
                SHOWN STEP DROP  0 SHOWN COLUMN$@ TYPE  \ 00FF
                SHOWN FINALIZE  WEATHER CLOSE-DB

            A BLOB keeps its bytes as they are, where text is UTF-8, so use it for pictures, compressed data and anything else that isn't text.
            COLUMN$@ gives a BLOB's bytes back as they were.
            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -12 for a cell above 255, and -24 if the statement has no parameter u2.

            BIND-BYTES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BIND$, COLUMN$@, SQL-BLOB, PREPARE
            """
        ] =
            Selected(Interface.Statement, "bind-bytes"),

        ["bindf", """
            ( u stmt -- ) ( F: r -- )

            Gives parameter u of the statement stmt the floating-point number r, counting the parameters from 1:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT round(?, 1)" WEATHER PREPARE VALUE ROUNDED
                12.46e 1 ROUNDED BINDF
                ROUNDED STEP DROP  0 ROUNDED COLUMNF@ F.  \ 12.5
                ROUNDED FINALIZE  WEATHER CLOSE-DB

            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -24 if the statement has no parameter u.

            BINDF isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BIND, COLUMNF@, PREPARE
            """
        ] =
            Selected(Interface.Statement, "bindf"),

        ["bind-null", """
            ( u stmt -- )

            Gives parameter u of the statement stmt the value NULL, which SQL uses for a value that's missing, counting the parameters from 1:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT coalesce(?, 'no reading')" WEATHER PREPARE VALUE READING
                1 READING BIND-NULL
                READING STEP DROP  0 READING COLUMN$@ TYPE  \ no reading
                READING FINALIZE  WEATHER CLOSE-DB

            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -24 if the statement has no parameter u.

            BIND-NULL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SQL-NULL, COLUMN-TYPE, BIND, PREPARE
            """
        ] =
            Selected(Interface.Statement, "bind-null"),

        ["column@", """
            ( u stmt -- n )

            Leaves column u of the row that STEP found for the statement stmt, as a number, counting the columns from 0:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 7, -9223372036854775808" WEATHER PREPARE VALUE NUMBERS
                NUMBERS STEP DROP  0 NUMBERS COLUMN@ .  1 NUMBERS COLUMN@ .  \ 7 -9223372036854775808
                NUMBERS FINALIZE  WEATHER CLOSE-DB

            A column holding something else is converted as the database converts it, so in SQLite a float loses its fraction, text that starts with a number gives that number, and NULL gives 0.
            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -24 if the statement has no column u.

            COLUMN@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COLUMN$@, COLUMNF@, COLUMN-TYPE, STEP, EACH-RESULT
            """
        ] =
            Selected(Interface.Statement, "column@"),

        ["column$@", """
            ( u stmt -- addr u2 )

            Leaves column u of the row that STEP found for the statement stmt, as a string, counting the columns from 0.
            Text comes as characters, and a BLOB as its bytes, one to a cell as BIN reads them:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 'Hilltop', 'Harbor'" WEATHER PREPARE VALUE PAIR
                PAIR STEP DROP  0 PAIR COLUMN$@  1 PAIR COLUMN$@  TYPE SPACE TYPE  \ Harbor Hilltop
                PAIR FINALIZE  WEATHER CLOSE-DB

            A number comes as its text, and NULL as an empty string, which COLUMN-TYPE tells from an empty text.
            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -24 if the statement has no column u, and -59 for text or a BLOB longer than a string can be.

            COLUMN$@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COLUMN@, COLUMNF@, COLUMN-TYPE, BIND$, BIND-BYTES, STEP
            """,
            Lifetime.Owner("The string", "the statement's", "the next STEP, RESET-SQL or FINALIZE of the statement, so the strings of several columns of one row last together")
        ] =
            Selected(Interface.Statement, "column$@"),

        ["columnf@", """
            ( u stmt -- ) ( F: -- r )

            Leaves column u of the row that STEP found for the statement stmt, as a floating-point number, counting the columns from 0:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT avg(column1) FROM (VALUES (12.5), (9.0))" WEATHER PREPARE VALUE AVERAGE
                AVERAGE STEP DROP  0 AVERAGE COLUMNF@ F.  \ 10.75
                AVERAGE FINALIZE  WEATHER CLOSE-DB

            An integer becomes a float, and in SQLite, NULL gives 0.
            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -24 if the statement has no column u.

            COLUMNF@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COLUMN@, COLUMN$@, BINDF, STEP
            """
        ] =
            Selected(Interface.Statement, "columnf@"),

        ["column-type", """
            ( u stmt -- n )

            Leaves the type of the value in column u of the row that STEP found for the statement stmt, counting the columns from 0, which is SQL-INTEGER, SQL-FLOAT, SQL-TEXT, SQL-BLOB or SQL-NULL:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 12.5, NULL" WEATHER PREPARE VALUE READING
                READING STEP DROP
                0 READING COLUMN-TYPE SQL-FLOAT = .  1 READING COLUMN-TYPE SQL-NULL = .  \ -1 -1
                READING FINALIZE  WEATHER CLOSE-DB

            In SQLite, each value has a type of its own, so two rows can have different types in the same column.
            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -24 if the statement has no column u.

            COLUMN-TYPE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SQL-NULL, SQL-INTEGER, SQL-FLOAT, SQL-TEXT, SQL-BLOB, COLUMN@
            """
        ] =
            Selected(Interface.Statement, "column-type"),

        ["column-name", """
            ( u stmt -- addr u2 )

            Leaves the name of column u of the statement stmt, counting the columns from 0.
            It's the name that AS gives the column, or else SQLite's own name for it:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 12.5 AS celsius" WEATHER PREPARE VALUE READING
                0 READING COLUMN-NAME TYPE  \ celsius
                READING FINALIZE  WEATHER CLOSE-DB

            A statement has its names before its first STEP.
            It's the selector of STATEMENT, so it works with any driver.
            It throws exception -24 if the statement has no column u.

            COLUMN-NAME isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: #COLUMNS, COLUMN$@, PREPARE
            """,
            Lifetime.ShortLived()
        ] =
            Selected(Interface.Statement, "column-name"),

        ["#columns", """
            ( stmt -- n )

            Leaves how many columns the rows of the statement stmt have, which is 0 for a statement such as INSERT that leaves no rows:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 'Hilltop', 12.5" WEATHER PREPARE VALUE LATEST
                LATEST #COLUMNS .  \ 2
                LATEST FINALIZE  WEATHER CLOSE-DB

            It's the selector of STATEMENT, so it works with any driver.

            #COLUMNS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COLUMN-NAME, COLUMN@, PREPARE
            """
        ] =
            Selected(Interface.Statement, "#columns"),

        ["each-result", """
            ( stmt xt -- )

            Runs the word with the execution token xt on each row of the statement stmt, and then resets the statement, as RESET-SQL does, so it can run again.
            The word takes ( -- ), and reads the row with the column words:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" CREATE TABLE readings (station TEXT, celsius REAL)" WEATHER EXEC-SQL
                S" INSERT INTO readings VALUES ('Hilltop', 12.5), ('Harbor', 9.0)" WEATHER EXEC-SQL
                S" SELECT station FROM readings ORDER BY station" WEATHER PREPARE VALUE NAMES
                : .NAME ( -- )  0 NAMES COLUMN$@ TYPE SPACE ;
                NAMES ' .NAME EACH-RESULT  \ Harbor Hilltop

            The word gets the stack as it was below stmt, so it can keep a running total there:

                S" SELECT celsius FROM readings" WEATHER PREPARE VALUE TEMPERATURES
                : ADD ( F: r1 -- r2 )  0 TEMPERATURES COLUMNF@ F+ ;
                0e TEMPERATURES ' ADD EACH-RESULT F.  \ 21.5
                NAMES FINALIZE  TEMPERATURES FINALIZE  WEATHER CLOSE-DB

            It resets the statement even when the word throws, so a statement that stops partway doesn't keep the database open for reading.
            It works with any driver, since it uses STEP and RESET-SQL.

            EACH-RESULT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STEP, RESET-SQL, COLUMN@, COLUMN$@, PREPARE-EXECUTE
            """,
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                var statement = stateStack.Pop();

                if (!IsValue(state, statement, Interface.Statement)) {
                    return new Error(Errors.InvalidHandle, "Requires a value of statement.");
                }

                var step = SelectorOf(Interface.Statement, "step");
                Result result;

                do {
                    stateStack.Push(statement);
                    result = step.Call(state);

                    if (result is not Ok || stateStack.Pop() == 0) {
                        break;
                    }

                    result = word.Call(state);
                } while (result is Ok);

                return RunRelease(state, new(0, statement, SelectorOf(Interface.Statement, "reset-sql")), result);
            }),

        ["sql-integer", """
            ( -- n )

            Leaves the number that COLUMN-TYPE leaves for a column whose value is an integer:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 7" WEATHER PREPARE VALUE NUMBER
                NUMBER STEP DROP  0 NUMBER COLUMN-TYPE SQL-INTEGER = .  \ -1
                NUMBER FINALIZE  WEATHER CLOSE-DB

            It's 1, as SQLITE_INTEGER is.

            SQL-INTEGER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COLUMN-TYPE, COLUMN@, SQL-FLOAT
            """
        ] =
            Constant(1),

        ["sql-float", """
            ( -- n )

            Leaves the number that COLUMN-TYPE leaves for a column whose value is a floating-point number:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 12.5" WEATHER PREPARE VALUE READING
                READING STEP DROP  0 READING COLUMN-TYPE SQL-FLOAT = .  \ -1
                READING FINALIZE  WEATHER CLOSE-DB

            It's 2, as SQLITE_FLOAT is.

            SQL-FLOAT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COLUMN-TYPE, COLUMNF@, SQL-INTEGER
            """
        ] =
            Constant(2),

        ["sql-text", """
            ( -- n )

            Leaves the number that COLUMN-TYPE leaves for a column whose value is text:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT 'Hilltop'" WEATHER PREPARE VALUE NAME
                NAME STEP DROP  0 NAME COLUMN-TYPE SQL-TEXT = .  \ -1
                NAME FINALIZE  WEATHER CLOSE-DB

            It's 3, as SQLITE_TEXT is.

            SQL-TEXT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COLUMN-TYPE, COLUMN$@, SQL-BLOB
            """
        ] =
            Constant(3),

        ["sql-blob", """
            ( -- n )

            Leaves the number that COLUMN-TYPE leaves for a column whose value is a BLOB, which holds bytes:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT x'00ff'" WEATHER PREPARE VALUE RAW
                RAW STEP DROP  0 RAW COLUMN-TYPE SQL-BLOB = .  \ -1
                RAW FINALIZE  WEATHER CLOSE-DB

            It's 4, as SQLITE_BLOB is.

            SQL-BLOB isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COLUMN-TYPE, BIND-BYTES, COLUMN$@, SQL-TEXT
            """
        ] =
            Constant(4),

        ["sql-null", """
            ( -- n )

            Leaves the number that COLUMN-TYPE leaves for a column whose value is NULL, which SQL uses for a value that's missing:

                REQUIRE sqlite
                S" sqlite" S" :memory:" OPEN-DB VALUE WEATHER
                S" SELECT NULL" WEATHER PREPARE VALUE MISSING
                MISSING STEP DROP  0 MISSING COLUMN-TYPE SQL-NULL = .  \ -1
                MISSING FINALIZE  WEATHER CLOSE-DB

            The other column words read NULL as 0 or an empty string, so COLUMN-TYPE is how a program tells it from those.
            It's 5, as SQLITE_NULL is.

            SQL-NULL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COLUMN-TYPE, BIND-NULL, SQL-INTEGER
            """
        ] =
            Constant(5),
    };

    private static Selector SelectorOf(Interface owner, string name) =>
        owner.Selectors.First(selector => selector.Name == name);

    private static Word Selected(Interface owner, string name) =>
        new(SelectorOf(owner, name).Action);

    private static bool IsValue(State state, long value, Interface owner) =>
        state.Memory.TryGetHandle<Instance>(value, out var instance) && instance.Methods(owner) is not null;

    private static Result Valued(State state, Interface owner, string refusal) =>
        state.Stack.Count > 0 && IsValue(state, state.Stack.Peek(), owner)
            ? Result.Ok
            : new Error(Errors.InvalidHandle, refusal);

    private static Word Freeing(Interface owner, string name) {
        var selector = SelectorOf(owner, name);

        return new(state => {
            if (state.Stack.Count < 1) {
                return Errors.Underflow(1);
            }

            var value = state.Stack.Peek();

            if (selector.Action(state) is not Ok and var failed) {
                return failed;
            }

            state.Memory.TryFreeHanded(value);

            return Result.Ok;
        });
    }

    private static Word Closing(string name, string closing) {
        Word? close = null;

        return new(state => (close ??= BuiltIn(closing)).CallHeld(state)) { Name = name };
    }
}

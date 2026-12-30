\ SQLite: databases in a file or in memory, with no server, over the system's SQLite, which REQUIRE sqlite adds to the SQL word list as the driver named sqlite.
\ Exports: OPEN-SQLITE PATIENCE PROGRESS-STEPS
\ Word list: SQL

PACKAGE SQLITE-PARTS

S" PLATFORM" ENVIRONMENT? DROP  2DUP S" win-" STRING-PREFIX? CONSTANT WINDOWS  S" osx-" STRING-PREFIX? CONSTANT MACOS

WINDOWS [IF]
    S" winsqlite3.dll"
[ELSE]
    MACOS [IF]  S" /usr/lib/libsqlite3.dylib"  [ELSE]  S" libsqlite3.so.0"  [THEN]
[THEN]
2CONSTANT SQLITE-FILE

SQLITE-FILE OPEN-LIB 0= [IF]
    -295 LIB-ERROR S" Requires SQLite, which didn't load: %s Install it with apt-get install libsqlite3-0 on Debian and Ubuntu, dnf install sqlite-libs on Fedora and Red Hat, zypper install libsqlite3-0 on openSUSE, pacman -S sqlite on Arch, or apk add sqlite-libs on Wolfi, or on an image with no package manager, copy it in with the libraries it needs." FORMAT THROW$
[THEN]

C-LIBRARY sqlite
SQLITE-FILE ADD-LIB
C-HANDLE db
C-HANDLE stmt
C-FUNCTION THREADSAFE sqlite3_threadsafe -- int
STDCALL
C-FUNCTION OPEN sqlite3_open_v2 s *db int 0 -- int
STDCALL
C-FUNCTION CLOSE sqlite3_close_v2 ~db -- int
STDCALL
C-FUNCTION MESSAGE sqlite3_errmsg db -- s
STDCALL
C-FUNCTION DESCRIBED sqlite3_errstr int -- s
STDCALL
OPTIONAL C-FUNCTION ERROR-OFFSET sqlite3_error_offset db -- int
STDCALL
C-FUNCTION EXEC sqlite3_exec db s 0 0 0 -- int
STDCALL
C-FUNCTION PREPARE-V2 sqlite3_prepare_v2 db a int *stmt *a -- int
STDCALL
C-FUNCTION STEP-RAW sqlite3_step stmt -- int
STDCALL
C-FUNCTION RESET-RAW sqlite3_reset stmt -- int
STDCALL
C-FUNCTION FINALIZE-RAW sqlite3_finalize ~stmt -- int
STDCALL
C-FUNCTION BIND-INT sqlite3_bind_int64 stmt int int64 -- int
STDCALL
C-FUNCTION BIND-DOUBLE sqlite3_bind_double stmt int r -- int
STDCALL
C-FUNCTION BIND-TEXT sqlite3_bind_text stmt int b int a -- int
STDCALL
C-FUNCTION BIND-BLOB sqlite3_bind_blob stmt int b int a -- int
STDCALL
C-FUNCTION BIND-NOTHING sqlite3_bind_null stmt int -- int
STDCALL
C-FUNCTION #PARAMETERS sqlite3_bind_parameter_count stmt -- int
STDCALL
C-FUNCTION COLUMN-COUNT sqlite3_column_count stmt -- int
STDCALL
C-FUNCTION TYPE-OF sqlite3_column_type stmt int -- int
STDCALL
C-FUNCTION INT-OF sqlite3_column_int64 stmt int -- int64
STDCALL
C-FUNCTION DOUBLE-OF sqlite3_column_double stmt int -- r
STDCALL
C-FUNCTION TEXT-AT sqlite3_column_text stmt int -- a
STDCALL
C-FUNCTION BLOB-AT sqlite3_column_blob stmt int -- a
STDCALL
C-FUNCTION BYTES-OF sqlite3_column_bytes stmt int -- int
STDCALL
C-FUNCTION NAME-OF sqlite3_column_name stmt int -- s
STDCALL
C-FUNCTION CHANGES-RAW sqlite3_changes db -- int
STDCALL
C-FUNCTION ROWID sqlite3_last_insert_rowid db -- int64
STDCALL
C-FUNCTION ON-PROGRESS sqlite3_progress_handler db int func 0 -- void
STDCALL
C-FUNCTION ON-BUSY sqlite3_busy_handler db func 0 -- int
STDCALL
END-C-LIBRARY

THREADSAFE 0= [IF]
    -21 S" Requires an SQLite that tasks can share, but this one was built with SQLITE_THREADSAFE=0." THROW$
[THEN]

C-CALLBACK PROGRESS-CALLBACK a -- int
STDCALL
1 ON-THROW
C-CALLBACK BUSY-CALLBACK a int -- int
STDCALL

BEGIN-STRUCTURE CONNECTION
    FIELD: CONNECTION-VALUE
    FIELD: HANDLE
    FIELD: GATE
    FIELD: NEWEST
    FIELD: PROGRESSING
    FIELD: WAITING
END-STRUCTURE

BEGIN-STRUCTURE QUERY
    FIELD: QUERY-VALUE
    FIELD: OWNER
    FIELD: RAW
    FIELD: COLUMNS
    FIELD: SLOTS
    FIELD: #SLOTS
    FIELD: FRESH
    FIELD: OLDER
    FIELD: NEWER
END-STRUCTURE

-309 CONSTANT FAILURE
100 CONSTANT ROW
101 CONSTANT DONE

1 CELLS +USER BUSY-SINCE

PUBLIC

5000 VALUE PATIENCE ( -- n )
\G Leaves how many milliseconds the sqlite driver waits for a database that another connection has locked, before it throws exception -309 with database is locked.
\G It's 5000 at first, which is 5 seconds, as in Python's sqlite3, and it's a VALUE, so TO changes it:
\G
\G     0 TO PATIENCE  PATIENCE .  \ 0
\G     5000 TO PATIENCE
\G
\G A change applies at once, to every connection, since the driver reads it each time it waits.
\G Other tasks take turns while a connection waits, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G PATIENCE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-SQLITE, PROGRESS-STEPS

1000 VALUE PROGRESS-STEPS ( -- n )
\G Leaves how many of SQLite's steps a query takes between the turns that it gives other tasks, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G It's 1000 at first, and it's a VALUE, so TO changes it.
\G Here a query that would count forever stops when its time runs out:
\G
\G     S" :memory:" OPEN-SQLITE VALUE SCRATCH
\G     S" WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT count(*) FROM n" SCRATCH PREPARE VALUE ENDLESS
\G     : COUNT-FOREVER ( -- )  ENDLESS STEP DROP ;
\G     : TRY-COUNTING ( -- )  100 ['] COUNT-FOREVER TIMEOUT-EXECUTE ;
\G     ' TRY-COUNTING CATCH .  \ -292
\G     SCRATCH CLOSE-DB
\G
\G A change applies to the connections that OPEN-SQLITE and OPEN-DB open after it.
\G At 0, a query keeps its turn until it's done, and nothing can stop it partway.
\G SQLite's steps are the instructions of its virtual machine, and a thousand of them take a few microseconds.
\G
\G PROGRESS-STEPS isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-SQLITE, PATIENCE, PAUSE, TIMEOUT-EXECUTE

PRIVATE

: PROGRESSED ( a -- n )  DROP PAUSE 0 ;

: WAITED ( a n1 -- n2 )
    NIP  DUP 0= IF  COUNTER BUSY-SINCE !  THEN
    COUNTER BUSY-SINCE @ - PATIENCE < 0= IF  DROP 0 EXIT  THEN
    1+ 20 MIN MS  1 ;

: ENTER ( record -- )  GATE DUP @ IF  GET  ELSE  UP@ SWAP !  THEN ;

: WAIT-GATE ( record -- )  GATE DUP @ IF  DUP GET  0 SWAP !  ELSE  DROP  THEN ;

: GATED ( i*x xt record -- j*x )
    {: xt record :}
    record ENTER  xt CATCH  0 record GATE !  THROW ;

: FAILED ( record -- )  HANDLE @ MESSAGE  FAILURE -ROT S" %s." FORMAT THROW$ ;

: LINK ( query -- )
    DUP OWNER @ NEWEST {: query head :}
    head @ query OLDER !
    head @ ?DUP IF  query SWAP NEWER !  THEN
    query head ! ;

: UNLINK ( query -- )
    DUP OLDER @ OVER NEWER @ {: query before after :}
    before IF  after before NEWER !  THEN
    after IF  before after OLDER !  ELSE  before query OWNER @ NEWEST !  THEN ;

: GROWN ( query -- )
    DUP COLUMNS @ OVER #SLOTS @ {: query wanted had :}
    wanted had > IF
        query SLOTS @ ?DUP IF  wanted 2* CELLS RESIZE THROW  ELSE  wanted 2* CELLS ALLOCATE THROW  THEN
        DUP query SLOTS !
        had 2* CELLS +  wanted had - 2* CELLS ERASE
        wanted query #SLOTS !
    THEN ;

: REFRESHED ( query -- )
    DUP FRESH @ IF
        DUP RAW @ COLUMN-COUNT OVER COLUMNS !  DUP GROWN  FALSE SWAP FRESH !  EXIT
    THEN
    DROP ;

: EMPTIED ( query -- )
    DUP SLOTS @ SWAP #SLOTS @ {: slots count :}
    slots 0= IF  EXIT  THEN
    count 0 ?DO  slots I 2* CELLS + @ ?DUP IF  FREE DROP  THEN  LOOP
    slots FREE DROP ;

: DISCARDED ( query -- )
    DUP RAW @ FINALIZE-RAW DROP  DUP UNLINK  DUP EMPTIED  FREE DROP ;

: COLUMN? ( u query -- u query )
    2DUP COLUMNS @ U< IF  EXIT  THEN
    COLUMNS @ ?DUP IF  1- SWAP -24 -ROT S" Requires a column from 0 to %d, not %d." FORMAT THROW$  THEN
    DROP -24 S" Requires a statement with columns, not one that leaves no rows." THROW$ ;

: BOUND ( n u query -- )
    {: code u query :}
    code 0= IF  EXIT  THEN
    code 25 = IF
        query RAW @ #PARAMETERS ?DUP IF  -24 SWAP u S" Requires a parameter from 1 to %d, not %d." FORMAT THROW$  THEN
        -24 S" Requires a statement with parameters, not one with no ? in it." THROW$
    THEN
    code 21 = IF  FAILURE S" Requires RESET-SQL before binding a statement that has run." THROW$  THEN
    query OWNER @ FAILED ;

: SLOT ( u query -- a-addr )  SLOTS @ SWAP 2* CELLS + ;

: FETCHED ( pointer u -- addr u2 )
    2DUP TYPE-OF 4 = IF
        2DUP BLOB-AT -ROT BYTES-OF  DUP IF  NATIVE>BYTES  THEN  EXIT
    THEN
    2DUP TEXT-AT -ROT BYTES-OF  DUP IF  NATIVE>TEXT  THEN ;

: KEPT ( addr u1 slot -- addr2 u1 )
    {: from length slot :}
    slot CELL+ @ length < IF
        slot @ ?DUP IF  length RESIZE THROW  ELSE  length ALLOCATE THROW  THEN  slot !
        length slot CELL+ !
    THEN
    from slot @ length MOVE  slot @ length ;

: COPIED ( u query -- addr u2 )
    2DUP RAW @ SWAP FETCHED {: u query from length :}
    length 0= IF  query 0 EXIT  THEN
    from length u query SLOT KEPT ;

: ADVANCED ( query -- n )
    DUP RAW @ SWAP FRESH @ IF  DUP RESET-RAW DROP  THEN
    STEP-RAW ;

: RAN ( query -- n )  DUP ['] ADVANCED ROT OWNER @ GATED ;

: STEPPED ( query -- flag )
    {: query :}
    query ['] RAN CATCH ?DUP IF  NIP  query RAW @ RESET-RAW DROP  TRUE query FRESH !  THROW  THEN
    DUP ROW = IF  DROP query REFRESHED TRUE EXIT  THEN
    TRUE query FRESH !
    DONE = IF  FALSE EXIT  THEN
    query OWNER @ HANDLE @ MESSAGE  query RAW @ RESET-RAW DROP
    FAILURE -ROT S" %s." FORMAT THROW$ ;

BEGIN-IMPLEMENTATION SQLITE-STATEMENT
    STATEMENT IMPLEMENTATION
    : STEP ( query -- flag )  STEPPED ;
    : RESET-SQL ( query -- )  DUP OWNER @ WAIT-GATE  DUP RAW @ RESET-RAW DROP  TRUE SWAP FRESH ! ;
    : FINALIZE ( query -- )  DUP OWNER @ WAIT-GATE  DISCARDED ;
    : BIND ( n u query -- )
        {: n u query :}
        query OWNER @ WAIT-GATE  query RAW @ u n BIND-INT  u query BOUND ;
    : BIND$ ( addr1 u1 u2 query -- )
        {: addr length u query :}
        query OWNER @ WAIT-GATE  query RAW @ u addr length >UTF8 DUP -1 BIND-TEXT  u query BOUND ;
    : BIND-BYTES ( addr1 u1 u2 query -- )
        {: addr length u query :}
        query OWNER @ WAIT-GATE  query RAW @ u addr length DUP -1 BIND-BLOB  u query BOUND ;
    : BINDF ( u query -- ) ( F: r -- )
        {: u query :}
        query OWNER @ WAIT-GATE  query RAW @ u BIND-DOUBLE  u query BOUND ;
    : BIND-NULL ( u query -- )
        {: u query :}
        query OWNER @ WAIT-GATE  query RAW @ u BIND-NOTHING  u query BOUND ;
    : COLUMN@ ( u query -- n )  COLUMN?  DUP OWNER @ WAIT-GATE  RAW @ SWAP INT-OF ;
    : COLUMN$@ ( u query -- addr u2 )  COLUMN?  DUP OWNER @ WAIT-GATE  COPIED ;
    : COLUMNF@ ( u query -- ) ( F: -- r )  COLUMN?  DUP OWNER @ WAIT-GATE  RAW @ SWAP DOUBLE-OF ;
    : COLUMN-TYPE ( u query -- n )  COLUMN?  DUP OWNER @ WAIT-GATE  RAW @ SWAP TYPE-OF ;
    : COLUMN-NAME ( u query -- addr u2 )  COLUMN?  DUP OWNER @ WAIT-GATE  RAW @ SWAP NAME-OF ;
    : #COLUMNS ( query -- n )  COLUMNS @ ;
END-IMPLEMENTATION

: OFFSET ( record -- n )
    HANDLE @ ['] ERROR-OFFSET CATCH ?DUP IF  DUP -295 <> IF  THROW  THEN  2DROP -1  THEN ;

: INDEX ( a record -- n )  OFFSET DUP 0> IF  NATIVE>TEXT NIP  ELSE  NIP  THEN ;

: UNPREPARED ( a record -- )
    {: buffer record :}
    FAILURE  buffer record INDEX
    DUP 0< IF  DROP record HANDLE @ MESSAGE S" %s." FORMAT THROW$  THEN
    record HANDLE @ MESSAGE ROT S" %s at index %d." FORMAT THROW$ ;

: MORE? ( a1 a2 record -- flag )
    {: end tail record :}
    tail 0= tail end = OR IF  FALSE EXIT  THEN
    record HANDLE @ tail end tail - ['] PREPARE-V2 record GATED
    IF  2DROP TRUE EXIT  THEN
    DROP ?DUP IF  FINALIZE-RAW DROP TRUE EXIT  THEN
    FALSE ;

: QUERIED ( pointer record -- stmt )
    QUERY ALLOCATE ?DUP IF  >R 2DROP FINALIZE-RAW DROP R> THROW  THEN
    DUP QUERY ERASE {: pointer record query :}
    pointer query RAW !  record query OWNER !  TRUE query FRESH !
    pointer COLUMN-COUNT query COLUMNS !
    query LINK
    query SQLITE-STATEMENT DUP query QUERY-VALUE ! ;

: PREPARED ( a u record -- stmt )
    {: buffer count record :}
    record HANDLE @ buffer count ['] PREPARE-V2 record GATED
    IF  2DROP buffer record UNPREPARED  THEN
    OVER 0= IF  2DROP FAILURE S" Requires an SQL statement, not only spaces and comments." THROW$  THEN
    buffer count + SWAP record ['] MORE? CATCH ?DUP IF  >R 2DROP DROP FINALIZE-RAW DROP R> THROW  THEN
    IF  FINALIZE-RAW DROP  FAILURE S" Requires one statement for PREPARE, so use EXEC-SQL for more." THROW$  THEN
    record QUERIED ;

: PREPARED-TEXT ( record a u -- stmt )
    {: record bytes count :}
    count 1 MAX NATIVE-ALLOCATE THROW {: buffer :}
    bytes buffer count >NATIVE
    buffer count record ['] PREPARED CATCH
    buffer NATIVE-FREE DROP
    THROW ;

BEGIN-IMPLEMENTATION SQLITE-CONNECTION
    DATABASE IMPLEMENTATION
    : EXEC-SQL ( addr u record -- )
        {: text length record :}
        record HANDLE @ text length ['] EXEC record GATED  IF  record FAILED  THEN ;
    : PREPARE ( addr u record -- stmt )  -ROT >UTF8 PREPARED-TEXT ;
    : CLOSE-DB ( record -- )
        DUP WAIT-GATE
        BEGIN  DUP NEWEST @ ?DUP WHILE  DUP QUERY-VALUE @ FREE DROP  DISCARDED  REPEAT
        DUP HANDLE @ CLOSE DROP
        DUP PROGRESSING @ FREE-CALLBACK  DUP WAITING @ FREE-CALLBACK
        FREE DROP ;
    : LAST-ROWID ( record -- n )  DUP WAIT-GATE  HANDLE @ ROWID ;
    : CHANGES ( record -- n )  DUP WAIT-GATE  HANDLE @ CHANGES-RAW ;
END-IMPLEMENTATION

: OPENED ( addr u -- pointer )
    {: name length :}
    name length 70 OPEN {: pointer code :}
    code IF
        FAILURE name length  pointer IF  pointer MESSAGE  ELSE  code DESCRIBED  THEN  S" Unable to open %s: %s." FORMAT
        pointer IF  pointer CLOSE DROP  THEN
        THROW$
    THEN
    pointer ;

PUBLIC

: OPEN-SQLITE ( addr u -- db )
    OPENED {: pointer :}
    CONNECTION ALLOCATE ?DUP IF  NIP pointer CLOSE DROP THROW  THEN
    DUP CONNECTION ERASE {: record :}
    pointer record HANDLE !
    pointer PROGRESS-STEPS ['] PROGRESSED PROGRESS-CALLBACK DUP record PROGRESSING ! ON-PROGRESS
    pointer ['] WAITED BUSY-CALLBACK DUP record WAITING ! ON-BUSY DROP
    record SQLITE-CONNECTION DUP record CONNECTION-VALUE ! ;
\G Opens the SQLite database in the file named in the string, and leaves db, which stands for the connection to it, for the words in the SQL word list.
\G OPEN-DB with the driver named sqlite does the same, so a program that uses OPEN-DB can move to another database by changing a name:
\G
\G     S" sqlite" S" weather.db" OPEN-DB VALUE WEATHER
\G     S" CREATE TABLE IF NOT EXISTS stations (name TEXT)" WEATHER EXEC-SQL
\G     WEATHER CLOSE-DB
\G     S" weather.db" OPEN-SQLITE TO WEATHER
\G     S" SELECT count(*) FROM stations" WEATHER PREPARE VALUE COUNTED
\G     COUNTED STEP DROP  0 COUNTED COLUMN@ .  \ 0
\G     COUNTED FINALIZE  WEATHER CLOSE-DB
\G
\G The file is made if it isn't there, and :memory: opens a database in memory instead, which goes when it's closed.
\G A name that starts with file: is a URI, as file:weather.db?mode=ro opens the file for reading only, and SQLite's documentation lists the rest of what a URI can say.
\G The database is yours, and stays open until you close it with CLOSE-DB.
\G
\G Each connection works on its own, so tasks can each open one and use them at once.
\G Tasks can share a connection, too, and take turns at it, so while one task's query runs, another task that uses the connection waits for it.
\G When another connection has the database locked, as it does while it writes, a word waits for as long as PATIENCE says, and then throws exception -309 with database is locked.
\G PROGRESS-STEPS says how often a long query gives other tasks a turn, which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it.
\G
\G The driver uses the SQLite that the system has: libsqlite3.so.0 on Linux, which most distributions install, the one that comes with macOS, and winsqlite3.dll on Windows, which comes with Windows 10 and later.
\G
\G It throws exception -309 with SQLite's message if it can't open the database, as in Unable to open /no/such/folder/weather.db: unable to open database file.
\G REQUIRE sqlite throws -295 if the system has no SQLite, and says how to install it.
\G
\G OPEN-SQLITE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: OPEN-DB, CLOSE-DB, PATIENCE, PROGRESS-STEPS, EXEC-SQL, PREPARE

S" sqlite" ' OPEN-SQLITE SQL-DRIVER

END-PACKAGE

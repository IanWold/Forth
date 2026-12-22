using System.Globalization;
using System.Text;

namespace Forth;

public static partial class Words {
    private static readonly string[] LogLevels = ["DEBUG", "INFO", "WARN", "ERROR"];

    private static WordSet LoggingWords() => new("Logging") {
        ["LOG-INFO", """
            ( addr u -- )

            Writes a log line on standard error, with the time, the level INFO and the message in the string.

                S" Server started" LOG-INFO  \ 2026-12-14T09:30:00Z INFO Server started

            The time is in UTC, to the second, written as ISO 8601 and TIME>S write it.
            LOG-FIELD and LOG-FIELD# add values to the line, each with a key, so the lines can be searched and counted:

                8080 S" port" LOG-FIELD#
                S" Server started" LOG-INFO  \ 2026-12-14T09:30:00Z INFO Server started port=8080

            LOG-DEBUG, LOG-WARN and LOG-ERROR write lines at the other levels, and LOG-LEVEL leaves out the ones below it.
            LOG-JSON writes the lines as JSON instead, and LOG-FID sends them somewhere else, such as a file.
            Each line is written whole, so lines from different tasks never run into each other, and a line from any task but the main one has a task field with the task's name, such as task=SAMPLER, right after the message.
            It throws exception -37 if LOG-FID isn't open for writing, or if writing to it fails.

            LOG-INFO isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-DEBUG, LOG-WARN, LOG-ERROR, LOG-FIELD, LOG-LEVEL, LOG-JSON, LOG-FID
            """
        ] =
            Text((state, message) => Log(state, 1, message)),

        ["LOG-DEBUG", """
            ( addr u -- )

            Writes a log line at the debug level, as LOG-INFO writes one at the info level, but only while LOG-LEVEL is 0.
            LOG-LEVEL is 1 at first, so debug lines are for details that help find a problem, and that would be too many the rest of the time:

                S" Reading settings.json" LOG-DEBUG
                0 TO LOG-LEVEL
                S" Reading settings.json" LOG-DEBUG  \ 2026-12-14T09:30:00Z DEBUG Reading settings.json
                1 TO LOG-LEVEL

            A line that isn't written still uses up the fields that LOG-FIELD added for it.

            LOG-DEBUG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-INFO, LOG-LEVEL, LOG-FIELD
            """
        ] =
            Text((state, message) => Log(state, 0, message)),

        ["LOG-WARN", """
            ( addr u -- )

            Writes a log line at the warning level, WARN, as LOG-INFO writes one at the info level, unless LOG-LEVEL is above 2.

                S" Disk almost full" LOG-WARN  \ 2026-12-14T09:30:00Z WARN Disk almost full

            Warnings are for things that went wrong but that the program could carry on after.

            LOG-WARN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-INFO, LOG-ERROR, LOG-LEVEL
            """
        ] =
            Text((state, message) => Log(state, 2, message)),

        ["LOG-ERROR", """
            ( addr u -- )

            Writes a log line at the error level, as LOG-INFO writes one at the info level, unless LOG-LEVEL is above 3.

                S" invoices.csv" S" file" LOG-FIELD
                S" Unable to read the file" LOG-ERROR  \ 2026-12-14T09:30:00Z ERROR Unable to read the file file=invoices.csv

            Errors are for things that went wrong and stopped what the program was doing, such as a request it couldn't answer.

            LOG-ERROR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-INFO, LOG-WARN, LOG-FIELD
            """
        ] =
            Text((state, message) => Log(state, 3, message)),

        ["LOG-FIELD", """
            ( addr1 u1 addr2 u2 -- )

            Adds a field to the next log line: a key, the second string, and its value, the first string.

                S" Ada" S" user" LOG-FIELD
                S" Signed in" LOG-INFO  \ 2026-12-14T09:30:00Z INFO Signed in user=Ada

            It takes the value first and then the key, as ! takes the value and then the address.
            Use it once for each field, before the line, and the fields are written in the order they were added.
            The next log line uses them all and forgets them, even if LOG-LEVEL leaves the line out, so the line after it has none of them.
            Each task has its own fields, so a field never goes on another task's line.

            A value that's empty, or has spaces, double quotes, = or control characters in it, is put in double quotes, with \ before the double quotes and backslashes inside, as JSON writes a string, and so is such a key:

                S" Grace Hopper" S" user" LOG-FIELD
                S" Signed in" LOG-INFO  \ 2026-12-14T09:30:00Z INFO Signed in user="Grace Hopper"

            LOG-FIELD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-FIELD#, LOG-INFO, LOG-JSON
            """
        ] =
            Regions((state, value, valueLength, key, keyLength) => {
                var text = ReadText(state, value, valueLength).ToString();

                state.Job.LogFields.Add(new(ReadText(state, key, keyLength).ToString(), text, false));

                return Result.Ok;
            }),

        ["LOG-FIELD#", """
            ( n addr u -- )

            Adds a field to the next log line, with the key in the string and the number n as its value, as LOG-FIELD adds one with text.

                404 S" status" LOG-FIELD#
                S" /missing" S" path" LOG-FIELD
                S" Page not found" LOG-WARN  \ 2026-12-14T09:30:00Z WARN Page not found status=404 path=/missing

            The number is written in decimal, whatever BASE is, and LOG-JSON writes it as a number rather than a string.

            LOG-FIELD# isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-FIELD, LOG-INFO, LOG-JSON
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var key = ReadText(state, address, length).ToString();

                state.Job.LogFields.Add(new(key, stateStack.Pop().ToString(CultureInfo.InvariantCulture), true));

                return Result.Ok;
            }),

        ["LOG-LEVEL", """
            ( -- n )

            Leaves the lowest level of log line that's written: 0 for debug, 1 for info, 2 for warnings and 3 for errors.
            It's 1 at first, so LOG-DEBUG's lines are left out, and it's a VALUE, so TO changes it.

                2 TO LOG-LEVEL
                S" Checking the cache" LOG-INFO
                S" The cache is full" LOG-WARN  \ 2026-12-14T09:30:00Z WARN The cache is full
                1 TO LOG-LEVEL

            A program can set it from an option, such as a --verbose switch that makes it 0, and 4 turns logging off.
            It's the same for every task.

            LOG-LEVEL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-DEBUG, LOG-INFO, LOG-WARN, LOG-ERROR
            """
        ] =
            new Value(State.LogLevel),

        ["LOG-JSON", """
            ( -- flag )

            Leaves true while log lines are written as JSON, one object to a line, as services that collect logs read them.
            It's false at first, and it's a VALUE, so TO changes it.

                TRUE TO LOG-JSON
                8080 S" port" LOG-FIELD#
                S" Server started" LOG-INFO  \ {"time":"2026-12-14T09:30:00Z","level":"INFO","msg":"Server started","port":8080}
                FALSE TO LOG-JSON

            The time, the level and the message have the keys time, level and msg, as Go's log/slog writes them, and the fields come after them.
            S>JSON reads a line back.
            It's the same for every task.

            LOG-JSON isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-INFO, LOG-FIELD, S>JSON
            """
        ] =
            new Value(State.LogJson),

        ["LOG-FID", """
            ( -- fileid )

            Leaves the number that stands for the file that log lines go to.
            It's STDERR at first, so they don't mix with what a program prints, and it's a VALUE, so TO changes it:

                S" app.log" W/O CREATE-FILE THROW TO LOG-FID
                S" Started" LOG-INFO
                LOG-FID CLOSE-FILE THROW  STDERR TO LOG-FID
                S" app.log" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ 2026-12-14T09:30:00Z INFO Started

            It can be a file, STDOUT, a pipe, a socket, a string from $>FILE, or a file id made in Forth, a value of WRITER.
            Each line is written whole and flushed straight away, so a log file has every line that was written, even if the program is stopped.
            It's the same for every task, and LOGFILE-EXECUTE sends one task's lines somewhere else while a word runs.

            LOG-FID isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-INFO, LOGFILE-EXECUTE, STDERR, CREATE-FILE, $>FILE
            """
        ] =
            new Value(State.LogFid),

        ["LOGFILE-EXECUTE", """
            ( i*x fileid xt -- j*x )

            Runs xt with this task's log lines going to the file, and then sends them back where they went before, even if xt throws an exception.

                VARIABLE CHECKS
                CHECKS $>FILE VALUE CHECK-LOG
                : CHECK-GAUGES ( -- )  S" Gauges read" LOG-INFO ;
                CHECK-LOG ' CHECK-GAUGES LOGFILE-EXECUTE  CHECK-LOG CLOSE-FILE THROW
                CHECKS $@ TYPE  \ 2026-12-14T09:30:00Z INFO Gauges read

            Only this task's lines go to the file, so other tasks, and tasks that xt starts, keep writing to LOG-FID.
            That way a test can read back what one word logs, as above, while the rest of the program logs as usual.
            The file can be anything LOG-FID can be, and a word run by LOGFILE-EXECUTE can use LOGFILE-EXECUTE itself.

            It throws exception -37 if the file isn't open for writing.

            LOGFILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOG-FID, LOG-INFO, OUTFILE-EXECUTE, $>FILE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                var id = stateStack.Pop();

                if (!state.TryGetFile(id, out var file)) {
                    return new Error(Errors.FileError, "Invalid file.");
                }

                if (!file.CanWrite) {
                    return file is ForthFid
                        ? new Error(Errors.InvalidHandle, "Requires a value of WRITER.")
                        : new Error(Errors.FileError, "Requires a file that's open for writing.");
                }

                var job = state.Job;
                var previous = job.LogFid;

                job.LogFid = id;

                try {
                    return word.Call(state);
                }
                finally {
                    job.LogFid = previous;
                }
            }),
    };

    private static Result Log(State state, int level, string message) {
        var memory = state.Memory;
        var fields = state.Job.LogFields;

        state.Job.LogFields = [];

        if (level < memory[State.LogLevel]) {
            return Result.Ok;
        }

        var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var days = Days(time);
        var seconds = time - days * 86400;
        var (year, month, day) = CivilFromDays(days);
        var stamp = $"{year:D4}-{month:D2}-{day:D2}T{seconds / 3600:D2}:{seconds / 60 % 60:D2}:{seconds % 60:D2}Z";
        var line = new StringBuilder();
        var task = state.Job == state.Scheduler.Operator ? null : state.Job.Name;

        if (memory[State.LogJson] != 0) {
            line.Append($$"""{"time":"{{stamp}}","level":"{{LogLevels[level]}}","msg":""");
            Json.Quote(line, message);

            if (task is not null) {
                line.Append(""","task":""");
                Json.Quote(line, task);
            }

            foreach (var field in fields) {
                line.Append(',');
                Json.Quote(line, field.Key);
                line.Append(':');

                if (field.Number) {
                    line.Append(field.Value);
                }
                else {
                    Json.Quote(line, field.Value);
                }
            }

            line.Append('}');
        }
        else {
            line.Append(stamp).Append(' ').Append(LogLevels[level]);

            if (message.Length > 0) {
                line.Append(' ').Append(message);
            }

            if (task is not null) {
                line.Append(" task=");
                Plain(task);
            }

            foreach (var field in fields) {
                line.Append(' ');
                Plain(field.Key);
                line.Append('=');
                Plain(field.Value);
            }
        }

        line.Append('\n');

        if (!state.TryGetFile(state.Job.LogFid ?? memory[State.LogFid], out var file)) {
            return new Error(Errors.FileError, "Requires LOG-FID to be an open file.");
        }

        if (!file.CanWrite) {
            return file is ForthFid
                ? new Error(Errors.InvalidHandle, "Requires LOG-FID to be a value of WRITER.")
                : new Error(Errors.FileError, "Requires LOG-FID to be a file that's open for writing.");
        }

        var text = line.ToString();
        var codes = new long[text.Length];
        var count = 0;

        foreach (var rune in text.EnumerateRunes()) {
            codes[count++] = rune.Value;
        }

        try {
            file.Write(codes.AsSpan(0, count));
            file.Flush();
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException) {
            return new Error(Errors.FileError, $"Unable to write the log line: {exception.Message}");
        }

        return Result.Ok;

        void Plain(string part) {
            foreach (var c in part) {
                if (c is ' ' or '"' or '=' || char.IsWhiteSpace(c) || char.IsControl(c)) {
                    Json.Quote(line, part);
                    return;
                }
            }

            if (part.Length == 0) {
                line.Append("\"\"");
            }
            else {
                line.Append(part);
            }
        }
    }
}

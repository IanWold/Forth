using System.Runtime.CompilerServices;

namespace Forth;

internal class Stepper(State state) {
    public const string Legend = "Enter: next, I: into, O: out, C: continue, Q: quit, or type words to run them";

    public static readonly Word Marker = new(_ => Result.Ok) { Name = "break:", Effect = Effect.None };

    private int pause;
    private bool stopping;
    private string margin = "";
    private string shown = "";
    private Redirection? redirect;
    private Escaper? escaper;

    public static Instruction Runner(Body body, int entry = 0) =>
        state => new Stepper(state).Run(body, entry);

    public Result Debug(Word word) {
        pause = 0;
        Begin();
        Show(Legend);

        var result = Kept(() => Step(word.Body!, 0, 0, word.Name));
        return result is Error error ? error.Within(word) : result;
    }

    private Result Run(Body body, int entry) {
        pause = -1;
        return Kept(() => Step(body, entry, 0, ""));
    }

    private Result Kept(Func<Result> run) {
        margin = state.Output.Margin;

        try {
            return run();
        }
        finally {
            End();
        }
    }

    private void Begin() {
        if (!stopping) {
            stopping = true;
            state.Debugger?.Stopping();
            shown = state.Output.Margin;
        }
    }

    private void End() {
        if (state.Output.Margin != margin) {
            state.Output.EndLine();
            state.Output.Indent(margin);
        }

        if (stopping) {
            stopping = false;
            state.Debugger?.Resuming();
        }
    }

    private Result Step(Body body, int entry, int level, string name) {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            return Errors.Overflow();
        }

        var indent = new string(' ', level * 2);
        var loops = state.Loops.Count;
        var frame = state.LocalBase;
        var top = state.LocalTop;

        if (level <= pause && name.Length > 0) {
            Show($"{indent}: {name}");
        }

        state.LocalBase = top;
        state.Depth++;

        var result = Walk(body, entry, level, indent);

        if (--state.Depth < state.CaughtDepth) {
            if (result is Ok) {
                state.Returned(state.Depth + 1);
            }
            else {
                state.Forget(state.Depth + 1);
            }
        }

        state.LocalBase = frame;
        state.LocalTop = top;

        if (result is Ok) {
            state.Loops.Count = loops;
        }

        return result;
    }

    private Result Walk(Body body, int entry, int level, string indent) {
        var code = body.Code;

        for (var ip = entry; (uint)ip < (uint)code.Length;) {
            var next = code[ip];

            if (ReferenceEquals(next, Marker)) {
                if (level > pause && state.Debugger is { CanBreak: true }) {
                    pause = level;
                    Begin();
                    Show(Stopped(body, ip));
                    Show(Legend);
                }

                ip++;
                continue;
            }

            var into = false;

            if (level <= pause) {
                switch (Choose(Rest(body, body.Positions[ip], next.Name), indent, out var leaving)) {
                    case 'I':
                        into = next.Body is not null;
                        pause = into ? level + 1 : level;
                        break;
                    case 'O':
                        pause = level - 1;
                        break;
                    case 'C':
                        pause = -1;
                        break;
                    case 'Q':
                        return leaving ?? new Error(Errors.Quit, "");
                    default:
                        pause = level;
                        break;
                }

                if (pause < 0) {
                    End();
                }
            }

            var at = ip++;
            var result = next is Branch branch
                ? Words.Follow(branch, state, ref ip)
                : into
                    ? Step(next.Body!, 0, level + 1, next.Name)
                    : next.Action(state);

            if (result is not Ok) {
                return result is Error error ? error.Within(code, at).In(body) : result;
            }
        }

        if (level <= pause) {
            Show($"{indent}{Words.Stacks(state)} | {Rest(body, body.End, ";")}");
        }

        return Result.Ok;
    }

    private char Choose(string rest, string indent, out Result? leaving) {
        leaving = null;

        while (true) {
            Show($"{indent}{Words.Stacks(state)} | {rest}");
            Suspend();

            try {
                var interrupted = false;
                var line = state.Debugger is { } debugger ? debugger.ReadStep(out interrupted) : state.Input.ReadLine();

                if (interrupted) {
                    continue;
                }

                if (line is null || line.Trim().Length == 0) {
                    return ' ';
                }

                if (line.Trim() is [var key] && char.ToUpperInvariant(key) is var command and ('I' or 'O' or 'C' or 'Q')) {
                    return command;
                }

                if (state.Debugger?.RunStep(line) is { } ran && ran is not Ok) {
                    leaving = ran;
                    return 'Q';
                }
            }
            finally {
                Resume();
            }
        }
    }

    private string Stopped(Body body, int ip) {
        var owner = body.Owner;
        var name = ReferenceEquals(owner.Body, body) ? owner.Label : $"[: in {owner.Label}";
        var place = new Frame("", null, body.Code, ip, null) { Body = body }.Place;
        var task = state.Job == state.Scheduler.Operator ? "" : $", in task {state.Job.Name}";

        return $"Stopped at break: in {name}{(place is null ? "" : $" ({place})")}{task}. Other tasks wait until you carry on.";
    }

    private static string Rest(Body body, int position, string name) {
        var text = body.Owner.Source ?? "";

        if (position < 0 || position >= text.Length) {
            return name.Length > 0 ? name : "...";
        }

        var end = text.IndexOf('\n', position);
        return text[position..(end < 0 ? text.Length : end)].TrimEnd();
    }

    private void Show(string line) {
        Suspend();
        state.Output.EndLine();

        if (state.Output.Margin != shown) {
            state.Output.Indent(shown);
        }

        state.Output.WriteLine(line);
        Resume();
    }

    private void Suspend() {
        var job = state.Job;

        (redirect, escaper) = (job.Redirect, job.Escaper);
        (job.Redirect, job.Escaper) = (null, null);
    }

    private void Resume() {
        var job = state.Job;

        (job.Redirect, job.Escaper) = (redirect, escaper);
        (redirect, escaper) = (null, null);
    }
}

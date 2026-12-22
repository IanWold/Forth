using System.Numerics;
using System.Text.RegularExpressions;

namespace Forth;

public class Job(long address, string name) {
    public const int TransientSize = 64;
    public const int LargeTransient = 4096;

    public long Address { get; } = address;
    public string Name { get; } = name;
    public bool Running { get; set; }
    public Wait Wait { get; set; }
    public long Until { get; set; }
    public long Mutex { get; set; }
    public Task? Pending { get; set; }
    public Func<bool>? Ready { get; set; }
    public bool Awakened { get; set; }
    public SemaphoreSlim Turn { get; } = new(0);
    public Stack<long> Stack { get; set; } = new();
    public Stack<long> ReturnStack { get; set; } = new();
    public Stack<double> Floats { get; set; } = new();
    public Stack<BigInteger> Bigs { get; set; } = new();
    public LoopStack Loops { get; set; } = new();
    public long[] Locals { get; set; } = new long[64];
    public int LocalBase { get; set; }
    public int LocalTop { get; set; }
    public int Depth { get; set; }
    public Error? Caught { get; set; }
    public Trial? Trial { get; set; }
    public Match? LastMatch { get; set; }
    public List<(string Name, string Value)> RequestHeaders { get; set; } = [];
    public Dictionary<string, string> ResponseHeaders { get; set; } = [with(StringComparer.OrdinalIgnoreCase)];
    public List<LogField> LogFields { get; set; } = [];
    public Redirection? Redirect { get; set; }
    public Mount? Mount { get; set; }
    public Escaper? Escaper { get; set; }
    public long CommandStatus { get; set; }
    public long Errno { get; set; }
    public long? Pad { get; set; }
    public long? Pictured { get; set; }
    public int Held { get; set; }
    public long Deadline { get; set; } = long.MaxValue;
    public List<(long Value, Word Release)> Later { get; set; } = [];
    public long[]? Transient { get; set; }
    public int NextTransient { get; set; }
    public TextInterpreter? Text { get; set; }
    public Seal[]? Seals { get; set; }
    public string? PackageFolder { get; set; }
    public Scope? Scope { get; set; }

    public void Reset() {
        Stack = new();
        ReturnStack = new();
        Floats = new();
        Bigs = new();
        Loops = new();
        Locals = new long[64];
        LocalBase = LocalTop = Depth = 0;
        Caught = null;
        Trial = null;
        LastMatch = null;
        RequestHeaders = [];
        ResponseHeaders = [with(StringComparer.OrdinalIgnoreCase)];
        LogFields = [];
        Redirect = null;
        Mount = null;
        Escaper = null;
        CommandStatus = 0;
        Errno = 0;
        Held = 0;
        Deadline = long.MaxValue;
        Later = [];
        Seals = null;
        PackageFolder = null;
        Scope = null;
        Wait = Wait.None;
        Ready = null;
        Awakened = false;
    }
}

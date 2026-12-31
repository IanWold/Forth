using System.Numerics;
using System.Text.RegularExpressions;

namespace Forth;

internal class Job(long address, string name) {
    public const int TransientSize = 64;
    public const int LargeTransient = 4096;

    public long Address { get; } = address;
    public string Name { get; set; } = name;
    public bool Running { get; set; }
    public Word? Word { get; set; }
    public Wait Wait { get; set; }
    public long Until { get; set; }
    public long Mutex { get; set; }
    public Task? Pending { get; set; }
    public Func<bool>? Ready { get; set; }
    public bool Awakened { get; set; }
    public SemaphoreSlim Turn { get; } = new(0);
    public long Took { get; set; } = -1;
    public long Began { get; set; }
    public Stack<long> Stack { get; set; } = new();
    public Stack<long> ReturnStack { get; set; } = new();
    public Stack<double> Floats { get; set; } = new();
    public Stack<BigInteger> Bigs { get; set; } = new();
    public LoopStack Loops { get; set; } = new();
    public long[] Locals { get; set; } = new long[64];
    public int LocalBase { get; set; }
    public int LocalTop { get; set; }
    public int Depth { get; set; }
    public List<(Error Error, int Depth, bool Left)> Caught { get; } = [];
    public List<(Error Error, string? Line)> Recent { get; } = [];
    public Trial? Trial { get; set; }
    public Matched? LastMatch { get; set; }
    public long? MatchCopy { get; set; }
    public Picture? Chart { get; set; }
    public List<LogField> LogFields { get; set; } = [];
    public long? LogFid { get; set; }
    public Redirection? Redirect { get; set; }
    public Mount? Mount { get; set; }
    public ProgramSetting? Programs { get; set; }
    public Escaper? Escaper { get; set; }
    public Request? Request { get; set; }
    public long CommandStatus { get; set; }
    public long Errno { get; set; }
    public long? Pad { get; set; }
    public long? Pictured { get; set; }
    public int Held { get; set; }
    public long Deadline { get; set; } = long.MaxValue;
    public long SocketTimeout { get; set; }
    public long ConnectTimeout { get; set; }
    public Clock? Clock { get; set; }
    public bool Outside { get; set; }
    public bool Hearing { get; set; }
    public List<Registration> Later { get; set; } = [];
    public List<int> Scopes { get; } = [];
    public List<Registration> Given { get; } = [];
    public bool Unwinding { get; set; }
    public long[]? Transient { get; set; }
    public int NextTransient { get; set; }
    public List<long> Lent { get; } = [];
    public long[]? Literals { get; set; }
    public int NextLiteral { get; set; }
    public TextInterpreter? Text { get; set; }
    public Seal[]? Seals { get; set; }
    public string? PackageFolder { get; set; }
    public Scope? Scope { get; set; }
    public Attempt? Attempt { get; set; }
    public Attempt? Awaiting { get; set; }
    public bool AwaitingPackage { get; set; }
    public TaskState Outcome { get; set; } = TaskState.Made;
    public Error? Failure { get; set; }
    public bool Reported { get; set; }
    public bool Joined { get; set; }
    public bool Cancelled { get; set; }
    public Job? Joining { get; set; }
    public string? Waits { get; set; }
    public Group? Group { get; set; }
    public Group? Inner { get; set; }
    public LinkedListNode<Job> Link => field ??= new(this);

    public void Reset() {
        Stack.Clear();
        ReturnStack.Clear();
        Floats.Clear();
        Bigs.Clear();
        Loops.Count = 0;
        LocalBase = LocalTop = Depth = 0;
        Caught.Clear();
        Recent.Clear();
        Trial = null;
        LastMatch = null;
        Chart = null;
        LogFields.Clear();
        LogFid = null;
        Redirect = null;
        Mount = null;
        Programs = null;
        Escaper = null;
        Request = null;
        CommandStatus = 0;
        Errno = 0;
        Held = 0;
        Deadline = long.MaxValue;
        Clock = null;
        Outside = false;
        Later.Clear();
        Scopes.Clear();
        Given.Clear();
        Unwinding = false;
        Seals = null;
        PackageFolder = null;
        Scope = null;
        Attempt = null;
        Awaiting = null;
        AwaitingPackage = false;
        Wait = Wait.None;
        Ready = null;
        Pending = null;
        Awakened = false;
        Joining = null;
        Waits = null;
        Group = null;
        Inner = null;
    }
}

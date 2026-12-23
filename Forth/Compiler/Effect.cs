namespace Forth;

internal class Effect(int takes, int leaves, int floatsTaken = 0, int floatsLeft = 0, bool floats = false, Effect? otherwise = null) {
    public static readonly Effect Unknown = new(0, 0);
    public static readonly Effect Ends = new(0, 0);
    public static readonly Effect Jump = new(0, 0);
    public static readonly Effect None = new(0, 0);
    public static readonly Effect Push = new(0, 1);
    public static readonly Effect Nonzero = new(0, 1);
    public static readonly Effect PushPair = new(0, 2);
    public static readonly Effect Pop = new(1, 0);
    public static readonly Effect PopPair = new(2, 0);
    public static readonly Effect PushFloat = new(0, 0, 0, 1);
    public static readonly Effect Throws = new(1, 0);

    public int Takes => takes;
    public int Leaves => leaves;
    public int FloatsTaken => floatsTaken;
    public int FloatsLeft => floatsLeft;
    public bool Floats => floats;
    public int BigsTaken { get; init; }
    public Effect? Otherwise => otherwise;
    public bool Known => this != Unknown && this != Ends;

    public Effect Then(Effect next) {
        if (!next.Known) {
            return next;
        }

        if (next.Otherwise is not null) {
            return Unknown;
        }

        var depth = leaves - takes - next.Takes;
        var floats = floatsLeft - floatsTaken - next.FloatsTaken;
        var lowest = Math.Min(-takes, depth);
        var lowestFloats = Math.Min(-floatsTaken, floats);

        return new(-lowest, depth + next.Leaves - lowest, -lowestFloats, floats + next.FloatsLeft - lowestFloats);
    }
}

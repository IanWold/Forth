namespace Forth;

public static class Words { public static Dictionary<string, Func<Stack<double>, string?>> Dictionary = new() {
    
["print"] = static s => {
    if (!s.TryPeek(out var value)) {
        return "Print requires a value on the stack.";
    }
    
    Console.WriteLine(value);
    return null;
},

["+"] = static s => {
    if (!s.TryPop(out var first) || !s.TryPop(out var second)) {
        return "+ requires 2 values on the stack.";
    }

    s.Push(first + second);
    return null;
},

["-"] = static s => {
    if (!s.TryPop(out var first) || !s.TryPop(out var second)) {
        return "- requires 2 values on the stack.";
    }

    s.Push(first - second);
    return null;
},

["*"] = static s => {
    if (!s.TryPop(out var first) || !s.TryPop(out var second)) {
        return "* requires 2 values on the stack.";
    }

    s.Push(first * second);
    return null;
},

["/"] = static s => {
    if (!s.TryPop(out var first) || !s.TryPop(out var second)) {
        return "/ requires 2 values on the stack.";
    }

    if (second == 0) {
        return "Cannot divide by 0.";
    }

    s.Push(first / second);
    return null;
}

};}

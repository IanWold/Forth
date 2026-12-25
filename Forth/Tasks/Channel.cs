using System.Diagnostics.CodeAnalysis;

namespace Forth;

internal class Channel(long capacity) {
    private readonly Queue<Message> buffer = [];
    private readonly List<Message> waiting = [];
    private int held;

    public bool? Strings { get; set; }
    public bool Closed { get; private set; }
    public Clock? Clock { get; private init; }
    public bool Timed { get; private init; }
    public long Period { get; private init; }
    public long Due { get; private set; } = long.MaxValue;
    public bool Listening { get; private init; }

    public bool Ready {
        get {
            Tick();

            return buffer.Count > 0 || waiting.Count > 0 || Closed || Volatile.Read(ref held) != 0;
        }
    }

    public static Channel Timer(Clock? clock, long due, long period) {
        var channel = new Channel(1) { Clock = clock, Timed = true, Period = period, Due = due, Strings = false };

        clock?.Channels.Add(channel);

        return channel;
    }

    public static Channel ForSignals() =>
        new(1) { Listening = true, Strings = false };

    public bool Hold(int signal) =>
        Interlocked.CompareExchange(ref held, signal, 0) == 0;

    public bool Offer(Message message) {
        if (waiting.Count == 0 && buffer.Count < capacity) {
            message.Accepted = true;
            buffer.Enqueue(message);

            return true;
        }

        waiting.Add(message);

        return false;
    }

    public void Withdraw(Message message) =>
        waiting.Remove(message);

    public bool TryTake([MaybeNullWhen(false)] out Message message) {
        if (Listening) {
            var signal = Interlocked.Exchange(ref held, 0);

            message = signal == 0 ? null : new Message(signal, null) { Accepted = true };

            return message is not null;
        }

        Tick();

        if (buffer.TryDequeue(out message)) {
            if (!Closed && waiting.Count > 0) {
                buffer.Enqueue(Accept());
            }

            return true;
        }

        if (Closed || waiting.Count == 0) {
            return false;
        }

        message = Accept();

        return true;
    }

    public void Close() {
        Tick();

        Closed = true;
        Due = long.MaxValue;
    }

    private void Tick() {
        if (Due == long.MaxValue) {
            return;
        }

        var now = Forth.Clock.Now(Clock);

        if (now < Due) {
            return;
        }

        if (buffer.Count == 0) {
            buffer.Enqueue(new Message(Forth.Clock.Seconds(Clock, Due), null) { Accepted = true });
        }

        if (Period == 0) {
            Closed = true;
            Due = long.MaxValue;
        }
        else {
            Due += ((now - Due) / Period + 1) * Period;
        }
    }

    private Message Accept() {
        var message = waiting[0];

        waiting.RemoveAt(0);
        message.Accepted = true;

        return message;
    }
}

using System.Diagnostics.CodeAnalysis;

namespace Forth;

public class Channel(long capacity) {
    private readonly Queue<Message> buffer = [];
    private readonly List<Message> waiting = [];

    public bool? Strings { get; set; }
    public bool Closed { get; private set; }
    public bool Ready => buffer.Count > 0 || waiting.Count > 0 || Closed;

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

    public void Close() =>
        Closed = true;

    private Message Accept() {
        var message = waiting[0];
        
        waiting.RemoveAt(0);
        message.Accepted = true;

        return message;
    }
}

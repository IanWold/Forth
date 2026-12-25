namespace Forth;

internal class HashFid(string name, Func<Hasher> make) : Fid {
    private readonly Hasher hasher = make();

    public string Name => name;

    public Hasher Hasher => hasher;

    public override bool CanWrite => true;

    public override void Write(ReadOnlySpan<long> text) {
        for (var i = 0; i < text.Length; i++) {
            if (text[i] is < 0 or > 255) {
                throw new Interruption(new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255, not {text[i]} at index {i}, so use >UTF8 first, or OPEN-TEXT, for text."));
            }
        }

        Span<byte> bytes = stackalloc byte[256];

        while (!text.IsEmpty) {
            var count = Math.Min(text.Length, bytes.Length);

            for (var i = 0; i < count; i++) {
                bytes[i] = (byte)text[i];
            }

            hasher.Append(bytes[..count]);
            text = text[count..];
        }
    }

    public override void WriteBytes(ReadOnlySpan<byte> bytes) =>
        hasher.Append(bytes);

    public byte[] Sum() {
        var copy = make();

        copy.CopyFrom(hasher);

        return copy.Finish();
    }
}

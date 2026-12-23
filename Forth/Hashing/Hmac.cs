namespace Forth;

internal class Hmac {
    private readonly Digest inner;
    private readonly Digest outer;
    private readonly Digest innerStart;
    private readonly Digest outerStart;

    public Hmac(Func<Digest> make, ReadOnlySpan<byte> key) {
        inner = make();
        outer = make();
        innerStart = make();
        outerStart = make();

        var pad = new byte[inner.BlockSize];

        if (key.Length > pad.Length) {
            make().Hash(key).CopyTo(pad, 0);
        }
        else {
            key.CopyTo(pad);
        }

        for (var i = 0; i < pad.Length; i++) {
            pad[i] ^= 0x36;
        }

        innerStart.Append(pad);

        for (var i = 0; i < pad.Length; i++) {
            pad[i] ^= 0x36 ^ 0x5C;
        }

        outerStart.Append(pad);
    }

    public int Size => inner.Size;

    public void Sign(ReadOnlySpan<byte> message, Span<byte> mac) {
        inner.CopyFrom(innerStart);
        inner.Append(message);
        inner.Finish(mac);

        outer.CopyFrom(outerStart);
        outer.Append(mac[..Size]);
        outer.Finish(mac);
    }
}

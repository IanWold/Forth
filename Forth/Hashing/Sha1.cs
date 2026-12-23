using System.Buffers.Binary;
using System.Numerics;

namespace Forth;

internal class Sha1() : Digest(64, 20) {
    private readonly uint[] hash = [0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476, 0xc3d2e1f0];
    private readonly uint[] schedule = new uint[80];

    protected override void Compress(ReadOnlySpan<byte> data) {
        var w = schedule;

        for (var i = 0; i < 16; i++) {
            w[i] = BinaryPrimitives.ReadUInt32BigEndian(data[(i * 4)..]);
        }

        for (var i = 16; i < 80; i++) {
            w[i] = BitOperations.RotateLeft(w[i - 3] ^ w[i - 8] ^ w[i - 14] ^ w[i - 16], 1);
        }

        var (a, b, c, d, e) = (hash[0], hash[1], hash[2], hash[3], hash[4]);

        for (var i = 0; i < 80; i++) {
            uint mixed;
            uint round;

            if (i < 20) {
                mixed = (b & c) | (~b & d);
                round = 0x5a827999;
            }
            else if (i < 40) {
                mixed = b ^ c ^ d;
                round = 0x6ed9eba1;
            }
            else if (i < 60) {
                mixed = (b & c) | (b & d) | (c & d);
                round = 0x8f1bbcdc;
            }
            else {
                mixed = b ^ c ^ d;
                round = 0xca62c1d6;
            }

            var t = BitOperations.RotateLeft(a, 5) + mixed + e + round + w[i];

            (e, d, c, b, a) = (d, c, BitOperations.RotateLeft(b, 30), a, t);
        }

        hash[0] += a;
        hash[1] += b;
        hash[2] += c;
        hash[3] += d;
        hash[4] += e;
    }

    protected override void Write(Span<byte> digest) {
        for (var i = 0; i < hash.Length; i++) {
            BinaryPrimitives.WriteUInt32BigEndian(digest[(i * 4)..], hash[i]);
        }
    }

    protected override void CopyState(Digest other) =>
        ((Sha1)other).hash.CopyTo(hash, 0);
}

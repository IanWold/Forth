using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using ArmSha1 = System.Runtime.Intrinsics.Arm.Sha1;

namespace Forth;

internal class Sha1() : Digest(64, 20) {
    private readonly uint[] hash = [0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476, 0xc3d2e1f0];
    private readonly uint[] schedule = new uint[80];

    protected override void Compress(ReadOnlySpan<byte> data) {
        if (ArmSha1.IsSupported) {
            CompressWithArm(data);

            return;
        }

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

    private void CompressWithArm(ReadOnlySpan<byte> data) {
        var abcd = Vector128.Create(hash);
        var e = Vector64.CreateScalar(hash[4]);
        var w0 = AdvSimd.ReverseElement8(Vector128.Create(data).AsUInt32());
        var w1 = AdvSimd.ReverseElement8(Vector128.Create(data[16..]).AsUInt32());
        var w2 = AdvSimd.ReverseElement8(Vector128.Create(data[32..]).AsUInt32());
        var w3 = AdvSimd.ReverseElement8(Vector128.Create(data[48..]).AsUInt32());

        for (var i = 0; i < 20; i++) {
            var next = ArmSha1.FixedRotate(abcd.GetLower());

            abcd = (i / 5) switch {
                0 => ArmSha1.HashUpdateChoose(abcd, e, w0 + Vector128.Create(0x5a827999u)),
                1 => ArmSha1.HashUpdateParity(abcd, e, w0 + Vector128.Create(0x6ed9eba1u)),
                2 => ArmSha1.HashUpdateMajority(abcd, e, w0 + Vector128.Create(0x8f1bbcdcu)),
                _ => ArmSha1.HashUpdateParity(abcd, e, w0 + Vector128.Create(0xca62c1d6u)),
            };

            e = next;
            (w0, w1, w2, w3) = (w1, w2, w3, ArmSha1.ScheduleUpdate1(ArmSha1.ScheduleUpdate0(w0, w1, w2), w3));
        }

        (abcd + Vector128.Create(hash)).CopyTo(hash);
        hash[4] += e.ToScalar();
    }

    protected override void Write(Span<byte> digest) {
        for (var i = 0; i < hash.Length; i++) {
            BinaryPrimitives.WriteUInt32BigEndian(digest[(i * 4)..], hash[i]);
        }
    }

    protected override void CopyState(Digest other) =>
        ((Sha1)other).hash.CopyTo(hash, 0);
}

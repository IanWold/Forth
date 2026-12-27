using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using ArmSha256 = System.Runtime.Intrinsics.Arm.Sha256;

namespace Forth;

internal class Sha256() : Digest(64, 32) {
    private static readonly uint[] Rounds = [
        0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
        0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
        0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
        0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
        0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
        0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
        0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
        0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
    ];

    private readonly uint[] hash = [0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19];
    private readonly uint[] schedule = new uint[64];

    protected override void Compress(ReadOnlySpan<byte> data) {
        if (ArmSha256.IsSupported) {
            CompressWithArm(data);

            return;
        }

        var w = schedule;

        for (var i = 0; i < 16; i++) {
            w[i] = BinaryPrimitives.ReadUInt32BigEndian(data[(i * 4)..]);
        }

        for (var i = 16; i < 64; i++) {
            var s0 = BitOperations.RotateRight(w[i - 15], 7) ^ BitOperations.RotateRight(w[i - 15], 18) ^ (w[i - 15] >> 3);
            var s1 = BitOperations.RotateRight(w[i - 2], 17) ^ BitOperations.RotateRight(w[i - 2], 19) ^ (w[i - 2] >> 10);

            w[i] = w[i - 16] + s0 + w[i - 7] + s1;
        }

        var (a, b, c, d, e, f, g, h) = (hash[0], hash[1], hash[2], hash[3], hash[4], hash[5], hash[6], hash[7]);

        for (var i = 0; i < 64; i++) {
            var t1 = h + (BitOperations.RotateRight(e, 6) ^ BitOperations.RotateRight(e, 11) ^ BitOperations.RotateRight(e, 25)) + ((e & f) ^ (~e & g)) + Rounds[i] + w[i];
            var t2 = (BitOperations.RotateRight(a, 2) ^ BitOperations.RotateRight(a, 13) ^ BitOperations.RotateRight(a, 22)) + ((a & b) ^ (a & c) ^ (b & c));

            (h, g, f, e, d, c, b, a) = (g, f, e, d + t1, c, b, a, t1 + t2);
        }

        hash[0] += a;
        hash[1] += b;
        hash[2] += c;
        hash[3] += d;
        hash[4] += e;
        hash[5] += f;
        hash[6] += g;
        hash[7] += h;
    }

    private void CompressWithArm(ReadOnlySpan<byte> data) {
        var abcd = Vector128.Create(hash);
        var efgh = Vector128.Create(hash, 4);
        var w0 = AdvSimd.ReverseElement8(Vector128.Create(data).AsUInt32());
        var w1 = AdvSimd.ReverseElement8(Vector128.Create(data[16..]).AsUInt32());
        var w2 = AdvSimd.ReverseElement8(Vector128.Create(data[32..]).AsUInt32());
        var w3 = AdvSimd.ReverseElement8(Vector128.Create(data[48..]).AsUInt32());

        for (var i = 0; i < 64; i += 4) {
            var wk = w0 + Vector128.Create(Rounds, i);
            var before = abcd;

            abcd = ArmSha256.HashUpdate1(abcd, efgh, wk);
            efgh = ArmSha256.HashUpdate2(efgh, before, wk);
            (w0, w1, w2, w3) = (w1, w2, w3, ArmSha256.ScheduleUpdate1(ArmSha256.ScheduleUpdate0(w0, w1), w2, w3));
        }

        (abcd + Vector128.Create(hash)).CopyTo(hash);
        (efgh + Vector128.Create(hash, 4)).CopyTo(hash, 4);
    }

    protected override void Write(Span<byte> digest) {
        for (var i = 0; i < hash.Length; i++) {
            BinaryPrimitives.WriteUInt32BigEndian(digest[(i * 4)..], hash[i]);
        }
    }

    protected override void CopyState(Digest other) =>
        ((Sha256)other).hash.CopyTo(hash, 0);
}

using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace StegoKit.Core;

/// <summary>
/// Permutasi pseudo-acak atas [0, n) dari password (Feistel + cycle-walking).
/// Prefix-stable: Positions(k) selalu sama dengan k elemen pertama Positions(m), m >= k,
/// sehingga header bisa dibaca dulu tanpa tahu panjang pesan. Memori hanya O(k).
/// </summary>
public sealed class Scrambler
{
    private const int Rounds = 6;
    private const ulong Gold = 0x9E3779B97F4A7C15UL;

    private readonly long _n;
    private readonly int _half;
    private readonly ulong _mask;
    private readonly ulong[] _keys = new ulong[Rounds];

    public Scrambler(long n, string? password)
    {
        if (n < 1) throw new ArgumentOutOfRangeException(nameof(n));
        _n = n;
        int bits = n > 1 ? Math.Max(2, 64 - BitOperations.LeadingZeroCount((ulong)(n - 1))) : 2;
        if ((bits & 1) == 1) bits++;
        _half = bits / 2;
        _mask = (1UL << _half) - 1;

        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(
            "stegokit-pos\0" + (password ?? "").Normalize(NormalizationForm.FormKC)));
        for (int r = 0; r < Rounds; r++)
            _keys[r] = BinaryPrimitives.ReadUInt64BigEndian(digest.AsSpan((r % 4) * 8)) ^ ((ulong)(r + 1) * Gold);
    }

    private ulong F(ulong x, ulong k)
    {
        unchecked
        {
            x ^= k;
            x *= 0xBF58476D1CE4E5B9UL;
            x ^= x >> 31;
            x *= 0x94D049BB133111EBUL;
            x ^= x >> 29;
            return x & _mask;
        }
    }

    private ulong Permute(ulong x)
    {
        ulong left = x >> _half, right = x & _mask;
        foreach (var k in _keys)
            (left, right) = (right, left ^ F(right, k));
        return (left << _half) | right;
    }

    /// <summary>Posisi ke-i (0-based), selalu dalam [0, n).</summary>
    public long PositionAt(long i)
    {
        ulong x = (ulong)i;
        do { x = Permute(x); } while (x >= (ulong)_n);
        return (long)x;
    }

    public long[] Positions(int count)
    {
        if (count > _n) throw new StegoException(StegoError.Capacity, "Jumlah posisi melebihi kapasitas media.");
        var result = new long[count];
        for (int i = 0; i < count; i++) result[i] = PositionAt(i);
        return result;
    }
}

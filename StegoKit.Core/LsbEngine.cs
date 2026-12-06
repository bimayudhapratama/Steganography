namespace StegoKit.Core;

/// <summary>
/// Letak bit di dalam buffer: byte ke-i = Base + (i / Group) * Stride + (i % Group).
///   piksel 32-bit (B,G,R,A) : Group = 3, Stride = 4  (alpha dilewati)
///   WAV PCM                 : Group = 1, Stride = byte per sampel (byte paling tidak signifikan)
/// </summary>
internal readonly record struct Carrier(byte[] Buf, long Base, int Group, int Stride, long Slots)
{
    public int IndexOf(long i) => (int)(Base + (i / Group) * Stride + (i % Group));
}

internal static class LsbEngine
{
    public static long CapacityBytes(long slots, int lsb, bool encrypted) =>
        Math.Max(0, slots * lsb / 8 - FrameCodec.Overhead(encrypted));

    public static void CheckLsb(int lsb, bool allowAuto)
    {
        if (lsb < (allowAuto ? 0 : 1) || lsb > 4)
            throw new ArgumentOutOfRangeException(nameof(lsb), "LSB harus " + (allowAuto ? "0 (otomatis) atau 1..4." : "1..4."));
    }

    public static void Embed(Carrier c, byte[] frame, string? password, int lsb)
    {
        long nbits = frame.Length * 8L;
        long nslots = (nbits + lsb - 1) / lsb;
        if (nslots > c.Slots)
            throw new StegoException(StegoError.Capacity,
                $"Pesan terlalu besar: butuh {frame.Length:N0} byte, kapasitas media sekitar {c.Slots * lsb / 8:N0} byte pada LSB={lsb}.");

        var scr = new Scrambler(c.Slots, password);
        int keep = 0xFF ^ ((1 << lsb) - 1);
        for (long s = 0; s < nslots; s++)
        {
            int v = 0;
            for (int j = 0; j < lsb; j++)
            {
                long bi = s * lsb + j;
                int bit = bi < nbits ? (frame[(int)(bi >> 3)] >> (7 - (int)(bi & 7))) & 1 : 0;
                v = (v << 1) | bit;
            }
            int idx = c.IndexOf(scr.PositionAt(s));
            c.Buf[idx] = (byte)((c.Buf[idx] & keep) | v);
        }
    }

    public static byte[] ExtractFrame(Carrier c, string? password, int lsb)
    {
        if (c.Slots * lsb < FrameCodec.MinFrameLen * 8L) throw FrameCodec.NoMessage();
        var scr = new Scrambler(c.Slots, password);

        int headSlots = (FrameCodec.HeaderLen * 8 + lsb - 1) / lsb;
        var head = Read(c, scr, headSlots, lsb, FrameCodec.HeaderLen);
        var h = FrameCodec.ParseHeader(head);

        long slots = ((long)h.TotalLen * 8 + lsb - 1) / lsb;
        if (slots > c.Slots) throw FrameCodec.NoMessage();
        return Read(c, scr, (int)slots, lsb, h.TotalLen);
    }

    /// <summary>lsb = 0 -> coba 1..4.</summary>
    public static byte[] ExtractAuto(Carrier c, string? password, int lsb)
    {
        if (lsb != 0) return ExtractFrame(c, password, lsb);
        StegoException? last = null;
        for (int cand = 1; cand <= 4; cand++)
        {
            try { return ExtractFrame(c, password, cand); }
            catch (StegoException ex) when (ex.Error == StegoError.NoMessage) { last = ex; }
        }
        throw last ?? FrameCodec.NoMessage();
    }

    private static byte[] Read(Carrier c, Scrambler scr, int slotCount, int lsb, int nbytes)
    {
        var outBuf = new byte[nbytes];
        long nbits = nbytes * 8L;
        int mask = (1 << lsb) - 1;
        for (int s = 0; s < slotCount; s++)
        {
            int v = c.Buf[c.IndexOf(scr.PositionAt(s))] & mask;
            for (int j = 0; j < lsb; j++)
            {
                long bi = (long)s * lsb + j;
                if (bi >= nbits) break;
                if (((v >> (lsb - 1 - j)) & 1) == 1)
                    outBuf[(int)(bi >> 3)] |= (byte)(1 << (7 - (int)(bi & 7)));
            }
        }
        return outBuf;
    }
}

using System.Buffers.Binary;
using System.Text;

namespace StegoKit.Core;

/// <summary>
/// API utama. Bekerja pada buffer byte, jadi tidak bergantung pada pustaka gambar/audio tertentu.
/// Untuk gambar WinForms gunakan BitmapStego (proyek StegoKit.App).
/// </summary>
public static class Stego
{
    // ---------------------------------------------------------------------
    // Piksel 32-bit (urutan B,G,R,A atau R,G,B,A; alpha tidak disentuh)
    // ---------------------------------------------------------------------
    private static Carrier PixelCarrier(byte[] px, int width, int height)
    {
        if (width <= 0 || height <= 0 || px.Length < (long)width * height * 4)
            throw new ArgumentException("Buffer piksel harus 32-bit (4 byte per piksel) dan sesuai ukuran gambar.");
        return new Carrier(px, 0, 3, 4, (long)width * height * 3);
    }

    /// <summary>Kapasitas pesan (byte) untuk gambar berukuran width x height.</summary>
    public static long PixelCapacity(int width, int height, int lsb = 1, bool encrypted = true)
    {
        LsbEngine.CheckLsb(lsb, false);
        return LsbEngine.CapacityBytes((long)width * height * 3, lsb, encrypted);
    }

    /// <summary>Menyisipkan pesan ke buffer piksel (diubah di tempat).</summary>
    public static void HideInPixels(byte[] pixels, int width, int height, Payload payload,
        string? password = null, int lsb = 1)
    {
        LsbEngine.CheckLsb(lsb, false);
        LsbEngine.Embed(PixelCarrier(pixels, width, height), FrameCodec.Build(payload, password), password, lsb);
    }

    /// <summary>Membaca pesan dari buffer piksel. lsb = 0 -> coba 1..4 otomatis.</summary>
    public static Payload RevealFromPixels(byte[] pixels, int width, int height,
        string? password = null, int lsb = 0)
    {
        LsbEngine.CheckLsb(lsb, true);
        return FrameCodec.Open(LsbEngine.ExtractAuto(PixelCarrier(pixels, width, height), password, lsb), password);
    }

    // ---------------------------------------------------------------------
    // WAV PCM 8/16/24/32-bit (LSB pada byte paling tidak signifikan tiap sampel)
    // ---------------------------------------------------------------------
    private static Carrier WavCarrier(byte[] wav)
    {
        if (wav.Length < 44 || !Ascii(wav, 0, "RIFF") || !Ascii(wav, 8, "WAVE"))
            throw new StegoException(StegoError.Unsupported, "Bukan file WAV yang valid.");

        int pos = 12, tag = 0, bits = 0;
        long start = -1, length = 0;
        while (pos + 8 <= wav.Length)
        {
            string id = Encoding.ASCII.GetString(wav, pos, 4);
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(wav.AsSpan(pos + 4));
            if (id == "fmt " && pos + 8 + 16 <= wav.Length)
            {
                tag = BinaryPrimitives.ReadUInt16LittleEndian(wav.AsSpan(pos + 8));
                bits = BinaryPrimitives.ReadUInt16LittleEndian(wav.AsSpan(pos + 22));
                if (tag == 0xFFFE && size >= 26 && pos + 8 + 26 <= wav.Length)
                    tag = BinaryPrimitives.ReadUInt16LittleEndian(wav.AsSpan(pos + 8 + 24));
            }
            else if (id == "data")
            {
                start = pos + 8;
                length = Math.Min(size, wav.Length - start);
                break;
            }
            pos = (int)Math.Min((long)wav.Length, pos + 8L + size + (size & 1));
        }

        if (start < 0) throw new StegoException(StegoError.Unsupported, "Chunk data WAV tidak ditemukan.");
        if (tag != 1 || bits is not (8 or 16 or 24 or 32))
            throw new StegoException(StegoError.Unsupported, "Hanya WAV PCM 8/16/24/32-bit yang didukung.");
        int bps = bits / 8;
        return new Carrier(wav, start, 1, bps, length / bps);
    }

    private static bool Ascii(byte[] b, int off, string s) =>
        Encoding.ASCII.GetString(b, off, s.Length) == s;

    public static long WavCapacity(byte[] wav, int lsb = 1, bool encrypted = true)
    {
        LsbEngine.CheckLsb(lsb, false);
        return LsbEngine.CapacityBytes(WavCarrier(wav).Slots, lsb, encrypted);
    }

    /// <summary>Mengembalikan salinan WAV yang berisi pesan (input tidak diubah).</summary>
    public static byte[] HideInWav(byte[] wav, Payload payload, string? password = null, int lsb = 1)
    {
        LsbEngine.CheckLsb(lsb, false);
        var copy = (byte[])wav.Clone();
        LsbEngine.Embed(WavCarrier(copy), FrameCodec.Build(payload, password), password, lsb);
        return copy;
    }

    public static Payload RevealFromWav(byte[] wav, string? password = null, int lsb = 0)
    {
        LsbEngine.CheckLsb(lsb, true);
        return FrameCodec.Open(LsbEngine.ExtractAuto(WavCarrier(wav), password, lsb), password);
    }

    // ---------------------------------------------------------------------
    // Append: untuk format apa pun (PDF, ZIP, MP3, MP4, ...). Mudah ditemukan;
    // keamanan hanya bertumpu pada password. Hilang jika file disimpan ulang.
    // ---------------------------------------------------------------------
    private static readonly byte[] TrailerMagic = "STGNEND1"u8.ToArray();
    private const int TrailerLen = 16;

    public static byte[] HideAppend(byte[] file, Payload payload, string? password = null)
    {
        byte[] frame = FrameCodec.Build(payload, password);
        byte[] result = new byte[file.Length + frame.Length + TrailerLen];
        file.CopyTo(result, 0);
        frame.CopyTo(result, file.Length);
        TrailerMagic.CopyTo(result, file.Length + frame.Length);
        BinaryPrimitives.WriteInt64BigEndian(result.AsSpan(file.Length + frame.Length + 8), frame.Length);
        return result;
    }

    public static bool HasAppended(byte[] file)
    {
        if (file.Length < TrailerLen + FrameCodec.MinFrameLen) return false;
        return file.AsSpan(file.Length - TrailerLen, 8).SequenceEqual(TrailerMagic);
    }

    public static Payload RevealAppend(byte[] file, string? password = null)
    {
        if (!HasAppended(file)) throw FrameCodec.NoMessage();
        long len = BinaryPrimitives.ReadInt64BigEndian(file.AsSpan(file.Length - 8));
        if (len < FrameCodec.MinFrameLen || len > file.Length - TrailerLen) throw FrameCodec.NoMessage();
        return FrameCodec.Open(file.AsSpan(file.Length - TrailerLen - (int)len, (int)len).ToArray(), password);
    }
}

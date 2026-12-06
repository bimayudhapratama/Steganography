using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace StegoKit.Core;

/// <summary>
/// Format frame biner:
///   HEADER(37) = "STGN" | flags(1) | salt(16) | nonce(12) | bodyLen(4, big-endian)
///   BODY       = [kind | nameLen(2) | name | data] -> (deflate) -> (AES-256-GCM, header sebagai AAD)
///   TAIL(4)    = SHA-256(header + body)[0..3]
/// Kunci dari PBKDF2-HMAC-SHA256. (Tidak kompatibel dengan versi Python/Godot.)
/// </summary>
public static class FrameCodec
{
    private static readonly byte[] Magic = "STGN"u8.ToArray();
    private const int SaltLen = 16, NonceLen = 12, TagLen = 16, TailLen = 4;
    public const int HeaderLen = 4 + 1 + SaltLen + NonceLen + 4; // 37
    public const int MinFrameLen = HeaderLen + TailLen;
    public const int Pbkdf2Iterations = 200_000;
    private const byte FlagEncrypted = 1, FlagCompressed = 2;
    private const long MaxDecompressed = 1L << 30; // pelindung "zip bomb"
    private const int MaxBody = 1 << 30;

    /// <summary>Overhead konservatif (byte) di luar isi pesan.</summary>
    public static int Overhead(bool encrypted) => HeaderLen + TailLen + 3 + (encrypted ? TagLen : 0);

    public readonly record struct Header(byte Flags, byte[] Salt, byte[] Nonce, int BodyLen)
    {
        public bool Encrypted => (Flags & FlagEncrypted) != 0;
        public bool Compressed => (Flags & FlagCompressed) != 0;
        public int TotalLen => HeaderLen + BodyLen + TailLen;
    }

    // ------------------------------------------------------------------
    public static byte[] Build(Payload payload, string? password)
    {
        byte[] name = Encoding.UTF8.GetBytes(payload.Name);
        if (name.Length > ushort.MaxValue) name = name[..ushort.MaxValue];

        byte[] inner = new byte[3 + name.Length + payload.Data.Length];
        inner[0] = (byte)payload.Kind;
        BinaryPrimitives.WriteUInt16BigEndian(inner.AsSpan(1), (ushort)name.Length);
        name.CopyTo(inner, 3);
        payload.Data.CopyTo(inner, 3 + name.Length);

        byte flags = 0;
        byte[] packed = Deflate(inner);
        if (packed.Length < inner.Length)
        {
            inner = packed;
            flags |= FlagCompressed;
        }

        bool encrypt = !string.IsNullOrEmpty(password);
        if (encrypt) flags |= FlagEncrypted;

        byte[] salt = RandomNumberGenerator.GetBytes(SaltLen);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceLen);
        int bodyLen = inner.Length + (encrypt ? TagLen : 0);

        byte[] frame = new byte[HeaderLen + bodyLen + TailLen];
        Magic.CopyTo(frame, 0);
        frame[4] = flags;
        salt.CopyTo(frame, 5);
        nonce.CopyTo(frame, 5 + SaltLen);
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(HeaderLen - 4), (uint)bodyLen);

        if (encrypt)
        {
            byte[] key = DeriveKey(password!, salt);
            using var gcm = new AesGcm(key, TagLen);
            var cipher = new byte[inner.Length];
            var tag = new byte[TagLen];
            gcm.Encrypt(nonce, inner, cipher, tag, frame.AsSpan(0, HeaderLen));
            cipher.CopyTo(frame, HeaderLen);
            tag.CopyTo(frame, HeaderLen + cipher.Length);
        }
        else
        {
            inner.CopyTo(frame, HeaderLen);
        }

        WriteTail(frame, HeaderLen + bodyLen);
        return frame;
    }

    public static Header ParseHeader(ReadOnlySpan<byte> head)
    {
        if (head.Length < HeaderLen || !head[..4].SequenceEqual(Magic))
            throw NoMessage();
        byte flags = head[4];
        if ((flags & ~(FlagEncrypted | FlagCompressed)) != 0) throw NoMessage();
        uint len = BinaryPrimitives.ReadUInt32BigEndian(head[(HeaderLen - 4)..]);
        if (len > MaxBody) throw NoMessage();
        return new Header(flags, head.Slice(5, SaltLen).ToArray(),
            head.Slice(5 + SaltLen, NonceLen).ToArray(), (int)len);
    }

    public static Payload Open(byte[] frame, string? password)
    {
        var h = ParseHeader(frame);
        if (frame.Length < h.TotalLen)
            throw new StegoException(StegoError.Corrupt, "Data pesan terpotong / rusak.");

        int tailAt = HeaderLen + h.BodyLen;
        var expect = SHA256.HashData(frame.AsSpan(0, tailAt));
        if (!frame.AsSpan(tailAt, TailLen).SequenceEqual(expect.AsSpan(0, TailLen)))
            throw new StegoException(StegoError.Corrupt,
                "Data pesan rusak (checksum tidak cocok). Media mungkin sudah dikompres ulang atau diedit.");

        byte[] body;
        if (h.Encrypted)
        {
            if (string.IsNullOrEmpty(password))
                throw new StegoException(StegoError.PasswordRequired, "Pesan ini dienkripsi. Masukkan password.");
            if (h.BodyLen < TagLen)
                throw new StegoException(StegoError.Corrupt, "Isi pesan tidak valid.");
            byte[] key = DeriveKey(password, h.Salt);
            int clen = h.BodyLen - TagLen;
            body = new byte[clen];
            try
            {
                using var gcm = new AesGcm(key, TagLen);
                gcm.Decrypt(h.Nonce, frame.AsSpan(HeaderLen, clen), frame.AsSpan(HeaderLen + clen, TagLen),
                    body, frame.AsSpan(0, HeaderLen));
            }
            catch (CryptographicException)
            {
                throw new StegoException(StegoError.WrongPassword, "Password salah atau data rusak.");
            }
        }
        else
        {
            body = frame.AsSpan(HeaderLen, h.BodyLen).ToArray();
        }

        if (h.Compressed) body = Inflate(body);

        if (body.Length < 3) throw new StegoException(StegoError.Corrupt, "Isi pesan tidak valid.");
        int nameLen = BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(1));
        if (body[0] > 1 || 3 + nameLen > body.Length)
            throw new StegoException(StegoError.Corrupt, "Isi pesan tidak valid.");
        string name = Encoding.UTF8.GetString(body, 3, nameLen);
        return new Payload((PayloadKind)body[0], name, body[(3 + nameLen)..]);
    }

    // ------------------------------------------------------------------
    internal static StegoException NoMessage() => new(StegoError.NoMessage,
        "Tidak ditemukan pesan tersembunyi (atau password / pengaturan LSB tidak sesuai).");

    private static void WriteTail(byte[] frame, int tailAt)
    {
        var hash = SHA256.HashData(frame.AsSpan(0, tailAt));
        hash.AsSpan(0, TailLen).CopyTo(frame.AsSpan(tailAt));
    }

    private static byte[] DeriveKey(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormKC)),
            salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, 32);

    private static byte[] Deflate(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var ds = new DeflateStream(ms, CompressionLevel.SmallestSize, leaveOpen: true))
            ds.Write(data);
        return ms.ToArray();
    }

    private static byte[] Inflate(byte[] data)
    {
        try
        {
            using var input = new MemoryStream(data);
            using var ds = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buf = new byte[81920];
            int n;
            while ((n = ds.Read(buf, 0, buf.Length)) > 0)
            {
                output.Write(buf, 0, n);
                if (output.Length > MaxDecompressed)
                    throw new StegoException(StegoError.Corrupt, "Data hasil dekompresi terlalu besar.");
            }
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            throw new StegoException(StegoError.Corrupt, "Dekompresi gagal: data rusak.");
        }
    }
}

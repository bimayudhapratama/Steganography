using StegoKit.Core;
using Xunit;

namespace StegoKit.Tests;

public class StegoTests
{
    private const string Secret = "Pesan rahasia — 你好 \U0001F512 dengan unicode!";

    private static byte[] RandomPixels(int w, int h, int seed, bool variableAlpha = false)
    {
        var px = new byte[w * h * 4];
        new Random(seed).NextBytes(px);
        for (int i = 0; i < w * h; i++) px[i * 4 + 3] = variableAlpha ? (byte)(i * 7 % 256) : (byte)255;
        return px;
    }

    private static byte[] MakeWav(int bits, int channels, int frames = 8000)
    {
        int bps = bits / 8;
        var data = new byte[frames * channels * bps];
        var rnd = new Random(bits);
        rnd.NextBytes(data);
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8.ToArray()); w.Write(36 + data.Length); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)channels);
        w.Write(22050); w.Write(22050 * channels * bps); w.Write((short)(channels * bps)); w.Write((short)bits);
        w.Write("data"u8.ToArray()); w.Write(data.Length); w.Write(data);
        return ms.ToArray();
    }

    // ----------------------------------------------------------------- frame
    [Fact]
    public void Frame_RoundTrip_PlainAndEncrypted()
    {
        var p = Payload.FromText(new string('x', 500) + Secret);
        foreach (string? pw in new string?[] { null, "kunci" })
        {
            var got = FrameCodec.Open(FrameCodec.Build(p, pw), pw);
            Assert.Equal(PayloadKind.Text, got.Kind);
            Assert.Equal(p.Text, got.Text);
        }
    }

    [Fact]
    public void Frame_WrongOrMissingPassword()
    {
        var frame = FrameCodec.Build(Payload.FromText("x"), "benar");
        Assert.Equal(StegoError.WrongPassword, Assert.Throws<StegoException>(() => FrameCodec.Open(frame, "salah")).Error);
        Assert.Equal(StegoError.PasswordRequired, Assert.Throws<StegoException>(() => FrameCodec.Open(frame, null)).Error);
    }

    [Fact]
    public void Frame_CorruptionDetected()
    {
        var frame = FrameCodec.Build(Payload.FromText("abcdef"), null);
        frame[^6] ^= 0xFF;
        Assert.Equal(StegoError.Corrupt, Assert.Throws<StegoException>(() => FrameCodec.Open(frame, null)).Error);
    }

    [Fact]
    public void Frame_FilePayload_KeepsNameAndBytes_EvenIncompressible()
    {
        var data = new byte[3000];
        new Random(1).NextBytes(data);
        var got = FrameCodec.Open(FrameCodec.Build(Payload.FromBytes("rahasia.bin", data), "k"), "k");
        Assert.Equal(PayloadKind.File, got.Kind);
        Assert.Equal("rahasia.bin", got.Name);
        Assert.Equal(data, got.Data);
    }

    [Fact]
    public void Frame_EmptyPayload()
    {
        var got = FrameCodec.Open(FrameCodec.Build(Payload.FromText(""), "k"), "k");
        Assert.Equal("", got.Text);
    }

    // ------------------------------------------------------------- scrambler
    [Fact]
    public void Scrambler_IsPermutation_AndPrefixStable()
    {
        foreach (int n in new[] { 1, 2, 7, 100, 1000, 4097 })
        {
            var full = new Scrambler(n, "pw").Positions(n);
            Assert.Equal(n, full.Distinct().Count());
            Assert.True(full.All(v => v >= 0 && v < n));
            int k = Math.Max(1, n / 3);
            Assert.Equal(full[..k], new Scrambler(n, "pw").Positions(k));
        }
    }

    [Fact]
    public void Scrambler_DifferentPassword_DifferentOrder()
    {
        Assert.NotEqual(new Scrambler(1000, "a").Positions(50), new Scrambler(1000, "b").Positions(50));
    }

    // ----------------------------------------------------------------- piksel
    [Fact]
    public void Pixels_RoundTrip_AllLsb_EncryptedAndPlain()
    {
        foreach (int lsb in new[] { 1, 2, 3, 4 })
            foreach (string? pw in new string?[] { null, "s3cret" })
            {
                var px = RandomPixels(96, 128, lsb);
                Stego.HideInPixels(px, 96, 128, Payload.FromText(Secret), pw, lsb);
                Assert.Equal(Secret, Stego.RevealFromPixels(px, 96, 128, pw).Text);   // lsb otomatis
                Assert.Equal(Secret, Stego.RevealFromPixels(px, 96, 128, pw, lsb).Text);
            }
    }

    [Fact]
    public void Pixels_AlphaUntouched_AndChangeBounded()
    {
        var original = RandomPixels(64, 64, 5, variableAlpha: true);
        var px = (byte[])original.Clone();
        Stego.HideInPixels(px, 64, 64, Payload.FromText(Secret), "p", 2);
        for (int i = 0; i < 64 * 64; i++)
        {
            Assert.Equal(original[i * 4 + 3], px[i * 4 + 3]);
            for (int c = 0; c < 3; c++)
                Assert.True(Math.Abs(original[i * 4 + c] - px[i * 4 + c]) <= 3);
        }
    }

    [Fact]
    public void Pixels_FilePayload_RoundTrip()
    {
        var data = new byte[4000];
        new Random(9).NextBytes(data);
        var px = RandomPixels(200, 200, 2);
        Stego.HideInPixels(px, 200, 200, Payload.FromBytes("a.pdf", data), "k");
        var got = Stego.RevealFromPixels(px, 200, 200, "k");
        Assert.Equal("a.pdf", got.Name);
        Assert.Equal(data, got.Data);
    }

    [Fact]
    public void Pixels_WrongPassword_FindsNothing()
    {
        var px = RandomPixels(64, 64, 4);
        Stego.HideInPixels(px, 64, 64, Payload.FromText("x"), "benar");
        Assert.Equal(StegoError.NoMessage, Assert.Throws<StegoException>(() => Stego.RevealFromPixels(px, 64, 64, "salah")).Error);
        Assert.Equal(StegoError.NoMessage, Assert.Throws<StegoException>(() => Stego.RevealFromPixels(px, 64, 64, null)).Error);
    }

    [Fact]
    public void Pixels_CleanImage_HasNoMessage()
    {
        var px = RandomPixels(64, 64, 6);
        Assert.Equal(StegoError.NoMessage, Assert.Throws<StegoException>(() => Stego.RevealFromPixels(px, 64, 64)).Error);
    }

    [Fact]
    public void Pixels_CapacityExceeded_AndCapacityIsSane()
    {
        var px = RandomPixels(16, 16, 7);
        var big = Payload.FromBytes("b", new byte[2000].Select((_, i) => (byte)(i * 31)).ToArray());
        Assert.Equal(StegoError.Capacity, Assert.Throws<StegoException>(() => Stego.HideInPixels(px, 16, 16, big)).Error);
        long cap = Stego.PixelCapacity(100, 100);
        Assert.True(cap > 3000 && cap < 100 * 100 * 3 / 8);
    }

    [Fact]
    public void Pixels_InvalidArguments()
    {
        Assert.Throws<ArgumentException>(() => Stego.HideInPixels(new byte[10], 16, 16, Payload.FromText("x")));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stego.HideInPixels(RandomPixels(16, 16, 1), 16, 16, Payload.FromText("x"), null, 5));
    }

    // -------------------------------------------------------------------- WAV
    [Fact]
    public void Wav_RoundTrip_8_16_24_32bit()
    {
        foreach (var (bits, ch) in new[] { (8, 1), (16, 2), (24, 1), (32, 2) })
        {
            var wav = MakeWav(bits, ch);
            var stego = Stego.HideInWav(wav, Payload.FromText(Secret), "pw", 2);
            Assert.Equal(Secret, Stego.RevealFromWav(stego, "pw").Text);
        }
    }

    [Fact]
    public void Wav_HeaderUnchanged_InputUntouched_SizeSame()
    {
        var wav = MakeWav(16, 2);
        var before = (byte[])wav.Clone();
        var stego = Stego.HideInWav(wav, Payload.FromText("halo"), null, 1);
        Assert.Equal(before, wav);
        Assert.Equal(wav.Length, stego.Length);
        Assert.Equal(wav[..44], stego[..44]);
    }

    [Fact]
    public void Wav_Invalid_IsRejected()
    {
        var junk = new byte[200];
        new Random(4).NextBytes(junk);
        Assert.Equal(StegoError.Unsupported, Assert.Throws<StegoException>(() => Stego.HideInWav(junk, Payload.FromText("x"))).Error);
    }

    // ----------------------------------------------------------------- append
    [Fact]
    public void Append_PdfLikeFile_RoundTrip_KeepsOriginalIntact()
    {
        var pdf = new byte[1200];
        new Random(8).NextBytes(pdf);
        var withMsg = Stego.HideAppend(pdf, Payload.FromText("tempel"), "pw");
        Assert.True(Stego.HasAppended(withMsg));
        Assert.False(Stego.HasAppended(pdf));
        Assert.Equal(pdf, withMsg[..pdf.Length]);
        Assert.Equal("tempel", Stego.RevealAppend(withMsg, "pw").Text);
        Assert.Equal(StegoError.WrongPassword, Assert.Throws<StegoException>(() => Stego.RevealAppend(withMsg, "salah")).Error);
        Assert.Equal(StegoError.NoMessage, Assert.Throws<StegoException>(() => Stego.RevealAppend(pdf)).Error);
    }
}

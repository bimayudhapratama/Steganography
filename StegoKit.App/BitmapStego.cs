using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using StegoKit.Core;

namespace StegoKit.App;

/// <summary>
/// Jembatan antara file gambar (System.Drawing / WinForms) dan Stego (buffer piksel).
/// Letakkan file ini di proyek StegoKit.App (Windows Forms App, net8.0-windows / net10.0-windows).
/// Keluaran selalu PNG (lossless); JPEG tidak dipakai sebagai keluaran karena kompresinya merusak bit tersembunyi.
/// </summary>
public static class BitmapStego
{
    /// <summary>Kapasitas pesan (byte) gambar pada path tersebut.</summary>
    public static long Capacity(string imagePath, int lsb = 1, bool encrypted = true)
    {
        var (_, w, h) = Load(imagePath);
        return Stego.PixelCapacity(w, h, lsb, encrypted);
    }

    /// <summary>
    /// Menyisipkan pesan ke gambar dan menyimpannya sebagai PNG. Mengembalikan path hasil.
    /// Hasil dibaca ulang untuk verifikasi; bila gagal file dihapus dan exception dilempar.
    /// </summary>
    public static string Hide(string coverPath, string outputPath, Payload payload,
        string? password = null, int lsb = 1)
    {
        outputPath = Path.ChangeExtension(outputPath, ".png");
        if (string.Equals(Path.GetFullPath(coverPath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("File keluaran tidak boleh sama dengan file cover.");

        var (pixels, w, h) = Load(coverPath);
        Stego.HideInPixels(pixels, w, h, payload, password, lsb);
        Save(pixels, w, h, outputPath);

        try
        {
            var (back, bw, bh) = Load(outputPath);
            var check = Stego.RevealFromPixels(back, bw, bh, password, lsb);
            if (check.Name != payload.Name || !check.Data.AsSpan().SequenceEqual(payload.Data))
                throw new StegoException(StegoError.Corrupt, "Verifikasi gagal: data hasil baca tidak sama.");
        }
        catch
        {
            File.Delete(outputPath);
            throw;
        }
        return outputPath;
    }

    /// <summary>Membaca pesan dari gambar. lsb = 0 -> coba 1..4 otomatis.</summary>
    public static Payload Reveal(string imagePath, string? password = null, int lsb = 0)
    {
        var (pixels, w, h) = Load(imagePath);
        return Stego.RevealFromPixels(pixels, w, h, password, lsb);
    }

    // ------------------------------------------------------------------
    private static (byte[] Pixels, int W, int H) Load(string path)
    {
        // Baca lewat MemoryStream agar file tidak terkunci. Tanpa DrawImage supaya
        // nilai RGB tidak berubah oleh compositing/premultiply.
        using var ms = new MemoryStream(File.ReadAllBytes(path));
        using var bmp = new Bitmap(ms);
        int w = bmp.Width, h = bmp.Height;
        var px = new byte[checked(w * h * 4)];

        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < h; y++)
                Marshal.Copy(data.Scan0 + y * data.Stride, px, y * w * 4, w * 4);
        }
        finally { bmp.UnlockBits(data); }
        return (px, w, h);   // urutan byte: B, G, R, A
    }

    private static void Save(byte[] px, int w, int h, string path)
    {
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < h; y++)
                Marshal.Copy(px, y * w * 4, data.Scan0 + y * data.Stride, w * 4);
        }
        finally { bmp.UnlockBits(data); }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        bmp.Save(path, ImageFormat.Png);
    }
}

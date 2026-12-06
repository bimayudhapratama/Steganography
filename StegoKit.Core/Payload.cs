using System.Text;

namespace StegoKit.Core;

public enum PayloadKind : byte
{
    Text = 0,
    File = 1,
}

/// <summary>Isi yang disembunyikan: teks atau file (nama asli ikut disimpan).</summary>
public sealed record Payload(PayloadKind Kind, string Name, byte[] Data)
{
    public static Payload FromText(string text) =>
        new(PayloadKind.Text, "", Encoding.UTF8.GetBytes(text));

    public static Payload FromFile(string path) =>
        new(PayloadKind.File, Path.GetFileName(path), System.IO.File.ReadAllBytes(path));

    public static Payload FromBytes(string name, byte[] data) =>
        new(PayloadKind.File, name, data);

    /// <summary>Isi sebagai teks UTF-8.</summary>
    public string Text => Encoding.UTF8.GetString(Data);
}

public enum StegoError
{
    NoMessage,        // tidak ada pesan (atau password/LSB tidak cocok)
    PasswordRequired, // pesan terenkripsi tetapi password kosong
    WrongPassword,    // password salah
    Corrupt,          // data rusak (mis. media dikompres ulang)
    Capacity,         // pesan terlalu besar untuk media
    Unsupported,      // format media tidak didukung
}

public sealed class StegoException : Exception
{
    public StegoError Error { get; }

    public StegoException(StegoError error, string message) : base(message) => Error = error;
}

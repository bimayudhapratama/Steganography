# StegoKit (C#)

- `StegoKit.Core`  : inti steganografi (tanpa dependensi): format frame, AES-256-GCM + PBKDF2, pengacak posisi,
                     LSB piksel, LSB WAV, append (PDF/ZIP/dll).
- `StegoKit.Tests` : tes xUnit (18 tes).
- `StegoKit.App`   : `BitmapStego.cs` - jembatan ke System.Drawing. Salin ke proyek Windows Forms App Anda.

Buka `StegoKit.sln` di Visual Studio. Ubah `TargetFramework` ke `net10.0` (dan `net10.0-windows` di proyek WinForms) bila perlu.
Format pesan TIDAK kompatibel dengan versi Python/Godot.

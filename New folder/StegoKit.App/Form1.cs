using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using StegoKit.Core;
using StegoKit.App;

namespace StegoKit.App
{
    public partial class Form1 : Form
    {
        private string? _coverPath;
        private string? _payloadPath;
        private bool _coverIsImage;

        public Form1()
        {
            InitializeComponent();
            password.UseSystemPasswordChar = true;
            password.PlaceholderText = "Password untuk penyisipan";
            pesan_rahasia.TextChanged += pesan_rahasia_TextChanged;
        }

        private void pilih_file_Click(object sender, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Pilih file cover",
                Filter = "Semua file (*.*)|*.*",
                Multiselect = false,
                CheckFileExists = true,
                RestoreDirectory = true,
            };
            if (dlg.ShowDialog(this) != DialogResult.OK)
                return;

            pesan_rahasia.Clear();
            lblPayload.Clear();
            password.Clear();
            picPreview.Image?.Dispose();
            picPreview.Image = null;
            _coverPath = dlg.FileName;
            _coverIsImage = false;
            lblPayload.Text = Path.GetFileName(_coverPath);

            try
            {
                using var fs = new FileStream(_coverPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var original = Image.FromStream(fs);
                picPreview.Image = new Bitmap(original);
                picPreview.SizeMode = PictureBoxSizeMode.Zoom;
                _coverIsImage = true;
            }
            catch (ArgumentException)
            {
                // File non-gambar tetap dapat digunakan sebagai cover melalui metode append.
            }
            catch (OutOfMemoryException)
            {
                // GDI+ menggunakan exception ini juga untuk format gambar yang tidak didukung.
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                // GDI+ tidak mengenali format file sebagai gambar.
            }
            catch (IOException ex)
            {
                _coverPath = null;
                lblPayload.Clear();
                MessageBox.Show(this, "File tidak dapat dibuka.\n\n" + ex.Message,
                    "Gagal membuka file", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void pilih_payload_Click(object sender, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Pilih file rahasia",
                Filter = "Semua file (*.*)|*.*",
                Multiselect = false,
                CheckFileExists = true,
                RestoreDirectory = true,
            };
            if (dlg.ShowDialog(this) != DialogResult.OK)
                return;

            pesan_rahasia.Clear();
            _payloadPath = dlg.FileName;
            lblPayload.Text = Path.GetFileName(_payloadPath);
        }

        private void pesan_rahasia_TextChanged(object? sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(pesan_rahasia.Text) || _payloadPath is null)
                return;

            _payloadPath = null;
            lblPayload.Clear();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_coverPath) || !File.Exists(_coverPath))
            {
                MessageBox.Show(this, "Pilih file cover terlebih dahulu.",
                    "File belum dipilih", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if ((_payloadPath is null || !File.Exists(_payloadPath)) && string.IsNullOrEmpty(pesan_rahasia.Text))
            {
                MessageBox.Show(this, "Pilih file rahasia atau isi pesan teks terlebih dahulu.",
                    "Payload kosong", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                pesan_rahasia.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(password.Text))
            {
                MessageBox.Show(this, "Masukkan password untuk mengenkripsi pesan atau file.",
                    "Password kosong", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                password.Focus();
                return;
            }

            using var dlg = new SaveFileDialog
            {
                Title = _coverIsImage ? "Simpan gambar stego" : "Simpan file stego",
                Filter = _coverIsImage ? "PNG (*.png)|*.png" : "Semua file (*.*)|*.*",
                DefaultExt = _coverIsImage ? "png" : Path.GetExtension(_coverPath).TrimStart('.'),
                AddExtension = _coverIsImage,
                FileName = Path.GetFileNameWithoutExtension(_coverPath) + "_stego" +
                    (_coverIsImage ? ".png" : Path.GetExtension(_coverPath)),
                OverwritePrompt = true,
                RestoreDirectory = true,
            };
            if (dlg.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                Payload payload = _payloadPath is not null
                    ? Payload.FromFile(_payloadPath)
                    : Payload.FromText(pesan_rahasia.Text);
                string hasil;
                if (_coverIsImage)
                {
                    hasil = BitmapStego.Hide(_coverPath, dlg.FileName, payload, password.Text, lsb: 1);
                }
                else
                {
                    if (string.Equals(Path.GetFullPath(_coverPath), Path.GetFullPath(dlg.FileName), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("File keluaran tidak boleh sama dengan file cover.");

                    byte[] cover = File.ReadAllBytes(_coverPath);
                    byte[] stegoFile = Stego.HideAppend(cover, payload, password.Text);
                    File.WriteAllBytes(dlg.FileName, stegoFile);
                    Payload check = Stego.RevealAppend(File.ReadAllBytes(dlg.FileName), password.Text);
                    if (check.Kind != payload.Kind || check.Name != payload.Name ||
                        !check.Data.AsSpan().SequenceEqual(payload.Data))
                        throw new StegoException(StegoError.Corrupt, "Verifikasi file hasil gagal.");
                    hasil = dlg.FileName;
                }

                MessageBox.Show(this, "File/pesan berhasil disisipkan.\n\n" + hasil,
                    "Selesai", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is StegoException or IOException or UnauthorizedAccessException
                or ArgumentException or InvalidOperationException or OutOfMemoryException
                or System.Runtime.InteropServices.ExternalException)
            {
                MessageBox.Show(this, "File/pesan gagal disisipkan.\n\n" + ex.Message,
                    "Gagal membuat file stego", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_coverPath) || !File.Exists(_coverPath))
            {
                MessageBox.Show(this, "Pilih file stego terlebih dahulu.",
                    "File belum dipilih", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!PromptPassword(this, "Password Decode", out string decodePassword))
                return;

            try
            {
                Payload payload = _coverIsImage
                    ? BitmapStego.Reveal(_coverPath, decodePassword)
                    : Stego.RevealAppend(File.ReadAllBytes(_coverPath), decodePassword);
                if (payload.Kind == PayloadKind.Text)
                {
                    pesan_rahasia.Text = "pesan : " + payload.Text;
                    return;
                }

                using var dlg = new SaveFileDialog
                {
                    Title = "Simpan file hasil ekstraksi",
                    Filter = "Semua file (*.*)|*.*",
                    FileName = string.IsNullOrWhiteSpace(payload.Name) ? "payload.bin" : Path.GetFileName(payload.Name),
                    OverwritePrompt = true,
                    RestoreDirectory = true,
                };
                if (dlg.ShowDialog(this) != DialogResult.OK)
                    return;

                File.WriteAllBytes(dlg.FileName, payload.Data);
                MessageBox.Show(this, "File berhasil diekstrak.\n\n" + dlg.FileName,
                    "Selesai", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is StegoException or IOException or UnauthorizedAccessException
                or ArgumentException or InvalidOperationException or OutOfMemoryException
                or System.Runtime.InteropServices.ExternalException)
            {
                MessageBox.Show(this, "Gagal membaca file tersembunyi.\n\n" + ex.Message,
                    "Gagal scan", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static bool PromptPassword(IWin32Window owner, string title, out string password)
        {
            using var dialog = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(360, 115),
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
            };

            var label = new Label
            {
                AutoSize = true,
                Location = new Point(12, 12),
                Text = "Masukkan password:",
            };
            var input = new TextBox
            {
                Location = new Point(12, 35),
                Size = new Size(336, 27),
                UseSystemPasswordChar = true,
            };
            var ok = new Button
            {
                DialogResult = DialogResult.None,
                Location = new Point(192, 76),
                Size = new Size(75, 27),
                Text = "OK",
            };
            ok.Click += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(input.Text))
                {
                    MessageBox.Show(dialog, "Password tidak boleh kosong.", title,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                dialog.DialogResult = DialogResult.OK;
            };

            var cancel = new Button
            {
                DialogResult = DialogResult.Cancel,
                Location = new Point(273, 76),
                Size = new Size(75, 27),
                Text = "Batal",
            };
            dialog.Controls.Add(label);
            dialog.Controls.Add(input);
            dialog.Controls.Add(ok);
            dialog.Controls.Add(cancel);
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;
            dialog.Shown += (_, _) => input.Focus();

            if (dialog.ShowDialog(owner) == DialogResult.OK)
            {
                password = input.Text;
                return true;
            }

            password = string.Empty;
            return false;
        }
    }
}

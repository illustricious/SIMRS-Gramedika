using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.MenuA;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Informasi;

/// <summary>Tombol aksi pada daftar Booking MCU Perusahaan.</summary>
internal static class BookingMcuAksi
{
    public static IEnumerable<Button> Tombol(Control pemilik, DataGrid daftar, TextBlock status, Func<Task> muatUlang)
    {
        if (AppSession.CurrentUser is not { } user || !user.HasPermission(BookingMcuService.Izin)) yield break;
        var layanan = new BookingMcuService(DatabaseSettings.Load(), user);

        Button Aksi(string judul, Func<string, Window, Task<string?>> kerja) => Ui.Btn(judul, async (_, _) =>
        {
            if (daftar.SelectedItem is not BookingMcuItem item) { status.Text = "Pilih booking di daftar dulu."; return; }
            if (TopLevel.GetTopLevel(pemilik) is not Window induk) return;
            try
            {
                var pesan = await kerja(item.NoMcu, induk);
                if (pesan is null) return;
                await muatUlang();
                status.Text = pesan;
            }
            catch (Exception ex) { status.Text = ex.Message; }
        });

        yield return Aksi("Registrasi...", async (no, induk) =>
        {
            var form = new RegistrasiMcuDialog(layanan, no);
            await form.ShowDialog(induk);
            return form.Saved ? $"{no} diregistrasi: {form.NoRawat}." : null;
        });
        yield return Aksi("Selesai", async (no, _) => { await layanan.SetStatusAsync(no, "Selesai"); return $"{no} selesai."; });
        yield return Aksi("Menunggu Hasil", async (no, _) => { await layanan.SetStatusAsync(no, "Menunggu Hasil"); return $"{no} menunggu hasil."; });
        yield return Aksi("Batal Registrasi", async (no, _) =>
        {
            if (!await Dialogs.ConfirmAsync(pemilik, "Batal Registrasi", $"Hapus registrasi booking {no}?")) return null;
            await layanan.BatalRegistrasiAsync(no);
            return $"Registrasi {no} dibatalkan.";
        });
        yield return Aksi("Hapus Booking", async (no, _) =>
        {
            if (!await Dialogs.ConfirmAsync(pemilik, "Hapus Booking", $"Hapus booking {no}?")) return null;
            await layanan.HapusAsync(no);
            return $"Booking {no} dihapus.";
        });
        yield return Ui.Btn("Pasien Baru...", async (_, _) =>
        {
            if (TopLevel.GetTopLevel(pemilik) is not Window induk) return;
            await new PasienBaruMcuDialog(layanan).ShowDialog(induk);
            await muatUlang();
        });
    }

    private sealed class RegistrasiMcuDialog : FormDialog
    {
        private readonly BookingMcuService _layanan;
        private readonly string _noMcu;
        private readonly LookupBox _dokter = new(), _poli = new(), _bayar = new();
        public string NoRawat { get; private set; } = "";

        public RegistrasiMcuDialog(BookingMcuService layanan, string noMcu) : base($"Registrasi MCU · {noMcu}", 520)
        {
            _layanan = layanan;
            _noMcu = noMcu;
            SetBody(new StackPanel
            {
                Spacing = 8,
                Children = { Ui.Bar(Ui.L("Poliklinik"), _poli), Ui.Bar(Ui.L("Dokter"), _dokter), Ui.Bar(Ui.L("Cara Bayar"), _bayar) },
            }, "Daftarkan");
            Opened += async (_, _) =>
            {
                try
                {
                    _poli.SetItems(await _layanan.PilihanAsync("poliklinik"));
                    _dokter.SetItems(await _layanan.PilihanAsync("dokter"));
                    _bayar.SetItems(await _layanan.PilihanAsync("penjab"));
                }
                catch (Exception ex) { ErrorText.Text = ex.Message; }
            };
        }

        protected override async Task OnSaveAsync() => NoRawat = await _layanan.RegistrasiAsync(_noMcu, _dokter.Kode, _poli.Kode, _bayar.Kode);
    }

    private sealed class PasienBaruMcuDialog : FormDialog
    {
        private readonly BookingMcuService _layanan;
        private readonly LookupBox _bayar = new();
        private readonly DataGrid _daftar = Ui.Grid(new Col("no_pengajuan", "No.Pengajuan"), new Col("nm_pasien", "Nama"), new Col("no_ktp", "No.KTP"),
            new Col("jk", "JK"), new Col("tgl_lahir", "Tgl.Lahir"), new Col("tgl_mcu", "Tgl.MCU"), new Col("perusahaan_pasien", "Perusahaan"), new Col("status", "Status"));

        public PasienBaruMcuDialog(BookingMcuService layanan) : base("Pengajuan Pasien Baru MCU", 900)
        {
            _layanan = layanan;
            _daftar.Height = 360;
            SetBody(new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    Ui.Hint("Pilih pengajuan dan cara bayar. Konfirmasi membuat pasien baru beserta booking MCU-nya."),
                    _daftar,
                    Ui.Bar(Ui.L("Cara Bayar"), _bayar,
                        Ui.Btn("Konfirmasi", async (_, _) => await JalankanAsync(async no =>
                        {
                            var hasil = await _layanan.KonfirmasiAsync(no, _bayar.Kode);
                            return $"Pasien {hasil.NoRekamMedis} dibuat, booking {hasil.NoMcu}.";
                        })),
                        Ui.Btn("Hapus Pengajuan", async (_, _) => await JalankanAsync(async no =>
                        {
                            if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus pengajuan {no}?")) return "";
                            await _layanan.HapusPengajuanAsync(no);
                            return "Pengajuan dihapus.";
                        }))),
                },
            }, "Tutup");
            Opened += async (_, _) =>
            {
                try
                {
                    _bayar.SetItems(await _layanan.PilihanAsync("penjab"));
                    await MuatAsync();
                }
                catch (Exception ex) { ErrorText.Text = ex.Message; }
            };
        }

        private async Task MuatAsync() => Ui.Fill(_daftar, await _layanan.PengajuanAsync());

        private async Task JalankanAsync(Func<string, Task<string>> kerja)
        {
            if (((_daftar.SelectedItem as GridRow)?.Tag as Row)?.S("no_pengajuan") is not { Length: > 0 } no) { ErrorText.Text = "Pilih pengajuan dulu."; return; }
            try
            {
                var pesan = await kerja(no);
                await MuatAsync();
                ErrorText.Text = pesan;
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }
    }
}

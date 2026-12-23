using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Pasien;

public partial class PasienView
{
    private bool _mencekIdentitas;

    /// <summary>Menu klik kanan pada No. KTP dan No. Peserta, seperti jPopupMenu2 di DlgPasien Khanza.</summary>
    private void PasangCekIdentitas()
    {
        foreach (var nama in new[] { "KtpBox", "PesertaBox" })
        {
            var menu = new ContextMenu();
            void Tambah(string label, Func<CekIdentitasService, Task<IdentitasLuar>> cek)
            {
                var item = new MenuItem { Header = label };
                item.Click += async (_, _) => await CekIdentitasAsync(cek);
                menu.Items.Add(item);
            }
            Tambah("Cek Via NIK Web Servis BPJS VClaim", s => s.BpjsNikAsync(Kotak("KtpBox").Text ?? ""));
            Tambah("Cek Via No Kartu Web Servis BPJS VClaim", s => s.BpjsKartuAsync(Kotak("PesertaBox").Text ?? ""));
            Tambah("Cek Via NIK Web Servis DUKCAPIL", s => s.DukcapilNikAsync(Kotak("KtpBox").Text ?? "", AppSession.Kode));
            var kotak = Kotak(nama);
            kotak.ContextFlyout = null;
            kotak.ContextMenu = menu;
        }
    }

    private async Task CekIdentitasAsync(Func<CekIdentitasService, Task<IdentitasLuar>> cek)
    {
        if (_mencekIdentitas || _menyimpan) return;
        if (!_siap)
        {
            Galat("Isian belum selesai dimuat. Klik Baru atau pilih pasien lagi.");
            return;
        }
        _mencekIdentitas = true;
        var versi = _versi;
        var status = this.FindControl<TextBlock>("SaveStatusText")!;
        Ui.Info(status, "Menghubungi server...");
        status.IsVisible = true;
        try
        {
            var data = await cek(new CekIdentitasService(DatabaseSettings.Load()));
            // Petugas sudah pindah pasien: jawaban ini bukan untuk isian yang sekarang tampil.
            if (versi != _versi) return;
            Terapkan(data);
            Ui.Ok(status, data.StatusPeserta.Length > 0 ? $"Peserta ditemukan. Status: {data.StatusPeserta}. Periksa lalu simpan."
                : "Data ditemukan. Periksa lalu simpan.");
        }
        catch (Exception ex)
        {
            if (versi == _versi) Galat(ex.Message);
        }
        finally { _mencekIdentitas = false; }
    }

    /// <summary>Hanya nilai yang diberikan server yang mengisi form; isian lain tidak dikosongkan.</summary>
    internal void Terapkan(IdentitasLuar d)
    {
        foreach (var (nama, nilai) in new[]
                 {
                     ("NamaBox", d.Nama), ("KtpBox", d.Nik), ("PesertaBox", d.NoKartu), ("PekerjaanBox", d.Pekerjaan),
                     ("TempatLahirBox", d.TempatLahir), ("NamaIbuBox", d.NamaIbu),
                     ("AlamatBox", d.Alamat), ("KelurahanBox", d.Kelurahan), ("KecamatanBox", d.Kecamatan),
                     ("KabupatenBox", d.Kabupaten), ("PropinsiBox", d.Propinsi),
                     ("AlamatPjBox", d.Alamat), ("KelurahanPjBox", d.Kelurahan), ("KecamatanPjBox", d.Kecamatan),
                     ("KabupatenPjBox", d.Kabupaten), ("PropinsiPjBox", d.Propinsi),
                 })
        {
            if (nilai.Length == 0) continue;
            var kotak = Kotak(nama);
            kotak.Text = kotak.MaxLength > 0 && nilai.Length > kotak.MaxLength ? nilai[..kotak.MaxLength] : nilai;
        }
        if (d.TanggalLahir is { } lahir)
            this.FindControl<CalendarDatePicker>("TglLahirPicker")!.SelectedDate = lahir.ToDateTime(TimeOnly.MinValue);
        if (d.JenisKelamin.Length > 0)
        {
            this.FindControl<RadioButton>("JkLakiRadio")!.IsChecked = d.JenisKelamin == "L";
            this.FindControl<RadioButton>("JkPerempuanRadio")!.IsChecked = d.JenisKelamin == "P";
        }
        Pilih("GolDarahCombo", PilihanIdentitas.GolDarah.FirstOrDefault(o => Sama(o.Label, d.GolonganDarah)));
        Pilih("StatusNikahCombo", PilihanIdentitas.StatusNikah.FirstOrDefault(o => Sama(o.Label, d.StatusNikah)));
        Pilih("AgamaCombo", PilihanIdentitas.Agama.FirstOrDefault(a => Sama(a, d.Agama)));
        Pilih("PendidikanCombo", SimrsGramedika.Data.PasienBaruService.Pendidikan.FirstOrDefault(p => Sama(p, d.Pendidikan)));

        void Pilih(string combo, object? nilai) { if (nilai is not null) Combo(combo).SelectedItem = nilai; }
        static bool Sama(string a, string b) => b.Length > 0 && a.Equals(b, StringComparison.OrdinalIgnoreCase);
    }
}

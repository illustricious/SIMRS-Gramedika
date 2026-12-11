using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Core.Entities;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Igd;

/// <summary>Mengubah triase IGD yang sudah tersimpan (<c>RMTriaseIGD.ganti()</c>); hasil <c>true</c> bila tersimpan.</summary>
public static class IgdTriaseUbahDialog
{
    public static async Task<bool> TampilkanAsync(Control from, AuthenticatedUser user, string noRawat, string pasien)
    {
        var settings = DatabaseSettings.Load();
        (TriaseIgd Triase, TriaseIgdLanjutan Lanjutan)? lama;
        List<MasterTriaseKasus> kasus;
        using (var db = SimrsGramedikaDbContextFactory.Create(settings))
        {
            var repo = new IgdRepository(db);
            lama = await repo.GetTriaseAsync(noRawat);
            kasus = [.. await repo.GetMacamKasusAsync()];
        }
        if (lama is null) throw new InvalidOperationException("Data triase tidak ditemukan.");
        var (t, l) = lama.Value;

        var tanggal = new CalendarDatePicker { SelectedDate = t.TanggalKunjungan.Date };
        var jam = new TextBox { Text = t.TanggalKunjungan.ToString("HH:mm:ss", CultureInfo.InvariantCulture), MinWidth = 120 };
        var cara = new ComboBox { ItemsSource = Enum.GetValues<CaraMasukIgd>(), SelectedItem = t.CaraMasuk };
        var transportasi = new ComboBox { ItemsSource = Enum.GetValues<AlatTransportasiIgd>(), SelectedItem = t.AlatTransportasi };
        var alasan = new ComboBox { ItemsSource = Enum.GetValues<AlasanKedatanganIgd>(), SelectedItem = t.AlasanKedatangan };
        var keterangan = new TextBox { Text = t.KeteranganKedatangan, MaxLength = 100, MinWidth = 280 };
        var cbKasus = new ComboBox { ItemsSource = kasus.Select(k => k.MacamKasus).ToList(), SelectedIndex = Math.Max(0, kasus.FindIndex(k => k.KodeKasus == t.KodeKasus)) };
        TextBox Vital(string v) => new() { Text = v, MinWidth = 100, MaxLength = 10 };
        var tensi = Vital(t.TekananDarah); var nadi = Vital(t.Nadi); var napas = Vital(t.Pernapasan);
        var suhu = Vital(t.Suhu); var spo2 = Vital(t.SaturasiO2); var nyeri = Vital(t.Nyeri);

        var kategori = new ComboBox { ItemsSource = new[] { "Primer", "Sekunder" }, SelectedIndex = l.Primer ? 0 : 1 };
        var plan = new ComboBox();
        var kebutuhan = new ComboBox { ItemsSource = new[] { "-", "UPPA", "Airborne", "Dekontaminan" } };
        kebutuhan.SelectedItem = new[] { "-", "UPPA", "Airborne", "Dekontaminan" }.Contains(l.KebutuhanKhusus) ? l.KebutuhanKhusus : "-";
        var keluhan = new TextBox { Text = l.Keluhan, MinWidth = 280, AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var catatan = new TextBox { Text = l.Catatan, MinWidth = 280, AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var nik = new TextBox { Text = l.NikPetugas, MinWidth = 160, MaxLength = 20 };
        var cari = new Button { Content = "Cari" };
        var skala = new ListBox { SelectionMode = SelectionMode.Multiple, MaxHeight = 220, MinWidth = 320 };
        var status = Ui.Status();

        var pilihanAwal = new HashSet<string>(l.KodeSkala);
        async Task MuatAsync(bool primer, bool awal)
        {
            plan.ItemsSource = primer ? new[] { "Ruang Resusitasi", "Ruang Kritis" } : new[] { "Zona Kuning", "Zona Hijau" };
            plan.SelectedItem = awal && ((IEnumerable<string>)plan.ItemsSource).Contains(l.Plan) ? l.Plan : ((IEnumerable<string>)plan.ItemsSource).First();
            kebutuhan.IsEnabled = primer;
            using var db = SimrsGramedikaDbContextFactory.Create(settings);
            var items = new List<TriaseKriteria>();
            foreach (var tingkat in primer ? new[] { 1, 2 } : new[] { 3, 4, 5 })
                items.AddRange(await new IgdRepository(db).GetKriteriaSkalaAsync(tingkat));
            skala.ItemsSource = items;
            skala.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(TriaseKriteria.Nama));
            skala.SelectedItems?.Clear();
            if (awal) foreach (var k in items.Where(k => pilihanAwal.Contains(k.Kode))) skala.SelectedItems?.Add(k);
        }
        await MuatAsync(l.Primer, true);
        kategori.SelectionChanged += async (_, _) => await MuatAsync(kategori.SelectedIndex == 0, kategori.SelectedIndex == 0 == l.Primer);

        var simpan = new Button { Content = "Simpan Perubahan", MinWidth = 140 };
        var batal = new Button { Content = "Batal", MinWidth = 80 };
        var win = new GramedikaWindow
        {
            Title = $"Ubah Triase IGD · {noRawat} · {pasien}",
            Width = 640, MaxHeight = 760,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new DockPanel
            {
                Margin = new Thickness(16),
                Children =
                {
                    Dock(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { simpan, batal } }, Avalonia.Controls.Dock.Bottom),
                    Dock(status, Avalonia.Controls.Dock.Bottom),
                    new ScrollViewer
                    {
                        Content = Ui.Form(
                            ("Tanggal Kunjungan *", tanggal), ("Jam *", jam), ("Cara Masuk", cara), ("Transportasi", transportasi),
                            ("Alasan Kedatangan", alasan), ("Keterangan", keterangan), ("Macam Kasus *", cbKasus),
                            ("Tensi *", tensi), ("Nadi *", nadi), ("Pernapasan *", napas), ("Suhu *", suhu), ("SpO₂ *", spo2), ("Nyeri *", nyeri),
                            ("Kategori", kategori), ("Keluhan / Anamnesa *", keluhan), ("Kebutuhan Khusus", kebutuhan), ("Catatan *", catatan),
                            ("Keputusan", plan), ("NIK Petugas *", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { nik, cari } }),
                            ("Kriteria Skala *", skala)),
                    },
                },
            },
        };

        cari.Click += async (_, _) =>
        {
            using var db = SimrsGramedikaDbContextFactory.Create(settings);
            var p = await SearchPickerDialog.ShowAsync<PegawaiPilihan>(win, "Pilih Petugas Triase",
                q => new IgdRepository(db).CariPetugasTriaseAsync(q), x => $"{x.Nik} · {x.Nama}");
            if (p is not null) nik.Text = p.Nik;
        };

        var ok = false;
        simpan.Click += async (_, _) =>
        {
            try
            {
                if (tanggal.SelectedDate is not { } d || !TimeSpan.TryParseExact((jam.Text ?? "").Trim(), "hh\\:mm\\:ss", CultureInfo.InvariantCulture, out var j))
                    throw new InvalidOperationException("Tanggal atau jam kunjungan tidak sah (jj:mm:dd).");
                if (new[] { tensi, nadi, napas, suhu, spo2, nyeri }.Any(v => string.IsNullOrWhiteSpace(v.Text)))
                    throw new InvalidOperationException("Semua tanda vital wajib diisi.");
                if (cbKasus.SelectedIndex < 0) throw new InvalidOperationException("Macam Kasus wajib dipilih.");
                var baru = new TriaseIgd
                {
                    NoRawat = noRawat, TanggalKunjungan = d.Date + j,
                    CaraMasuk = (CaraMasukIgd)cara.SelectedItem!, AlatTransportasi = (AlatTransportasiIgd)transportasi.SelectedItem!,
                    AlasanKedatangan = (AlasanKedatanganIgd)alasan.SelectedItem!, KeteranganKedatangan = keterangan.Text ?? "",
                    KodeKasus = kasus[cbKasus.SelectedIndex].KodeKasus,
                    TekananDarah = tensi.Text!.Trim(), Nadi = nadi.Text!.Trim(), Pernapasan = napas.Text!.Trim(),
                    Suhu = suhu.Text!.Trim(), SaturasiO2 = spo2.Text!.Trim(), Nyeri = nyeri.Text!.Trim(),
                };
                var detail = new TriaseIgdLanjutan(kategori.SelectedIndex == 0, keluhan.Text ?? "", kebutuhan.SelectedItem?.ToString() ?? "-",
                    catatan.Text ?? "", plan.SelectedItem?.ToString() ?? "", nik.Text?.Trim() ?? "",
                    skala.SelectedItems?.OfType<TriaseKriteria>().Select(k => k.Kode).ToArray() ?? []);
                using var db = SimrsGramedikaDbContextFactory.Create(settings);
                await new IgdRepository(db).UbahTriaseAsync(baru, detail, user.UserId, user.IsAdminUtama);
                ok = true;
                win.Close();
            }
            catch (Exception ex) { Ui.Err(status, ex.Message); }
        };
        batal.Click += (_, _) => win.Close();
        if (TopLevel.GetTopLevel(from) is Window owner) await win.ShowDialog(owner);
        else win.Show();
        return ok;
    }

    private static T Dock<T>(T c, Dock d) where T : Control { DockPanel.SetDock(c, d); return c; }
}

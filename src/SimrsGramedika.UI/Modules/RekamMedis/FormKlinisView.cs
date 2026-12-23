using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Layar isian satu formulir rekam medis untuk satu kunjungan, dibangun dari <see cref="FormKlinis"/>.</summary>
public sealed class FormKlinisView : PageView
{
    private sealed class PanelRincian(RincianKlinis definisi)
    {
        public RincianKlinis Definisi { get; } = definisi;
        public TextBox Cari { get; } = Ui.Text($"Cari kode atau nama {definisi.Judul.ToLowerInvariant()}");
        public StackPanel Pilihan { get; } = new() { Spacing = 2 };
        public Dictionary<string, CheckBox> Cek { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Terpilih { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<(string Kode, string Nama, string Induk)> Daftar { get; set; } = [];
    }

    private sealed class TanggalJamBox : StackPanel
    {
        private readonly CalendarDatePicker _tanggal = new()
        {
            SelectedDateFormat = CalendarDatePickerFormat.Custom,
            CustomDateFormatString = "dd/MM/yyyy",
            Width = 140,
        };
        private readonly TextBox _jam = new() { PlaceholderText = "HH:mm:ss", MaxLength = 8, Width = 95 };

        public TanggalJamBox()
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal;
            Spacing = 8;
            Children.Add(_tanggal);
            Children.Add(_jam);
        }

        public string Nilai
        {
            get
            {
                var tanggal = _tanggal.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
                var jam = (_jam.Text ?? "").Trim();
                return tanggal.Length == 0 && jam.Length == 0 ? "" : $"{tanggal} {jam}";
            }
        }

        public void Atur(string nilai)
        {
            if (DateTime.TryParseExact(nilai, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var waktu))
            {
                _tanggal.SelectedDate = waktu.Date;
                _jam.Text = waktu.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                return;
            }

            _tanggal.SelectedDate = null;
            _jam.Text = nilai;
        }
    }

    private readonly FormKlinis _form;
    private readonly string _noRawat;
    private readonly AuthenticatedUser _user;
    private readonly FormKlinisService _service;
    private readonly DatabaseSettings _settings;
    private readonly Dictionary<string, Control> _editors = new();
    private readonly CalendarDatePicker _tanggal = new() { SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd/MM/yyyy", Width = 140 };
    private readonly TextBox _jam = new() { PlaceholderText = "HH:mm:ss", MaxLength = 8, Width = 95 };
    private readonly TextBlock _pemilikNama = new() { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly TextBlock _pasien = new() { FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _keterangan = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel? _pilihanMasalahMpp;
    private readonly TextBox? _cariMasalahMpp;
    private readonly Dictionary<string, CheckBox> _cekMasalahMpp = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _masalahMppTerpilih = new(StringComparer.OrdinalIgnoreCase);
    private List<(string Kode, string Nama)> _daftarMasalahMpp = [];
    private readonly Dictionary<string, PanelRincian> _panelRincian = new(StringComparer.OrdinalIgnoreCase);
    private readonly StackPanel _imunisasiDaftar = new() { Spacing = 3 };
    private readonly ComboBox _imunisasiPilih = new() { Width = 260 };
    private readonly ComboBox _imunisasiDosis = new() { Width = 90, ItemsSource = Enumerable.Range(1, 6).Select(x => x.ToString()).ToArray(), SelectedIndex = 0 };
    private readonly List<(string Kode, string Nama)> _imunisasiMaster = [];
    private readonly DataGrid _grid;
    private readonly IsianKlinis[] _kolomDaftar;
    private readonly WrapPanel _commands;
    private (string Kode, string Nama)? _akun;
    private KunjunganKlinis? _kunjungan;
    private IReadOnlyList<CatatanKlinis> _catatan = [];
    private Dictionary<string, string> _usul = new();
    private readonly Dictionary<string, bool> _tanggalAktif = new(StringComparer.OrdinalIgnoreCase);
    private string _pemilik = "";
    private bool _mengisi, _sibuk, _siap;

    public FormKlinisView(FormKlinis form, string noRawat, AuthenticatedUser user, DatabaseSettings? settings = null)
    {
        _form = form;
        _noRawat = noRawat;
        _user = user;
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings, user, form, noRawat);

        _kolomDaftar = form.DaftarLengkap ? form.Isian : form.Isian
            .Where(i => i.Kolom.Contains("total") || i.Kolom is "hasil_skrining" or "keputusan" or "indikasi_isolasi")
            .Concat(form.Isian.Where(i => !i.Otomatis)).Distinct().Take(6).ToArray();
        var sebutan = form.KolomPemilikKedua is null
            ? char.ToUpperInvariant(form.SebutanPemilik[0]) + form.SebutanPemilik[1..]
            : form.KolomPemilik == "nip_perawat_ok" ? "Perawat OK" : "Petugas Ruangan";
        _grid = Ui.Grid([new("waktu", "Waktu", 145), new("pemilik", sebutan, 160),
            .. _kolomDaftar.Select(i => new Col(i.Kolom, i.Label, 150)),
            .. (form.Tabel == "mpp_evaluasi" ? new[] { new Col("masalah_mpp", "Masalah MPP", 200) } : Array.Empty<Col>()),
            .. form.Rincian.Select((r, i) => new Col($"rincian{i}", r.Judul, 220))]);
        _grid.SelectionChanged += (_, _) => { if (Ui.Selected<CatatanKlinis>(_grid) is { } c) Tampilkan(c); };

        var isi = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 24, 0) };
        isi.Children.Add(_pasien);
        if (form.Tile == "btnPenilaianAwalRalanBayi")
        {
            isi.Children.Add(Ui.Section("Riwayat Imunisasi Pasien"));
            isi.Children.Add(Ui.Bar(_imunisasiPilih, _imunisasiDosis,
                Ui.Btn("Tambah Dosis", async (_, _) => await JalankanAsync(TambahImunisasiAsync)),
                Ui.Btn("Hapus Dosis Terpilih", async (_, _) => await JalankanAsync(HapusImunisasiAsync))));
            isi.Children.Add(Ui.Box(_imunisasiDaftar));
        }
        AutomationProperties.SetName(_tanggal, "Tanggal catatan");
        AutomationProperties.SetName(_jam, "Jam catatan");
        var sekarang = Ui.Btn("Sekarang", (_, _) => AturWaktu(DateTime.Now));
        if (_service.TanggalTerkunci) _tanggal.IsEnabled = _jam.IsEnabled = sekarang.IsEnabled = false;
        var kepala = Ui.Bar(Ui.L("Tanggal"), _tanggal, Ui.L("Jam"), _jam, sekarang, Ui.L($"{sebutan} :"), _pemilikNama);
        if (form.TanggalSaja)
            foreach (var jam in kepala.Children.SkipWhile(c => c != _tanggal).Skip(1).Take(2).ToArray()) jam.IsVisible = false;
        if (user.IsAdminUtama || form.KolomPemilikKedua is not null)
            kepala.Children.Add(Ui.Btn($"Pilih {sebutan}", async (_, _) => await JalankanAsync(PilihPemilikAsync)));
        isi.Children.Add(kepala);
        SusunIsian(isi);
        if (form.Tabel == "mpp_evaluasi")
        {
            isi.Children.Add(Ui.Section("Masalah MPP Teridentifikasi"));
            _cariMasalahMpp = Ui.Text("Cari kode atau nama masalah MPP");
            _cariMasalahMpp.TextChanged += (_, _) => TampilkanPilihanMasalahMpp();
            isi.Children.Add(_cariMasalahMpp);
            _pilihanMasalahMpp = new StackPanel { Spacing = 2 };
            isi.Children.Add(new ScrollViewer { Content = _pilihanMasalahMpp, MaxHeight = 180, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto });
        }
        foreach (var relasi in form.Rincian)
        {
            var panelRelasi = new PanelRincian(relasi);
            _panelRincian[relasi.Tabel] = panelRelasi;
            isi.Children.Add(Ui.Section(relasi.Judul));
            panelRelasi.Cari.TextChanged += (_, _) => TampilkanPilihanRincian(panelRelasi);
            isi.Children.Add(panelRelasi.Cari);
            isi.Children.Add(new ScrollViewer { Content = panelRelasi.Pilihan, MaxHeight = 180, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto });
        }

        var (panel, toggle) = Ui.InputPanel(new ScrollViewer { Content = isi, MaxHeight = 390 });
        toggle.IsChecked = true;
        var body = new Avalonia.Controls.Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*"), RowSpacing = 6 };
        // Penjelasan hasil hitungan diletakkan di luar bagian yang digulung agar selalu terlihat.
        _keterangan.IsVisible = form.Keterangan is not null;
        Avalonia.Controls.Grid.SetRow(_keterangan, 1);
        Avalonia.Controls.Grid.SetRow(_grid, 2);
        body.Children.Add(panel);
        body.Children.Add(_keterangan);
        body.Children.Add(_grid);

        // Percobaan gaya baru: baru Hemodialisa, sebelum diterapkan ke semua formulir.
        if (form.Tile == "btnHemodialisa") Classes.Add("gayaBaru");
        var simpan = Ui.Btn("Simpan", async (_, _) => await JalankanAsync(SimpanAsync));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await JalankanAsync(HapusAsync));
        hapus.Classes.Add("danger");
        _commands = Ui.Bar(
            simpan,
            Ui.Btn("Baru", (_, _) => Kosongkan()),
            hapus,
            Ui.Btn("Ganti", async (_, _) => await JalankanAsync(UbahAsync)),
            Ui.Btn("Cetak", async (_, _) => await JalankanAsync(CetakAsync)));
        if (form.Tile is "btnPenilaianUlangNyeri" or "btnEdukasiPasienKeluargaRJ")
            _commands.Children.Add(Ui.Btn("Cetak Daftar", async (_, _) => await JalankanAsync(CetakDaftarAsync)));
        if (form.Tabel == "skrining_perilaku_merokok_sekolah_remaja")
            _commands.Children.Add(Ui.Btn("Master Sekolah", async (_, _) => await JalankanAsync(BukaMasterSekolahAsync)));
        if (form.Tabel == "mpp_evaluasi")
            _commands.Children.Add(Ui.Btn("Kelola Master Masalah MPP", async (_, _) => await JalankanAsync(BukaMasterMasalahMppAsync)));
        foreach (var rincian in form.Rincian.Where(r => r.TileMaster is not null))
            _commands.Children.Add(Ui.Btn($"Kelola {rincian.Judul}", async (_, _) => await JalankanAsync(() => BukaMasterRincianAsync(rincian))));
        if (form.Tile == "btnLayananKedokteranFisikRehabilitasi")
        {
            _commands.Children.Add(Ui.Btn("Bukti Foto", async (_, _) => await JalankanAsync(BukaFotoKfrAsync)));
            _commands.Children.Add(Ui.Btn("Antrekan Foto", async (_, _) => await JalankanAsync(AntrekanFotoKfrAsync)));
        }
        if (AntreanTandaTanganForm.Mendukung(form))
            _commands.Children.Add(Ui.Btn("Antrekan Tanda Tangan", async (_, _) => await JalankanAsync(AntrekanTandaTanganAsync)));
        if (RiwayatPersalinanService.RmDariIsianIbu(form) is not null && user.HasPermission(form.Izin))
            _commands.Children.Add(Ui.Btn("Riwayat Persalinan", async (_, _) => await JalankanAsync(BukaRiwayatPersalinanAsync)));
        _commands.Margin = default;
        _commands.IsEnabled = false;
        HitungRecord(_grid);
        Build(form.Judul, body, null, _commands);
        if (Classes.Contains("gayaBaru")) this.Bind(BackgroundProperty, this.GetResourceObservable("LatarNetralBrush"));
        Kosongkan();
    }

    /// <summary>Data kunjungan sudah dimuat; sebelum itu perintah dinonaktifkan.</summary>
    public bool Siap => _siap;

    private async Task BukaRiwayatPersalinanAsync()
    {
        var dariIbu = RiwayatPersalinanService.RmDariIsianIbu(_form) == true;
        var noRm = dariIbu ? BacaIsian().GetValueOrDefault("no_rkm_medis_ibu", "").Trim() : _kunjungan?.NoRekamMedis ?? "";
        if (noRm.Length == 0) throw new InvalidOperationException(dariIbu ? "Isi No. RM ibu lebih dulu." : "Pilih kunjungan lebih dulu.");
        await RiwayatPersalinanDialog.TampilkanAsync(this, new RiwayatPersalinanService(_settings, _user), noRm, dariIbu ? "Ibu" : _kunjungan!.Pasien);
    }

    private async Task BukaMasterSekolahAsync()
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var view = new MasterSekolahView(_settings);
        var dialog = new Window { Title = "Master Sekolah", Width = 850, Height = 600, Content = view, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        view.BackRequested += (_, _) => dialog.Close();
        string? pilihan = null;
        view.SekolahDipilih += kode => { pilihan = kode; dialog.Close(); };
        await view.ReloadAsync();
        await dialog.ShowDialog(owner);
        var field = _form.Isian.First(f => f.Kolom == "kd_sekolah");
        var lookup = (LookupBox)_editors[field.Kolom];
        var kode = lookup.Kode;
        lookup.SetItems(await _service.LookupAsync(field.LookupSql!));
        lookup.Kode = pilihan ?? kode;
    }

    private async Task BukaMasterMasalahMppAsync()
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var view = new MasterView(SimrsGramedika.Data.Master.MenuMSpecs.MasalahMpp, settings: _settings);
        var dialog = new Window { Title = "Master Masalah MPP", Width = 760, Height = 560, Content = view, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        view.BackRequested += (_, _) => dialog.Close();
        await view.ReloadAsync();
        await dialog.ShowDialog(owner);
        _daftarMasalahMpp = await _service.MasalahMppAsync();
        TampilkanPilihanMasalahMpp();
    }

    private async Task BukaMasterRincianAsync(RincianKlinis rincian)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner || rincian.TileMaster is not { } tile ||
            !SimrsGramedika.Data.Master.MenuMSpecs.Masters.TryGetValue(tile, out var spec)) return;
        var view = new MasterView(spec, settings: _settings);
        var dialog = new Window { Title = spec.Title, Width = 760, Height = 560, Content = view, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        view.BackRequested += (_, _) => dialog.Close();
        await view.ReloadAsync();
        await dialog.ShowDialog(owner);
        var panel = _panelRincian[rincian.Tabel];
        panel.Daftar = await _service.LookupRincianAsync(rincian.LookupSql);
        TampilkanPilihanRincian(panel);
    }

    public override async Task ReloadAsync() => await JalankanAsync(async () =>
    {
        _akun = await _service.PemilikAkunAsync();
        foreach (var f in _form.Isian.Where(f => f.LookupSql is not null))
            ((LookupBox)_editors[f.Kolom]).SetItems(await _service.LookupAsync(f.LookupSql!));
        if (_form.Tabel == "mpp_evaluasi")
        {
            _daftarMasalahMpp = await _service.MasalahMppAsync();
            TampilkanPilihanMasalahMpp();
        }
        foreach (var relasi in _form.Rincian)
        {
            var panel = _panelRincian[relasi.Tabel];
            panel.Daftar = await _service.LookupRincianAsync(relasi.LookupSql);
            TampilkanPilihanRincian(panel);
        }
        await MuatAsync();
        _siap = true;
    });

    private void SusunIsian(StackPanel isi)
    {
        var pendek = new List<(string, Control)>();
        void Tuang()
        {
            if (pendek.Count == 0) return;
            isi.Children.Add(Ui.FormColumns(pendek.ToList(), Math.Min(3, pendek.Count)));
            pendek.Clear();
        }

        var perBaris = _form.Isian.Any(f => f.Pilihan is not null && !f.Kolom.StartsWith("penilaian_", StringComparison.Ordinal)
            && f.Label.Length > PanjangLabel);
        for (var i = 0; i < _form.Isian.Length; i++)
        {
            var f = _form.Isian[i];
            // Pilihan yang diikuti nilai hitungannya ditampilkan sebaris, seperti kolom Skor di Khanza.
            if (f.Pilihan is not null && i + 1 < _form.Isian.Length && _form.Isian[i + 1].Otomatis)
            {
                Tuang();
                if (f.Bagian is { } judul) isi.Children.Add(Ui.Section(judul));
                var nilai = _form.Isian[++i];
                isi.Children.Add(Ui.FormColumns([(f.Label + " :", Buat(f)), (nilai.Label + " :", Buat(nilai))], 2));
                continue;
            }
            if (f.Bagian is { } bagian)
            {
                Tuang();
                isi.Children.Add(Ui.Section(bagian));
            }
            var kontrol = Buat(f);
            // Formulir berisi kalimat panjang (check list kriteria) ditulis satu pilihan per baris agar tidak bertumpuk.
            if (f.Pilihan is not null && perBaris)
            {
                Tuang();
                isi.Children.Add(Baris(f.Label, kontrol));
                continue;
            }
            if (!Panjang(f))
            {
                pendek.Add((f.Label + " :", kontrol));
                continue;
            }
            Tuang();
            isi.Children.Add(new TextBlock { Text = f.Label });
            isi.Children.Add(kontrol);
        }
        Tuang();
    }

    private const int PanjangLabel = 45;

    private static Avalonia.Controls.Grid Baris(string label, Control kontrol)
    {
        var baris = new Avalonia.Controls.Grid { ColumnDefinitions = new ColumnDefinitions("*,260"), ColumnSpacing = 12 };
        baris.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
        Avalonia.Controls.Grid.SetColumn(kontrol, 1);
        baris.Children.Add(kontrol);
        return baris;
    }

    private static bool Panjang(IsianKlinis f) => f.Pilihan is null && f.Maks >= 200;

    private Control Buat(IsianKlinis f)
    {
        Control kontrol;
        if (f.LookupSql is not null)
        {
            kontrol = new LookupBox { PlaceholderText = $"Cari {f.Label.ToLowerInvariant()}" };
        }
        else if (f.Pilihan is not null)
        {
            var pilihan = new ComboBox { MinWidth = 160, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, IsEnabled = !f.Otomatis };
            pilihan.SelectionChanged += (_, _) => Hitung();
            kontrol = pilihan;
        }
        else if (f.TanggalJam)
        {
            kontrol = new TanggalJamBox();
        }
        else if (f.Tanggal)
        {
            kontrol = new CalendarDatePicker { SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd/MM/yyyy" };
        }
        else
        {
            var teks = new TextBox
            {
                MaxLength = f.Otomatis ? 0 : f.Maks, IsReadOnly = f.Otomatis, MinWidth = 120,
                AcceptsReturn = Panjang(f) && !f.Otomatis, TextWrapping = Panjang(f) ? TextWrapping.Wrap : TextWrapping.NoWrap,
                MinHeight = Panjang(f) ? 52 : 0,
            };
            if ((_form.Hitung is not null || _form.Usul is not null) && !f.Otomatis)
                teks.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) Hitung(); };
            kontrol = teks;
        }
        AutomationProperties.SetName(kontrol, f.Label);
        _editors[f.Kolom] = kontrol;
        return kontrol;
    }

    private Dictionary<string, string> BacaIsian() => _form.Isian.ToDictionary(f => f.Kolom, f => _editors[f.Kolom] switch
    {
        LookupBox l => l.Kode,
        ComboBox c => c.SelectedItem as string ?? "",
        TanggalJamBox d => d.Nilai,
        CalendarDatePicker p => p.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "",
        TextBox t => t.Text ?? "",
        _ => "",
    });

    private void Atur(IsianKlinis f, string nilai)
    {
        if (_editors[f.Kolom] is LookupBox l) l.Kode = nilai;
        else if (_editors[f.Kolom] is TanggalJamBox d) d.Atur(nilai);
        else if (_editors[f.Kolom] is CalendarDatePicker p)
            p.SelectedDate = DateTime.TryParseExact(nilai, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tanggal)
                ? tanggal : null;
        else if (_editors[f.Kolom] is ComboBox c)
        {
            // Nilai tersimpan di luar daftar tetap ditampilkan agar tidak berubah diam-diam.
            var daftar = f.Pilihan!.ToList();
            if (nilai.Length > 0 && !daftar.Contains(nilai)) daftar.Add(nilai);
            c.ItemsSource = daftar;
            c.SelectedItem = nilai.Length == 0 ? null : nilai;
        }
        else ((TextBox)_editors[f.Kolom]).Text = nilai;
    }

    private void Hitung()
    {
        if (_mengisi || _editors.Count != _form.Isian.Length) return;
        var nilai = NilaiHitung();
        // Dua putaran: saran pilihan bisa mengubah skor, yang lalu mengubah saran kesimpulan.
        for (var putaran = 0; putaran < 2 && TerapkanUsul(nilai); putaran++) nilai = NilaiHitung();
        foreach (var f in _form.Isian.Where(f => f.Otomatis))
        {
            var hasil = nilai.GetValueOrDefault(f.Kolom, "");
            if (_editors[f.Kolom] is ComboBox pilihan) pilihan.SelectedItem = hasil.Length == 0 ? null : hasil;
            else if (_editors[f.Kolom] is TextBox teks) teks.Text = hasil;
        }
        SinkronkanTanggalAktif(nilai, aturTanggalSaatDiaktifkan: true);
        _keterangan.Text = _form.Keterangan?.Invoke(nilai) ?? "";
    }

    private void SinkronkanTanggalAktif(IReadOnlyDictionary<string, string> nilai, bool aturTanggalSaatDiaktifkan)
    {
        foreach (var f in _form.Isian.Where(i => i.Tanggal && i.AktifJikaKolom is not null))
        {
            if (_editors[f.Kolom] is not CalendarDatePicker tanggal) continue;
            var aktif = nilai.GetValueOrDefault(f.AktifJikaKolom!) == (f.AktifJikaNilai ?? "Ya");
            var sebelumnyaAktif = _tanggalAktif.GetValueOrDefault(f.Kolom);
            tanggal.IsEnabled = aktif;
            if (!aktif) tanggal.SelectedDate = null;
            else if (aturTanggalSaatDiaktifkan && !sebelumnyaAktif && tanggal.SelectedDate is null)
                tanggal.SelectedDate = DateTime.Today;
            _tanggalAktif[f.Kolom] = aktif;
        }
    }

    private Dictionary<string, string> NilaiHitung()
    {
        var nilai = BacaIsian();
        _kunjungan?.IsiKonteks(nilai);
        _form.Hitung?.Invoke(nilai);
        return nilai;
    }

    /// <summary>Menulis saran yang berubah sejak terakhir diterapkan, sehingga ketikan pengguna tidak tertimpa.</summary>
    private bool TerapkanUsul(IReadOnlyDictionary<string, string> nilai)
    {
        if (_form.Usul?.Invoke(nilai) is not { } usul) return false;
        var berubah = usul.Where(u => !_usul.TryGetValue(u.Key, out var lama) || lama != u.Value).ToList();
        _usul = usul;
        _mengisi = true;
        foreach (var (kolom, saran) in berubah) Atur(_form.Isian.First(f => f.Kolom == kolom), saran);
        _mengisi = false;
        return berubah.Count > 0;
    }

    private void AturWaktu(DateTime waktu)
    {
        _tanggal.SelectedDate = waktu.Date;
        _jam.Text = waktu.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    }

    private DateTime BacaWaktu()
    {
        if (_tanggal.SelectedDate is not { } tanggal) throw new ArgumentException("Isi tanggal catatan.");
        if (!TimeSpan.TryParseExact((_jam.Text ?? "").Trim(), [@"hh\:mm\:ss", @"hh\:mm"], CultureInfo.InvariantCulture, out var jam))
            throw new ArgumentException("Isi jam dalam format HH:mm atau HH:mm:ss.");
        return tanggal.Date + jam;
    }

    private void AturPemilik(string kode, string nama)
    {
        _pemilik = kode;
        _pemilikNama.Text = kode.Length == 0 ? "(belum dipilih)" : $"{kode} · {nama}";
    }

    private (string Kolom, int Maks, string Tercatat)? _alergi;

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        _mengisi = true;
        foreach (var f in _form.Isian)
            Atur(f, f.Tanggal ? DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : f.TanggalJam ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                : f.Awal ?? f.Pilihan?[0] ?? "");
        // Seperti Khanza, catatan baru diawali alergi pasien yang sudah tercatat.
        if (_alergi is { Tercatat.Length: > 0 } a) Atur(_form.Isian.First(f => f.Kolom == a.Kolom), a.Tercatat);
        _mengisi = false;
        _usul = new();
        AturWaktu(DateTime.Now);
        AturPemilik(_akun?.Kode ?? "", _akun?.Nama ?? "");
        AturMasalahMpp([]);
        AturRincian(new Dictionary<string, IReadOnlyList<string>>());
        Hitung();
    }

    private void Tampilkan(CatatanKlinis catatan)
    {
        _mengisi = true;
        foreach (var f in _form.Isian) Atur(f, catatan.Isi.GetValueOrDefault(f.Kolom, ""));
        _mengisi = false;
        // Catatan tersimpan ditampilkan apa adanya; saran baru berlaku sesudah isian sumbernya diubah.
        SinkronkanTanggalAktif(NilaiHitung(), aturTanggalSaatDiaktifkan: false);
        _usul = _form.Usul?.Invoke(NilaiHitung()) ?? new();
        AturRincian(catatan.KodeRincian);
        AturWaktu(catatan.Waktu);
        AturPemilik(catatan.Pemilik, catatan.NamaPemilik);
        AturMasalahMpp(catatan.MasalahMpp);
        _keterangan.Text = _form.Keterangan?.Invoke(catatan.Isi) ?? "";
    }

    private void TampilkanPilihanMasalahMpp()
    {
        if (_pilihanMasalahMpp is null) return;
        _cekMasalahMpp.Clear();
        _pilihanMasalahMpp.Children.Clear();
        var kata = (_cariMasalahMpp?.Text ?? "").Trim();
        foreach (var (kode, nama) in _daftarMasalahMpp.Where(x => kata.Length == 0 ||
                     x.Kode.Contains(kata, StringComparison.OrdinalIgnoreCase) || x.Nama.Contains(kata, StringComparison.OrdinalIgnoreCase)))
        {
            var cek = new CheckBox { Content = $"{kode} - {nama}", Tag = kode, IsChecked = _masalahMppTerpilih.Contains(kode) };
            cek.IsCheckedChanged += (_, _) =>
            {
                if (cek.IsChecked == true) _masalahMppTerpilih.Add(kode);
                else _masalahMppTerpilih.Remove(kode);
            };
            _cekMasalahMpp[kode] = cek;
            _pilihanMasalahMpp.Children.Add(cek);
        }
        if (_pilihanMasalahMpp.Children.Count == 0)
            _pilihanMasalahMpp.Children.Add(new TextBlock { Text = kata.Length == 0 ? "Master masalah MPP belum memiliki data." : "Tidak ada masalah yang cocok." });
    }

    private void AturMasalahMpp(IEnumerable<string> kodeTerpilih)
    {
        if (_pilihanMasalahMpp is null) return;
        _masalahMppTerpilih.Clear();
        _masalahMppTerpilih.UnionWith(kodeTerpilih);
        TampilkanPilihanMasalahMpp();
    }

    private string[] MasalahMppTerpilih() => _masalahMppTerpilih.ToArray();

    private void TampilkanPilihanRincian(PanelRincian panel)
    {
        panel.Cek.Clear();
        panel.Pilihan.Children.Clear();
        var kata = (panel.Cari.Text ?? "").Trim();
        var daftar = panel.Daftar.AsEnumerable();
        if (panel.Definisi.TerkaitDenganTabel is { } indukTabel)
        {
            var parent = _panelRincian.GetValueOrDefault(indukTabel);
            var kodeInduk = parent?.Terpilih ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            daftar = daftar.Where(x => panel.Terpilih.Contains(x.Kode) || kodeInduk.Contains(x.Induk, StringComparer.OrdinalIgnoreCase));
        }
        foreach (var (kode, nama, _) in daftar.Where(x => kata.Length == 0 ||
                     x.Kode.Contains(kata, StringComparison.OrdinalIgnoreCase) || x.Nama.Contains(kata, StringComparison.OrdinalIgnoreCase)))
        {
            var cek = new CheckBox { Content = $"{kode} - {nama}", Tag = kode, IsChecked = panel.Terpilih.Contains(kode) };
            cek.IsCheckedChanged += (_, _) =>
            {
                if (cek.IsChecked == true) panel.Terpilih.Add(kode);
                else panel.Terpilih.Remove(kode);
                foreach (var bergantung in _panelRincian.Values.Where(x => x.Definisi.TerkaitDenganTabel == panel.Definisi.Tabel))
                    TampilkanPilihanRincian(bergantung);
            };
            panel.Cek[kode] = cek;
            panel.Pilihan.Children.Add(cek);
        }
        if (panel.Pilihan.Children.Count == 0)
            panel.Pilihan.Children.Add(new TextBlock { Text = kata.Length == 0 ? "Master belum memiliki data." : "Tidak ada data yang cocok." });
    }

    private void AturRincian(IReadOnlyDictionary<string, IReadOnlyList<string>> kodeTerpilih)
    {
        foreach (var panel in _panelRincian.Values)
        {
            panel.Terpilih.Clear();
            if (kodeTerpilih.TryGetValue(panel.Definisi.Tabel, out var kode)) panel.Terpilih.UnionWith(kode);
            TampilkanPilihanRincian(panel);
        }
    }

    private IReadOnlyDictionary<string, IReadOnlyCollection<string>> RincianTerpilih() =>
        _panelRincian.ToDictionary(x => x.Key, x => (IReadOnlyCollection<string>)x.Value.Terpilih.ToArray(), StringComparer.OrdinalIgnoreCase);

    private string NamaRincian(CatatanKlinis catatan, RincianKlinis rincian)
    {
        var panel = _panelRincian[rincian.Tabel];
        var nama = panel.Daftar.ToDictionary(x => x.Kode, x => x.Nama, StringComparer.OrdinalIgnoreCase);
        return string.Join(", ", catatan.KodeRincian.GetValueOrDefault(rincian.Tabel, []).Select(k => nama.GetValueOrDefault(k, k)));
    }

    private async Task MuatAsync()
    {
        var (kunjungan, catatan) = await _service.MuatAsync();
        _kunjungan = kunjungan;
        if (kunjungan is null) throw new InvalidOperationException("Kunjungan tidak ditemukan.");
        if (_form.Tile == "btnPenilaianAwalRalanBayi" && kunjungan is not null)
            await MuatImunisasiAsync(kunjungan.NoRekamMedis);
        _catatan = catatan;
        _alergi = await _service.AlergiAsync();
        if (_alergi is { } a && _editors[a.Kolom] is TextBox kotak) kotak.MaxLength = a.Maks;
        _pasien.Text = $"{kunjungan!.Pasien} · RM {kunjungan.NoRekamMedis} · No. Rawat {_noRawat}";
        Ui.FillRows(_grid, catatan.Select(c => new GridRow(
            [c.Waktu.ToString(_form.TanggalSaja ? "dd-MM-yyyy" : "dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture), c.NamaPemilik,
             .. _kolomDaftar.Select(f => c.Isi.GetValueOrDefault(f.Kolom, "")),
             .. (_form.Tabel == "mpp_evaluasi" ? new[] { string.Join(", ", c.MasalahMpp) } : Array.Empty<string>()),
             .. _form.Rincian.Select(r => NamaRincian(c, r))], c)));
        Kosongkan();
        if (_form.SatuPerKunjungan && catatan.Count == 1)
            _grid.SelectedItem = _grid.ItemsSource!.Cast<GridRow>().First();
    }

    private async Task MuatImunisasiAsync(string noRm)
    {
        var service = new RiwayatImunisasiService(_settings);
        _imunisasiMaster.Clear();
        _imunisasiMaster.AddRange(await service.MasterAsync());
        _imunisasiPilih.ItemsSource = _imunisasiMaster.Select(x => $"{x.Kode} - {x.Nama}").ToArray();
        if (_imunisasiPilih.SelectedIndex < 0 && _imunisasiMaster.Count > 0) _imunisasiPilih.SelectedIndex = 0;
        _imunisasiDaftar.Children.Clear();
        foreach (var item in await service.MuatAsync(noRm))
        {
            var baris = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
            baris.Children.Add(new TextBlock { Text = $"{item.Kode} - {item.Nama}: dosis {string.Join(", ", item.Dosis)}", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            _imunisasiDaftar.Children.Add(baris);
        }
        if (_imunisasiDaftar.Children.Count == 0) _imunisasiDaftar.Children.Add(new TextBlock { Text = "Belum ada riwayat imunisasi." });
    }

    private async Task TambahImunisasiAsync()
    {
        if (_kunjungan is null || _imunisasiPilih.SelectedIndex < 0) throw new InvalidOperationException("Pilih kunjungan dan imunisasi.");
        var service = new RiwayatImunisasiService(_settings);
        var item = _imunisasiMaster[_imunisasiPilih.SelectedIndex];
        await service.TambahAsync(_kunjungan.NoRekamMedis, item.Kode, _imunisasiDosis.SelectedIndex + 1);
        await MuatImunisasiAsync(_kunjungan.NoRekamMedis);
    }

    private async Task HapusImunisasiAsync()
    {
        if (_kunjungan is null || _imunisasiPilih.SelectedIndex < 0) throw new InvalidOperationException("Pilih kunjungan dan imunisasi.");
        var item = _imunisasiMaster[_imunisasiPilih.SelectedIndex];
        await new RiwayatImunisasiService(_settings).HapusAsync(_kunjungan.NoRekamMedis, item.Kode, _imunisasiDosis.SelectedIndex + 1);
        await MuatImunisasiAsync(_kunjungan.NoRekamMedis);
    }

    private async Task PilihPemilikAsync()
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var row = await SearchPickerDialog.ShowAsync<Row>(owner, $"Pilih {_form.SebutanPemilik}",
            _service.CariPemilikAsync, r => $"{r.S("kode")} · {r.S("nama")}");
        if (row is not null) AturPemilik(row.S("kode"), row.S("nama"));
    }

    private CatatanKlinis Terpilih() => Ui.Selected<CatatanKlinis>(_grid)
        ?? throw new InvalidOperationException("Pilih catatan pada tabel terlebih dahulu.");

    private async Task SimpanAsync()
    {
        await _service.SimpanAsync(BacaWaktu(), _pemilik, BacaIsian(), MasalahMppTerpilih(), RincianTerpilih());
        await SelesaiAsync("Catatan tersimpan.");
    }

    private async Task UbahAsync()
    {
        var lama = Terpilih();
        var waktu = BacaWaktu();
        var isi = BacaIsian();
        var pemilik = _pemilik;
        if (!await Dialogs.ConfirmAsync(this, "Ubah catatan",
                $"Ganti catatan {lama.Waktu:dd-MM-yyyy HH:mm:ss} oleh {lama.NamaPemilik}?")) return;
        await _service.UbahAsync(lama, waktu, pemilik, isi, MasalahMppTerpilih(), RincianTerpilih());
        await SelesaiAsync("Perubahan tersimpan.");
    }

    private async Task HapusAsync()
    {
        var lama = Terpilih();
        var pesan = $"Hapus catatan {lama.Waktu:dd-MM-yyyy HH:mm:ss} oleh {lama.NamaPemilik}?";
        if (_form.PeringatanHapus is { } peringatan) pesan += $"\n\n{peringatan}";
        if (!await Dialogs.ConfirmAsync(this, "Hapus catatan", pesan)) return;
        await _service.HapusAsync(lama);
        await SelesaiAsync("Catatan dihapus.");
    }

    private async Task SelesaiAsync(string pesan)
    {
        try
        {
            await MuatAsync();
            Ui.Ok(StatusText, pesan);
        }
        catch (Exception) { Ui.Ok(StatusText, pesan + " Daftar belum bisa dimuat ulang."); }
    }

    private async Task AntrekanFotoKfrAsync()
    {
        Terpilih();
        if (!await Dialogs.ConfirmAsync(this, "Antrekan Foto KFR",
            "Kirim kunjungan ini ke antrean foto KFR? Permintaan yang sedang aktif akan diganti.")) return;
        await new KameraKfrService(_settings, _user).KirimAsync(_noRawat);
        Ui.Ok(StatusText, "Kunjungan tersedia di menu Anjungan & Antrian → Antrean Foto KFR.");
    }

    private async Task AntrekanTandaTanganAsync()
    {
        var catatan = Terpilih();
        if (!await Dialogs.ConfirmAsync(this, "Antrekan Tanda Tangan",
            "Antrekan catatan terpilih untuk tanda tangan? Antrean sebelumnya diganti dan tanda tangan lama catatan ini DIHAPUS.")) return;
        await new AntreanTandaTanganForm(_settings, _user).KirimAsync(_form, _noRawat, catatan.Waktu);
        Ui.Ok(StatusText, "Catatan masuk antrean tanda tangan.");
    }

    private async Task BukaFotoKfrAsync()
    {
        Terpilih();
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var kamera = new KameraKfrService(_settings, _user);
        var foto = await kamera.BacaFotoAsync(_noRawat);
        using var sumber = foto is null ? null : new MemoryStream(foto, writable: false);
        using var tersimpan = sumber is null ? null : new Bitmap(sumber);
        var preview = new Image { Source = tersimpan, Height = 300, Stretch = Stretch.Uniform };
        var status = Ui.Hint(foto is not null ? "Bukti foto tersimpan." : await kamera.AdaBuktiAsync(_noRawat)
            ? "Kunjungan ini punya bukti lama dari Khanza." : "Belum ada bukti foto.");
        var dialog = new GramedikaWindow
        {
            Title = "Bukti Foto KFR", Width = 620, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var pilih = Ui.Btn("Pilih Foto", async (_, _) =>
        {
            try
            {
                var files = await dialog.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Pilih bukti foto KFR",
                    FileTypeFilter = [new FilePickerFileType("Foto JPEG atau PNG") { Patterns = ["*.jpg", "*.jpeg", "*.png"] }],
                });
                if (files.Count == 0) return;
                await using var input = await files[0].OpenReadAsync();
                using var data = new MemoryStream();
                var buffer = new byte[64 * 1024];
                int leng;
                while ((leng = await input.ReadAsync(buffer.AsMemory())) > 0)
                {
                    if (data.Length + leng > KameraKfrService.UkuranMaks) throw new ArgumentException("Ukuran foto maksimal 8 MB.");
                    data.Write(buffer, 0, leng);
                }
                var bytes = data.ToArray();
                data.Position = 0;
                using (var codec = SkiaSharp.SKCodec.Create(data))
                {
                    if (codec is null || codec.EncodedFormat is not (SkiaSharp.SKEncodedImageFormat.Jpeg or SkiaSharp.SKEncodedImageFormat.Png) ||
                        (long)codec.Info.Width * codec.Info.Height > 32_000_000)
                        throw new ArgumentException("Pilih foto JPEG atau PNG dengan resolusi maksimal 32 megapiksel.");
                }
                using var sumberFoto = new MemoryStream(bytes, writable: false);
                using var gambar = new Bitmap(sumberFoto);
                var simpan = new GramedikaWindow
                {
                    Title = "Simpan Bukti Foto", Width = 600, SizeToContent = SizeToContent.Height,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                };
                simpan.Content = new StackPanel
                {
                    Margin = new Thickness(16), Spacing = 8,
                    Children =
                    {
                        Ui.Hint($"{_kunjungan?.Pasien} · No. Rawat {_noRawat}"),
                        new Image { Source = gambar, Height = 300, Stretch = Stretch.Uniform },
                        Ui.Bar(Ui.Btn(foto is null ? "Simpan" : "Ganti Foto", (_, _) => simpan.Close(true)),
                            Ui.Btn("Batal", (_, _) => simpan.Close(false))),
                    },
                };
                if (!await simpan.ShowDialog<bool>(dialog)) return;
                await kamera.SimpanFotoAsync(_noRawat, bytes, ganti: foto is not null);
                dialog.Close(true);
            }
            catch (Exception ex) { Ui.Err(status, ex.Message); }
        });
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 8,
            Children = { Ui.Hint($"{_kunjungan?.Pasien} · No. Rawat {_noRawat}"), preview, status, Ui.Bar(pilih) },
        };
        if (await dialog.ShowDialog<bool>(owner)) Ui.Ok(StatusText, "Bukti foto KFR disimpan.");
    }

    private async Task CetakAsync()
    {
        var cetak = await _service.CetakAsync(Terpilih());
        var path = FormKlinisReport.GeneratePdf(_form, cetak, await KopInstansi.MuatAsync(_settings));
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        Ui.Ok(StatusText, "Cetakan dibuka.");
    }

    private async Task CetakDaftarAsync()
    {
        if (_kunjungan is null) throw new InvalidOperationException("Data kunjungan belum dimuat.");
        if (_catatan.Count == 0) throw new InvalidOperationException("Tidak ada catatan untuk dicetak.");
        var path = FormKlinisDaftarReport.GeneratePdf(_form, _kunjungan, _catatan, await KopInstansi.MuatAsync(_settings));
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        Ui.Ok(StatusText, $"Daftar {_catatan.Count:N0} catatan dibuka sebagai PDF.");
    }

    /// <summary>Satu perintah dalam satu waktu; pesan aturan ditampilkan apa adanya.</summary>
    private async Task JalankanAsync(Func<Task> action)
    {
        if (_sibuk) return;
        _sibuk = true;
        _commands.IsEnabled = false;
        try
        {
            Ui.Info(StatusText, "Memproses...");
            await action();
            if (StatusText.Text == "Memproses...") StatusText.Text = "";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            Ui.Err(StatusText, ex.Message);
        }
        catch (Exception ex) { Ui.Err(StatusText, $"Data gagal diproses: {ex.Message}"); }
        finally
        {
            _sibuk = false;
            _commands.IsEnabled = _siap;
        }
    }
}

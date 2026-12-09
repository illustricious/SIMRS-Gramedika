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
    private readonly DataGrid _grid;
    private readonly IsianKlinis[] _kolomDaftar;
    private readonly WrapPanel _commands;
    private (string Kode, string Nama)? _akun;
    private KunjunganKlinis? _kunjungan;
    private IReadOnlyList<CatatanKlinis> _catatan = [];
    private Dictionary<string, string> _usul = new();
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
            .. (form.Tabel == "mpp_evaluasi" ? new[] { new Col("masalah_mpp", "Masalah MPP", 200) } : Array.Empty<Col>())]);
        _grid.SelectionChanged += (_, _) => { if (Ui.Selected<CatatanKlinis>(_grid) is { } c) Tampilkan(c); };

        var isi = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 24, 0) };
        isi.Children.Add(_pasien);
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

        _commands = Ui.Bar(
            Ui.Btn("Kosongkan", (_, _) => Kosongkan()),
            Ui.Btn("Simpan Baru", async (_, _) => await JalankanAsync(SimpanAsync)),
            Ui.Btn("Ubah", async (_, _) => await JalankanAsync(UbahAsync)),
            Ui.Btn("Hapus", async (_, _) => await JalankanAsync(HapusAsync)),
            Ui.Btn("Cetak", async (_, _) => await JalankanAsync(CetakAsync)));
        if (form.Tile is "btnPenilaianUlangNyeri" or "btnEdukasiPasienKeluargaRJ")
            _commands.Children.Add(Ui.Btn("Cetak Daftar", async (_, _) => await JalankanAsync(CetakDaftarAsync)));
        if (form.Tabel == "skrining_perilaku_merokok_sekolah_remaja")
            _commands.Children.Add(Ui.Btn("Master Sekolah", async (_, _) => await JalankanAsync(BukaMasterSekolahAsync)));
        if (form.Tabel == "mpp_evaluasi")
            _commands.Children.Add(Ui.Btn("Kelola Master Masalah MPP", async (_, _) => await JalankanAsync(BukaMasterMasalahMppAsync)));
        if (form.Tile == "btnLayananKedokteranFisikRehabilitasi")
        {
            _commands.Children.Add(Ui.Btn("Bukti Foto", async (_, _) => await JalankanAsync(BukaFotoKfrAsync)));
            _commands.Children.Add(Ui.Btn("Antrekan Foto", async (_, _) => await JalankanAsync(AntrekanFotoKfrAsync)));
        }
        _commands.Margin = default;
        _commands.IsEnabled = false;
        Build(form.Judul, body, null, _commands);
        Kosongkan();
    }

    /// <summary>Data kunjungan sudah dimuat; sebelum itu perintah dinonaktifkan.</summary>
    public bool Siap => _siap;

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
            var pilihan = new ComboBox { MinWidth = 160, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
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
        _keterangan.Text = _form.Keterangan?.Invoke(nilai) ?? "";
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
        Hitung();
    }

    private void Tampilkan(CatatanKlinis catatan)
    {
        _mengisi = true;
        foreach (var f in _form.Isian) Atur(f, catatan.Isi.GetValueOrDefault(f.Kolom, ""));
        _mengisi = false;
        // Catatan tersimpan ditampilkan apa adanya; saran baru berlaku sesudah isian sumbernya diubah.
        _usul = _form.Usul?.Invoke(NilaiHitung()) ?? new();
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
            var cek = new CheckBox { Content = $"{kode} — {nama}", Tag = kode, IsChecked = _masalahMppTerpilih.Contains(kode) };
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

    private async Task MuatAsync()
    {
        var (kunjungan, catatan) = await _service.MuatAsync();
        _kunjungan = kunjungan;
        _catatan = catatan;
        _alergi = await _service.AlergiAsync();
        if (_alergi is { } a && _editors[a.Kolom] is TextBox kotak) kotak.MaxLength = a.Maks;
        _pasien.Text = $"{kunjungan.Pasien} · RM {kunjungan.NoRekamMedis} · No. Rawat {_noRawat}";
        Ui.FillRows(_grid, catatan.Select(c => new GridRow(
            [c.Waktu.ToString(_form.TanggalSaja ? "dd-MM-yyyy" : "dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture), c.NamaPemilik,
             .. _kolomDaftar.Select(f => c.Isi.GetValueOrDefault(f.Kolom, "")),
             .. (_form.Tabel == "mpp_evaluasi" ? new[] { string.Join(", ", c.MasalahMpp) } : Array.Empty<string>())], c)));
        Kosongkan();
        if (_form.SatuPerKunjungan && catatan.Count == 1)
            _grid.SelectedItem = _grid.ItemsSource!.Cast<GridRow>().First();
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
        await _service.SimpanAsync(BacaWaktu(), _pemilik, BacaIsian(), MasalahMppTerpilih());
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
        await _service.UbahAsync(lama, waktu, pemilik, isi, MasalahMppTerpilih());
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

using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Data Bridging SEP VClaim (BPJSDataSEP): Input SEP, Data SEP, dan Data SEP Internal.</summary>
public sealed class SepView : PageView
{
    private static readonly Col[] Kolom =
    [
        new("no_sep", "No.SEP"), new("no_rawat", "No.Rawat"), new("nomr", "No.RM"), new("nama_pasien", "Nama Pasien"), new("tglsep", "Tgl.SEP"),
        new("tglrujukan", "Tgl.Rujukan"), new("no_rujukan", "No.Rujukan"), new("kdppkrujukan", "Kode PPK Rujukan"), new("nmppkrujukan", "Nama PPK Rujukan"),
        new("kdppkpelayanan", "Kode PPK Pelayanan"), new("nmppkpelayanan", "Nama PPK Pelayanan"), new("jenis", "Jenis"), new("catatan", "Catatan"),
        new("diagawal", "Kode Diagnosa"), new("nmdiagnosaawal", "Nama Diagnosa"), new("kdpolitujuan", "Kode Poli"), new("nmpolitujuan", "Nama Poli"),
        new("kelas", "Kelas Rawat"), new("klsnaik", "Naik Kelas"), new("pembiayaan", "Pembiayaan"), new("pjnaikkelas", "P.J.Naik Kelas"),
        new("lakalantas", "Laka Lantas"), new("user", "User Input"), new("tanggal_lahir", "Tgl.Lahir"), new("peserta", "Peserta"), new("jkel", "J.K"),
        new("no_kartu", "No.Kartu"), new("tglpulang", "Tanggal Pulang"), new("asal_rujukan", "Asal Rujukan"), new("eksekutif", "Eksekutif"),
        new("cob", "COB"), new("notelep", "No.Telp"), new("katarak", "Katarak"), new("tglkkl", "Tanggal KKL"), new("keterangankkl", "Keterangan KKL"),
        new("suplesi", "Suplesi"), new("no_sep_suplesi", "No.SEP Suplesi"), new("kdprop", "Kd Prop"), new("nmprop", "Propinsi"), new("kdkab", "Kd Kab"),
        new("nmkab", "Kabupaten"), new("kdkec", "Kd Kec"), new("nmkec", "Kecamatan"), new("noskdp", "No.SKDP"), new("kddpjp", "Kd DPJP"),
        new("nmdpdjp", "DPJP"), new("tujuankunjungan", "Tujuan Kunjungan"), new("flagprosedur", "Flag Prosedur"), new("penunjang", "Penunjang"),
        new("asesmenpelayanan", "Asesmen Pelayanan"), new("kddpjplayanan", "Kd DPJP Layan"), new("nmdpjplayanan", "DPJP Layanan"),
    ];

    private static readonly string[] YaTidak = ["0. Tidak", "1.Ya"];

    /// <summary>Kode dan nama yang dipilih lewat tombol pencarian.</summary>
    private sealed class Pilihan : Grid
    {
        private readonly TextBox _kode = new() { IsReadOnly = true, Width = 90 }, _nama = new() { IsReadOnly = true, Margin = new Thickness(4, 0) };
        public Button? Tombol { get; }

        public Pilihan(string label, Func<Task>? cari)
        {
            ColumnDefinitions = new("Auto,*,Auto");
            SetColumn(_nama, 1);
            Children.Add(_kode);
            Children.Add(_nama);
            AutomationProperties.SetName(_kode, "Kode " + label);
            AutomationProperties.SetName(_nama, label);
            if (cari is null) return;
            Tombol = TombolCari(label, cari);
            SetColumn(Tombol, 2);
            Children.Add(Tombol);
        }

        public string Kode => _kode.Text ?? "";
        public string Nama => _nama.Text ?? "";
        public void Isi(string kode, string nama) { _kode.Text = kode; _nama.Text = nama; }
    }

    private static Button TombolCari(string label, Func<Task> cari)
    {
        var b = new Button { Content = "...", MinWidth = 32, Margin = new Thickness(2, 0, 0, 0) };
        ToolTip.SetTip(b, label);
        AutomationProperties.SetName(b, "Cari " + label);
        b.Click += async (_, _) => await cari();
        return b;
    }

    private readonly AuthenticatedUser _user;
    private readonly DatabaseSettings _settings;
    private readonly SepService _service;
    private readonly BpjsRepository _referensi;
    private readonly string? _noRawatAwal;
    private readonly bool _ranapAwal;

    private readonly TabControl _tab = new();
    private readonly TextBox _noRawat = Ui.Text("No.Rawat, lalu Enter", 17), _noRm = Baca(), _nama = Baca(), _noKartu = Baca(), _lahir = Baca(), _jk = Baca(),
        _peserta = Baca(), _status = Baca(), _noRujukan = Ui.Text(maxLen: 40), _catatan = Ui.Text(maxLen: 50), _pj = Ui.Text(maxLen: 100),
        _telp = Ui.Text(maxLen: 40), _ketKkl = Ui.Text(maxLen: 50), _noLp = Ui.Text(maxLen: 40), _sepSuplesi = Ui.Text(maxLen: 40), _noSkdp = Ui.Text(maxLen: 40);
    private readonly CalendarDatePicker _tglSep = Tanggal(), _tglRujuk = Tanggal(), _tglKkl = Tanggal();
    private readonly ComboBox _jenis = Ui.Choice(["1. Ranap", "2. Ralan"], "2. Ralan"), _kelas = Ui.Choice(["1. Kelas 1", "2. Kelas 2", "3. Kelas 3"], "3. Kelas 3"),
        _naik = Ui.Choice(["", "1. VVIP", "2. VIP", "3. Kelas I", "4. Kelas II", "5. Kelas III", "6. ICCU", "7. ICU", "8. Diatas Kelas 1"]),
        _biaya = Ui.Choice(["", "1. Pribadi", "2. Pemberi Kerja", "3. Asuransi Lain"]),
        _asal = Ui.Choice(["1. Faskes 1", "2. Faskes 2(RS)"]), _eksekutif = Ui.Choice(YaTidak), _cob = Ui.Choice(YaTidak), _katarak = Ui.Choice(YaTidak),
        _laka = Ui.Choice(["0. Bukan KLL", "1. KLL Bukan KK", "2. KLL dan KK", "3. KK"]), _suplesi = Ui.Choice(YaTidak),
        _tujuan = Ui.Choice(["0. Normal", "1. Prosedur", "2. Konsul Dokter"]),
        _flag = Ui.Choice(["", "0. Prosedur Tidak Berkelanjutan", "1. Prosedur dan Terapi Berkelanjutan"]),
        _penunjang = Ui.Choice(["", "1. Radioterapi", "2. Kemoterapi", "3. Rehabilitasi Medik", "4. Rehabilitasi Psikososial", "5. Transfusi Darah",
            "6. Pelayanan Gigi", "7. Laboratorium", "8. USG", "9. Farmasi", "10. Lain-Lain", "11. MRI", "12. HEMODIALISA"]),
        _asesmen = Ui.Choice(["", "1. Poli spesialis tidak tersedia pada hari sebelumnya", "2. Jam Poli telah berakhir pada hari sebelumnya",
            "3. Spesialis yang dimaksud tidak praktek pada hari sebelumnya", "4. Atas Instruksi RS", "5. Tujuan Kontrol"]);
    private readonly Pilihan _ppk = new("PPK Pelayanan", null), _ppkRujukan, _diagnosa, _poli, _dpjp, _dpjpLayan, _propinsi, _kabupaten, _kecamatan;
    private readonly DataGrid _grid = Ui.Grid(Kolom), _gridInternal = Ui.Grid(Kolom);
    private readonly CalendarDatePicker _dari = Tanggal(), _sampai = Tanggal(), _dariInternal = Tanggal(), _sampaiInternal = Tanggal();
    private readonly TextBox _cari = Ui.Text("Key Word"), _cariInternal = Ui.Text("Key Word");
    private readonly TextBlock _asalData = Ui.Hint("");
    private readonly WrapPanel _perintah;

    private SepData _pasien = new();
    private string? _sepDipilih;
    private bool _dariInternalTab, _mengisi, _sibuk;
    private string _saringJenis = "";
    private bool? _rujukSama;

    private static TextBox Baca() => new() { IsReadOnly = true, MinWidth = 160 };
    private static CalendarDatePicker Tanggal() => new() { SelectedDate = DateTime.Today };

    public SepView(AuthenticatedUser user, string? noRawat = null, bool ranap = false, DatabaseSettings? settings = null, BpjsClient? client = null)
    {
        _user = user;
        _noRawatAwal = noRawat;
        _ranapAwal = ranap;
        _settings = settings ?? DatabaseSettings.Load();
        client ??= new BpjsClient(_settings);
        _service = new(_settings, user.KodeLegacy, client);
        _referensi = new(_settings, client);

        _ppkRujukan = new("PPK Rujukan", () => ReferensiAsync("btnCekBPJSFaskes", _ppkRujukan!));
        _diagnosa = new("Diagnosa Awal", () => ReferensiAsync("btnCekBPJSDiagnosa", _diagnosa!));
        _poli = new("Poli Tujuan", () => ReferensiAsync("btnCekBPJSPoli", _poli!));
        _dpjp = new("Dokter DPJP", () => DokterAsync(_dpjp!));
        _dpjpLayan = new("DPJP Layanan", () => DokterAsync(_dpjpLayan!));
        _propinsi = new("Propinsi KLL", () => WilayahAsync("btnCekReferensiPropinsiBPJS", _propinsi!, null, ""));
        _kabupaten = new("Kabupaten KLL", () => WilayahAsync("btnCekReferensiKabupatenBPJS", _kabupaten!, "propinsi", _propinsi.Kode));
        _kecamatan = new("Kecamatan KLL", () => WilayahAsync("btnCekReferensiKecamatanBPJS", _kecamatan!, "kabupaten", _kabupaten.Kode));

        _tab.Items.Add(new TabItem { Header = "Input SEP", Content = FormInput() });
        _tab.Items.Add(new TabItem { Header = "Data SEP", Content = Daftar(_grid, _dari, _sampai, _cari, false) });
        _tab.Items.Add(new TabItem { Header = "Data SEP Internal", Content = Daftar(_gridInternal, _dariInternal, _sampaiInternal, _cariInternal, true) });
        _tab.SelectionChanged += async (_, e) => { if (ReferenceEquals(e.Source, _tab) && _tab.SelectedIndex > 0) await CariAsync(); };
        PasangMenu();

        bool sep = user.HasPermission(SepService.Izin), ubah = user.HasPermission(SepService.IzinUbahHapus);
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(TerbitAsync), sep);
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync(), ubah);
        hapus.Classes.Add("danger");
        _perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus, Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakDaftarAsync), sep),
            Ui.Btn("Ganti", async (_, _) => await KerjaAsync(GantiAsync), ubah), Ui.Btn("Semua", async (_, _) => await SemuaAsync()));
        _perintah.Margin = default;
        HitungRecord(_grid);
        HitungRecord(_gridInternal);
        Build("Data Bridging SEP VClaim", _tab, null, _perintah);
        Isi(new SepData { Catatan = "" });
    }

    private ScrollViewer FormInput()
    {
        _noRawat.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            await MuatAsync(_noRawat.Text ?? "", Kode(_jenis) == "1");
        };
        _jenis.SelectionChanged += (_, _) => { if (!_mengisi) AturJenis(); };
        _naik.SelectionChanged += (_, _) =>
        {
            if (_mengisi) return;
            if (_naik.SelectedIndex <= 0) _biaya.SelectedIndex = 0;
            else if (_biaya.SelectedIndex <= 0) _biaya.SelectedIndex = 1;
        };
        _tujuan.SelectionChanged += (_, _) => { if (!_mengisi) AturTujuan(); };
        _laka.SelectionChanged += (_, _) => { if (!_mengisi) AturLaka(); };

        static Control Dampingi(Control isian, params Button[] tombol)
        {
            var g = new Grid { ColumnDefinitions = new("*,Auto") };
            var kanan = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
            kanan.Children.AddRange(tombol);
            Grid.SetColumn(kanan, 1);
            g.Children.Add(isian);
            g.Children.Add(kanan);
            return g;
        }
        var baris = new (string, Control)[]
        {
            ("No.Rawat", _noRawat), ("No.RM", _noRm), ("Nama Pasien", _nama), ("No.Kartu", _noKartu), ("Tgl.Lahir", _lahir), ("J.K.", _jk),
            ("Peserta", _peserta), ("Status", _status), ("Tgl.SEP", _tglSep), ("Tgl.Rujuk", _tglRujuk),
            ("No.Rujukan", Dampingi(_noRujukan, TombolCari("Histori Pelayanan", HistoriAsync), TombolCari("Riwayat Rujukan", RiwayatRujukanAsync))),
            ("No.SKDP/SPRI", Dampingi(_noSkdp, TombolCari("Rencana Kontrol", () => SuratAsync(false)), TombolCari("Perintah Rawat Inap", () => SuratAsync(true)))),
            ("PPK Pelayanan", _ppk), ("Asal Rujukan", _asal), ("PPK Rujukan", _ppkRujukan),

            ("Jns.Pelayanan", _jenis), ("Diagnosa Awal", _diagnosa), ("Poli Tujuan", _poli), ("Dokter DPJP", _dpjp), ("DPJP Layanan", _dpjpLayan),
            ("Kelas", _kelas), ("Naik Kelas", _naik), ("Pembiayaan", _biaya), ("P.J. Naik Kelas", _pj), ("Eksekutif", _eksekutif), ("COB", _cob),
            ("Katarak", _katarak), ("Catatan", _catatan), ("No.Telp", _telp), ("Tujuan Kunjungan", _tujuan),

            ("Flag Prosedur", _flag), ("Penunjang", _penunjang), ("Asesmen Pelayanan", _asesmen), ("Laka Lantas", _laka), ("Tgl", _tglKkl),
            ("Keterangan", _ketKkl), ("No.LP", _noLp), ("Suplesi", _suplesi), ("SEP Suplesi", Dampingi(_sepSuplesi, TombolCari("Suplesi Jasa Raharja", SuplesiAsync))),
            ("Propinsi KLL", _propinsi), ("Kabupaten KLL", _kabupaten), ("Kecamatan KLL", _kecamatan),
        };
        foreach (var (label, c) in baris)
            if (c is TextBox or ComboBox or CalendarDatePicker) AutomationProperties.SetName(c, label);
        return new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel { Margin = new Thickness(4, 6, 14, 6), Children = { _asalData, Ui.FormColumns(baris, 3) } },
        };
    }

    private DockPanel Daftar(DataGrid grid, CalendarDatePicker dari, CalendarDatePicker sampai, TextBox cari, bool dalam)
    {
        cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await CariAsync(); };
        var bar = Ui.Bar(Ui.L("Tgl. SEP"), dari, Ui.L("s.d."), sampai, Ui.L("Key Word"), cari, Ui.Btn("Cari", async (_, _) => await CariAsync()));
        bar.Margin = new Thickness(0, 6, 0, 0);
        DockPanel.SetDock(bar, Dock.Bottom);
        grid.SelectionChanged += (_, _) =>
        {
            if (Ui.Selected<Row>(grid) is not { } r) return;
            Isi(SepService.DariBaris(r));
            _sepDipilih = r.S("no_sep");
            _dariInternalTab = dalam;
            _asalData.Text = $"Data SEP {_sepDipilih}{(dalam ? " (internal)" : "")}. Ubah lalu tekan Ganti, atau tekan Baru untuk pasien lain.";
        };
        grid.DoubleTapped += (_, _) => { if (Ui.Selected<Row>(grid) is not null) _tab.SelectedIndex = 0; };
        return new DockPanel { Children = { bar, grid } };
    }

    private void PasangMenu()
    {
        var sep = _user.HasPermission(SepService.Izin);
        MenuItem Item(string label, Func<Task> kerja, bool boleh = true)
        {
            var m = new MenuItem { Header = label, IsEnabled = boleh };
            m.Click += async (_, _) => await kerja();
            return m;
        }
        // Popup1 Khanza, pada No.Kartu.
        _noKartu.ContextFlyout = null;
        _noKartu.ContextMenu = new ContextMenu
        {
            ItemsSource = new[]
            {
                Item("Pengajuan SEP Backdate", () => PengajuanAsync("Pengajuan SEP Backdate", false, false), sep),
                Item("Aproval SEP Backdate", () => PengajuanAsync("Aproval SEP Backdate", false, true), sep),
                Item("Aproval SEP Finger", () => PengajuanAsync("Aproval SEP Finger", true, true), sep),
                Item("Pengajuan SEP Finger", () => PengajuanAsync("Pengajuan SEP Finger", true, false), sep),
                Item("Ambil SEP di VClaim", AmbilAsync, sep),
                Item("Status Finger", () => KerjaAsync(async () =>
                    Ui.Info(StatusText, await _service.StatusFingerAsync(_noKartu.Text ?? "", Hari(_tglSep)))), sep),
            },
        };
        foreach (var dalam in new[] { false, true })
        {
            Func<Task> Tampil(string jenis, bool? sama) => async () => { (_saringJenis, _rujukSama) = (jenis, sama); await CariAsync(); };
            var isi = new List<MenuItem> { Item("Print SEP Model 1", () => KerjaAsync(CetakSepAsync), sep) };
            if (!dalam) isi.Add(Item("Update Tanggal Pulang", PulangAsync, sep));
            isi.Add(Item("Detail SEP Peserta", DetailAsync, sep));
            var grid = dalam ? _gridInternal : _grid;
            isi.Add(Item("Surat Kontrol VClaim", () => BukaDariSepAsync(grid, "Surat Kontrol VClaim", n => new SuratBpjsView(_user, false, n, _settings)), _user.HasPermission(SuratBpjsService.IzinKontrol)));
            isi.Add(Item("Surat PRI VClaim", () => BukaDariSepAsync(grid, "Surat PRI VClaim", n => new SuratBpjsView(_user, true, n, _settings), rawat: true), _user.HasPermission(SuratBpjsService.IzinSpri)));
            isi.Add(Item("Rujukan Keluar VClaim", () => BukaDariSepAsync(grid, "Rujukan Keluar VClaim", n => new RujukanKeluarView(_user, n, _settings)),
                _user.HasPermission(RujukanBpjsService.Izin)));
            isi.Add(Item("Program PRB", () => BukaDariSepAsync(grid, "Program PRB di VClaim", n => new PrbView(_user, n, _settings)),
                _user.HasPermission(PrbService.Izin)));
            isi.Add(Item("Tampilkan Tanggal SEP & Tanggal Rujuk Sama", Tampil("", true)));
            isi.Add(Item("Tampilkan Tanggal SEP & Tanggal Rujuk Beda", Tampil("", false)));
            isi.Add(Item("Tampilkan SEP Rawat Jalan", Tampil("2", null)));
            isi.Add(Item("Tampilkan SEP Rawat Inap", Tampil("1", null)));
            (dalam ? _gridInternal : _grid).ContextMenu = new ContextMenu { ItemsSource = isi };
        }
    }

    public override async Task ReloadAsync()
    {
        if (_noRawatAwal is null) return;
        _cari.Text = _cariInternal.Text = _noRawatAwal;
        await MuatAsync(_noRawatAwal, _ranapAwal);
    }

    private Task MuatAsync(string noRawat, bool ranap) => KerjaAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(noRawat)) throw new InvalidOperationException("No.Rawat tidak boleh kosong.");
        // Data pasien sebelumnya dibuang dulu supaya tidak terkirim atas nama pasien baru bila pemuatan gagal.
        Kosongkan();
        _noRawat.Text = noRawat;
        var d = await _service.MuatKunjunganAsync(noRawat, ranap);
        Isi(d);
        Ui.Info(StatusText, d.Prb.Length > 0 ? $"Peserta {d.Status}. Info PRB: {d.Prb}" : $"Peserta {d.Status}.");
    });

    // ---- isian ----

    private static string Kode(ComboBox c) => ((c.SelectedItem as string) ?? "").Split('.')[0].Trim();
    private static void Pilih(ComboBox c, string kode) =>
        c.SelectedIndex = Math.Max(0, ((IEnumerable<string>)c.ItemsSource!).ToList().FindIndex(i => i.Split('.')[0].Trim() == kode));
    private static DateOnly Hari(CalendarDatePicker p) =>
        DateOnly.FromDateTime(p.SelectedDate ?? throw new InvalidOperationException("Tanggal tidak boleh kosong."));
    private static void Atur(CalendarDatePicker p, DateOnly t) => p.SelectedDate = t.ToDateTime(TimeOnly.MinValue);
    private static string T(TextBox t) => t.Text?.Trim() ?? "";

    private void Isi(SepData d)
    {
        _mengisi = true;
        _pasien = d;
        _sepDipilih = null;
        _asalData.Text = "";
        (_noRawat.Text, _noRm.Text, _nama.Text, _noKartu.Text, _lahir.Text) = (d.NoRawat, d.NoRm, d.Nama, d.NoKartu, d.TanggalLahir);
        (_jk.Text, _peserta.Text, _status.Text, _noRujukan.Text, _noSkdp.Text) = (d.JenisKelamin, d.Peserta, d.Status, d.NoRujukan, d.NoSkdp);
        (_catatan.Text, _pj.Text, _telp.Text, _ketKkl.Text, _noLp.Text, _sepSuplesi.Text) = (d.Catatan, d.PenanggungJawab, d.NoTelp, d.KeteranganKkl, d.NoLp, d.NoSepSuplesi);
        Atur(_tglSep, d.TanggalSep);
        Atur(_tglRujuk, d.TanggalRujukan);
        Atur(_tglKkl, d.TanggalKkl);
        foreach (var (c, v) in new[]
        {
            (_jenis, d.Jenis), (_kelas, d.Kelas), (_naik, d.NaikKelas), (_biaya, d.Pembiayaan), (_asal, d.AsalRujukan), (_laka, d.LakaLantas),
            (_eksekutif, d.Eksekutif ? "1" : "0"), (_cob, d.Cob ? "1" : "0"), (_katarak, d.Katarak ? "1" : "0"), (_suplesi, d.Suplesi ? "1" : "0"),
            (_tujuan, d.TujuanKunjungan), (_flag, d.FlagProsedur), (_penunjang, d.Penunjang), (_asesmen, d.Asesmen),
        }) Pilih(c, v);
        _ppk.Isi(d.KodePpk, d.NamaPpk);
        _ppkRujukan.Isi(d.KodePpkRujukan, d.NamaPpkRujukan);
        _diagnosa.Isi(d.KodeDiagnosa, d.NamaDiagnosa);
        _poli.Isi(d.KodePoli, d.NamaPoli);
        _dpjp.Isi(d.KodeDpjp, d.NamaDpjp);
        _dpjpLayan.Isi(d.KodeDpjpLayan, d.NamaDpjpLayan);
        _propinsi.Isi(d.KodePropinsi, d.NamaPropinsi);
        _kabupaten.Isi(d.KodeKabupaten, d.NamaKabupaten);
        _kecamatan.Isi(d.KodeKecamatan, d.NamaKecamatan);
        AturJenis();
        AturTujuan();
        AturLaka();
        _mengisi = false;
    }

    private SepData AmbilIsian()
    {
        if (_pasien.NoRawat.Length > 0 && T(_noRawat) != _pasien.NoRawat)
            throw new InvalidOperationException("No.Rawat diubah tetapi pasiennya belum dimuat. Tekan Enter di No.Rawat.");
        return _pasien with
        {
            TanggalSep = Hari(_tglSep), TanggalRujukan = Hari(_tglRujuk), NoRujukan = T(_noRujukan), NoSkdp = T(_noSkdp),
            KodePpkRujukan = _ppkRujukan.Kode, NamaPpkRujukan = _ppkRujukan.Nama, Jenis = Kode(_jenis), Catatan = T(_catatan),
            KodeDiagnosa = _diagnosa.Kode, NamaDiagnosa = _diagnosa.Nama, KodePoli = _poli.Kode, NamaPoli = _poli.Nama, Kelas = Kode(_kelas),
            NaikKelas = Kode(_naik), Pembiayaan = Kode(_biaya), PenanggungJawab = T(_pj), AsalRujukan = Kode(_asal),
            Eksekutif = Kode(_eksekutif) == "1", Cob = Kode(_cob) == "1", Katarak = Kode(_katarak) == "1", NoTelp = T(_telp),
            LakaLantas = Kode(_laka), TanggalKkl = Hari(_tglKkl), KeteranganKkl = T(_ketKkl), NoLp = T(_noLp),
            Suplesi = Kode(_suplesi) == "1", NoSepSuplesi = T(_sepSuplesi), KodePropinsi = _propinsi.Kode, NamaPropinsi = _propinsi.Nama,
            KodeKabupaten = _kabupaten.Kode, NamaKabupaten = _kabupaten.Nama, KodeKecamatan = _kecamatan.Kode, NamaKecamatan = _kecamatan.Nama,
            KodeDpjp = _dpjp.Kode, NamaDpjp = _dpjp.Nama, TujuanKunjungan = Kode(_tujuan), FlagProsedur = Kode(_flag), Penunjang = Kode(_penunjang),
            Asesmen = Kode(_asesmen), KodeDpjpLayan = _dpjpLayan.Kode, NamaDpjpLayan = _dpjpLayan.Nama,
        };
    }

    private void Kosongkan()
    {
        _grid.SelectedItem = _gridInternal.SelectedItem = null;
        Isi(new SepData { Catatan = "" });
    }

    private void AturJenis()
    {
        var ranap = Kode(_jenis) == "1";
        _poli.IsEnabled = _dpjpLayan.IsEnabled = !ranap;
        _naik.IsEnabled = _biaya.IsEnabled = _pj.IsEnabled = ranap;
        if (_mengisi) return;
        if (ranap)
        {
            _poli.Isi("", "");
            _dpjpLayan.Isi("", "");
        }
        else
        {
            _naik.SelectedIndex = _biaya.SelectedIndex = 0;
            _pj.Text = "";
        }
    }

    private void AturTujuan()
    {
        var tujuan = Kode(_tujuan);
        _flag.IsEnabled = _penunjang.IsEnabled = tujuan != "0";
        _asesmen.IsEnabled = tujuan != "1";
        if (_mengisi) return;
        if (tujuan == "0") _flag.SelectedIndex = _penunjang.SelectedIndex = 0;
        else
        {
            if (tujuan == "1") _asesmen.SelectedIndex = 0;
            if (_flag.SelectedIndex <= 0) _flag.SelectedIndex = 2;
            if (_penunjang.SelectedIndex <= 0) _penunjang.SelectedIndex = 10;
        }
    }

    private void AturLaka()
    {
        var kll = Kode(_laka) != "0";
        _tglKkl.IsEnabled = _ketKkl.IsEnabled = _noLp.IsEnabled = kll;
        if (!kll && !_mengisi) _ketKkl.Text = "";
    }

    // ---- pencarian ----

    private async Task<Row?> PilihAsync(PilihDialog dialog) => await dialog.ShowForAsync(this) ? dialog.Terpilih : null;

    private static Col[] KolomSpec(BpjsSpec s) => s.Kolom.Select(k => new Col(k.Sumber, k.Judul)).ToArray();

    private async Task ReferensiAsync(string tile, Pilihan tujuan)
    {
        var s = BpjsSpecs.Tiles[tile];
        if (await PilihAsync(new(s.Judul, KolomSpec(s), k => _referensi.CariAsync(s, new Dictionary<string, string> { ["cari"] = k }), s.Isian[0].Label)) is { } r)
            tujuan.Isi(r.S("kode"), r.S("nama"));
    }

    private async Task WilayahAsync(string tile, Pilihan tujuan, string? induk, string kodeInduk)
    {
        var s = BpjsSpecs.Tiles[tile];
        if (induk is not null && kodeInduk.Length == 0) { Ui.Err(StatusText, $"Pilih {(induk == "propinsi" ? "propinsi" : "kabupaten")} lebih dulu."); return; }
        var isian = new Dictionary<string, string>();
        if (induk is not null) isian[induk] = kodeInduk;
        if (await PilihAsync(new(s.Judul, KolomSpec(s), _ => _referensi.CariAsync(s, isian))) is not { } r) return;
        tujuan.Isi(r.S("kode"), r.S("nama"));
        // Wilayah di bawahnya tidak lagi cocok dengan induk yang baru.
        if (tujuan == _propinsi) _kabupaten.Isi("", "");
        if (tujuan != _kecamatan) _kecamatan.Isi("", "");
    }

    private async Task DokterAsync(Pilihan tujuan)
    {
        var s = BpjsSpecs.Tiles["btnCekReferensiDokterDPJPBPJS"];
        var pelayanan = Kode(_jenis) == "1" ? "Rawat Inap" : "Rawat Jalan";
        var tanggal = (_tglSep.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (await PilihAsync(new(s.Judul, KolomSpec(s), async k =>
                (await _referensi.CariAsync(s, new Dictionary<string, string> { ["spesialis"] = k, ["tanggal"] = tanggal })).Where(r => r.S("#") == pelayanan).ToList(),
                "Kode Spesialis", _poli.Kode)) is not { } r) return;
        tujuan.Isi(r.S("kode"), r.S("nama"));
        if (tujuan == _dpjp && Kode(_jenis) == "2") _dpjpLayan.Isi(r.S("kode"), r.S("nama"));
    }

    private bool AdaKartu()
    {
        if (T(_noKartu).Length > 0) return true;
        Ui.Err(StatusText, "Muat pasien lebih dulu.");
        return false;
    }

    private async Task RiwayatRujukanAsync()
    {
        if (!AdaKartu()) return;
        var s = BpjsSpecs.RujukanSep;
        if (await PilihAsync(new(s.Judul, KolomSpec(s), _ => _referensi.CariAsync(s, new Dictionary<string, string> { ["nokartu"] = T(_noKartu) }))) is not { } r) return;
        _noRujukan.Text = r.S("noKunjungan");
        _diagnosa.Isi(r.S("diagnosa.kode"), r.S("diagnosa.nama"));
        if (Kode(_jenis) == "2") _poli.Isi(r.S("poliRujukan.kode"), r.S("poliRujukan.nama"));
        _ppkRujukan.Isi(r.S("provPerujuk.kode"), r.S("provPerujuk.nama"));
        Pilih(_asal, r.S("#") == "RS" ? "2" : "1");
        if (DateOnly.TryParseExact(r.S("tglKunjungan"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) Atur(_tglRujuk, t);
    }

    private async Task HistoriAsync()
    {
        if (!AdaKartu()) return;
        var s = BpjsSpecs.Tiles["btnBPJSHistoriPelayanan"];
        var isian = new Dictionary<string, string>
        {
            ["nokartu"] = T(_noKartu), ["dari"] = DateTime.Today.AddDays(-89).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["sampai"] = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };
        // Khanza memakai isi sel yang diklik; untuk kontrol pasca ranap yang dibutuhkan adalah No.SEP.
        if (await PilihAsync(new("Histori Pelayanan: No.SEP menjadi No.Rujukan", KolomSpec(s), _ => _referensi.CariAsync(s, isian))) is { } r)
            _noRujukan.Text = r.S("noSep");
    }

    private async Task SuratAsync(bool spri)
    {
        if (!AdaKartu()) return;
        if (await PilihAsync(new(spri ? "Perintah Rawat Inap" : "Rencana Kontrol",
                [new("no_surat", "No.Surat"), new("tgl_rencana", "Tgl.Kontrol"), new("nm_dokter_bpjs", "Nama Dokter/Spesialis"), new("nm_poli_bpjs", "Nama Poli/Unit")],
                _ => _service.SuratAsync(T(_noKartu), spri))) is { } r) _noSkdp.Text = r.S("no_surat");
    }

    private async Task SuplesiAsync()
    {
        if (!AdaKartu()) return;
        var s = BpjsSpecs.Tiles["btnBPJSSuplesiJasaRaharja"];
        var isian = new Dictionary<string, string>
        {
            ["nokartu"] = T(_noKartu), ["tanggal"] = (_tglSep.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };
        if (await PilihAsync(new(s.Judul, KolomSpec(s), _ => _referensi.CariAsync(s, isian))) is not { } r) return;
        _sepSuplesi.Text = r.S("noSepAwal");
        _noLp.Text = r.S("noSuratJaminan");
    }

    // ---- perintah ----

    /// <summary>Satu pekerjaan pada satu waktu, supaya klik ganda tidak menerbitkan dua SEP.</summary>
    private async Task KerjaAsync(Func<Task> kerja)
    {
        if (_sibuk) return;
        _sibuk = true;
        _perintah.IsEnabled = _tab.IsEnabled = false;
        string? penting = null;
        try
        {
            await RunAsync(async () =>
            {
                try { await kerja(); }
                catch (HasilTidakPastiException ex) { penting = ex.Message; throw; }
            });
        }
        finally
        {
            _sibuk = false;
            _perintah.IsEnabled = _tab.IsEnabled = true;
        }
        if (penting is not null) await Dialogs.InfoAsync(this, "Periksa SEP", penting);
    }

    private async Task TerbitAsync()
    {
        if (_sepDipilih is not null)
            throw new InvalidOperationException($"Isian ini berasal dari SEP {_sepDipilih}. Tekan Ganti untuk mengubahnya, atau Baru untuk SEP baru.");
        var hasil = await _service.TerbitAsync(AmbilIsian());
        Kosongkan();
        var pesan = $"SEP {hasil.NoSep} terbit.";
        if (hasil.Catatan.Length > 0) pesan += " " + hasil.Catatan;
        Ui.Ok(StatusText, pesan);
        if (hasil.Internal)
            await Dialogs.InfoAsync(this, "SEP Internal", $"No.SEP {hasil.NoSep} sudah terbit sebelumnya, terdeteksi sebagai SEP internal.\nBerpotensi tidak dibayar BPJS.");
    }

    private async Task GantiAsync()
    {
        if (_sepDipilih is not { } nomor) throw new InvalidOperationException("Silakan pilih dulu data yang mau diganti.");
        if (_dariInternalTab) throw new InvalidOperationException("SEP Internal tidak bisa diubah.");
        await _service.UbahAsync(nomor, AmbilIsian());
        Kosongkan();
        _tab.SelectedIndex = 1;
        await MuatDaftarAsync();
        Ui.Ok(StatusText, $"SEP {nomor} berhasil diubah.");
    }

    private async Task HapusAsync()
    {
        if (_sibuk) return;
        var dalam = _tab.SelectedIndex == 2;
        if (_tab.SelectedIndex == 0 || Ui.Selected<Row>(dalam ? _gridInternal : _grid) is not { } r)
        {
            Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus di Data SEP atau Data SEP Internal.");
            return;
        }
        var nomor = r.S("no_sep");
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Eeiiiiiits, udah bener No.SEP {nomor} mau dihapus..??")) return;
        await KerjaAsync(async () =>
        {
            if (dalam) await _service.HapusInternalAsync(nomor, r.S("noskdp"), r.S("tglrujukan"), r.S("kdpolitujuan"));
            else await _service.HapusAsync(nomor);
            Kosongkan();
            await MuatDaftarAsync();
            Ui.Ok(StatusText, $"SEP {nomor} terhapus.");
        });
    }

    private async Task PulangAsync()
    {
        if (_sibuk || Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data SEP."); return; }
        var nomor = r.S("no_sep");
        if (!await new PulangSepDialog(nomor, p => _service.PulangAsync(nomor, p)).ShowForAsync(this)) return;
        await CariAsync();
        Ui.Ok(StatusText, "Proses update pulang di BPJS selesai. Perbarui juga kamar inap bila pasien rawat inap.");
    }

    private async Task PengajuanAsync(string nama, bool finger, bool aproval)
    {
        if (_sibuk || !AdaKartu()) return;
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Kirim {nama} untuk {_nama.Text}, tanggal {_tglSep.SelectedDate:dd/MM/yyyy}?")) return;
        await KerjaAsync(async () =>
        {
            await _service.PengajuanAsync(AmbilIsian(), finger, aproval);
            Ui.Ok(StatusText, $"{nama} berhasil dikirim.");
        });
    }

    private async Task AmbilAsync()
    {
        if (_sibuk || !AdaKartu()) return;
        if (_sepDipilih is not null) { Ui.Err(StatusText, "Tekan Baru lalu muat pasiennya lebih dulu."); return; }
        SepData d;
        try { d = AmbilIsian(); }
        catch (InvalidOperationException ex) { Ui.Err(StatusText, ex.Message); return; }
        if (!await new AmbilSepDialog(_service, d).ShowForAsync(this)) return;
        Kosongkan();
        Ui.Ok(StatusText, "SEP dari VClaim tersimpan.");
    }

    private async Task DetailAsync()
    {
        if (Ui.Selected<Row>(_tab.SelectedIndex == 2 ? _gridInternal : _grid) is not { } r || TopLevel.GetTopLevel(this) is not Window pemilik)
        {
            Ui.Err(StatusText, "Silakan pilih dulu data SEP.");
            return;
        }
        var view = new BpjsView(BpjsSpecs.Tiles["btnCekSEP"], _referensi, r.S("no_sep"));
        var jendela = new GramedikaWindow { Title = "Detail SEP Peserta", Width = 900, Height = 640, Content = view, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        view.BackRequested += (_, _) => jendela.Close();
        jendela.Opened += async (_, _) => await view.ReloadAsync();
        await jendela.ShowDialog(pemilik);
    }

    /// <param name="rawat">Layar memuat dari No.Rawat; selain itu dari No.SEP baris yang dipilih.</param>
    private async Task BukaDariSepAsync(DataGrid grid, string judul, Func<string, PageView> buat, bool rawat = false)
    {
        if (Ui.Selected<Row>(grid) is not { } r || TopLevel.GetTopLevel(this) is not Window pemilik)
        {
            Ui.Err(StatusText, "Silakan pilih dulu data SEP.");
            return;
        }
        var view = buat(r.S(rawat ? "no_rawat" : "no_sep"));
        var jendela = new GramedikaWindow { Title = judul, Width = 1100, Height = 720, Content = view,
            WindowStartupLocation = WindowStartupLocation.CenterOwner };
        view.BackRequested += (_, _) => jendela.Close();
        jendela.Opened += async (_, _) => await view.ReloadAsync();
        await jendela.ShowDialog(pemilik);
    }

    private Task CariAsync() => KerjaAsync(MuatDaftarAsync);

    private async Task MuatDaftarAsync()
    {
        if (_tab.SelectedIndex == 2)
            Ui.Fill(_gridInternal, await _service.DaftarAsync(true, Hari(_dariInternal), Hari(_sampaiInternal), T(_cariInternal), _saringJenis, _rujukSama));
        else if (_tab.SelectedIndex == 1)
            Ui.Fill(_grid, await _service.DaftarAsync(false, Hari(_dari), Hari(_sampai), T(_cari), _saringJenis, _rujukSama));
    }

    private async Task SemuaAsync()
    {
        (_saringJenis, _rujukSama) = ("", null);
        (_tab.SelectedIndex == 2 ? _cariInternal : _cari).Text = "";
        await CariAsync();
    }

    private static void Buka(string path) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });

    private async Task CetakDaftarAsync()
    {
        var dalam = _tab.SelectedIndex == 2;
        var grid = dalam ? _gridInternal : _grid;
        var baris = (grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (_tab.SelectedIndex == 0 || baris.Count == 0) throw new InvalidOperationException("Tampilkan Data SEP lebih dulu, belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf(dalam ? "Data Bridging SEP Internal" : "Data Bridging SEP",
            $"Tgl. SEP {Hari(dalam ? _dariInternal : _dari):dd/MM/yyyy} s.d. {Hari(dalam ? _sampaiInternal : _sampai):dd/MM/yyyy}",
            Kolom, baris, [], await KopInstansi.MuatAsync(_settings), detailPerBaris: true));
        Ui.Ok(StatusText, "PDF dibuat.");
    }

    private async Task CetakSepAsync()
    {
        if (Ui.Selected<Row>(_tab.SelectedIndex == 2 ? _gridInternal : _grid) is not { } r) throw new InvalidOperationException("Silakan pilih dulu data SEP.");
        var nomor = r.S("no_sep");
        var (prb, logo) = await _service.BahanCetakAsync(nomor);
        Buka(SepReport.GeneratePdf(nomor, SepService.DariBaris(r), (await KopInstansi.MuatAsync(_settings)).Nama, prb, logo));
        Ui.Ok(StatusText, "PDF SEP dibuat.");
    }
}

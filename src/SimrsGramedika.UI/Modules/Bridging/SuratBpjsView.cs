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

/// <summary>Surat Kontrol VClaim (BPJSSuratKontrol) dan Surat PRI VClaim (BPJSSPRI): input dan daftar.</summary>
public sealed class SuratBpjsView : PageView
{
    private readonly AuthenticatedUser _user;
    private readonly DatabaseSettings _settings;
    private readonly SuratBpjsService _service;
    private readonly BpjsRepository _referensi;
    private readonly bool _spri;
    private readonly string? _awal;

    private readonly TabControl _tab = new();
    private readonly TextBox _nomor = Ui.Text(maxLen: 40), _noRawat = Baca(), _noKartu = Baca(), _noRm = Baca(), _nama = Baca(), _lahir = Baca(),
        _jk = Baca(), _diagnosa = Baca(), _noSurat = Baca(), _kodePoli = Baca(), _namaPoli = Baca(), _kodeDokter = Baca(), _namaDokter = Baca();
    private readonly CalendarDatePicker _tglSurat = Tanggal(), _tglRencana = Tanggal(), _dari = Tanggal(), _sampai = Tanggal();
    private readonly ComboBox _statusPrb = Ui.Choice(SuratBpjsService.StatusPrb);
    private readonly Dictionary<string, Control> _prb = [];
    private readonly Control _panelPrb;
    private readonly DataGrid _grid;
    private readonly Col[] _kolom;
    private readonly TextBox _cari = Ui.Text("Key Word");
    private readonly WrapPanel _perintah;

    private SuratBpjs _surat;
    private bool _sibuk;

    private static TextBox Baca() => new() { IsReadOnly = true, MinWidth = 160 };
    private static CalendarDatePicker Tanggal() => new() { SelectedDate = DateTime.Today };
    private string Judul => _spri ? "SPRI" : "Surat Kontrol";

    public SuratBpjsView(AuthenticatedUser user, bool spri, string? noRawat = null, DatabaseSettings? settings = null, BpjsClient? client = null)
    {
        (_user, _spri, _awal) = (user, spri, noRawat);
        _settings = settings ?? DatabaseSettings.Load();
        client ??= new BpjsClient(_settings);
        _service = new(_settings, user.KodeLegacy, client);
        _referensi = new(_settings, client);
        _surat = new() { Spri = spri };
        _kolom = KolomDaftar(spri);
        _grid = Ui.Grid(_kolom);
        _panelPrb = IsianPrb();

        _tab.Items.Add(new TabItem { Header = "Input " + Judul, Content = FormInput() });
        _tab.Items.Add(new TabItem { Header = "Data " + Judul, Content = Daftar() });
        _tab.SelectionChanged += async (_, e) => { if (ReferenceEquals(e.Source, _tab) && _tab.SelectedIndex == 1) await KerjaAsync(MuatDaftarAsync); };

        var boleh = user.HasPermission(spri ? SuratBpjsService.IzinSpri : SuratBpjsService.IzinKontrol);
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(SimpanAsync), boleh);
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync(), boleh);
        hapus.Classes.Add("danger");
        _perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus, Ui.Btn("Ganti", async (_, _) => await KerjaAsync(GantiAsync), boleh),
            Ui.Btn("Cetak Surat", async (_, _) => await KerjaAsync(CetakSuratAsync), boleh),
            Ui.Btn("Cetak Daftar", async (_, _) => await KerjaAsync(CetakDaftarAsync), boleh),
            Ui.Btn("Semua", async (_, _) => { _cari.Text = ""; await KerjaAsync(MuatDaftarAsync); }));
        _perintah.Margin = default;
        HitungRecord(_grid);
        Build(spri ? "Surat PRI VClaim" : "Surat Kontrol VClaim", _tab, null, _perintah);
        Isi(_surat);
    }

    private static Col[] KolomDaftar(bool spri)
    {
        List<Col> k = [new("no_surat", "No.Surat"), new("no_rawat", "No.Rawat"), new("no_sep", "No.SEP"), new("no_kartu", "No.Kartu"), new("nomr", "No.RM"),
            new("nama_pasien", "Nama Pasien"), new("tanggal_lahir", "Tgl.Lahir"), new("jkel", "J.K."), new("diagnosa", "Diagnosa"), new("tgl_surat", "Tgl.Surat"),
            new("tgl_rencana", "Tgl.Kontrol"), new("kd_dokter_bpjs", "Kode Dokter"), new("nm_dokter_bpjs", "Nama Dokter/Spesialis"),
            new("kd_poli_bpjs", "Kode Poli"), new("nm_poli_bpjs", "Nama Poli/Unit")];
        if (!spri)
        {
            k.Add(new("status_prb", "Status PRB"));
            k.AddRange(SuratBpjsService.IsianPrb.Select(i => new Col(i.Kunci, i.Label)));
        }
        return [.. k];
    }

    private Control IsianPrb()
    {
        var baris = SuratBpjsService.IsianPrb.Select(i =>
        {
            Control c = i.YaTidak ? Ui.Choice(SuratBpjsService.YaTidak) : Ui.Text(maxLen: 5);
            c.MinWidth = 90;
            AutomationProperties.SetName(c, i.Label);
            _prb[i.Kunci] = c;
            return (i.Label, c);
        }).ToList();
        return Ui.FormColumns(baris, 3);
    }

    private ScrollViewer FormInput()
    {
        _nomor.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            await MuatAsync(_nomor.Text ?? "");
        };
        _statusPrb.SelectionChanged += (_, _) => _panelPrb.IsVisible = _statusPrb.SelectedIndex > 0;

        static Grid Dampingi(Control isian, string label, Func<Task> cari)
        {
            var b = new Button { Content = "...", MinWidth = 32, Margin = new Thickness(2, 0, 0, 0) };
            ToolTip.SetTip(b, label);
            AutomationProperties.SetName(b, "Cari " + label);
            b.Click += async (_, _) => await cari();
            var g = new Grid { ColumnDefinitions = new("*,Auto") };
            Grid.SetColumn(b, 1);
            g.Children.Add(isian);
            g.Children.Add(b);
            return g;
        }
        AutomationProperties.SetName(_nomor, _spri ? "No.Rawat pasien" : "No.SEP atau No.Rawat");
        var baris = new List<(string, Control)>
        {
            _spri ? ("No.Rawat, lalu Enter", _nomor) : ("No.SEP/No.Rawat, Enter", Dampingi(_nomor, "SEP", CariSepAsync)),
            ("No.Rawat", _noRawat), ("No.Kartu", _noKartu), ("No.RM", _noRm), ("Nama Pasien", _nama), ("Tgl.Lahir", _lahir), ("J.K.", _jk),
            ("Diagnosa", _spri ? Dampingi(_diagnosa, "Diagnosa", DiagnosaAsync) : _diagnosa),
            ("No.Surat", _noSurat), ("Tgl.Surat", _tglSurat), ("Tgl.Kontrol", _tglRencana),
            ("Kode Poli", _kodePoli), ("Nama Poli/Unit", Dampingi(_namaPoli, "Poli", PoliAsync)),
            ("Kode Dokter", _kodeDokter), ("Dokter/Spesialis", Dampingi(_namaDokter, "Dokter", DokterAsync)),
        };
        if (!_spri) baris.Add(("Status PRB", _statusPrb));
        foreach (var (label, c) in baris)
            if (c is TextBox or ComboBox or CalendarDatePicker && c != _nomor) AutomationProperties.SetName(c, label);
        var isi = new StackPanel { Margin = new Thickness(4, 6, 14, 6), Spacing = 8, Children = { Ui.FormColumns(baris, 2) } };
        if (!_spri) isi.Children.Add(_panelPrb);
        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = isi };
    }

    private DockPanel Daftar()
    {
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatDaftarAsync); };
        var bar = Ui.Bar(Ui.L("Tgl. Surat"), _dari, Ui.L("s.d."), _sampai, Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatDaftarAsync)));
        bar.Margin = new Thickness(0, 6, 0, 0);
        DockPanel.SetDock(bar, Dock.Bottom);
        _grid.SelectionChanged += (_, _) => { if (Ui.Selected<Row>(_grid) is { } r) Isi(SuratBpjsService.DariBaris(r, _spri)); };
        _grid.DoubleTapped += (_, _) => { if (Ui.Selected<Row>(_grid) is not null) _tab.SelectedIndex = 0; };
        return new DockPanel { Children = { bar, _grid } };
    }

    public override async Task ReloadAsync()
    {
        if (string.IsNullOrWhiteSpace(_awal)) return;
        _cari.Text = _nomor.Text = _awal;
        await MuatAsync(_awal);
    }

    private Task MuatAsync(string nomor) => KerjaAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(nomor)) throw new InvalidOperationException(_spri ? "No.Rawat tidak boleh kosong." : "Isi No.SEP atau No.Rawat.");
        // Data pasien sebelumnya dibuang dulu supaya tidak terkirim atas nama pasien baru bila pemuatan gagal.
        Kosongkan();
        _nomor.Text = nomor;
        Isi(_spri ? await _service.MuatKunjunganAsync(nomor) : await _service.MuatSepAsync(nomor));
    });

    private static DateOnly Hari(CalendarDatePicker p) =>
        DateOnly.FromDateTime(p.SelectedDate ?? throw new InvalidOperationException("Tanggal tidak boleh kosong."));

    private void Isi(SuratBpjs s)
    {
        _surat = s;
        (_noRawat.Text, _noKartu.Text, _noRm.Text, _nama.Text, _lahir.Text, _jk.Text) = (s.NoRawat, s.NoKartu, s.NoRm, s.Nama, s.TanggalLahir, s.JenisKelamin);
        (_diagnosa.Text, _noSurat.Text, _kodePoli.Text, _namaPoli.Text, _kodeDokter.Text, _namaDokter.Text) =
            (s.Diagnosa, s.NoSurat, s.KodePoli, s.NamaPoli, s.KodeDokter, s.NamaDokter);
        _tglSurat.SelectedDate = s.TanggalSurat.ToDateTime(TimeOnly.MinValue);
        _tglRencana.SelectedDate = s.TanggalRencana.ToDateTime(TimeOnly.MinValue);
        _statusPrb.SelectedIndex = Math.Max(0, Array.IndexOf(SuratBpjsService.StatusPrb, s.StatusPrb));
        foreach (var (kunci, c) in _prb)
        {
            var v = s.Prb.GetValueOrDefault(kunci, "");
            if (c is TextBox t) t.Text = v;
            else ((ComboBox)c).SelectedIndex = Math.Max(0, Array.IndexOf(SuratBpjsService.YaTidak, v));
        }
        _panelPrb.IsVisible = _statusPrb.SelectedIndex > 0;
    }

    private SuratBpjs AmbilIsian() => _surat with
    {
        Diagnosa = _diagnosa.Text?.Trim() ?? "", TanggalSurat = Hari(_tglSurat), TanggalRencana = Hari(_tglRencana),
        KodePoli = _kodePoli.Text ?? "", NamaPoli = _namaPoli.Text ?? "", KodeDokter = _kodeDokter.Text ?? "", NamaDokter = _namaDokter.Text ?? "",
        StatusPrb = _spri ? "" : _statusPrb.SelectedItem as string ?? "",
        Prb = _prb.ToDictionary(p => p.Key, p => p.Value is TextBox t ? t.Text?.Trim() ?? "" : ((ComboBox)p.Value).SelectedItem as string ?? ""),
    };

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        _nomor.Text = "";
        Isi(new SuratBpjs { Spri = _spri });
    }

    // ---- pencarian ----

    private async Task<Row?> PilihAsync(PilihDialog dialog) => await dialog.ShowForAsync(this) ? dialog.Terpilih : null;

    private async Task CariSepAsync()
    {
        if (await PilihAsync(new("Data SEP", [new("no_sep", "No.SEP"), new("tglsep", "Tgl.SEP"), new("nomr", "No.RM"), new("nama_pasien", "Nama Pasien"),
                new("nmpolitujuan", "Poli"), new("no_rawat", "No.Rawat")], _service.CariSepAsync)) is { } r)
            await MuatAsync(r.S("no_sep"));
    }

    private async Task DiagnosaAsync()
    {
        if (await PilihAsync(new("Diagnosa", [new("kd_penyakit", "Kode"), new("nm_penyakit", "Nama Penyakit")], _service.CariDiagnosaAsync, "Kode/Nama")) is { } r)
            _diagnosa.Text = r.S("nm_penyakit");
    }

    /// <summary>Daftar dari BPJS. jnsKontrol 1 untuk SPRI (memakai No.Kartu), 2 untuk rencana kontrol (memakai No.SEP).</summary>
    private async Task<List<Row>> ReferensiAsync(string url, Dictionary<string, string> isian, KolomBpjs[] kolom)
    {
        isian["jenis"] = _spri ? "1" : "2";
        isian["tanggal"] = Hari(_tglRencana).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return await _referensi.CariAsync(new("", [], [(url, "")], "list", kolom), isian);
    }

    private async Task PoliAsync()
    {
        var nomor = (_spri ? _surat.NoKartu : _surat.NoSep);
        if (nomor.Length == 0) { Ui.Err(StatusText, "Muat pasien lebih dulu."); return; }
        KolomBpjs[] kolom = [new("kodePoli", "Kode Poli"), new("namaPoli", "Nama Poli/Unit"), new("kapasitas", "Kapasitas"),
            new("jmlRencanaKontroldanRujukan", "Jml.Rencana Kontrol & Rujukan"), new("persentase", "Persentase")];
        if (await PilihAsync(new("Poli Kontrol", kolom.Select(k => new Col(k.Sumber, k.Judul)).ToArray(), _ => ReferensiAsync(
                "/RencanaKontrol/ListSpesialistik/JnsKontrol/{jenis}/nomor/{nomor}/TglRencanaKontrol/{tanggal}", new() { ["nomor"] = nomor }, kolom))) is not { } r)
            return;
        _kodePoli.Text = r.S("kodePoli");
        _namaPoli.Text = r.S("namaPoli");
        _kodeDokter.Text = _namaDokter.Text = "";
    }

    private async Task DokterAsync()
    {
        var poli = _kodePoli.Text ?? "";
        if (poli.Length == 0) { Ui.Err(StatusText, "Pilih poli lebih dulu."); return; }
        KolomBpjs[] kolom = [new("kodeDokter", "Kode Dokter"), new("namaDokter", "Nama Dokter/Spesialis"), new("jadwalPraktek", "Jadwal Praktek"),
            new("kapasitas", "Kapasitas")];
        if (await PilihAsync(new("Jadwal Praktek Dokter", kolom.Select(k => new Col(k.Sumber, k.Judul)).ToArray(), _ => ReferensiAsync(
                "/RencanaKontrol/JadwalPraktekDokter/JnsKontrol/{jenis}/KdPoli/{poli}/TglRencanaKontrol/{tanggal}", new() { ["poli"] = poli }, kolom))) is not { } r)
            return;
        _kodeDokter.Text = r.S("kodeDokter");
        _namaDokter.Text = r.S("namaDokter");
    }

    // ---- perintah ----

    /// <summary>Satu pekerjaan pada satu waktu, supaya klik ganda tidak menerbitkan dua surat.</summary>
    private async Task KerjaAsync(Func<Task> kerja)
    {
        if (_sibuk) return;
        _sibuk = true;
        _perintah.IsEnabled = _tab.IsEnabled = false;
        InvalidOperationException? penting = null;
        try
        {
            await RunAsync(async () =>
            {
                try { await kerja(); }
                catch (InvalidOperationException ex) when (ex is HasilTidakPastiException or SuratBelumTercatatException) { penting = ex; throw; }
            });
        }
        finally
        {
            _sibuk = false;
            _perintah.IsEnabled = _tab.IsEnabled = true;
        }
        if (penting is SuratBelumTercatatException belum) await TawarkanCatatAsync(belum);
        else if (penting is not null) await Dialogs.InfoAsync(this, "Periksa " + Judul, penting.Message);
    }

    private async Task TawarkanCatatAsync(SuratBelumTercatatException belum)
    {
        if (belum.Nomor.Count != 1 ||
            !await Dialogs.ConfirmAsync(this, "Periksa " + Judul, $"{belum.Message}\n\nSimpan nomor {belum.Nomor[0]} ke SIMRS dengan isian ini?"))
        {
            if (belum.Nomor.Count != 1) await Dialogs.InfoAsync(this, "Periksa " + Judul, belum.Message);
            return;
        }
        await KerjaAsync(async () =>
        {
            await _service.CatatAsync(AmbilIsian(), belum.Nomor[0]);
            Kosongkan();
            Ui.Ok(StatusText, $"{Judul} {belum.Nomor[0]} tersimpan di SIMRS.");
        });
    }

    private async Task SimpanAsync()
    {
        if (_surat.NoSurat.Length > 0)
            throw new InvalidOperationException($"Isian ini berasal dari {Judul} {_surat.NoSurat}. Tekan Ganti untuk mengubahnya, atau Baru.");
        var (nomor, catatan) = await _service.SimpanAsync(AmbilIsian());
        Kosongkan();
        Ui.Ok(StatusText, $"{Judul} {nomor} terbit. {catatan}".Trim());
    }

    private async Task GantiAsync()
    {
        var s = AmbilIsian();
        await _service.UbahAsync(s);
        Kosongkan();
        _tab.SelectedIndex = 1;
        await MuatDaftarAsync();
        Ui.Ok(StatusText, $"{Judul} {s.NoSurat} berhasil diubah.");
    }

    private async Task HapusAsync()
    {
        if (_sibuk) return;
        var nomor = _surat.NoSurat;
        if (nomor.Length == 0) { Ui.Err(StatusText, $"Silakan pilih dulu data yang mau dihapus di Data {Judul}."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus {Judul} {nomor} atas nama {_surat.Nama}?")) return;
        await KerjaAsync(async () =>
        {
            await _service.HapusAsync(_spri, nomor);
            Kosongkan();
            await MuatDaftarAsync();
            Ui.Ok(StatusText, $"{Judul} {nomor} terhapus.");
        });
    }

    private async Task MuatDaftarAsync()
    {
        if (_tab.SelectedIndex == 1) Ui.Fill(_grid, await _service.DaftarAsync(_spri, Hari(_dari), Hari(_sampai), _cari.Text ?? ""));
    }

    private static void Buka(string path) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });

    private async Task CetakSuratAsync()
    {
        if (_surat.NoSurat.Length == 0) throw new InvalidOperationException($"Silakan pilih dulu data {Judul} yang mau dicetak.");
        // Yang dicetak adalah data tersimpan, bukan isian yang belum dikirim.
        Buka(SuratBpjsReport.GeneratePdf(_surat, (await KopInstansi.MuatAsync(_settings)).Nama, await _service.LogoAsync()));
        Ui.Ok(StatusText, "PDF surat dibuat.");
    }

    private async Task CetakDaftarAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (_tab.SelectedIndex != 1 || baris.Count == 0) throw new InvalidOperationException($"Tampilkan Data {Judul} lebih dulu, belum ada data untuk dicetak.");
        // Daftar Khanza hanya memuat kolom sampai Nama Poli.
        Buka(ReportPdf.GeneratePdf(_spri ? "Data Surat Perintah Rawat Inap VClaim" : "Data Surat Kontrol VClaim",
            $"Tgl. Surat {Hari(_dari):dd/MM/yyyy} s.d. {Hari(_sampai):dd/MM/yyyy}",
            _kolom.Take(15).ToArray(), baris, [], await KopInstansi.MuatAsync(_settings), detailPerBaris: true));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

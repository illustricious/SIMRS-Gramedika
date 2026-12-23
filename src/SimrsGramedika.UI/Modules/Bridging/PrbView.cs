using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Program PRB di VClaim (BPJSProgramPRB).</summary>
public sealed class PrbView : BridgingLayar
{
    /// <summary>Satu baris obat yang bisa diketik di tabel.</summary>
    internal sealed class BarisObat
    {
        public string Kode { get; init; } = "";
        public string Nama { get; init; } = "";
        public string Jumlah { get; set; } = "";
        public string Signa1 { get; set; } = "";
        public string Signa2 { get; set; } = "";
    }

    private static readonly Col[] Kolom =
    [
        new("no_srb", "No.SRB"), new("tgl_srb", "Tgl.SRB"), new("no_sep", "No.SEP"), new("no_rawat", "No.Rawat"), new("nomr", "No.RM"),
        new("nama_pasien", "Nama Pasien"), new("no_kartu", "No.Kartu"), new("alamat", "Alamat"), new("email", "Email"), new("kodedpjp", "Kode DPJP"),
        new("nmdpjp", "Nama DPJP"), new("kodeprogram", "Kode Program"), new("namaprogram", "Program PRB"), new("keterangan", "Keterangan"),
        new("saran", "Saran"),
    ];

    private readonly DatabaseSettings _settings;
    private readonly PrbService _service;
    private readonly BpjsRepository _referensi;
    private readonly string? _awal;
    private readonly TextBox _nomor = Ui.Text(maxLen: 40), _noSrb = Baca(), _noSep = Baca(), _noKartu = Baca(), _nama = Baca(), _alamat = Ui.Text(maxLen: 200),
        _email = Ui.Text(maxLen: 40), _kodeProgram = Baca(), _namaProgram = Baca(), _kodeDpjp = Baca(), _namaDpjp = Baca(),
        _keterangan = Ui.Text(maxLen: 100), _saran = Ui.Text(maxLen: 100), _cari = Ui.Text("Key Word");
    private readonly CalendarDatePicker _tgl = Tanggal(), _dari = Tanggal(), _sampai = Tanggal();
    private readonly DataGrid _grid = Ui.Grid(Kolom);
    private readonly ObservableCollection<BarisObat> _obat = [];
    private readonly DataGrid _gridObat = new() { AutoGenerateColumns = false, Height = 220, CanUserSortColumns = false };
    private ProgramPrb _data = new();

    public PrbView(AuthenticatedUser user, string? noRawat = null, DatabaseSettings? settings = null, BpjsClient? client = null)
    {
        _awal = noRawat;
        _settings = settings ?? DatabaseSettings.Load();
        client ??= new BpjsClient(_settings);
        _service = new(_settings, client);
        _referensi = new(_settings, client);

        foreach (var (judul, sifat, ubah, lebar) in new[]
                 {
                     ("Jml", "Jumlah", true, 70), ("Kode Obat", "Kode", false, 120), ("Nama Obat", "Nama", false, 320), ("Signa 1", "Signa1", true, 90),
                     ("Signa 2", "Signa2", true, 90),
                 })
            _gridObat.Columns.Add(new DataGridTextColumn
            {
                Header = judul, Binding = new Binding(sifat) { Mode = ubah ? BindingMode.TwoWay : BindingMode.OneWay }, IsReadOnly = !ubah,
                Width = new DataGridLength(lebar),
            });
        _gridObat.ItemsSource = _obat;

        Tab.Items.Add(new TabItem { Header = "Input PRB", Content = FormInput() });
        Tab.Items.Add(new TabItem { Header = "Data PRB", Content = Daftar() });
        Tab.SelectionChanged += async (_, e) => { if (ReferenceEquals(e.Source, Tab) && Tab.SelectedIndex == 1) await KerjaAsync(MuatDaftarAsync); };

        var boleh = user.HasPermission(PrbService.Izin);
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(SimpanAsync), boleh);
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync(), boleh);
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus, Ui.Btn("Ganti", async (_, _) => await KerjaAsync(GantiAsync), boleh),
            Ui.Btn("Cetak Surat", async (_, _) => await KerjaAsync(CetakSuratAsync), boleh),
            Ui.Btn("Cetak Daftar", async (_, _) => await KerjaAsync(CetakDaftarAsync), boleh),
            Ui.Btn("Semua", async (_, _) => { _cari.Text = ""; await KerjaAsync(MuatDaftarAsync); }));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Program PRB di VClaim", Tab, null, Perintah);
        Isi(_data);
    }

    private ScrollViewer FormInput()
    {
        _nomor.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            await MuatAsync(T(_nomor));
        };
        var baris = new List<(string, Control)>
        {
            ("No.SEP/No.Rawat, Enter", _nomor), ("No.SEP", _noSep), ("No.Kartu", _noKartu), ("Nama Pasien", _nama), ("Alamat", _alamat),
            ("Email", _email), ("No.SRB", _noSrb), ("Tgl.SRB", _tgl),
            ("Kode Program", _kodeProgram), ("Program PRB", Dampingi(_namaProgram, "Program PRB", ProgramAsync)),
            ("Kode DPJP", _kodeDpjp), ("Dokter DPJP", Dampingi(_namaDpjp, "Dokter DPJP", DokterAsync)),
            ("Keterangan", _keterangan), ("Saran", _saran),
        };
        var tombol = Ui.Bar(Ui.L("Obat PRB"), Ui.Btn("Tambah Obat", async (_, _) => await TambahObatAsync()),
            Ui.Btn("Buang Obat", (_, _) => { if (_gridObat.SelectedItem is BarisObat o) _obat.Remove(o); }));
        return new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel { Margin = new Thickness(4, 6, 14, 6), Spacing = 8, Children = { Isian(baris), tombol, _gridObat } },
        };
    }

    private DockPanel Daftar()
    {
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatDaftarAsync); };
        var bar = Ui.Bar(Ui.L("Tgl. SRB"), _dari, Ui.L("s.d."), _sampai, Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatDaftarAsync)));
        bar.Margin = new Thickness(0, 6, 0, 0);
        DockPanel.SetDock(bar, Dock.Bottom);
        _grid.SelectionChanged += async (_, _) =>
        {
            if (Ui.Selected<Row>(_grid) is { } r) await KerjaAsync(async () => Isi(await _service.DariBarisAsync(r)));
        };
        _grid.DoubleTapped += (_, _) => { if (Ui.Selected<Row>(_grid) is not null) Tab.SelectedIndex = 0; };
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
        if (nomor.Length == 0) throw new InvalidOperationException("Isi No.SEP atau No.Rawat.");
        Kosongkan();
        _nomor.Text = nomor;
        Isi(await _service.MuatSepAsync(nomor));
    });

    private void Isi(ProgramPrb p)
    {
        _data = p;
        (_noSrb.Text, _noSep.Text, _noKartu.Text, _nama.Text, _alamat.Text, _email.Text) = (p.NoSrb, p.NoSep, p.NoKartu, p.Nama, p.Alamat, p.Email);
        (_kodeProgram.Text, _namaProgram.Text, _kodeDpjp.Text, _namaDpjp.Text, _keterangan.Text, _saran.Text) =
            (p.KodeProgram, p.NamaProgram, p.KodeDpjp, p.NamaDpjp, p.Keterangan, p.Saran);
        Atur(_tgl, p.Tanggal);
        _obat.Clear();
        foreach (var o in p.Obat) _obat.Add(new() { Kode = o.Kode, Nama = o.Nama, Jumlah = o.Jumlah, Signa1 = o.Signa1, Signa2 = o.Signa2 });
    }

    private ProgramPrb AmbilIsian()
    {
        _gridObat.CommitEdit();
        return _data with
        {
            Alamat = T(_alamat), Email = T(_email), Tanggal = Hari(_tgl), KodeProgram = T(_kodeProgram), NamaProgram = T(_namaProgram),
            KodeDpjp = T(_kodeDpjp), NamaDpjp = T(_namaDpjp), Keterangan = T(_keterangan), Saran = T(_saran),
            Obat = _obat.Select(o => new ObatPrb(o.Kode, o.Nama, (o.Jumlah ?? "").Trim(), (o.Signa1 ?? "").Trim(), (o.Signa2 ?? "").Trim())).ToList(),
        };
    }

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        _nomor.Text = "";
        Isi(new ProgramPrb());
    }

    private async Task ProgramAsync()
    {
        if (_data.NoSrb.Length > 0) { Ui.Err(StatusText, "Program PRB yang sudah terbit tidak bisa diganti."); return; }
        var s = BpjsSpecs.Tiles["btnBPJSReferensiDiagnosaPRB"];
        if (await PilihAsync(s.Judul, KolomSpec(s), _ => _referensi.CariAsync(s, new Dictionary<string, string>())) is not { } r) return;
        _kodeProgram.Text = r.S("kode").Trim();
        _namaProgram.Text = r.S("nama");
    }

    private async Task DokterAsync()
    {
        var s = BpjsSpecs.Tiles["btnCekReferensiDokterDPJPBPJS"];
        var tanggal = (_tgl.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (await PilihAsync(s.Judul, KolomSpec(s), k => _referensi.CariAsync(s, new Dictionary<string, string> { ["spesialis"] = k, ["tanggal"] = tanggal }),
                "Kode Spesialis") is not { } r) return;
        _kodeDpjp.Text = r.S("kode");
        _namaDpjp.Text = r.S("nama");
    }

    private async Task TambahObatAsync()
    {
        var s = BpjsSpecs.Tiles["btnBPJSReferensiObatPRB"];
        if (await PilihAsync(s.Judul, KolomSpec(s), k => _referensi.CariAsync(s, new Dictionary<string, string> { ["cari"] = k }), s.Isian[0].Label) is not { } r)
            return;
        if (_obat.All(o => o.Kode != r.S("kode"))) _obat.Add(new() { Kode = r.S("kode"), Nama = r.S("nama") });
    }

    private async Task SimpanAsync()
    {
        if (_data.NoSrb.Length > 0)
            throw new InvalidOperationException($"Isian ini berasal dari PRB {_data.NoSrb}. Tekan Ganti untuk mengubahnya, atau Baru.");
        var nomor = await _service.SimpanAsync(AmbilIsian());
        Kosongkan();
        Ui.Ok(StatusText, $"PRB {nomor} terbit.");
    }

    private async Task GantiAsync()
    {
        var p = AmbilIsian();
        await _service.UbahAsync(p);
        Kosongkan();
        Ui.Ok(StatusText, $"PRB {p.NoSrb} berhasil diubah.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        var p = _data;
        if (p.NoSrb.Length == 0) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus di Data PRB."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus PRB {p.NoSrb} atas nama {p.Nama}?")) return;
        await KerjaAsync(async () =>
        {
            await _service.HapusAsync(p);
            Kosongkan();
            await MuatDaftarAsync();
            Ui.Ok(StatusText, $"PRB {p.NoSrb} terhapus.");
        });
    }

    private async Task MuatDaftarAsync()
    {
        if (Tab.SelectedIndex == 1) Ui.Fill(_grid, await _service.DaftarAsync(Hari(_dari), Hari(_sampai), _cari.Text ?? ""));
    }

    private async Task CetakSuratAsync()
    {
        if (_data.NoSrb.Length == 0) throw new InvalidOperationException("Silakan pilih dulu data PRB yang mau dicetak.");
        Buka(BridgingSuratReport.Prb(_data, (await KopInstansi.MuatAsync(_settings)).Nama, await _service.LogoAsync()));
        Ui.Ok(StatusText, "PDF surat dibuat.");
    }

    private async Task CetakDaftarAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (Tab.SelectedIndex != 1 || baris.Count == 0) throw new InvalidOperationException("Tampilkan Data PRB lebih dulu, belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf("Data Program Rujuk Balik VClaim", $"Tgl. SRB {Hari(_dari):dd/MM/yyyy} s.d. {Hari(_sampai):dd/MM/yyyy}",
            Kolom, baris, [], await KopInstansi.MuatAsync(_settings), detailPerBaris: true));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

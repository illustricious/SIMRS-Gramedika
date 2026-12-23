using Avalonia;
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

/// <summary>Data Rujukan Keluar VClaim (BPJSRujukanKeluar), beserta penerbitan rujukan dari SEP (BPJSDataSEP).</summary>
public sealed class RujukanKeluarView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("no_rujukan", "No.Rujukan"), new("no_sep", "No.SEP"), new("no_rawat", "No.Rawat"), new("nomr", "No.RM"), new("nama_pasien", "Nama Pasien"),
        new("tglRujukan", "Tgl.Rujukan"), new("tglRencanaKunjungan", "Tgl.Kunjungan"), new("ppkDirujuk", "Kode PPK"), new("nm_ppkDirujuk", "PPK Dirujuk"),
        new("jenis", "Jenis Pelayanan"), new("tipeRujukan", "Tipe Rujukan"), new("catatan", "Catatan"), new("diagRujukan", "Kode Diagnosa"),
        new("nama_diagRujukan", "Diagnosa"), new("poliRujukan", "Kode Poli"), new("nama_poliRujukan", "Poli Tujuan"),
    ];

    private readonly DatabaseSettings _settings;
    private readonly RujukanBpjsService _service;
    private readonly BpjsRepository _referensi;
    private readonly string? _awal;
    private readonly TextBox _nomor = Ui.Text(maxLen: 40), _noRujukan = Baca(), _noSep = Baca(), _noRawat = Baca(), _nama = Baca(), _kodePpk = Baca(),
        _namaPpk = Baca(), _kodeDiagnosa = Baca(), _namaDiagnosa = Baca(), _kodePoli = Baca(), _namaPoli = Baca(), _catatan = Ui.Text(maxLen: 200),
        _cari = Ui.Text("Key Word");
    private readonly CalendarDatePicker _tgl = Tanggal(), _kunjungan = Tanggal(), _dari = Tanggal(), _sampai = Tanggal();
    private readonly ComboBox _jenis = Ui.Choice(["1. Rawat Inap", "2. Rawat Jalan"], "2. Rawat Jalan"), _tipe = Ui.Choice(RujukanBpjsService.Tipe);
    private readonly DataGrid _grid = Ui.Grid(Kolom);
    private RujukanBpjs _data = new();

    public RujukanKeluarView(AuthenticatedUser user, string? noRawat = null, DatabaseSettings? settings = null, BpjsClient? client = null)
    {
        _awal = noRawat;
        _settings = settings ?? DatabaseSettings.Load();
        client ??= new BpjsClient(_settings);
        _service = new(_settings, user.KodeLegacy, client);
        _referensi = new(_settings, client);

        Tab.Items.Add(new TabItem { Header = "Input Rujukan", Content = FormInput() });
        Tab.Items.Add(new TabItem { Header = "Data Rujukan", Content = Daftar() });
        Tab.SelectionChanged += async (_, e) => { if (ReferenceEquals(e.Source, Tab) && Tab.SelectedIndex == 1) await KerjaAsync(MuatDaftarAsync); };

        var boleh = user.HasPermission(RujukanBpjsService.Izin);
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(SimpanAsync), boleh);
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync(), boleh);
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus, Ui.Btn("Ganti", async (_, _) => await KerjaAsync(GantiAsync), boleh),
            Ui.Btn("Cetak Surat", async (_, _) => await KerjaAsync(CetakSuratAsync), boleh),
            Ui.Btn("Cetak Daftar", async (_, _) => await KerjaAsync(CetakDaftarAsync), boleh),
            Ui.Btn("Rujukan Khusus", async (_, _) => await KhususAsync(user), user.HasPermission(RujukanKhususService.Izin)),
            Ui.Btn("Semua", async (_, _) => { _cari.Text = ""; await KerjaAsync(MuatDaftarAsync); }));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Data Rujukan Keluar VClaim", Tab, null, Perintah);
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
            ("No.SEP/No.Rawat, Enter", _nomor), ("No.SEP", _noSep), ("No.Rawat", _noRawat), ("Nama Pasien", _nama), ("No.Rujukan", _noRujukan),
            ("Tgl.Rujukan", _tgl), ("Tgl.Rencana Kunjungan", _kunjungan), ("Jenis Pelayanan", _jenis), ("Tipe Rujukan", _tipe),
            ("Kode PPK", _kodePpk), ("PPK Dirujuk", Dampingi(_namaPpk, "PPK Rujukan", () => ReferensiAsync("btnCekBPJSFaskes", _kodePpk, _namaPpk))),
            ("Kode Diagnosa", _kodeDiagnosa),
            ("Diagnosa", Dampingi(_namaDiagnosa, "Diagnosa", () => ReferensiAsync("btnCekBPJSDiagnosa", _kodeDiagnosa, _namaDiagnosa))),
            ("Kode Poli", _kodePoli), ("Poli Tujuan", Dampingi(_namaPoli, "Poli", () => ReferensiAsync("btnCekBPJSPoli", _kodePoli, _namaPoli))),
            ("Catatan", _catatan),
        };
        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = Isian(baris) };
    }

    private DockPanel Daftar()
    {
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatDaftarAsync); };
        var bar = Ui.Bar(Ui.L("Tgl. Rujukan"), _dari, Ui.L("s.d."), _sampai, Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatDaftarAsync)));
        bar.Margin = new Thickness(0, 6, 0, 0);
        DockPanel.SetDock(bar, Dock.Bottom);
        _grid.SelectionChanged += (_, _) => { if (Ui.Selected<Row>(_grid) is { } r) Isi(RujukanBpjsService.DariBaris(r)); };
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

    private void Isi(RujukanBpjs r)
    {
        _data = r;
        (_noRujukan.Text, _noSep.Text, _noRawat.Text, _nama.Text, _catatan.Text) = (r.NoRujukan, r.NoSep, r.NoRawat, r.Nama, r.Catatan);
        (_kodePpk.Text, _namaPpk.Text, _kodeDiagnosa.Text, _namaDiagnosa.Text, _kodePoli.Text, _namaPoli.Text) =
            (r.KodePpk, r.NamaPpk, r.KodeDiagnosa, r.NamaDiagnosa, r.KodePoli, r.NamaPoli);
        Atur(_tgl, r.TanggalRujukan);
        Atur(_kunjungan, r.TanggalKunjungan);
        _jenis.SelectedIndex = r.Jenis == "1" ? 0 : 1;
        _tipe.SelectedIndex = Math.Max(0, Array.IndexOf(RujukanBpjsService.Tipe, r.Tipe));
    }

    private RujukanBpjs AmbilIsian() => _data with
    {
        TanggalRujukan = Hari(_tgl), TanggalKunjungan = Hari(_kunjungan), Jenis = _jenis.SelectedIndex == 0 ? "1" : "2",
        Tipe = (string)_tipe.SelectedItem!, Catatan = T(_catatan), KodePpk = T(_kodePpk), NamaPpk = T(_namaPpk),
        KodeDiagnosa = T(_kodeDiagnosa), NamaDiagnosa = T(_namaDiagnosa), KodePoli = T(_kodePoli), NamaPoli = T(_namaPoli),
    };

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        _nomor.Text = "";
        Isi(new RujukanBpjs());
    }

    private async Task ReferensiAsync(string tile, TextBox kode, TextBox nama)
    {
        var s = BpjsSpecs.Tiles[tile];
        if (await PilihAsync(s.Judul, KolomSpec(s), k => _referensi.CariAsync(s, new Dictionary<string, string> { ["cari"] = k }), s.Isian[0].Label) is not { } r)
            return;
        kode.Text = r.S("kode");
        nama.Text = r.S("nama");
    }

    private async Task SimpanAsync()
    {
        if (_data.NoRujukan.Length > 0)
            throw new InvalidOperationException($"Isian ini berasal dari rujukan {_data.NoRujukan}. Tekan Ganti untuk mengubahnya, atau Baru.");
        var nomor = await _service.SimpanAsync(AmbilIsian());
        Kosongkan();
        Ui.Ok(StatusText, $"Rujukan {nomor} terbit.");
    }

    protected override async Task PeringatkanAsync(InvalidOperationException galat)
    {
        if (galat is not SuratBelumTercatatException { Nomor.Count: 1 } belum ||
            !await Dialogs.ConfirmAsync(this, "Periksa Rujukan", $"{belum.Message}\n\nSimpan nomor {belum.Nomor[0]} ke SIMRS dengan isian ini?"))
        {
            await base.PeringatkanAsync(galat);
            return;
        }
        await KerjaAsync(async () =>
        {
            await _service.CatatAsync(AmbilIsian(), belum.Nomor[0]);
            Kosongkan();
            Ui.Ok(StatusText, $"Rujukan {belum.Nomor[0]} tersimpan di SIMRS.");
        });
    }

    private async Task GantiAsync()
    {
        var r = AmbilIsian();
        await _service.UbahAsync(r);
        Kosongkan();
        Tab.SelectedIndex = 1;
        await MuatDaftarAsync();
        Ui.Ok(StatusText, $"Rujukan {r.NoRujukan} berhasil diubah.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        var nomor = _data.NoRujukan;
        if (nomor.Length == 0) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus di Data Rujukan."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus rujukan {nomor} atas nama {_data.Nama}?")) return;
        await KerjaAsync(async () =>
        {
            await _service.HapusAsync(nomor);
            Kosongkan();
            await MuatDaftarAsync();
            Ui.Ok(StatusText, $"Rujukan {nomor} terhapus.");
        });
    }

    private async Task KhususAsync(AuthenticatedUser user)
    {
        if (_data.NoRujukan.Length == 0) { Ui.Err(StatusText, "Silakan pilih dulu data rujukan."); return; }
        var view = new RujukanKhususView(user, _data.NoRujukan, _settings);
        var jendela = new GramedikaWindow
        {
            Title = "Rujukan Khusus VClaim", Width = 1000, Height = 700, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = view,
        };
        view.BackRequested += (_, _) => jendela.Close();
        if (TopLevel.GetTopLevel(this) is Window pemilik) await jendela.ShowDialog(pemilik);
    }

    private async Task MuatDaftarAsync()
    {
        if (Tab.SelectedIndex == 1) Ui.Fill(_grid, await _service.DaftarAsync(Hari(_dari), Hari(_sampai), _cari.Text ?? ""));
    }

    private async Task CetakSuratAsync()
    {
        if (_data.NoRujukan.Length == 0) throw new InvalidOperationException("Silakan pilih dulu data rujukan yang mau dicetak.");
        Buka(BridgingSuratReport.Rujukan(_data, (await KopInstansi.MuatAsync(_settings)).Nama, await _service.LogoAsync()));
        Ui.Ok(StatusText, "PDF surat dibuat.");
    }

    private async Task CetakDaftarAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (Tab.SelectedIndex != 1 || baris.Count == 0) throw new InvalidOperationException("Tampilkan Data Rujukan lebih dulu, belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf("Data Bridging Rujukan VClaim", $"Tgl. Rujukan {Hari(_dari):dd/MM/yyyy} s.d. {Hari(_sampai):dd/MM/yyyy}",
            Kolom, baris, [], await KopInstansi.MuatAsync(_settings), detailPerBaris: true));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

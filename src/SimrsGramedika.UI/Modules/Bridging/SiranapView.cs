using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Ketersediaan Kamar SIRANAP.</summary>
public sealed class SiranapView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("kode_ruang_siranap", "Ruang SIRANAP"), new("kelas_ruang_siranap", "Kelas SIRANAP"), new("kd_bangsal", "Kode Ruang"),
        new("nm_bangsal", "Nama Ruang"), new("kelas", "Kelas"), new("kapasitas", "Kapasitas"), new("tersedia", "Tersedia"),
        new("tersediapria", "Pria"), new("tersediawanita", "Wanita"), new("menunggu", "Menunggu"),
    ];

    private readonly DatabaseSettings _settings;
    private readonly SiranapService _service;
    private readonly AplicareService _bangsal;
    private readonly TextBox _kdBangsal = Baca(), _namaBangsal = Baca(), _kapasitas = Ui.Text(maxLen: 5), _tersedia = Ui.Text(maxLen: 5),
        _pria = Ui.Text(maxLen: 5), _wanita = Ui.Text(maxLen: 5), _menunggu = Ui.Text(maxLen: 5), _cari = Ui.Text("Key Word");
    private readonly ComboBox _ruang = Ui.Choice(SiranapService.Ruang, SiranapService.Ruang[0]),
        _kelasRuang = Ui.Choice(SiranapService.KelasRuang, SiranapService.KelasRuang[0]),
        _kelas = Ui.Choice(AplicareService.Kelas, AplicareService.Kelas[0]);
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public SiranapView(DatabaseSettings? settings = null)
    {
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings);
        _bangsal = new(_settings);
        var isian = Isian([
            ("Ruang SIRANAP", _ruang), ("Kelas SIRANAP", _kelasRuang), ("Kode Ruang", _kdBangsal),
            ("Ruang", Dampingi(_namaBangsal, "Ruang", RuangAsync)), ("Kelas Kamar", _kelas), ("Kapasitas", _kapasitas),
            ("Tersedia", _tersedia), ("Tersedia Pria", _pria), ("Tersedia Wanita", _wanita), ("Menunggu", _menunggu),
        ]);
        DockPanel.SetDock(isian, Dock.Top);
        var cari = Ui.Bar(Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        DockPanel.SetDock(cari, Dock.Bottom);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        _grid.SelectionChanged += (_, _) =>
        {
            if (Ui.Selected<Row>(_grid) is not { } r) return;
            (_ruang.SelectedItem, _kelasRuang.SelectedItem, _kelas.SelectedItem) =
                (r.S("kode_ruang_siranap"), r.S("kelas_ruang_siranap"), r.S("kelas"));
            (_kdBangsal.Text, _namaBangsal.Text) = (r.S("kd_bangsal"), r.S("nm_bangsal"));
            (_kapasitas.Text, _tersedia.Text, _pria.Text, _wanita.Text, _menunggu.Text) =
                (r.S("kapasitas"), r.S("tersedia"), r.S("tersediapria"), r.S("tersediawanita"), r.S("menunggu"));
        };

        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(async () => await SelesaiAsync(_service.SimpanAsync(Ambil()), "terkirim")));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync());
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus,
            Ui.Btn("Ganti", async (_, _) => await KerjaAsync(GantiAsync)),
            Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakAsync)),
            Ui.Btn("Semua", async (_, _) => { _cari.Text = ""; await KerjaAsync(MuatAsync); }));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Ketersediaan Kamar SIRANAP", new DockPanel { Children = { isian, cari, _grid } }, null, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _service.DaftarAsync(_cari.Text ?? ""));

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        foreach (var t in new[] { _kdBangsal, _namaBangsal, _kapasitas, _tersedia, _pria, _wanita, _menunggu }) t.Text = "";
    }

    private static KamarSiranap Dari(Row r) => new(r.S("kode_ruang_siranap"), r.S("kelas_ruang_siranap"), r.S("kd_bangsal"), r.S("kelas"),
        (int)r.D("kapasitas"), (int)r.D("tersedia"), (int)r.D("tersediapria"), (int)r.D("tersediawanita"), (int)r.D("menunggu"));

    private KamarSiranap Ambil()
    {
        static int Angka(TextBox t, string nama) =>
            int.TryParse(T(t), out var n) ? n : throw new InvalidOperationException($"{nama} harus diisi angka.");
        return new((string)_ruang.SelectedItem!, (string)_kelasRuang.SelectedItem!, T(_kdBangsal), (string)_kelas.SelectedItem!,
            Angka(_kapasitas, "Kapasitas"), Angka(_tersedia, "Tersedia"), Angka(_pria, "Tersedia Pria"), Angka(_wanita, "Tersedia Wanita"),
            Angka(_menunggu, "Menunggu"));
    }

    private async Task SelesaiAsync(Task kirim, string kata)
    {
        await kirim;
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, $"Data {kata}.");
    }

    private async Task GantiAsync()
    {
        if (Ui.Selected<Row>(_grid) is not { } r) throw new InvalidOperationException("Pilih data yang mau diganti.");
        await SelesaiAsync(_service.UbahAsync(Dari(r), Ambil()), "diperbarui");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus ketersediaan {r.S("nm_bangsal")} {r.S("kelas")} dari SIRANAP?")) return;
        await KerjaAsync(() => SelesaiAsync(_service.HapusAsync(Dari(r)), "terhapus"));
    }

    private async Task RuangAsync()
    {
        if (await PilihAsync("Ruang", [new("kode", "Kode"), new("nama", "Nama")], _bangsal.BangsalAsync) is not { } r) return;
        (_kdBangsal.Text, _namaBangsal.Text) = (r.S("kode"), r.S("nama"));
        await KerjaAsync(async () =>
        {
            var (kapasitas, tersedia, menunggu) = await _service.HitungAsync(r.S("kode"), (string)_kelas.SelectedItem!);
            (_kapasitas.Text, _tersedia.Text, _menunggu.Text, _pria.Text, _wanita.Text) = ($"{kapasitas}", $"{tersedia}", $"{menunggu}", "0", "0");
        });
    }

    private async Task CetakAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (baris.Count == 0) throw new InvalidOperationException("Belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf("Ketersediaan Kamar SIRANAP", "", Kolom, baris, [], await KopInstansi.MuatAsync(_settings)));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

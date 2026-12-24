using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Ketersediaan Kamar Aplicare.</summary>
public sealed class AplicareKamarView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("kode_kelas_aplicare", "Kelas Aplicare"), new("kd_bangsal", "Kode Ruang"), new("nm_bangsal", "Nama Ruang"), new("kelas", "Kelas"),
        new("kapasitas", "Kapasitas"), new("tersedia", "Tersedia"), new("tersediapria", "Pria"), new("tersediawanita", "Wanita"),
        new("tersediapriawanita", "Pria/Wanita"),
    ];

    private readonly DatabaseSettings _settings;
    private readonly AplicareService _service;
    private readonly BpjsRepository _referensi;
    private readonly TextBox _kodeKelas = Baca(), _kdBangsal = Baca(), _namaBangsal = Baca(), _kapasitas = Ui.Text(maxLen: 5),
        _tersedia = Ui.Text(maxLen: 5), _pria = Ui.Text(maxLen: 5), _wanita = Ui.Text(maxLen: 5), _priaWanita = Ui.Text(maxLen: 5),
        _cari = Ui.Text("Key Word");
    private readonly ComboBox _kelas = Ui.Choice(AplicareService.Kelas, AplicareService.Kelas[0]);
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public AplicareKamarView(DatabaseSettings? settings = null, BpjsClient? client = null)
    {
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings, client);
        _referensi = new(_settings, client);

        var isian = Isian([
            ("Kode Kelas Aplicare", Dampingi(_kodeKelas, "Kelas Aplicare", KelasAsync)), ("Kelas Kamar", _kelas),
            ("Kode Ruang", _kdBangsal), ("Ruang", Dampingi(_namaBangsal, "Ruang", RuangAsync)),
            ("Kapasitas", _kapasitas), ("Tersedia", _tersedia), ("Tersedia Pria", _pria), ("Tersedia Wanita", _wanita),
            ("Tersedia Pria & Wanita", _priaWanita),
        ]);
        DockPanel.SetDock(isian, Dock.Top);
        var cari = Ui.Bar(Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        DockPanel.SetDock(cari, Dock.Bottom);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        _grid.SelectionChanged += (_, _) =>
        {
            if (Ui.Selected<Row>(_grid) is not { } r) return;
            (_kodeKelas.Text, _kdBangsal.Text, _namaBangsal.Text) = (r.S("kode_kelas_aplicare"), r.S("kd_bangsal"), r.S("nm_bangsal"));
            _kelas.SelectedItem = r.S("kelas");
            (_kapasitas.Text, _tersedia.Text, _pria.Text, _wanita.Text, _priaWanita.Text) =
                (r.S("kapasitas"), r.S("tersedia"), r.S("tersediapria"), r.S("tersediawanita"), r.S("tersediapriawanita"));
        };

        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(() => KirimAsync(_service.SimpanAsync, "tersimpan")));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync());
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus,
            Ui.Btn("Ganti", async (_, _) => await KerjaAsync(() => KirimAsync(_service.UbahAsync, "diperbarui"))),
            Ui.Btn("Hitung dari Kamar", async (_, _) => await KerjaAsync(HitungAsync)),
            Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakAsync)),
            Ui.Btn("Semua", async (_, _) => { _cari.Text = ""; await KerjaAsync(MuatAsync); }));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Ketersediaan Kamar Aplicare", new DockPanel { Children = { isian, cari, _grid } }, null, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _service.DaftarAsync(_cari.Text ?? ""));

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        foreach (var t in new[] { _kodeKelas, _kdBangsal, _namaBangsal, _kapasitas, _tersedia, _pria, _wanita, _priaWanita }) t.Text = "";
    }

    private KamarAplicare Ambil()
    {
        static int Angka(TextBox t, string nama) =>
            int.TryParse(T(t), out var n) ? n : throw new InvalidOperationException($"{nama} harus diisi angka.");
        return new(T(_kodeKelas), T(_kdBangsal), T(_namaBangsal), (string)_kelas.SelectedItem!, Angka(_kapasitas, "Kapasitas"),
            Angka(_tersedia, "Tersedia"), Angka(_pria, "Tersedia Pria"), Angka(_wanita, "Tersedia Wanita"), Angka(_priaWanita, "Tersedia Pria & Wanita"));
    }

    private async Task KirimAsync(Func<KamarAplicare, Task> kirim, string kata)
    {
        await kirim(Ambil());
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, $"Data {kata} di Aplicare.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is null) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus ketersediaan {_namaBangsal.Text} {_kelas.SelectedItem} dari Aplicare?")) return;
        await KerjaAsync(() => KirimAsync(_service.HapusAsync, "terhapus"));
    }

    private async Task HitungAsync()
    {
        if (T(_kdBangsal).Length == 0) throw new InvalidOperationException("Pilih ruang lebih dulu.");
        var (kapasitas, tersedia) = await _service.HitungAsync(T(_kdBangsal), (string)_kelas.SelectedItem!);
        (_kapasitas.Text, _tersedia.Text, _priaWanita.Text, _pria.Text, _wanita.Text) = ($"{kapasitas}", $"{tersedia}", $"{tersedia}", "0", "0");
    }

    private async Task KelasAsync()
    {
        var s = BpjsSpecs.Tiles["btnAplicareReferensiKamar"];
        if (await PilihAsync(s.Judul, KolomSpec(s), _ => _referensi.CariAsync(s, new Dictionary<string, string>())) is { } r)
            _kodeKelas.Text = r.S("kodekelas");
    }

    private async Task RuangAsync()
    {
        if (await PilihAsync("Ruang", [new("kode", "Kode"), new("nama", "Nama")], _service.BangsalAsync) is not { } r) return;
        (_kdBangsal.Text, _namaBangsal.Text) = (r.S("kode"), r.S("nama"));
    }

    private async Task CetakAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (baris.Count == 0) throw new InvalidOperationException("Belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf("Ketersediaan Kamar Aplicare", "", Kolom, baris, [], await KopInstansi.MuatAsync(_settings)));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

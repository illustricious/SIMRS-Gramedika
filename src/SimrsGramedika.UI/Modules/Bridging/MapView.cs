using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Layar mapping dan akun menurut <see cref="MapSpec"/>.</summary>
public sealed class MapView : BridgingLayar
{
    private readonly DatabaseSettings _settings;
    private readonly MapRepository _repo;
    private readonly MapSpec _spec;
    private readonly List<TextBox> _isi = [];
    private readonly Col[] _kolom;
    private readonly DataGrid _grid;
    private readonly TextBox _cari = Ui.Text("Key Word");

    public MapView(MapSpec spec, DatabaseSettings? settings = null)
    {
        _spec = spec;
        _settings = settings ?? DatabaseSettings.Load();
        _repo = new(_settings);
        var baris = new List<(string, Control)>();
        foreach (var k in spec.Kolom)
        {
            var t = k.Ref is null ? Ui.Text(maxLen: k.Maks) : Baca();
            if (k.Aes is not null) t.PasswordChar = '●';
            _isi.Add(t);
            baris.Add((k.Label, k.Ref is { } r ? Dampingi(t, k.Label, () => PilihKodeAsync(r, t)) : t));
        }
        _kolom = spec.Kolom.Where(k => k.Aes is null).SelectMany(k => k.Ref is null
            ? new Col[] { new(k.Nama, k.Label) } : [new(k.Nama, "Kode " + k.Label), new("nama_" + k.Nama, k.Label)]).ToArray();
        _grid = Ui.Grid(_kolom);
        var isian = Isian(baris);
        DockPanel.SetDock(isian, Dock.Top);
        _grid.SelectionChanged += (_, _) =>
        {
            if (Ui.Selected<Row>(_grid) is not { } r) return;
            for (var i = 0; i < spec.Kolom.Length; i++) _isi[i].Text = r.S(spec.Kolom[i].Nama);
        };
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(() => SimpanAsync(null)));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync());
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus,
            Ui.Btn("Ganti", async (_, _) => await KerjaAsync(() => Ui.Selected<Row>(_grid) is { } r
                ? SimpanAsync(r) : throw new InvalidOperationException("Pilih data yang mau diganti."))),
            Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakAsync)),
            Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build(spec.Judul, new DockPanel { Children = { isian, _grid } }, null, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _repo.DaftarAsync(_spec, _cari.Text ?? ""));

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        foreach (var t in _isi) t.Text = "";
    }

    private async Task PilihKodeAsync(MapRef r, TextBox tujuan)
    {
        if (await PilihAsync("Data", [new("kode", "Kode"), new("nama", "Nama")], q => _repo.PilihAsync(r, q)) is { } pilih)
            tujuan.Text = pilih.S("kode");
    }

    private async Task SimpanAsync(Row? lama)
    {
        await _repo.SimpanAsync(_spec, _isi.Select(T).ToList(), lama);
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, "Data tersimpan.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus data {r.S(_spec.Kolom[0].Nama)} dari {_spec.Judul}?")) return;
        await KerjaAsync(async () => { await _repo.HapusAsync(_spec, r); Kosongkan(); await MuatAsync(); });
    }

    private async Task CetakAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (baris.Count == 0) throw new InvalidOperationException("Belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf(_spec.Judul, "", _kolom, baris, [], await KopInstansi.MuatAsync(_settings)));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

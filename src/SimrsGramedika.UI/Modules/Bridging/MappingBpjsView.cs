using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Mapping Poli VClaim dan Mapping Dokter DPJP VClaim.</summary>
public sealed class MappingBpjsView : BridgingLayar
{
    private readonly bool _dokter;
    private readonly DatabaseSettings _settings;
    private readonly MappingBpjsService _service;
    private readonly BpjsRepository _referensi;
    private readonly TextBox _kode = Baca(), _nama = Baca(), _kodeBpjs = Baca(), _namaBpjs = Baca(), _cari = Ui.Text("Key Word");
    private readonly DataGrid _grid;
    private readonly Col[] _kolom;
    private readonly string _judul;
    private string _lama = "";

    public MappingBpjsView(bool dokter, DatabaseSettings? settings = null, BpjsClient? client = null)
    {
        _dokter = dokter;
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings, dokter);
        _referensi = new(_settings, client);
        _judul = dokter ? "Mapping Dokter DPJP VClaim" : "Mapping Poli VClaim";
        var (rs, bpjs) = dokter ? ("Dokter RS", "Dokter VClaim") : ("Unit RS", "Poli VClaim");
        _kolom = [new("kode", "Kode " + rs), new("nama", rs), new("kode_bpjs", "Kode " + bpjs), new("nama_bpjs", bpjs)];
        _grid = Ui.Grid(_kolom);

        var isian = Isian([
            ("Kode " + rs, _kode), (rs, Dampingi(_nama, rs, LokalAsync)),
            ("Kode " + bpjs, _kodeBpjs), (bpjs, Dampingi(_namaBpjs, bpjs, VClaimAsync)),
        ]);
        DockPanel.SetDock(isian, Dock.Top);
        var cari = Ui.Bar(Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        DockPanel.SetDock(cari, Dock.Bottom);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        _grid.SelectionChanged += (_, _) =>
        {
            if (Ui.Selected<Row>(_grid) is not { } r) return;
            _lama = r.S("kode");
            (_kode.Text, _nama.Text, _kodeBpjs.Text, _namaBpjs.Text) = (r.S("kode"), r.S("nama"), r.S("kode_bpjs"), r.S("nama_bpjs"));
        };

        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(() => SimpanAsync("")));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync());
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus,
            Ui.Btn("Ganti", async (_, _) => await KerjaAsync(async () =>
            {
                if (_lama.Length == 0) throw new InvalidOperationException("Silakan pilih dulu data yang mau diganti.");
                await SimpanAsync(_lama);
            })),
            Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakAsync)),
            Ui.Btn("Semua", async (_, _) => { _cari.Text = ""; await KerjaAsync(MuatAsync); }));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build(_judul, new DockPanel { Children = { isian, cari, _grid } }, null, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _service.DaftarAsync(_cari.Text ?? ""));

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        _lama = "";
        (_kode.Text, _nama.Text, _kodeBpjs.Text, _namaBpjs.Text) = ("", "", "", "");
    }

    private async Task LokalAsync()
    {
        if (await PilihAsync(_dokter ? "Dokter" : "Unit/Poliklinik", [new("kode", "Kode"), new("nama", "Nama")], _service.LokalAsync) is not { } r) return;
        (_kode.Text, _nama.Text) = (r.S("kode"), r.S("nama"));
    }

    private async Task VClaimAsync()
    {
        var s = BpjsSpecs.Tiles[_dokter ? "btnCekReferensiDokterDPJPBPJS" : "btnCekBPJSPoli"];
        var tanggal = DateTime.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var kunci = _dokter ? "spesialis" : "cari";
        if (await PilihAsync(s.Judul, KolomSpec(s),
                k => _referensi.CariAsync(s, new Dictionary<string, string> { [kunci] = k, ["tanggal"] = tanggal }),
                _dokter ? "Kode Spesialis" : s.Isian[0].Label) is not { } r) return;
        (_kodeBpjs.Text, _namaBpjs.Text) = (r.S("kode"), r.S("nama"));
    }

    private async Task SimpanAsync(string lama)
    {
        await _service.SimpanAsync(T(_kode), T(_kodeBpjs), T(_namaBpjs), lama);
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, "Data tersimpan.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (_lama.Length == 0) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus mapping {_nama.Text}?")) return;
        await KerjaAsync(async () =>
        {
            await _service.HapusAsync(_lama);
            Kosongkan();
            await MuatAsync();
            Ui.Ok(StatusText, "Data terhapus.");
        });
    }

    private async Task CetakAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (baris.Count == 0) throw new InvalidOperationException("Belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf(_judul, "", _kolom, baris, [], await KopInstansi.MuatAsync(_settings)));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

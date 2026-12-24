using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <param name="Konfirmasi">Kalimat tanya sebelum dijalankan atas baris terpilih.</param>
public sealed record AksiBaris(string Label, Func<Row, string> Konfirmasi, Func<Row, Task> Jalankan);

/// <summary>Layar daftar dengan saringan tanggal dan kata kunci, ditambah aksi pada baris terpilih.</summary>
public sealed class DaftarView : BridgingLayar
{
    private readonly DatabaseSettings _settings;
    private readonly string _judul;
    private readonly Col[] _kolom;
    private readonly Func<DateOnly, DateOnly, string, Task<List<Row>>> _muat;
    private readonly CalendarDatePicker _dari = Tanggal(), _sampai = Tanggal();
    private readonly TextBox _cari;
    private readonly DataGrid _grid;

    public DaftarView(string judul, Col[] kolom, Func<DateOnly, DateOnly, string, Task<List<Row>>> muat, bool pakaiTanggal = true,
        string labelCari = "Key Word", string? keterangan = null, AksiBaris[]? aksi = null, DatabaseSettings? settings = null)
    {
        _settings = settings ?? DatabaseSettings.Load();
        (_judul, _kolom, _muat) = (judul, kolom, muat);
        _cari = Ui.Text(labelCari);
        _grid = Ui.Grid(kolom);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        var isian = new List<Control>();
        if (pakaiTanggal) isian.AddRange([Ui.L("Tanggal"), _dari, Ui.L("s.d."), _sampai]);
        isian.AddRange([Ui.L(labelCari), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync))]);
        foreach (var a in aksi ?? [])
        {
            var tombol = Ui.Btn(a.Label, async (_, _) => await JalankanAsync(a));
            tombol.Classes.Add("danger");
            isian.Add(tombol);
        }
        isian.Add(Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakAsync)));
        Perintah = Ui.Bar(isian.ToArray());
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build(judul, _grid, keterangan, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _muat(Hari(_dari), Hari(_sampai), _cari.Text ?? ""));

    private async Task JalankanAsync(AksiBaris a)
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Pilih data lebih dulu."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", a.Konfirmasi(r))) return;
        await KerjaAsync(async () =>
        {
            await a.Jalankan(r);
            await MuatAsync();
            Ui.Ok(StatusText, a.Label + " berhasil.");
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

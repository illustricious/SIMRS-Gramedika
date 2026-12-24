using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Layar baca data BPJS menurut <see cref="BpjsSpec"/>. Server baru dihubungi saat Tampilkan ditekan.</summary>
public sealed class BpjsView : PageView
{
    private readonly BpjsSpec _spec;
    private readonly BpjsRepository _repo;
    private readonly DataGrid _grid;
    private readonly Col[] _kolom;
    private readonly TextBox _cari = Ui.Text("Saring hasil...");
    private readonly Button _tampilkan;
    private readonly Dictionary<string, Func<string>> _isian = [];
    private List<Row> _rows = [];
    private string _keterangan = "";
    private readonly string? _isianAwal;

    public BpjsView(BpjsSpec spec, BpjsRepository? repo = null, string? isianAwal = null)
    {
        _spec = spec;
        _isianAwal = isianAwal;
        _repo = repo ?? new BpjsRepository(DatabaseSettings.Load());
        _kolom = spec.Tegak
            ? [new("no", "No.", 60), new("keterangan", "Keterangan", 220), new("nilai", "Isi", 620)]
            : spec.Kolom.Select(k => new Col(k.Sumber, k.Judul)).ToArray();
        _grid = Ui.Grid(_kolom);
        // Urutan baris tampilan tegak adalah satu kesatuan per data.
        _grid.CanUserSortColumns = !spec.Tegak;

        var isian = new List<Control>();
        foreach (var i in spec.Isian)
        {
            isian.Add(Ui.L(i.Label));
            isian.Add(Isian(i));
        }
        _tampilkan = Ui.Btn("Tampilkan", async (_, _) => await TampilkanAsync());
        _tampilkan.Classes.Add("accent");
        isian.Add(_tampilkan);
        isian.Add(_cari);
        _cari.TextChanged += (_, _) => Saring();

        var baris = Ui.Bar(isian.ToArray());
        baris.Margin = default;
        var aksi = Ui.Bar(Ui.Btn("Cetak", async (_, _) => await CetakAsync()));
        aksi.Margin = default;
        HitungRecord(_grid);
        Build(spec.Judul, _grid, spec.Keterangan, new StackPanel { Spacing = 4, Children = { baris, aksi } });
    }

    /// <summary>Hanya langsung mencari bila dibuka dari data lain dengan isian yang sudah diketahui.</summary>
    public override Task ReloadAsync() => _isianAwal is null ? Task.CompletedTask : TampilkanAsync();

    private Control Isian(IsianBpjs i)
    {
        switch (i.Jenis)
        {
            case JenisIsian.Tanggal:
                var tanggal = new CalendarDatePicker { SelectedDate = DateTime.Today };
                _isian[i.Kunci] = () => tanggal.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
                return tanggal;
            case JenisIsian.Bulan:
                var bulan = Ui.Choice(CultureInfo.GetCultureInfo("id-ID").DateTimeFormat.MonthNames.Take(12));
                bulan.SelectedIndex = DateTime.Today.Month - 1;
                _isian[i.Kunci] = () => (bulan.SelectedIndex + 1).ToString("00", CultureInfo.InvariantCulture);
                return bulan;
            case JenisIsian.Pilihan:
                var pilihan = i.Pilihan.Select(p => p.Split('=', 2)).ToArray();
                var daftar = Ui.Choice(pilihan.Select(p => p[1]));
                daftar.SelectedIndex = 0;
                _isian[i.Kunci] = () => pilihan[Math.Max(0, daftar.SelectedIndex)][0];
                return daftar;
            case JenisIsian.TanggalPcare:
                var hari = new CalendarDatePicker { SelectedDate = DateTime.Today };
                _isian[i.Kunci] = () => hari.SelectedDate?.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) ?? "";
                return hari;
            case JenisIsian.Tahun:
                var tahun = new NumericUpDown { Minimum = 2000, Maximum = 2100, Value = DateTime.Today.Year, Width = 110, FormatString = "0" };
                _isian[i.Kunci] = () => ((int)(tahun.Value ?? DateTime.Today.Year)).ToString(CultureInfo.InvariantCulture);
                return tahun;
            default:
                var teks = Ui.Text(i.Label, value: i == _spec.Isian[0] ? _isianAwal : null);
                teks.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await TampilkanAsync(); };
                _isian[i.Kunci] = () => teks.Text?.Trim() ?? "";
                return teks;
        }
    }

    private async Task TampilkanAsync()
    {
        if (!_tampilkan.IsEnabled) return;
        _tampilkan.IsEnabled = false;
        // Hasil lama dikosongkan agar tidak terbaca sebagai milik nomor yang baru dicari.
        _rows = [];
        _keterangan = "";
        Saring();
        try
        {
            await RunAsync(async () =>
            {
                var nilai = _isian.ToDictionary(i => i.Key, i => i.Value());
                _rows = await _repo.CariAsync(_spec, nilai);
                _keterangan = string.Join(" | ", _spec.Isian.Select(i => $"{i.Label}: {nilai[i.Kunci]}"));
                Saring();
                Ui.Info(StatusText, _rows.Count == 0 ? "Data tidak ditemukan." : "Data dari server BPJS.");
            });
        }
        finally { _tampilkan.IsEnabled = true; }
    }

    private IReadOnlyList<Row> Tersaring()
    {
        var kata = _cari.Text?.Trim() ?? "";
        return kata.Length == 0 ? _rows
            : _rows.Where(r => _kolom.Any(k => r.S(k.Name).Contains(kata, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    private void Saring() => Ui.Fill(_grid, Tersaring());

    private async Task CetakAsync()
    {
        var baris = Tersaring().ToList();
        if (baris.Count == 0) { Ui.Err(StatusText, "Belum ada data untuk dicetak."); return; }
        await RunAsync(async () =>
        {
            var path = ReportPdf.GeneratePdf(_spec.Judul, _keterangan, _kolom, baris, [],
                await KopInstansi.MuatAsync(DatabaseSettings.Load()), !_spec.Tegak && _kolom.Length > 12);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }, "PDF dibuat.");
    }
}

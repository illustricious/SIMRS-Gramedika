using System.Collections.ObjectModel;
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

/// <summary>Rujukan Khusus VClaim (BPJSRujukanKhusus).</summary>
public sealed class RujukanKhususView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("no_rujukan", "No.Rujukan"), new("nokapst", "No.Kartu"), new("nmpst", "Nama Pasien"),
        new("tglrujukan_awal", "Tgl.Awal"), new("tglrujukan_berakhir", "Tgl.Berakhir"),
    ];

    private readonly DatabaseSettings _settings;
    private readonly RujukanKhususService _service;
    private readonly TextBox _noRujukan = Ui.Text(maxLen: 40), _cari = Ui.Text("Key Word");
    private readonly CalendarDatePicker _dari = Tanggal(), _sampai = Tanggal();
    private readonly ObservableCollection<string> _diagnosa = [], _prosedur = [];
    private readonly List<KodeNama> _pilihanDx = [], _pilihanPx = [];
    private readonly ListBox _daftarDx = new() { Height = 150 }, _daftarPx = new() { Height = 150 };
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public RujukanKhususView(AuthenticatedUser user, string? noRujukan = null, DatabaseSettings? settings = null, BpjsClient? client = null)
    {
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings, user.KodeLegacy, client);
        _noRujukan.Text = noRujukan ?? "";
        _daftarDx.ItemsSource = _diagnosa;
        _daftarPx.ItemsSource = _prosedur;

        var tombolDx = Ui.Bar(Ui.L("Diagnosa (baris pertama primer)"), Ui.Btn("Tambah Diagnosa", async (_, _) => await TambahAsync("diagnosa", _pilihanDx, _diagnosa)),
            Ui.Btn("Buang Diagnosa", (_, _) => Buang(_daftarDx, _pilihanDx, _diagnosa)));
        var tombolPx = Ui.Bar(Ui.L("Prosedur"), Ui.Btn("Tambah Prosedur", async (_, _) => await TambahAsync("procedure", _pilihanPx, _prosedur)),
            Ui.Btn("Buang Prosedur", (_, _) => Buang(_daftarPx, _pilihanPx, _prosedur)));
        var input = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel
            {
                Margin = new Thickness(4, 6, 14, 6), Spacing = 8,
                Children = { Isian([("No.Rujukan", _noRujukan)]), tombolDx, _daftarDx, tombolPx, _daftarPx },
            },
        };
        Tab.Items.Add(new TabItem { Header = "Input Rujukan Khusus", Content = input });

        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        var bar = Ui.Bar(Ui.L("Tgl. Awal"), _dari, Ui.L("s.d."), _sampai, Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        DockPanel.SetDock(bar, Dock.Bottom);
        Tab.Items.Add(new TabItem { Header = "Data Rujukan Khusus", Content = new DockPanel { Children = { bar, _grid } } });
        Tab.SelectionChanged += async (_, e) => { if (ReferenceEquals(e.Source, Tab) && Tab.SelectedIndex == 1) await KerjaAsync(MuatAsync); };

        var boleh = user.HasPermission(RujukanKhususService.Izin);
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(SimpanAsync), boleh);
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync(), boleh);
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus, Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakAsync), boleh),
            Ui.Btn("Semua", async (_, _) => { _cari.Text = ""; await KerjaAsync(MuatAsync); }));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Rujukan Khusus VClaim", Tab, null, Perintah);
    }

    private void Kosongkan()
    {
        _noRujukan.Text = "";
        _pilihanDx.Clear();
        _pilihanPx.Clear();
        _diagnosa.Clear();
        _prosedur.Clear();
    }

    private async Task TambahAsync(string jenis, List<KodeNama> pilihan, ObservableCollection<string> tampil)
    {
        if (await PilihAsync("Referensi " + (jenis == "diagnosa" ? "Diagnosa" : "Prosedur") + " VClaim", [new("kode", "Kode"), new("nama", "Nama")],
                k => _service.ReferensiAsync(jenis, k), "Kode/Nama") is not { } r) return;
        if (pilihan.Any(p => p.Kode == r.S("kode"))) return;
        pilihan.Add(new(r.S("kode"), r.S("nama")));
        tampil.Add($"{r.S("kode")}  {r.S("nama")}");
    }

    private static void Buang(ListBox daftar, List<KodeNama> pilihan, ObservableCollection<string> tampil)
    {
        var i = daftar.SelectedIndex;
        if (i < 0) return;
        pilihan.RemoveAt(i);
        tampil.RemoveAt(i);
    }

    public override Task ReloadAsync() => Task.CompletedTask;

    private async Task MuatAsync()
    {
        if (Tab.SelectedIndex == 1) Ui.Fill(_grid, await _service.DaftarAsync(Hari(_dari), Hari(_sampai), _cari.Text ?? ""));
    }

    private async Task SimpanAsync()
    {
        var nomor = T(_noRujukan);
        await _service.SimpanAsync(nomor, _pilihanDx, _pilihanPx);
        Kosongkan();
        Ui.Ok(StatusText, $"Rujukan khusus {nomor} terbit.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (Tab.SelectedIndex != 1 || Ui.Selected<Row>(_grid) is not { } r)
        {
            Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus di Data Rujukan Khusus.");
            return;
        }
        var nomor = r.S("no_rujukan");
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus rujukan khusus {nomor} atas nama {r.S("nmpst")}?")) return;
        await KerjaAsync(async () =>
        {
            await _service.HapusAsync(nomor);
            await MuatAsync();
            Ui.Ok(StatusText, $"Rujukan khusus {nomor} terhapus.");
        });
    }

    private async Task CetakAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (Tab.SelectedIndex != 1 || baris.Count == 0) throw new InvalidOperationException("Tampilkan Data Rujukan Khusus lebih dulu.");
        Buka(ReportPdf.GeneratePdf("Data Rujukan Khusus BPJS", $"{Hari(_dari):dd/MM/yyyy} s.d. {Hari(_sampai):dd/MM/yyyy}", Kolom, baris, [],
            await KopInstansi.MuatAsync(_settings)));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

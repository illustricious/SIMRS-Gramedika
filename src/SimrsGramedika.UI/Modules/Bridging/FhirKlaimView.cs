using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Kirim Data FHIR Smart Klaim BPJS: pilih SEP, susun JSON (Kirim), periksa, lalu kirim (Simpan).</summary>
public sealed class FhirKlaimView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("no_sep", "No. SEP"), new("no_rawat", "No. Rawat"), new("nomr", "No. RM"), new("nama_pasien", "Nama Pasien"),
        new("alamat", "Alamat"), new("no_ktp", "No. KTP"), new("no_kartu", "No. Kartu"), new("tanggal_lahir", "Tgl. Lahir"),
        new("jkel", "J.K."), new("notelep", "No. Telp"), new("tglsep", "Tgl. SEP"), new("jnspelayanan", "Jenis Pelayanan"),
        new("tanggalkirim", "Tgl. Kirim"), new("nmdpdjp", "DPJP"), new("nmpolitujuan", "Poli"), new("tglpulang", "Tgl. Pulang"),
        new("no_rujukan", "No. Rujukan"), new("diagawal", "Diagnosa"), new("kode_snomed", "SNOMED"), new("display", "Display SNOMED"),
    ];

    private readonly DatabaseSettings _settings;
    private readonly FhirKlaimService _service;
    private readonly DataGrid _grid = Ui.Grid(Kolom);
    private readonly CalendarDatePicker _dari = Tanggal(), _sampai = Tanggal();
    private readonly ComboBox _status = Ui.Choice(["Semua", "Sudah", "Belum"], "Semua"), _jenis = Ui.Choice(["Semua", "Ranap", "Ralan"], "Semua");
    private readonly TextBox _cari = Ui.Text("Key Word");
    private readonly TextBox _json = new() { AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.NoWrap, FontFamily = "Consolas,monospace" };
    private readonly List<CheckBox> _pilih = FhirKlaimService.Resource.Select(x => new CheckBox { Content = x, IsChecked = true }).ToList();
    private Row? _disusun;

    public FhirKlaimView(DatabaseSettings? settings = null)
    {
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        var saring = Ui.Bar(Ui.L("Tgl. SEP"), _dari, Ui.L("s.d."), _sampai, Ui.L("Status"), _status, Ui.L("Jenis"), _jenis, _cari,
            Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)),
            Ui.Btn("All", async (_, _) => { _cari.Text = ""; await KerjaAsync(MuatAsync); }));
        var centang = new WrapPanel();
        foreach (var c in _pilih) { c.Margin = new(0, 0, 12, 0); centang.Children.Add(c); }
        var daftar = new DockPanel();
        DockPanel.SetDock(saring, Dock.Top);
        DockPanel.SetDock(centang, Dock.Bottom);
        daftar.Children.Add(saring);
        daftar.Children.Add(centang);
        daftar.Children.Add(_grid);
        Tab.Items.Add(new TabItem { Header = "Data SEP", Content = daftar });
        Tab.Items.Add(new TabItem { Header = "JSON FHIR", Content = _json });

        var kirim = Ui.Btn("Kirim", async (_, _) => await KerjaAsync(SusunAsync));
        var simpan = Ui.Btn("Simpan", async (_, _) => await SimpanAsync());
        simpan.Classes.Add("accent");
        Perintah = Ui.Bar(kirim, simpan, Ui.Btn("Riwayat", async (_, _) => await RiwayatAsync()),
            Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakAsync)));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Kirim Data FHIR Smart Klaim BPJS", Tab, "Kirim menyusun JSON untuk diperiksa; Simpan mengirimnya ke BPJS.", Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _service.DaftarAsync(Hari(_dari), Hari(_sampai),
        (string)_status.SelectedItem!, (string)_jenis.SelectedItem!, _cari.Text ?? ""));

    private Row Terpilih() => Ui.Selected<Row>(_grid) ?? throw new InvalidOperationException("Silakan pilih dulu data.");

    private async Task SusunAsync()
    {
        var r = Terpilih();
        _json.Text = await _service.SusunAsync(r, _pilih.Where(c => c.IsChecked == true).Select(c => (string)c.Content!).ToHashSet());
        _disusun = r;
        Tab.SelectedIndex = 1;
        Ui.Info(StatusText, $"JSON untuk SEP {r.S("no_sep")} ({r.S("nama_pasien")}). Periksa lalu tekan Simpan.");
    }

    private async Task SimpanAsync()
    {
        if (Sibuk) return;
        if (_disusun is not { } r || string.IsNullOrWhiteSpace(_json.Text)) { Ui.Err(StatusText, "JSON FHIR masih kosong. Tekan Kirim lebih dulu."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Kirim rekam medis SEP {r.S("no_sep")} ({r.S("nama_pasien")}) ke BPJS?")) return;
        await KerjaAsync(async () =>
        {
            var hari = await _service.KirimAsync(r, _json.Text!);
            _disusun = null;
            _json.Text = "";
            Tab.SelectedIndex = 0;
            await MuatAsync();
            Ui.Ok(StatusText, $"SEP {r.S("no_sep")} terkirim {hari:yyyy-MM-dd}.");
        });
    }

    private async Task RiwayatAsync()
    {
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data."); return; }
        if (TopLevel.GetTopLevel(this) is Window induk)
            await new Pasien.PatientHistoryWindow(new(r.S("no_rawat"), r.S("nomr"), r.S("nama_pasien"), PatientMenuAction.RiwayatPerawatan))
                .ShowDialog(induk);
    }

    private async Task CetakAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (baris.Count == 0) throw new InvalidOperationException("Belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf("Pengiriman Data FHIR Smart Klaim", "", Kolom, baris, [], await KopInstansi.MuatAsync(_settings)));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

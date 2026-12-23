using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Monitoring Verifikasi Klaim BPJS (BPJSMonitoringKlaim).</summary>
public sealed class MonitoringKlaimView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("no_sep", "No.SEP"), new("no_rawat", "No.Rawat"), new("nomr", "No.RM"), new("nama_pasien", "Nama Pasien"), new("no_kartu", "No.Kartu"),
        new("tglsep", "Tanggal SEP"), new("jenis", "Jenis Pelayanan"), new("diagawal", "Kode Diagnosa"), new("nmdiagnosaawal", "Nama Diagnosa"),
        new("nmpolitujuan", "Nama Poli"), new("klsrawat", "Kelas Rawat"), new("inacbg", "INACBG"), new("status", "Status"), new("nofpk", "No.FPK"),
        new("pengajuan", "Pengajuan"), new("disetujui", "Disetujui"), new("gruper", "Tarif Gruper"),
        new("tarifrs", "Tarif RS"), new("topup", "Topup"), new("selisih", "Untung/Rugi"),
    ];

    private readonly DatabaseSettings _settings;
    private readonly MonitoringKlaimService _service;
    private readonly CalendarDatePicker _dari = Tanggal(), _sampai = Tanggal();
    private readonly ComboBox _jenis = Ui.Choice(["Semua", "1. Rawat Inap", "2. Rawat Jalan"]),
        _status = Ui.Choice(["Semua", "1. Proses Verifikasi", "2. Pending Verifikasi", "3. Klaim"]);
    private readonly TextBox _cari = Ui.Text("Key Word");
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public MonitoringKlaimView(DatabaseSettings? settings = null, BpjsClient? client = null)
    {
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings, client);
        var saring = Ui.Bar(Ui.L("Tgl. SEP"), _dari, Ui.L("s.d."), _sampai, Ui.L("Jenis"), _jenis, Ui.L("Status"), _status);
        DockPanel.SetDock(saring, Dock.Top);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        var cari = Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync));
        cari.Classes.Add("accent");
        Perintah = Ui.Bar(Ui.L("Key Word"), _cari, cari, Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakAsync)));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Monitoring Verifikasi Klaim BPJS", new DockPanel { Children = { saring, _grid } }, null, Perintah);
    }

    public override Task ReloadAsync() => Task.CompletedTask;

    private async Task MuatAsync()
    {
        Ui.Fill(_grid, []);
        Ui.Fill(_grid, await _service.CariAsync(Hari(_dari), Hari(_sampai), _jenis.SelectedIndex, _status.SelectedIndex, _cari.Text ?? "",
            new Progress<string>(p => Ui.Ok(StatusText, p))));
        Ui.Ok(StatusText, "Selesai.");
    }

    private async Task CetakAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (baris.Count == 0) throw new InvalidOperationException("Belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf("Monitoring Verifikasi Klaim BPJS", $"Tgl. SEP {Hari(_dari):dd/MM/yyyy} s.d. {Hari(_sampai):dd/MM/yyyy}",
            Kolom, baris, [], await KopInstansi.MuatAsync(_settings), detailPerBaris: true));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

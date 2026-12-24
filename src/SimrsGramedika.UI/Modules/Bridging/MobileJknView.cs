using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

public enum HalamanJkn { Pendaftaran, Pembatalan, TaskId }

/// <summary>Referensi Pendaftaran, Batal Pendaftaran, dan Task ID Mobile JKN.</summary>
public sealed class MobileJknView : BridgingLayar
{
    private readonly HalamanJkn _halaman;
    private readonly DatabaseSettings _settings;
    private readonly MobileJknService _service;
    private readonly CalendarDatePicker _dari = Tanggal(), _sampai = Tanggal();
    private readonly ComboBox _sumber = Ui.Choice(["Onsite", "Mobile JKN"], "Onsite");
    private readonly TextBox _cari = Ui.Text("Key Word");
    private readonly Col[] _kolom;
    private readonly DataGrid _grid;
    private readonly string _judul;

    public MobileJknView(HalamanJkn halaman, DatabaseSettings? settings = null, BpjsClient? client = null)
    {
        _halaman = halaman;
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings, client);
        (_judul, _kolom) = halaman switch
        {
            HalamanJkn.Pendaftaran => ("Referensi Pendaftaran Mobile JKN", new Col[]
            {
                new("nobooking", "No.Booking"), new("no_rawat", "No.Rawat"), new("norm", "No.RM"), new("nm_pasien", "Nama Pasien"),
                new("nohp", "No.HP"), new("nomorkartu", "No.Kartu"), new("nik", "NIK"), new("tanggalperiksa", "Tgl.Periksa"), new("poli", "Poli"),
                new("dokter", "Dokter"), new("jampraktek", "Jam Praktek"), new("jeniskunjungan", "Jenis Kunjungan"),
                new("nomorreferensi", "No.Referensi"), new("status", "Status"), new("validasi", "Validasi"),
            }),
            HalamanJkn.Pembatalan => ("Batal Pendaftaran Mobile JKN", new Col[]
            {
                new("no_rkm_medis", "No.RM"), new("nm_pasien", "Nama Pasien"), new("no_rawat_batal", "No.Rawat"),
                new("nomorreferensi", "No.Referensi"), new("tanggalbatal", "Tanggal Batal"), new("keterangan", "Keterangan"),
                new("statuskirim", "Status Kirim"), new("nobooking", "No.Booking"),
            }),
            _ => ("Task ID Mobile JKN", new Col[]
            {
                new("kode", "Kode Booking"), new("no_rkm_medis", "No.RM"), new("nm_pasien", "Nama Pasien"), new("no_tlp", "No.Telp"),
                new("no_peserta", "No.Kartu"), new("no_ktp", "NIK"), new("tanggal", "Tanggal"), new("poli", "Poli"), new("dokter", "Dokter"),
                new("wakturs", "Waktu RS"), new("waktu", "Waktu BPJS"), new("taskname", "Nama Task"), new("taskid", "Task ID"),
            }),
        };
        _grid = Ui.Grid(_kolom);

        var saring = Ui.Bar(Ui.L("Tanggal"), _dari, Ui.L("s.d."), _sampai);
        if (halaman == HalamanJkn.TaskId) { saring.Children.Add(Ui.L("Sumber")); saring.Children.Add(_sumber); }
        DockPanel.SetDock(saring, Dock.Top);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        var cari = Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync));
        cari.Classes.Add("accent");
        Perintah = Ui.Bar(Ui.L("Key Word"), _cari, cari);
        if (halaman == HalamanJkn.Pendaftaran)
            foreach (var status in new[] { "Checkin", "Belum", "Batal" })
                Perintah.Children.Add(Ui.Btn(status, async (_, _) => await UbahAsync(status)));
        if (halaman == HalamanJkn.Pembatalan) Perintah.Children.Add(Ui.Btn("Hapus", async (_, _) => await HapusAsync()));
        Perintah.Children.Add(Ui.Btn("Cetak", async (_, _) => await KerjaAsync(CetakAsync)));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build(_judul, new DockPanel { Children = { saring, _grid } }, null, Perintah);
    }

    // Task ID memanggil BPJS per kunjungan, jadi baru diambil saat Cari ditekan.
    public override Task ReloadAsync() => _halaman == HalamanJkn.TaskId ? Task.CompletedTask : KerjaAsync(MuatAsync);

    private async Task MuatAsync()
    {
        var (dari, sampai, cari) = (Hari(_dari), Hari(_sampai), _cari.Text ?? "");
        Ui.Fill(_grid, _halaman switch
        {
            HalamanJkn.Pendaftaran => await _service.PendaftaranAsync(dari, sampai, cari),
            HalamanJkn.Pembatalan => await _service.PembatalanAsync(dari, sampai, cari),
            _ => await _service.TaskIdAsync(dari, sampai, _sumber.SelectedIndex == 1, cari, new Progress<string>(p => Ui.Ok(StatusText, p))),
        });
        if (_halaman == HalamanJkn.TaskId) Ui.Ok(StatusText, "Selesai.");
    }

    private async Task UbahAsync(string status)
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu pendaftarannya."); return; }
        if (status == "Batal" && !await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Batalkan pendaftaran {r.S("nobooking")} atas nama {r.S("nm_pasien")}?"))
            return;
        await KerjaAsync(async () =>
        {
            await _service.UbahStatusAsync(r.S("nobooking"), status);
            await MuatAsync();
            Ui.Ok(StatusText, $"Status {r.S("nobooking")} menjadi {status}.");
        });
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus catatan batal {r.S("nobooking")} atas nama {r.S("nm_pasien")}?")) return;
        await KerjaAsync(async () =>
        {
            await _service.HapusPembatalanAsync(r.S("nobooking"));
            await MuatAsync();
            Ui.Ok(StatusText, "Data terhapus.");
        });
    }

    private async Task CetakAsync()
    {
        var baris = (_grid.ItemsSource as IEnumerable<GridRow>)?.Select(g => (Row)g.Tag!).ToList() ?? [];
        if (baris.Count == 0) throw new InvalidOperationException("Belum ada data untuk dicetak.");
        Buka(ReportPdf.GeneratePdf(_judul, $"{Hari(_dari):dd/MM/yyyy} s.d. {Hari(_sampai):dd/MM/yyyy}", _kolom, baris, [],
            await KopInstansi.MuatAsync(_settings), detailPerBaris: true));
        Ui.Ok(StatusText, "PDF dibuat.");
    }
}

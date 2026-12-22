using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Inventaris;

/// <summary>Sirkulasi Inventaris CSSD: ambil, sterilisasi, kembali.</summary>
public sealed class CssdSirkulasiView : PageView
{
    private readonly CssdSirkulasiService _svc;
    private readonly LookupBox _barang = new(), _petugas = new();
    private readonly DateTimeBox _waktu = new(DateTime.Now);
    private readonly TextBox _keterangan = Ui.Text("Keterangan"), _cari = Ui.Text("Cari...");
    private readonly PeriodPicker _periode = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private readonly DataGrid _daftar = Ui.Grid(new("no_sirkulasi", "No. Sirkulasi"), new("no_inventaris", "No. Inventaris"), new("nama_barang", "Barang"),
        new("tgl_ambil", "Diambil"), new("pengambil", "Petugas"), new("keterangan_ambil", "Ket. Ambil"), new("tgl_sterilisasi", "Sterilisasi"),
        new("keterangan_strerilisasi", "Ket. Steril"), new("tgl_kembali", "Kembali"), new("keterangan_kembali", "Ket. Kembali"));

    public CssdSirkulasiView(AuthenticatedUser user)
    {
        _svc = new CssdSirkulasiService(DatabaseSettings.Load(), user);
        _cari.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };
        var atas = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("Waktu"), _waktu, Ui.L("Petugas"), _petugas, Ui.L("Keterangan"), _keterangan),
                Ui.Bar(Ui.L("Barang"), _barang, Ui.Btn("Ambil", async (_, _) => await AmbilAsync()),
                    Ui.Btn("Sterilisasi Terpilih", async (_, _) => await LanjutAsync("sterilisasi", _svc.SterilisasiAsync)),
                    Ui.Btn("Kembalikan Terpilih", async (_, _) => await LanjutAsync("pengembalian", _svc.KembaliAsync)),
                    Ui.Btn("Hapus Terpilih", async (_, _) => await HapusAsync())),
                Ui.Bar(_cari, _periode, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync())),
            },
        };
        var root = new DockPanel();
        DockPanel.SetDock(atas, Dock.Top);
        root.Children.Add(atas);
        root.Children.Add(_daftar);
        Build("Sirkulasi Inventaris CSSD", root, "Ambil barang CSSD, lalu catat sterilisasi dan pengembalian pada baris yang dipilih.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            await ReferensiAsync();
            _petugas.Kode = AppSession.CurrentUser?.UserId ?? "";
        });
        await DaftarAsync();
    }

    private async Task ReferensiAsync()
    {
        var r = await _svc.ReferensiAsync();
        var petugas = _petugas.Kode;
        _barang.SetItems(r.Barang);
        _barang.Kode = "";
        _petugas.SetItems(r.Petugas);
        _petugas.Kode = petugas;
    }

    private async Task AmbilAsync() => await RunAsync(async () =>
    {
        var no = await _svc.AmbilAsync(_barang.Kode, _petugas.Kode, _keterangan.Text ?? "", _waktu.Value);
        _keterangan.Text = "";
        await ReferensiAsync(); await DaftarAsync();
        Ui.Ok(StatusText, $"{no} tersimpan.");
    });

    private async Task LanjutAsync(string tahap, Func<string, string, string, DateTime, Task> simpan)
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar."); return; }
        var no = r.S("no_sirkulasi");
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Catat {tahap} untuk {no}?")) return;
        await RunAsync(async () =>
        {
            await simpan(no, _petugas.Kode, _keterangan.Text ?? "", _waktu.Value);
            _keterangan.Text = "";
            await ReferensiAsync(); await DaftarAsync();
            Ui.Ok(StatusText, $"{no}: {tahap} tercatat.");
        });
    }

    private async Task HapusAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar."); return; }
        var no = r.S("no_sirkulasi");
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus {no}?")) return;
        await RunAsync(async () => { await _svc.HapusAsync(no); await ReferensiAsync(); await DaftarAsync(); Ui.Ok(StatusText, $"{no} dihapus."); });
    }

    private async Task DaftarAsync() => await RunAsync(async () => Ui.Fill(_daftar, await _svc.DaftarAsync(_periode.From, _periode.To, _cari.Text)));
}

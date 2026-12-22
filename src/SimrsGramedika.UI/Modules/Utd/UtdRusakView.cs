using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.Data.Utd;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Utd;

/// <summary>BHP medis / non medis UTD yang rusak: mengurangi stok UTD, hapus mengembalikan.</summary>
public sealed class UtdRusakView : PageView
{
    private readonly UtdService _svc;
    private readonly bool _isMedis;
    private readonly BhpGrid _barang = new();
    private readonly LookupBox _petugas = new();
    private readonly DateTimeBox _waktu = new(DateTime.Now);
    private readonly TextBox _keterangan = Ui.Text("Keterangan"), _cari = Ui.Text("Cari...");
    private readonly PeriodPicker _periode = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private readonly DataGrid _daftar = Ui.Grid(new("tanggal", "Waktu"), new("kode_brng", "Kode"), new("nama_brng", "Nama Barang"), new("jml", "Jumlah"),
        new("harga", "Harga"), new("total", "Total"), new("petugas", "Petugas"), new("keterangan", "Keterangan"));

    public UtdRusakView(AuthenticatedUser user, bool medis)
    {
        _isMedis = medis;
        _svc = new UtdService(DatabaseSettings.Load(), user);
        _cari.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };
        var input = new DockPanel();
        var form = Ui.Bar(Ui.L("Waktu"), _waktu, Ui.L("Petugas"), _petugas, Ui.L("Keterangan"), _keterangan, Ui.Btn("Simpan", async (_, _) => await SimpanAsync()));
        DockPanel.SetDock(form, Dock.Top);
        input.Children.Add(form);
        input.Children.Add(_barang.Grid);
        var daftar = new DockPanel();
        var bar = Ui.Bar(_cari, _periode, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()), Ui.Btn("Hapus Terpilih", async (_, _) => await HapusAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);
        Build(medis ? "BHP Medis Rusak (UTD)" : "BHP Non Medis Rusak (UTD)",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Isi jumlah pada barang yang rusak. Stok UTD berkurang; menghapus catatan mengembalikan stok.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            _petugas.SetItems((await _svc.ReferensiAsync()).Petugas);
            _petugas.Kode = AppSession.CurrentUser?.UserId ?? "";
            _barang.Isi(await _svc.StokBhpAsync(_isMedis));
        });
        await DaftarAsync();
    }

    private async Task DaftarAsync() => await RunAsync(async () => Ui.Fill(_daftar, await _svc.RusakAsync(_isMedis, _periode.From, _periode.To, _cari.Text)));

    private async Task SimpanAsync() => await RunAsync(async () =>
    {
        await _svc.RusakSimpanAsync(_isMedis, _barang.Terisi(), _petugas.Kode, _waktu.Value, _keterangan.Text ?? "");
        _keterangan.Text = "";
        _barang.Isi(await _svc.StokBhpAsync(_isMedis));
        await DaftarAsync();
        Ui.Ok(StatusText, "Tersimpan.");
    });

    private async Task HapusAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih data pada daftar."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus catatan rusak {r.S("nama_brng")}? Stok dikembalikan.")) return;
        await RunAsync(async () =>
        {
            await _svc.RusakHapusAsync(_isMedis, r.S("kode_brng"), r.S("nip"), r.Dt("tanggal") ?? default);
            _barang.Isi(await _svc.StokBhpAsync(_isMedis));
            await DaftarAsync();
            Ui.Ok(StatusText, "Catatan dihapus.");
        });
    }
}

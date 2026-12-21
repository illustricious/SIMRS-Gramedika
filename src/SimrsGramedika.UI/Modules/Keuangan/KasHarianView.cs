using System.Globalization;
using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Pengeluaran Harian dan Pemasukan Lain-Lain: input kas dengan jurnal otomatis, daftar, dan pembatalan.</summary>
public sealed class KasHarianView : PageView
{
    private readonly KasHarianService _svc;
    private readonly bool _keluar;
    private readonly DateTimeBox _waktu = new(DateTime.Now);
    private readonly TextBox _nomor = new() { IsReadOnly = true };
    private readonly LookupBox _petugas = new(), _kategori = new();
    private readonly TextBox _jumlah = Ui.Text("Jumlah"), _keterangan = Ui.Text("Keterangan"), _keperluan = Ui.Text("Keperluan"), _pengajuan = Ui.Text("No. pengajuan (opsional)");
    private readonly DataGrid _daftar;
    private readonly TextBox _cari = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));

    public KasHarianView(AuthenticatedUser user, JenisKasHarian jenis)
    {
        _keluar = jenis == JenisKasHarian.Pengeluaran;
        _svc = new KasHarianService(DatabaseSettings.Load(), user, jenis);
        var cols = new List<Col> { new("no", "Nomor"), new("tanggal", "Tanggal"), new("nama_kategori", "Kategori"), new("jumlah", "Jumlah"), new("petugas", "Petugas"), new("keterangan", "Keterangan") };
        if (!_keluar) cols.Add(new("keperluan", "Keperluan"));
        _daftar = Ui.Grid(cols.ToArray());
        _cari.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };

        var form = new StackPanel { Spacing = 6 };
        form.Children.Add(Ui.Bar(Ui.L("Nomor"), _nomor, Ui.L("Tanggal"), _waktu, Ui.L("Petugas"), _petugas));
        form.Children.Add(Ui.Bar(Ui.L("Kategori"), _kategori, Ui.L(_keluar ? "Biaya" : "Jumlah"), _jumlah));
        form.Children.Add(Ui.Bar(Ui.L("Keterangan"), _keterangan));
        if (!_keluar) form.Children.Add(Ui.Bar(Ui.L("Keperluan"), _keperluan));
        else form.Children.Add(Ui.Bar(Ui.L("Pengajuan"), _pengajuan));
        form.Children.Add(Ui.Bar(Ui.Btn("Simpan", async (_, _) => await SimpanAsync())));
        var input = new DockPanel();
        DockPanel.SetDock(form, Dock.Top);
        input.Children.Add(form);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cari, _period, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()), Ui.Btn("Batalkan Terpilih", async (_, _) => await BatalAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);

        Build(_keluar ? "Pengeluaran Harian" : "Pemasukan Lain-Lain",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            _keluar ? "Biaya kas harian: jurnal debet rekening kategori, kredit rekening kas. Pembayaran via Bank Mandiri (bridging) belum didukung."
                    : "Pemasukan di luar pendapatan layanan: jurnal debet rekening kas, kredit rekening kategori.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var r = await _svc.ReferensiAsync();
            _petugas.SetItems(r.Petugas);
            _kategori.SetItems(r.Kategori);
            _petugas.Kode = AppSession.CurrentUser?.UserId ?? "";
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_waktu.Value) + " (otomatis)";
        });
        await DaftarAsync();
    }

    private async Task SimpanAsync()
    {
        if (!double.TryParse((_jumlah.Text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var jml) || jml <= 0)
        { Ui.Err(StatusText, "Jumlah tidak valid."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan {(_keluar ? "pengeluaran" : "pemasukan")} {Ui.Money(jml)}?")) return;
        await RunAsync(async () =>
        {
            var no = await _svc.SimpanAsync(_waktu.Value, _petugas.Kode, _kategori.Kode, jml, _keterangan.Text ?? "", _keperluan.Text ?? "", _pengajuan.Text?.Trim() ?? "");
            _jumlah.Text = _keterangan.Text = _keperluan.Text = _pengajuan.Text = "";
            _nomor.Text = await _svc.NomorBerikutnyaAsync(_waktu.Value) + " (otomatis)";
            await DaftarAsync();
            Ui.Ok(StatusText, $"{no} tersimpan.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar."); return; }
        var no = r.S("no");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan", $"Batalkan {no}? Datanya dihapus dan jurnal dibalik.")) return;
        await RunAsync(async () => { await _svc.HapusAsync(no); await DaftarAsync(); Ui.Ok(StatusText, $"{no} dibatalkan."); });
    }

    private async Task DaftarAsync() => await RunAsync(async () => Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cari.Text)));
}

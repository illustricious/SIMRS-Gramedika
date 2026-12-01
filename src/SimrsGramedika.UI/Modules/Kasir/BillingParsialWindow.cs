using Avalonia;
using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Kasir;

internal sealed class BillingParsialWindow : GramedikaWindow
{
    private static readonly Col[] KolomCetak =
    [
        new("jenis", "Komponen"), new("kode", "Kode"), new("nama", "Layanan"),
        new("dokter", "Dokter"), new("petugas", "Petugas"), new("tanggal", "Tanggal"),
        new("jam", "Jam"), new("biaya", "Biaya", Money: true), new("status", "Status bayar"),
    ];
    private readonly BillingParsialService _service;
    private readonly BillingParsialTransaksi _transaksi;
    private readonly string _noRawat;
    private readonly bool _bolehBayar, _bolehBatal;
    private IReadOnlyList<TindakanParsial> _rows = [];
    private HashSet<string> _pembayaranAktif = [];
    private readonly ComboBox _akunBayar = new() { MinWidth = 220, PlaceholderText = "Pilih akun pembayaran" };
    private readonly Button _bayar = Ui.Btn("Bayar Komponen", async (s, _) =>
    {
        if (s is Button b && TopLevel.GetTopLevel(b) is BillingParsialWindow w) await w.BayarAsync();
    });
    private readonly Button _batalkan = Ui.Btn("Batalkan Pembayaran", async (s, _) =>
    {
        if (s is Button b && TopLevel.GetTopLevel(b) is BillingParsialWindow w) await w.BatalkanAsync();
    });
    private readonly DataGrid _grid = Ui.Grid(new("jenis", "Komponen"), new("kode", "Kode"), new("nama", "Layanan"),
        new("dokter", "Dokter"), new("petugas", "Petugas"), new("tanggal", "Tanggal"), new("jam", "Jam"),
        new("biaya", "Biaya"), new("status", "Status bayar"));
    private readonly TextBlock _status = Ui.Status();

    public BillingParsialWindow(AuthenticatedUser user, string noRawat)
    {
        _service = new(DatabaseSettings.Load(), user);
        _transaksi = new(DatabaseSettings.Load(), user);
        _noRawat = noRawat;
        _bolehBayar = user.HasPermission("billing_parsial") && DatabaseSettings.Load().AktifkanBillingParsial;
        _bolehBatal = user.HasPermission("hapus_nota_salah");
        Title = "Komponen Billing Parsial";
        Width = 1050; Height = 550; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var layout = new DockPanel { Margin = new Thickness(14) };
        var atas = new StackPanel { Spacing = 6, Children = { Ui.Title(Title),
            Ui.Hint($"No. Rawat {noRawat}. Bayar komponen berstatus Belum. Layanan yang saldo jurnalnya belum lengkap diselesaikan di Khanza; pembatalan di sini hanya untuk pembayaran yang dibuat Gramedika.") } };
        atas.Children.Add(Ui.Bar(new TextBlock { Text = "Akun bayar" }, _akunBayar, _bayar, _batalkan));
        DockPanel.SetDock(atas, Dock.Top); layout.Children.Add(atas);
        var bawah = Ui.Bar(_status, Ui.Btn("Muat Ulang", async (_, _) => await MuatAsync()),
            Ui.Btn("Rincian Tarif PA", async (_, _) => await TampilkanRincianPaAsync()),
            Ui.Btn("Riwayat", async (_, _) => await TampilkanRiwayatAsync()),
            Ui.Btn("Cetak PDF", async (_, _) => await CetakAsync()),
            Ui.Btn("Tutup", (_, _) => Close()));
        DockPanel.SetDock(bawah, Dock.Bottom); layout.Children.Add(bawah);
        layout.Children.Add(_grid); Content = layout;
        _grid.SelectionChanged += (_, _) => AturAksi();
        _akunBayar.SelectionChanged += (_, _) => AturAksi();
        Opened += async (_, _) => await MuatAsync();
    }

    private async Task MuatAsync()
    {
        try
        {
            var akun = await _transaksi.AkunBayarAsync();
            _akunBayar.ItemsSource = akun;
            if (_akunBayar.SelectedIndex < 0 && akun.Count > 0) _akunBayar.SelectedIndex = 0;
            var rows = await _service.DaftarTindakanAsync(_noRawat);
            _pembayaranAktif = (await _transaksi.RiwayatAsync(_noRawat))
                .Where(r => r.Status == "Aktif").Select(r => r.SourceKey).ToHashSet(StringComparer.Ordinal);
            _rows = rows;
            Ui.FillRows(_grid, rows.Select(r => new GridRow([r.Jenis, r.Kode, r.Nama, r.Dokter, r.Petugas,
                r.Tanggal?.ToString("dd/MM/yyyy") ?? "", r.Jam?.ToString(@"hh\:mm\:ss") ?? "",
                Ui.Money((double)r.Biaya), r.Status], r)));
            var belum = rows.Where(r => r.Status == "Belum").ToArray();
            var suspen = rows.Count(r => r.Status == "Suspen");
            Ui.Info(_status, $"{rows.Count} komponen · {belum.Length} belum dibayar (Rp {Ui.Money((double)belum.Sum(r => r.Biaya))}) · {suspen} Suspen.");
            AturAksi();
        }
        catch (Exception ex) { Ui.Err(_status, ex.Message); }
    }

    private void AturAksi()
    {
        var selected = Ui.Selected<TindakanParsial>(_grid);
        _bayar.IsEnabled = _bolehBayar && selected?.Status == "Belum" && _akunBayar.SelectedItem is string;
        _batalkan.IsEnabled = _bolehBatal && selected?.Status is ("Suspen" or "Sudah")
            && _pembayaranAktif.Contains(selected.SourceKey);
    }

    private async Task BayarAsync()
    {
        var selected = Ui.Selected<TindakanParsial>(_grid);
        if (selected is null || _akunBayar.SelectedItem is not string akun)
        { Ui.Err(_status, "Pilih komponen belum dibayar dan akun bayar."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Bayar Komponen Parsial",
                $"Bayar {selected.Nama} sebesar Rp {Ui.Money((double)selected.Biaya)} dari akun {akun}?") ) return;
        try
        {
            var nota = await _transaksi.BayarAsync(_noRawat, selected, akun);
            Ui.Info(_status, $"Komponen dibayar. No. nota {nota}.");
            await MuatAsync();
        }
        catch (Exception ex) { Ui.Err(_status, ex.Message); }
    }

    private async Task BatalkanAsync()
    {
        var selected = Ui.Selected<TindakanParsial>(_grid);
        if (selected is null) { Ui.Err(_status, "Pilih komponen yang sudah dibayar."); return; }
        try
        {
            if (!await _transaksi.BisaDibatalkanAsync(_noRawat, selected.SourceKey))
                throw new InvalidOperationException("Pembayaran ini tidak tercatat di Gramedika. Batalkan nota dari Khanza di Khanza.");
            if (!await Dialogs.ConfirmAsync(this, "Batalkan Pembayaran Parsial",
                    $"Batalkan pembayaran {selected.Nama} sebesar Rp {Ui.Money((double)selected.Biaya)}? Jurnal dan status sumber akan dibalik.")) return;
            await _transaksi.BatalkanAsync(_noRawat, selected);
            Ui.Info(_status, "Pembayaran parsial dibatalkan dan jurnal dibalik.");
            await MuatAsync();
        }
        catch (Exception ex) { Ui.Err(_status, ex.Message); }
    }

    private async Task CetakAsync()
    {
        try
        {
            var rows = _rows.Select(r => new Row(new Dictionary<string, object?>
            {
                ["jenis"] = r.Jenis, ["kode"] = r.Kode, ["nama"] = r.Nama,
                ["dokter"] = r.Dokter, ["petugas"] = r.Petugas, ["tanggal"] = r.Tanggal,
                ["jam"] = r.Jam?.ToString(@"hh\:mm\:ss") ?? "", ["biaya"] = (double)r.Biaya,
                ["status"] = r.Status,
            })).ToList();
            var belum = _rows.Where(r => r.Status == "Belum").Sum(r => r.Biaya);
            var path = ReportPdf.GeneratePdf("Komponen Billing Parsial", $"No. Rawat: {_noRawat} · Hasil baca saja",
                KolomCetak, rows, [$"Belum dibayar: Rp {Ui.Money((double)belum)}"],
                await KopInstansi.MuatAsync(DatabaseSettings.Load()));
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            Ui.Info(_status, "PDF daftar komponen dibuat.");
        }
        catch (Exception ex) { Ui.Err(_status, ex.Message); }
    }

    private async Task TampilkanRiwayatAsync()
    {
        try
        {
            var rows = await _transaksi.RiwayatAsync(_noRawat);
            var grid = Ui.Grid(new("waktu", "Waktu bayar", 150), new("layanan", "Layanan", 220),
                new("akun", "Akun bayar", 150), new("jumlah", "Jumlah", 130),
                new("status", "Status", 100), new("petugas", "Petugas", 110),
                new("batal", "Waktu batal", 150), new("pembatal", "Dibatalkan oleh", 130));
            Ui.FillRows(grid, rows.Select(r => new GridRow([
                r.Waktu.ToString("dd/MM/yyyy HH:mm"), r.NamaLayanan, r.NamaBayar,
                Ui.Money((double)r.Jumlah), r.Status, r.Petugas,
                r.WaktuBatal?.ToString("dd/MM/yyyy HH:mm") ?? "", r.PetugasBatal
            ], r)));
            var dialog = new GramedikaWindow
            {
                Title = $"Riwayat Billing Parsial · {_noRawat}", Width = 1120, Height = 440,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new DockPanel { Margin = new Thickness(14), Children = { grid } },
            };
            await dialog.ShowDialog(this);
        }
        catch (Exception ex) { Ui.Err(_status, ex.Message); }
    }

    private async Task TampilkanRincianPaAsync()
    {
        var selected = Ui.Selected<TindakanParsial>(_grid);
        if (selected is null || !selected.SourceKey.StartsWith("labpa|", StringComparison.Ordinal))
        { Ui.Err(_status, "Pilih baris pemeriksaan Laboratorium PA."); return; }
        try
        {
            var r = await _service.RincianLabPaAsync(_noRawat, selected.SourceKey);
            var grid = Ui.Grid(new("komponen", "Bagian tarif", 250), new("nilai", "Rupiah", 160));
            var parts = new (string Nama, decimal Nilai)[]
            {
                ("Bagian RS", r.BagianRs), ("BHP", r.Bhp), ("Perujuk", r.Perujuk),
                ("Dokter", r.Dokter), ("Petugas", r.Petugas), ("KSO", r.Kso),
                ("Manajemen", r.Manajemen), ("Total tarif", r.Total),
            };
            Ui.FillRows(grid, parts.Select(p => new GridRow([p.Nama, Ui.Money((double)p.Nilai)], p)));
            var dialog = new GramedikaWindow
            {
                Title = $"Rincian Tarif PA · {r.Nama}", Width = 470, Height = 400,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new DockPanel { Margin = new Thickness(14), Children = { grid } },
            };
            await dialog.ShowDialog(this);
        }
        catch (Exception ex) { Ui.Err(_status, ex.Message); }
    }
}

using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Farmasi;

public sealed record PiutangPasien(string NoRm, string Nama);

/// <summary>Legacy inventory/DlgPiutang composer, using the Khanza compact input/table/footer layout.</summary>
public sealed class PiutangObatView : PageView
{
    private readonly DatabaseSettings _settings = DatabaseSettings.Load();
    private readonly PiutangObatRepository _repo;
    private readonly TextBox _nota = Ui.Text("No.Nota", 20), _catatan = Ui.Text("Catatan", 40), _cariPasien = Ui.Text("Cari No.RM / nama pasien"),
        _cariBarang = Ui.Text("Cari kode / nama obat atau BHP"), _jumlah = Ui.Number(1), _tambahHarga = Ui.Number(), _kurangHarga = Ui.Number(),
        _diskon = Ui.Number(), _aturan = Ui.Text("Aturan pakai", 150), _ppn = Ui.Number(), _ongkir = Ui.Number(), _uangMuka = Ui.Number();
    private readonly TextBlock _pasienTerpilih = new() { Text = "Belum dipilih", VerticalAlignment = VerticalAlignment.Center };
    private readonly LookupBox _petugas = new(), _lokasi = new();
    private readonly ComboBox _jenis = Ui.Choice(["Jual Bebas", "Karyawan", "Beli Luar", "Rawat Jalan", "Kelas 1", "Kelas 2", "Kelas 3", "Utama", "VIP", "VVIP"]);
    private readonly DateTimeBox _tanggal = new(DateTime.Today, false), _tempo = new(DateTime.Today.AddDays(30), false);
    private readonly DataGrid _pasienGrid = Ui.Grid(new Col("norm", "No.RM", 120), new Col("nama", "Nama Pasien", 250));
    private readonly DataGrid _barangGrid = Ui.Grid(new Col("kode", "Kode", 100), new Col("nama", "Nama Obat / BHP", 280), new Col("satuan", "Satuan", 90), new Col("harga", "Harga", 100));
    private readonly DataGrid _items = new() { AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false, FontSize = 12 };
    private readonly ObservableCollection<PiutangObatLine> _lines = [];
    private readonly ComboBox _stok = new() { MinWidth = 220 };
    private readonly TextBlock _summary = new() { FontWeight = Avalonia.Media.FontWeight.Bold, TextWrapping = Avalonia.Media.TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private List<PiutangPasien> _pasien = [];
    private List<PiutangBarang> _barang = [];
    private List<PiutangStok> _stokRows = [];
    private readonly PeriodPicker _periode = new(false, new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
    private readonly TextBox _cariNota = Ui.Text("Cari nota / pasien / barang...");
    private readonly DataGrid _daftarNota = Ui.Grid(new Col("nota", "No. Nota"), new Col("tanggal", "Tanggal"),
        new Col("rm", "No. RM"), new Col("pasien", "Pasien"), new Col("petugas", "Petugas"), new Col("lokasi", "Lokasi"),
        new Col("tempo", "Jatuh Tempo"), new Col("uangmuka", "Uang Muka"), new Col("sisa", "Sisa Piutang"));
    private readonly DataGrid _rincianNota = Ui.Grid(new Col("kode", "Kode"), new Col("nama", "Barang"), new Col("satuan", "Satuan"),
        new Col("batch", "Batch"), new Col("faktur", "Faktur"), new Col("harga", "Harga"), new Col("jumlah", "Jumlah"),
        new Col("subtotal", "Subtotal"), new Col("diskon", "Diskon %"), new Col("nilai", "Diskon"), new Col("total", "Total"), new Col("aturan", "Aturan Pakai"));
    private readonly DataGrid _cicilanNota = Ui.Grid(new Col("tanggal", "Tanggal"), new Col("akun", "Akun Bayar"),
        new Col("piutang", "Rekening Piutang"), new Col("cicilan", "Cicilan"), new Col("diskon", "Diskon"),
        new Col("tidak", "Tidak Terbayar"), new Col("catatan", "Catatan"));
    private string _noRm = "", _namaPasien = "";
    private List<Row> _notaDitampilkan = [];
    private string _keteranganCetak = "";
    private static readonly Col[] KolomCetak =
    [
        new("nota_piutang", "No. Nota"), new("tgl_piutang", "Tanggal"), new("no_rkm_medis", "No. RM"),
        new("nm_pasien", "Pasien"), new("petugas", "Petugas"), new("lokasi", "Lokasi"),
        new("tgltempo", "Jatuh Tempo"), new("uangmuka", "Uang Muka", Money: true),
        new("sisa_terkini", "Sisa Piutang", Money: true),
    ];
    private static readonly Col[] KolomNota =
    [
        new("kode_brng", "Kode"), new("nama_brng", "Barang"), new("satuan", "Satuan"),
        new("h_jual", "Harga", Money: true), new("jumlah", "Jumlah"),
        new("bsr_dis", "Diskon", Money: true), new("total", "Total", Money: true),
    ];

    public PiutangObatView()
    {
        _repo = new PiutangObatRepository(_settings);
        _items.ItemsSource = _lines;
        BuildColumns();
        _items.CellEditEnded += (_, _) => Hitung();
        _items.CurrentCellChanged += (_, _) => Hitung();
        foreach (var box in new[] { _ppn, _ongkir, _uangMuka }) box.TextChanged += (_, _) => Hitung();
        _jenis.SelectionChanged += async (_, _) => await CariBarangAsync();
        _cariPasien.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await CariPasienAsync(); };
        _cariBarang.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await CariBarangAsync(); };
        _pasienGrid.DoubleTapped += (_, _) => PilihPasien();
        _barangGrid.DoubleTapped += async (_, _) => await MuatStokAsync();
        _lokasi.SelectionChanged += (_, _) => { _cariBarang.Tag = null; _stok.ItemsSource = null; _stokRows.Clear(); };
        _barangGrid.Height = 125;
        _pasienGrid.Height = 95;

        var form = Ui.FormColumns([
            ("No.Nota :", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { _nota, Ui.Btn("Nomor otomatis", async (_, _) => await NomorAsync()) } }),
            ("Tgl.Piutang :", _tanggal), ("Jatuh Tempo :", _tempo), ("Pembeli :", new StackPanel { Spacing = 3, Children = { Ui.Bar(_cariPasien, Ui.Btn("Cari Pasien", async (_, _) => await CariPasienAsync()), Ui.Btn("Pilih Pasien", (_, _) => PilihPasien())), _pasienGrid, _pasienTerpilih } }),
            ("Petugas :", _petugas), ("Lokasi :", _lokasi), ("Jenis Jual :", _jenis), ("Catatan :", _catatan),
        ], 2);
        var itemInput = Ui.FormColumns([
            ("Barang :", new StackPanel { Spacing = 3, Children = { Ui.Bar(_cariBarang, Ui.Btn("Cari Barang", async (_, _) => await CariBarangAsync()), Ui.Btn("Pilih Barang", async (_, _) => await MuatStokAsync())), _barangGrid } }),
            ("Batch / Stok :", _stok), ("Jumlah :", _jumlah), ("Harga + / - :", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { _tambahHarga, _kurangHarga } }),
            ("Diskon (%) :", _diskon), ("Aturan :", _aturan),
        ], 2);
        var entry = Ui.Panel(new StackPanel { Spacing = 4, Children = { form, Ui.Section("Pilih Barang"), itemInput, Ui.Bar(Ui.Btn("Tambah ke Daftar", async (_, _) => await TambahAsync()), Ui.Btn("Hapus Baris", (_, _) => { if (_items.SelectedItem is PiutangObatLine l) _lines.Remove(l); Hitung(); }), Ui.Btn("Kosongkan", (_, _) => Kosongkan())) } }, new Thickness(8, 5));
        var footer = new StackPanel { Spacing = 5, Children = {
            Ui.FormColumns([("PPN Obat (%) :", _ppn), ("Ongkir :", _ongkir), ("Uang Muka :", _uangMuka)], 3),
            Ui.Bar(_summary, Ui.Btn("Simpan Piutang", async (_, _) => await SimpanAsync())),
        } };
        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(entry, Dock.Top); body.Children.Add(entry); DockPanel.SetDock(footer, Dock.Bottom); body.Children.Add(footer); body.Children.Add(_items);
        _daftarNota.Height = 240;
        _daftarNota.SelectionChanged += async (_, _) => await MuatRincianAsync();
        _cariNota.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await CariNotaAsync(); };
        var daftar = new DockPanel();
        var filter = Ui.Bar(_cariNota, _periode, Ui.Btn("Tampilkan", async (_, _) => await CariNotaAsync()),
            Ui.Btn("Cetak PDF", async (_, _) => await CetakDaftarAsync()),
            Ui.Btn("Cetak Nota", async (_, _) => await CetakNotaAsync()),
            Ui.Btn("Batalkan Nota", async (_, _) => await BatalkanNotaAsync(),
                AppSession.CurrentUser?.HasPermission("piutang_obat") == true),
            Ui.Btn("Bayar Piutang", async (_, _) => await BayarNotaAsync(),
                AppSession.CurrentUser?.HasPermission(SimrsGramedika.Data.PiutangPasienService.Izin) == true));
        DockPanel.SetDock(filter, Dock.Top); daftar.Children.Add(filter);
        var rincian = new TabControl { Items = { new TabItem { Header = "Barang", Content = _rincianNota } } };
        if (AppSession.CurrentUser?.HasPermission(SimrsGramedika.Data.PiutangPasienService.Izin) == true)
        {
            var riwayat = new DockPanel();
            var aksi = Ui.Bar(Ui.Btn("Batalkan Cicilan Terpilih", async (_, _) => await BatalkanCicilanAsync()));
            DockPanel.SetDock(aksi, Dock.Bottom); riwayat.Children.Add(aksi); riwayat.Children.Add(_cicilanNota);
            rincian.Items.Add(new TabItem { Header = "Riwayat Cicilan", Content = riwayat });
        }
        DockPanel.SetDock(_daftarNota, Dock.Top); daftar.Children.Add(_daftarNota); daftar.Children.Add(rincian);
        Build("Piutang Obat & BHP", new TabControl { Items = {
            new TabItem { Header = "Input Piutang", Content = body },
            new TabItem { Header = "Daftar Piutang", Content = daftar }
        } }, "Simpan piutang atau cari nota tersimpan dan lihat rincian barangnya.");
    }

    private void BuildColumns()
    {
        DataGridTextColumn Col(string title, string path, bool edit = false, double width = 0) => new() { Header = title, Binding = new Binding(path) { Mode = edit ? BindingMode.TwoWay : BindingMode.OneWay, StringFormat = path is nameof(PiutangObatLine.Subtotal) or nameof(PiutangObatLine.BesarDiskon) or nameof(PiutangObatLine.Total) ? "N0" : null }, IsReadOnly = !edit, Width = width > 0 ? new DataGridLength(width) : DataGridLength.Auto };
        _items.Columns.Add(Col("Kode", nameof(PiutangObatLine.Kode)));
        _items.Columns.Add(Col("Nama Barang", nameof(PiutangObatLine.Nama)));
        _items.Columns.Add(Col("Satuan", nameof(PiutangObatLine.Satuan)));
        _items.Columns.Add(Col("Jumlah", nameof(PiutangObatLine.Jumlah), true, 75));
        _items.Columns.Add(Col("Harga", nameof(PiutangObatLine.HargaJual), false, 90));
        _items.Columns.Add(Col("+", nameof(PiutangObatLine.Tambah), true, 65));
        _items.Columns.Add(Col("-", nameof(PiutangObatLine.Kurang), true, 65));
        _items.Columns.Add(Col("Subtotal", nameof(PiutangObatLine.Subtotal)));
        _items.Columns.Add(Col("Diskon %", nameof(PiutangObatLine.DiskonPersen), true, 75));
        _items.Columns.Add(Col("Nilai Diskon", nameof(PiutangObatLine.BesarDiskon)));
        _items.Columns.Add(Col("Total", nameof(PiutangObatLine.Total)));
        _items.Columns.Add(Col("Batch", nameof(PiutangObatLine.Batch)));
        _items.Columns.Add(Col("Faktur", nameof(PiutangObatLine.Faktur)));
        _items.Columns.Add(Col("Aturan Pakai", nameof(PiutangObatLine.Aturan), true, 160));
    }

    public override async Task ReloadAsync() => await RunAsync(async () =>
    {
        var refs = await _repo.ReferensiAsync(); _petugas.SetItems(refs.Petugas); _lokasi.SetItems(refs.Lokasi);
        _petugas.Kode = AppSession.CurrentUser?.KodeLegacy ?? "";
        var config = await ConfigPpnAsync(); _ppn.Text = config ? "11" : "0";
        _nota.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value);
        Hitung();
    });

    private async Task CariNotaAsync() => await RunAsync(CariNotaCoreAsync);

    private async Task CariNotaCoreAsync()
    {
        _rincianNota.ItemsSource = null;
        _cicilanNota.ItemsSource = null;
        var dari = _periode.From; var sampai = _periode.To;
        var rows = await _repo.CariNotaAsync(dari, sampai, _cariNota.Text);
        _notaDitampilkan = rows;
        _keteranganCetak = $"Periode {dari:dd/MM/yyyy} s.d. {sampai:dd/MM/yyyy} (maksimal 500 nota)";
        Ui.FillRows(_daftarNota, rows.Select(r => new GridRow([
            r.S("nota_piutang"), Ui.Fmt(r, new Col("tgl_piutang", "")), r.S("no_rkm_medis"), r.S("nm_pasien"),
            r.S("petugas"), r.S("lokasi"), Ui.Fmt(r, new Col("tgltempo", "")), Ui.Money(r.D("uangmuka")), Ui.Money(r.D("sisa_terkini"))], r)));
        Ui.Info(StatusText, $"{rows.Count:N0} nota ditampilkan (maksimal 500); pilih nota untuk melihat rincian.");
    }

    private async Task CetakDaftarAsync() => await RunAsync(async () =>
    {
        var total = _notaDitampilkan.Sum(r => r.D("sisa_terkini"));
        var path = ReportPdf.GeneratePdf("Daftar Piutang Obat & BHP", _keteranganCetak, KolomCetak,
            _notaDitampilkan, [$"Total sisa piutang: Rp {Ui.Money(total)}"], await KopInstansi.MuatAsync(_settings));
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
    }, "PDF daftar piutang dibuat.");

    private async Task CetakNotaAsync()
    {
        if (Ui.Selected<Row>(_daftarNota) is not { } selected)
        { Ui.Err(StatusText, "Pilih nota piutang terlebih dahulu."); return; }
        await RunAsync(async () =>
        {
            var nomor = selected.S("nota_piutang");
            var header = await _repo.HeaderNotaAsync(nomor)
                ?? throw new InvalidOperationException("Nota tidak ditemukan. Muat ulang daftar.");
            var barang = await _repo.RincianNotaAsync(nomor);
            var keterangan = $"Nota {nomor} | Tanggal {Ui.Fmt(header, new Col("tgl_piutang", ""))} | Jatuh tempo {Ui.Fmt(header, new Col("tgltempo", ""))}\n" +
                             $"Pasien: {header.S("no_rkm_medis")} - {header.S("nm_pasien")} | Petugas: {header.S("petugas")}";
            var total = barang.Sum(r => r.D("total"));
            string Rupiah(double nilai) => $"Rp {Ui.Money(nilai)}";
            var path = ReportPdf.GeneratePdf("Nota Piutang Obat & BHP", keterangan, KolomNota, barang,
                [$"Barang: {Rupiah(total)}", $"PPN: {Rupiah(header.D("ppn"))}",
                 $"Ongkir: {Rupiah(header.D("ongkir"))}", $"Uang muka: {Rupiah(header.D("uangmuka"))}",
                 $"Piutang awal: {Rupiah(header.D("sisapiutang"))}"], await KopInstansi.MuatAsync(_settings));
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }, "PDF nota piutang dibuat.");
    }

    private async Task BayarNotaAsync()
    {
        if (Ui.Selected<Row>(_daftarNota) is not { } nota) { Ui.Err(StatusText, "Pilih nota piutang terlebih dahulu."); return; }
        if (AppSession.CurrentUser is not { } user || !user.HasPermission(SimrsGramedika.Data.PiutangPasienService.Izin))
        { Ui.Err(StatusText, "Akun tidak memiliki hak Bayar Piutang."); return; }
        if (TopLevel.GetTopLevel(this) is not Window owner) { Ui.Err(StatusText, "Jendela pembayaran tidak tersedia."); return; }
        var sisa = decimal.Round((decimal)nota.D("sisa_terkini"), 4, MidpointRounding.AwayFromZero);
        if (sisa <= 0) { Ui.Err(StatusText, "Nota ini sudah lunas."); return; }
        var dialog = new BayarPiutangObatWindow(user, nota.S("nota_piutang"), sisa);
        if (await dialog.ShowDialog<bool>(owner))
            await RunAsync(async () =>
            {
                try { await CariNotaCoreAsync(); }
                catch (Exception ex) { throw new InvalidOperationException("Pembayaran sudah tercatat, tetapi daftar gagal dimuat ulang. Gunakan Tampilkan.", ex); }
            }, "Pembayaran piutang obat tercatat; pilih nota untuk melihat riwayat terbaru.");
    }

    private async Task BatalkanCicilanAsync()
    {
        if (Ui.Selected<Row>(_daftarNota) is not { } nota || Ui.Selected<SimrsGramedika.Data.CicilanPiutang>(_cicilanNota) is not { } cicilan)
        { Ui.Err(StatusText, "Pilih nota dan cicilan yang akan dibatalkan."); return; }
        if (AppSession.CurrentUser is not { } user || !user.HasPermission(SimrsGramedika.Data.PiutangPasienService.Izin))
        { Ui.Err(StatusText, "Akun tidak memiliki hak Bayar Piutang."); return; }
        var nomor = nota.S("nota_piutang");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Cicilan", $"Batalkan cicilan {cicilan.Tanggal:dd/MM/yyyy} pada nota {nomor} sebesar {cicilan.Total.ToString("#,0.####", Ui.Id)}? Saldo akan dikembalikan dan jurnal dibalik.")) return;
        await RunAsync(async () =>
        {
            await new BayarPiutangObatService(_settings, user).BatalkanAsync(nomor, cicilan);
            try { await CariNotaCoreAsync(); }
            catch (Exception ex) { throw new InvalidOperationException("Cicilan sudah dibatalkan, tetapi daftar gagal dimuat ulang. Gunakan Tampilkan.", ex); }
        }, "Cicilan dibatalkan; pilih nota untuk melihat saldo dan riwayat terbaru.");
    }

    private async Task BatalkanNotaAsync()
    {
        if (Ui.Selected<Row>(_daftarNota) is not { } selected || AppSession.CurrentUser is not { } user)
        { Ui.Err(StatusText, "Pilih nota piutang yang akan dibatalkan."); return; }
        var nomor = selected.S("nota_piutang");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Nota Piutang",
                $"Batalkan nota {nomor}? Stok akan dikembalikan dan jurnal dibalik. Cicilan harus dibatalkan terlebih dahulu.")) return;
        await RunAsync(async () =>
        {
            await _repo.BatalkanNotaAsync(nomor, user);
            await CariNotaCoreAsync();
        }, "Nota piutang dibatalkan; stok dikembalikan dan jurnal dibalik.");
    }

    private async Task MuatRincianAsync()
    {
        _rincianNota.ItemsSource = null;
        _cicilanNota.ItemsSource = null;
        if (Ui.Selected<Row>(_daftarNota) is not { } nota) return;
        await RunAsync(async () =>
        {
            var rows = await _repo.RincianNotaAsync(nota.S("nota_piutang"));
            if (Ui.Selected<Row>(_daftarNota) != nota) return;
            Ui.FillRows(_rincianNota, rows.Select(r => new GridRow([
                r.S("kode_brng"), r.S("nama_brng"), r.S("satuan"), r.S("no_batch"), r.S("no_faktur"),
                Ui.Money(r.D("h_jual")), r.D("jumlah").ToString("N2", Ui.Id), Ui.Money(r.D("subtotal")),
                r.D("dis").ToString("N2", Ui.Id), Ui.Money(r.D("bsr_dis")), Ui.Money(r.D("total")), r.S("aturan_pakai")], r)));
            if (AppSession.CurrentUser is { } user && user.HasPermission(SimrsGramedika.Data.PiutangPasienService.Izin))
            {
                var cicilan = await new SimrsGramedika.Data.PiutangPasienService(_settings, user).RiwayatAsync(nota.S("nota_piutang"));
                if (Ui.Selected<Row>(_daftarNota) != nota) return;
                Ui.FillRows(_cicilanNota, cicilan.Select(c => new GridRow([
                    c.Tanggal.ToString("dd/MM/yyyy"), c.NamaRekeningBayar, c.RekeningPiutang, Ui.Money((double)c.Cicilan),
                    Ui.Money((double)c.Diskon), Ui.Money((double)c.TidakTerbayar), c.Catatan], c)));
            }
        });
    }

    private async Task<bool> ConfigPpnAsync()
    {
        await using var db = await Db.OpenAsync(_settings);
        return (await db.StrAsync("SELECT tampilkan_ppnobat_ralan FROM set_nota LIMIT 1")) == "Yes";
    }

    private async Task NomorAsync() => await RunAsync(async () => _nota.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value));
    private async Task CariPasienAsync() => await RunAsync(async () =>
    {
        _pasien = (await _repo.CariPasienAsync(_cariPasien.Text)).Select(p => new PiutangPasien(p.NoRm, p.Nama)).ToList();
        Ui.FillRows(_pasienGrid, _pasien.Select(p => new GridRow([p.NoRm, p.Nama], p)));
        Ui.Info(StatusText, $"{_pasien.Count} pasien ditemukan; pilih barisnya.");
    });
    private void PilihPasien()
    {
        if (Ui.Selected<PiutangPasien>(_pasienGrid) is not { } p) return;
        _noRm = p.NoRm; _namaPasien = p.Nama; _pasienTerpilih.Text = $"{p.NoRm} - {p.Nama}"; _pasienGrid.ItemsSource = null;
    }
    private async Task CariBarangAsync() => await RunAsync(async () =>
    {
        _cariBarang.Tag = null;
        _barang = await _repo.CariBarangAsync(_cariBarang.Text, _jenis.SelectedItem?.ToString() ?? "Jual Bebas");
        Ui.FillRows(_barangGrid, _barang.Select(b => new GridRow([b.Kode, b.Nama, b.Satuan, Ui.Money(b.HargaJual)], b)));
        _stok.ItemsSource = null; _stokRows.Clear();
        Ui.Info(StatusText, $"{_barang.Count} barang ditemukan; pilih barang untuk memuat stok lokasi.");
    });
    private async Task MuatStokAsync()
    {
        var barang = Ui.Selected<PiutangBarang>(_barangGrid); if (barang is null) return;
        await RunAsync(async () =>
        {
            if (_lokasi.Kode.Length == 0) throw new InvalidOperationException("Pilih lokasi sebelum memilih barang.");
            _stokRows = await _repo.StokAsync(barang.Kode, _lokasi.Kode, _jenis.SelectedItem?.ToString() ?? "Jual Bebas");
            _stok.ItemsSource = _stokRows.Select(s => $"{(s.Batch.Length > 0 ? $"Batch {s.Batch} / Faktur {s.Faktur} / " : "")}Stok {s.Stok:N2}{(s.Kadaluarsa.Length > 0 ? $" / ED {s.Kadaluarsa}" : "")}").ToList();
            _stok.SelectedIndex = _stokRows.Count > 0 ? 0 : -1;
            _cariBarang.Tag = barang;
            if (_stokRows.Count == 0) throw new InvalidOperationException($"Stok {barang.Nama} tidak tersedia di lokasi terpilih.");
        });
    }
    private async Task TambahAsync() => await RunAsync(async () =>
    {
        if (_cariBarang.Tag is not PiutangBarang b) throw new InvalidOperationException("Pilih barang dari hasil pencarian terlebih dahulu.");
        if (_stok.SelectedIndex < 0 || _stok.SelectedIndex >= _stokRows.Count) throw new InvalidOperationException("Pilih batch/stok yang tersedia.");
        var stock = _stokRows[_stok.SelectedIndex];
        _lines.Add(new PiutangObatLine { Kode = b.Kode, Nama = b.Nama, KodeSatuan = b.KodeSat, Satuan = b.Satuan,
            HargaJual = stock.HargaJual, HargaBeli = stock.HargaBeli, Stok = stock.Stok, Batch = stock.Batch, Faktur = stock.Faktur,
            Jumlah = Ui.ParseNumber(_jumlah.Text), Tambah = Ui.ParseNumber(_tambahHarga.Text), Kurang = Ui.ParseNumber(_kurangHarga.Text),
            DiskonPersen = Ui.ParseNumber(_diskon.Text), Aturan = _aturan.Text ?? "" });
        _jumlah.Text = "1"; _tambahHarga.Text = "0"; _kurangHarga.Text = "0"; _diskon.Text = "0"; _aturan.Text = ""; Hitung();
    });
    private (double Items, double Ppn, double Tagihan, double Sisa) Total()
    {
        var items = _lines.Sum(x => x.Total); var ppn = items * Ui.ParseNumber(_ppn.Text) / 100;
        var tagihan = items + ppn + Ui.ParseNumber(_ongkir.Text); return (items, ppn, tagihan, tagihan - Ui.ParseNumber(_uangMuka.Text));
    }
    private void Hitung()
    {
        try { var t = Total(); _summary.Text = $"Grand Total: {Ui.Money(t.Items)}    PPN: {Ui.Money(t.Ppn)}    Tagihan + PPN + Ongkir: {Ui.Money(t.Tagihan)}    Sisa Piutang: {Ui.Money(t.Sisa)}"; }
        catch { _summary.Text = "Masukkan nilai PPN, ongkir, dan uang muka yang valid."; }
    }
    private async Task SimpanAsync() => await RunAsync(async () =>
    {
        var h = new PiutangHeader(_nota.Text ?? "", _tanggal.Value, _tempo.Value, _petugas.Kode, _noRm, _namaPasien,
            _catatan.Text ?? "", _jenis.SelectedItem?.ToString() ?? "Jual Bebas", _lokasi.Kode, _lokasi.Nama,
            Ui.ParseNumber(_ppn.Text), Ui.ParseNumber(_ongkir.Text), Ui.ParseNumber(_uangMuka.Text));
        await _repo.SimpanAsync(h, _lines.ToList(), AppSession.CurrentUser?.KodeLegacy ?? "-");
        _lines.Clear(); _nota.Text = await _repo.NomorBerikutnyaAsync(_tanggal.Value); _uangMuka.Text = "0"; _ongkir.Text = "0"; Hitung();
    }, "Piutang obat/BHP berhasil disimpan.");
    private void Kosongkan() { _lines.Clear(); _ongkir.Text = "0"; _uangMuka.Text = "0"; _cariBarang.Tag = null; Hitung(); }
}

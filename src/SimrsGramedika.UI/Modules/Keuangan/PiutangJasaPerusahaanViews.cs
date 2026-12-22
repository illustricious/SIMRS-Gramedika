using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Keuangan;

/// <summary>Menu K, Piutang Jasa Perusahaan: tagihan jasa ke instansi dengan rincian kategori, PPN/PPh, dan jurnal.</summary>
public sealed class PiutangJasaPerusahaanView : PageView
{
    private readonly PiutangJasaPerusahaanRepository _repo = new(DatabaseSettings.Load());
    private readonly CalendarDatePicker _tanggal = new() { SelectedDate = DateTime.Today };
    private readonly CalendarDatePicker _tempo = new() { SelectedDate = DateTime.Today.AddMonths(1) };
    private readonly TextBlock _nomor = Ui.L("");
    private readonly LookupBox _petugas = new() { PlaceholderText = "Petugas", MinWidth = 220 };
    private readonly LookupBox _perusahaan = new() { PlaceholderText = "Instansi/perusahaan", MinWidth = 240 };
    private readonly TextBox _keterangan = Ui.Text("Keterangan", 100);
    private readonly LookupBox _kategori = new() { PlaceholderText = "Kategori", MinWidth = 220 };
    private readonly TextBox _jumlah = Ui.Number(1);
    private readonly TextBox _harga = Ui.Number();
    private readonly TextBox _diskon = Ui.Number();
    private readonly TextBox _manajemen = Ui.Number();
    private readonly TextBox _dpp = Ui.Number();
    private readonly TextBox _ppn = Ui.Number(12);
    private readonly TextBox _pph = Ui.Number(2);
    private readonly TextBlock _total = Ui.L("");
    private readonly List<(string Kode, string Nama, PiutangJasaBaris Baris)> _baris = [];
    private readonly DataGrid _rincian = Ui.Grid(
        new("nama", "Kategori"), new("jml", "Jumlah"), new("harga", "Harga", Money: true), new("subtotal", "Subtotal", Money: true),
        new("diskon", "Diskon %"), new("besar_diskon", "Diskon", Money: true), new("total", "Total", Money: true));
    private readonly CalendarDatePicker _dari = new() { SelectedDate = DateTime.Today.AddMonths(-1) };
    private readonly CalendarDatePicker _sampai = new() { SelectedDate = DateTime.Today };
    private readonly TextBox _cari = Ui.Text("Cari piutang", 50);
    private readonly CheckBox _belumLunas = new() { Content = "Belum lunas saja" };
    private readonly DataGrid _daftar = Ui.Grid(
        new("no_piutang", "No. Piutang"), new("tgl_piutang", "Tanggal"), new("jatuh_tempo", "Jatuh Tempo"), new("nama_perusahaan", "Perusahaan"),
        new("keterangan", "Keterangan"), new("grand_total", "Subtotal", Money: true), new("ppn", "PPN", Money: true), new("pph", "PPh", Money: true),
        new("totalpiutang", "Total", Money: true), new("sisapiutang", "Sisa", Money: true), new("status", "Status"));
    private readonly Control _form;
    private bool _busy;

    public PiutangJasaPerusahaanView()
    {
        _tanggal.SelectedDateChanged += async (_, _) => await JalankanAsync(TampilNomorAsync);
        foreach (var t in new[] { _manajemen, _dpp, _ppn, _pph }) t.TextChanged += (_, _) => Ringkas();
        _form = new StackPanel
        {
            Children =
            {
                Ui.Bar(Ui.L("Tanggal"), _tanggal, Ui.L("No. Piutang"), _nomor, Ui.L("Jatuh Tempo"), _tempo, Ui.L("Petugas"), _petugas),
                Ui.Bar(Ui.L("Instansi"), _perusahaan, Ui.L("Keterangan"), _keterangan),
                Ui.Bar(Ui.L("Kategori"), _kategori, Ui.L("Jumlah"), _jumlah, Ui.L("Harga"), _harga, Ui.L("Diskon %"), _diskon,
                    Ui.Btn("Tambah Baris", (_, _) => Aman(TambahBaris)), Ui.Btn("Hapus Baris", (_, _) => Aman(HapusBaris))),
            },
        };
        var bawah = new StackPanel
        {
            Children =
            {
                Ui.Bar(Ui.L("Jasa Manajemen %"), _manajemen, Ui.L("DPP Lain"), _dpp, Ui.L("PPN %"), _ppn, Ui.L("PPh %"), _pph),
                Ui.Bar(_total, Ui.Btn("Simpan Piutang", async (_, _) => await JalankanAsync(SimpanAsync))),
                Ui.Bar(Ui.L("Daftar"), _dari, _sampai, _cari, _belumLunas, Ui.Btn("Tampilkan", async (_, _) => await JalankanAsync(MuatAsync)),
                    Ui.Btn("Hapus Piutang", async (_, _) => await JalankanAsync(HapusPiutangAsync))),
            },
        };
        var tabel = new Grid { RowDefinitions = new RowDefinitions("*,*"), RowSpacing = 6 };
        Grid.SetRow(_rincian, 0); Grid.SetRow(_daftar, 1);
        tabel.Children.Add(_rincian); tabel.Children.Add(_daftar);
        var body = new DockPanel();
        DockPanel.SetDock(_form, Dock.Top);
        DockPanel.SetDock(bawah, Dock.Bottom);
        body.Children.Add(_form); body.Children.Add(bawah); body.Children.Add(tabel);
        Build("Piutang Jasa Perusahaan", body,
            "Tambah baris kategori, atur jasa manajemen/DPP/PPN/PPh, lalu simpan. Total mengikuti Khanza: subtotal + manajemen + DPP + PPN + PPh. Jurnal: debit piutang, kredit pendapatan piutang.");
    }

    public override async Task ReloadAsync()
    {
        if (_busy) return;
        await JalankanAsync(async () =>
        {
            var petugas = await _repo.PetugasAsync();
            _petugas.SetItems(petugas);
            _perusahaan.SetItems(await _repo.PerusahaanAsync());
            _kategori.SetItems(await _repo.KategoriAsync());
            var saya = AppSession.CurrentUser?.UserId;
            if (saya is not null && petugas.Any(p => p.Kode == saya)) _petugas.Text = $"{saya} - {petugas.First(p => p.Kode == saya).Nama}";
            await TampilNomorAsync();
            await MuatAsync();
            Ringkas();
        });
    }

    private AuthenticatedUser Pengguna => AppSession.CurrentUser ?? throw new InvalidOperationException("Masuk terlebih dahulu.");
    private async Task HapusPiutangAsync()
    {
        var user = AppSession.CurrentUser ?? throw new InvalidOperationException("Masuk terlebih dahulu.");
        if (Ui.Selected<Row>(_daftar) is not { } r) throw new InvalidOperationException("Pilih piutang di daftar.");
        var no = r.S("no_piutang");
        if (!await Dialogs.ConfirmAsync(this, "Hapus Piutang", $"Hapus piutang {no} senilai {Ui.Money(r.D("totalpiutang"))}? Jurnal akan dibalik.")) return;
        await _repo.HapusAsync(user, no);
        await MuatAsync();
        await TampilNomorAsync();
        Ui.Ok(StatusText, $"Piutang {no} dihapus.");
    }

    private async Task TampilNomorAsync() => _nomor.Text = await _repo.NomorBerikutnyaAsync(_tanggal.SelectedDate ?? DateTime.Today);

    private async Task MuatAsync() =>
        Ui.Fill(_daftar, await _repo.DaftarAsync(Pengguna, _dari.SelectedDate ?? DateTime.Today.AddMonths(-1), _sampai.SelectedDate ?? DateTime.Today, _cari.Text, _belumLunas.IsChecked == true));

    private void Aman(Action aksi)
    {
        try { aksi(); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { Ui.Err(StatusText, ex.Message); }
    }

    private void TambahBaris()
    {
        if (string.IsNullOrWhiteSpace(_kategori.Kode)) throw new ArgumentException("Pilih kategori.");
        if (_baris.Any(b => b.Kode == _kategori.Kode)) throw new ArgumentException("Kategori sudah ada pada rincian.");
        var jml = Ui.ParseNumber(_jumlah.Text);
        if (jml <= 0) throw new ArgumentException("Jumlah harus lebih dari nol.");
        _baris.Add((_kategori.Kode, _kategori.Text ?? _kategori.Kode, new PiutangJasaBaris(_kategori.Kode, jml, Ui.ParseNumber(_harga.Text), Ui.ParseNumber(_diskon.Text))));
        _harga.Text = "0"; _diskon.Text = "0"; _jumlah.Text = "1";
        Ringkas();
    }

    private void HapusBaris()
    {
        if (Ui.Selected<Row>(_rincian) is not { } row) throw new InvalidOperationException("Pilih baris yang akan dihapus.");
        _baris.RemoveAll(b => b.Kode == row.S("kode"));
        Ringkas();
    }

    private (double Man, double Dpp, double Ppn, double Pph) Param() =>
        (Ui.ParseNumber(_manajemen.Text), Ui.ParseNumber(_dpp.Text), Ui.ParseNumber(_ppn.Text), Ui.ParseNumber(_pph.Text));

    private void Ringkas()
    {
        var p = Param();
        var h = PiutangJasaPerusahaanRepository.Hitung(_baris.Select(b => b.Baris), p.Man, p.Dpp, p.Ppn, p.Pph);
        Ui.Fill(_rincian, h.Baris.Select((x, i) => new Row(new Dictionary<string, object?>
        {
            ["kode"] = x.Baris.KodeKategori, ["nama"] = _baris[i].Nama, ["jml"] = x.Baris.Jumlah, ["harga"] = x.Baris.Harga,
            ["subtotal"] = x.Subtotal, ["diskon"] = x.Baris.PersenDiskon, ["besar_diskon"] = x.BesarDiskon, ["total"] = x.Total,
        })));
        _total.Text = $"Subtotal {Ui.Money(h.Grand)} · Manajemen {Ui.Money(h.Manajemen)} · PPN {Ui.Money(h.Ppn)} · PPh {Ui.Money(h.Pph)} · Total tagihan {Ui.Money(h.TotalTagihan)}";
    }

    private async Task SimpanAsync()
    {
        var p = Param();
        var nomor = await _repo.SimpanAsync(Pengguna, _tanggal.SelectedDate ?? DateTime.Today, _tempo.SelectedDate ?? DateTime.Today, _petugas.Kode,
            _perusahaan.Kode, _keterangan.Text ?? "", _baris.Select(b => b.Baris).ToList(), p.Man, p.Dpp, p.Ppn, p.Pph);
        _baris.Clear(); _keterangan.Text = ""; _manajemen.Text = "0"; _dpp.Text = "0"; _ppn.Text = "12"; _pph.Text = "2";
        Ringkas();
        await TampilNomorAsync();
        await MuatAsync();
        Ui.Ok(StatusText, $"Piutang {nomor} tersimpan.");
    }

    private async Task JalankanAsync(Func<Task> aksi)
    {
        if (_busy) return;
        _busy = true; _form.IsEnabled = false;
        try { await RunAsync(aksi); }
        finally { _form.IsEnabled = true; _busy = false; }
    }
}

/// <summary>Menu K, Bayar Piutang Jasa Perusahaan: terima cicilan dengan jurnal, dan batalkan cicilan.</summary>
public sealed class BayarPiutangJasaPerusahaanView : PageView
{
    private readonly PiutangJasaPerusahaanRepository _repo = new(DatabaseSettings.Load());
    private readonly TextBox _cariPiutang = Ui.Text("Cari piutang", 50);
    private readonly DataGrid _piutang = Ui.Grid(
        new("no_piutang", "No. Piutang"), new("tgl_piutang", "Tanggal"), new("jatuh_tempo", "Jatuh Tempo"), new("nama_perusahaan", "Perusahaan"),
        new("totalpiutang", "Total", Money: true), new("sisapiutang", "Sisa", Money: true));
    private readonly TextBlock _terpilih = Ui.L("Belum ada piutang dipilih");
    private readonly CalendarDatePicker _tanggal = new() { SelectedDate = DateTime.Today };
    private readonly ComboBox _akun = new() { MinWidth = 200 };
    private readonly TextBox _cicilan = Ui.Number();
    private readonly TextBox _keterangan = Ui.Text("Keterangan", 100);
    private readonly CalendarDatePicker _dari = new() { SelectedDate = DateTime.Today.AddMonths(-1) };
    private readonly CalendarDatePicker _sampai = new() { SelectedDate = DateTime.Today };
    private readonly TextBox _cariBayar = Ui.Text("Cari pembayaran", 50);
    private readonly DataGrid _riwayat = Ui.Grid(
        new("tgl_bayar", "Tgl. Bayar"), new("no_piutang", "No. Piutang"), new("nama_perusahaan", "Perusahaan"), new("besar_cicilan", "Cicilan", Money: true),
        new("nama_bayar", "Akun Bayar"), new("keterangan", "Keterangan"));
    private readonly Control _form;
    private bool _busy;

    public BayarPiutangJasaPerusahaanView()
    {
        _piutang.SelectionChanged += (_, _) => Pilih();
        _form = new StackPanel
        {
            Children =
            {
                Ui.Bar(_cariPiutang, Ui.Btn("Muat Piutang", async (_, _) => await JalankanAsync(MuatPiutangAsync))),
                Ui.Bar(_terpilih),
                Ui.Bar(Ui.L("Tgl. Bayar"), _tanggal, Ui.L("Akun Bayar"), _akun, Ui.L("Cicilan"), _cicilan, Ui.L("Keterangan"), _keterangan,
                    Ui.Btn("Bayar", async (_, _) => await JalankanAsync(BayarAsync))),
                Ui.Bar(Ui.L("Riwayat"), _dari, _sampai, _cariBayar, Ui.Btn("Tampilkan", async (_, _) => await JalankanAsync(MuatRiwayatAsync)),
                    Ui.Btn("Batalkan Pembayaran", async (_, _) => await JalankanAsync(BatalAsync))),
            },
        };
        var tabel = new Grid { RowDefinitions = new RowDefinitions("*,*"), RowSpacing = 6 };
        Grid.SetRow(_piutang, 0); Grid.SetRow(_riwayat, 1);
        tabel.Children.Add(_piutang); tabel.Children.Add(_riwayat);
        var body = new DockPanel();
        DockPanel.SetDock(_form, Dock.Top);
        body.Children.Add(_form); body.Children.Add(tabel);
        Build("Bayar Piutang Jasa Perusahaan", body, "Pilih piutang, isi cicilan dan akun bayar, lalu Bayar. Jurnal: debit akun bayar, kredit piutang jasa perusahaan.");
    }

    public override async Task ReloadAsync()
    {
        if (_busy) return;
        await JalankanAsync(async () =>
        {
            _akun.ItemsSource = await _repo.AkunBayarAsync();
            await MuatPiutangAsync();
            await MuatRiwayatAsync();
        });
    }

    private AuthenticatedUser Pengguna => AppSession.CurrentUser ?? throw new InvalidOperationException("Masuk terlebih dahulu.");

    private async Task MuatPiutangAsync() =>
        Ui.Fill(_piutang, await _repo.DaftarAsync(Pengguna, new DateTime(2000, 1, 1), DateTime.Today.AddYears(10), _cariPiutang.Text, true));

    private async Task MuatRiwayatAsync() =>
        Ui.Fill(_riwayat, await _repo.DaftarBayarAsync(Pengguna, _dari.SelectedDate ?? DateTime.Today.AddMonths(-1), _sampai.SelectedDate ?? DateTime.Today, _cariBayar.Text));

    private void Pilih()
    {
        if (Ui.Selected<Row>(_piutang) is not { } row) return;
        _terpilih.Text = $"Piutang {row.S("no_piutang")} · {row.S("nama_perusahaan")} · sisa {Ui.Money(row.D("sisapiutang"))}";
        _cicilan.Text = row.D("sisapiutang").ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task BayarAsync()
    {
        var row = Ui.Selected<Row>(_piutang) ?? throw new InvalidOperationException("Pilih piutang yang dibayar.");
        if (_akun.SelectedItem is not string akun) throw new ArgumentException("Pilih akun bayar.");
        var cicilan = Ui.ParseNumber(_cicilan.Text);
        if (!await Dialogs.ConfirmAsync(this, "Terima pembayaran", $"Catat pembayaran {Ui.Money(cicilan)} untuk piutang {row.S("no_piutang")} ke akun {akun}?")) return;
        await _repo.BayarAsync(Pengguna, _tanggal.SelectedDate ?? DateTime.Today, row.S("no_piutang"), cicilan, _keterangan.Text ?? "", akun);
        _keterangan.Text = ""; _cicilan.Text = "0"; _terpilih.Text = "Belum ada piutang dipilih";
        await MuatPiutangAsync();
        await MuatRiwayatAsync();
        Ui.Ok(StatusText, "Pembayaran tersimpan.");
    }

    private async Task BatalAsync()
    {
        var row = Ui.Selected<Row>(_riwayat) ?? throw new InvalidOperationException("Pilih pembayaran yang akan dibatalkan.");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan pembayaran", $"Batalkan cicilan {Ui.Money(row.D("besar_cicilan"))} piutang {row.S("no_piutang")}?")) return;
        await _repo.BatalBayarAsync(Pengguna, new BayarPiutangJasaBaris(row.Dt("tgl_bayar") ?? throw new InvalidOperationException("Tanggal bayar tidak valid."),
            row.S("kode_perusahaan"), row.S("no_piutang"), row.S("kd_rek"), row.S("nama_bayar"), row.D("besar_cicilan")));
        await MuatPiutangAsync();
        await MuatRiwayatAsync();
        Ui.Ok(StatusText, "Pembayaran dibatalkan dan jurnal dibalik.");
    }

    private async Task JalankanAsync(Func<Task> aksi)
    {
        if (_busy) return;
        _busy = true; _form.IsEnabled = false;
        try { await RunAsync(aksi); }
        finally { _form.IsEnabled = true; _busy = false; }
    }
}

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Kasir;

internal sealed class ReturObatWindow : FormDialog
{
    private readonly AuthenticatedUser _user;
    private readonly string _noRawat;
    private readonly string _noRm;
    private readonly bool _ranap;
    private readonly RencanaBatalNota? _nota;
    private readonly ComboBox _obat = new() { MinWidth = 420 };
    private readonly TextBox _jumlah = new() { Width = 110, Text = "1" };
    private readonly ListBox _draf = new() { MinHeight = 100, MaxHeight = 180 };
    private readonly TextBlock _info = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly List<ReturObatRanapItem> _tersedia = [];
    private readonly List<ReturObatRanapInput> _isi = [];

    public ReturObatWindow(AuthenticatedUser user, string noRawat, string noRm, string pasien, bool ranap, RencanaBatalNota? nota = null)
        : base(ranap ? "Retur Obat Rawat Inap" : "Retur Obat Rawat Jalan", 720)
    {
        _user = user;
        _noRawat = noRawat;
        _noRm = noRm;
        _ranap = ranap;
        _nota = nota;
        var tambah = Ui.Btn("Tambah", (_, _) => Tambah());
        var hapus = Ui.Btn("Hapus dari draf", (_, _) => Hapus());
        SetBody(new StackPanel { Spacing = 10, Children =
        {
            Ui.Hint($"{pasien} · No. Rawat {noRawat}. Retur dinilai sebesar HPP, stok dikembalikan ke lokasi asal, dan mengurangi tagihan saat pelunasan."),
            Ui.Bar(Ui.L("Obat yang diberikan:"), _obat),
            Ui.Bar(Ui.L("Jumlah retur:"), _jumlah, tambah),
            _draf,
            Ui.Bar(hapus),
            _info
        }});
        Loaded += async (_, _) => await MuatAsync();
    }

    private async Task MuatAsync()
    {
        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            _tersedia.Clear();
            _tersedia.AddRange(await new KasirRepository(db).DaftarObatBisaDireturAsync(_noRawat, _ranap));
            _obat.ItemsSource = _tersedia.Select(x =>
                $"{x.NamaBarang} · sisa {x.Sisa.ToString("0.####", Ui.Id)} {x.Satuan} · HPP Rp {Ui.Money((double)x.HargaBeli)} · {x.KodeBangsal}").ToList();
            _obat.SelectedIndex = _tersedia.Count > 0 ? 0 : -1;
            _info.Text = _tersedia.Count == 0 ? "Tidak ada obat rawat inap yang masih dapat diretur." : "Pilih obat dan jumlah, lalu tambahkan ke draf.";
        }
        catch (Exception ex) { ErrorText.Text = ex.Message; }
    }

    private void Tambah()
    {
        if (_obat.SelectedIndex < 0) throw new InvalidOperationException("Pilih obat yang akan diretur.");
        if (!decimal.TryParse(_jumlah.Text?.Trim(), NumberStyles.Number, CultureInfo.GetCultureInfo("id-ID"), out var jumlah)
            || jumlah <= 0 || jumlah != decimal.Round(jumlah, 4))
            throw new ArgumentException("Jumlah harus positif dan maksimal empat desimal.");
        var barang = _tersedia[_obat.SelectedIndex];
        var sudahDalamDraf = _isi.Where(x => x.Barang.KodeBarang == barang.KodeBarang
            && x.Barang.NoBatch == barang.NoBatch && x.Barang.NoFaktur == barang.NoFaktur
            && x.Barang.KodeBangsal == barang.KodeBangsal).Sum(x => x.Jumlah);
        if (sudahDalamDraf + jumlah > barang.Sisa)
            throw new InvalidOperationException($"Jumlah melebihi sisa {barang.Sisa.ToString("0.####", Ui.Id)} {barang.Satuan}.");
        _isi.Add(new(barang, jumlah));
        _draf.ItemsSource = _isi.Select(x =>
            $"{x.Barang.NamaBarang} · {x.Jumlah.ToString("0.####", Ui.Id)} {x.Barang.Satuan} · HPP Rp {Ui.Money((double)x.Barang.HargaBeli)} · {x.Barang.KodeBangsal}").ToList();
        _info.Text = $"Total nilai HPP retur: Rp {Ui.Money((double)_isi.Sum(x => x.Jumlah * x.Barang.HargaBeli))}.";
        ErrorText.Text = "";
    }

    private void Hapus()
    {
        if (_draf.SelectedIndex < 0) return;
        _isi.RemoveAt(_draf.SelectedIndex);
        _draf.ItemsSource = _isi.Select(x =>
            $"{x.Barang.NamaBarang} · {x.Jumlah.ToString("0.####", Ui.Id)} {x.Barang.Satuan} · HPP Rp {Ui.Money((double)x.Barang.HargaBeli)} · {x.Barang.KodeBangsal}").ToList();
        _info.Text = $"Total nilai HPP retur: Rp {Ui.Money((double)_isi.Sum(x => x.Jumlah * x.Barang.HargaBeli))}.";
    }

    protected override async Task OnSaveAsync()
    {
        if (_isi.Count == 0) throw new InvalidOperationException("Tambahkan obat yang akan diretur.");
        var pesan = $"Simpan retur {_isi.Count} baris dengan nilai HPP Rp {Ui.Money((double)_isi.Sum(x => x.Jumlah * x.Barang.HargaBeli))}? Stok akan bertambah dan tagihan berkurang.";
        if (_nota is { } nota)
            pesan += $" Nota {nota.NoNota} dibatalkan dan jurnal dibalik. Selesaikan uang Rp {Ui.Money((double)nota.Tunai)} yang sudah diterima dengan pasien, lalu lunasi ulang tagihan.";
        if (!await Dialogs.ConfirmAsync(this, "Simpan Retur Obat", pesan))
            throw new OperationCanceledException("Penyimpanan dibatalkan.");
        using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
        var repo = new KasirRepository(db);
        var nomor = await repo.NomorReturObatBerikutnyaAsync(_noRawat);
        if (_nota is null)
            await repo.SimpanReturObatAsync(_noRawat, _noRm, nomor, DateTime.Today, _isi, _ranap, _user);
        else
            await repo.KoreksiNotaDanReturObatAsync(_nota, nomor, DateTime.Today, _isi, _user);
    }
}



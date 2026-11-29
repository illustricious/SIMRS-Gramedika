using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Kasir;

internal sealed class BatalkanReturObatWindow : FormDialog
{
    private readonly AuthenticatedUser _user;
    private readonly string _noRawat;
    private readonly bool _ranap;
    private readonly ListBox _dokumen = new() { MinHeight = 120, MaxHeight = 240 };
    private readonly TextBlock _info = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly List<ReturObatDokumen> _daftar = [];

    public BatalkanReturObatWindow(AuthenticatedUser user, string noRawat, bool ranap)
        : base("Batalkan Retur Obat", 660)
    {
        _user = user;
        _noRawat = noRawat;
        _ranap = ranap;
        SetBody(new StackPanel { Spacing = 10, Children =
        {
            Ui.Hint($"No. Rawat {noRawat}. Dokumen hanya bisa dibatalkan sebelum tagihan disimpan dan bila stok yang diretur masih tersedia."),
            _dokumen,
            _info
        }});
        Loaded += async (_, _) => await MuatAsync();
    }

    private async Task MuatAsync()
    {
        try
        {
            using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
            _daftar.Clear();
            _daftar.AddRange(await new KasirRepository(db).DaftarReturObatKunjunganAsync(_noRawat));
            _dokumen.ItemsSource = _daftar.Select(x =>
                $"{x.Nomor} · {x.Tanggal:dd/MM/yyyy} · {x.Baris} baris · HPP Rp {Ui.Money((double)x.Nilai)} · {x.Lokasi}").ToList();
            _dokumen.SelectedIndex = _daftar.Count > 0 ? 0 : -1;
            _info.Text = _daftar.Count == 0 ? "Belum ada dokumen retur obat yang bisa dibatalkan." : "Pembatalan mengurangi stok kembali dan menandai riwayat stok sebagai Hapus.";
        }
        catch (Exception ex) { ErrorText.Text = ex.Message; }
    }

    protected override async Task OnSaveAsync()
    {
        if (_dokumen.SelectedIndex < 0 || _dokumen.SelectedIndex >= _daftar.Count)
            throw new InvalidOperationException("Pilih dokumen retur yang akan dibatalkan.");
        var retur = _daftar[_dokumen.SelectedIndex];
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Retur Obat",
                $"Batalkan {retur.Nomor} senilai HPP Rp {Ui.Money((double)retur.Nilai)}? Stok akan dikurangi kembali."))
            throw new OperationCanceledException("Pembatalan dibatalkan.");
        using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
        await new KasirRepository(db).BatalkanReturObatAsync(_noRawat, retur.Nomor, _ranap, _user);
    }
}

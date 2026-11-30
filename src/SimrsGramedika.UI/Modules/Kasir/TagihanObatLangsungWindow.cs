using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Kasir;

internal sealed class TagihanObatLangsungWindow : GramedikaWindow
{
    private readonly string _noRawat;
    private readonly AuthenticatedUser _user;
    private readonly TextBox _besar = new() { Width = 180, PlaceholderText = "Nominal rupiah" };
    private readonly TextBlock _status = Ui.Status();
    private readonly StackPanel _isi;
    private bool _busy;

    public TagihanObatLangsungWindow(AuthenticatedUser user, string noRawat, string pasien)
    {
        _user = user;
        _noRawat = noRawat;
        Title = "Tagihan Obat & BHP Langsung";
        Width = 560;
        Height = 245;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _isi = new StackPanel { Margin = new Thickness(16), Spacing = 10, Children =
        {
            Ui.Title(Title),
            Ui.Hint($"{pasien} · No. Rawat {noRawat}. Nominal masuk ke tagihan kunjungan dan jurnal saat pelunasan."),
            Ui.Bar(Ui.L("Besar tagihan (Rp):"), _besar),
            Ui.Bar(Ui.Btn("Simpan", async (_, _) => await JalankanAsync(SimpanAsync)),
                Ui.Btn("Hapus Tagihan", async (_, _) => { _besar.Text = "0"; await JalankanAsync(SimpanAsync); }),
                Ui.Btn("Tutup", (_, _) => Close())),
            _status,
        }};
        Content = _isi;
        Closing += (_, e) => e.Cancel = _busy;
        Loaded += async (_, _) => await JalankanAsync(MuatAsync);
    }

    private async Task MuatAsync()
    {
        using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
        var besar = await new KasirRepository(db).MuatTagihanObatLangsungAsync(_noRawat);
        _besar.Text = besar.ToString("#,0.####", Ui.Id);
        Ui.Info(_status, besar > 0 ? $"Tagihan saat ini Rp {_besar.Text}." : "Belum ada tagihan obat langsung.");
    }

    private async Task SimpanAsync()
    {
        if (!decimal.TryParse(_besar.Text?.Trim(), NumberStyles.Number, CultureInfo.GetCultureInfo("id-ID"), out var besar))
            throw new ArgumentException("Nominal harus angka. Desimal memakai koma.");
        if (!await Dialogs.ConfirmAsync(this, "Simpan Tagihan Obat Langsung", $"Simpan tagihan sebesar Rp {besar.ToString("#,0.####", Ui.Id)}?")) return;
        using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
        await new KasirRepository(db).SimpanTagihanObatLangsungAsync(_noRawat, besar, _user);
        Ui.Ok(_status, besar == 0 ? "Tagihan obat langsung dihapus." : "Tagihan obat langsung disimpan.");
    }

    private async Task JalankanAsync(Func<Task> aksi)
    {
        if (_busy) return;
        _busy = true;
        _isi.IsEnabled = false;
        try { await aksi(); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { Ui.Err(_status, ex.Message); }
        catch (Exception) { Ui.Err(_status, "Tagihan obat langsung gagal diproses. Periksa koneksi lalu coba lagi."); }
        finally { _isi.IsEnabled = true; _busy = false; }
    }
}

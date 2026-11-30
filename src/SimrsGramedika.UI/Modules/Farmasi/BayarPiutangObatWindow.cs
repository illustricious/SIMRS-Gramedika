using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Farmasi;

internal sealed class BayarPiutangObatWindow : GramedikaWindow
{
    private readonly BayarPiutangObatService _service;
    private readonly PiutangPasienService _akunService;
    private readonly string _nota;
    private readonly decimal _sisa;
    private readonly ComboBox _akun = new() { MinWidth = 220, PlaceholderText = "Pilih akun bayar" };
    private readonly TextBox _cicilan = Ui.Number(), _diskon = Ui.Number(), _tidak = Ui.Number(), _catatan = Ui.Text("Keterangan pembayaran", 100);
    private readonly TextBlock _status = Ui.Status();
    private readonly Grid _layout;
    private bool _busy;

    public BayarPiutangObatWindow(AuthenticatedUser user, string nota, decimal sisa)
    {
        _nota = nota; _sisa = sisa;
        var settings = DatabaseSettings.Load(); _service = new(settings, user); _akunService = new(settings, user);
        Title = "Bayar Piutang Obat"; Width = 620; Height = 420; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _layout = new Grid { Margin = new Thickness(14), RowSpacing = 8, RowDefinitions = new("Auto,Auto,Auto,Auto,Auto,Auto,Auto,Auto") };
        Control[] isi = [Ui.Title(Title), Ui.L($"Nota {nota} — sisa {sisa.ToString("#,0.####", Ui.Id)}"),
            Ui.Form(("Akun bayar :", _akun), ("Cicilan :", _cicilan), ("Diskon :", _diskon),
                ("Tidak terbayar :", _tidak), ("Keterangan :", _catatan)),
            Ui.Bar(Ui.Btn("Isi sisa", (_, _) => IsiSisa()), Ui.Btn("Catat Pembayaran", async (_, _) => await BayarAsync()),
                Ui.Btn("Tutup", (_, _) => Close(false))), _status];
        for (var i = 0; i < isi.Length; i++) { Grid.SetRow(isi[i], i); _layout.Children.Add(isi[i]); }
        Content = _layout; Closing += (_, e) => e.Cancel = _busy;
        Loaded += async (_, _) => await JalankanAsync(async () => _akun.ItemsSource = await _akunService.AkunBayarAsync());
    }

    private static decimal Baca(TextBox kotak, string nama) => string.IsNullOrWhiteSpace(kotak.Text) ? 0 :
        decimal.TryParse(kotak.Text.Trim(), NumberStyles.Number, Ui.Id, out var n) ? n : throw new ArgumentException($"{nama} harus berupa angka.");
    private void IsiSisa()
    {
        try { _cicilan.Text = Math.Max(0, _sisa - Baca(_diskon, "Diskon") - Baca(_tidak, "Tidak terbayar")).ToString("0.####", Ui.Id); }
        catch (ArgumentException ex) { Ui.Err(_status, ex.Message); }
    }
    private async Task BayarAsync() => await JalankanAsync(async () =>
    {
        var akun = _akun.SelectedItem as string ?? throw new ArgumentException("Pilih akun bayar.");
        var cicilan = Baca(_cicilan, "Cicilan"); var diskon = Baca(_diskon, "Diskon"); var tidak = Baca(_tidak, "Tidak terbayar");
        if (!await Dialogs.ConfirmAsync(this, "Bayar Piutang Obat", $"Nota {_nota}: cicilan {cicilan.ToString("#,0.####", Ui.Id)}, diskon {diskon.ToString("#,0.####", Ui.Id)}, tidak terbayar {tidak.ToString("#,0.####", Ui.Id)}. Catat melalui {akun}?")) return;
        await _service.BayarAsync(_nota, _sisa, akun, cicilan, diskon, tidak, _catatan.Text ?? "");
        _busy = false; Close(true);
    });
    private async Task JalankanAsync(Func<Task> action)
    {
        if (_busy) return; _busy = true; _layout.IsEnabled = false;
        try { await action(); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { Ui.Err(_status, ex.Message); }
        catch (Exception) { Ui.Err(_status, "Pembayaran gagal diproses. Periksa koneksi dan muat ulang."); }
        finally { _layout.IsEnabled = true; _busy = false; }
    }
}

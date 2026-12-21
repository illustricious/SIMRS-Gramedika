using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Kasir;

/// <summary>Ubah Lama Inap (billing Ranap Khanza): waktu masuk, waktu keluar dan lama tiap kamar sebelum tagihan disimpan.</summary>
internal sealed class UbahLamaInapWindow : GramedikaWindow
{
    private sealed record Isian(KamarInapUbah Asal, TextBox TglMasuk, TextBox JamMasuk, TextBox TglKeluar, TextBox JamKeluar, TextBox Lama);

    private readonly AuthenticatedUser _user;
    private readonly string _noRawat;
    private readonly StackPanel _baris = new() { Spacing = 4 };
    private readonly List<Isian> _isian = [];
    private readonly TextBlock _status = Ui.Status();
    private readonly Grid _layout;
    private bool _busy;

    public UbahLamaInapWindow(AuthenticatedUser user, string noRawat, string pasien)
    {
        _user = user;
        _noRawat = noRawat;
        Title = "Ubah Lama Inap";
        Width = 980;
        Height = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _layout = new Grid { Margin = new Thickness(14), RowSpacing = 6, RowDefinitions = new("Auto,Auto,Auto,*,Auto,Auto") };
        Control[] isi =
        [
            Ui.Title(Title),
            Ui.Hint($"{pasien} · No. Rawat {noRawat}"),
            Ui.Hint("Tanggal yyyy-MM-dd, jam HH:mm:ss, lama dalam hari (desimal memakai koma). Kosongkan keluar bila pasien masih di kamar. Biaya kamar = lama × tarif kamar."),
            new ScrollViewer { Content = _baris },
            Ui.Bar(Ui.Btn("Simpan", async (_, _) => await JalankanAsync(SimpanAsync)), Ui.Btn("Tutup", (_, _) => Close())),
            _status,
        ];
        for (var i = 0; i < isi.Length; i++) { Grid.SetRow(isi[i], i); _layout.Children.Add(isi[i]); }
        Content = _layout;
        Closing += (_, args) => args.Cancel = _busy;
        Loaded += async (_, _) => await JalankanAsync(MuatAsync);
    }

    private static string Angka(decimal nilai) => nilai.ToString("0.####", Ui.Id);
    private static TextBox Kotak(string teks, double lebar) => new() { Text = teks, Width = lebar };

    private async Task MuatAsync()
    {
        using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
        var rows = await new KasirRepository(db).DaftarKamarInapUbahAsync(_noRawat);
        _baris.Children.Clear();
        _isian.Clear();
        foreach (var r in rows)
        {
            var isian = new Isian(r,
                Kotak(r.TglMasuk.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), 110), Kotak(r.JamMasuk.ToString(@"hh\:mm\:ss"), 80),
                Kotak(r.TglKeluar?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", 110), Kotak(r.JamKeluar?.ToString(@"hh\:mm\:ss") ?? "", 80),
                Kotak(Angka(r.Lama), 80));
            _isian.Add(isian);
            _baris.Children.Add(Ui.Bar(new TextBlock { Text = $"{r.KdKamar} {r.Bangsal}", Width = 220, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center },
                isian.TglMasuk, isian.JamMasuk, isian.TglKeluar, isian.JamKeluar, isian.Lama,
                new TextBlock { Text = $"tarif {r.Tarif:#,0.##}", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }));
        }
        Ui.Info(_status, rows.Count == 0 ? "Pasien belum memiliki data kamar inap." : $"{rows.Count} kamar.");
    }

    private static DateTime Tanggal(string teks, string nama) =>
        DateTime.TryParseExact(teks.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
            ? t : throw new ArgumentException($"{nama} harus berformat yyyy-MM-dd.");

    private static TimeSpan Jam(string teks, string nama) =>
        TimeSpan.TryParseExact(teks.Trim(), @"hh\:mm\:ss", CultureInfo.InvariantCulture, out var t)
            ? t : throw new ArgumentException($"{nama} harus berformat HH:mm:ss.");

    private async Task SimpanAsync()
    {
        if (_isian.Count == 0) throw new ArgumentException("Tidak ada data kamar yang diubah.");
        var hasil = new List<UbahKamarInap>();
        foreach (var i in _isian)
        {
            var kamar = i.Asal.KdKamar;
            if (!decimal.TryParse(i.Lama.Text?.Trim(), NumberStyles.Number, Ui.Id, out var lama))
                throw new ArgumentException($"Lama inap kamar {kamar} harus angka.");
            var kosongKeluar = string.IsNullOrWhiteSpace(i.TglKeluar.Text) && string.IsNullOrWhiteSpace(i.JamKeluar.Text);
            hasil.Add(new UbahKamarInap(kamar, i.Asal.TglMasuk, i.Asal.JamMasuk,
                Tanggal(i.TglMasuk.Text ?? "", $"Tanggal masuk {kamar}"), Jam(i.JamMasuk.Text ?? "", $"Jam masuk {kamar}"),
                kosongKeluar ? null : Tanggal(i.TglKeluar.Text ?? "", $"Tanggal keluar {kamar}"),
                kosongKeluar ? null : Jam(i.JamKeluar.Text ?? "", $"Jam keluar {kamar}"), lama));
        }
        if (!await Dialogs.ConfirmAsync(this, Title!, $"Simpan perubahan {hasil.Count} kamar? Biaya kamar dihitung ulang dari lama × tarif.")) return;
        using var db = SimrsGramedikaDbContextFactory.Create(DatabaseSettings.Load());
        await new KasirRepository(db).UbahLamaInapAsync(_noRawat, hasil, _user);
        await MuatAsync();
        Ui.Info(_status, "Perubahan tersimpan. Muat ulang tagihan di Kasir untuk melihat biaya kamar baru.");
    }

    private async Task JalankanAsync(Func<Task> aksi)
    {
        if (_busy) return;
        _busy = true;
        _layout.IsEnabled = false;
        try { await aksi(); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { Ui.Err(_status, ex.Message); }
        catch (Exception) { Ui.Err(_status, "Lama inap gagal diproses. Periksa koneksi lalu coba lagi."); }
        finally { _layout.IsEnabled = true; _busy = false; }
    }
}

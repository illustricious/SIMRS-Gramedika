using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.UI;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.Tests;

/// <summary>
/// Membuka setiap tile Menu Utama lewat jalur klik aslinya, sebagai Admin Utama, pada skema Khanza kosong, lalu mencatat
/// layar yang tidak terbuka, melempar pengecualian, atau menampilkan pesan merah. Tombol baca (Cari/Tampilkan) dan tiap
/// tab ikut ditekan. Dijalankan lewat
/// tools\klik-headless.ps1 -SemuaLayar (tidak ikut tes biasa).
/// </summary>
[Collection("DatabaseSettingsStore")]
public class SemuaLayarTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SIMRS_DB_NAME") != "simrs_klik")
                Skip = "Dijalankan lewat tools\\klik-headless.ps1 -SemuaLayar.";
        }
    }

    [FixtureFact]
    public void SemuaTile_TerbukaTanpaError()
    {
        var hasil = new List<(string Menu, string Key, string Label, string Status, string Pesan)>();
        Exception? gagal = null;
        var thread = new Thread(() =>
        {
            try { Jalankan(hasil); }
            catch (Exception e) { gagal = e; }
        });
        if (OperatingSystem.IsWindows()) thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(gagal);

        var folder = Environment.GetEnvironmentVariable("ZZ_SHOTS") ?? Path.GetTempPath();
        Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder, "semua-layar.tsv"),
            hasil.Select(h => string.Join('\t', h.Menu, h.Key, h.Label, h.Status, h.Pesan)).Prepend("Menu\tKey\tLabel\tStatus\tPesan"));

        var rusak = hasil.Where(h => h.Status is "PENGECUALIAN" or "PESAN_MERAH" or "DIAM").ToList();
        Assert.True(rusak.Count == 0, $"{rusak.Count} dari {hasil.Count} tile bermasalah:\n" +
            string.Join('\n', rusak.Select(h => $"{h.Menu}\t{h.Key}\t{h.Status}\t{h.Pesan}")));
    }

    private static void Jalankan(List<(string, string, string, string, string)> hasil)
    {
        AppBuilder.Configure<App>().UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .SetupWithoutStarting();

        var pengecualian = new List<string>();
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            pengecualian.Add(e.Exception.GetType().Name + ": " + e.Exception.Message);
            e.Handled = true;
        };

        var jendela = new MainWindow(new AuthenticatedUser { IsAdminUtama = true }) { Width = 1400, Height = 900 };
        jendela.Show();
        var host = jendela.FindControl<ContentControl>("PageHost")!;
        var klik = typeof(MainWindow).GetMethod("OnLegacyTileClick", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var sudah = new HashSet<string>();
        var menu = -1;
        foreach (var tiles in LegacyMenuCatalog.Tiles)
        {
            var huruf = ((char)('A' + ++menu)).ToString();
            foreach (var (key, label) in tiles)
            {
                if (!sudah.Add(key)) continue;
                pengecualian.Clear();
                host.Content = null;
                try { klik.Invoke(jendela, [key, label]); }
                catch (TargetInvocationException e) { pengecualian.Add(e.InnerException!.Message); }
                Tunggu(jendela, host);
                var merahSemua = new List<string>(Merah(jendela));
                TekanTombolBaca(jendela, host, merahSemua);

                var dialog = jendela.OwnedWindows.ToList();
                var merah = merahSemua.Concat(Merah(jendela)).Distinct().ToList();
                var belum = dialog.Any(d => (d.Content as TextBlock)?.Text?.Contains("belum diimplementasikan") == true);

                var (status, pesan) =
                    pengecualian.Count > 0 ? ("PENGECUALIAN", string.Join(" | ", pengecualian).ReplaceLineEndings(" "))
                    : merah.Count > 0 && merah.All(m => ButuhSetelan.Any(m.Contains)) ? ("BUTUH_SETELAN", string.Join(" | ", merah))
                    : merah.Count > 0 ? ("PESAN_MERAH", string.Join(" | ", merah))
                    : belum ? ("BELUM_ADA", "")
                    : dialog.Count > 0 ? ("DIALOG", string.Join(" | ", dialog.Select(d => d.Title)))
                    : host.Content is null ? ("DIAM", "klik tidak membuka apa pun")
                    : ("OK", host.Content.GetType().Name);
                hasil.Add((huruf, key, label.ReplaceLineEndings(" "), status, pesan));
                foreach (var d in dialog) d.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }
        jendela.Close();
    }

    /// <summary>Pesan yang wajar pada database kosong: pengaturan atau tabel tambahan belum disiapkan.</summary>
    private static readonly string[] ButuhSetelan =
    [
        "set_urut_no_rkm_medis", "Kredensial BPJS belum lengkap", "Setelan database Duta Parking belum lengkap", "Kredensial Kemenkes belum lengkap", "Pengaturan Jual Bebas belum lengkap",
        "zis_keterangan_kepemilikan_rumah_penerima_dankes", // docs/audit/menu_t_kepemilikan_rumah.sql
    ];

    /// <summary>Tombol yang hanya membaca; tombol simpan, hapus, cetak dan sejenisnya tidak pernah ditekan.</summary>
    private static readonly HashSet<string> TombolBaca = new(StringComparer.OrdinalIgnoreCase)
        { "Cari", "Tampilkan", "Semua", "Refresh", "Muat Ulang" };

    private static IEnumerable<string> Merah(Window jendela) =>
        new[] { (Visual)jendela }.Concat(jendela.OwnedWindows).SelectMany(v => v.GetVisualDescendants())
            .OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text) &&
                t.Foreground is ISolidColorBrush { Color: var c } && (c == Color.Parse("#DC2626") || c == Colors.Red))
            .Select(t => t.Text!.ReplaceLineEndings(" "));

    /// <summary>Menekan tombol baca di setiap tab layar, supaya query yang baru jalan saat diminta ikut teruji.</summary>
    private static void TekanTombolBaca(Window jendela, ContentControl host, List<string> merah)
    {
        var tab = host.GetVisualDescendants().OfType<TabControl>().FirstOrDefault();
        for (var i = 0; i < Math.Max(tab?.ItemCount ?? 1, 1); i++)
        {
            if (tab is not null) { tab.SelectedIndex = i; Tunggu(jendela, host); merah.AddRange(Merah(jendela)); }
            foreach (var tombol in host.GetVisualDescendants().OfType<Button>()
                         .Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled && b.Content is string t && TombolBaca.Contains(t)).ToList())
            {
                tombol.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Tunggu(jendela, host);
                merah.AddRange(Merah(jendela));
            }
        }
    }

    /// <summary>Memompa dispatcher sampai teks di layar tidak berubah selama 250 ms (paling lama 10 detik).</summary>
    private static void Tunggu(Window jendela, ContentControl host)
    {
        var jam = System.Diagnostics.Stopwatch.StartNew();
        var sejak = 0L;
        var lalu = "";
        while (jam.ElapsedMilliseconds < 10_000)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(15);
            var kini = jendela.OwnedWindows.Count + "|" + (host.Content?.GetHashCode() ?? 0) + "|" +
                string.Join('~', host.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
            if (kini != lalu) { lalu = kini; sejak = jam.ElapsedMilliseconds; }
            else if (jam.ElapsedMilliseconds - sejak >= 250 && !kini.Contains("Memuat")) return;
        }
    }
}

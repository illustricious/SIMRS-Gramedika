using SimrsGramedika.Data;

namespace SimrsGramedika.UI.Modules.Antrian;

/// <summary>
/// Entry points for the native antrian display boards (replacement for the legacy webapps/
/// PHP pages). Each board opens in its own window so it can sit on a second monitor; opening
/// the same board again just brings the existing window forward.
/// </summary>
public static class AntrianBoards
{
    /// <summary>Menu entries in legacy order ("Antrian Unit/Poliklinik 2", Apotek, Laborat, Radiologi submenus flattened).</summary>
    public static IReadOnlyList<(string Menu, AntrianBoardKind Kind)> Items { get; } =
    [
        ("Antrian Unit/Poliklinik 2", AntrianBoardKind.JadwalPoli),
        ("Antrian Apotek — Apotek 2", AntrianBoardKind.Apotek2),
        ("Antrian Apotek — Apotek 2 Racikan", AntrianBoardKind.Apotek2Racikan),
        ("Antrian Apotek — Apotek 2 Non Racikan", AntrianBoardKind.Apotek2NonRacikan),
        ("Antrian Laborat — Laborat Patologi Klinis", AntrianBoardKind.LabPk),
        ("Antrian Laborat — Laborat Patologi Anatomi", AntrianBoardKind.LabPa),
        ("Antrian Laborat — Laborat Mikrobiologi & Bio Molekuler", AntrianBoardKind.LabMb),
        ("Antrian Radiologi", AntrianBoardKind.Radiologi),
    ];

    private static readonly Dictionary<string, AntrianBoardWindow> Open_ = new();
    private static readonly HashSet<TaskCompletionSource> Aktivitas = new();
    private static bool _menutupSesi;

    /// <summary>Dipanggil pada UI thread setelah login baru berhasil.</summary>
    public static void MulaiSesi() => _menutupSesi = false;

    /// <summary>Mencegah operasi baru saat logout, dan melacak operasi yang sudah berjalan.</summary>
    internal static IDisposable? MulaiAktivitas()
    {
        if (_menutupSesi) return null;
        var selesai = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Aktivitas.Add(selesai);
        return new AktivitasAntrean(selesai);
    }

    private sealed class AktivitasAntrean(TaskCompletionSource selesai) : IDisposable
    {
        public void Dispose()
        {
            if (Aktivitas.Remove(selesai)) selesai.TrySetResult();
        }
    }

    /// <summary>Nonaktifkan input, tunggu operasi yang sudah mulai, lalu tutup seluruh papan dan operator.</summary>
    public static Task TutupSemuaAsync() => TungguDanTutupAsync(Open_.Values.Cast<Avalonia.Controls.Window>()
        .Concat(new Avalonia.Controls.Window?[] { _unit, _loket, _loket2, _tiketLoket, _apotek }.OfType<Avalonia.Controls.Window>()));

    internal static async Task TungguDanTutupAsync(IEnumerable<Avalonia.Controls.Window> windows)
    {
        _menutupSesi = true;
        var jendela = windows.Distinct().ToArray();
        foreach (var window in jendela) window.IsEnabled = false;
        await Task.WhenAll(Aktivitas.Select(x => x.Task).ToArray());
        foreach (var window in jendela) window.Close();
    }


    public static void Open(AntrianBoardKind kind) => Show($"{kind}", () => new AntrianBoardWindow(kind));

    public static void OpenPoliDokter(string kdPoli, string kdDokter)
        => Show($"{AntrianBoardKind.PoliDokter}:{kdPoli}:{kdDokter}",
                () => new AntrianBoardWindow(AntrianBoardKind.PoliDokter, kdPoli, kdDokter));

    private static AntreanUnitWindow? _unit;
    public static void OpenUnit()
    {
        if (_menutupSesi) return;
        if (_unit is not null) { _unit.Activate(); return; }
        _unit = new AntreanUnitWindow();
        _unit.Closed += (_, _) => _unit = null;
        _unit.Show();
    }

    private static AntrianLoketWindow? _loket;
    private static AntrianLoketWindow? _apotek;
    private static AntrianLoket2Window? _loket2;
    private static TiketLoketWindow? _tiketLoket;

    public static void OpenApotek()
    {
        if (_menutupSesi) return;
        if (_apotek is not null) { _apotek.Activate(); return; }
        _apotek = new AntrianLoketWindow(apotek: true);
        _apotek.Closed += (_, _) => _apotek = null;
        _apotek.Show();
    }

    public static void OpenTiketLoket()
    {
        if (_menutupSesi) return;
        if (_tiketLoket is not null) { _tiketLoket.Activate(); return; }
        _tiketLoket = new TiketLoketWindow();
        _tiketLoket.Closed += (_, _) => _tiketLoket = null;
        _tiketLoket.Show();
    }

    public static void OpenLoket2()
    {
        if (_menutupSesi) return;
        if (_loket2 is not null) { _loket2.Activate(); return; }
        _loket2 = new AntrianLoket2Window();
        _loket2.Closed += (_, _) => _loket2 = null;
        _loket2.Show();
    }

    /// <summary>Native "Antrian Loket" (legacy antrianloket.jar): operator panel + display in one window.</summary>
    public static void OpenLoket()
    {
        if (_menutupSesi) return;
        if (_loket is not null)
        {
            _loket.Activate();
            return;
        }

        _loket = new AntrianLoketWindow();
        _loket.Closed += (_, _) => _loket = null;
        _loket.Show();
    }

    /// <summary>
    /// bell.wav (1) / bell2.wav (2) copied from webapps. Windows: SoundPlayer; Linux: paplay/aplay
    /// on a temp copy. Failures are swallowed.
    /// </summary>
    public static void PlayBell(int sound)
    {
        try
        {
            var name = sound == 2 ? "bell2.wav" : "bell.wav";
            using var asset = Avalonia.Platform.AssetLoader.Open(new Uri($"avares://SimrsGramedika.UI/Assets/{name}"));
            if (OperatingSystem.IsWindows())
            {
                var ms = new MemoryStream();
                asset.CopyTo(ms);
                ms.Position = 0;
                new System.Media.SoundPlayer(ms).Play();
                return;
            }

            var path = Path.Combine(Path.GetTempPath(), "simrs-gramedika-" + name);
            if (!File.Exists(path))
            {
                using var f = File.Create(path);
                asset.CopyTo(f);
            }
            foreach (var player in new[] { "paplay", "aplay" })
            {
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo(player) { UseShellExecute = false };
                    if (player == "aplay") psi.ArgumentList.Add("-q");
                    psi.ArgumentList.Add(path);
                    System.Diagnostics.Process.Start(psi)?.Dispose();
                    return;
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // player not installed — try the next one
                }
            }
        }
        catch
        {
            // A missing audio device must never break a board.
        }
    }

    private static void Show(string key, Func<AntrianBoardWindow> create)
    {
        if (_menutupSesi) return;
        if (Open_.TryGetValue(key, out var existing))
        {
            existing.Activate();
            return;
        }

        var window = create();
        Open_[key] = window;
        window.Closed += (_, _) => Open_.Remove(key);
        window.Show();
    }
}

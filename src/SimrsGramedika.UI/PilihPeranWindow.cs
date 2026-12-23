using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Setup;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI;

/// <summary>
/// Wizard pertama kali dipakai: pasang sebagai Client (isi koneksi ke server yang ada) atau Server
/// (siapkan MariaDB, database berstruktur Khanza, user aplikasi, dan Admin Utama).
/// </summary>
public sealed class PilihPeranWindow : GramedikaWindow
{
    private readonly ContentControl _isi = new();
    private readonly TextBlock _status = Ui.Status();
    private readonly TextBox _log = new() { IsReadOnly = true, AcceptsReturn = true, Height = 110, IsVisible = false, TextWrapping = TextWrapping.Wrap };
    private readonly CheckBox _pasang = new() { Content = "Pasang MariaDB di komputer ini (butuh internet dan hak Administrator)" };
    private readonly TextBox _port = Ui.Text("3306", 5);
    private readonly TextBox _adminUser = Ui.Text("mis. root", 64);
    private readonly TextBox _adminPass = new() { PasswordChar = '•', PlaceholderText = "password admin MariaDB", MinWidth = 160 };
    private readonly TextBox _db = Ui.Text("sik", 64);
    private readonly TextBox _appUser = Ui.Text("simrs", 64);
    private readonly TextBox _host = Ui.Text("kosong = hanya komputer ini, mis. 192.168.1.%", 60);
    private readonly TextBox _passUtama = new() { PasswordChar = '•', PlaceholderText = "kosong = dibuat acak", MinWidth = 160 };
    private bool _sibuk;

    /// <summary>Client: lanjut ke dialog koneksi.</summary>
    public bool PilihClient { get; private set; }

    /// <summary>Server selesai dipasang dan profil sudah disimpan.</summary>
    public bool ServerSiap { get; private set; }

    public PilihPeranWindow()
    {
        Title = "Pemasangan Awal - SIMRS Gramedika";
        Width = 660;
        Height = 620;
        MinWidth = 560;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://SimrsGramedika.UI/Assets/app.png"))); }
        catch { /* ikon hanya hiasan */ }
        Ui.Themed(this, BackgroundProperty, "ThemeBackgroundBrush");
        Closing += (_, e) => { if (_sibuk) { e.Cancel = true; Ui.Info(_status, "Tunggu sampai pemasangan selesai."); } };

        var root = new DockPanel { Margin = new Thickness(16) };
        var bawah = new StackPanel { Spacing = 6, Margin = new Thickness(0, 8, 0, 0), Children = { _log, _status } };
        DockPanel.SetDock(bawah, Dock.Bottom);
        root.Children.Add(bawah);
        root.Children.Add(new ScrollViewer { Content = _isi, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        Content = new ContentControl { Classes = { "biruTegas" }, Content = root };
        TampilPilihan();
    }

    private static Button Pilihan(string judul, string uraian, Action aksi)
    {
        var b = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(16),
            Content = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = judul, FontSize = 17, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = uraian, TextWrapping = TextWrapping.Wrap },
                },
            },
        };
        b.Click += (_, _) => aksi();
        return b;
    }

    private void TampilPilihan()
    {
        _status.Text = "";
        _log.IsVisible = false;
        _isi.Content = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                Ui.Title("Komputer ini dipakai sebagai apa?"),
                Pilihan("Client", "Komputer pemakai (pendaftaran, poli, kasir, dan lain-lain). Terhubung ke server yang sudah ada.",
                    () => { PilihClient = true; Close(); }),
                Pilihan("Server", "Komputer penyimpan data. Membuat database baru yang masih kosong dengan struktur SIMRS Khanza.", TampilServer),
            },
        };
    }

    private void TampilServer()
    {
        var bisaPasang = MariaDbInstaller.DeteksiOs() is JenisOs.Windows or JenisOs.Debian or JenisOs.Rpm;
        _pasang.IsVisible = bisaPasang;
        _pasang.IsChecked = false;
        _port.Text = "3306";
        _adminUser.Text = "root";
        _db.Text = "sik";
        _appUser.Text = "simrs";
        var akun = Ui.Form(("User admin MariaDB", _adminUser), ("Password admin", _adminPass));
        _pasang.IsCheckedChanged += (_, _) => akun.IsVisible = _pasang.IsChecked != true;

        var mulai = Ui.Btn("Mulai Pasang Server", async (_, _) => await PasangAsync());
        mulai.Classes.Add("accent");
        var kembali = Ui.Btn("Kembali", (_, _) => { if (!_sibuk) TampilPilihan(); });
        _isi.Content = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Ui.Title("Pasang sebagai Server"),
                Ui.Hint("Database yang sudah berisi tabel tidak akan ditimpa."),
                _pasang,
                Ui.Form(("Port", _port)),
                akun,
                Ui.Form(("Nama database baru", _db), ("User aplikasi baru", _appUser), ("Boleh diakses dari", _host), ("Password Admin Utama", _passUtama)),
                Ui.Hint("Akses jaringan juga butuh port dibuka di firewall (dan di Linux, bind-address MariaDB diubah). Keduanya belum diatur otomatis."),
                new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { mulai, kembali } },
            },
        };
    }

    private void Catat(string pesan)
    {
        _log.IsVisible = true;
        _log.Text += (_log.Text?.Length > 0 ? "\n" : "") + pesan;
        _log.CaretIndex = _log.Text!.Length;
    }

    private async Task PasangAsync()
    {
        if (_sibuk) return;
        if (!int.TryParse(_port.Text, out var port) || port is < 1 or > 65535) { Ui.Err(_status, "Port harus angka 1–65535."); return; }
        var pasang = _pasang.IsChecked == true;
        _sibuk = true;
        _isi.IsEnabled = false;
        _log.Text = "";
        Ui.Info(_status, "Memasang server, jangan tutup jendela ini ...");
        var lapor = new Progress<string>(Catat);
        try
        {
            var admin = new DatabaseSettings { Host = "127.0.0.1", Port = port, User = (_adminUser.Text ?? "").Trim(), Password = _adminPass.Text ?? "" };
            var host = (_host.Text ?? "").Trim();
            var opsi = new ServerSetupOptions((_db.Text ?? "").Trim(), (_appUser.Text ?? "").Trim(), host.Length == 0 ? "localhost" : host,
                AdminPassword: _passUtama.Text, NamaProfil: "Server");
            ServerSetupService.Validasi(opsi); // tolak isian salah sebelum memasang apa pun
            if (pasang)
            {
                var rencana = MariaDbInstaller.BuatRencana(MariaDbInstaller.DeteksiOs(), port: port);
                if ((await new ServerSetupService(rencana.Admin).PeriksaAsync()).Terhubung || await PortTerpakaiAsync(rencana.Admin.Port))
                    throw new ServerSetupException($"Port {rencana.Admin.Port} sudah dipakai, kemungkinan MariaDB/MySQL sudah terpasang. Hilangkan centang pemasangan lalu isi akun adminnya.");
                await Task.Run(() => MariaDbInstaller.PasangAsync(rencana, new ProsesNyata(), new UnduhHttp(), lapor));
                admin = rencana.Admin;
                // Simpan di isian supaya bisa diulang tanpa memasang lagi bila langkah berikutnya gagal.
                _pasang.IsChecked = false;
                _port.Text = admin.Port.ToString();
                _adminUser.Text = admin.User;
                _adminPass.Text = admin.Password;
            }
            var hasil = await Task.Run(() => new ServerSetupService(admin).PasangAsync(opsi, lapor));
            DatabaseSettingsStore.Save(hasil.Profil);
            ServerSiap = true;
            TampilSelesai(hasil, pasang ? admin : null);
        }
        catch (ServerSetupException ex) { Ui.Err(_status, ex.Message); }
        catch (Exception ex) { Ui.Err(_status, "Pemasangan gagal: " + ex.Message); }
        finally
        {
            _sibuk = false;
            _isi.IsEnabled = true;
        }
    }

    private static async Task<bool> PortTerpakaiAsync(int port)
    {
        using var c = new System.Net.Sockets.TcpClient();
        try { await c.ConnectAsync("127.0.0.1", port); return true; }
        catch (System.Net.Sockets.SocketException) { return false; }
    }

    private void TampilSelesai(ServerSetupResult h, DatabaseSettings? adminBaru)
    {
        _status.Text = "";
        var p = h.Profil;
        var teks = $"Login aplikasi (Admin Utama)\n  User: {h.AdminUtama}\n  Password: {h.AdminUtamaPassword}\n\n" +
                   $"Koneksi untuk komputer client\n  Host: alamat IP server ini\n  Port: {p.Port}\n  Database: {p.Database}\n  User: {p.User}\n  Password: {p.Password}";
        if (adminBaru is not null) teks += $"\n\nAdmin MariaDB\n  User: {adminBaru.User}\n  Password: {adminBaru.Password}";
        var lanjut = Ui.Btn("Sudah dicatat, lanjut ke login", (_, _) => Close());
        lanjut.Classes.Add("accent");
        _isi.Content = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Ui.Title("Server siap"),
                Ui.Hint($"{h.JumlahTabel} tabel dibuat. Catat data di bawah, hanya ditampilkan sekali."),
                new TextBox { Text = teks, IsReadOnly = true, AcceptsReturn = true },
                new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { lanjut } },
            },
        };
    }
}

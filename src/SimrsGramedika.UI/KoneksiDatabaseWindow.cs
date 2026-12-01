using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI;

/// <summary>
/// "Koneksi Database": saved server profiles (host, port, database, user, password,
/// farmasi options), connection test and database picker. Shown before the login
/// screen on first run, and from the login screen's ⚙ button any time after.
/// Replaces legacy setting/database.xml.
/// </summary>
public sealed class KoneksiDatabaseWindow : GramedikaWindow
{
    private readonly List<DatabaseSettings> _items;
    private readonly ComboBox _profiles = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox _name = Ui.Text("mis. Server Utama", 40);
    private readonly TextBox _host = Ui.Text("alamat IP / nama server", 100);
    private readonly TextBox _port = Ui.Text("3306", 5);
    private readonly TextBox _user = Ui.Text("user database", 64);
    private readonly TextBox _pass = new() { PasswordChar = '•', PlaceholderText = "password database", MinWidth = 160 };
    private readonly TextBox _db = Ui.Text("nama database, mis. sik", 64);
    private readonly ComboBox _dbList = new() { MinWidth = 150, IsVisible = false, PlaceholderText = "pilih database" };
    private readonly CheckBox _batch = new() { Content = "Aktifkan batch obat (stok dipotong per No.Batch/No.Faktur)" };
    private readonly CheckBox _parsial = new() { Content = "Aktifkan billing parsial rawat jalan" };
    private readonly CheckBox _mundur = new() { Content = "Izinkan tanggal mundur (bila mati, hanya Admin Utama yang memilih tanggal & jam)" };
    private readonly CheckBox _bulat = new() { Content = "Bulatkan harga obat ke atas per Rp100" };
    private readonly ComboBox _hpp = Ui.Choice(["dasar", "h_beli"]);
    private readonly TextBox _web = Ui.Text("http://host/webapps");
    private readonly ComboBox _urut = Ui.Choice(["dokter", "poli", "dokter + poli"]);
    private readonly ComboBox _base = Ui.Choice(["registrasi", "booking"]);
    private readonly CheckBox _kuota = new() { Content = "Batasi registrasi sesuai kuota jadwal dokter (kecuali Admin Utama)" };
    private readonly TextBlock _status = Ui.Status();
    private readonly Button _test, _save, _ambil;
    private readonly Button _impor;
    private int _index = -1;
    private bool _loading;

    /// <summary>True when the user saved; the saved profile is then the active one.</summary>
    public bool Saved { get; private set; }

    public KoneksiDatabaseWindow(bool firstRun = false)
    {
        Title = "Koneksi Database — SIMRS Gramedika";
        Width = 640;
        Height = 505;
        MinWidth = 540;
        MinHeight = 420;
        WindowStartupLocation = firstRun ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://SimrsGramedika.UI/Assets/app.png"))); }
        catch { /* icon is cosmetic */ }
        Ui.Themed(this, BackgroundProperty, "ThemeBackgroundBrush");

        var saved = DatabaseSettingsStore.LoadAll();
        _items = saved.Items.ToList();
        if (_items.Count == 0) _items.Add(DatabaseSettings.FromEnvironment().With(name: "Server Utama"));

        _test = Ui.Btn("Tes Koneksi", async (_, _) => await TestAsync());
        _ambil = Ui.Btn("Pilih Database", async (_, _) => await AmbilDaftarAsync());
        _impor = Ui.Btn("Impor database.xml", async (_, _) => await ImporAsync());
        _save = Ui.Btn("Simpan & Gunakan", async (_, _) => await SaveAsync());
        _save.Classes.Add("accent");
        var batal = Ui.Btn(firstRun ? "Keluar" : "Batal", (_, _) => Close());

        _profiles.SelectionChanged += (_, _) =>
        {
            var selected = _profiles.SelectedIndex;
            if (_loading || selected < 0 || selected == _index) return;
            if (!Commit(out var err))
            {
                Ui.Err(_status, err);
                Reselect(_index);
                return;
            }
            Load(selected);
        };
        _dbList.SelectionChanged += (_, _) => { if (_dbList.SelectedItem is string s) _db.Text = s; };
        _port.TextChanged += (_, _) => { if (_port.Text is { } t && t.Any(c => !char.IsDigit(c))) _port.Text = new string(t.Where(char.IsDigit).ToArray()); };

        var baru = Ui.Btn("Tambah", (_, _) => Tambah(DatabaseSettings.FromEnvironment().With(name: UniqueName("Server Baru"))));
        var dup = Ui.Btn("Duplikat", (_, _) => { if (Commit(out _)) Tambah(_items[_index].With(name: UniqueName(_items[_index].Name + " (salin)"))); });
        var hapus = Ui.Btn("Hapus", (_, _) => Hapus());

        var profileActions = new Expander
        {
            Header = "Kelola profil",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    Ui.Form(("Nama profil", _name)),
                    new WrapPanel { Children = { baru, dup, hapus } },
                },
            },
        };

        _db.HorizontalAlignment = HorizontalAlignment.Stretch;
        var dbRow = new DockPanel();
        DockPanel.SetDock(_ambil, Dock.Right);
        DockPanel.SetDock(_dbList, Dock.Right);
        _ambil.Margin = new Thickness(6, 0, 0, 0);
        _dbList.Margin = new Thickness(6, 0, 0, 0);
        dbRow.Children.Add(_ambil);
        dbRow.Children.Add(_dbList);
        dbRow.Children.Add(_db);

        var show = new CheckBox { Content = "Tampilkan" };
        show.IsCheckedChanged += (_, _) => _pass.PasswordChar = show.IsChecked == true ? '\0' : '•';
        var passRow = new DockPanel();
        DockPanel.SetDock(show, Dock.Right);
        show.Margin = new Thickness(8, 0, 0, 0);
        passRow.Children.Add(show);
        passRow.Children.Add(_pass);

        _port.MaxWidth = 120;
        _port.HorizontalAlignment = HorizontalAlignment.Left;
        _hpp.HorizontalAlignment = HorizontalAlignment.Left;
        _hpp.MinWidth = 140;
        _urut.HorizontalAlignment = _base.HorizontalAlignment = HorizontalAlignment.Left;
        _urut.MinWidth = _base.MinWidth = 160;

        var advanced = new Expander
        {
            Header = "Pengaturan lanjutan",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = "Farmasi", FontWeight = FontWeight.SemiBold },
                    _batch,
                    _bulat,
                    Ui.Form(("Kolom HPP farmasi", _hpp)),
                    new TextBlock { Text = "Registrasi", FontWeight = FontWeight.SemiBold },
                    _mundur,
                    _parsial,
                    Ui.Form(("Urutan no. antrean", _urut), ("Dasar no. antrean", _base)),
                    _kuota,
                    Ui.Form(("Alamat web Khanza", _web)),
                    Ui.Hint("Samakan pengaturan ini dengan SIMRS Khanza yang dipakai di server."),
                },
            },
        };
        var form = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Form(
                    ("Profil server", _profiles),
                    ("Host / IP Server", _host),
                    ("Port", _port),
                    ("User database", _user),
                    ("Password", passRow),
                    ("Database", dbRow)),
                profileActions,
                advanced,
            },
        };

        var header = new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 12),
            Children =
            {
                Ui.Title("Koneksi Database"),
                Ui.Hint(firstRun
                    ? "Isi koneksi ke server SIMRS Khanza, lalu klik Simpan & Gunakan."
                    : "Pilih profil atau ubah koneksi ke server SIMRS Khanza."),
            },
        };
        header.Children[0].Margin = new Thickness(0, 0, 0, 4);

        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { _impor, _test, _save, batal } };
        _status.Margin = new Thickness(0, 8);

        var scroll = new ScrollViewer { Content = form, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };

        var root = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(buttons);
        root.Children.Add(_status);
        root.Children.Add(scroll);
        Content = new ContentControl { Classes = { "biruTegas" }, Content = root };

        RefreshList();
        var active = _items.FindIndex(i => i.Name == saved.Active);
        Load(active >= 0 ? active : 0);
    }

    private void RefreshList()
    {
        _loading = true;
        _profiles.ItemsSource = _items.Select(i => i.Name).ToList();
        _loading = false;
    }

    private void Reselect(int i)
    {
        _loading = true;
        _profiles.SelectedIndex = i;
        _loading = false;
    }

    private void Load(int i)
    {
        _index = i;
        var s = _items[i];
        _name.Text = s.Name;
        _host.Text = s.Host;
        _port.Text = s.Port.ToString();
        _user.Text = s.User;
        _pass.Text = s.Password;
        _db.Text = s.Database;
        _batch.IsChecked = s.AktifkanBatchObat;
        _bulat.IsChecked = s.PembulatanHargaObat;
        _mundur.IsChecked = s.TanggalMundur;
        _parsial.IsChecked = s.AktifkanBillingParsial;
        _hpp.SelectedIndex = s.HppColumn == "h_beli" ? 1 : 0;
        _web.Text = s.WebUrl;
        _urut.SelectedItem = s.UrutNoReg is "poli" or "dokter + poli" ? s.UrutNoReg : "dokter";
        _base.SelectedItem = s.BaseNoReg == "booking" ? "booking" : "registrasi";
        _kuota.IsChecked = s.JadwalDokterDiRegistrasi;
        _dbList.IsVisible = false;
        _dbList.ItemsSource = null;
        _status.Text = "";
        Reselect(i);
    }

    private DatabaseSettings? ReadForm(out string error)
    {
        error = "";
        var name = (_name.Text ?? "").Trim();
        var host = (_host.Text ?? "").Trim();
        var db = (_db.Text ?? "").Trim();
        if (name.Length == 0) { error = "Nama profil wajib diisi."; return null; }
        if (_items.Where((_, j) => j != _index).Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        { error = $"Nama profil '{name}' sudah dipakai."; return null; }
        if (host.Length == 0) { error = "Host / IP server wajib diisi."; return null; }
        if (!int.TryParse(_port.Text, out var port) || port is < 1 or > 65535) { error = "Port harus angka 1–65535 (MySQL biasanya 3306)."; return null; }
        if (db.Length == 0) { error = "Nama database wajib diisi."; return null; }
        return new DatabaseSettings
        {
            KhanzaProperties = _index >= 0 ? new(_items[_index].KhanzaProperties, StringComparer.Ordinal) : new(),
            Name = name, Host = host, Port = port, Database = db,
            User = (_user.Text ?? "").Trim(), Password = _pass.Text ?? "",
            AktifkanBatchObat = _batch.IsChecked == true,
            PembulatanHargaObat = _bulat.IsChecked == true,
            TanggalMundur = _mundur.IsChecked == true,
            AktifkanBillingParsial = _parsial.IsChecked == true,
            HppFarmasi = _hpp.SelectedIndex == 1 ? "h_beli" : "dasar",
            WebUrl = (_web.Text ?? "").Trim(),
            UrutNoReg = _urut.SelectedItem as string ?? "dokter",
            BaseNoReg = _base.SelectedItem as string ?? "registrasi",
            JadwalDokterDiRegistrasi = _kuota.IsChecked == true,
        };
    }

    /// <summary>Writes the form back into the working list.</summary>
    private bool Commit(out string error)
    {
        var s = ReadForm(out error);
        if (s is null) return false;
        _items[_index] = s;
        RefreshList();
        Reselect(_index);
        return true;
    }

    private void Tambah(DatabaseSettings s)
    {
        if (_index >= 0 && !Commit(out var err)) { Ui.Err(_status, err); return; }
        _items.Add(s);
        RefreshList();
        Load(_items.Count - 1);
        _name.Focus();
        _name.SelectAll();
    }

    private async Task ImporAsync()
    {
        _impor.IsEnabled = false;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Pilih database.xml Khanza",
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("XML Khanza") { Patterns = ["*.xml"] }],
            });
            if (files.Count == 0) return;
            await using var stream = await files[0].OpenReadAsync();
            var imported = KhanzaDatabaseXml.Read(stream);
            if (_index >= 0 && ReadForm(out _) is { } current) _items[_index] = current;
            _items.Add(imported.With(name: UniqueName(imported.Name)));
            RefreshList();
            Load(_items.Count - 1);
            Ui.Ok(_status, "Profil dan konfigurasi tambahan dibaca. Periksa isian lalu klik Simpan & Gunakan.");
        }
        catch (InvalidDataException ex) { Ui.Err(_status, ex.Message); }
        catch (Exception) { Ui.Err(_status, "Berkas tidak dapat dibuka. Periksa izin dan pilih kembali database.xml."); }
        finally { _impor.IsEnabled = true; }
    }

    private void Hapus()
    {
        if (_items.Count <= 1) { Ui.Err(_status, "Minimal harus ada satu profil."); return; }
        _items.RemoveAt(_index);
        RefreshList();
        Load(Math.Min(_index, _items.Count - 1));
        Ui.Info(_status, "Profil dihapus dari daftar (tersimpan permanen setelah klik Simpan).");
    }

    private string UniqueName(string baseName)
    {
        var name = baseName;
        for (var n = 2; _items.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); n++) name = $"{baseName} {n}";
        return name;
    }

    private async Task<T?> BusyAsync<T>(string msg, Func<Task<T>> work)
    {
        _test.IsEnabled = _save.IsEnabled = _ambil.IsEnabled = _impor.IsEnabled = false;
        Ui.Info(_status, msg);
        try { return await work(); }
        finally { _test.IsEnabled = _save.IsEnabled = _ambil.IsEnabled = _impor.IsEnabled = true; }
    }

    private async Task<KoneksiDatabase.HasilTes?> TestAsync()
    {
        var s = ReadForm(out var err);
        if (s is null) { Ui.Err(_status, err); return null; }
        var hasil = await BusyAsync("Menghubungkan ke " + s.Summary + " ...", () => KoneksiDatabase.TesAsync(s));
        if (hasil is null) return null;
        if (hasil.Ok) Ui.Ok(_status, "✔ " + hasil.Pesan);
        else Ui.Err(_status, "✖ " + hasil.Pesan);
        return hasil;
    }

    private async Task AmbilDaftarAsync()
    {
        var s = ReadForm(out _) ?? new DatabaseSettings
        {
            Host = (_host.Text ?? "").Trim(), Port = int.TryParse(_port.Text, out var p) ? p : 3306,
            User = (_user.Text ?? "").Trim(), Password = _pass.Text ?? "",
        };
        try
        {
            var list = await BusyAsync("Mengambil daftar database dari " + s.Host + " ...", () => KoneksiDatabase.DaftarDatabaseAsync(s));
            if (list is null || list.Count == 0) { Ui.Err(_status, "Server tidak mengembalikan database apa pun untuk user ini."); return; }
            _dbList.ItemsSource = list;
            _dbList.IsVisible = true;
            var cur = list.IndexOf((_db.Text ?? "").Trim());
            _dbList.SelectedIndex = cur;
            if (cur < 0) _dbList.IsDropDownOpen = true;
            Ui.Ok(_status, $"{list.Count} database ditemukan. Pilih dari daftar di samping kolom Database.");
        }
        catch (MySqlConnector.MySqlException ex)
        {
            Ui.Err(_status, "✖ " + KoneksiDatabase.Jelaskan(ex));
        }
        catch (Exception ex)
        {
            Ui.Err(_status, "✖ Gagal mengambil daftar: " + ex.Message);
        }
    }

    private async Task SaveAsync()
    {
        if (!Commit(out var err)) { Ui.Err(_status, err); return; }
        var hasil = await TestAsync();
        if (hasil is null) return;
        if (!hasil.Ok && !await Dialogs.ConfirmAsync(this, "Koneksi gagal",
                hasil.Pesan + "\n\nTetap simpan profil ini?"))
            return;

        try
        {
            DatabaseSettingsStore.SaveAll(new DatabaseSettingsStore.Profiles { Active = _items[_index].Name, Items = _items.ToList() });
            Saved = true;
            Close();
        }
        catch (Exception ex)
        {
            Ui.Err(_status, "Gagal menyimpan: " + ex.Message);
        }
    }
}

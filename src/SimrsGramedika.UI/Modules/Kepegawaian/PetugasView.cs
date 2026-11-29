using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Interactivity;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Kepegawaian;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Kepegawaian;

/// <summary>Legacy-shaped Petugas master: input panel, keyword/attribute filters, list and Baru/Simpan/Ganti/Hapus.</summary>
public sealed class PetugasView : PageView
{
    private readonly PetugasRepository _repo = new(DatabaseSettings.Load());
    private readonly TextBox _nip = Ui.Text("NIP", 20);
    private readonly TextBox _nama = Ui.Text("Nama petugas", 50);
    private readonly ComboBox _jk = Ui.Choice(["LAKI-LAKI", "PEREMPUAN"]);
    private readonly TextBox _tmp = Ui.Text("Tempat lahir", 20);
    private readonly CalendarDatePicker _tgl = new() { SelectedDate = DateTime.Today, SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd-MM-yyyy" };
    private readonly ComboBox _darah = Ui.Choice(["A", "B", "AB", "O", "-"]);
    private readonly ComboBox _agama = Ui.Choice(["ISLAM", "KRISTEN", "KATOLIK", "HINDU", "BUDHA", "KONG HU CHU", "-"]);
    private readonly ComboBox _nikah = Ui.Choice(["MENIKAH", "BELUM MENIKAH", "JANDA", "DUDHA", "JOMBLO"]);
    private readonly TextBox _alamat = Ui.Text("Alamat", 60);
    private readonly LookupBox _jabatan = new();
    private readonly TextBox _telp = Ui.Text("No. telepon", 13);
    private readonly TextBox _email = Ui.Text("Email", 70);
    private readonly TextBox _cari = Ui.Text("Key Word", 100);
    private readonly ComboBox _filterJk = Ui.Choice(["Semua J.K.", "LAKI-LAKI", "PEREMPUAN"]);
    private readonly ComboBox _filterDarah = Ui.Choice(["Semua G.D.", "A", "B", "AB", "O", "-"]);
    private readonly ComboBox _filterNikah = Ui.Choice(["Semua Status Nikah", "MENIKAH", "BELUM MENIKAH", "JANDA", "DUDHA", "JOMBLO"]);
    private readonly DataGrid _grid = new() { AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single, GridLinesVisibility = DataGridGridLinesVisibility.All, HeadersVisibility = DataGridHeadersVisibility.Column };
    private readonly ToggleButton _inputToggle;
    private IReadOnlyList<PetugasData> _rows = [];
    private string? _originalNip;
    private bool _loading;

    public PetugasView()
    {
        _grid.Columns.Add(new DataGridTextColumn { Header = "NIP", Binding = new Avalonia.Data.Binding(nameof(PetugasData.Nip)), Width = new DataGridLength(110) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Nama Petugas", Binding = new Avalonia.Data.Binding(nameof(PetugasData.Nama)), Width = new DataGridLength(190) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "J.K.", Binding = new Avalonia.Data.Binding(nameof(PetugasData.JenisKelamin)), Width = new DataGridLength(75) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Tmp. Lahir", Binding = new Avalonia.Data.Binding(nameof(PetugasData.TempatLahir)), Width = new DataGridLength(120) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Tgl. Lahir", Binding = new Avalonia.Data.Binding(nameof(PetugasData.TanggalLahir)) { StringFormat = "dd-MM-yyyy" }, Width = new DataGridLength(105) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "G.D.", Binding = new Avalonia.Data.Binding(nameof(PetugasData.GolonganDarah)), Width = new DataGridLength(55) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Agama", Binding = new Avalonia.Data.Binding(nameof(PetugasData.Agama)), Width = new DataGridLength(105) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Stts. Nikah", Binding = new Avalonia.Data.Binding(nameof(PetugasData.StatusNikah)), Width = new DataGridLength(135) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Alamat", Binding = new Avalonia.Data.Binding(nameof(PetugasData.Alamat)), Width = new DataGridLength(190) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Jabatan", Binding = new Avalonia.Data.Binding(nameof(PetugasData.Jabatan)), Width = new DataGridLength(180) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "No. Telp", Binding = new Avalonia.Data.Binding(nameof(PetugasData.Telepon)), Width = new DataGridLength(110) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Email", Binding = new Avalonia.Data.Binding(nameof(PetugasData.Email)), Width = new DataGridLength(190) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Status", Binding = new Avalonia.Data.Binding(nameof(PetugasData.Status)), Width = new DataGridLength(65) });
        _grid.SelectionChanged += (_, _) => { if (!_loading && _grid.SelectedItem is PetugasData p) Edit(p); };

        var fields = Ui.FormColumns([
            ("NIP :", _nip), ("Nama Petugas :", _nama), ("Jenis Kelamin :", _jk), ("Tmp. Lahir :", _tmp),
            ("Tgl. Lahir :", _tgl), ("Gol. Darah :", _darah), ("Agama :", _agama), ("Stts. Nikah :", _nikah),
            ("Alamat :", _alamat), ("Jabatan :", _jabatan), ("No. Telp :", _telp), ("Email :", _email),
        ], 3);
        fields.Margin = new Avalonia.Thickness(2);
        var (panel, toggle) = Ui.InputPanel(new ScrollViewer { Content = fields, MaxHeight = 250, Padding = new Avalonia.Thickness(0, 0, 18, 0) });
        _inputToggle = toggle;
        var body = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 6 };
        Grid.SetRow(_grid, 1);
        body.Children.Add(panel);
        body.Children.Add(_grid);

        var search = Ui.Bar(Ui.L("J.K. :"), _filterJk, Ui.L("G.D. :"), _filterDarah,
            Ui.L("Stts. Nikah :"), _filterNikah, Ui.L("Key Word :"), _cari, Ui.Btn("Cari", async (_, _) => await LoadAsync()),
            Ui.Btn("Semua", async (_, _) => { _cari.Text = ""; _filterJk.SelectedIndex = _filterDarah.SelectedIndex = _filterNikah.SelectedIndex = 0; await LoadAsync(); }));
        search.Margin = default;
        var actions = Ui.Bar(
            Ui.Btn("Simpan", async (_, _) => await SaveAsync()),
            Ui.Btn("Baru", (_, _) => New()),
            Ui.Btn("Ganti", async (_, _) => await SaveAsync(edit: true)),
            Ui.Btn("Hapus", async (_, _) => await DeactivateAsync()),
            new TextBlock { Name = "RecordCount", VerticalAlignment = VerticalAlignment.Center });
        actions.Margin = default;
        Build("Data Petugas", body, "Pilih pegawai untuk mengubah data. Petugas baru akan dibuat bersama data pegawai seperti DlgPetugas Khanza.",
            new StackPanel { Spacing = 2, Children = { search, actions } });
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            _jabatan.SetItems(await _repo.JabatanAsync());
            await LoadAsync();
            New();
        });
    }

    private async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var all = await _repo.ListAsync(_cari.Text);
            var jk = _filterJk.SelectedIndex > 0 ? _filterJk.SelectedItem as string : null;
            var darah = _filterDarah.SelectedIndex > 0 ? _filterDarah.SelectedItem as string : null;
            var nikah = _filterNikah.SelectedIndex > 0 ? _filterNikah.SelectedItem as string : null;
            _rows = all.Where(p => (jk is null || p.JenisKelamin == jk)
                && (darah is null || p.GolonganDarah == darah) && (nikah is null || p.StatusNikah == nikah)).ToList();
            _grid.ItemsSource = _rows;
            this.FindControl<TextBlock>("RecordCount")!.Text = $"Record : {_rows.Count}";
        });
    }

    private void New()
    {
        _loading = true;
        _originalNip = null;
        _grid.SelectedItem = null;
        _nip.Text = _nama.Text = _tmp.Text = _alamat.Text = _telp.Text = _email.Text = "";
        _jk.SelectedIndex = _darah.SelectedIndex = _agama.SelectedIndex = _nikah.SelectedIndex = 0;
        _tgl.SelectedDate = DateTime.Today;
        _jabatan.Kode = "-";
        _inputToggle.IsChecked = true;
        _loading = false;
    }

    private void Edit(PetugasData p)
    {
        _loading = true;
        _originalNip = p.Nip;
        _nip.Text = p.Nip; _nama.Text = p.Nama;
        _jk.SelectedItem = p.JenisKelamin; _tmp.Text = p.TempatLahir; _tgl.SelectedDate = p.TanggalLahir;
        _darah.SelectedItem = p.GolonganDarah; _agama.SelectedItem = p.Agama; _nikah.SelectedItem = p.StatusNikah;
        _alamat.Text = p.Alamat; _jabatan.Kode = p.KodeJabatan; _telp.Text = p.Telepon; _email.Text = p.Email;
        _inputToggle.IsChecked = true;
        _loading = false;
    }

    private async Task SaveAsync(bool edit = false)
    {
        if (edit && _originalNip is null) { Ui.Err(StatusText, "Pilih petugas yang akan diganti."); return; }
        var p = new PetugasData(_nip.Text?.Trim() ?? "", _nama.Text?.Trim() ?? "", _jk.SelectedItem as string ?? "LAKI-LAKI",
            _tmp.Text?.Trim() ?? "", _tgl.SelectedDate ?? DateTime.Today, _darah.SelectedItem as string ?? "-",
            _agama.SelectedItem as string ?? "-", _nikah.SelectedItem as string ?? "BELUM MENIKAH", _alamat.Text?.Trim() ?? "",
            _jabatan.Kode, _jabatan.Nama, _telp.Text?.Trim() ?? "", _email.Text?.Trim() ?? "", "1");
        await RunAsync(async () =>
        {
            await _repo.SaveAsync(p, edit ? _originalNip : null);
            await LoadAsync();
            New();
        }, edit ? "Data petugas diperbarui." : "Petugas baru disimpan.");
    }

    private async Task DeactivateAsync()
    {
        if (_originalNip is null) { Ui.Err(StatusText, "Pilih petugas yang akan dinonaktifkan."); return; }
        await RunAsync(async () =>
        {
            await _repo.NonaktifkanAsync(_originalNip);
            await LoadAsync();
            New();
        }, "Petugas dinonaktifkan.");
    }
}

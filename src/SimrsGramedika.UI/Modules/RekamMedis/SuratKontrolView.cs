using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Surat kontrol pasien beserta booking registrasi kunjungan kontrolnya.</summary>
public sealed class SuratKontrolView : PageView
{
    private readonly AuthenticatedUser _user;
    private readonly string? _noRm;
    private readonly DatabaseSettings _settings;
    private readonly SuratKontrolService _service;
    private readonly DataGrid _grid = Ui.Grid(new Col("tahun", "Tahun"), new Col("no_antrian", "No. Surat"), new Col("no_rkm_medis", "No. RM"),
        new Col("nm_pasien", "Pasien"), new Col("tanggal_rujukan", "Tgl. Surat"), new Col("tanggal_datang", "Tgl. Kontrol"),
        new Col("nm_dokter", "Dokter"), new Col("nm_poli", "Poli"), new Col("no_reg", "No. Antri"), new Col("diagnosa", "Diagnosa"),
        new Col("terapi", "Terapi"), new Col("alasan1", "Alasan 1"), new Col("alasan2", "Alasan 2"), new Col("rtl1", "RTL 1"),
        new Col("rtl2", "RTL 2"), new Col("status", "Status"));
    private readonly ComboBox _tampil = Ui.Choice(["Menunggu", "Semua status", "Sudah diproses"]);
    private readonly DateTimeBox _dari = new(DateTime.Today.AddDays(-7), withTime: false);
    private readonly DateTimeBox _sampai = new(DateTime.Today.AddDays(30), withTime: false);
    private readonly TextBox _cari = Ui.Text("Cari pasien, diagnosa, nomor...");
    private readonly TextBox _pasien = new() { IsReadOnly = true, MinWidth = 260 };
    private readonly LookupBox _dokter = new();
    private readonly LookupBox _poli = new();
    private readonly DateTimeBox _surat = new(DateTime.Now);
    private readonly DateTimeBox _kontrol = new(DateTime.Now);
    private readonly TextBox _noSurat = new() { IsReadOnly = true, MinWidth = 120 };
    private readonly TextBox _noReg = new() { IsReadOnly = true, MinWidth = 120 };
    private readonly TextBox _diagnosa = Ui.Text(maxLen: 50);
    private readonly TextBox _terapi = new() { MaxLength = 200, TextWrapping = Avalonia.Media.TextWrapping.Wrap, AcceptsReturn = true, MinHeight = 56, MinWidth = 260 };
    private readonly TextBox _alasan1 = Ui.Text(maxLen: 50);
    private readonly TextBox _alasan2 = Ui.Text(maxLen: 50);
    private readonly TextBox _rtl1 = Ui.Text(maxLen: 50);
    private readonly TextBox _rtl2 = Ui.Text(maxLen: 50);
    private readonly ComboBox _status = Ui.Choice(SuratKontrolService.StatusSurat);
    private readonly Avalonia.Controls.Primitives.ToggleButton _input;
    private string _noRmTerpilih = "";
    private int _tahun;
    private string _noAntrian = "";
    private bool _siap;

    public SuratKontrolView(AuthenticatedUser user, string? noRm = null, DatabaseSettings? settings = null)
    {
        _user = user;
        _noRm = noRm;
        _settings = settings ?? DatabaseSettings.Load();
        _service = new(_settings, user);
        _grid.SelectionChanged += (_, _) => { if (Ui.Selected<Row>(_grid) is { } r) Isi(r); };
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await ReloadAsync(); };

        var form = Ui.FormColumns(
        [
            ("Pasien :", _pasien), ("Dokter :", _dokter), ("Poli :", _poli), ("Tanggal Surat :", _surat), ("Tanggal Kontrol :", _kontrol),
            ("No. Surat :", _noSurat), ("No. Antri :", _noReg), ("Diagnosa :", _diagnosa), ("Terapi :", _terapi),
            ("Alasan 1 :", _alasan1), ("Alasan 2 :", _alasan2), ("RTL 1 :", _rtl1), ("RTL 2 :", _rtl2), ("Status :", _status),
        ], 2);
        var (panel, toggle) = Ui.InputPanel(new ScrollViewer { Content = form, MaxHeight = 330, Padding = new Thickness(0, 0, 24, 0) });
        _input = toggle;
        _dokter.LostFocus += async (_, _) => await UsulNomorAsync();
        _poli.LostFocus += async (_, _) => await UsulNomorAsync();

        var filter = new List<Control> { Ui.L("Tampilkan"), _tampil };
        if (noRm is null) filter.AddRange([Ui.L("Tgl. Surat"), _dari, Ui.L("s.d."), _sampai]);
        filter.AddRange([_cari, Ui.Btn("Cari", async (_, _) => await ReloadAsync())]);
        var aktif = user.HasPermission(SuratKontrolService.Izin);
        var aksi = Ui.Bar(
            Ui.Btn("Baru", async (_, _) => await BaruAsync(), aktif),
            Ui.Btn("Simpan Baru", async (_, _) => await SimpanAsync(), aktif),
            Ui.Btn("Ubah", async (_, _) => await UbahAsync(), aktif),
            Ui.Btn("Hapus", async (_, _) => await HapusAsync(), aktif));

        var body = new Avalonia.Controls.Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 6 };
        Avalonia.Controls.Grid.SetRow(_grid, 1);
        body.Children.Add(panel);
        body.Children.Add(_grid);
        Build("Surat Kontrol", body, footer: new StackPanel { Spacing = 4, Children = { Ui.Bar(filter.ToArray()), aksi } });
        Kosongkan();
    }

    public override Task ReloadAsync() => RunAsync(MuatAsync);

    private async Task MuatAsync()
    {
        if (!_siap)
        {
            await using var db = await Db.OpenAsync(_settings);
            _dokter.SetItems((await db.QueryAsync("SELECT kd_dokter,nm_dokter FROM dokter WHERE status='1' ORDER BY nm_dokter"))
                .Select(r => (r.S("kd_dokter"), r.S("nm_dokter"))));
            _poli.SetItems((await db.QueryAsync("SELECT kd_poli,nm_poli FROM poliklinik WHERE status='1' ORDER BY nm_poli"))
                .Select(r => (r.S("kd_poli"), r.S("nm_poli"))));
            if (_noRm is not null)
                _pasien.Text = _noRmTerpilih = _noRm;
            _siap = true;
            if (_noRm is not null) Kosongkan();
        }
        var mode = _tampil.SelectedIndex switch { 1 => DaftarSuratKontrol.SemuaStatus, 2 => DaftarSuratKontrol.SudahDiproses, _ => DaftarSuratKontrol.Menunggu };
        Ui.Fill(_grid, await _service.DaftarAsync(mode, _dari.Value, _sampai.Value, _cari.Text ?? "", _noRm));
    }

    private void Kosongkan()
    {
        _tahun = 0;
        _noAntrian = "";
        _grid.SelectedItem = null;
        _noRmTerpilih = _noRm ?? "";
        _pasien.Text = _noRm ?? "";
        _surat.Value = _kontrol.Value = DateTime.Now;
        _dokter.Kode = _poli.Kode = "";
        _noSurat.Text = _noReg.Text = "";
        _diagnosa.Text = _terapi.Text = _alasan1.Text = _alasan2.Text = _rtl1.Text = _rtl2.Text = "";
        _status.SelectedIndex = 0;
    }

    private void Isi(Row r)
    {
        _tahun = (int)r.D("tahun");
        _noAntrian = r.S("no_antrian");
        _noRmTerpilih = r.S("no_rkm_medis");
        _pasien.Text = $"{r.S("no_rkm_medis")} - {r.S("nm_pasien")}";
        _dokter.Kode = r.S("kd_dokter");
        _poli.Kode = r.S("kd_poli");
        _surat.Value = r.Dt("tanggal_rujukan") ?? DateTime.Now;
        _kontrol.Value = r.Dt("tanggal_datang") ?? DateTime.Now;
        _noSurat.Text = _noAntrian;
        _noReg.Text = r.S("no_reg");
        _diagnosa.Text = r.S("diagnosa");
        _terapi.Text = r.S("terapi");
        _alasan1.Text = r.S("alasan1");
        _alasan2.Text = r.S("alasan2");
        _rtl1.Text = r.S("rtl1");
        _rtl2.Text = r.S("rtl2");
        _status.SelectedItem = r.S("status");
        _input.IsChecked = true;
    }

    private async Task BaruAsync()
    {
        Kosongkan();
        _input.IsChecked = true;
        if (_noRm is not null || TopLevel.GetTopLevel(this) is not Window owner) return;
        var queries = new Data.MenuA.MenuAQueries(_settings);
        var pasien = await Controls.SearchPickerDialog.ShowAsync<Row>(owner, "Pilih Pasien",
            q => queries.CariPasienAsync(q, false), r => $"{r.S("no_rkm_medis")}  •  {r.S("nm_pasien")}");
        if (pasien is null) return;
        _noRmTerpilih = pasien.S("no_rkm_medis");
        _pasien.Text = $"{_noRmTerpilih} - {pasien.S("nm_pasien")}";
    }

    private async Task UsulNomorAsync()
    {
        if (_tahun != 0 || _dokter.Kode.Length == 0 || _poli.Kode.Length == 0) return;
        try
        {
            var nomor = await _service.NomorBerikutnyaAsync(_dokter.Kode, _poli.Kode, _kontrol.Value);
            _noSurat.Text = nomor.NoSurat;
            _noReg.Text = nomor.NoReg;
        }
        catch (Exception ex) { Ui.Err(StatusText, ex.Message); }
    }

    private SuratKontrolIsi Isian() => new(_noRmTerpilih, _dokter.Kode, _poli.Kode, _surat.Value, _kontrol.Value, _diagnosa.Text ?? "",
        _terapi.Text ?? "", _alasan1.Text ?? "", _alasan2.Text ?? "", _rtl1.Text ?? "", _rtl2.Text ?? "", _status.SelectedItem as string ?? "");

    private Task SimpanAsync() => RunAsync(async () =>
    {
        if (_tahun != 0) throw new InvalidOperationException("Surat tersimpan dipilih; tekan Baru untuk membuat surat baru atau Ubah untuk mengubahnya.");
        var nomor = await _service.SimpanAsync(Isian());
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, $"Surat kontrol {nomor.NoSurat} tersimpan, no. antri {nomor.NoReg}.");
    });

    private Task UbahAsync() => RunAsync(async () =>
    {
        if (_tahun == 0) throw new InvalidOperationException("Pilih surat yang akan diubah.");
        await _service.UbahAsync(_tahun, _noAntrian, Isian());
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, "Surat kontrol diubah.");
    });

    private async Task HapusAsync()
    {
        if (_tahun == 0) { Ui.Err(StatusText, "Pilih surat yang akan dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Hapus", $"Hapus surat kontrol {_noAntrian} beserta booking yang belum terdaftar?")) return;
        await RunAsync(async () =>
        {
            await _service.HapusAsync(_tahun, _noAntrian);
            Kosongkan();
            await MuatAsync();
        }, "Surat kontrol dihapus.");
    }
}

using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Cari lalu pilih satu baris dari referensi BPJS atau data lokal untuk mengisi form SEP.</summary>
internal sealed class PilihDialog : FormDialog
{
    private readonly DataGrid _grid;
    private readonly TextBox _kata;
    private readonly Func<string, Task<List<Row>>> _cari;
    private readonly bool _wajibKata;
    private bool _mencari;

    public Row? Terpilih { get; private set; }

    /// <param name="label">Label kata kunci; null bila datanya langsung tampil dan kata kunci hanya menyaring.</param>
    public PilihDialog(string judul, Col[] kolom, Func<string, Task<List<Row>>> cari, string? label = null, string awal = "") : base(judul, 820)
    {
        _cari = cari;
        _wajibKata = label is not null;
        _grid = Ui.Grid(kolom);
        _grid.Height = 380;
        _kata = Ui.Text(label ?? "Saring", value: awal);
        _kata.MinWidth = 320;
        _kata.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            await CariAsync();
        };
        SetBody(new StackPanel
        {
            Children = { Ui.Bar(Ui.L(label ?? "Key Word"), _kata, Ui.Btn("Cari", async (_, _) => await CariAsync())), _grid },
        }, "Pilih");
        Opened += async (_, _) => { if (!_wajibKata || awal.Length > 0) await CariAsync(); };
    }

    private async Task CariAsync()
    {
        if (_mencari) return;
        var kata = _kata.Text?.Trim() ?? "";
        if (_wajibKata && kata.Length == 0) { ErrorText.Text = "Isi kata kunci lebih dulu."; return; }
        _mencari = true;
        ErrorText.Text = "";
        Ui.Fill(_grid, []);
        try
        {
            var baris = await _cari(kata);
            if (!_wajibKata && kata.Length > 0)
                baris = baris.Where(r => ((Col[])_grid.Tag!).Any(k => Ui.Fmt(r, k).Contains(kata, StringComparison.OrdinalIgnoreCase))).ToList();
            Ui.Fill(_grid, baris);
            if (baris.Count == 0) ErrorText.Text = "Data tidak ditemukan.";
        }
        catch (Exception ex) { ErrorText.Text = ex.Message; }
        finally { _mencari = false; }
    }

    protected override Task OnSaveAsync()
    {
        Terpilih = Ui.Selected<Row>(_grid) ?? throw new InvalidOperationException("Pilih satu baris lebih dulu.");
        return Task.CompletedTask;
    }
}

/// <summary>Update Tanggal Pulang (WindowUpdatePulang).</summary>
internal sealed class PulangSepDialog : FormDialog
{
    private readonly Func<SepPulang, Task> _simpan;
    private readonly DateTimeBox _pulang = new(DateTime.Now);
    private readonly ComboBox _status = Ui.Choice(["1. Atas Persetujuan Dokter", "3. Atas Permintaan Sendiri", "4. Meninggal", "5. Lain-lain"]);
    private readonly TextBox _surat = Ui.Text();
    private readonly CalendarDatePicker _kematian = new() { SelectedDate = DateTime.Today };
    private readonly TextBox _lp = Ui.Text();

    public PulangSepDialog(string noSep, Func<SepPulang, Task> simpan) : base("Update Tanggal Pulang " + noSep)
    {
        _simpan = simpan;
        void Atur() => _surat.IsEnabled = _kematian.IsEnabled = _status.SelectedIndex == 2;
        _status.SelectionChanged += (_, _) => Atur();
        Atur();
        SetBody(Ui.Form(("Tgl.Pulang", _pulang), ("Stts Pulang", _status), ("Nomor Surat Kematian", _surat),
            ("Tanggal Kematian", _kematian), ("Nomor LP Manual", _lp)));
    }

    protected override Task OnSaveAsync() => _simpan(new(((string)_status.SelectedItem!)[..1], _pulang.Value, _surat.Text?.Trim() ?? "",
        DateOnly.FromDateTime(_kematian.SelectedDate ?? DateTime.Today), _lp.Text?.Trim() ?? ""));
}

/// <summary>Ambil SEP di VClaim (WindowCariSEP): cari nomor di BPJS, periksa, lalu simpan ke SIMRS.</summary>
internal sealed class AmbilSepDialog : FormDialog
{
    private readonly SepService _service;
    private readonly SepData _pasien;
    private readonly TextBox _nomor = Ui.Text("No.SEP VClaim");
    private readonly TextBlock _ringkas = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private (string Nomor, SepData Data)? _hasil;

    public AmbilSepDialog(SepService service, SepData pasien) : base("Ambil SEP di VClaim")
    {
        _service = service;
        _pasien = pasien;
        _nomor.MinWidth = 260;
        _nomor.TextChanged += (_, _) => { _hasil = null; _ringkas.Text = ""; };
        SetBody(new StackPanel { Children = { Ui.Bar(Ui.L("No.SEP VClaim"), _nomor, Ui.Btn("Cari", async (_, _) => await CariAsync())), _ringkas } });
    }

    private async Task CariAsync()
    {
        var nomor = _nomor.Text?.Trim() ?? "";
        ErrorText.Text = "";
        try
        {
            var d = await _service.AmbilAsync(nomor, _pasien);
            if (nomor != (_nomor.Text?.Trim() ?? "")) return;
            _hasil = (nomor, d);
            _ringkas.Text = $"{d.Nama} ({d.NoKartu})\nTgl.SEP {d.TanggalSep:dd/MM/yyyy}, {(d.RawatInap ? "1. Ranap" : "2. Ralan")}, kelas {d.Kelas}\n" +
                $"Poli {d.NamaPoli}\nDiagnosa {d.NamaDiagnosa}\nNo.Rujukan {d.NoRujukan}\nDisimpan ke No.Rawat {d.NoRawat}";
        }
        catch (Exception ex) { ErrorText.Text = ex.Message; }
    }

    protected override Task OnSaveAsync() => _hasil is { } h ? _service.SimpanAmbilAsync(h.Nomor, h.Data)
        : throw new InvalidOperationException("Cari No.SEP lebih dulu.");
}

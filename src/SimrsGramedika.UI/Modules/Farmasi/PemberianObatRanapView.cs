using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Data;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Farmasi;

/// <summary>Pemberian Obat Ranap per tanggal dari stok obat pasien (DlgCariObat3): dosis pagi/siang/sore/malam dan retur ke depo.</summary>
public sealed class PemberianObatRanapView : PageView
{
    private readonly string _noRawat;
    private readonly PemberianObatRanapService _service;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, false);
    private readonly LookupBox _depo = new();
    private readonly ComboBox _tarif = new() { ItemsSource = PemberianObatRanapService.Tarif.Keys.ToList(), MinWidth = 140 };
    private readonly TextBlock _pasien = new() { FontWeight = Avalonia.Media.FontWeight.Bold, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All,
        HeadersVisibility = DataGridHeadersVisibility.Column, CanUserSortColumns = false, FontSize = 12,
    };
    private readonly ObservableCollection<PemberianObatBaris> _rows = [];
    private PemberianObatKonteks? _konteks;

    public PemberianObatRanapView(string noRawat, AuthenticatedUser user)
    {
        _noRawat = noRawat;
        _service = new PemberianObatRanapService(DatabaseSettings.Load(), user);
        _grid.ItemsSource = _rows;
        DataGridTextColumn Read(string h, string path, string? fmt = null) =>
            new() { Header = h, Binding = new Binding(path) { StringFormat = fmt }, IsReadOnly = true };
        DataGridTextColumn Edit(string h, string path) => new() { Header = h, Binding = new Binding(path) { Mode = BindingMode.TwoWay }, Width = new DataGridLength(70) };
        _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "K", Binding = new Binding(nameof(PemberianObatBaris.BagiKapasitas)) { Mode = BindingMode.TwoWay } });
        _grid.Columns.Add(Read("Kode", nameof(PemberianObatBaris.Kode)));
        _grid.Columns.Add(Read("Nama Barang", nameof(PemberianObatBaris.Nama)));
        _grid.Columns.Add(Read("Msk", nameof(PemberianObatBaris.MasukHariIni)));
        _grid.Columns.Add(Edit("Pagi", nameof(PemberianObatBaris.Pagi)));
        _grid.Columns.Add(Edit("Siang", nameof(PemberianObatBaris.Siang)));
        _grid.Columns.Add(Edit("Sore", nameof(PemberianObatBaris.Sore)));
        _grid.Columns.Add(Edit("Malam", nameof(PemberianObatBaris.Malam)));
        _grid.Columns.Add(Read("Ttl.Msk", nameof(PemberianObatBaris.TotalMasuk)));
        _grid.Columns.Add(Read("Ttl.Klr", nameof(PemberianObatBaris.TotalKeluarBaru)));
        _grid.Columns.Add(Edit("Retur", nameof(PemberianObatBaris.Retur)));
        _grid.Columns.Add(Read("Rtr.Sh", nameof(PemberianObatBaris.SisaRetur)));
        _grid.Columns.Add(Read("Ttl.Hlg", nameof(PemberianObatBaris.Hilang)));
        _grid.Columns.Add(Read("No.Batch", nameof(PemberianObatBaris.NoBatch)));
        _grid.Columns.Add(Read("No.Faktur", nameof(PemberianObatBaris.NoFaktur)));
        _grid.Columns.Add(Read("Aturan Pakai", nameof(PemberianObatBaris.AturanPakai)));
        _grid.Columns.Add(Read("Jam Pemberian", nameof(PemberianObatBaris.Jadwal)));

        var atas = Ui.Bar(Lbl("Tanggal :"), _tanggal, Lbl("Retur ke depo :"), _depo, Lbl("Tarif :"), _tarif,
            Ui.Btn("Tampilkan", async (_, _) => await MuatAsync()), Ui.Btn("Simpan", async (_, _) => await SimpanAsync()));
        var isi = new DockPanel();
        DockPanel.SetDock(_pasien, Dock.Top);
        DockPanel.SetDock(atas, Dock.Top);
        isi.Children.Add(_pasien);
        isi.Children.Add(atas);
        isi.Children.Add(_grid);
        Build("Pemberian Obat Ranap (UDD)", isi,
            "Dosis dibagi ke jam 07:00, 12:00, 16:00, 20:00. Kolom K membagi dosis dengan kapasitas obat. Retur mengembalikan obat ke depo yang dipilih.");
    }

    private static TextBlock Lbl(string text) => new() { Text = text, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };

    public override async Task ReloadAsync() => await RunAsync(async () =>
    {
        _konteks = await _service.KonteksAsync(_noRawat);
        _depo.SetItems(await _service.DepoAsync());
        _depo.Kode = _konteks.Depo;
        _tarif.SelectedItem = _konteks.Tarif;
        _pasien.Text = $"{_konteks.NoRawat}  {_konteks.NoRm}  {_konteks.Pasien}  •  Kelas {_konteks.Kelas}";
        await MuatCoreAsync();
    });

    private async Task MuatAsync() => await RunAsync(MuatCoreAsync);

    private async Task MuatCoreAsync()
    {
        _rows.Clear();
        foreach (var b in await _service.MuatAsync(_noRawat, _tanggal.Value)) _rows.Add(b);
        Ui.Info(StatusText, _rows.Count == 0 ? "Pasien belum punya stok obat. Isi lewat Permintaan Stok Obat Pasien." : $"{_rows.Count} obat");
    }

    private async Task SimpanAsync()
    {
        if (_konteks is null || _rows.Count == 0) { Ui.Err(StatusText, "Belum ada data untuk disimpan."); return; }
        if (_depo.Kode.Length == 0) { Ui.Err(StatusText, "Pilih depo lokasi retur."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan Pemberian Obat", $"Simpan pemberian obat {_tanggal.Value:dd-MM-yyyy} untuk {_konteks.Pasien}?")) return;
        await RunAsync(async () =>
        {
            await _service.SimpanAsync(_konteks, _tanggal.Value, _depo.Kode, _tarif.SelectedItem?.ToString() ?? "", _rows.ToList());
            await MuatCoreAsync();
            Ui.Ok(StatusText, "Pemberian obat tersimpan.");
        });
    }
}

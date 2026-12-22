using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.Data.Utd;

namespace SimrsGramedika.UI.Modules.Utd;

/// <summary>Daftar stok BHP UTD dengan kolom Jumlah yang diisi petugas.</summary>
internal sealed class BhpGrid
{
    public sealed class Baris(Row r) : INotifyPropertyChanged
    {
        private string _jumlah = "";
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Kode => r.S("kode_brng");
        public string Nama => r.S("nama_brng");
        public double Stok => r.D("stok");
        public string Jumlah { get => _jumlah; set { _jumlah = value ?? ""; PropertyChanged?.Invoke(this, new(nameof(Jumlah))); } }
    }

    private readonly ObservableCollection<Baris> _items = [];

    public DataGrid Grid { get; } = new()
    {
        AutoGenerateColumns = false, IsReadOnly = false, GridLinesVisibility = DataGridGridLinesVisibility.All, FontSize = 12,
        HeadersVisibility = DataGridHeadersVisibility.Column,
    };

    public BhpGrid()
    {
        foreach (var (h, p) in new[] { ("Kode", "Kode"), ("Nama Barang", "Nama"), ("Stok UTD", "Stok") })
            Grid.Columns.Add(new DataGridTextColumn { Header = h, Binding = new Binding(p) { Mode = BindingMode.OneWay }, IsReadOnly = true });
        Grid.Columns.Add(new DataGridTextColumn { Header = "Jumlah", Binding = new Binding("Jumlah") { Mode = BindingMode.TwoWay }, Width = new DataGridLength(90) });
        Grid.ItemsSource = _items;
    }

    public void Isi(IEnumerable<Row> stok, IEnumerable<Row>? terpakai = null)
    {
        Grid.CancelEdit();
        var lama = (terpakai ?? []).ToDictionary(r => r.S("kode_brng"), r => r.D("jml"));
        _items.Clear();
        foreach (var r in stok)
        {
            var b = new Baris(r);
            if (lama.TryGetValue(b.Kode, out var j)) b.Jumlah = j.ToString(CultureInfo.InvariantCulture);
            _items.Add(b);
        }
    }

    public List<UtdBhp> Terisi()
    {
        var hasil = new List<UtdBhp>();
        foreach (var b in _items.Where(b => b.Jumlah.Trim().Length > 0))
        {
            if (!double.TryParse(b.Jumlah.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var j) || j < 0)
                throw new ArgumentException($"Jumlah {b.Nama} tidak valid.");
            if (j > 0) hasil.Add(new(b.Kode, j));
        }
        return hasil;
    }
}

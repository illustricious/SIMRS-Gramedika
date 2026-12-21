using System.ComponentModel;
using System.Runtime.CompilerServices;
using SimrsGramedika.Data;

namespace SimrsGramedika.UI.Modules.Farmasi;

/// <summary>Satu racikan pada layar Input Penjualan (tbObatRacikan): data racikan dan daftar obat penyusunnya.</summary>
public sealed class RacikanVm(int no, IEnumerable<BarangKatalogItem> katalog) : INotifyPropertyChanged
{
    private string _nama = "", _kdRacik = "", _metodeNama = "", _aturan = "", _keterangan = "";
    private int _jmlRacik = 1;

    public int No { get; set; } = no;
    public string Nama { get => _nama; set { _nama = value; Changed(); } }
    public string KdRacik { get => _kdRacik; set { _kdRacik = value; Changed(); } }
    public string MetodeNama { get => _metodeNama; set { _metodeNama = value; Changed(); } }
    public int JmlRacik { get => _jmlRacik; set { _jmlRacik = value; Changed(); } }
    public string Aturan { get => _aturan; set { _aturan = value; Changed(); } }
    public string Keterangan { get => _keterangan; set { _keterangan = value; Changed(); } }
    public List<PenjualanLine> Items { get; } = katalog.Select(k => new PenjualanLine(k)).ToList();
    public decimal Total => Items.Where(i => i.Jml > 0).Sum(i => i.Total);

    public void RefreshTotal() => Changed(nameof(Total));

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

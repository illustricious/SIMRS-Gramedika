using SimrsGramedika.Config;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RekamMedis;

public sealed class MasterSekolahView : MasterView
{
    public event Action<string>? SekolahDipilih;

    public MasterSekolahView(DatabaseSettings settings) : base(MasterSekolah.Spec, settings: settings)
    {
        AddCommand("Pilih Sekolah", () =>
        {
            var row = SelectedRow ?? throw new InvalidOperationException("Pilih sekolah pada tabel terlebih dahulu.");
            SekolahDipilih?.Invoke(row.S("kd_sekolah"));
            return Task.CompletedTask;
        });
    }
}

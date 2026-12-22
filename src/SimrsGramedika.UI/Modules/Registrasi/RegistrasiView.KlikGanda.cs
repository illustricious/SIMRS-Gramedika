using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Modules.Registrasi.Labels;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Registrasi;

/// <summary>
/// Klik dua kali di tabel registrasi seperti DlgReg.tbPetugas: aksinya mengikuti kolom. Kolom Pasien tidak punya aksi klik dua kali
/// (klik sekali menampilkan catatan pasien).
/// </summary>
public partial class RegistrasiView
{
    private void PasangKlikGanda()
    {
        var grid = this.FindControl<DataGrid>("RegistrasiGrid")!;
        string? kolom = null;
        grid.CellPointerPressed += (_, e) => kolom = e.Column.Header as string;
        grid.DoubleTapped += (_, e) =>
        {
            // Klik ganda pada judul kolom atau scrollbar tidak boleh menjalankan aksi baris.
            if ((e.Source as Avalonia.Visual)?.FindAncestorOfType<DataGridCell>(includeSelf: true) is null) return;
            if (grid.SelectedItem is RegistrasiListItem row) KlikGanda(grid, row, kolom);
        };
    }

    private void KlikGanda(DataGrid grid, RegistrasiListItem row, string? kolom)
    {
        var user = AppSession.CurrentUser;
        if (user is null) return;
        var ranap = row.StatusRawat == "Ranap";
        void Minta(PatientMenuAction aksi) =>
            PatientMenuRequested?.Invoke(this, new(row.NoRawat, row.NoRekamMedis, row.NamaPasien, aksi, Ranap: ranap));
        switch (kolom)
        {
            case "No. Reg" when !ranap && user.HasPermission("kamar_inap"): Minta(PatientMenuAction.KamarInap); break;
            case "No. Rawat" when !ranap && user.HasPermission("tindakan_ralan"): Minta(PatientMenuAction.TindakanRawatJalan); break;
            case "Tanggal" when !ranap && user.HasPermission("beri_obat"): Minta(PatientMenuAction.PemberianObat); break;
            case "Jam" when !ranap && user.HasPermission("periksa_lab"): Minta(PatientMenuAction.PeriksaLaboratorium); break;
            case "Kode Dokter": BukaRujukanMasuk(row); break;
            case "Dokter Dituju" when user.HasPermission("registrasi"):
                if (PatientLabel.Formats.FirstOrDefault(f => f.Template.StartsWith("rptBuktiRegister", StringComparison.Ordinal)) is { } format)
                    PatientLabelPreview.Open(grid, new PatientMenuTarget(row.NoRawat, row.NoRekamMedis, row.NamaPasien, ranap), format);
                break;
        }
    }
}

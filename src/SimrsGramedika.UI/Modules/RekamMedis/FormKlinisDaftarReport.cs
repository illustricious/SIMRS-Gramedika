using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SimrsGramedika.Data;
using SimrsGramedika.Data.RekamMedis;
using SimrsGramedika.UI.Modules.Registrasi;

namespace SimrsGramedika.UI.Modules.RekamMedis;

/// <summary>Daftar catatan satu kunjungan; semua kolom dibagi per catatan agar tetap terbaca saat dicetak.</summary>
internal static class FormKlinisDaftarReport
{
    public static string GeneratePdf(FormKlinis form, KunjunganKlinis kunjungan,
        IReadOnlyList<CatatanKlinis> catatan, KopInstansi kop)
    {
        var path = Path.Combine(Path.GetTempPath(), $"SimrsGramedika_Daftar_{form.Tabel}_{Guid.NewGuid():N}.pdf");
        QuestPDF.Settings.License = LicenseType.Community;
        Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(28);
            page.DefaultTextStyle(x => x.FontSize(8));
            page.Header().Element(c => RegistrasiReport.Kop(c, kop));
            page.Footer().AlignRight().Text(t =>
            {
                t.Span($"{kunjungan.NoRawat} | halaman ");
                t.CurrentPageNumber();
                t.Span(" / ");
                t.TotalPages();
            });
            page.Content().PaddingTop(8).Column(col =>
            {
                col.Item().AlignCenter().Text($"DAFTAR {form.Judul.ToUpperInvariant()}").FontSize(12).Bold();
                col.Item().PaddingBottom(8).Text($"Pasien: {kunjungan.Pasien} | RM: {kunjungan.NoRekamMedis} | No. Rawat: {kunjungan.NoRawat} | Total catatan: {catatan.Count:N0}");
                foreach (var (record, index) in catatan.OrderBy(c => c.Waktu).Select((c, i) => (c, i + 1)))
                {
                    col.Item().PaddingTop(7).PaddingBottom(3).Background(Colors.Grey.Lighten3).Padding(4)
                        .Text($"Catatan {index} | {record.Waktu.ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture)} | {form.SebutanPemilik}: {record.NamaPemilik}").Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(1.2f);
                            columns.RelativeColumn(2.8f);
                        });
                        foreach (var isian in form.Isian)
                        {
                            if (isian.Bagian is { } bagian)
                                table.Cell().ColumnSpan(2).PaddingTop(4).PaddingBottom(2).Text(bagian).Bold();
                            var nilai = record.Isi.GetValueOrDefault(isian.Kolom, "");
                            table.Cell().BorderBottom(0.3f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(2).Text(isian.Label);
                            table.Cell().BorderBottom(0.3f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(2).Text(nilai.Length == 0 ? "-" : nilai);
                        }
                        if (form.Tabel == "mpp_evaluasi")
                        {
                            table.Cell().BorderBottom(0.3f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(2).Text("Kode Masalah MPP");
                            var masalah = string.Join(", ", record.MasalahMpp);
                            table.Cell().BorderBottom(0.3f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(2).Text(masalah.Length == 0 ? "-" : masalah);
                        }
                    });
                }
            });
        })).GeneratePdf(path);
        return path;
    }
}

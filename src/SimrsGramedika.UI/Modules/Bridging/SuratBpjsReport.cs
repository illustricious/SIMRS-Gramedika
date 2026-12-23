using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using SimrsGramedika.Data.Bridging;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Surat Rencana Kontrol (rptBridgingSuratKontrol2) dan SPRI (rptBridgingSuratPRI2).</summary>
internal static class SuratBpjsReport
{
    public static string GeneratePdf(SuratBpjs s, string namaRs, byte[]? logo)
    {
        var path = Path.Combine(Path.GetTempPath(), $"SimrsGramedika_SuratBPJS_{Guid.NewGuid():N}.pdf");
        Dokumen(s, namaRs, logo).GeneratePdf(path);
        return path;
    }

    internal static Document Dokumen(SuratBpjs s, string namaRs, byte[]? logo)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        static string Tgl(DateOnly t) => t.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
        var kelamin = s.JenisKelamin switch { "L" => "LAKI-LAKI", "P" => "PEREMPUAN", var v => v };
        return Document.Create(c => c.Page(page =>
        {
            page.Size(595, 390);
            page.MarginVertical(20);
            page.MarginHorizontal(32);
            page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().PaddingBottom(10).Row(r =>
            {
                var kiri = r.ConstantItem(120);
                if (SepReport.BisaDigambar(logo)) kiri.Height(30).Image(logo!).FitArea();
                r.RelativeItem().Column(k =>
                {
                    k.Item().AlignCenter().Text(s.Spri ? "SURAT PERINTAH RAWAT INAP" : "SURAT RENCANA KONTROL").FontSize(12).Bold();
                    k.Item().AlignCenter().Text(namaRs);
                });
                r.ConstantItem(120).AlignRight().Text("No. " + s.NoSurat).FontSize(9);
            });
            page.Content().Column(isi =>
            {
                isi.Item().Text($"Kepada Yth : {s.NamaDokter}");
                isi.Item().Text(s.NamaPoli);
                isi.Item().PaddingTop(6).Text("Mohon Pemeriksaan dan Penanganan Lebih Lanjut :");
                isi.Item().PaddingTop(4).Table(t =>
                {
                    t.ColumnsDefinition(k => { k.ConstantColumn(90); k.ConstantColumn(8); k.RelativeColumn(); });
                    foreach (var (judul, nilai) in new[]
                             {
                                 ("No. Kartu", s.NoKartu), ("Nama Pasien", $"{s.Nama} ( {kelamin} )"), ("Tgl. Lahir", s.TanggalLahir),
                                 ("Diagnosa Awal", s.Diagnosa), ("Tgl. Entri", Tgl(s.TanggalSurat)), ("Tgl. Kontrol", Tgl(s.TanggalRencana)),
                             })
                    {
                        t.Cell().PaddingVertical(1.5f).Text(judul);
                        t.Cell().PaddingVertical(1.5f).Text(":");
                        t.Cell().PaddingVertical(1.5f).Text(nilai);
                    }
                });
                isi.Item().PaddingTop(8).Text("Demikian atas bantuannya diucapkan banyak terima kasih");
                isi.Item().PaddingTop(10).Row(r =>
                {
                    r.RelativeItem().AlignBottom().Text($"Tgl. Cetak {DateTime.Now.ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture)}").FontSize(8);
                    r.ConstantItem(200).Column(k =>
                    {
                        k.Item().AlignCenter().Text("Mengetahui");
                        k.Item().PaddingTop(36).AlignCenter().Text(s.NamaDokter);
                    });
                });
            });
        }));
    }
}

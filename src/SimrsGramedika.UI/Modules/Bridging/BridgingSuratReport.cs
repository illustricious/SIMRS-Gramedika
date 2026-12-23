using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using SimrsGramedika.Data.Bridging;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Surat Rujukan (rptBridgingRujukanBPJS) dan Surat Rujuk Balik (rptBridgingSuratSRB).</summary>
internal static class BridgingSuratReport
{
    private static string Tgl(DateOnly t) => t.ToString("dd MMMM yyyy", CultureInfo.GetCultureInfo("id-ID"));

    public static string Rujukan(RujukanBpjs r, string namaRs, byte[]? logo) => Simpan("SURAT RUJUKAN RUMAH SAKIT", r.NoRujukan, namaRs, logo, isi =>
    {
        isi.Item().Text($"Kepada Yth : {r.NamaPoli}");
        isi.Item().Text(r.NamaPpk);
        isi.Item().PaddingTop(6).Text("Mohon pemeriksaan dan penanganan lebih lanjut penderita :");
        Daftar(isi,
        [
            ("Nama", r.Nama), ("Kelamin", r.JenisKelamin), ("No. Kartu BPJS", r.NoKartu), ("Diagnosa", $"{r.KodeDiagnosa} - {r.NamaDiagnosa}"),
            ("Rawat", r.Jenis == "1" ? "Rawat Inap" : "Rawat Jalan"), ("Tipe", r.Tipe.Length > 3 ? r.Tipe[3..] : r.Tipe), ("Keterangan", r.Catatan),
        ]);
        isi.Item().PaddingTop(8).Text("Demikian atas bantuannya, diucapkan banyak terima kasih.");
        isi.Item().PaddingTop(4).Text($"*) Rujukan Berlaku Sampai Dengan {Tgl(r.TanggalRujukan.AddDays(90))}").FontSize(8);
        isi.Item().Text($"**) Tanggal Rencana Berkunjung {Tgl(r.TanggalKunjungan)}").FontSize(8);
    }, Tgl(r.TanggalRujukan));

    public static string Prb(ProgramPrb p, string namaRs, byte[]? logo) => Simpan("SURAT RUJUK BALIK (PRB)", p.NoSrb, namaRs, logo, isi =>
    {
        Daftar(isi,
        [
            ("No. SEP", p.NoSep), ("No. Kartu", p.NoKartu), ("Nama", p.Nama), ("Alamat", p.Alamat), ("Email", p.Email),
            ("Program PRB", p.NamaProgram), ("Keterangan", p.Keterangan), ("Saran", p.Saran),
        ]);
        isi.Item().PaddingTop(8).Table(t =>
        {
            t.ColumnsDefinition(k => { k.ConstantColumn(40); k.RelativeColumn(); k.ConstantColumn(100); });
            foreach (var judul in new[] { "Jml", "Obat", "Signa" }) t.Cell().BorderBottom(1).Text(judul).Bold();
            foreach (var o in p.Obat)
            {
                t.Cell().Text(o.Jumlah);
                t.Cell().Text(o.Nama);
                t.Cell().Text($"{o.Signa1} x {o.Signa2}");
            }
        });
    }, Tgl(p.Tanggal), p.NamaDpjp);

    private static void Daftar(ColumnDescriptor isi, (string Judul, string Nilai)[] baris) => isi.Item().PaddingTop(4).Table(t =>
    {
        t.ColumnsDefinition(k => { k.ConstantColumn(100); k.ConstantColumn(8); k.RelativeColumn(); });
        foreach (var (judul, nilai) in baris)
        {
            t.Cell().PaddingVertical(1.5f).Text(judul);
            t.Cell().PaddingVertical(1.5f).Text(":");
            t.Cell().PaddingVertical(1.5f).Text(nilai);
        }
    });

    private static string Simpan(string judul, string nomor, string namaRs, byte[]? logo, Action<ColumnDescriptor> isi, string tanggal, string? ttd = null)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var path = Path.Combine(Path.GetTempPath(), $"SimrsGramedika_SuratBPJS_{Guid.NewGuid():N}.pdf");
        Document.Create(c => c.Page(page =>
        {
            // Tinggi mengikuti isi (A5 minimal) karena daftar obat bisa panjang.
            page.Size(595, 420);
            page.MarginVertical(20);
            page.MarginHorizontal(32);
            page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().PaddingBottom(10).Row(r =>
            {
                var kiri = r.ConstantItem(120);
                if (SepReport.BisaDigambar(logo)) kiri.Height(30).Image(logo!).FitArea();
                r.RelativeItem().Column(k =>
                {
                    k.Item().AlignCenter().Text(judul).FontSize(12).Bold();
                    k.Item().AlignCenter().Text(namaRs);
                });
                r.ConstantItem(120).AlignRight().Text("No. " + nomor).FontSize(9);
            });
            page.Content().Column(k =>
            {
                isi(k);
                k.Item().ShowEntire().PaddingTop(10).AlignRight().Width(200).Column(t =>
                {
                    t.Item().AlignCenter().Text(tanggal);
                    t.Item().AlignCenter().Text("Mengetahui");
                    t.Item().PaddingTop(34).AlignCenter().Text(ttd ?? "");
                });
            });
        })).GeneratePdf(path);
        return path;
    }
}

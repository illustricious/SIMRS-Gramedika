using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using SimrsGramedika.Data.Bridging;
using SkiaSharp;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Surat Elegibilitas Peserta dengan isi rptBridgingSEP Khanza (Print SEP Model 1).</summary>
internal static class SepReport
{
    public static string GeneratePdf(string noSep, SepData d, string namaRs, string prb, byte[]? logo)
    {
        var path = Path.Combine(Path.GetTempPath(), $"SimrsGramedika_SEP_{Guid.NewGuid():N}.pdf");
        Dokumen(noSep, d, namaRs, prb, logo).GeneratePdf(path);
        return path;
    }

    internal static Document Dokumen(string noSep, SepData d, string namaRs, string prb, byte[]? logo)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        static string Tgl(DateOnly t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string[] naik = ["", "VVIP", "VIP", "Kelas I", "Kelas II", "Kelas III", "ICCU", "ICU", "Diatas Kelas 1"];
        var kunjungan = "- " + (d.TujuanKunjungan == "0" ? "Konsultasi dokter(pertama)" : "Kunjungan Kontrol(ulangan)") + d.FlagProsedur switch
        {
            "0" => "\n- Prosedur Tidak Berkelanjutan", "1" => "\n- Prosedur dan Terapi Berkelanjutan", _ => "",
        };
        (string, string)[] kiri =
        [
            ("No. SEP", noSep), ("Tgl. SEP", Tgl(d.TanggalSep)), ("No. Kartu", $"{d.NoKartu} ( MR : {d.NoRm} )"), ("Nama Peserta", d.Nama),
            ("Tgl. Lahir", d.TanggalLahir), ("No.Telepon", d.NoTelp), ("Sub/Spesialis", d.NamaPoli), ("Dokter", d.NamaDpjp),
            ("Faskes Perujuk", d.NamaPpkRujukan), ("Diagnosa Awal", d.NamaDiagnosa), ("Catatan", d.Catatan),
        ];
        (string, string)[] kanan =
        [
            ("Peserta", d.Peserta), ("Jns. Rawat", d.RawatInap ? "Rawat Inap" : "Rawat Jalan"), ("Jns.Kunjungan", kunjungan), ("Poli Perujuk", "-"),
            ("Kls. Hak", "Kelas " + d.Kelas), ("Kls. Rawat", int.TryParse(d.NaikKelas, out var n) && n < naik.Length ? naik[n] : ""),
            ("Penjamin", d.LakaLantas switch
            {
                "1" => "Jasa Raharja", "2" => "Jasa Raharja & BPJS Ketenagakerjaan/Taspen",
                "3" => "BPJS Ketenagakerjaan, Taspen, dll", _ => "BPJS Kesehatan",
            }),
        ];

        return Document.Create(c => c.Page(page =>
        {
            page.Size(595, 390);
            page.MarginVertical(20);
            page.MarginLeft(42);
            page.MarginRight(20);
            page.DefaultTextStyle(x => x.FontSize(9));
            page.Header().PaddingBottom(8).Row(r =>
            {
                // Kolom kiri tetap ada tanpa logo supaya judul di tengah dan info PRB punya tempat.
                var kiri = r.ConstantItem(150);
                if (BisaDigambar(logo)) kiri.Height(30).Image(logo!).FitArea();
                r.RelativeItem().Column(k =>
                {
                    k.Item().AlignCenter().Text("SURAT ELEGIBILITAS PESERTA").FontSize(12);
                    k.Item().AlignCenter().Text(namaRs).FontSize(11);
                });
                r.ConstantItem(150).AlignRight().Text(prb).FontSize(9);
            });
            page.Content().Column(isi =>
            {
                isi.Item().Row(r =>
                {
                    r.RelativeItem(3).Element(e => Daftar(e, kiri, 78));
                    r.ConstantItem(12);
                    r.RelativeItem(2).Element(e => Daftar(e, kanan, 66));
                });
                isi.Item().PaddingTop(10).Row(r =>
                {
                    r.RelativeItem(3).Column(k =>
                    {
                        k.Item().Text("*Saya Menyetujui BPJS Kesehatan menggunakan informasi Medis Pasien jika diperlukan.").FontSize(7).Italic();
                        k.Item().Text("*SEP bukan sebagai bukti penjaminan peserta").FontSize(7).Italic();
                        k.Item().Text($"Dicetak {DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture)}").FontSize(7);
                    });
                    r.RelativeItem(2).Column(k =>
                    {
                        k.Item().AlignCenter().Text("Pasien/Keluarga Pasien");
                        k.Item().PaddingTop(34).AlignCenter().Text(d.Nama);
                    });
                });
            });
        }));
    }

    private static void Daftar(IContainer wadah, (string Judul, string Isi)[] baris, float lebar) => wadah.Table(t =>
    {
        t.ColumnsDefinition(k => { k.ConstantColumn(lebar); k.ConstantColumn(8); k.RelativeColumn(); });
        foreach (var (judul, isi) in baris)
        {
            t.Cell().PaddingVertical(1.5f).Text(judul);
            t.Cell().PaddingVertical(1.5f).Text(":");
            t.Cell().PaddingVertical(1.5f).Text(isi);
        }
    });

    internal static bool BisaDigambar(byte[]? logo)
    {
        if (logo is not { Length: > 0 }) return false;
        using var gambar = SKImage.FromEncodedData(logo);
        return gambar is not null;
    }
}

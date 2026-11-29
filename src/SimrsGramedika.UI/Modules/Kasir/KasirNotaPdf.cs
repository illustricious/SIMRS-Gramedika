using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SimrsGramedika.Data;
using SimrsGramedika.UI.Modules.Registrasi;

namespace SimrsGramedika.UI.Modules.Kasir;

/// <summary>
/// Nota billing dengan tata letak Khanza: rawat jalan mengikuti webapps/billing/LaporanBilling.php,
/// rawat inap mengikuti LaporanBilling2.php. Tambahan Gramedika: subtotal pada tiap kelompok biaya.
/// </summary>
public static class KasirNotaPdf
{
    private static readonly CultureInfo Id = CultureInfo.GetCultureInfo("id-ID");
    private const float Kecil = 7.5f;
    private const float Sedang = 9.75f;
    private const float Besar = 12f;
    private const float Margin = 28;

    /// <summary>Kelompok biaya: judul di nota, teks subtotal, dan jenis billing yang masuk.</summary>
    private sealed record Kelompok(string Judul, string Subtotal, string[] Jenis);

    private static readonly Kelompok[] Ralan =
    [
        new("Administrasi Rekam Medik", "", ["Registrasi"]),
        new("Tindakan", "Subtotal Tindakan",
            ["Ralan Dokter", "Ralan Dokter Paramedis", "Ralan Paramedis", "Laborat", "Radiologi"]),
        new("Operasi / VK", "Subtotal Operasi / VK", ["Operasi"]),
        new("Obat & BHP", "Subtotal Obat & BHP", ["Obat", "Retur Obat"]),
        new("Potongan Biaya", "Subtotal Potongan", ["Potongan"]),
        new("Tambahan Biaya", "Subtotal Tambahan", ["Tambahan"]),
    ];

    private static readonly Kelompok[] Ranap =
    [
        new("Registrasi", "", ["Registrasi"]),
        new("Ruang", "Total Kamar Inap", ["Kamar", "Harian", "Biaya Masuk", "Service"]),
        new("Rincian Biaya", "Total Tindakan",
            ["Ranap Dokter", "Ranap Dokter Paramedis", "Ranap Paramedis",
             "Ralan Dokter", "Ralan Dokter Paramedis", "Ralan Paramedis"]),
        new("Pemeriksaan Lab", "Total Periksa Lab", ["Laborat"]),
        new("Pemeriksaan Radiologi", "Total Periksa Radiologi", ["Radiologi"]),
        new("Operasi / VK", "Total Operasi", ["Operasi"]),
        new("Obat & BHP", "Total Obat & BHP", ["Obat", "Retur Obat"]),
        new("Resep Pulang", "Total Resep Pulang", ["Resep Pulang"]),
        new("Tambahan Biaya", "Total Tambahan", ["Tambahan"]),
        new("Potongan Biaya", "Total Potongan", ["Potongan"]),
    ];

    private static string Angka(decimal value) => value.ToString("#,0.####", Id);

    public static byte[] Buat(KasirKuitansi kuitansi, KopInstansi? kop = null, KasirNotaKepala? kepala = null)
    {
        var bill = kuitansi.Tagihan;
        kepala ??= new() { Identitas = [("No.RM", bill.NoRekamMedis), ("Nama Pasien", bill.NamaPasien)] };

        var susunan = bill.Ranap ? Ranap : Ralan;
        var kelompok = susunan
            .Select(k => (Info: k, Baris: bill.Rincian.Where(r => k.Jenis.Contains(r.Jenis)).ToArray()))
            .ToList();
        // Jenis yang tidak dikenal tetap tercetak supaya jumlah subtotal selalu sama dengan total tagihan.
        var lain = bill.Rincian.Where(r => !susunan.Any(k => k.Jenis.Contains(r.Jenis))).ToArray();
        if (lain.Length > 0) kelompok.Add((new("Biaya Lainnya", "Subtotal Biaya Lainnya", []), lain));
        kelompok.RemoveAll(k => k.Baris.Length == 0);

        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(Margin);
            page.DefaultTextStyle(style => style.FontFamily("Tahoma").FontSize(Kecil).FontColor(Colors.Black));
            Lebar(page.Content(), kepala.LebarNota, PageSizes.A4.Width - 2 * Margin).Column(body =>
            {
                Kop(body, kop, kepala.CaraBayar, bill.Ranap);
                Identitas(body, bill, kepala);
                if (bill.Ranap) RincianRanap(body, kelompok);
                else RincianRalan(body, kelompok);
                Ringkasan(body, kuitansi);
                if (bill.Ranap) TandaTanganRanap(body, kuitansi, kop, kepala);
                else TandaTanganRalan(body, kuitansi, kop, kepala);
            });
        })).GeneratePdf();
    }

    /// <summary>Lebar tabel nota seperti set_nota Khanza: persen halaman, atau piksel HTML.</summary>
    private static IContainer Lebar(IContainer isi, string setelan, float tersedia)
    {
        var teks = setelan.Trim().ToLowerInvariant();
        var persen = teks.EndsWith('%');
        if (!float.TryParse(teks.TrimEnd('%', 'p', 'x'), NumberStyles.Float, CultureInfo.InvariantCulture, out var nilai)
            || nilai <= 0) return isi;
        var lebar = persen ? tersedia * nilai / 100 : nilai * 0.75f;
        // Di bawah 200 pt kolom angka tidak muat; di atas lebar kertas dipotong ke lebar kertas.
        return isi.AlignLeft().Width(Math.Clamp(lebar, 200, tersedia));
    }

    private static void Kop(ColumnDescriptor body, KopInstansi? kop, string caraBayar, bool ranap)
    {
        body.Item().Row(row =>
        {
            var logo = row.RelativeItem(20);
            if (kop?.Logo is { Length: > 0 } gambar) logo.Width(34).Height(34).Image(gambar).FitArea();
            row.RelativeItem(60).Column(tengah =>
            {
                if (kop is null) return;
                tengah.Item().AlignCenter().Text(kop.Nama).FontSize(Besar);
                tengah.Item().AlignCenter().Text(kop.Alamat).AlignCenter();
                tengah.Item().AlignCenter().Text($"{kop.Kontak}, E-mail : {kop.Email}").AlignCenter();
                if (!ranap) tengah.Item().AlignCenter().Text("BILLING");
            });
            row.RelativeItem(20).Text(caraBayar).FontSize(Sedang);
        });
        if (!ranap) return;
        body.Item().PaddingVertical(3).LineHorizontal(0.6f).LineColor(Colors.Grey.Medium);
        body.Item().AlignCenter().Text("BILLING");
    }

    private static void Identitas(ColumnDescriptor body, KasirBillItem bill, KasirNotaKepala kepala)
    {
        var label = bill.Ranap ? 18 : 30;
        void Baris(string nama, string isi) => body.Item().Row(row =>
        {
            row.RelativeItem(label).Text(nama);
            row.RelativeItem(100 - label).Text(isi);
        });

        Baris("No.Nota", $": {bill.NoNota ?? "-"}");
        foreach (var (nama, isi) in kepala.Identitas) Baris(nama, $": {isi}");
        if (kepala.Dokter.Count > 0)
            Baris("Dokter", ": " + string.Join("\n  ", kepala.Dokter));
    }

    private static void RincianRalan(ColumnDescriptor body, List<(Kelompok Info, KasirRincian[] Baris)> kelompok)
    {
        foreach (var (info, baris) in kelompok)
            body.Item().PaddingTop(3).Row(row =>
            {
                row.RelativeItem(30).Text(info.Judul);
                row.RelativeItem(70).Column(isi =>
                {
                    foreach (var r in baris)
                        isi.Item().Row(kolom =>
                        {
                            kolom.RelativeItem(70).Text(r.Nama);
                            kolom.RelativeItem(9).AlignRight().Text(Angka(r.Jumlah));
                            kolom.RelativeItem(21).AlignRight().Text(Angka(r.Total));
                        });
                    if (info.Subtotal.Length > 0)
                        Subtotal(isi, info.Subtotal, baris.Sum(r => r.Total), 79, 21);
                });
            });
    }

    private static void RincianRanap(ColumnDescriptor body, List<(Kelompok Info, KasirRincian[] Baris)> kelompok)
    {
        foreach (var (info, baris) in kelompok)
        {
            // Judul kelompok menempel pada baris pertamanya supaya tidak tertinggal di akhir halaman.
            body.Item().PaddingTop(3).EnsureSpace(36).Column(isi =>
            {
                isi.Item().Text(info.Judul);
                foreach (var r in baris)
                    isi.Item().Row(row =>
                    {
                        var tambahan = r.Total - r.Tarif * r.Jumlah;
                        row.RelativeItem(18);
                        row.RelativeItem(40).Text(r.Nama);
                        row.RelativeItem(2).Text(":");
                        row.RelativeItem(10).AlignRight().Text(Angka(r.Tarif));
                        row.RelativeItem(5).AlignRight().Text(Angka(r.Jumlah));
                        row.RelativeItem(10).AlignRight().Text(tambahan == 0 ? "" : Angka(tambahan));
                        row.RelativeItem(15).AlignRight().Text(Angka(r.Total));
                    });
                if (info.Subtotal.Length > 0)
                    Subtotal(isi, info.Subtotal, baris.Sum(r => r.Total), 85, 15);
            });
        }
    }

    private static void Subtotal(ColumnDescriptor column, string label, decimal nilai, float kiri, float kanan) =>
        column.Item().PaddingBottom(1).Row(row =>
        {
            row.RelativeItem(kiri).AlignRight().Text($"{label} :").Bold();
            row.RelativeItem(kanan).BorderTop(0.6f).AlignRight().Text(Angka(nilai)).Bold();
        });

    /// <summary>Baris "Tagihan" dengan urutan dan istilah yang disimpan Khanza saat mencetak.</summary>
    private static void Ringkasan(ColumnDescriptor body, KasirKuitansi kuitansi)
    {
        var bill = kuitansi.Tagihan;
        var ppn = kuitansi.Pembayaran.Sum(p => p.BiayaAdmin);
        var bayar = kuitansi.Pembayaran.Sum(p => p.Jumlah);
        var piutang = kuitansi.Piutang.Sum(p => p.Jumlah);

        void Baris(string label, decimal nilai, bool besar = false) => body.Item().Row(row =>
        {
            row.RelativeItem(70).Text(label);
            var teks = row.RelativeItem(30).AlignRight().Text(Angka(nilai)).Bold();
            if (besar) teks.FontSize(Sedang);
        });

        body.Item().PaddingTop(4).LineHorizontal(0.6f).LineColor(Colors.Grey.Medium);
        Baris("TOTAL TAGIHAN", bill.Total);
        Baris("PPN", ppn);
        if (bill.Ranap)
        {
            Baris("TAGIHAN + PPN", bill.Total + ppn);
            Baris("DEPOSIT", bill.Deposit);
            Baris(piutang > 0 ? "EKSES" : "BAYAR", bayar);
        }
        else if (piutang > 0)
        {
            Baris("TAGIHAN + PPN", bill.Total + ppn);
            Baris("EKSES", bayar);
        }
        else Baris("TOTAL BAYAR", bill.Total + ppn, besar: true);

        foreach (var p in kuitansi.Pembayaran) Baris($"-  {p.AkunBayar}", p.Jumlah + p.BiayaAdmin);
        if (piutang > 0)
        {
            Baris("SISA PIUTANG", piutang);
            foreach (var p in kuitansi.Piutang) Baris($"-  {p.AkunPiutang}", p.Jumlah);
        }
        else if (bill.Ranap) Baris("KEMBALI", bill.SisaDeposit);
    }

    /// <summary>Jam memakai titik dua seperti Khanza, tidak mengikuti pemisah jam id-ID.</summary>
    private static string Waktu(KasirKuitansi kuitansi) =>
        kuitansi.WaktuBayar.ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture);

    private static string TempatTanggal(KasirKuitansi kuitansi, KopInstansi? kop) =>
        $"{kop?.Kota}, {Waktu(kuitansi)}".TrimStart(',', ' ');

    private static void Penanda(ColumnDescriptor column, KasirKuitansi kuitansi, KopInstansi? kop, KasirNotaKepala kepala)
    {
        var qr = KodeQr.Png(TandaTanganSurat.Teks(kop?.Nama ?? "", kop?.Kota ?? "", kepala.NamaPetugas,
            kepala.IdPetugas, Waktu(kuitansi)));
        column.Item().AlignCenter().Width(45).Height(45).Image(qr).FitArea();
        column.Item().AlignCenter().Text($"( {kepala.NamaPetugas} )");
    }

    private static void TandaTanganRalan(ColumnDescriptor body, KasirKuitansi kuitansi, KopInstansi? kop,
        KasirNotaKepala kepala) =>
        body.Item().PaddingTop(8).ShowEntire().Row(row =>
        {
            row.RelativeItem().Column(kiri =>
            {
                kiri.Item().Text(" ");
                kiri.Item().AlignCenter().Text("Petugas");
                Penanda(kiri, kuitansi, kop, kepala);
            });
            row.RelativeItem().Column(kanan =>
            {
                kanan.Item().AlignCenter().Text(TempatTanggal(kuitansi, kop));
                kanan.Item().AlignCenter().Text("Penanggung Jawab Pasien");
                kanan.Item().PaddingTop(45).AlignCenter().Text("(.............)");
            });
        });

    private static void TandaTanganRanap(ColumnDescriptor body, KasirKuitansi kuitansi, KopInstansi? kop,
        KasirNotaKepala kepala) =>
        body.Item().PaddingTop(12).ShowEntire().Column(bawah =>
        {
            bawah.Item().Row(row =>
            {
                row.RelativeItem(40).Column(kiri =>
                {
                    kiri.Item().AlignCenter().Text("Mengetahui,");
                    kiri.Item().AlignCenter().Text("a/n Direktur");
                    kiri.Item().AlignCenter().Text("Kabid Umum & Keuangan");
                    kiri.Item().PaddingTop(45).AlignCenter().Text("( ............................. )");
                });
                row.RelativeItem(20);
                row.RelativeItem(40).Column(kanan =>
                {
                    kanan.Item().Text(" ");
                    kanan.Item().AlignCenter().Text(TempatTanggal(kuitansi, kop));
                    kanan.Item().AlignCenter().Text("Kasir");
                    Penanda(kanan, kuitansi, kop, kepala);
                });
            });
            bawah.Item().PaddingTop(10).Text("NB : Mohon maaf apabila ada tagihan yang belum tertagihkan dalam perincian " +
                "ini akan ditagihkan kemudian, dan apabila berlebih akan dikembalikan.");
        });
}

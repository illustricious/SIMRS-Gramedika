using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using SimrsGramedika.Data.Keuangan;

namespace SimrsGramedika.Data;

public partial class KasirRepository
{
    private const string ResepPulang = "Resep Pulang";

    private async Task<KasirBillItem> LengkapiTagihanRanapAsync(KasirBillItem bill, CancellationToken ct)
    {
        var rawat = bill.NoRawat;
        var rows = bill.Rincian.ToList();
        rows.AddRange(await MuatLayananRanapAsync(rawat, ct));
        var bayi = await BayiGabungAsync(rawat, ct);
        foreach (var anak in bayi)
            rows.AddRange((await MuatLayananRanapAsync(anak, ct)).Select(r => r with { Nama = "Bayi · " + r.Nama }));

        var obat = rows.Where(r => r.Jenis == Obat || r.Jenis == ReturObat).Sum(r => r.Total);
        if (obat > 0 && await db.Database.SqlQuery<bool>($"""
            SELECT (tampilkan_ppnobat_ranap='Yes') IS TRUE AS Value FROM set_nota LIMIT 1
            """).FirstOrDefaultAsync(ct))
        {
            var ppn = decimal.Round(obat * 0.11m, 0, MidpointRounding.AwayFromZero);
            if (ppn > 0) rows.Add(new(Obat, PpnObat, ppn, 1, ppn));
        }

        rows.AddRange(await MuatPenyesuaianAsync(rawat, ct));
        var deposit = await db.Database.SqlQuery<decimal>($"""
            SELECT CAST(COALESCE(SUM(besar_deposit),0) AS DECIMAL(20,4)) AS Value FROM deposit WHERE no_rawat={rawat}
            """).SingleAsync(ct);

        var alasan = bill.AlasanBelumBisaBayar;
        // Khanza hanya menagih satu bayi per ibu; data dengan lebih dari satu diselesaikan di sana.
        if (alasan is null && bayi.Count > 1) alasan = BayarDiKhanza;
        foreach (var kunjungan in bayi.Prepend(rawat))
        {
            alasan ??= await CekKomponenLainAsync(kunjungan, bayi: kunjungan != rawat, ct);
            if (alasan is null && kunjungan != rawat && await db.Database.SqlQuery<bool>($"""
                SELECT (EXISTS(SELECT 1 FROM kamar_inap WHERE no_rawat={kunjungan}) OR
                    EXISTS(SELECT 1 FROM billing WHERE no_rawat={kunjungan})) AS Value
                """).SingleAsync(ct))
                alasan = BayarDiKhanza; // Bayi dengan kamar atau billing sendiri tidak dihitung di sini.
            if (alasan is null && (await AdaPermintaanTertundaAsync(kunjungan, true, ct) || await db.Database.SqlQuery<bool>($"""
                SELECT EXISTS(SELECT 1 FROM permintaan_resep_pulang WHERE no_rawat={kunjungan} AND status='Belum') AS Value
                """).SingleAsync(ct)))
                alasan = "Masih ada permintaan penunjang atau resep yang menunggu. Selesaikan atau batalkan sebelum pelunasan.";
        }

        var total = rows.Sum(r => r.Total);
        if (alasan is null && rows.Any(NilaiTidakWajar)) alasan = BayarDiKhanza;
        if (alasan is null && total < 0) alasan = PotonganBerlebih;
        return bill with { Rincian = rows, Total = total, Deposit = deposit, AlasanBelumBisaBayar = alasan };
    }

    private Task<List<string>> BayiGabungAsync(string noRawatIbu, CancellationToken ct) =>
        db.Database.SqlQuery<string>($"SELECT no_rawat2 AS Value FROM ranap_gabung WHERE no_rawat={noRawatIbu}")
            .OrderBy(nomor => nomor).ToListAsync(ct);

    private async Task<List<KasirRincian>> MuatLayananRanapAsync(string noRawat, CancellationToken ct)
    {
        var rows = new List<KasirRincian>();
        rows.AddRange(await MuatRincianTindakanObatAsync(noRawat, true, ct));
        rows.AddRange(await MuatPenunjangAsync(noRawat, true, ct));
        rows.AddRange(await MuatReturObatRanapAsync(noRawat, ct));
        var obatLangsung = await MuatTagihanObatLangsungAsync(noRawat, ct);
        if (obatLangsung > 0) rows.Add(new(Obat, "Obat & BHP", obatLangsung, 1, obatLangsung));
        rows.AddRange(await db.Database.SqlQuery<KasirRincian>($"""
            SELECT 'Resep Pulang' AS Jenis,b.nama_brng AS Nama,CAST(r.harga AS DECIMAL(20,4)) AS Tarif,
                   CAST(SUM(r.jml_barang) AS DECIMAL(20,4)) AS Jumlah,CAST(SUM(r.total) AS DECIMAL(20,4)) AS Total
            FROM resep_pulang r JOIN databarang b ON b.kode_brng=r.kode_brng
            WHERE r.no_rawat={noRawat}
            GROUP BY b.kode_brng,b.nama_brng,r.harga
            ORDER BY b.nama_brng,r.harga,b.kode_brng
            """).ToListAsync(ct));
        rows.AddRange(await MuatOperasiAsync(noRawat, ct));
        return rows;
    }

    private async Task TambahJurnalLayananRanapAsync(KasirBillItem bill, List<JurnalLine> lines,
        Dictionary<string, string> akun, MySqlConnection conn, MySqlTransaction tx, CancellationToken ct)
    {
        var ppn = bill.Rincian.Where(r => r.Jenis == Obat && r.Nama == PpnObat).Sum(r => r.Total);
        if (ppn > 0)
        {
            var akunUmum = await JurnalPoster.ReadAkunAsync(conn, tx, "set_akun", ct);
            TambahKredit(lines, akunUmum.GetValueOrDefault("PPN_Keluaran", ""), PpnObat, ppn);
        }

        TambahJurnalPenyesuaian(lines, bill, akun, "Ranap");
        TambahKredit(lines, akun.GetValueOrDefault("Resep_Pulang_Ranap", ""), ResepPulang,
            bill.Rincian.Where(r => r.Jenis == ResepPulang).Sum(r => r.Total));

        var akunRalan = await JurnalPoster.ReadAkunAsync(conn, tx, "set_akun_ralan", ct);
        var bhpOperasi = bill.Rincian.Where(r => r.Jenis == Obat && r.Nama.Contains(BhpOperasi)).Sum(r => r.Total);
        var layanan = new (string Nama, decimal Biaya)[]
        {
            ("Tindakan", bill.Rincian.Where(r => r.Jenis is "Ranap Dokter" or "Ranap Paramedis" or "Ranap Dokter Paramedis"
                or "Ralan Dokter" or "Ralan Paramedis" or RalanDokterParamedis).Sum(r => r.Total)),
            (Laborat, bill.Rincian.Where(r => r.Jenis == Laborat).Sum(r => r.Total)),
            (Radiologi, bill.Rincian.Where(r => r.Jenis == Radiologi).Sum(r => r.Total)),
            (Obat, bill.Rincian.Where(r => r.Jenis == Obat).Sum(r => r.Total) - ppn - bhpOperasi),
            (Operasi, bill.Rincian.Where(r => r.Jenis == Operasi).Sum(r => r.Total) + bhpOperasi)
        };
        var suspenLayanan = layanan.SelectMany(item => new[]
        {
            (item.Nama, Rekening: akun.GetValueOrDefault($"Suspen_Piutang_{item.Nama}_Ranap", "")),
            (item.Nama, Rekening: akunRalan.GetValueOrDefault($"Suspen_Piutang_{item.Nama}_Ralan", ""))
        }).Where(x => !string.IsNullOrWhiteSpace(x.Rekening))
            .GroupBy(x => x.Rekening, StringComparer.OrdinalIgnoreCase);
        var saldoLayanan = new Dictionary<string, decimal>();
        // Tindakan bayi rawat gabung dijurnal atas No. Rawat bayi.
        var bayi = (await BayiGabungAsync(bill.NoRawat, ct)).FirstOrDefault() ?? bill.NoRawat;
        foreach (var rekening in suspenLayanan)
        {
            var saldo = await db.Database.SqlQuery<decimal>($"""
                SELECT CAST(COALESCE(SUM(d.debet-d.kredit),0) AS DECIMAL(20,4)) AS Value
                FROM jurnal j JOIN detailjurnal d ON d.no_jurnal=j.no_jurnal
                WHERE j.no_bukti IN ({bill.NoRawat},{bayi}) AND d.kd_rek={rekening.Key}
                """).SingleAsync(ct);
            if (saldo == 0) continue;

            var jenis = rekening.Select(x => x.Nama).Distinct().ToArray();
            if (saldo < 0 || jenis.Length != 1)
                throw new InvalidOperationException("Saldo suspen Rawat Inap ambigu. Rekonsiliasi di Keuangan sebelum melunasi.");
            saldoLayanan[jenis[0]] = saldoLayanan.GetValueOrDefault(jenis[0]) + saldo;
            TambahKredit(lines, rekening.Key, "Pelunasan Suspen Rawat Inap", saldo);
        }

        foreach (var item in layanan)
        {
            var belumDijurnal = item.Biaya - saldoLayanan.GetValueOrDefault(item.Nama);
            if (belumDijurnal < 0)
                throw new InvalidOperationException($"Saldo suspen {item.Nama} melebihi tagihan. Rekonsiliasi di Keuangan sebelum melunasi.");
            TambahKredit(lines, akun.GetValueOrDefault($"{item.Nama}_Ranap", ""), item.Nama, belumDijurnal);
        }

        var retur = -bill.Rincian.Where(r => r.Jenis == ReturObat).Sum(r => r.Total);
        if (retur > 0)
        {
            TambahDebit(lines, akun.GetValueOrDefault("Retur_Obat_Ranap", ""), "Retur Obat Ranap", retur);
            TambahKredit(lines, akun.GetValueOrDefault("HPP_Obat_Rawat_Inap", ""), "HPP Persediaan Obat Rawat Inap", retur);
            TambahDebit(lines, akun.GetValueOrDefault("Persediaan_Obat_Rawat_Inap", ""), "Persediaan Obat Rawat Inap", retur);
        }
    }

    private async Task<List<KasirRincian>> MuatReturObatRanapAsync(string noRawat, CancellationToken ct) =>
        await db.Database.SqlQuery<KasirRincian>($"""
            SELECT '{ReturObat}' AS Jenis,b.nama_brng AS Nama,
                   CAST(x.h_retur AS DECIMAL(20,4)) AS Tarif,
                   CAST(SUM(x.jml_retur)*-1 AS DECIMAL(20,4)) AS Jumlah,
                   CAST(SUM(x.subtotal)*-1 AS DECIMAL(20,4)) AS Total
            FROM returjual h JOIN detreturjual x ON x.no_retur_jual=h.no_retur_jual
            JOIN databarang b ON b.kode_brng=x.kode_brng
            WHERE LEFT(h.no_retur_jual,17)={noRawat}
            GROUP BY b.kode_brng,b.nama_brng,x.h_retur
            ORDER BY b.nama_brng,x.h_retur
            """).ToListAsync(ct);
}

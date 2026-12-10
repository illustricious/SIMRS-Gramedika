using Microsoft.EntityFrameworkCore;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Farmasi;

namespace SimrsGramedika.Data;

public sealed record ReturObatRanapItem(string KodeBarang, string NamaBarang, string KodeSatuan, string Satuan,
    string NoBatch, string NoFaktur, string KodeBangsal, decimal Diberikan, decimal SudahDiretur,
    decimal Sisa, decimal HargaBeli, decimal Stok);

public sealed record ReturObatRanapInput(ReturObatRanapItem Barang, decimal Jumlah);
public sealed record ReturObatDokumen(string Nomor, DateTime Tanggal, string Lokasi, int Baris, decimal Nilai);

public partial class KasirRepository
{
    private const string ReturObat = "Retur Obat";

    public async Task<IReadOnlyList<ReturObatRanapItem>> DaftarObatBisaDireturAsync(string noRawat, bool ranap = true,
        CancellationToken ct = default) => await db.Database.SqlQuery<ReturObatRanapItem>($"""
            SELECT d.kode_brng AS KodeBarang,b.nama_brng AS NamaBarang,b.kode_sat AS KodeSatuan,s.satuan AS Satuan,
                   d.no_batch AS NoBatch,d.no_faktur AS NoFaktur,COALESCE(d.kd_bangsal,'') AS KodeBangsal,
                   CAST(SUM(d.jml) AS DECIMAL(20,4)) AS Diberikan,
                   CAST(COALESCE(r.sudah,0) AS DECIMAL(20,4)) AS SudahDiretur,
                   CAST(SUM(d.jml)-COALESCE(r.sudah,0) AS DECIMAL(20,4)) AS Sisa,
                   CAST(MAX(COALESCE(d.h_beli,b.h_beli,0)) AS DECIMAL(20,4)) AS HargaBeli,
                   CAST(COALESCE(g.stok,0) AS DECIMAL(20,4)) AS Stok
            FROM detail_pemberian_obat d
            JOIN databarang b ON b.kode_brng=d.kode_brng
            JOIN kodesatuan s ON s.kode_sat=b.kode_sat
            LEFT JOIN (
                SELECT h.kd_bangsal,x.kode_brng,x.no_batch,x.no_faktur,SUM(x.jml_retur) sudah
                FROM returjual h JOIN detreturjual x ON x.no_retur_jual=h.no_retur_jual
                WHERE LEFT(h.no_retur_jual,17)={noRawat}
                GROUP BY h.kd_bangsal,x.kode_brng,x.no_batch,x.no_faktur
            ) r ON r.kd_bangsal=d.kd_bangsal AND r.kode_brng=d.kode_brng AND r.no_batch=d.no_batch AND r.no_faktur=d.no_faktur
            LEFT JOIN gudangbarang g ON g.kode_brng=d.kode_brng AND g.kd_bangsal=d.kd_bangsal
                AND g.no_batch=d.no_batch AND g.no_faktur=d.no_faktur
            WHERE d.no_rawat={noRawat} AND d.status={(ranap ? "Ranap" : "Ralan")}
            GROUP BY d.kode_brng,b.nama_brng,b.kode_sat,s.satuan,d.no_batch,d.no_faktur,d.kd_bangsal,r.sudah,g.stok
            HAVING SUM(d.jml)>COALESCE(r.sudah,0)
            ORDER BY b.nama_brng,d.no_batch,d.no_faktur
            """).ToListAsync(ct);

    public async Task<string> NomorReturObatBerikutnyaAsync(string noRawat, CancellationToken ct = default)
    {
        var rows = await db.Database.SqlQuery<string>($"""
            SELECT no_retur_jual AS Value FROM returjual WHERE no_retur_jual LIKE CONCAT({noRawat},'%')
            ORDER BY CAST(RIGHT(no_retur_jual,2) AS UNSIGNED) DESC LIMIT 1
            """).ToListAsync(ct);
        var nomor = rows.Count == 0 ? 0 : int.TryParse(rows[0][^2..], out var akhir) ? akhir : 0;
        if (nomor >= 99) throw new InvalidOperationException("Nomor retur untuk kunjungan ini sudah penuh.");
        return noRawat + (nomor + 1).ToString("00");
    }

    public async Task SimpanReturObatAsync(string noRawat, string noRm, string nomor, DateTime tanggal,
        IReadOnlyList<ReturObatRanapInput> input, bool ranap, AuthenticatedUser user, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await SimpanReturObatDalamTransaksiAsync(noRawat, noRm, nomor, tanggal, input, ranap, user, ct);
        await tx.CommitAsync(ct);
    }

    public async Task KoreksiNotaDanReturObatAsync(RencanaBatalNota nota, string nomor, DateTime tanggal,
        IReadOnlyList<ReturObatRanapInput> input, AuthenticatedUser user, CancellationToken ct = default)
    {
        if (nota.Piutang || nota.Deposit != 0 || nota.PengembalianDeposit != 0)
            throw new InvalidOperationException("Koreksi retur ini hanya untuk nota pelunasan tanpa piutang atau deposit.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await BatalkanNotaDalamTransaksiAsync(nota, user, ct);
        await SimpanReturObatDalamTransaksiAsync(nota.NoRawat, nota.NoRekamMedis, nomor, tanggal, input, nota.Ranap, user, ct);
        await tx.CommitAsync(ct);
    }

    private async Task SimpanReturObatDalamTransaksiAsync(string noRawat, string noRm, string nomor, DateTime tanggal,
        IReadOnlyList<ReturObatRanapInput> input, bool ranap, AuthenticatedUser user, CancellationToken ct)
    {
        if (!user.HasPermission(ReturJualRepository.Permission))
            throw new InvalidOperationException("Akun tidak memiliki hak retur dari pembeli.");
        if (input.Count == 0) throw new ArgumentException("Tambahkan obat yang akan diretur.");
        if (input.Any(x => x.Jumlah <= 0 || x.Jumlah != Bulatkan(x.Jumlah)))
            throw new ArgumentException("Jumlah retur harus positif dan maksimal empat desimal.");
        if (input.Select(x => (x.Barang.KodeBarang, x.Barang.NoBatch, x.Barang.NoFaktur)).Distinct().Count() != input.Count)
            throw new ArgumentException("Obat, batch dan faktur yang sama hanya boleh ada satu kali di draf.");
        var lokasi = input[0].Barang.KodeBangsal;
        if (string.IsNullOrWhiteSpace(lokasi) || input.Any(x => x.Barang.KodeBangsal != lokasi))
            throw new InvalidOperationException("Semua obat dalam retur harus berasal dari lokasi stok yang sama.");
        if (nomor.Length > 20 || !nomor.StartsWith(noRawat, StringComparison.Ordinal))
            throw new ArgumentException("Nomor retur tidak cocok dengan kunjungan.");

        // Bayi rawat gabung ditagih lewat kunjungan ibu: kunci ibu lebih dulu, lalu bayi, agar urutan kunci selalu sama.
        var ibu = await IbuRawatGabungAsync(noRawat, ct);
        if (ibu is not null)
        {
            if (!ranap) throw new InvalidOperationException("Bayi rawat gabung hanya memiliki kunjungan rawat inap.");
            var regIbu = await KunjunganRanap.KunciAsync(db, ibu, ct);
            if (regIbu.Status == SimrsGramedika.Core.Entities.StatusRegistrasi.Batal || await SudahDiverifikasiAsync(ibu, regIbu.StatusBayar, ct))
                throw new InvalidOperationException("Tagihan ibu sudah diverifikasi; retur obat bayi harus diselesaikan di Khanza.");
        }
        var reg = await KunjunganRanap.KunciAsync(db, noRawat, ct);
        var statusKunjungan = ranap ? SimrsGramedika.Core.Entities.StatusLanjut.RawatInap : SimrsGramedika.Core.Entities.StatusLanjut.RawatJalan;
        if (reg.StatusLanjut != statusKunjungan || reg.Status == SimrsGramedika.Core.Entities.StatusRegistrasi.Batal)
            throw new InvalidOperationException($"Retur obat ini hanya dapat dibuat untuk kunjungan {(ranap ? "rawat inap" : "rawat jalan")} yang aktif.");
        if (reg.NoRekamMedis != noRm) throw new InvalidOperationException("Data pasien berubah. Muat ulang kunjungan.");
        if (await SudahDiverifikasiAsync(noRawat, reg.StatusBayar, ct))
            throw new InvalidOperationException("Tagihan sudah diverifikasi; retur obat harus diselesaikan di Khanza.");

        var noReturRows = await db.Database.SqlQuery<string>($"""
            SELECT no_retur_jual AS Value FROM returjual WHERE LEFT(no_retur_jual,17)={noRawat} FOR UPDATE
            """).ToListAsync(ct);
        var urut = noReturRows.Select(x => int.TryParse(x.Length >= 2 ? x[^2..] : "", out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        if (urut > 99 || nomor != noRawat + urut.ToString("00"))
            throw new InvalidOperationException("Nomor retur sudah berubah. Muat ulang draf.");

        var cek = await DaftarObatBisaDireturAsync(noRawat, ranap, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO returjual(no_retur_jual,tgl_retur,nip,no_rkm_medis,kd_bangsal)
            VALUES ({nomor},{tanggal.Date},{user.KodeLegacy},{noRm},{lokasi})
            """, ct);

        var waktu = await db.Database.SqlQuery<DateTime>($"SELECT NOW() AS Value").SingleAsync(ct);
        foreach (var item in input.OrderBy(x => x.Barang.KodeBarang, StringComparer.Ordinal))
        {
            var asal = cek.SingleOrDefault(x => x.KodeBarang == item.Barang.KodeBarang
                && x.NoBatch == item.Barang.NoBatch && x.NoFaktur == item.Barang.NoFaktur
                && x.KodeBangsal == item.Barang.KodeBangsal)
                ?? throw new InvalidOperationException($"Obat {item.Barang.NamaBarang} sudah berubah. Muat ulang.");
            if (item.Jumlah > asal.Sisa || item.Barang.HargaBeli != asal.HargaBeli)
                throw new InvalidOperationException($"Jumlah atau HPP {asal.NamaBarang} melebihi sisa obat yang diberikan.");

            var stok = await db.Database.SqlQuery<decimal>($"""
                SELECT CAST(stok AS DECIMAL(20,4)) AS Value FROM gudangbarang
                WHERE kode_brng={asal.KodeBarang} AND kd_bangsal={lokasi} AND no_batch={asal.NoBatch} AND no_faktur={asal.NoFaktur}
                FOR UPDATE
                """).ToListAsync(ct);
            var awal = stok.FirstOrDefault();
            var akhir = awal + item.Jumlah;
            if (asal.NoBatch.Length > 0 || asal.NoFaktur.Length > 0)
            {
                var batch = await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE data_batch SET sisa=sisa+{item.Jumlah}
                    WHERE kode_brng={asal.KodeBarang} AND no_batch={asal.NoBatch} AND no_faktur={asal.NoFaktur}
                    """, ct);
                if (batch != 1) throw new InvalidOperationException($"Batch obat {asal.NamaBarang} tidak ditemukan.");
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur)
                VALUES ({asal.KodeBarang},{lokasi},{item.Jumlah},{asal.NoBatch},{asal.NoFaktur})
                ON DUPLICATE KEY UPDATE stok=stok+{item.Jumlah}
                """, ct);
            var subtotal = item.Jumlah * asal.HargaBeli;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO detreturjual(no_retur_jual,nota_jual,kode_brng,kode_sat,jml_jual,h_jual,jml_retur,h_retur,subtotal,no_batch,no_faktur)
                VALUES ({nomor},{noRawat},{asal.KodeBarang},{asal.KodeSatuan},0,0,{item.Jumlah},{asal.HargaBeli},{subtotal},{asal.NoBatch},{asal.NoFaktur})
                """, ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
                VALUES ({asal.KodeBarang},{awal},{item.Jumlah},0,{akhir},'Retur Jual',{tanggal.Date},{waktu.TimeOfDay},
                    {user.KodeLegacy},{lokasi},'Simpan',{asal.NoBatch},{asal.NoFaktur},{$"{nomor} {noRawat}"})
                """, ct);
        }
    }

    private Task<string?> IbuRawatGabungAsync(string noRawat, CancellationToken ct) =>
        db.Database.SqlQuery<string>($"SELECT no_rawat AS Value FROM ranap_gabung WHERE no_rawat2={noRawat}")
            .Cast<string?>().FirstOrDefaultAsync(ct);

    private async Task<bool> SudahDiverifikasiAsync(string noRawat, SimrsGramedika.Core.Entities.StatusBayar? statusBayar, CancellationToken ct) =>
        statusBayar == SimrsGramedika.Core.Entities.StatusBayar.SudahBayar
        || await TagihanKunjungan.SudahDitagihAsync(db, noRawat, ct)
        || await db.Database.SqlQuery<bool>($"""
            SELECT (EXISTS(SELECT 1 FROM nota_inap WHERE no_rawat={noRawat}) OR
                    EXISTS(SELECT 1 FROM nota_jalan WHERE no_rawat={noRawat})) AS Value
            """).SingleAsync(ct);

    public async Task<IReadOnlyList<ReturObatDokumen>> DaftarReturObatKunjunganAsync(string noRawat,
        CancellationToken ct = default) => await db.Database.SqlQuery<ReturObatDokumen>($"""
            SELECT h.no_retur_jual AS Nomor,h.tgl_retur AS Tanggal,h.kd_bangsal AS Lokasi,
                   COUNT(x.kode_brng) AS Baris,CAST(COALESCE(SUM(x.subtotal),0) AS DECIMAL(20,4)) AS Nilai
            FROM returjual h JOIN detreturjual x ON x.no_retur_jual=h.no_retur_jual
            WHERE LEFT(h.no_retur_jual,17)={noRawat} AND x.nota_jual={noRawat}
            GROUP BY h.no_retur_jual,h.tgl_retur,h.kd_bangsal
            ORDER BY h.tgl_retur DESC,h.no_retur_jual DESC
            """).ToListAsync(ct);

    public async Task BatalkanReturObatAsync(string noRawat, string noRetur, bool ranap, AuthenticatedUser user,
        CancellationToken ct = default)
    {
        if (!user.HasPermission(ReturJualRepository.Permission))
            throw new InvalidOperationException("Akun tidak memiliki hak retur dari pembeli.");
        if (!noRetur.StartsWith(noRawat, StringComparison.Ordinal) || noRetur.Length != noRawat.Length + 2)
            throw new ArgumentException("Nomor retur tidak cocok dengan kunjungan.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ibu = await IbuRawatGabungAsync(noRawat, ct);
        if (ibu is not null)
        {
            var regIbu = await KunjunganRanap.KunciAsync(db, ibu, ct);
            if (await SudahDiverifikasiAsync(ibu, regIbu.StatusBayar, ct))
                throw new InvalidOperationException("Retur tidak dapat dibatalkan setelah tagihan ibu disimpan.");
        }
        var reg = await KunjunganRanap.KunciAsync(db, noRawat, ct);
        var statusKunjungan = ranap ? SimrsGramedika.Core.Entities.StatusLanjut.RawatInap : SimrsGramedika.Core.Entities.StatusLanjut.RawatJalan;
        if (reg.StatusLanjut != statusKunjungan || reg.Status == SimrsGramedika.Core.Entities.StatusRegistrasi.Batal)
            throw new InvalidOperationException("Jenis kunjungan berubah atau registrasi sudah dibatalkan.");
        if (await SudahDiverifikasiAsync(noRawat, reg.StatusBayar, ct))
            throw new InvalidOperationException("Retur tidak dapat dibatalkan setelah tagihan disimpan.");

        var header = await db.Database.SqlQuery<string>($"""
            SELECT kd_bangsal AS Value FROM returjual
            WHERE no_retur_jual={noRetur} AND LEFT(no_retur_jual,17)={noRawat} FOR UPDATE
            """).SingleOrDefaultAsync(ct) ?? throw new InvalidOperationException("Dokumen retur tidak ditemukan.");
        var rows = await db.Database.SqlQuery<ReturObatRanapItem>($"""
            SELECT x.kode_brng AS KodeBarang,b.nama_brng AS NamaBarang,x.kode_sat AS KodeSatuan,s.satuan AS Satuan,
                   x.no_batch AS NoBatch,x.no_faktur AS NoFaktur,{header} AS KodeBangsal,
                   CAST(x.jml_retur AS DECIMAL(20,4)) AS Diberikan,CAST(0 AS DECIMAL(20,4)) AS SudahDiretur,
                   CAST(x.jml_retur AS DECIMAL(20,4)) AS Sisa,CAST(x.h_retur AS DECIMAL(20,4)) AS HargaBeli,
                   CAST(0 AS DECIMAL(20,4)) AS Stok
            FROM detreturjual x JOIN databarang b ON b.kode_brng=x.kode_brng
            JOIN kodesatuan s ON s.kode_sat=x.kode_sat
            WHERE x.no_retur_jual={noRetur} AND x.nota_jual={noRawat} FOR UPDATE
            """).ToListAsync(ct);
        if (rows.Count == 0) throw new InvalidOperationException("Rincian retur kosong atau dokumen bukan retur kunjungan ini.");
        if (await db.Database.SqlQuery<bool>($"SELECT EXISTS(SELECT 1 FROM jurnal WHERE no_bukti={noRetur}) AS Value").SingleAsync(ct))
            throw new InvalidOperationException("Dokumen retur sudah dijurnal. Batalkan melalui prosedur keuangan Khanza.");

        var waktu = await db.Database.SqlQuery<DateTime>($"SELECT NOW() AS Value").SingleAsync(ct);
        foreach (var item in rows.OrderBy(x => x.KodeBarang, StringComparer.Ordinal))
        {
            var batch = item.NoBatch.Length > 0 || item.NoFaktur.Length > 0;
            var stok = await db.Database.SqlQuery<decimal>($"""
                SELECT CAST(stok AS DECIMAL(20,4)) AS Value FROM gudangbarang
                WHERE kode_brng={item.KodeBarang} AND kd_bangsal={header} AND no_batch={item.NoBatch} AND no_faktur={item.NoFaktur} FOR UPDATE
                """).ToListAsync(ct);
            if (stok.Count == 0 || stok[0] < item.Diberikan)
                throw new InvalidOperationException($"Stok {item.NamaBarang} sudah dipakai; retur tidak dapat dibatalkan.");
            if (batch && await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE data_batch SET sisa=sisa-{item.Diberikan}
                    WHERE kode_brng={item.KodeBarang} AND no_batch={item.NoBatch} AND no_faktur={item.NoFaktur} AND sisa>={item.Diberikan}
                    """, ct) != 1)
                throw new InvalidOperationException($"Sisa batch {item.NamaBarang} sudah berubah; retur tidak dapat dibatalkan.");
            if (await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE gudangbarang SET stok=stok-{item.Diberikan}
                    WHERE kode_brng={item.KodeBarang} AND kd_bangsal={header} AND no_batch={item.NoBatch} AND no_faktur={item.NoFaktur} AND stok>={item.Diberikan}
                    """, ct) != 1)
                throw new InvalidOperationException($"Stok {item.NamaBarang} berubah saat pembatalan.");
            var akhir = stok[0] - item.Diberikan;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
                VALUES ({item.KodeBarang},{stok[0]},0,{item.Diberikan},{akhir},'Retur Jual',{waktu.Date},{waktu.TimeOfDay},
                    {user.KodeLegacy},{header},'Hapus',{item.NoBatch},{item.NoFaktur},{noRetur})
                """, ct);
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM returjual WHERE no_retur_jual={noRetur}", ct);
        await tx.CommitAsync(ct);
    }
}

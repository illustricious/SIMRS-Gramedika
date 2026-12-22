using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Utd;

public sealed record UtdBhp(string Kode, double Jumlah);

public sealed record UtdDonorData(string NoPendonor, DateTime Tanggal, string Dinas, string Tensi, int NoBag, string JenisBag, string JenisDonor,
    string TempatAftap, string PetugasAftap, string Hbsag, string Hcv, string Hiv, string Sifilis, string Malaria, string PetugasSaring)
{
    public bool Reaktif => new[] { Hbsag, Hcv, Hiv, Sifilis, Malaria }.Contains("Positif");
}

/// <summary>
/// Donor (UTDDonor), Pencekalan (UTDCekalDarah), Pemisahan Komponen (UTDPemisahanDarah), dan BHP rusak (UTDMedisRusak/UTDPenunjangRusak).
/// Beda dari Java: satu transaksi, stok BHP UTD tidak boleh minus, donasi yang hasil saringnya reaktif tidak bisa dipisah menjadi
/// komponen (WHO: darah reaktif tidak boleh dipakai), dan data yang sudah dipakai tahap berikutnya tidak bisa dihapus.
/// </summary>
public sealed class UtdService(DatabaseSettings settings, AuthenticatedUser user)
{
    public async Task<(List<(string Kode, string Nama)> Pendonor, List<(string Kode, string Nama)> Petugas)> ReferensiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var d = (await db.QueryAsync("SELECT no_pendonor,CONCAT(nama,' (',golongan_darah,resus,')') AS nama FROM utd_pendonor ORDER BY nama"))
            .Select(r => (r.S("no_pendonor"), r.S("nama"))).ToList();
        var p = (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
        return (d, p);
    }

    /// <summary>Stok BHP UTD (medis atau non medis) untuk dipilih jumlahnya.</summary>
    public async Task<List<Row>> StokBhpAsync(bool medis)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync(medis
            ? "SELECT s.kode_brng,b.nama_brng,s.stok,s.hargaterakhir AS harga FROM utd_stok_medis s JOIN databarang b ON b.kode_brng=s.kode_brng ORDER BY b.nama_brng"
            : "SELECT s.kode_brng,b.nama_brng,s.stok,s.hargaterakhir AS harga FROM utd_stok_penunjang s JOIN ipsrsbarang b ON b.kode_brng=s.kode_brng ORDER BY b.nama_brng");
    }

    public async Task<List<Row>> BhpDonorAsync(string noDonor, bool medis)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"SELECT kode_brng,jml FROM {TabelPakai(medis, "donor")} WHERE no_donor=@p0", noDonor);
    }

    // ---- Donor ----

    public async Task<List<Row>> DonorAsync(DateTime dari, DateTime sampai, string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT d.no_donor,d.no_pendonor,d.tanggal,d.dinas,p.nama AS pendonor,CONCAT(p.golongan_darah,p.resus) AS golongan,d.tensi,d.no_bag,d.jenis_bag,
                   d.jenis_donor,d.tempat_aftap,d.petugas_aftap,d.hbsag,d.hcv,d.hiv,d.spilis,d.malaria,d.petugas_u_saring,d.status,
                   IF(m.no_donor IS NULL,'','Ya') AS dipisah
            FROM utd_donor d LEFT JOIN utd_pendonor p ON p.no_pendonor=d.no_pendonor LEFT JOIN utd_pemisahan_komponen m ON m.no_donor=d.no_donor
            WHERE d.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',d.no_donor,d.no_pendonor,p.nama,d.status) LIKE @p2
            ORDER BY d.tanggal DESC,d.no_donor DESC LIMIT 2000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    /// <summary>noDonor null = donasi baru (nomor otomatis per bulan); selain itu ubah, BHP lama dikembalikan lalu diganti.</summary>
    public async Task<string> SimpanDonorAsync(string? noDonor, UtdDonorData d, IReadOnlyList<UtdBhp> medis, IReadOnlyList<UtdBhp> penunjang)
    {
        Cek("utd_donor");
        if (d.NoPendonor.Length == 0) throw new ArgumentException("Pendonor wajib dipilih.");
        if (d.Tensi.Trim().Length is 0 or > 7) throw new ArgumentException("Tensi wajib diisi, maksimal 7 karakter.");
        if (d.NoBag <= 0) throw new ArgumentException("Nomor bag wajib diisi dengan angka.");
        if (d.PetugasAftap.Length == 0 || d.PetugasSaring.Length == 0) throw new ArgumentException("Petugas aftap dan petugas uji saring wajib dipilih.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var no = noDonor;
            if (no is null)
            {
                var awalan = d.Tanggal.ToString("yyyy/MM") + "/UTD";
                no = await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_donor,4),SIGNED)),0) FROM utd_donor WHERE no_donor LIKE @p0", awalan, 4, awalan + "%");
                await db.ExecAsync("INSERT INTO utd_donor(no_donor,no_pendonor,tanggal,status) VALUES(@p0,@p1,@p2,'Aman')", no, d.NoPendonor, d.Tanggal.Date);
            }
            else
            {
                if (await db.CountAsync("SELECT COUNT(*) FROM utd_donor WHERE no_donor=@p0 FOR UPDATE", no) != 1) throw new InvalidOperationException("Data donor sudah tidak ada.");
                if (d.Reaktif && await db.CountAsync("SELECT COUNT(*) FROM utd_pemisahan_komponen WHERE no_donor=@p0", no) > 0)
                    throw new InvalidOperationException("Donasi ini sudah dipisah menjadi komponen. Musnahkan kantongnya di Stok Darah, lalu catat di Pencekalan Darah.");
                await KembalikanBhpAsync(db, no, "donor");
            }
            await db.ExecAsync("""
                UPDATE utd_donor SET no_pendonor=@p1,tanggal=@p2,dinas=@p3,tensi=@p4,no_bag=@p5,jenis_bag=@p6,jenis_donor=@p7,tempat_aftap=@p8,
                    petugas_aftap=@p9,hbsag=@p10,hcv=@p11,hiv=@p12,spilis=@p13,malaria=@p14,petugas_u_saring=@p15 WHERE no_donor=@p0
                """, no, d.NoPendonor, d.Tanggal.Date, d.Dinas, d.Tensi.Trim(), d.NoBag, d.JenisBag, d.JenisDonor, d.TempatAftap,
                d.PetugasAftap, d.Hbsag, d.Hcv, d.Hiv, d.Sifilis, d.Malaria, d.PetugasSaring);
            await PakaiBhpAsync(db, no, "donor", true, medis);
            await PakaiBhpAsync(db, no, "donor", false, penunjang);
            await db.CommitAsync();
            return no;
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public Task HapusDonorAsync(string no) => TransaksiAsync("utd_donor", async db =>
    {
        if (await db.CountAsync("SELECT (SELECT COUNT(*) FROM utd_pemisahan_komponen WHERE no_donor=@p0)+(SELECT COUNT(*) FROM utd_cekal_darah WHERE no_donor=@p0)", no) > 0)
            throw new InvalidOperationException("Donor ini sudah dipisah komponennya atau dicekal. Hapus data itu dulu.");
        await KembalikanBhpAsync(db, no, "donor");
        if (await db.ExecAsync("DELETE FROM utd_donor WHERE no_donor=@p0", no) != 1) throw new InvalidOperationException("Data donor sudah tidak ada.");
    });

    // ---- Pencekalan ----

    public async Task<List<Row>> CekalAsync(DateTime dari, DateTime sampai, string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT c.no_donor,c.tanggal,c.dinas,p.nama AS pendonor,u.nama AS petugas,c.keterangan FROM utd_cekal_darah c
            LEFT JOIN utd_donor d ON d.no_donor=c.no_donor LEFT JOIN utd_pendonor p ON p.no_pendonor=d.no_pendonor LEFT JOIN petugas u ON u.nip=c.petugas_pemusnahan
            WHERE c.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',c.no_donor,p.nama,c.keterangan) LIKE @p2 ORDER BY c.tanggal DESC,c.no_donor LIMIT 2000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    /// <summary>Mengembalikan jumlah kantong donasi ini yang masih 'Ada' di stok, untuk diperingatkan ke petugas.</summary>
    public async Task<int> CekalSimpanAsync(string noDonor, DateTime tanggal, string dinas, string petugas, string keterangan)
    {
        if (noDonor.Length == 0) throw new ArgumentException("Pilih donor pada daftar.");
        if (petugas.Length == 0) throw new ArgumentException("Petugas wajib dipilih.");
        if (keterangan.Trim().Length is 0 or > 100) throw new ArgumentException("Keterangan wajib diisi, maksimal 100 karakter.");
        var sisa = 0;
        await TransaksiAsync("utd_cekal_darah", async db =>
        {
            if (await db.CountAsync("SELECT COUNT(*) FROM utd_donor WHERE no_donor=@p0 FOR UPDATE", noDonor) != 1) throw new InvalidOperationException("Data donor sudah tidak ada.");
            await db.ExecAsync("""
                INSERT INTO utd_cekal_darah(no_donor,tanggal,dinas,petugas_pemusnahan,keterangan) VALUES(@p0,@p1,@p2,@p3,@p4)
                ON DUPLICATE KEY UPDATE tanggal=@p1,dinas=@p2,petugas_pemusnahan=@p3,keterangan=@p4
                """, noDonor, tanggal.Date, dinas, petugas, keterangan.Trim());
            await db.ExecAsync("UPDATE utd_donor SET status='Cekal' WHERE no_donor=@p0", noDonor);
            sisa = (int)await db.CountAsync("SELECT COUNT(*) FROM utd_stok_darah s JOIN utd_detail_pemisahan_komponen k ON k.no_kantong=s.no_kantong WHERE k.no_donor=@p0 AND s.status='Ada'", noDonor);
        });
        return sisa;
    }

    public Task CekalHapusAsync(string noDonor) => TransaksiAsync("utd_cekal_darah", async db =>
    {
        if (await db.ExecAsync("DELETE FROM utd_cekal_darah WHERE no_donor=@p0", noDonor) != 1) throw new InvalidOperationException("Data pencekalan sudah tidak ada.");
        await db.ExecAsync("UPDATE utd_donor SET status='Aman' WHERE no_donor=@p0", noDonor);
    });

    // ---- Pemisahan komponen ----

    public async Task<List<Row>> KomponenAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("SELECT kode,nama,lama FROM utd_komponen_darah ORDER BY nama");
    }

    public async Task<List<Row>> PemisahanAsync(DateTime dari, DateTime sampai, string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT m.no_donor,m.tanggal,m.dinas,u.nama AS petugas,
                   GROUP_CONCAT(CONCAT(x.no_kantong,' (',IFNULL(s.status,'-'),')') ORDER BY x.no_kantong SEPARATOR ', ') AS kantong
            FROM utd_pemisahan_komponen m LEFT JOIN petugas u ON u.nip=m.nip LEFT JOIN utd_detail_pemisahan_komponen x ON x.no_donor=m.no_donor
            LEFT JOIN utd_stok_darah s ON s.no_kantong=x.no_kantong
            WHERE m.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',m.no_donor,u.nama,x.no_kantong) LIKE @p2
            GROUP BY m.no_donor ORDER BY m.tanggal DESC,m.no_donor DESC LIMIT 2000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    public Task PisahAsync(string noDonor, DateTime tanggal, string dinas, string petugas, IReadOnlyList<string> komponen,
        IReadOnlyList<UtdBhp> medis, IReadOnlyList<UtdBhp> penunjang)
    {
        if (noDonor.Length == 0) throw new ArgumentException("Pilih donor pada daftar.");
        if (petugas.Length == 0) throw new ArgumentException("Petugas wajib dipilih.");
        if (komponen.Count == 0) throw new ArgumentException("Pilih minimal satu komponen.");
        return TransaksiAsync("utd_pemisahan_darah", async db =>
        {
            var d = await db.FirstAsync("""
                SELECT d.status,d.hbsag,d.hcv,d.hiv,d.spilis,d.malaria,d.tanggal,p.golongan_darah,p.resus
                FROM utd_donor d JOIN utd_pendonor p ON p.no_pendonor=d.no_pendonor WHERE d.no_donor=@p0 FOR UPDATE
                """, noDonor) ?? throw new InvalidOperationException("Data donor sudah tidak ada.");
            if (d.S("status") != "Aman") throw new InvalidOperationException("Donasi ini dicekal.");
            if (new[] { "hbsag", "hcv", "hiv", "spilis", "malaria" }.Any(k => d.S(k) == "Positif"))
                throw new InvalidOperationException("Hasil uji saring reaktif; darah ini tidak boleh dipisah atau dipakai. Catat di Pencekalan Darah.");
            if (tanggal.Date < d.Dt("tanggal")) throw new ArgumentException("Tanggal pemisahan sebelum tanggal donor.");
            if (await db.CountAsync("SELECT COUNT(*) FROM utd_pemisahan_komponen WHERE no_donor=@p0", noDonor) > 0) throw new InvalidOperationException("Donasi ini sudah dipisah.");
            await db.ExecAsync("INSERT INTO utd_pemisahan_komponen(no_donor,tanggal,dinas,nip) VALUES(@p0,@p1,@p2,@p3)", noDonor, tanggal.Date, dinas, petugas);
            foreach (var kode in komponen.Distinct())
            {
                var k = await db.FirstAsync("SELECT lama FROM utd_komponen_darah WHERE kode=@p0", kode) ?? throw new InvalidOperationException("Komponen tidak ditemukan.");
                var kantong = kode + noDonor;
                if (kantong.Length > 20) throw new InvalidOperationException($"No. kantong {kantong} lebih dari 20 karakter; kode komponen terlalu panjang.");
                var kadaluarsa = tanggal.Date.AddDays(k.D("lama"));
                await db.ExecAsync("INSERT INTO utd_detail_pemisahan_komponen(no_donor,no_kantong,kode_komponen,tanggal_kadaluarsa) VALUES(@p0,@p1,@p2,@p3)", noDonor, kantong, kode, kadaluarsa);
                await db.ExecAsync("INSERT INTO utd_stok_darah(no_kantong,kode_komponen,golongan_darah,resus,tanggal_aftap,tanggal_kadaluarsa,asal_darah,status) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,'Produksi Sendiri','Ada')",
                    kantong, kode, d.S("golongan_darah"), d.S("resus"), tanggal.Date, kadaluarsa);
            }
            await PakaiBhpAsync(db, noDonor, "pemisahan_komponen", true, medis);
            await PakaiBhpAsync(db, noDonor, "pemisahan_komponen", false, penunjang);
        });
    }

    public Task PisahHapusAsync(string noDonor) => TransaksiAsync("utd_pemisahan_darah", async db =>
    {
        if (await db.CountAsync("SELECT COUNT(*) FROM utd_pemisahan_komponen WHERE no_donor=@p0 FOR UPDATE", noDonor) != 1) throw new InvalidOperationException("Data pemisahan sudah tidak ada.");
        var kantong = await db.QueryAsync("SELECT k.no_kantong,s.status FROM utd_detail_pemisahan_komponen k LEFT JOIN utd_stok_darah s ON s.no_kantong=k.no_kantong WHERE k.no_donor=@p0 FOR UPDATE", noDonor);
        if (kantong.Any(k => k.S("status") is "Diambil" or "Dimusnahkan")) throw new InvalidOperationException("Ada kantong yang sudah diambil atau dimusnahkan.");
        await KembalikanBhpAsync(db, noDonor, "pemisahan_komponen");
        foreach (var k in kantong) await db.ExecAsync("DELETE FROM utd_stok_darah WHERE no_kantong=@p0", k.S("no_kantong"));
        await db.ExecAsync("DELETE FROM utd_detail_pemisahan_komponen WHERE no_donor=@p0", noDonor);
        await db.ExecAsync("DELETE FROM utd_pemisahan_komponen WHERE no_donor=@p0", noDonor);
    });

    // ---- BHP rusak ----

    public async Task<List<Row>> RusakAsync(bool medis, DateTime dari, DateTime sampai, string? cari)
    {
        var (tabel, barang, harga) = Rusak(medis);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT x.kode_brng,b.nama_brng,x.jml,x.{harga} AS harga,x.total,x.nip,p.nama AS petugas,x.tanggal,x.keterangan
            FROM {tabel} x LEFT JOIN {barang} b ON b.kode_brng=x.kode_brng LEFT JOIN petugas p ON p.nip=x.nip
            WHERE x.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',x.kode_brng,b.nama_brng,p.nama,x.keterangan) LIKE @p2
            ORDER BY x.tanggal DESC,x.kode_brng LIMIT 2000
            """, dari.Date, sampai.Date.AddDays(1).AddSeconds(-1), "%" + (cari ?? "").Trim() + "%");
    }

    public Task RusakSimpanAsync(bool medis, IReadOnlyList<UtdBhp> baris, string petugas, DateTime waktu, string keterangan)
    {
        if (petugas.Length == 0) throw new ArgumentException("Petugas wajib dipilih.");
        if (keterangan.Trim().Length is 0 or > 60) throw new ArgumentException("Keterangan wajib diisi, maksimal 60 karakter.");
        if (!baris.Any(b => b.Jumlah > 0)) throw new ArgumentException("Isi jumlah barang yang rusak.");
        var (tabel, _, harga) = Rusak(medis);
        var detik = new DateTime(waktu.Year, waktu.Month, waktu.Day, waktu.Hour, waktu.Minute, waktu.Second);
        return TransaksiAsync(tabel, async db =>
        {
            foreach (var b in baris.Where(b => b.Jumlah > 0))
            {
                var h = await KurangiAsync(db, medis, b);
                await db.ExecAsync($"INSERT INTO {tabel}(kode_brng,jml,{harga},total,nip,tanggal,keterangan) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                    b.Kode, b.Jumlah, h, b.Jumlah * h, petugas, detik, keterangan.Trim());
            }
        });
    }

    public Task RusakHapusAsync(bool medis, string kode, string nip, DateTime tanggal)
    {
        var (tabel, _, harga) = Rusak(medis);
        return TransaksiAsync(tabel, async db =>
        {
            var x = await db.FirstAsync($"SELECT jml,{harga} AS harga FROM {tabel} WHERE kode_brng=@p0 AND nip=@p1 AND tanggal=@p2 FOR UPDATE", kode, nip, tanggal)
                ?? throw new InvalidOperationException("Data sudah tidak ada.");
            await TambahAsync(db, medis, kode, x.D("jml"), x.D("harga"));
            await db.ExecAsync($"DELETE FROM {tabel} WHERE kode_brng=@p0 AND nip=@p1 AND tanggal=@p2", kode, nip, tanggal);
        });
    }

    // ---- Bersama ----

    private static (string Tabel, string Barang, string Harga) Rusak(bool medis) =>
        medis ? ("utd_medis_rusak", "databarang", "hargabeli") : ("utd_penunjang_rusak", "ipsrsbarang", "harga");

    private static string Stok(bool medis) => medis ? "utd_stok_medis" : "utd_stok_penunjang";

    private static string TabelPakai(bool medis, string tahap) => $"utd_penggunaan_{(medis ? "medis" : "penunjang")}_{tahap}";

    private static async Task<double> KurangiAsync(Db db, bool medis, UtdBhp b)
    {
        var s = await db.FirstAsync($"SELECT stok,hargaterakhir FROM {Stok(medis)} WHERE kode_brng=@p0 FOR UPDATE", b.Kode);
        if (s is null || s.D("stok") < b.Jumlah) throw new InvalidOperationException($"Stok UTD {b.Kode} tidak cukup (tersedia {s?.D("stok") ?? 0}).");
        await db.ExecAsync($"UPDATE {Stok(medis)} SET stok=stok-@p1 WHERE kode_brng=@p0", b.Kode, b.Jumlah);
        return s.D("hargaterakhir");
    }

    private static Task<int> TambahAsync(Db db, bool medis, string kode, double jumlah, double harga) => db.ExecAsync(
        $"INSERT INTO {Stok(medis)}(kode_brng,stok,hargaterakhir) VALUES(@p0,@p1,@p2) ON DUPLICATE KEY UPDATE stok=stok+@p1", kode, jumlah, harga);

    private static async Task PakaiBhpAsync(Db db, string noDonor, string tahap, bool medis, IReadOnlyList<UtdBhp> baris)
    {
        foreach (var b in baris.Where(b => b.Jumlah > 0))
        {
            var harga = await KurangiAsync(db, medis, b);
            await db.ExecAsync($"INSERT INTO {TabelPakai(medis, tahap)}(no_donor,kode_brng,jml,harga,total) VALUES(@p0,@p1,@p2,@p3,@p4)",
                noDonor, b.Kode, b.Jumlah, harga, b.Jumlah * harga);
        }
    }

    private static async Task KembalikanBhpAsync(Db db, string noDonor, string tahap)
    {
        foreach (var medis in new[] { true, false })
        {
            foreach (var x in await db.QueryAsync($"SELECT kode_brng,jml,harga FROM {TabelPakai(medis, tahap)} WHERE no_donor=@p0 FOR UPDATE", noDonor))
                await TambahAsync(db, medis, x.S("kode_brng"), x.D("jml"), x.D("harga"));
            await db.ExecAsync($"DELETE FROM {TabelPakai(medis, tahap)} WHERE no_donor=@p0", noDonor);
        }
    }

    private async Task TransaksiAsync(string izin, Func<Db, Task> kerja)
    {
        Cek(izin);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try { await kerja(db); await db.CommitAsync(); }
        catch { await db.DisposeTxAsync(); throw; }
    }

    private void Cek(string izin)
    {
        if (!user.HasPermission(izin)) throw new InvalidOperationException($"Akun tidak memiliki hak {izin}.");
    }
}

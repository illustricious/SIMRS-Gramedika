using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

/// <summary>
/// Sirkulasi Inventaris CSSD (InventarisSirkulasiCSSD): ambil, sterilisasi, kembali. Barang 'Dipinjam' selama di luar.
/// Beda dari Java: satu transaksi, barang harus 'Ada' saat diambil, dan yang sudah disterilisasi atau kembali tidak bisa dihapus.
/// </summary>
public sealed class CssdSirkulasiService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "sirkulasi_cssd";

    public async Task<(List<(string Kode, string Nama)> Barang, List<(string Kode, string Nama)> Petugas)> ReferensiAsync()
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        var b = (await db.QueryAsync("""
            SELECT i.no_inventaris,CONCAT_WS(' · ',b.nama_barang,c.jenis_barang) AS nama FROM cssd_barang c
            JOIN inventaris i ON i.no_inventaris=c.no_inventaris LEFT JOIN inventaris_barang b ON b.kode_barang=i.kode_barang
            WHERE i.status_barang='Ada' ORDER BY b.nama_barang,i.no_inventaris
            """)).Select(r => (r.S("no_inventaris"), r.S("nama"))).ToList();
        var p = (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
        return (b, p);
    }

    public async Task<string> AmbilAsync(string noInventaris, string nip, string keterangan, DateTime waktu)
    {
        Validasi(nip, keterangan);
        if (noInventaris.Length == 0) throw new ArgumentException("Pilih barang CSSD.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var status = await db.StrAsync("SELECT status_barang FROM inventaris WHERE no_inventaris=@p0 FOR UPDATE", noInventaris);
            if (status != "Ada") throw new InvalidOperationException($"Barang berstatus {status}.");
            var no = await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_sirkulasi,3),SIGNED)),0) FROM inventaris_ambil_cssd WHERE DATE(tgl_ambil)=@p0",
                "AC" + waktu.ToString("yyyyMMdd"), 3, waktu.Date);
            await db.ExecAsync("INSERT INTO inventaris_ambil_cssd(keterangan_ambil,no_sirkulasi,no_inventaris,tgl_ambil,nip) VALUES(@p0,@p1,@p2,@p3,@p4)",
                keterangan.Trim(), no, noInventaris, waktu, nip);
            await db.ExecAsync("UPDATE inventaris SET status_barang='Dipinjam' WHERE no_inventaris=@p0", noInventaris);
            await db.CommitAsync();
            return no;
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public Task SterilisasiAsync(string no, string nip, string keterangan, DateTime waktu) => LanjutAsync(no, nip, keterangan, waktu,
        "inventaris_sterilisasi_cssd", "keterangan_strerilisasi", "tgl_sterilisasi", false);

    public Task KembaliAsync(string no, string nip, string keterangan, DateTime waktu) => LanjutAsync(no, nip, keterangan, waktu,
        "inventaris_kembali_cssd", "keterangan_kembali", "tgl_kembali", true);

    private async Task LanjutAsync(string no, string nip, string keterangan, DateTime waktu, string tabel, string kolomKet, string kolomTgl, bool kembali)
    {
        Validasi(nip, keterangan);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var a = await db.FirstAsync("SELECT no_inventaris,tgl_ambil FROM inventaris_ambil_cssd WHERE no_sirkulasi=@p0 FOR UPDATE", no)
                ?? throw new InvalidOperationException("Sirkulasi tidak ditemukan.");
            if (await db.CountAsync("SELECT COUNT(*) FROM inventaris_kembali_cssd WHERE no_sirkulasi=@p0", no) > 0) throw new InvalidOperationException("Barang sudah dikembalikan.");
            if (await db.CountAsync($"SELECT COUNT(*) FROM {tabel} WHERE no_sirkulasi=@p0", no) > 0) throw new InvalidOperationException("Tahap ini sudah dicatat.");
            if (waktu < a.Dt("tgl_ambil")) throw new ArgumentException("Waktu tidak boleh sebelum barang diambil.");
            await db.ExecAsync($"INSERT INTO {tabel}({kolomKet},no_sirkulasi,{kolomTgl},nip) VALUES(@p0,@p1,@p2,@p3)", keterangan.Trim(), no, waktu, nip);
            if (kembali) await db.ExecAsync("UPDATE inventaris SET status_barang='Ada' WHERE no_inventaris=@p0", a.S("no_inventaris"));
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task HapusAsync(string no)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var a = await db.FirstAsync("SELECT no_inventaris FROM inventaris_ambil_cssd WHERE no_sirkulasi=@p0 FOR UPDATE", no)
                ?? throw new InvalidOperationException("Sirkulasi tidak ditemukan.");
            if (await db.CountAsync("SELECT (SELECT COUNT(*) FROM inventaris_sterilisasi_cssd WHERE no_sirkulasi=@p0)+(SELECT COUNT(*) FROM inventaris_kembali_cssd WHERE no_sirkulasi=@p0)", no) > 0)
                throw new InvalidOperationException("Sirkulasi ini sudah disterilisasi atau dikembalikan.");
            await db.ExecAsync("DELETE FROM inventaris_ambil_cssd WHERE no_sirkulasi=@p0", no);
            await db.ExecAsync("UPDATE inventaris SET status_barang='Ada' WHERE no_inventaris=@p0", a.S("no_inventaris"));
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT a.no_sirkulasi,a.no_inventaris,b.nama_barang,a.tgl_ambil,p.nama AS pengambil,a.keterangan_ambil,
                   s.tgl_sterilisasi,s.keterangan_strerilisasi,k.tgl_kembali,k.keterangan_kembali
            FROM inventaris_ambil_cssd a LEFT JOIN inventaris i ON i.no_inventaris=a.no_inventaris
            LEFT JOIN inventaris_barang b ON b.kode_barang=i.kode_barang LEFT JOIN petugas p ON p.nip=a.nip
            LEFT JOIN inventaris_sterilisasi_cssd s ON s.no_sirkulasi=a.no_sirkulasi LEFT JOIN inventaris_kembali_cssd k ON k.no_sirkulasi=a.no_sirkulasi
            WHERE a.tgl_ambil BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',a.no_sirkulasi,a.no_inventaris,b.nama_barang,p.nama,a.keterangan_ambil) LIKE @p2
            ORDER BY a.tgl_ambil DESC LIMIT 2000
            """, dari.Date, sampai.Date.AddDays(1).AddSeconds(-1), "%" + (cari ?? "").Trim() + "%");
    }

    private void Validasi(string nip, string keterangan)
    {
        Cek();
        if (nip.Length == 0) throw new ArgumentException("Petugas wajib dipilih.");
        if (keterangan.Trim().Length is 0 or > 80) throw new ArgumentException("Keterangan wajib diisi, maksimal 80 karakter.");
    }

    private void Cek()
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException($"Akun tidak memiliki hak {Izin}.");
    }
}

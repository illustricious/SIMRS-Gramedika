using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

public enum JenisKasHarian { Pengeluaran, Pemasukan }

/// <summary>
/// Pengeluaran Harian (DlgPengeluaranHarian) dan Pemasukan Lain-Lain (DlgPemasukanLain): satu transaksi kas dengan jurnal dari rekening
/// kategorinya. Pengeluaran: debet kd_rek, kredit kd_rek2. Pemasukan: debet kd_rek2, kredit kd_rek. Batal membalik jurnal asal.
/// Beda dari Java: kategori wajib punya kedua rekening, batal memakai jurnal asal (bukan rekening kategori saat ini), nominal dibaca dari
/// data tersimpan (bukan kolom layar), dan pembayaran Host-to-Host Bank Mandiri (bridging) ditolak dengan pesan jelas.
/// </summary>
public sealed class KasHarianService(DatabaseSettings settings, AuthenticatedUser user, JenisKasHarian jenis)
{
    private bool Keluar => jenis == JenisKasHarian.Pengeluaran;
    public string Izin => Keluar ? "pengeluaran" : "pemasukan_lain";
    private string Tabel => Keluar ? "pengeluaran_harian" : "pemasukan_lain";
    private string Kunci => Keluar ? "no_keluar" : "no_masuk";
    private string Nominal => Keluar ? "biaya" : "besar";
    private string Kategori => Keluar ? "kategori_pengeluaran_harian" : "kategori_pemasukan_lain";
    private string Awalan => Keluar ? "PH" : "PL";

    public async Task<(List<(string Kode, string Nama)> Petugas, List<(string Kode, string Nama)> Kategori)> ReferensiAsync()
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        var p = (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
        var k = (await db.QueryAsync($"SELECT kode_kategori,nama_kategori FROM {Kategori} ORDER BY nama_kategori")).Select(r => (r.S("kode_kategori"), r.S("nama_kategori"))).ToList();
        return (p, k);
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime t)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT({Kunci},3),SIGNED)),0) FROM {Tabel} WHERE DATE(tanggal)=@p0", Awalan + t.ToString("yyyyMMdd"), 3, t.Date);
    }

    /// <param name="keperluan">Hanya Pemasukan Lain (maks 70). Pengeluaran mengabaikannya.</param>
    /// <param name="noPengajuan">Opsional, Pengeluaran saja: pengajuan biaya yang divalidasi.</param>
    public async Task<string> SimpanAsync(DateTime waktu, string nip, string kategori, double jumlah, string keterangan, string keperluan = "", string noPengajuan = "")
    {
        Cek();
        if (nip.Length == 0) throw new ArgumentException("Petugas keuangan wajib dipilih.");
        if (kategori.Length == 0) throw new ArgumentException("Kategori wajib dipilih.");
        if (!(jumlah > 0)) throw new ArgumentException("Jumlah harus lebih dari 0.");
        keterangan = keterangan.Trim(); keperluan = keperluan.Trim();
        if (keterangan.Length == 0) throw new ArgumentException("Keterangan wajib diisi.");
        if (keterangan.Length > (Keluar ? 100 : 50)) throw new ArgumentException($"Keterangan maksimal {(Keluar ? 100 : 50)} karakter.");
        if (!Keluar && keperluan.Length == 0) throw new ArgumentException("Keperluan wajib diisi.");
        if (keperluan.Length > 70) throw new ArgumentException("Keperluan maksimal 70 karakter.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0 AND status='1'", nip) != 1) throw new InvalidOperationException("Petugas tidak valid.");
            var kat = await db.FirstAsync($"SELECT kd_rek,kd_rek2 FROM {Kategori} WHERE kode_kategori=@p0", kategori)
                ?? throw new InvalidOperationException("Kategori tidak ditemukan.");
            var rek = kat.S("kd_rek"); var rek2 = kat.S("kd_rek2");
            if (rek.Length == 0 || rek2.Length == 0) throw new InvalidOperationException("Rekening kategori belum lengkap; atur dulu di master kategori.");
            if (rek2.Length > 0 && await db.CountAsync("SELECT COUNT(*) FROM set_akun_mandiri WHERE kd_rek=@p0", rek2) > 0)
                throw new InvalidOperationException("Kategori ini dibayar lewat Host-to-Host Bank Mandiri (bridging), belum didukung. Gunakan Khanza.");
            var no = await db.AutoNomorAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT({Kunci},3),SIGNED)),0) FROM {Tabel} WHERE DATE(tanggal)=@p0", Awalan + waktu.ToString("yyyyMMdd"), 3, waktu.Date);
            if (Keluar)
                await db.ExecAsync("INSERT INTO pengeluaran_harian(no_keluar,tanggal,kode_kategori,biaya,nip,keterangan) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)", no, waktu, kategori, jumlah, nip, keterangan);
            else
                await db.ExecAsync("INSERT INTO pemasukan_lain(no_masuk,tanggal,kode_kategori,besar,nip,keterangan,keperluan) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)", no, waktu, kategori, jumlah, nip, keterangan, keperluan);
            var baris = Keluar
                ? new JurnalLine[] { new(rek, "Akun", jumlah, 0), new(rek2, "Kontra", 0, jumlah) }
                : [new(rek, "Akun", 0, jumlah), new(rek2, "Kontra Akun", jumlah, 0)];
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, Keluar ? $"PENGELUARAN HARIAN, OLEH {user.KodeLegacy}" : $"PEMASUKAN LAIN-LAIN OLEH {user.KodeLegacy}", baris);
            if (Keluar && noPengajuan.Length > 0)
                await db.ExecAsync("UPDATE pengajuan_biaya SET status='Divalidasi' WHERE no_pengajuan=@p0", noPengajuan);
            await db.CommitAsync();
            return no;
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
            var data = await db.FirstAsync($"SELECT {Nominal} AS nilai FROM {Tabel} WHERE {Kunci}=@p0 FOR UPDATE", no) ?? throw new InvalidOperationException("Transaksi sudah tidak ada.");
            if (Keluar && await db.CountAsync("SELECT COUNT(*) FROM pembayaran_pihak_ke3_bankmandiri WHERE nomor_pembayaran=@p0", no) > 0)
                throw new InvalidOperationException("Transaksi ini dibayar lewat Bank Mandiri (bridging); batalkan lewat Khanza.");
            var nilai = data.D("nilai");
            var jurnal = await db.FirstAsync("""
                SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0 AND (keterangan LIKE 'PENGELUARAN HARIAN%' OR keterangan LIKE 'PEMASUKAN LAIN%')
                ORDER BY tgl_jurnal DESC,jam_jurnal DESC,no_jurnal DESC LIMIT 1 FOR UPDATE
                """, no) ?? throw new InvalidOperationException("Jurnal asal tidak ditemukan; batalkan lewat Khanza setelah rekonsiliasi.");
            var asal = await db.QueryAsync("SELECT kd_rek,debet,kredit FROM detailjurnal WHERE no_jurnal=@p0 FOR UPDATE", jurnal.S("no_jurnal"));
            if (asal.Count == 0 || Math.Abs(asal.Sum(x => x.D("debet")) - nilai) > 0.01 || Math.Abs(asal.Sum(x => x.D("kredit")) - nilai) > 0.01)
                throw new InvalidOperationException("Jurnal asal tidak cocok dengan nilai transaksi; batalkan lewat Khanza setelah rekonsiliasi.");
            await db.ExecAsync($"DELETE FROM {Tabel} WHERE {Kunci}=@p0", no);
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, (Keluar ? "PEMBATALAN PENGELUARAN HARIAN" : "PEMBATALAN PEMASUKAN LAIN-LAIN") + $", OLEH {user.KodeLegacy}",
                asal.Select(x => new JurnalLine(x.S("kd_rek"), "Pembalik", x.D("kredit"), x.D("debet"))));
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        var extra = Keluar ? "" : ",h.keperluan";
        return await db.QueryAsync($"""
            SELECT h.{Kunci} AS no,h.tanggal,k.nama_kategori,h.{Nominal} AS jumlah,p.nama AS petugas,h.keterangan{extra}
            FROM {Tabel} h LEFT JOIN {Kategori} k ON k.kode_kategori=h.kode_kategori LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.tanggal BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.{Kunci},k.nama_kategori,p.nama,h.keterangan{extra}) LIKE @p2
            ORDER BY h.tanggal DESC,h.{Kunci} DESC LIMIT 2000
            """, dari.Date, sampai.Date.AddDays(1).AddSeconds(-1), "%" + (cari ?? "").Trim() + "%");
    }

    private void Cek()
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException($"Akun tidak memiliki hak {Izin}.");
    }
}

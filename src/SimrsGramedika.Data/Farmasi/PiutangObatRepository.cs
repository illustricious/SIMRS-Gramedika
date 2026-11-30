using System.ComponentModel;
using System.Runtime.CompilerServices;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.Core.Auth;

namespace SimrsGramedika.Data.Farmasi;

public sealed class PiutangObatLine : INotifyPropertyChanged
{
    private double _jumlah = 1, _tambah, _kurang, _diskon;
    private string _aturan = "";
    public required string Kode { get; init; }
    public required string Nama { get; init; }
    public required string Satuan { get; init; }
    public required string KodeSatuan { get; init; }
    public required double HargaJual { get; init; }
    public required double HargaBeli { get; init; }
    public required double Stok { get; init; }
    public string Batch { get; set; } = "";
    public string Faktur { get; set; } = "";
    public double Jumlah { get => _jumlah; set { _jumlah = value; Changed(); } }
    public double Tambah { get => _tambah; set { _tambah = value; Changed(); } }
    public double Kurang { get => _kurang; set { _kurang = value; Changed(); } }
    public double DiskonPersen { get => _diskon; set { _diskon = value; Changed(); } }
    public string Aturan { get => _aturan; set { _aturan = value ?? ""; Changed(); } }
    public double Harga => HargaJual + Tambah - Kurang;
    public double Subtotal => Harga * Jumlah;
    public double BesarDiskon => Math.Round(Subtotal * DiskonPersen / 100, 2);
    public double Total => Subtotal - BesarDiskon;
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? property = null)
    {
        PropertyChanged?.Invoke(this, new(property));
        foreach (var name in new[] { nameof(Harga), nameof(Subtotal), nameof(BesarDiskon), nameof(Total) })
            PropertyChanged?.Invoke(this, new(name));
    }
}

public sealed record PiutangBarang(string Kode, string Nama, string KodeSat, string Satuan, double HargaJual, double HargaBeli);
public sealed record PiutangStok(string Batch, string Faktur, double Stok, double HargaJual, double HargaBeli, string Kadaluarsa);
public sealed record PiutangHeader(string Nota, DateTime Tanggal, DateTime Tempo, string Nip, string NoRm,
    string NamaPasien, string Catatan, string JenisJual, string KdBangsal, string NamaBangsal,
    double PpnPersen, double Ongkir, double UangMuka);

/// <summary>Composer and atomic write path from legacy inventory/DlgPiutang.</summary>
public sealed class PiutangObatRepository(DatabaseSettings settings)
{
    public async Task BatalkanNotaAsync(string nota, AuthenticatedUser user)
    {
        if (!user.HasPermission("piutang_obat")) throw new InvalidOperationException("Akun tidak memiliki hak Piutang Obat.");
        if (string.IsNullOrWhiteSpace(nota)) throw new ArgumentException("Pilih nota piutang.", nameof(nota));
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var header = await db.FirstAsync("SELECT kd_bangsal,sisapiutang FROM piutang WHERE nota_piutang=@p0 FOR UPDATE", nota)
                ?? throw new InvalidOperationException("Nota piutang tidak ditemukan.");
            if (await db.CountAsync("SELECT COUNT(*) FROM bayar_piutang WHERE no_rawat=@p0", nota) != 0)
                throw new InvalidOperationException("Nota sudah memiliki cicilan. Batalkan cicilannya dahulu.");
            var details = await db.QueryAsync("SELECT kode_brng,jumlah,no_batch,no_faktur FROM detailpiutang WHERE nota_piutang=@p0 FOR UPDATE", nota);
            if (details.Count == 0) throw new InvalidOperationException("Rincian nota kosong; pembatalan ditolak.");
            var lokasi = header.S("kd_bangsal");
            var now = Convert.ToDateTime(await db.ScalarAsync("SELECT NOW()"));
            foreach (var d in details)
            {
                var kode = d.S("kode_brng"); var batch = d.S("no_batch"); var faktur = d.S("no_faktur");
                var jumlah = Convert.ToDecimal(d["jumlah"] ?? 0m);
                if (jumlah <= 0) throw new InvalidOperationException("Jumlah rincian nota tidak valid.");
                var stock = await db.FirstAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE", kode, lokasi, batch, faktur)
                    ?? throw new InvalidOperationException("Baris stok asal tidak ditemukan; pembatalan ditolak.");
                var awal = Convert.ToDecimal(stock["stok"] ?? 0m);
                if (batch.Length > 0 || faktur.Length > 0)
                {
                    var changed = await db.ExecAsync("UPDATE data_batch SET sisa=sisa+@p0 WHERE kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3", jumlah, kode, batch, faktur);
                    if (changed != 1) throw new InvalidOperationException("Batch asal tidak ditemukan; pembatalan ditolak.");
                }
                if (await db.ExecAsync("UPDATE gudangbarang SET stok=stok+@p0 WHERE kode_brng=@p1 AND kd_bangsal=@p2 AND no_batch=@p3 AND no_faktur=@p4", jumlah, kode, lokasi, batch, faktur) != 1)
                    throw new InvalidOperationException("Stok asal berubah; pembatalan ditolak.");
                await db.ExecAsync("INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan) VALUES(@p0,@p1,@p2,0,@p3,'Piutang',@p4,@p5,@p6,@p7,'Hapus',@p8,@p9,@p10)",
                    kode, awal, jumlah, awal + jumlah, now.Date, now.TimeOfDay, user.KodeLegacy, lokasi, batch, faktur, nota);
            }
            var sisa = Convert.ToDouble(header["sisapiutang"] ?? 0d);
            var asal = await db.QueryAsync("""
                SELECT d.kd_rek,d.debet,d.kredit FROM jurnal j JOIN detailjurnal d ON d.no_jurnal=j.no_jurnal
                WHERE j.no_bukti=@p0 AND j.keterangan LIKE 'PIUTANG DI %' FOR UPDATE
                """, nota);
            if (asal.Count != 2 || asal.Sum(r => Convert.ToDouble(r["debet"] ?? 0d)) != sisa ||
                asal.Sum(r => Convert.ToDouble(r["kredit"] ?? 0d)) != sisa)
                throw new InvalidOperationException("Jurnal awal tidak cocok; pembatalan ditolak.");
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, nota, $"BATAL PIUTANG OBAT, OLEH {user.KodeLegacy}",
                asal.Select(r => new JurnalLine(r.S("kd_rek"), "Pembalik piutang obat",
                    Convert.ToDouble(r["kredit"] ?? 0d), Convert.ToDouble(r["debet"] ?? 0d))).ToArray());
            if (await db.ExecAsync("DELETE FROM piutang WHERE nota_piutang=@p0", nota) != 1)
                throw new InvalidOperationException("Nota berubah; pembatalan ditolak.");
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    private bool Batch => settings.AktifkanBatchObat;
    private static readonly IReadOnlyDictionary<string, string> HargaKolom = new Dictionary<string, string>
    {
        ["Jual Bebas"] = "jualbebas", ["Karyawan"] = "karyawan", ["Beli Luar"] = "beliluar", ["Rawat Jalan"] = "ralan",
        ["Kelas 1"] = "kelas1", ["Kelas 2"] = "kelas2", ["Kelas 3"] = "kelas3", ["Utama"] = "utama", ["VIP"] = "vip", ["VVIP"] = "vvip",
    };

    public async Task<(List<(string Kode, string Nama)> Petugas, List<(string Kode, string Nama)> Lokasi)> ReferensiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var petugas = (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama"))
            .Select(r => (r.S("nip"), r.S("nama"))).ToList();
        var lokasi = (await db.QueryAsync("SELECT kd_bangsal,nm_bangsal FROM bangsal WHERE status='1' ORDER BY nm_bangsal"))
            .Select(r => (r.S("kd_bangsal"), r.S("nm_bangsal"))).ToList();
        return (petugas, lokasi);
    }

    public async Task<List<(string NoRm, string Nama)>> CariPasienAsync(string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT no_rkm_medis,nm_pasien FROM pasien WHERE CONCAT_WS(' ',no_rkm_medis,nm_pasien) LIKE @p0 ORDER BY nm_pasien LIMIT 200", $"%{cari?.Trim()}%"))
            .Select(r => (r.S("no_rkm_medis"), r.S("nm_pasien"))).ToList();
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime tanggal)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(nota_piutang,3),SIGNED)),0) FROM piutang WHERE tgl_piutang=@p0",
            $"PD{tanggal:yyMMdd}", 3, tanggal.Date);
    }

    public async Task<List<PiutangBarang>> CariBarangAsync(string? cari, string jenis)
    {
        if (!HargaKolom.TryGetValue(jenis, out var kolom)) throw new ArgumentException("Jenis jual tidak tersedia.");
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync($"""
            SELECT b.kode_brng,b.nama_brng,b.kode_sat,COALESCE(s.satuan,'') satuan,b.`{kolom}` harga_jual,b.`{settings.HppColumn}` harga_beli
            FROM databarang b LEFT JOIN kodesatuan s ON s.kode_sat=b.kode_sat
            WHERE b.status='1' AND CONCAT_WS(' ',b.kode_brng,b.nama_brng) LIKE @p0 ORDER BY b.nama_brng LIMIT 300
            """, $"%{cari?.Trim()}%"))
            .Select(r => new PiutangBarang(r.S("kode_brng"), r.S("nama_brng"), r.S("kode_sat"), r.S("satuan"), r.D("harga_jual"), r.D("harga_beli"))).ToList();
    }

    public async Task<List<PiutangStok>> StokAsync(string kode, string lokasi, string jenis)
    {
        if (!HargaKolom.TryGetValue(jenis, out var kolom)) throw new ArgumentException("Jenis jual tidak tersedia.");
        await using var db = await Db.OpenAsync(settings);
        var rows = Batch
            ? await db.QueryAsync($"""
                SELECT g.no_batch,g.no_faktur,g.stok,COALESCE(b.`{kolom}`,0) harga_jual,COALESCE(b.`{settings.HppColumn}`,0) harga_beli,
                       DATE_FORMAT(b.tgl_kadaluarsa,'%d/%m/%Y') kadaluarsa
                FROM gudangbarang g LEFT JOIN data_batch b ON b.kode_brng=g.kode_brng AND b.no_batch=g.no_batch AND b.no_faktur=g.no_faktur
                WHERE g.kode_brng=@p0 AND g.kd_bangsal=@p1 AND g.stok>0 AND g.no_batch<>'' AND g.no_faktur<>''
                ORDER BY b.tgl_kadaluarsa,g.no_batch
                """, kode, lokasi)
            : await db.QueryAsync("SELECT '' no_batch,'' no_faktur,g.stok,b." + kolom + " harga_jual,b." + settings.HppColumn + " harga_beli,'' kadaluarsa FROM gudangbarang g JOIN databarang b ON b.kode_brng=g.kode_brng WHERE g.kode_brng=@p0 AND g.kd_bangsal=@p1 AND g.no_batch='' AND g.no_faktur='' AND g.stok>0", kode, lokasi);
        return rows.Select(r => new PiutangStok(r.S("no_batch"), r.S("no_faktur"), r.D("stok"), r.D("harga_jual"), r.D("harga_beli"), r.S("kadaluarsa"))).ToList();
    }

    public async Task<List<Row>> CariNotaAsync(DateTime dari, DateTime sampai, string? cari)
    {
        if (dari.Date > sampai.Date) throw new ArgumentException("Tanggal awal tidak boleh sesudah tanggal akhir.");
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT p.nota_piutang,p.tgl_piutang,p.no_rkm_medis,p.nm_pasien,COALESCE(pt.nama,'') petugas,
                   COALESCE(b.nm_bangsal,'') lokasi,p.tgltempo,p.uangmuka,p.sisapiutang,
                   p.sisapiutang-COALESCE((SELECT SUM(bp.besar_cicilan+bp.diskon_piutang+bp.tidak_terbayar)
                       FROM bayar_piutang bp WHERE bp.no_rawat=p.nota_piutang),0) sisa_terkini
            FROM piutang p LEFT JOIN petugas pt ON pt.nip=p.nip LEFT JOIN bangsal b ON b.kd_bangsal=p.kd_bangsal
            WHERE p.tgl_piutang BETWEEN @p0 AND @p1 AND
                (CONCAT_WS(' ',p.nota_piutang,p.no_rkm_medis,p.nm_pasien,p.nip,pt.nama,p.catatan,p.jns_jual,b.nm_bangsal) LIKE @p2
                 OR EXISTS (SELECT 1 FROM detailpiutang d LEFT JOIN databarang br ON br.kode_brng=d.kode_brng
                            LEFT JOIN jenis j ON j.kdjns=br.kdjns WHERE d.nota_piutang=p.nota_piutang
                            AND CONCAT_WS(' ',d.kode_brng,br.nama_brng,d.kode_sat,j.nama) LIKE @p2))
            ORDER BY p.tgl_piutang DESC,p.nota_piutang DESC LIMIT 500
            """, dari.Date, sampai.Date, $"%{cari?.Trim()}%");
    }

    public async Task<List<Row>> RincianNotaAsync(string nota)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT d.kode_brng,COALESCE(b.nama_brng,'') nama_brng,COALESCE(s.satuan,'') satuan,
                   d.h_jual,d.jumlah,d.subtotal,d.dis,d.bsr_dis,d.total,d.no_batch,d.no_faktur,d.aturan_pakai
            FROM detailpiutang d LEFT JOIN databarang b ON b.kode_brng=d.kode_brng
            LEFT JOIN kodesatuan s ON s.kode_sat=d.kode_sat WHERE d.nota_piutang=@p0
            ORDER BY d.kode_brng,d.no_batch,d.no_faktur
            """, nota);
    }

    public async Task<Row?> HeaderNotaAsync(string nota)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.FirstAsync("""
            SELECT p.nota_piutang,p.tgl_piutang,p.tgltempo,p.no_rkm_medis,p.nm_pasien,
                   COALESCE(pt.nama,'') petugas,p.ppn,p.ongkir,p.uangmuka,p.sisapiutang
            FROM piutang p LEFT JOIN petugas pt ON pt.nip=p.nip WHERE p.nota_piutang=@p0
            """, nota);
    }

    public async Task SimpanAsync(PiutangHeader h, IReadOnlyList<PiutangObatLine> lines, string petugasLog)
    {
        if (h.Nota.Trim().Length is 0 or > 20) throw new ArgumentException("Nomor nota wajib diisi (maksimal 20 karakter).");
        if (!HargaKolom.ContainsKey(h.JenisJual)) throw new ArgumentException("Jenis jual tidak sesuai pilihan Khanza.");
        if (h.Nip.Length == 0 || h.NoRm.Length == 0 || h.KdBangsal.Length == 0) throw new ArgumentException("Pasien, petugas, dan lokasi wajib dipilih dari daftar.");
        if (h.Tempo.Date < h.Tanggal.Date) throw new ArgumentException("Tanggal jatuh tempo tidak boleh sebelum tanggal piutang.");
        if (h.PpnPersen is < 0 or > 100 || h.Ongkir < 0 || h.UangMuka < 0) throw new ArgumentException("PPN, ongkir, dan uang muka tidak valid.");
        var rows = lines.ToList();
        if (rows.Count == 0) throw new ArgumentException("Masukkan minimal satu obat/BHP.");
        foreach (var l in rows)
        {
            if (l.Jumlah <= 0 || l.Jumlah > l.Stok) throw new ArgumentException($"Jumlah {l.Nama} harus lebih dari 0 dan tidak melebihi stok {l.Stok:N2}.");
            if (l.Harga < 0 || l.DiskonPersen is < 0 or > 100 || l.Aturan.Length > 150) throw new ArgumentException($"Harga, diskon, atau aturan pakai {l.Nama} tidak valid.");
            if (Batch && (l.Batch.Length == 0 || l.Faktur.Length == 0)) throw new ArgumentException($"Pilih batch dan faktur {l.Nama} (batch obat aktif).");
        }
        var subtotal = rows.Sum(l => l.Total);
        var ppn = subtotal * h.PpnPersen / 100;
        var total = subtotal + ppn + h.Ongkir;
        if (h.UangMuka > total) throw new ArgumentException("Uang muka tidak boleh melebihi tagihan.");
        var sisa = total - h.UangMuka;

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            if (await db.CountAsync("SELECT COUNT(*) FROM pasien WHERE no_rkm_medis=@p0", h.NoRm) == 0) throw new InvalidOperationException("Pasien sudah tidak tersedia.");
            if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0 AND status='1'", h.Nip) == 0) throw new InvalidOperationException("Petugas tidak aktif.");
            if (await db.CountAsync("SELECT COUNT(*) FROM bangsal WHERE kd_bangsal=@p0 AND status='1'", h.KdBangsal) == 0) throw new InvalidOperationException("Lokasi tidak aktif.");
            if (await db.CountAsync("SELECT COUNT(*) FROM piutang WHERE nota_piutang=@p0", h.Nota) > 0) throw new InvalidOperationException("Nomor nota sudah dipakai; ambil nomor berikutnya.");
            await db.ExecAsync("INSERT INTO piutang(nota_piutang,tgl_piutang,nip,no_rkm_medis,nm_pasien,catatan,jns_jual,ppn,ongkir,uangmuka,sisapiutang,status,tgltempo,kd_bangsal) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,'UMUM',@p11,@p12)",
                h.Nota, h.Tanggal.Date, h.Nip, h.NoRm, h.NamaPasien, h.Catatan[..Math.Min(h.Catatan.Length, 40)], h.JenisJual, ppn, h.Ongkir, h.UangMuka, sisa, h.Tempo.Date, h.KdBangsal);
            var now = DateTime.Now;
            foreach (var l in rows)
            {
                var stock = await db.FirstAsync("SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE", l.Kode, h.KdBangsal, Batch ? l.Batch : "", Batch ? l.Faktur : "");
                if (stock is null || stock.D("stok") < l.Jumlah) throw new InvalidOperationException($"Stok {l.Nama} berubah atau tidak cukup. Muat ulang barang.");
                var awal = stock.D("stok");
                if (Batch)
                {
                    var batch = await db.FirstAsync("SELECT sisa FROM data_batch WHERE kode_brng=@p0 AND no_batch=@p1 AND no_faktur=@p2 FOR UPDATE", l.Kode, l.Batch, l.Faktur);
                    if (batch is null || batch.D("sisa") < l.Jumlah) throw new InvalidOperationException($"Sisa batch {l.Nama} berubah atau tidak cukup.");
                    await db.ExecAsync("UPDATE data_batch SET sisa=sisa-@p0 WHERE kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3", l.Jumlah, l.Kode, l.Batch, l.Faktur);
                }
                await db.ExecAsync("INSERT INTO detailpiutang(nota_piutang,kode_brng,kode_sat,h_jual,h_beli,jumlah,subtotal,dis,bsr_dis,total,no_batch,no_faktur,aturan_pakai) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12)",
                    h.Nota, l.Kode, l.KodeSatuan, l.HargaJual, l.HargaBeli, l.Jumlah, (l.HargaJual + l.Tambah - l.Kurang) * l.Jumlah, l.DiskonPersen, l.BesarDiskon, l.Total, Batch ? l.Batch : "", Batch ? l.Faktur : "", l.Aturan);
                await db.ExecAsync("UPDATE gudangbarang SET stok=stok-@p0 WHERE kode_brng=@p1 AND kd_bangsal=@p2 AND no_batch=@p3 AND no_faktur=@p4", l.Jumlah, l.Kode, h.KdBangsal, Batch ? l.Batch : "", Batch ? l.Faktur : "");
                await db.ExecAsync("INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan) VALUES(@p0,@p1,0,@p2,@p3,'Piutang',@p4,@p5,@p6,@p7,'Simpan',@p8,@p9,@p10)",
                    l.Kode, awal, l.Jumlah, awal - l.Jumlah, now.Date, now.TimeOfDay, petugasLog, h.KdBangsal, Batch ? l.Batch : "", Batch ? l.Faktur : "", $"{h.Nota} {h.NoRm} {h.NamaPasien}");
            }
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, h.Nota, $"PIUTANG DI {h.NamaBangsal.ToUpperInvariant()}, OLEH {petugasLog}",
                [new(akun.GetValueOrDefault("Piutang_Obat", ""), "Piutang obat", sisa, 0), new(akun.GetValueOrDefault("Kontra_Piutang_Obat", ""), "Persediaan", 0, sisa)]);
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }
}

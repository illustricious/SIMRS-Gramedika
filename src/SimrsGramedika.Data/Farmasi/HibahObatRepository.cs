using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Farmasi;

/// <summary>Satu baris hibah obat/BHP (InventoryHibahObatBHP): jumlah dalam satuan hibah, nilai hibah dan nilai yang diakui per satuan hibah.</summary>
public sealed class HibahObatLine : INotifyPropertyChanged
{
    public required string Kode { get; init; }
    public required string Nama { get; init; }
    public required string KdJns { get; init; }
    public required string SatKecil { get; init; }
    public required string NamaSatKecil { get; init; }
    public required string SatBesar { get; init; }
    public required string NamaSatBesar { get; init; }
    public required double Isi { get; init; }

    private double _jumlah, _nilaiHibah, _nilaiDiakui;
    private bool _besar;
    private string _batch = "", _kadaluarsa = "";

    public double Jumlah { get => _jumlah; set { _jumlah = value; Changed(); } }
    public bool PakaiSatuanBesar { get => _besar; set { _besar = value; Changed(); } }
    public string SatuanHibah => PakaiSatuanBesar ? NamaSatBesar : NamaSatKecil;
    public string KodeSatHibah => PakaiSatuanBesar ? SatBesar : SatKecil;
    public double Faktor => PakaiSatuanBesar && Isi > 0 ? Isi : 1;
    public double JumlahKecil => Jumlah * Faktor;
    public double NilaiHibah { get => _nilaiHibah; set { _nilaiHibah = value; Changed(); } }
    public double NilaiDiakui { get => _nilaiDiakui; set { _nilaiDiakui = value; Changed(); } }
    public double SubtotalHibah => Jumlah * NilaiHibah;
    public double SubtotalDiakui => Jumlah * NilaiDiakui;
    public string NoBatch { get => _batch; set { _batch = (value ?? "").Trim(); Changed(); } }
    public string Kadaluarsa { get => _kadaluarsa; set { _kadaluarsa = (value ?? "").Trim(); Changed(); } }
    public DateTime? TanggalKadaluarsa => DateTime.TryParseExact(Kadaluarsa,
        ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.Date : null;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? property = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        foreach (var name in new[] { nameof(SatuanHibah), nameof(JumlahKecil), nameof(SubtotalHibah), nameof(SubtotalDiakui) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

public sealed record HibahObatHeader(string NoHibah, string KodePemberi, string Nip, DateTime Tanggal, string KdBangsal);

/// <summary>
/// Hibah obat dan BHP farmasi (InventoryHibahObatBHP, InventoryCariHibahObatBHP). Menulis hibah_obat_bhp dan detailhibah_obat_bhp,
/// menambah stok gudang, mencatat riwayat 'Hibah' dan batch, lalu menjurnal Hibah_Obat / Kontra_Hibah_Obat sebesar nilai diakui.
/// Beda dari Java: batal ditolak bila stok hasil hibah sudah terpakai (stok tidak boleh minus), dan jurnal pembalik
/// dibuat dari jurnal asal.
/// </summary>
public sealed class HibahObatRepository(DatabaseSettings settings)
{
    private bool Batch => settings.AktifkanBatchObat;

    public static readonly IReadOnlyDictionary<string, string[]> WrittenColumns = new Dictionary<string, string[]>
    {
        ["hibah_obat_bhp"] = ["no_hibah", "kode_pemberi", "nip", "tgl_hibah", "totalhibah", "totalnilai", "kd_bangsal"],
        ["detailhibah_obat_bhp"] = ["no_hibah", "kode_brng", "kode_sat", "jumlah", "h_hibah", "subtotalhibah", "h_diakui", "subtotaldiakui", "no_batch", "jumlah2", "kadaluarsa"],
        ["riwayat_barang_medis"] = ["kode_brng", "stok_awal", "masuk", "keluar", "stok_akhir", "posisi", "tanggal", "jam", "petugas", "kd_bangsal", "status", "no_batch", "no_faktur", "keterangan"],
        ["gudangbarang"] = ["kode_brng", "kd_bangsal", "stok", "no_batch", "no_faktur"],
        ["data_batch"] = ["no_batch", "kode_brng", "tgl_beli", "tgl_kadaluarsa", "asal", "no_faktur", "dasar", "h_beli", .. HargaObat.JualCols, "jumlahbeli", "sisa"],
    };

    public static (double Hibah, double Diakui) Totals(IEnumerable<HibahObatLine> lines)
    {
        var rows = lines.Where(l => l.Jumlah > 0).ToList();
        return (rows.Sum(l => l.SubtotalHibah), rows.Sum(l => l.SubtotalDiakui));
    }

    public async Task<(List<(string Kode, string Nama)> Pemberi, List<(string Kode, string Nama)> Petugas, List<(string Kode, string Nama)> Lokasi)> ReferensiAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var pemberi = (await db.QueryAsync("SELECT kode_pemberi,nama_pemberi FROM pemberihibah ORDER BY nama_pemberi"))
            .Select(r => (r.S("kode_pemberi"), r.S("nama_pemberi"))).ToList();
        var petugas = (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama"))
            .Select(r => (r.S("nip"), r.S("nama"))).ToList();
        var lokasi = (await db.QueryAsync("SELECT kd_bangsal,nm_bangsal FROM bangsal WHERE status='1' ORDER BY nm_bangsal"))
            .Select(r => (r.S("kd_bangsal"), r.S("nm_bangsal"))).ToList();
        return (pemberi, petugas, lokasi);
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime tanggal)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.AutoNomorAsync("SELECT IFNULL(MAX(CONVERT(RIGHT(no_hibah,3),SIGNED)),0) FROM hibah_obat_bhp WHERE tgl_hibah=@p0",
            $"HO{tanggal:yyyyMMdd}", 3, tanggal.Date);
    }

    public async Task<List<HibahObatLine>> CariBarangAsync(string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("""
            SELECT b.kode_brng,b.nama_brng,b.kdjns,b.kode_sat,s.satuan AS nm_kecil,b.kode_satbesar,sb.satuan AS nm_besar,b.isi,b.h_beli
            FROM databarang b LEFT JOIN kodesatuan s ON s.kode_sat=b.kode_sat LEFT JOIN kodesatuan sb ON sb.kode_sat=b.kode_satbesar
            WHERE b.status='1' AND CONCAT_WS(' ',b.kode_brng,b.nama_brng) LIKE @p0 ORDER BY b.nama_brng LIMIT 300
            """, $"%{cari?.Trim()}%")).Select(r =>
        {
            var besar = r.S("kode_satbesar").Length > 0 && r.D("isi") > 0;
            var harga = r.D("h_beli") * (besar ? r.D("isi") : 1);
            return new HibahObatLine
            {
                Kode = r.S("kode_brng"), Nama = r.S("nama_brng"), KdJns = r.S("kdjns"),
                SatKecil = r.S("kode_sat"), NamaSatKecil = r.S("nm_kecil"), SatBesar = r.S("kode_satbesar"), NamaSatBesar = r.S("nm_besar"),
                Isi = r.D("isi"), PakaiSatuanBesar = besar, NilaiHibah = harga, NilaiDiakui = harga,
            };
        }).ToList();
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT h.no_hibah,h.tgl_hibah,p.nama_pemberi,pt.nama AS petugas,bg.nm_bangsal,h.totalhibah,h.totalnilai
            FROM hibah_obat_bhp h LEFT JOIN pemberihibah p ON p.kode_pemberi=h.kode_pemberi LEFT JOIN petugas pt ON pt.nip=h.nip
            LEFT JOIN bangsal bg ON bg.kd_bangsal=h.kd_bangsal
            WHERE h.tgl_hibah BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.no_hibah,p.nama_pemberi,pt.nama,bg.nm_bangsal) LIKE @p2
            ORDER BY h.tgl_hibah DESC,h.no_hibah DESC LIMIT 3000
            """, dari.Date, sampai.Date, $"%{cari?.Trim()}%");
    }

    private static async Task<double[]> PersenAsync(Db db, string mode, HibahObatLine l)
    {
        var (sql, arg) = mode switch
        {
            "Per Jenis" => ("SELECT * FROM setpenjualan WHERE kdjns=@p0", l.KdJns),
            "Per Barang" => ("SELECT * FROM setpenjualanperbarang WHERE kode_brng=@p0", l.Kode),
            _ => ("SELECT * FROM setpenjualanumum LIMIT 1", ""),
        };
        var row = await db.FirstAsync(sql, arg)
            ?? throw new InvalidOperationException($"Pengaturan harga jual ({mode}) untuk {l.Nama} tidak ditemukan.");
        return HargaObat.JualCols.Select(row.D).ToArray();
    }

    public async Task SimpanAsync(HibahObatHeader h, IReadOnlyList<HibahObatLine> lines, string petugasKode)
    {
        var no = h.NoHibah.Trim();
        if (no.Length == 0) throw new ArgumentException("No.Hibah wajib diisi.");
        if (h.KodePemberi.Length == 0 || h.Nip.Length == 0 || h.KdBangsal.Length == 0)
            throw new ArgumentException("Asal hibah, petugas, dan lokasi wajib dipilih dari daftar.");
        var rows = lines.Where(l => l.Jumlah > 0).ToList();
        if (rows.Count == 0) throw new ArgumentException("Masukkan minimal satu barang dengan jumlah lebih dari nol.");
        foreach (var l in rows)
        {
            if (l.NilaiHibah < 0 || l.NilaiDiakui < 0) throw new ArgumentException($"Nilai hibah {l.Nama} tidak valid.");
            if (l.KodeSatHibah.Length == 0) throw new ArgumentException($"Satuan hibah {l.Nama} tidak tersedia.");
            if (l.Kadaluarsa.Length > 0 && l.TanggalKadaluarsa is null) throw new ArgumentException($"Tanggal kadaluarsa {l.Nama} harus dd/MM/yyyy.");
            if (Batch && (l.NoBatch.Length == 0 || l.TanggalKadaluarsa is null))
                throw new ArgumentException($"No.Batch dan kadaluarsa {l.Nama} wajib diisi (batch obat aktif).");
            if (l.NoBatch.Length > 20) throw new ArgumentException($"No.Batch {l.Nama} paling panjang 20 huruf.");
        }
        if (rows.GroupBy(l => (l.Kode, Batch ? l.NoBatch : "")).Any(g => g.Count() > 1))
            throw new ArgumentException("Barang dan nomor batch yang sama muncul lebih dari sekali; gabungkan barisnya.");
        var (totalHibah, totalNilai) = Totals(rows);

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var pemberi = await db.StrAsync("SELECT nama_pemberi FROM pemberihibah WHERE kode_pemberi=@p0", h.KodePemberi);
        var petugasValid = await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0 AND status='1'", h.Nip);
        var lokasi = await db.StrAsync("SELECT nm_bangsal FROM bangsal WHERE kd_bangsal=@p0 AND status='1'", h.KdBangsal);
        if (pemberi.Length == 0 || petugasValid != 1 || lokasi.Length == 0)
            throw new InvalidOperationException("Asal hibah, petugas, atau lokasi sudah tidak valid. Muat ulang daftar.");
        if (await db.CountAsync("SELECT COUNT(*) FROM hibah_obat_bhp WHERE no_hibah=@p0", no) > 0)
            throw new InvalidOperationException($"No.Hibah {no} sudah pernah disimpan.");
        var mode = (await db.FirstAsync("SELECT setharga FROM set_harga_obat LIMIT 1"))?.S("setharga") is { Length: > 0 } m ? m : "Umum";

        await db.ExecAsync("""
            INSERT INTO hibah_obat_bhp(no_hibah,kode_pemberi,nip,tgl_hibah,totalhibah,totalnilai,kd_bangsal) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)
            """, no, h.KodePemberi, h.Nip, h.Tanggal.Date, totalHibah, totalNilai, h.KdBangsal);

        foreach (var l in rows)
        {
            var batch = Batch ? l.NoBatch : "";
            var fakturStok = Batch ? no : "";
            var ed = l.TanggalKadaluarsa;
            await db.ExecAsync("""
                INSERT INTO detailhibah_obat_bhp(no_hibah,kode_brng,kode_sat,jumlah,h_hibah,subtotalhibah,h_diakui,subtotaldiakui,no_batch,jumlah2,kadaluarsa)
                VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10)
                """, no, l.Kode, l.KodeSatHibah, l.Jumlah, l.NilaiHibah, l.SubtotalHibah, l.NilaiDiakui, l.SubtotalDiakui, batch, l.JumlahKecil, ed);

            var awal = Convert.ToDouble(await db.ScalarAsync("""
                SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE
                """, l.Kode, h.KdBangsal, batch, fakturStok) ?? 0d);
            await db.ExecAsync("""
                INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
                VALUES(@p0,@p1,@p2,0,@p3,'Hibah',@p4,CURRENT_TIME(),@p5,@p6,'Simpan',@p7,@p8,@p9)
                """, l.Kode, awal, l.JumlahKecil, awal + l.JumlahKecil, h.Tanggal.Date, petugasKode, h.KdBangsal,
                batch, fakturStok, $"{no} {pemberi}"[..Math.Min(150, no.Length + pemberi.Length + 1)]);
            await db.ExecAsync("""
                INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES(@p0,@p1,@p2,@p3,@p4)
                ON DUPLICATE KEY UPDATE stok=stok+@p2
                """, l.Kode, h.KdBangsal, l.JumlahKecil, batch, fakturStok);

            if (Batch)
            {
                // Harga jual dihitung dari nilai diakui per satuan kecil (dasar), tanpa PPN, seperti setKonversi hibah Java.
                var (_, dasar, jual) = HargaObat.Hitung(l.NilaiDiakui, l.Faktor, l.SubtotalDiakui, l.JumlahKecil, 0,
                    new HargaSetting(mode, true, false), await PersenAsync(db, mode, l));
                await db.ExecAsync($"""
                    INSERT INTO data_batch(no_batch,kode_brng,tgl_beli,tgl_kadaluarsa,asal,no_faktur,dasar,h_beli,{string.Join(",", HargaObat.JualCols)},jumlahbeli,sisa)
                    VALUES(@p0,@p1,@p2,@p3,'Hibah',@p4,@p5,@p5,{string.Join(",", Enumerable.Range(6, 10).Select(i => $"@p{i}"))},@p16,@p16)
                    """, [batch, l.Kode, h.Tanggal.Date, ed, no, dasar, .. jual.Cast<object?>(), l.JumlahKecil]);
            }
        }

        if (totalNilai > 0)
        {
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"HIBAH OBAT & BHP DI {lokasi.ToUpperInvariant()}, OLEH {petugasKode}",
                [new(akun.GetValueOrDefault("Hibah_Obat", ""), "PERSEDIAAN HIBAH OBAT & BHP", totalNilai, 0),
                 new(akun.GetValueOrDefault("Kontra_Hibah_Obat", ""), "PENDAPATAN HIBAH", 0, totalNilai)]);
        }
        await db.CommitAsync();
    }

    public async Task HapusAsync(string noHibah, string petugasKode)
    {
        var no = noHibah.Trim();
        if (no.Length == 0) throw new ArgumentException("Pilih hibah yang akan dibatalkan.");
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var header = await db.FirstAsync("SELECT kd_bangsal,totalnilai FROM hibah_obat_bhp WHERE no_hibah=@p0 FOR UPDATE", no)
            ?? throw new InvalidOperationException("Hibah sudah tidak ada.");
        var lokasi = header.S("kd_bangsal");
        var lines = await db.QueryAsync("""
            SELECT kode_brng,no_batch,jumlah2 FROM detailhibah_obat_bhp WHERE no_hibah=@p0 ORDER BY kode_brng,no_batch FOR UPDATE
            """, no);
        if (lines.Count == 0) throw new InvalidOperationException("Rincian hibah kosong; pembatalan dihentikan.");

        string? jurnalAsal = null;
        List<Row> akunAsal = [];
        if (header.D("totalnilai") > 0)
        {
            var j = await db.FirstAsync("""
                SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0 AND keterangan LIKE 'HIBAH OBAT%'
                ORDER BY tgl_jurnal DESC,jam_jurnal DESC,no_jurnal DESC LIMIT 1 FOR UPDATE
                """, no) ?? throw new InvalidOperationException("Jurnal hibah asal tidak ditemukan; batalkan lewat Khanza setelah rekonsiliasi.");
            jurnalAsal = j.S("no_jurnal");
            akunAsal = await db.QueryAsync("SELECT kd_rek,debet,kredit FROM detailjurnal WHERE no_jurnal=@p0 FOR UPDATE", jurnalAsal);
            var total = header.D("totalnilai");
            if (akunAsal.Count == 0 || Math.Abs(akunAsal.Sum(x => x.D("debet")) - total) > 0.01
                || Math.Abs(akunAsal.Sum(x => x.D("kredit")) - total) > 0.01)
                throw new InvalidOperationException("Jurnal asal tidak cocok dengan nilai hibah; batalkan lewat Khanza setelah rekonsiliasi.");
        }

        foreach (var line in lines)
        {
            var kode = line.S("kode_brng");
            var batch = Batch ? line.S("no_batch") : "";
            var faktur = Batch ? no : "";
            var qty = line.D("jumlah2");
            var stock = await db.FirstAsync("""
                SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE
                """, kode, lokasi, batch, faktur);
            var before = stock?.D("stok") ?? 0;
            if (before < qty)
                throw new InvalidOperationException($"Stok {kode} sisa {before:0.##}, kurang dari {qty:0.##} hasil hibah; sebagian sudah terpakai, hibah tidak bisa dibatalkan.");
            await db.ExecAsync("""
                INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
                VALUES(@p0,@p1,0,@p2,@p3,'Hibah',CURRENT_DATE(),CURRENT_TIME(),@p4,@p5,'Hapus',@p6,@p7,@p8)
                """, kode, before, qty, before - qty, petugasKode, lokasi, batch, faktur, no);
            await db.ExecAsync("UPDATE gudangbarang SET stok=stok-@p0 WHERE kode_brng=@p1 AND kd_bangsal=@p2 AND no_batch=@p3 AND no_faktur=@p4",
                qty, kode, lokasi, batch, faktur);
            if (Batch)
                await db.ExecAsync("DELETE FROM data_batch WHERE kode_brng=@p0 AND no_batch=@p1 AND no_faktur=@p2", kode, batch, no);
        }

        await db.ExecAsync("DELETE FROM hibah_obat_bhp WHERE no_hibah=@p0", no);
        if (jurnalAsal is not null)
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"BATAL HIBAH OBAT & BHP DI {lokasi}, OLEH {petugasKode}",
                akunAsal.Select(x => new JurnalLine(x.S("kd_rek"), "Pembatalan Hibah Obat & BHP", x.D("kredit"), x.D("debet"))));
        await db.CommitAsync();
    }
}

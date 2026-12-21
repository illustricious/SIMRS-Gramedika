using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Farmasi;

/// <summary>Satu racikan pada nota jual (obat_racikan_jual): nama, metode racik, jumlah racikan, aturan pakai dan obat penyusunnya.</summary>
public sealed record PenjualanRacikanInput(string NamaRacik, string KdRacik, int JmlRacik, string AturanPakai, string Keterangan,
    IReadOnlyList<PenjualanLineInput> Items);

public sealed class PenjualanTunaiService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "penjualan_obat";
    public const string IzinVerifikasi = "kasir_ralan";
    public const string Menunggu = "Belum Dibayar";

    public async Task<bool> PerluVerifikasiAsync()
    {
        PastikanIzin(Izin);
        await using var db = await Db.OpenAsync(settings);
        return await BacaModeAsync(db);
    }

    public async Task<IReadOnlyList<(string Kode, string Nama)>> MetodeRacikAsync()
    {
        PastikanIzin(Izin);
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kd_racik,nm_racik FROM metode_racik ORDER BY nm_racik"))
            .Select(r => (r.S("kd_racik"), r.S("nm_racik"))).ToList();
    }

    public async Task<IReadOnlyList<string>> AkunAsync()
    {
        if (!user.HasPermission(Izin) && !user.HasPermission(IzinVerifikasi))
            throw new InvalidOperationException("Akun tidak memiliki hak penjualan atau verifikasi.");
        await using var db = await Db.OpenAsync(settings);
        var rows = await db.QueryAsync("SELECT nama_bayar FROM akun_bayar WHERE COALESCE(ppn,0)=0 AND kd_rek<>'' ORDER BY nama_bayar");
        return rows.Select(r => r.S("nama_bayar")).ToList();
    }

    public async Task<string> SimpanAsync(IReadOnlyList<PenjualanLineInput> lines, string keterangan, string nip,
        string noRm, string lokasi, string akunBayar, decimal diterima, bool menungguVerifikasi = false,
        IReadOnlyList<PenjualanRacikanInput>? racikan = null)
    {
        PastikanIzin(Izin);
        if (!user.IsAdminUtama && !string.Equals(user.UserId, nip, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Gunakan kode petugas akun sendiri.");
        if (string.IsNullOrWhiteSpace(noRm) || string.IsNullOrWhiteSpace(lokasi) || keterangan.Length is 0 or > 40)
            throw new ArgumentException("Isi nomor RM, lokasi dan catatan hingga 40 karakter.");
        PenjualanLineInput Rapikan(PenjualanLineInput x) => x with { NoBatch = x.NoBatch?.Trim() ?? "", NoFaktur = x.NoFaktur?.Trim() ?? "" };
        var racik = (racikan ?? []).Select(r => r with
        {
            NamaRacik = r.NamaRacik.Trim(), KdRacik = r.KdRacik.Trim(), AturanPakai = r.AturanPakai.Trim(), Keterangan = r.Keterangan.Trim(),
            Items = r.Items.Select(Rapikan).ToList(),
        }).ToList();
        if (racik.Count > 98) throw new ArgumentException("Maksimal 98 racikan per nota.");
        if (racik.Any(r => r.NamaRacik.Length is 0 or > 100 || r.KdRacik.Length is 0 or > 3 || r.JmlRacik <= 0 ||
                r.AturanPakai.Length > 150 || r.Keterangan.Length > 50 || r.Items.Count == 0))
            throw new ArgumentException("Setiap racikan wajib punya nama, metode, jumlah racikan, dan minimal satu obat; aturan pakai paling panjang 150 dan keterangan 50 karakter.");
        // Baris biasa tanpa nomor racik, baris racikan membawa nomornya (1..98) seperti detail_obat_racikan_jual.
        var semua = lines.Select(x => (Line: Rapikan(x), NoRacik: ""))
            .Concat(racik.SelectMany((r, i) => r.Items.Select(x => (Line: x, NoRacik: (i + 1).ToString())))).ToList();
        var input = semua.Select(x => x.Line).ToList();
        if (input.Count == 0 || input.Any(x => x.Jumlah <= 0 || x.PtgRp != 0 || x.TambahanRp != 0 ||
            (settings.AktifkanBatchObat ? x.NoBatch!.Length == 0 || x.NoFaktur!.Length == 0 : x.NoBatch!.Length != 0 || x.NoFaktur!.Length != 0)) ||
            input.Select(x => (x.KodeBarang.ToUpperInvariant(), x.NoBatch!.ToUpperInvariant(), x.NoFaktur!.ToUpperInvariant())).Distinct().Count() != input.Count)
            throw new ArgumentException("Isi jumlah positif untuk tiap obat dan batch yang berbeda (juga antar racikan), tanpa diskon atau biaya tambahan.");

        await using var db = await Db.OpenAsync(settings);
        for (var attempt = 1; ; attempt++)
        {
            await db.BeginAsync();
            try
            {
                if (await BacaModeAsync(db) != menungguVerifikasi)
                    throw new InvalidOperationException("Pengaturan verifikasi Kasir berubah. Muat ulang penjualan.");
                var nama = await db.StrAsync("SELECT nm_pasien FROM pasien WHERE no_rkm_medis=@p0", noRm);
                var lokasiNama = await db.StrAsync("SELECT nm_bangsal FROM bangsal WHERE kd_bangsal=@p0 AND status='1'", lokasi);
                var rekening = menungguVerifikasi ? null : await BacaRekeningAsync(db, akunBayar);
                if (nama.Length == 0 || lokasiNama.Length == 0 ||
                    await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0 AND status='1'", nip) != 1)
                    throw new InvalidOperationException("Nomor RM, lokasi atau petugas tidak valid.");
                var now = (await db.FirstAsync("SELECT NOW() waktu"))!.Dt("waktu")!.Value;
                var urut = await db.CountAsync("SELECT COALESCE(MAX(CAST(RIGHT(nota_jual,3) AS UNSIGNED)),0) FROM penjualan WHERE tgl_jual=@p0", now.Date);
                if (urut >= 999) throw new InvalidOperationException("Nomor nota penjualan hari ini sudah penuh.");
                var nota = $"PJ{now:yyyyMMdd}{urut + 1:D3}";
                await db.ExecAsync("""
                    INSERT INTO penjualan(nota_jual,tgl_jual,nip,no_rkm_medis,nm_pasien,keterangan,jns_jual,ongkir,ppn,status,kd_bangsal,kd_rek,nama_bayar)
                    VALUES(@p0,@p1,@p2,@p3,@p4,@p5,'Jual Bebas',0,0,@p6,@p7,@p8,@p9)
                    """, nota, now.Date, nip, noRm, nama, keterangan, menungguVerifikasi ? Menunggu : "Sudah Dibayar",
                    lokasi, rekening, menungguVerifikasi ? null : akunBayar);

                for (var i = 0; i < racik.Count; i++)
                {
                    if (await db.CountAsync("SELECT COUNT(*) FROM metode_racik WHERE kd_racik=@p0", racik[i].KdRacik) != 1)
                        throw new InvalidOperationException($"Metode racik {racik[i].KdRacik} tidak ditemukan.");
                    await db.ExecAsync("""
                        INSERT INTO obat_racikan_jual(nota_jual,no_racik,nama_racik,kd_racik,jml_dr,aturan_pakai,keterangan) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)
                        """, nota, (i + 1).ToString(), racik[i].NamaRacik, racik[i].KdRacik, racik[i].JmlRacik, racik[i].AturanPakai, racik[i].Keterangan);
                }

                var rincian = new List<BarisJual>();
                foreach (var (line, noRacik) in semua.OrderBy(x => x.Line.KodeBarang, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(x => x.Line.NoBatch, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Line.NoFaktur, StringComparer.OrdinalIgnoreCase))
                {
                    var master = await db.FirstAsync($"""
                        SELECT kode_sat,jualbebas,{settings.HppColumn} hpp FROM databarang WHERE kode_brng=@p0 AND status='1' FOR UPDATE
                        """, line.KodeBarang) ?? throw new InvalidOperationException($"Barang {line.KodeBarang} sudah tidak aktif.");
                    var stok = await KunciStokAsync(db, line.KodeBarang, lokasi, line.NoBatch!, line.NoFaktur!);
                    var hargaHpp = settings.AktifkanBatchObat
                        ? await BacaBatchAsync(db, line.KodeBarang, line.NoBatch!, line.NoFaktur!)
                        : master;
                    var harga = Convert.ToDecimal(hargaHpp["jualbebas"] ?? 0m);
                    if (settings.AktifkanBatchObat && settings.PembulatanHargaObat) harga = Math.Ceiling(harga / 100m) * 100m;
                    var dasar = Convert.ToDecimal(hargaHpp["hpp"] ?? throw new InvalidOperationException($"HPP {line.KodeBarang} belum diatur."));
                    if ((!settings.AktifkanBatchObat && harga % 100 != 0) || harga <= 0 || harga != line.HargaSatuan || dasar < 0)
                        throw new InvalidOperationException($"Harga atau HPP {line.KodeBarang} tidak valid atau berubah. Muat ulang katalog.");
                    var baris = new BarisJual(line.KodeBarang, line.NoBatch!, line.NoFaktur!, line.Jumlah, harga * line.Jumlah, dasar);
                    PeriksaStok(baris, stok, settings.AktifkanBatchObat ? hargaHpp : null);
                    if (!menungguVerifikasi) await KurangiStokAsync(db, baris, stok, lokasi, nip, nota, now);
                    await db.ExecAsync("""
                        INSERT INTO detailjual(nota_jual,kode_brng,kode_sat,h_jual,h_beli,jumlah,subtotal,dis,bsr_dis,tambahan,
                            embalase,tuslah,aturan_pakai,total,no_batch,no_faktur)
                        VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,0,0,0,0,0,'',@p6,@p7,@p8)
                        """, nota, line.KodeBarang, master["kode_sat"], harga, dasar, line.Jumlah, baris.Total, baris.Batch, baris.Faktur);
                    if (noRacik.Length > 0)
                        await db.ExecAsync("INSERT INTO detail_obat_racikan_jual(nota_jual,no_racik,kode_brng) VALUES(@p0,@p1,@p2)", nota, noRacik, line.KodeBarang);
                    rincian.Add(baris);
                }
                if (!menungguVerifikasi)
                {
                    if (diterima < rincian.Sum(x => x.Total)) throw new InvalidOperationException("Jumlah bayar kurang dari total nota.");
                    await JurnalPelunasanAsync(db, nota, noRm, nama, lokasiNama, nip, akunBayar, rekening!, now, rincian);
                }
                await db.CommitAsync();
                return nota;
            }
            catch (MySqlException ex) when (attempt < 5 && ex.Number is 1062 or 1213 or 1205) { await db.DisposeTxAsync(); }
        }
    }

    public async Task VerifikasiAsync(string nota, string akunBayar, decimal diterima, decimal? totalDilihat = null)
    {
        PastikanIzin(IzinVerifikasi);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var header = await db.FirstAsync("""
            SELECT status,jns_jual,ongkir,ppn,kd_bangsal,no_rkm_medis,nm_pasien FROM penjualan WHERE nota_jual=@p0 FOR UPDATE
            """, nota) ?? throw new InvalidOperationException("Nota penjualan tidak ditemukan.");
        if (header.S("status") != Menunggu)
            throw new InvalidOperationException("Nota sudah dibayar. Muat ulang data penjualan.");
        if (header.S("jns_jual") != "Jual Bebas" || header.D("ongkir") != 0 || header.D("ppn") != 0)
            throw new InvalidOperationException("Verifikasi ini mendukung Jual Bebas tanpa ongkir atau PPN.");
        var rows = await db.QueryAsync("""
            SELECT kode_brng,no_batch,no_faktur,jumlah,total,h_beli,dis,bsr_dis,tambahan,embalase,tuslah
            FROM detailjual WHERE nota_jual=@p0 ORDER BY kode_brng,no_batch,no_faktur FOR UPDATE
            """, nota);
        var rincian = rows.Select(r => new BarisJual(r.S("kode_brng"), r.S("no_batch"), r.S("no_faktur"),
            Convert.ToDecimal(r["jumlah"]), Convert.ToDecimal(r["total"]), Convert.ToDecimal(r["h_beli"]))).ToList();
        if (rincian.Count == 0 || rincian.Any(x => x.Jumlah <= 0 || x.Total <= 0 || x.Hpp < 0 || (x.Batch.Length == 0) != (x.Faktur.Length == 0)) ||
            rows.Any(r => r.D("dis") != 0 || r.D("bsr_dis") != 0 || r.D("tambahan") != 0 || r.D("embalase") != 0 || r.D("tuslah") != 0))
            throw new InvalidOperationException("Rincian nota kosong atau mengandung nilai yang belum didukung.");
        var total = rincian.Sum(x => x.Total);
        if (totalDilihat is { } dilihat && decimal.Round(total, 4, MidpointRounding.AwayFromZero) != dilihat)
            throw new InvalidOperationException("Jumlah tagihan berubah. Muat ulang data penjualan.");
        if (diterima < total) throw new InvalidOperationException("Jumlah bayar kurang dari total nota.");
        var rekening = await BacaRekeningAsync(db, akunBayar);
        var lokasi = header.S("kd_bangsal");
        var lokasiNama = await db.StrAsync("SELECT nm_bangsal FROM bangsal WHERE kd_bangsal=@p0", lokasi);
        var now = (await db.FirstAsync("SELECT NOW() waktu"))!.Dt("waktu")!.Value;
        foreach (var baris in rincian)
        {
            var stok = await KunciStokAsync(db, baris.Kode, lokasi, baris.Batch, baris.Faktur);
            var batch = baris.Batch.Length > 0 ? await BacaBatchAsync(db, baris.Kode, baris.Batch, baris.Faktur) : null;
            PeriksaStok(baris, stok, batch);
            await KurangiStokAsync(db, baris, stok, lokasi, user.KodeLegacy, nota, now);
        }
        await JurnalPelunasanAsync(db, nota, header.S("no_rkm_medis"), header.S("nm_pasien"),
            lokasiNama, user.KodeLegacy, akunBayar, rekening, now, rincian);
        await db.ExecAsync("UPDATE penjualan SET status='Sudah Dibayar',kd_rek=@p0,nama_bayar=@p1 WHERE nota_jual=@p2", rekening, akunBayar, nota);
        await db.CommitAsync();
    }

    private sealed record BarisJual(string Kode, string Batch, string Faktur, decimal Jumlah, decimal Total, decimal Hpp);

    private async Task<Row> BacaBatchAsync(Db db, string kode, string batch, string faktur) => await db.FirstAsync($"""
        SELECT jualbebas,{settings.HppColumn} hpp,CAST(sisa AS DECIMAL(20,6)) sisa FROM data_batch
        WHERE kode_brng=@p0 AND no_batch=@p1 AND no_faktur=@p2 FOR UPDATE
        """, kode, batch, faktur) ?? throw new InvalidOperationException($"Batch {batch} untuk {kode} tidak ditemukan.");

    private static async Task<decimal> KunciStokAsync(Db db, string kode, string lokasi, string batch, string faktur)
    {
        var stok = await db.FirstAsync("""
            SELECT CAST(stok AS DECIMAL(20,6)) stok FROM gudangbarang
            WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE
            """, kode, lokasi, batch, faktur);
        return Convert.ToDecimal(stok?["stok"] ?? 0m);
    }

    private static void PeriksaStok(BarisJual item, decimal stok, Row? batch)
    {
        if (stok < item.Jumlah) throw new InvalidOperationException($"Stok {item.Kode} tidak cukup di lokasi asal.");
        if (batch is not null && Convert.ToDecimal(batch["sisa"]) < item.Jumlah)
            throw new InvalidOperationException($"Sisa batch {item.Batch} untuk {item.Kode} tidak cukup.");
    }

    private static async Task KurangiStokAsync(Db db, BarisJual item, decimal awal, string lokasi, string petugas, string nota, DateTime now)
    {
        await db.ExecAsync("""
            UPDATE gudangbarang SET stok=stok-@p4 WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3
            """, item.Kode, lokasi, item.Batch, item.Faktur, item.Jumlah);
        if (item.Batch.Length > 0)
            await db.ExecAsync("UPDATE data_batch SET sisa=sisa-@p0 WHERE kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3",
                item.Jumlah, item.Kode, item.Batch, item.Faktur);
        await db.ExecAsync("""
            INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
            VALUES(@p0,@p1,0,@p2,@p3,'Penjualan',@p4,@p5,@p6,@p7,'Simpan',@p8,@p9,@p10)
            """, item.Kode, awal, item.Jumlah, awal - item.Jumlah, now.Date, now.TimeOfDay, petugas, lokasi, item.Batch, item.Faktur, nota);
    }

    private async Task JurnalPelunasanAsync(Db db, string nota, string noRm, string nama, string lokasi, string nip,
        string akunBayar, string rekening, DateTime now, IReadOnlyList<BarisJual> rincian)
    {
        var total = rincian.Sum(x => x.Total);
        var hpp = rincian.Sum(x => x.Hpp * x.Jumlah);
        var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
        await JurnalPoster.PostAsync(db.Conn, db.Tx!, nota, $"PENJUALAN DI {lokasi}, OLEH {user.KodeLegacy}",
            [new(rekening, akunBayar, (double)total, 0), new(akun.GetValueOrDefault("Penjualan_Obat", ""), "Penjualan obat", 0, (double)total),
             new(akun.GetValueOrDefault("HPP_Obat_Jual_Bebas", ""), "HPP obat", (double)hpp, 0),
             new(akun.GetValueOrDefault("Persediaan_Obat_Jual_Bebas", ""), "Persediaan obat", 0, (double)hpp)]);
        await db.ExecAsync("""
            INSERT INTO tagihan_sadewa(no_nota,no_rkm_medis,nama_pasien,alamat,tgl_bayar,jenis_bayar,jumlah_tagihan,jumlah_bayar,status,petugas)
            VALUES(@p0,@p1,@p2,'-',@p3,'Pelunasan',@p4,@p4,'Sudah',@p5)
            """, nota, noRm, nama, now, total, nip);
    }

    private static async Task<bool> BacaModeAsync(Db db)
    {
        var config = await db.FirstAsync("SELECT verifikasi_penjualan_di_kasir,tampilkan_ppnobat_ralan FROM set_nota LIMIT 1");
        if (config?.S("tampilkan_ppnobat_ralan") != "No" || config.S("verifikasi_penjualan_di_kasir") is not ("Yes" or "No"))
            throw new InvalidOperationException("Pengaturan Jual Bebas belum lengkap atau PPN obat aktif.");
        return config.S("verifikasi_penjualan_di_kasir") == "Yes";
    }

    private static async Task<string> BacaRekeningAsync(Db db, string akunBayar)
    {
        var rekening = await db.StrAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0 AND COALESCE(ppn,0)=0", akunBayar);
        if (rekening.Length == 0) throw new InvalidOperationException("Pilih akun bayar aktif tanpa biaya tambahan.");
        return rekening;
    }

    private void PastikanIzin(string izin)
    {
        if (!user.HasPermission(izin)) throw new InvalidOperationException("Akun tidak memiliki hak untuk tindakan penjualan ini.");
    }
}

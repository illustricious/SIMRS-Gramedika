using System.ComponentModel;
using System.Runtime.CompilerServices;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Farmasi;

public sealed record PemberianObatKonteks(string NoRawat, string NoRm, string Pasien, string KdPj, string Kelas, double Kenaikan, string Depo, string Tarif);

/// <summary>Satu obat stok pasien rawat inap pada satu tanggal pemberian (DlgCariObat3): dosis pagi, siang, sore, malam dan retur.</summary>
public sealed class PemberianObatBaris : INotifyPropertyChanged
{
    public required string Kode { get; init; }
    public required string Nama { get; init; }
    public required string NoBatch { get; init; }
    public required string NoFaktur { get; init; }
    public string AturanPakai { get; init; } = "";
    public string Jadwal { get; init; } = "";
    public double Kapasitas { get; init; } = 1;
    public double MasukHariIni { get; init; }
    public double TotalMasuk { get; init; }
    public double TotalKeluar { get; init; }
    public double KeluarHariIni { get; init; }
    public double ReturSebelumnya { get; init; }

    private double _pagi, _siang, _sore, _malam, _retur;
    private bool _bagiKapasitas;
    public double Pagi { get => _pagi; set { _pagi = value; Changed(); } }
    public double Siang { get => _siang; set { _siang = value; Changed(); } }
    public double Sore { get => _sore; set { _sore = value; Changed(); } }
    public double Malam { get => _malam; set { _malam = value; Changed(); } }
    public double Retur { get => _retur; set { _retur = value; Changed(); } }
    /// <summary>Kolom K Khanza: dosis dibagi kapasitas obat (mis. ml per ampul) sebelum disimpan.</summary>
    public bool BagiKapasitas { get => _bagiKapasitas; set { _bagiKapasitas = value; Changed(); } }

    public double Faktor => BagiKapasitas && Kapasitas > 0 ? 1 / Kapasitas : 1;
    public double JumlahHariIni => (Pagi + Siang + Sore + Malam) * Faktor;
    public double KeluarLain => Math.Max(0, TotalKeluar - KeluarHariIni);
    public double TotalKeluarBaru => KeluarLain + JumlahHariIni;
    public double SisaRetur => Math.Max(0, TotalMasuk - TotalKeluarBaru);
    public double Hilang => Math.Max(0, TotalMasuk - TotalKeluarBaru - Math.Max(Retur, ReturSebelumnya));

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        foreach (var n in new[] { nameof(JumlahHariIni), nameof(TotalKeluarBaru), nameof(SisaRetur), nameof(Hilang) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }
}

/// <summary>
/// Pemberian Obat Ranap per tanggal dari stok obat pasien (DlgCariObat3, tombol Input Obat Rawat Inap).
/// Simpan menulis ulang detail_pemberian_obat status Ranap pada tanggal itu (jam 07:00, 12:00, 16:00, 20:00),
/// dan retur mengembalikan stok ke depo. Beda dari Java: satu transaksi, dosis tidak boleh melebihi stok masuk
/// (Java hanya membandingkan dengan jumlah per baris), retur tidak boleh melebihi sisa, dan billing yang
/// sudah dibayar atau bernota menolak.
/// </summary>
public sealed class PemberianObatRanapService(DatabaseSettings settings, AuthenticatedUser user)
{
    public const string Izin = "beri_obat";
    private const double Toleransi = 0.000001;

    public static readonly IReadOnlyDictionary<string, string> Tarif = new Dictionary<string, string>
    {
        ["Kelas 1"] = "kelas1", ["Kelas 2"] = "kelas2", ["Kelas 3"] = "kelas3", ["Utama/BPJS"] = "utama",
        ["VIP"] = "vip", ["VVIP"] = "vvip", ["Beli Luar"] = "beliluar", ["Karyawan"] = "karyawan",
    };

    private static readonly (string Kolom, string Jam)[] Slot = [("pagi", "07:00:00"), ("siang", "12:00:00"), ("sore", "16:00:00"), ("malam", "20:00:00")];

    public async Task<PemberianObatKonteks> KonteksAsync(string noRawat)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var reg = await db.FirstAsync("""
            SELECT g.no_rawat,g.no_rkm_medis,p.nm_pasien,g.kd_pj FROM reg_periksa g JOIN pasien p ON p.no_rkm_medis=g.no_rkm_medis WHERE g.no_rawat=@p0
            """, noRawat) ?? throw new InvalidOperationException("Registrasi tidak ditemukan.");
        var kamar = await db.FirstAsync($"""
            SELECT k.kd_bangsal,k.kelas FROM kamar_inap i JOIN kamar k ON k.kd_kamar=i.kd_kamar
            WHERE i.no_rawat={RawatGabungService.PemilikKamar("@p0")} ORDER BY (i.stts_pulang='-') DESC,i.tgl_masuk DESC,i.jam_masuk DESC LIMIT 1
            """, noRawat);
        var kelas = kamar?.S("kelas") ?? "";
        var tarif = kelas switch
        {
            "Kelas 1" => "Kelas 1", "Kelas 2" => "Kelas 2", "Kelas 3" => "Kelas 3", "Kelas Utama" => "Utama/BPJS",
            "Kelas VIP" => "VIP", "Kelas VVIP" => "VVIP", _ => "Kelas 1",
        };
        var naik = Convert.ToDouble(await db.ScalarAsync("SELECT hargajual/100 FROM set_harga_obat_ranap WHERE kd_pj=@p0 AND kelas=@p1",
            reg.S("kd_pj"), kelas) ?? 0d);
        var depo = kamar is null ? "" : await db.StrAsync("SELECT kd_depo FROM set_depo_ranap WHERE kd_bangsal=@p0 ORDER BY kd_depo LIMIT 1", kamar.S("kd_bangsal"));
        if (depo.Length == 0)
        {
            var lokasi = await db.FirstAsync("SELECT kd_bangsal,asal_stok FROM set_lokasi LIMIT 1");
            depo = lokasi?.S("asal_stok") == "Gunakan Stok Bangsal" && kamar is not null ? kamar.S("kd_bangsal") : lokasi?.S("kd_bangsal") ?? "";
        }
        return new(noRawat, reg.S("no_rkm_medis"), reg.S("nm_pasien"), reg.S("kd_pj"), kelas, naik, depo, tarif);
    }

    public async Task<List<(string Kode, string Nama)>> DepoAsync()
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kd_bangsal,nm_bangsal FROM bangsal WHERE status='1' ORDER BY nm_bangsal"))
            .Select(r => (r.S("kd_bangsal"), r.S("nm_bangsal"))).ToList();
    }

    public async Task<List<PemberianObatBaris>> MuatAsync(string noRawat, DateTime tanggal)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var jam = string.Join(",", Enumerable.Range(0, 24).Select(h => $"IF(MAX(s.jam{h:00}='true'),'{h:00}',NULL)"));
        var stok = await db.QueryAsync($"""
            SELECT s.kode_brng,b.nama_brng,s.no_batch,s.no_faktur,SUM(s.jumlah) AS jumlah,MAX(s.aturan_pakai) AS aturan,IFNULL(b.kapasitas,0) AS kapasitas,
            CONCAT_WS(',',{jam}) AS jadwal
            FROM stok_obat_pasien s JOIN databarang b ON b.kode_brng=s.kode_brng WHERE s.no_rawat=@p0
            GROUP BY s.kode_brng,s.no_batch,s.no_faktur ORDER BY b.nama_brng
            """, noRawat);
        var hasil = new List<PemberianObatBaris>();
        foreach (var s in stok)
        {
            var kode = s.S("kode_brng"); var batch = s.S("no_batch"); var faktur = s.S("no_faktur");
            var masuk = Convert.ToDouble(await db.ScalarAsync("""
                SELECT IFNULL(SUM(jumlah),0) FROM stok_obat_pasien WHERE no_rawat=@p0 AND tanggal=@p1 AND kode_brng=@p2 AND no_batch=@p3 AND no_faktur=@p4
                """, noRawat, tanggal.Date, kode, batch, faktur));
            var dosis = new double[4];
            string[] awal = ["00:00:00", "10:00:00", "15:00:00", "19:00:00"], akhir = ["10:00:00", "15:00:00", "19:00:00", "23:59:59"];
            for (var i = 0; i < 4; i++)
                dosis[i] = Convert.ToDouble(await db.ScalarAsync($"""
                    SELECT IFNULL(SUM(jml),0) FROM detail_pemberian_obat WHERE status='Ranap' AND no_rawat=@p0 AND tgl_perawatan=@p1 AND kode_brng=@p2
                    AND no_batch=@p3 AND no_faktur=@p4 AND jam {(i == 0 ? ">=" : ">")} @p5 AND jam<=@p6
                    """, noRawat, tanggal.Date, kode, batch, faktur, awal[i], akhir[i]));
            var keluar = Convert.ToDouble(await db.ScalarAsync("""
                SELECT IFNULL(SUM(jml),0) FROM detail_pemberian_obat WHERE status='Ranap' AND no_rawat=@p0 AND kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3
                """, noRawat, kode, batch, faktur));
            var retur = Convert.ToDouble(await db.ScalarAsync("""
                SELECT IFNULL(SUM(jml),0) FROM returpasien WHERE no_rawat=@p0 AND kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3
                """, noRawat, kode, batch, faktur));
            hasil.Add(new PemberianObatBaris
            {
                Kode = kode, Nama = s.S("nama_brng"), NoBatch = batch, NoFaktur = faktur, AturanPakai = s.S("aturan"), Jadwal = s.S("jadwal"),
                Kapasitas = s.D("kapasitas") > 0 ? s.D("kapasitas") : 1, MasukHariIni = masuk, TotalMasuk = s.D("jumlah"), TotalKeluar = keluar,
                KeluarHariIni = dosis.Sum(), ReturSebelumnya = retur, Pagi = dosis[0], Siang = dosis[1], Sore = dosis[2], Malam = dosis[3], Retur = retur,
            });
        }
        return hasil;
    }

    public async Task SimpanAsync(PemberianObatKonteks k, DateTime tanggal, string depo, string tarif, IReadOnlyList<PemberianObatBaris> baris)
    {
        PastikanIzin();
        if (depo.Length == 0) throw new ArgumentException("Pilih depo lokasi retur obat.");
        if (!Tarif.TryGetValue(tarif, out var kolom)) throw new ArgumentException("Jenis tarif obat tidak dikenal.");
        if (baris.Count == 0) throw new ArgumentException("Tidak ada obat untuk disimpan.");
        foreach (var b in baris)
        {
            if (new[] { b.Pagi, b.Siang, b.Sore, b.Malam, b.Retur }.Any(x => x < 0 || double.IsNaN(x)))
                throw new ArgumentException($"Dosis dan retur {b.Nama} tidak boleh negatif.");
            if (b.TotalKeluarBaru > b.TotalMasuk + Toleransi)
                throw new ArgumentException($"Stok {b.Nama} tidak cukup: total pemberian {b.TotalKeluarBaru:0.##} melebihi stok masuk {b.TotalMasuk:0.##}.");
            if (b.Retur > 0 && b.Retur > b.SisaRetur + Toleransi && Math.Abs(b.Retur - b.ReturSebelumnya) > Toleransi)
                throw new ArgumentException($"Retur {b.Nama} {b.Retur:0.##} melebihi sisa {b.SisaRetur:0.##}.");
        }

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var reg = await db.FirstAsync("SELECT status_bayar FROM reg_periksa WHERE no_rawat=@p0 FOR UPDATE", k.NoRawat)
            ?? throw new InvalidOperationException("Registrasi tidak ditemukan.");
        if (reg.S("status_bayar") == "Sudah Bayar"
            || await db.CountAsync("SELECT (SELECT COUNT(*) FROM nota_inap WHERE no_rawat=@p0)+(SELECT COUNT(*) FROM nota_jalan WHERE no_rawat=@p0)", k.NoRawat) > 0)
            throw new InvalidOperationException("Data billing sudah terverifikasi, pemberian obat tidak bisa diubah.");
        if (await db.CountAsync("SELECT COUNT(*) FROM bangsal WHERE kd_bangsal=@p0 AND status='1'", depo) != 1)
            throw new InvalidOperationException("Depo tidak valid. Pilih ulang depo.");

        var batchAktif = settings.AktifkanBatchObat;
        var pasien = $"{k.NoRawat} {k.NoRm} {k.Pasien}";
        foreach (var b in baris)
        {
            var bar = await db.FirstAsync($"""
                SELECT {kolom} AS harga,h_beli,{settings.HppColumn} AS dasar,IFNULL(kapasitas,0) AS kapasitas FROM databarang WHERE kode_brng=@p0
                """, b.Kode) ?? throw new InvalidOperationException($"Obat {b.Nama} tidak ditemukan.");
            var harga = k.Kenaikan > 0 ? Bulat(bar.D("h_beli") + bar.D("h_beli") * k.Kenaikan) : Bulat(bar.D("harga"));
            var kapasitas = bar.D("kapasitas") > 0 ? bar.D("kapasitas") : 1;
            var faktor = b.BagiKapasitas ? 1 / kapasitas : 1;

            await db.ExecAsync("""
                DELETE FROM detail_pemberian_obat WHERE status='Ranap' AND no_rawat=@p0 AND tgl_perawatan=@p1 AND kode_brng=@p2 AND no_batch=@p3 AND no_faktur=@p4
                """, k.NoRawat, tanggal.Date, b.Kode, b.NoBatch, b.NoFaktur);

            if (b.Retur > 0 && Math.Abs(b.Retur - b.ReturSebelumnya) > Toleransi)
            {
                var gBatch = batchAktif ? b.NoBatch : ""; var gFaktur = batchAktif ? b.NoFaktur : "";
                if (b.ReturSebelumnya > 0) await UbahStokReturAsync(db, b, depo, gBatch, gFaktur, -b.ReturSebelumnya, "Hapus", pasien);
                await db.ExecAsync("DELETE FROM returpasien WHERE no_rawat=@p0 AND kode_brng=@p1 AND no_batch=@p2 AND no_faktur=@p3",
                    k.NoRawat, b.Kode, b.NoBatch, b.NoFaktur);
                await db.ExecAsync("INSERT INTO returpasien(tanggal,no_rawat,kode_brng,jml,no_batch,no_faktur) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)",
                    tanggal.Date, k.NoRawat, b.Kode, b.Retur, b.NoBatch, b.NoFaktur);
                await UbahStokReturAsync(db, b, depo, gBatch, gFaktur, b.Retur, "Simpan", pasien);
            }

            double[] dosis = [b.Pagi, b.Siang, b.Sore, b.Malam];
            for (var i = 0; i < Slot.Length; i++)
            {
                if (dosis[i] <= 0) continue;
                var jml = dosis[i] * faktor;
                await db.ExecAsync("""
                    INSERT INTO detail_pemberian_obat(tgl_perawatan,jam,no_rawat,kode_brng,h_beli,biaya_obat,jml,embalase,tuslah,total,status,kd_bangsal,no_batch,no_faktur)
                    VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,0,0,@p7,'Ranap',@p8,@p9,@p10)
                    """, tanggal.Date, Slot[i].Jam, k.NoRawat, b.Kode, bar.D("dasar"), harga, jml, harga * jml, depo, b.NoBatch, b.NoFaktur);
            }
        }
        await db.CommitAsync();
    }

    /// <summary>Retur menambah (jumlah positif) atau membatalkan (negatif) stok depo; batch ikut berubah bila batch obat aktif.</summary>
    private async Task UbahStokReturAsync(Db db, PemberianObatBaris b, string depo, string gBatch, string gFaktur, double jumlah, string status, string pasien)
    {
        var stok = await db.FirstAsync("""
            SELECT stok FROM gudangbarang WHERE kode_brng=@p0 AND kd_bangsal=@p1 AND no_batch=@p2 AND no_faktur=@p3 FOR UPDATE
            """, b.Kode, depo, gBatch, gFaktur);
        var sebelum = stok?.D("stok") ?? 0;
        if (sebelum + jumlah < -Toleransi)
            throw new InvalidOperationException($"Stok depo {b.Nama} sisa {sebelum:0.##}, tidak cukup untuk membatalkan retur {-jumlah:0.##}.");
        if (settings.AktifkanBatchObat
            && await db.ExecAsync("UPDATE data_batch SET sisa=sisa+@p0 WHERE no_batch=@p1 AND no_faktur=@p2 AND kode_brng=@p3", jumlah, b.NoBatch, b.NoFaktur, b.Kode) != 1)
            throw new InvalidOperationException($"Batch {b.NoBatch} {b.Nama} tidak ditemukan.");
        await db.ExecAsync("""
            INSERT INTO gudangbarang(kode_brng,kd_bangsal,stok,no_batch,no_faktur) VALUES(@p0,@p1,@p2,@p3,@p4)
            ON DUPLICATE KEY UPDATE stok=stok+@p2
            """, b.Kode, depo, jumlah, gBatch, gFaktur);
        await db.ExecAsync("""
            INSERT INTO riwayat_barang_medis(kode_brng,stok_awal,masuk,keluar,stok_akhir,posisi,tanggal,jam,petugas,kd_bangsal,status,no_batch,no_faktur,keterangan)
            VALUES(@p0,@p1,@p2,@p3,@p4,'Retur Pasien',CURRENT_DATE(),CURRENT_TIME(),@p5,@p6,@p7,@p8,@p9,@p10)
            """, b.Kode, sebelum, Math.Max(jumlah, 0), Math.Max(-jumlah, 0), sebelum + jumlah, user.KodeLegacy ?? "", depo, status, gBatch, gFaktur, pasien);
    }

    /// <summary>Valid.roundUp Khanza: ke atas per Rp100 bila pembulatan harga obat aktif.</summary>
    private double Bulat(double harga) =>
        settings.PembulatanHargaObat ? Math.Ceiling(harga / 100 - Toleransi) * 100 : Math.Floor(harga + 0.5);

    private void PastikanIzin()
    {
        if (!user.HasPermission(Izin)) throw new InvalidOperationException("Hak akses Pemberian Obat diperlukan.");
    }
}

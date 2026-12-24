using System.Text.Json;
using System.Text.Json.Nodes;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Pendaftaran Mobile JKN (tabel lokal) dan Task ID antrean.</summary>
public sealed class MobileJknService(DatabaseSettings settings, BpjsClient? client = null)
{
    private readonly BpjsClient _client = client ?? new BpjsClient(settings);

    private static DateTime Awal(DateOnly t) => t.ToDateTime(TimeOnly.MinValue);

    public async Task<List<Row>> PendaftaranAsync(DateOnly dari, DateOnly sampai, string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT r.nobooking,r.no_rawat,r.norm,p.nm_pasien,r.nohp,r.nomorkartu,r.nik,r.tanggalperiksa,
                   (SELECT nm_poli_bpjs FROM maping_poli_bpjs WHERE kd_poli_bpjs=r.kodepoli LIMIT 1) AS poli,
                   (SELECT nm_dokter_bpjs FROM maping_dokter_dpjpvclaim WHERE kd_dokter_bpjs=r.kodedokter LIMIT 1) AS dokter,
                   r.jampraktek,r.jeniskunjungan,r.nomorreferensi,r.status,CAST(r.validasi AS CHAR) AS validasi
            FROM referensi_mobilejkn_bpjs r JOIN pasien p ON p.no_rkm_medis=r.norm
            WHERE r.tanggalperiksa BETWEEN @p0 AND @p1
              AND CONCAT_WS(' ',r.no_rawat,r.norm,p.nm_pasien,r.nohp,r.nomorkartu,r.nik,r.jeniskunjungan,r.nomorreferensi,r.status) LIKE @p2
            ORDER BY r.tanggalperiksa,r.nobooking
            """, Awal(dari), Awal(sampai), "%" + cari.Trim() + "%");
    }

    /// <param name="status">"Checkin", "Belum", atau "Batal". Pengiriman ke BPJS tetap dilakukan service Mobile JKN.</param>
    public async Task UbahStatusAsync(string nobooking, string status)
    {
        if (status is not ("Checkin" or "Belum" or "Batal")) throw new ArgumentException("Status tidak dikenal.", nameof(status));
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var waktu = status == "Belum" ? "'0000-00-00 00:00:00'" : "NOW()";
        if (await db.ExecAsync($"UPDATE referensi_mobilejkn_bpjs SET status=@p0,validasi={waktu} WHERE nobooking=@p1", status, nobooking) == 0)
            throw new InvalidOperationException("Pendaftaran tidak ditemukan. Tampilkan ulang datanya.");
        await db.ExecAsync("DELETE FROM referensi_mobilejkn_bpjs_batal WHERE nobooking=@p0", nobooking);
        if (status == "Batal")
            await db.ExecAsync("""
                INSERT INTO referensi_mobilejkn_bpjs_batal (no_rkm_medis,no_rawat_batal,nomorreferensi,tanggalbatal,keterangan,statuskirim,nobooking)
                SELECT norm,no_rawat,nomorreferensi,NOW(),'Dibatalkan Oleh Admin','Belum',nobooking FROM referensi_mobilejkn_bpjs WHERE nobooking=@p0
                """, nobooking);
        await db.CommitAsync();
    }

    public async Task<List<Row>> PembatalanAsync(DateOnly dari, DateOnly sampai, string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT b.nobooking,b.no_rkm_medis,p.nm_pasien,b.no_rawat_batal,b.nomorreferensi,b.tanggalbatal,b.keterangan,b.statuskirim
            FROM referensi_mobilejkn_bpjs_batal b JOIN pasien p ON p.no_rkm_medis=b.no_rkm_medis
            WHERE b.tanggalbatal>=@p0 AND b.tanggalbatal<@p1
              AND CONCAT_WS(' ',b.no_rkm_medis,p.nm_pasien,b.no_rawat_batal,b.nomorreferensi,b.keterangan) LIKE @p2
            ORDER BY b.tanggalbatal
            """, Awal(dari), Awal(sampai.AddDays(1)), "%" + cari.Trim() + "%");
    }

    public async Task HapusPembatalanAsync(string nobooking)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("DELETE FROM referensi_mobilejkn_bpjs_batal WHERE nobooking=@p0", nobooking);
    }

    /// <summary>Task ID yang tercatat di BPJS untuk tiap kunjungan (onsite) atau booking (Mobile JKN). Hanya membaca.</summary>
    public async Task<List<Row>> TaskIdAsync(DateOnly dari, DateOnly sampai, bool jkn, string cari, IProgress<string>? kemajuan = null)
    {
        _ = KredensialBpjs.Baca(settings, LayananBpjs.MobileJkn);
        await using var db = await Db.OpenAsync(settings);
        var sumber = jkn
            ? """
              SELECT r.nobooking AS kode,r.norm AS no_rkm_medis,p.nm_pasien,r.nohp AS no_tlp,r.nomorkartu AS no_peserta,r.nik AS no_ktp,
                     r.tanggalperiksa AS tanggal,r.kodepoli AS poli,r.kodedokter AS dokter
              FROM referensi_mobilejkn_bpjs r JOIN pasien p ON p.no_rkm_medis=r.norm
              WHERE r.tanggalperiksa BETWEEN @p0 AND @p1
                AND CONCAT_WS(' ',r.nobooking,r.norm,p.nm_pasien,r.nomorkartu,r.nik) LIKE @p2 ORDER BY r.tanggalperiksa,r.nobooking
              """
            : """
              SELECT r.no_rawat AS kode,r.no_rkm_medis,p.nm_pasien,p.no_tlp,p.no_peserta,p.no_ktp,r.tgl_registrasi AS tanggal,
                     l.nm_poli AS poli,d.nm_dokter AS dokter
              FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
              JOIN poliklinik l ON l.kd_poli=r.kd_poli JOIN dokter d ON d.kd_dokter=r.kd_dokter
              WHERE r.tgl_registrasi BETWEEN @p0 AND @p1
                AND CONCAT_WS(' ',r.no_rawat,r.no_rkm_medis,p.nm_pasien,p.no_peserta,p.no_ktp,l.nm_poli,d.nm_dokter) LIKE @p2
              ORDER BY r.tgl_registrasi,r.no_rawat
              """;
        var daftar = await db.QueryAsync(sumber, Awal(dari), Awal(sampai), "%" + cari.Trim() + "%");
        // Satu panggilan per kunjungan, jadi rentang besar dibatasi.
        if (daftar.Count > 500) throw new InvalidOperationException($"{daftar.Count} kunjungan terlalu banyak. Persempit tanggal atau kata kunci (maksimal 500).");

        var hasil = new List<Row>();
        var n = 0;
        foreach (var r in daftar)
        {
            kemajuan?.Report($"Mengambil task ID {++n} dari {daftar.Count}...");
            JsonElement isi;
            try
            {
                isi = await _client.KirimAsync(HttpMethod.Post, LayananBpjs.MobileJkn, "/antrean/getlisttask", new JsonObject { ["kodebooking"] = r.S("kode") });
            }
            // Penolakan berarti booking ini tidak punya task di BPJS.
            catch (BpjsException) { continue; }
            catch (HasilTidakPastiException ex) { throw new InvalidOperationException(ex.Message); }
            if (isi.ValueKind != JsonValueKind.Array) continue;
            foreach (var t in isi.EnumerateArray())
                hasil.Add(new Row(new()
                {
                    ["kode"] = r.S("kode"), ["no_rkm_medis"] = r.S("no_rkm_medis"), ["nm_pasien"] = r.S("nm_pasien"), ["no_tlp"] = r.S("no_tlp"),
                    ["no_peserta"] = r.S("no_peserta"), ["no_ktp"] = r.S("no_ktp"), ["tanggal"] = r["tanggal"], ["poli"] = r.S("poli"),
                    ["dokter"] = r.S("dokter"), ["wakturs"] = t.Isi("wakturs").Teks(), ["waktu"] = t.Isi("waktu").Teks(),
                    ["taskname"] = t.Isi("taskname").Teks(), ["taskid"] = t.Isi("taskid").Teks(),
                }));
        }
        return hasil;
    }
}

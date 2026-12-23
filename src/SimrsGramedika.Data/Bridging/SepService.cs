using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <param name="Internal">Nomor sudah ada di bridging_sep sehingga dicatat sebagai SEP internal.</param>
public sealed record SepTerbit(string NoSep, bool Internal, string Catatan);

public sealed record SepPulang(string Status, DateTime Pulang, string NoSuratKematian, DateOnly? TanggalKematian, string NoLpManual);

/// <summary>
/// Terbit, ubah, hapus dan tanggal pulang SEP (BPJSDataSEP Khanza). Penyimpanan lokal dicoba lebih dulu supaya BPJS tidak
/// berubah bila database rumah sakit menolak datanya, dan hasil yang tidak pasti diperiksa ke histori sebelum dikirim ulang.
/// </summary>
public sealed class SepService(DatabaseSettings settings, string kodePetugas, BpjsClient? client = null)
{
    public const string Izin = "bpjs_sep";
    public const string IzinUbahHapus = "hapus_edit_sep_bpjs";

    private static readonly ConcurrentDictionary<string, byte> TidakPasti = new();

    private readonly BpjsClient _client = client ?? new BpjsClient(settings);

    // BPJS menerima paling banyak 9 huruf kode petugas.
    private readonly string _petugas = kodePetugas.Replace(" ", "") is { Length: >= 9 } p ? p[..9] : kodePetugas;

    public async Task<SepData> MuatKunjunganAsync(string noRawat, bool ranap)
    {
        Row r;
        await using (var db = await Db.OpenAsync(settings))
        {
            r = await db.FirstAsync("""
                SELECT rp.no_rawat,rp.no_rkm_medis,p.no_peserta,p.no_ktp,p.no_tlp,mp.kd_poli_bpjs,mp.nm_poli_bpjs,md.kd_dokter_bpjs,md.nm_dokter_bpjs,
                       (SELECT kode_ppk FROM setting ORDER BY (aktifkan='Yes') DESC,nama_instansi LIMIT 1) AS kode_ppk,
                       (SELECT nama_instansi FROM setting ORDER BY (aktifkan='Yes') DESC,nama_instansi LIMIT 1) AS nama_ppk
                FROM reg_periksa rp JOIN pasien p ON p.no_rkm_medis=rp.no_rkm_medis
                LEFT JOIN maping_poli_bpjs mp ON mp.kd_poli_rs=rp.kd_poli
                LEFT JOIN maping_dokter_dpjpvclaim md ON md.kd_dokter=rp.kd_dokter
                WHERE rp.no_rawat=@p0
                """, noRawat.Trim()) ?? throw new InvalidOperationException("Nomor rawat tidak ditemukan.");
        }
        var kartu = r.S("no_peserta").Trim();
        if (kartu.Length == 0) throw new InvalidOperationException("Pasien tidak mempunyai kepesertaan BPJS.");

        var hari = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var p = (await _client.GetAsync(LayananBpjs.VClaim, $"/Peserta/nokartu/{Uri.EscapeDataString(kartu)}/tglSEP/{hari}")).Isi("peserta");
        string T(string jalur) => p.Jalur(jalur).Teks().Trim() is var v && v == "null" ? "" : v;
        if (T("nama").Length == 0) throw new InvalidOperationException("Data peserta tidak ditemukan di BPJS.");
        if (!T("statusPeserta.keterangan").StartsWith("AKTIF", StringComparison.Ordinal))
            throw new InvalidOperationException($"Status kepesertaan tidak aktif ({T("statusPeserta.keterangan")}).");
        static string Atau(string utama, string cadangan) => utama.Length > 0 ? utama : cadangan;
        return new()
        {
            NoRawat = r.S("no_rawat"), NoRm = r.S("no_rkm_medis"), Nama = T("nama"), NoKartu = kartu,
            Nik = Atau(T("nik"), r.S("no_ktp")), TanggalLahir = T("tglLahir"), JenisKelamin = T("sex"),
            Peserta = T("jenisPeserta.keterangan"), Status = T("statusPeserta.keterangan"), Prb = T("informasi.prolanisPRB"),
            KodePpkRujukan = T("provUmum.kdProvider"), NamaPpkRujukan = T("provUmum.nmProvider"),
            KodePpk = r.S("kode_ppk"), NamaPpk = r.S("nama_ppk"), Jenis = ranap ? "1" : "2",
            Kelas = T("hakKelas.kode") is "1" or "2" or "3" ? T("hakKelas.kode") : "3", NoTelp = Atau(T("mr.noTelepon"), r.S("no_tlp")),
            // Dari kamar inap Khanza tidak mengisi poli dan DPJP; petugas memilihnya.
            KodePoli = ranap ? "" : r.S("kd_poli_bpjs"), NamaPoli = ranap ? "" : r.S("nm_poli_bpjs"),
            KodeDpjp = ranap ? "" : r.S("kd_dokter_bpjs"), NamaDpjp = ranap ? "" : r.S("nm_dokter_bpjs"),
        };
    }

    public async Task<SepTerbit> TerbitAsync(SepData d)
    {
        d.Periksa(terbit: true);
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        SepTerbit? hasil = null;
        await using var db = await Db.OpenAsync(settings);
        // Dua komputer yang menekan Simpan untuk pasien yang sama diproses bergantian.
        await db.WithNamedLockAsync($"simrs.sep.{db.Conn.Database}.{d.NoKartu}", "SEP pasien ini sedang diproses di komputer lain.",
            async () => hasil = await TerbitTerkunciAsync(db, d));
        return hasil!;
    }

    private async Task<SepTerbit> TerbitTerkunciAsync(Db db, SepData d)
    {
        var reg = await db.FirstAsync("SELECT no_rkm_medis,kd_poli,kd_dokter,no_reg FROM reg_periksa WHERE no_rawat=@p0", d.NoRawat)
            ?? throw new InvalidOperationException("Nomor rawat tidak ditemukan.");
        if (reg.S("no_rkm_medis") != d.NoRm) throw new InvalidOperationException("No. RM tidak sesuai dengan nomor rawat. Muat ulang pasien.");
        if (!d.RawatInap) await PeriksaGandaAsync(db, d);

        await db.BeginAsync();
        try { await SisipAsync(db, "bridging_sep", d.KolomBaru("UJI" + Guid.NewGuid().ToString("N"), _petugas)); }
        catch (MySqlException ex) { throw new InvalidOperationException($"Data SEP belum bisa disimpan, jadi belum dikirim ke BPJS. {ex.Message}"); }
        finally { await db.DisposeTxAsync(); }

        var kunci = $"{db.Conn.Database}|{d.NoKartu}|{d.TanggalSep:yyyyMMdd}|{d.Jenis}|{d.KodePoli}";
        if (TidakPasti.ContainsKey(kunci))
        {
            var ada = await CariTerbitAsync(db, d);
            if (ada.Count > 0) throw new HasilTidakPastiException(PesanSudahTerbit(ada));
            TidakPasti.TryRemove(kunci, out _);
        }

        var catatan = "";
        if (!d.RawatInap && settings.KhanzaProperties.GetValueOrDefault("ADDANTRIANAPIMOBILEJKN", "").Trim() == "yes")
            catatan = await KirimAntreanAsync(db, d, reg);

        string noSep;
        try
        {
            var jawab = await _client.KirimAsync(HttpMethod.Post, LayananBpjs.VClaim, "/SEP/2.0/insert", d.IsiTerbit(_petugas));
            noSep = jawab.Jalur("sep.noSep").Teks().Trim();
            if (noSep.Length == 0) throw new HasilTidakPastiException("BPJS menerima permintaan, tetapi nomor SEP tidak terbaca.");
        }
        catch (Exception ex) when (ex is HasilTidakPastiException || ex is BpjsException { Kode: ['5', ..] })
        {
            TidakPasti[kunci] = 0;
            List<string> ada;
            try { ada = await CariTerbitAsync(db, d); }
            catch (Exception)
            {
                throw new HasilTidakPastiException($"{ex.Message} SEP mungkin sudah terbit dan histori BPJS belum bisa diperiksa. " +
                    "Tekan Simpan lagi setelah koneksi pulih; histori diperiksa lebih dulu.");
            }
            throw new HasilTidakPastiException(ada.Count > 0 ? PesanSudahTerbit(ada)
                : $"{ex.Message} SEP belum terlihat di histori BPJS. Tunggu sebentar, lalu tekan Simpan lagi; histori diperiksa ulang sebelum dikirim.");
        }

        try { return new(noSep, await SimpanAsync(db, noSep, d, bolehInternal: true), catatan); }
        catch (Exception ex)
        {
            TidakPasti[kunci] = 0;
            throw new HasilTidakPastiException($"SEP {noSep} SUDAH TERBIT di BPJS, tetapi gagal disimpan di SIMRS. Catat nomornya dan " +
                $"jangan terbitkan ulang. Simpan lewat klik kanan No.Kartu, Ambil SEP di VClaim. ({ex.Message})");
        }
    }

    private static string PesanSudahTerbit(List<string> nomor) =>
        $"SEP sudah ada di BPJS tetapi belum tersimpan di SIMRS: {string.Join(", ", nomor)}. Jangan terbitkan ulang. " +
        "Simpan lewat klik kanan No.Kartu, Ambil SEP di VClaim.";

    private static async Task PeriksaGandaAsync(Db db, SepData d)
    {
        const string sql = "SELECT COUNT(*) FROM bridging_sep WHERE no_kartu=@p0 AND jnspelayanan='2' AND tglsep=@p1 AND ";
        var tgl = d.TanggalSep.ToDateTime(TimeOnly.MinValue);
        if (d.NamaPoli.Contains("darurat", StringComparison.OrdinalIgnoreCase))
        {
            if (await db.CountAsync(sql + "nmpolitujuan LIKE '%darurat%'", d.NoKartu, tgl) >= 3)
                throw new InvalidOperationException("Maaf, sebelumnya sudah dilakukan 3x pembuatan SEP di jenis pelayanan yang sama.");
        }
        else if (await db.CountAsync(sql + "nmpolitujuan=@p2", d.NoKartu, tgl, d.NamaPoli) >= 1)
            throw new InvalidOperationException("Maaf, sebelumnya sudah dilakukan pembuatan SEP di jenis pelayanan yang sama.");
    }

    /// <summary>SEP pasien ini di histori BPJS untuk tanggal, jenis pelayanan dan poli yang sama, yang belum tercatat di database lokal.</summary>
    private async Task<List<string>> CariTerbitAsync(Db db, SepData d)
    {
        var tgl = d.TanggalSep.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        JsonElement daftar;
        try
        {
            daftar = (await _client.GetAsync(LayananBpjs.VClaim,
                $"/monitoring/HistoriPelayanan/NoKartu/{Uri.EscapeDataString(d.NoKartu)}/tglMulai/{tgl}/tglAkhir/{tgl}")).Isi("histori");
        }
        catch (BpjsException ex) when (ex.Kode == "201") { return []; }
        var hasil = new List<string>();
        if (daftar.ValueKind != JsonValueKind.Array) return hasil;
        foreach (var h in daftar.EnumerateArray())
        {
            string nomor = h.Isi("noSep").Teks().Trim(), poli = h.Isi("poli").Teks().Trim();
            // Delapan huruf pertama nomor SEP adalah kode PPK penerbit.
            if (nomor.Length == 0 || h.Isi("tglSep").Teks() != tgl || h.Isi("jnsPelayanan").Teks() != d.Jenis ||
                !nomor.StartsWith(d.KodePpk, StringComparison.OrdinalIgnoreCase)) continue;
            if (!d.RawatInap && poli.Length > 0 && !poli.Equals(d.NamaPoli, StringComparison.OrdinalIgnoreCase) &&
                !poli.Equals(d.KodePoli, StringComparison.OrdinalIgnoreCase)) continue;
            if (await db.CountAsync("SELECT COUNT(*) FROM bridging_sep WHERE no_sep=@p0", nomor) == 0) hasil.Add(nomor);
        }
        return hasil;
    }

    private static Task<int> SisipAsync(Db db, string tabel, (string Kolom, object? Nilai)[] isi) =>
        db.ExecAsync($"INSERT INTO {tabel} ({string.Join(',', isi.Select(k => k.Kolom))}) VALUES ({string.Join(',', isi.Select((_, i) => "@p" + i))})",
            isi.Select(k => k.Nilai).ToArray());

    /// <returns>true bila dicatat sebagai SEP internal.</returns>
    private async Task<bool> SimpanAsync(Db db, string noSep, SepData d, bool bolehInternal)
    {
        var kolom = d.KolomBaru(noSep, _petugas);
        var dalam = false;
        await db.BeginAsync();
        try
        {
            try { await SisipAsync(db, "bridging_sep", kolom); }
            catch (MySqlException ex) when (ex.Number == 1062)
            {
                if (!bolehInternal) throw new InvalidOperationException($"SEP {noSep} sudah tersimpan di SIMRS.");
                await SisipAsync(db, "bridging_sep_internal", kolom);
                dalam = true;
            }
            var awal = $"BR/{d.TanggalSep:yyyy'/'MM'/'dd}/";
            var balasan = await db.AutoNomorAsync("""
                SELECT IFNULL(MAX(CONVERT(RIGHT(m.no_rawat,4),SIGNED)),0) FROM reg_periksa r
                JOIN rujuk_masuk m ON m.no_rawat=r.no_rawat WHERE r.tgl_registrasi=@p0
                """, awal, 4, d.TanggalSep.ToDateTime(TimeOnly.MinValue));
            // Rujukan masuk yang sudah dicatat petugas dibiarkan.
            await db.ExecAsync("""
                INSERT IGNORE INTO rujuk_masuk (no_rawat,perujuk,alamat,no_rujuk,jm_perujuk,dokter_perujuk,kd_penyakit,kategori_rujuk,keterangan,no_balasan)
                VALUES (@p0,LEFT(@p1,60),'-',@p2,0,LEFT(@p1,50),@p3,'-','-',@p4)
                """, d.NoRawat, d.NamaPpkRujukan, d.NoRujukan, d.KodeDiagnosa, balasan);
            if (d.Prb.Length > 0) await db.ExecAsync("INSERT IGNORE INTO bpjs_prb (no_sep,prb) VALUES (@p0,LEFT(@p1,50))", noSep, d.Prb);
            await db.CommitAsync();
            return dalam;
        }
        catch
        {
            await db.DisposeTxAsync();
            throw;
        }
    }

    public async Task UbahAsync(string noSep, SepData d)
    {
        d.Periksa(terbit: false);
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        var lama = await db.FirstAsync("SELECT no_rawat,no_kartu FROM bridging_sep WHERE no_sep=@p0 FOR UPDATE", noSep)
            ?? throw new InvalidOperationException("SEP tidak ditemukan. Tampilkan ulang datanya.");
        if (lama.S("no_kartu") != d.NoKartu) throw new InvalidOperationException("No. Kartu tidak sesuai dengan SEP yang dipilih.");
        var kolom = d.KolomUbah(_petugas);
        await db.ExecAsync($"UPDATE bridging_sep SET {string.Join(',', kolom.Select((k, i) => $"{k.Kolom}=@p{i}"))} WHERE no_sep=@p{kolom.Length}",
            [.. kolom.Select(k => k.Nilai), noSep]);
        await db.ExecAsync("UPDATE IGNORE rujuk_masuk SET no_rawat=@p0,perujuk=LEFT(@p1,60),no_rujuk=@p2 WHERE no_rawat=@p3",
            d.NoRawat, d.NamaPpkRujukan, d.NoRujukan, lama.S("no_rawat"));
        await KirimLaluCommitAsync(db, HttpMethod.Put, "/SEP/2.0/update", d.IsiUbah(noSep, _petugas), noSep, "ubah");
    }

    public async Task HapusAsync(string noSep)
    {
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.ExecAsync("DELETE FROM bridging_sep WHERE no_sep=@p0", noSep) == 0)
            throw new InvalidOperationException("SEP tidak ditemukan. Tampilkan ulang datanya.");
        await KirimLaluCommitAsync(db, HttpMethod.Delete, "/SEP/2.0/delete",
            SepData.Bungkus(new() { ["noSep"] = noSep, ["user"] = _petugas }), noSep, "hapus");
    }

    public async Task HapusInternalAsync(string noSep, string noSurat, string tanggalRujukan, string kodePoli)
    {
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.ExecAsync("DELETE FROM bridging_sep_internal WHERE no_sep=@p0 AND noskdp=@p1 AND tglrujukan=@p2 AND kdpolitujuan=@p3",
                noSep, noSurat, tanggalRujukan, kodePoli) == 0)
            throw new InvalidOperationException("SEP internal tidak ditemukan. Tampilkan ulang datanya.");
        await KirimLaluCommitAsync(db, HttpMethod.Delete, "/SEP/Internal/delete", SepData.Bungkus(new()
        {
            ["noSep"] = noSep, ["noSurat"] = noSurat, ["tglRujukanInternal"] = tanggalRujukan, ["kdPoliTuj"] = kodePoli, ["user"] = _petugas,
        }), noSep, "hapus");
    }

    public async Task PulangAsync(string noSep, SepPulang p)
    {
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.CountAsync("SELECT COUNT(*) FROM bridging_sep WHERE no_sep=@p0", noSep) == 0)
            throw new InvalidOperationException("SEP tidak ditemukan. Tampilkan ulang datanya.");
        await db.ExecAsync("UPDATE bridging_sep SET tglpulang=@p0 WHERE no_sep=@p1", p.Pulang, noSep);
        var meninggal = p.Status == "4";
        await KirimLaluCommitAsync(db, HttpMethod.Put, "/SEP/2.0/updtglplg", SepData.Bungkus(new()
        {
            ["noSep"] = noSep, ["statusPulang"] = p.Status, ["noSuratMeninggal"] = meninggal ? p.NoSuratKematian : "",
            ["tglMeninggal"] = meninggal ? p.TanggalKematian?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "" : "",
            ["tglPulang"] = p.Pulang.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["noLPManual"] = p.NoLpManual, ["user"] = _petugas,
        }), noSep, "ubah");
    }

    /// <summary>Perubahan lokal sudah dijalankan di transaksi; baru disahkan setelah BPJS menerima.</summary>
    private async Task KirimLaluCommitAsync(Db db, HttpMethod cara, string jalur, JsonObject isi, string noSep, string kerja)
    {
        try { await _client.KirimAsync(cara, LayananBpjs.VClaim, jalur, isi); }
        catch (HasilTidakPastiException ex)
        {
            throw new HasilTidakPastiException($"{ex.Message} SEP {noSep} mungkin sudah ter{kerja} di BPJS, sedangkan data SIMRS belum berubah. " +
                "Periksa lewat Detail SEP Peserta sebelum mengulang.");
        }
        try { await db.CommitAsync(); }
        catch (Exception ex)
        {
            throw new HasilTidakPastiException($"SEP {noSep} sudah ter{kerja} di BPJS, tetapi data SIMRS gagal diperbarui. ({ex.Message})");
        }
    }

    /// <param name="finger">true untuk SEP finger, false untuk SEP backdate.</param>
    public Task PengajuanAsync(SepData d, bool finger, bool aproval)
    {
        if (d.NoKartu.Length == 0) throw new InvalidOperationException("Nomor Kartu tidak boleh kosong.");
        return _client.KirimAsync(HttpMethod.Post, LayananBpjs.VClaim, aproval ? "/Sep/aprovalSEP" : "/Sep/pengajuanSEP", SepData.Bungkus(new()
        {
            ["noKartu"] = d.NoKartu, ["tglSep"] = d.TanggalSep.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["jnsPelayanan"] = d.Jenis, ["jnsPengajuan"] = finger ? "2" : "1", ["keterangan"] = d.Catatan, ["user"] = _petugas,
        }));
    }

    public async Task<string> StatusFingerAsync(string noKartu, DateOnly tanggal)
    {
        if (noKartu.Length == 0) throw new InvalidOperationException("Nomor Kartu tidak boleh kosong.");
        return (await _client.GetAsync(LayananBpjs.VClaim,
            $"/SEP/FingerPrint/Peserta/{Uri.EscapeDataString(noKartu)}/TglPelayanan/{tanggal:yyyy-MM-dd}")).Isi("status").Teks();
    }

    /// <summary>Ambil SEP di VClaim: mengisi form dari SEP yang sudah terbit tetapi belum tercatat di SIMRS.</summary>
    public async Task<SepData> AmbilAsync(string noSep, SepData d)
    {
        if (d.NoRawat.Length == 0 || d.NoKartu.Length == 0) throw new InvalidOperationException("Pasien tidak boleh kosong.");
        if (string.IsNullOrWhiteSpace(noSep)) throw new InvalidOperationException("No. SEP tidak boleh kosong.");
        var s = await _client.GetAsync(LayananBpjs.VClaim, "/SEP/" + Uri.EscapeDataString(noSep.Trim()));
        string T(string jalur) => s.Jalur(jalur).Teks().Trim() is var v && v == "null" ? "" : v;
        if (T("peserta.noKartu") != d.NoKartu)
            throw new InvalidOperationException("SEP itu milik peserta lain atau tidak memuat nomor kartu. Periksa nomornya.");
        await using var db = await Db.OpenAsync(settings);
        var diagnosa = T("diagnosa");
        var kelas = T("kelasRawat");
        var laka = T("kdStatusKecelakaan");
        var ranap = T("jnsPelayanan").Contains("inap", StringComparison.OrdinalIgnoreCase);
        return d with
        {
            Jenis = ranap ? "1" : "2", Kelas = kelas is "1" or "2" or "3" ? kelas : d.Kelas,
            KodeDiagnosa = await db.StrAsync("SELECT kd_penyakit FROM penyakit WHERE nm_penyakit=@p0 LIMIT 1", diagnosa), NamaDiagnosa = diagnosa,
            NoRujukan = T("noRujukan"), NamaPoli = T("poli"),
            KodePoli = await db.StrAsync("SELECT kd_poli_bpjs FROM maping_poli_bpjs WHERE nm_poli_bpjs=@p0 LIMIT 1", T("poli")),
            Eksekutif = T("poliEksekutif") == "1", Catatan = T("catatan"),
            LakaLantas = laka is "1" or "2" or "3" ? laka : "0",
            KodePropinsi = T("lokasiKejadian.kdProp"), KodeKabupaten = T("lokasiKejadian.kdKab"), KodeKecamatan = T("lokasiKejadian.kdKec"),
            KeteranganKkl = T("lokasiKejadian.ketKejadian"),
            TanggalKkl = Tanggal(T("lokasiKejadian.tglKejadian")) ?? d.TanggalKkl,
            KodeDpjpLayan = T("dpjp.kdDPJP") is "0" ? "" : T("dpjp.kdDPJP"), NamaDpjpLayan = T("dpjp.nmDPJP"),
            Peserta = T("peserta.jnsPeserta"), KodeDpjp = T("kontrol.kdDokter"), NamaDpjp = T("kontrol.nmDokter"), NoSkdp = T("kontrol.noSurat"),
            TanggalSep = Tanggal(T("tglSep")) ?? throw new InvalidDataException("Tanggal SEP dari BPJS tidak terbaca."),
        };
    }

    public async Task SimpanAmbilAsync(string noSep, SepData d)
    {
        await using var db = await Db.OpenAsync(settings);
        await SimpanAsync(db, noSep.Trim(), d, bolehInternal: false);
    }

    private static DateOnly? Tanggal(string v) =>
        DateOnly.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;

    /// <summary>Isi bridging_sep atau bridging_sep_internal menurut tanggal SEP.</summary>
    /// <param name="jenis">"1", "2", atau kosong untuk semua.</param>
    /// <param name="rujukSama">true: tanggal SEP dan rujukan sama; false: berbeda; null: semua.</param>
    public async Task<List<Row>> DaftarAsync(bool dalam, DateOnly dari, DateOnly sampai, string cari, string jenis = "", bool? rujukSama = null)
    {
        var saring = (jenis is "1" or "2" ? $" AND jnspelayanan='{jenis}'" : "") +
            (rujukSama switch { true => " AND tglsep=tglrujukan", false => " AND tglsep<>tglrujukan", _ => "" });
        cari = cari.Trim();
        if (cari.Length > 0)
            saring += " AND CONCAT_WS('\\n',no_sep,nomr,nama_pasien,nmppkrujukan,diagawal,nmdiagnosaawal,no_rawat,no_kartu,nmprop,nmkab,nmkec,nmdpdjp,asal_rujukan,notelep,nmpolitujuan) LIKE @p2";
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT *,IF(jnspelayanan='1','1. Ranap','2. Ralan') AS jenis,CONCAT(klsrawat,'. Kelas ',klsrawat) AS kelas
            FROM {(dalam ? "bridging_sep_internal" : "bridging_sep")} WHERE tglsep BETWEEN @p0 AND @p1{saring} ORDER BY tglsep,no_sep
            """, dari.ToDateTime(TimeOnly.MinValue), sampai.ToDateTime(TimeOnly.MinValue), "%" + cari + "%");
    }

    public static SepData DariBaris(Row r)
    {
        DateOnly T(string k) => r.Dt(k) is { Year: > 1 } t ? DateOnly.FromDateTime(t) : DateOnly.FromDateTime(DateTime.Today);
        bool Ya(string k) => r.S(k).StartsWith('1');
        return new()
        {
            NoRawat = r.S("no_rawat"), NoRm = r.S("nomr"), Nama = r.S("nama_pasien"), NoKartu = r.S("no_kartu"),
            TanggalLahir = r.Dt("tanggal_lahir") is { Year: > 1 } l ? l.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "",
            JenisKelamin = r.S("jkel"), Peserta = r.S("peserta"), TanggalSep = T("tglsep"), TanggalRujukan = T("tglrujukan"),
            NoRujukan = r.S("no_rujukan"), KodePpkRujukan = r.S("kdppkrujukan"), NamaPpkRujukan = r.S("nmppkrujukan"),
            KodePpk = r.S("kdppkpelayanan"), NamaPpk = r.S("nmppkpelayanan"), Jenis = r.S("jnspelayanan"), Catatan = r.S("catatan"),
            KodeDiagnosa = r.S("diagawal"), NamaDiagnosa = r.S("nmdiagnosaawal"), KodePoli = r.S("kdpolitujuan"), NamaPoli = r.S("nmpolitujuan"),
            Kelas = r.S("klsrawat"), NaikKelas = r.S("klsnaik"), Pembiayaan = r.S("pembiayaan"), PenanggungJawab = r.S("pjnaikkelas"),
            AsalRujukan = r.S("asal_rujukan").StartsWith('2') ? "2" : "1", Eksekutif = Ya("eksekutif"), Cob = Ya("cob"), Katarak = Ya("katarak"),
            NoTelp = r.S("notelep"), LakaLantas = r.S("lakalantas"), TanggalKkl = T("tglkkl"), KeteranganKkl = r.S("keterangankkl"),
            Suplesi = Ya("suplesi"), NoSepSuplesi = r.S("no_sep_suplesi"), KodePropinsi = r.S("kdprop"), NamaPropinsi = r.S("nmprop"),
            KodeKabupaten = r.S("kdkab"), NamaKabupaten = r.S("nmkab"), KodeKecamatan = r.S("kdkec"), NamaKecamatan = r.S("nmkec"),
            NoSkdp = r.S("noskdp"), KodeDpjp = r.S("kddpjp"), NamaDpjp = r.S("nmdpdjp"), TujuanKunjungan = r.S("tujuankunjungan"),
            FlagProsedur = r.S("flagprosedur"), Penunjang = r.S("penunjang"), Asesmen = r.S("asesmenpelayanan"),
            KodeDpjpLayan = r.S("kddpjplayanan"), NamaDpjpLayan = r.S("nmdpjplayanan"),
        };
    }

    /// <summary>Surat kontrol (rawat jalan) atau SPRI milik peserta, terbaru lebih dulu.</summary>
    public async Task<List<Row>> SuratAsync(string noKartu, bool spri)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync(spri
            ? "SELECT no_surat,tgl_rencana,nm_dokter_bpjs,nm_poli_bpjs FROM bridging_surat_pri_bpjs WHERE no_kartu=@p0 ORDER BY tgl_rencana DESC LIMIT 100"
            : """
              SELECT k.no_surat,k.tgl_rencana,k.nm_dokter_bpjs,k.nm_poli_bpjs FROM bridging_surat_kontrol_bpjs k
              JOIN bridging_sep s ON s.no_sep=k.no_sep WHERE s.no_kartu=@p0 ORDER BY k.tgl_rencana DESC LIMIT 100
              """, noKartu);
    }

    public async Task<(string Prb, byte[]? Logo)> BahanCetakAsync(string noSep)
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.StrAsync("SELECT prb FROM bpjs_prb WHERE no_sep=@p0", noSep), await db.ScalarAsync("SELECT bpjs FROM gambar LIMIT 1") as byte[]);
    }

    /// <summary>Antrean onsite Mobile JKN sebelum SEP rawat jalan, hanya bila ADDANTRIANAPIMOBILEJKN=yes di database.xml.</summary>
    /// <returns>Catatan untuk petugas bila BPJS menolak antreannya tetapi SEP tetap boleh terbit, seperti Khanza.</returns>
    private async Task<string> KirimAntreanAsync(Db db, SepData d, Row reg)
    {
        if (d.NoRujukan.Length == 0 && d.NoSkdp.Length == 0) return "";
        if (await db.CountAsync("SELECT COUNT(*) FROM referensi_mobilejkn_bpjs WHERE no_rawat=@p0", d.NoRawat) > 0) return "";
        const string gagal = "Maaf, antrian mobile JKN gagal dibuat, jadi SEP belum diterbitkan. Silakan cek jadwal dokter / Nomor Referensi.";
        _ = KredensialBpjs.Baca(settings, LayananBpjs.MobileJkn);
        string[] hari = ["AKHAD", "SENIN", "SELASA", "RABU", "KAMIS", "JUMAT", "SABTU"];
        var jadwal = await db.FirstAsync("""
            SELECT TIME_FORMAT(jam_mulai,'%H:%i') AS mulai,TIME_FORMAT(jam_selesai,'%H:%i') AS selesai,IFNULL(kuota,0) AS kuota
            FROM jadwal WHERE hari_kerja=@p0 AND kd_poli=@p1 AND kd_dokter=@p2 ORDER BY jam_mulai LIMIT 1
            """, hari[(int)d.TanggalSep.DayOfWeek], reg.S("kd_poli"), reg.S("kd_dokter"));
        if (jadwal is null || jadwal.S("selesai").Length == 0) throw new InvalidOperationException($"{gagal} Jadwal dokter tidak ditemukan.");
        if (!int.TryParse(reg.S("no_reg"), NumberStyles.None, CultureInfo.InvariantCulture, out var nomor) || !int.TryParse(d.KodeDpjp, out var dokter))
            throw new InvalidOperationException($"{gagal} Nomor registrasi atau kode DPJP bukan angka.");
        var kuota = (int)jadwal.D("kuota");
        var mulai = d.TanggalSep.ToDateTime(TimeOnly.ParseExact(jadwal.S("mulai"), "HH:mm", CultureInfo.InvariantCulture), DateTimeKind.Local);

        async Task<string?> KirimAsync(string referensi)
        {
            try
            {
                await _client.KirimAsync(HttpMethod.Post, LayananBpjs.MobileJkn, "/antrean/add", new()
                {
                    ["kodebooking"] = d.NoRawat, ["jenispasien"] = "JKN", ["nomorkartu"] = d.NoKartu, ["nik"] = d.Nik, ["nohp"] = d.NoTelp,
                    ["kodepoli"] = d.KodePoli, ["namapoli"] = d.NamaPoli, ["pasienbaru"] = 0, ["norm"] = d.NoRm,
                    ["tanggalperiksa"] = d.TanggalSep.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["kodedokter"] = dokter, ["namadokter"] = d.NamaDpjp, ["jampraktek"] = $"{jadwal.S("mulai")}-{jadwal.S("selesai")}",
                    ["jeniskunjungan"] = JenisKunjungan(d), ["nomorreferensi"] = referensi, ["nomorantrean"] = reg.S("no_reg"), ["angkaantrean"] = nomor,
                    ["estimasidilayani"] = new DateTimeOffset(mulai.AddMinutes(nomor * 5)).ToUnixTimeMilliseconds(),
                    ["sisakuotajkn"] = kuota - nomor, ["kuotajkn"] = kuota, ["sisakuotanonjkn"] = kuota - nomor, ["kuotanonjkn"] = kuota,
                    ["keterangan"] = "Peserta harap 30 menit lebih awal guna pencatatan administrasi.",
                });
                return null;
            }
            catch (BpjsException ex) { return $"{ex.Kode}|{ex.Message}"; }
            catch (InvalidOperationException ex) { throw new InvalidOperationException($"{gagal} {ex.Message}"); }
        }

        if (d.NoRujukan.Length == 0) return "";
        var tolak = await KirimAsync(d.NoRujukan);
        if (tolak is not null && tolak.StartsWith("201|", StringComparison.Ordinal) && d.NoSkdp.Length > 0)
        {
            tolak = await KirimAsync(d.NoSkdp);
            if (tolak?.StartsWith("201|", StringComparison.Ordinal) == true) throw new InvalidOperationException($"{gagal} {tolak[4..]}");
        }
        return tolak is null ? "" : $"Antrean Mobile JKN: {tolak[(tolak.IndexOf('|') + 1)..]}";
    }

    /// <summary>1 rujukan FKTP, 2 rujukan internal, 3 kontrol, 4 rujukan antar RS.</summary>
    public static int JenisKunjungan(SepData d) => (d.TujuanKunjungan, d.FlagProsedur, d.Penunjang, d.Asesmen) switch
    {
        ("0", "", "", "") => d.AsalRujukan == "1" ? 1 : d.NoSkdp.Length > 0 ? 3 : 4,
        ("2", _, _, "5") => 3,
        _ => 2,
    };
}

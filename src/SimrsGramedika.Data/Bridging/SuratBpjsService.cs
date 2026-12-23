using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Isian formPRB rencana kontrol. Kunci sama untuk JSON BPJS dan kolom bridging_surat_kontrol_bpjs.</summary>
public sealed record IsianPrb(string Kunci, string Label, bool YaTidak = false);

/// <summary>Satu surat rencana kontrol atau SPRI.</summary>
public sealed record SuratBpjs
{
    public bool Spri { get; init; }
    public string NoSurat { get; init; } = "";
    public string NoRawat { get; init; } = "";
    public string NoSep { get; init; } = "";
    public string NoKartu { get; init; } = "";
    public string NoRm { get; init; } = "";
    public string Nama { get; init; } = "";
    public string TanggalLahir { get; init; } = "";
    public string JenisKelamin { get; init; } = "";
    public string Diagnosa { get; init; } = "";
    public DateOnly TanggalSurat { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly TanggalRencana { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public string KodeDokter { get; init; } = "";
    public string NamaDokter { get; init; } = "";
    public string KodePoli { get; init; } = "";
    public string NamaPoli { get; init; } = "";
    /// <summary>Kosong, atau salah satu <see cref="SuratBpjsService.StatusPrb"/>. Hanya rencana kontrol.</summary>
    public string StatusPrb { get; init; } = "";
    public IReadOnlyDictionary<string, string> Prb { get; init; } = new Dictionary<string, string>();
}

/// <param name="Nomor">Nomor surat di BPJS yang belum tercatat di SIMRS.</param>
public sealed class SuratBelumTercatatException(string pesan, IReadOnlyList<string> nomor) : InvalidOperationException(pesan)
{
    public IReadOnlyList<string> Nomor { get; } = nomor;
}

/// <summary>Surat Kontrol VClaim (BPJSSuratKontrol) dan Surat PRI VClaim (BPJSSPRI).</summary>
public sealed class SuratBpjsService(DatabaseSettings settings, string kodePetugas, BpjsClient? client = null)
{
    public const string IzinKontrol = "bpjs_surat_kontrol", IzinSpri = "bpjs_surat_pri";

    public static readonly string[] StatusPrb =
        ["", "01. Diabetes Melitus", "02. Hipertensi", "03. Asma", "04. Penyakit Jantung", "05. PPOK", "06. Skizofrenia", "07. Stroke", "08. Epilepsi", "09. SLE"];

    public static readonly string[] YaTidak = ["", "0. Tidak", "1. Ya"];

    public static readonly IsianPrb[] IsianPrb =
    [
        new("HBA1C", "HBA1C"), new("GDP", "GDP"), new("GD2JPP", "GD2JPP"), new("eGFR", "eGFR"), new("TD_Sistolik", "TD Sistolik"),
        new("TD_Diastolik", "TD Diastolik"), new("LDL", "LDL"), new("Rata_TD_Sistolik", "Rerata TD Sistolik"),
        new("Rata_TD_Diastolik", "Rerata TD Diastolik"), new("JantungKoroner", "Jantung Koroner", true), new("Stroke", "Stroke", true),
        new("VaskularPerifer", "Vaskular Perifer", true), new("Aritmia", "Aritmia", true), new("AtrialFibrilasi", "Atrial Fibrilasi", true),
        new("NadiIstirahat", "RR Istirahat"), new("SesakNapas3Bulan", "Sesak Napas 3 Bulan", true), new("NyeriDada3Bulan", "Nyeri Dada 3 Bulan", true),
        new("SesakNapasAktivitas", "Sesak Napas Aktivitas", true), new("NyeriDadaAktivitas", "Nyeri Dada Aktivitas", true),
        new("Terkontrol", "Terkontrol", true), new("Gejala2xMinggu", "Gejala 2x Minggu", true), new("BangunMalam", "Bangun Malam", true),
        new("KeterbatasanFisik", "Keterbatasan Fisik", true), new("FungsiParu", "Fungsi Paru"), new("SkorMMRC", "Skor MMRC"),
        new("Eksaserbasi1Tahun", "Eksaserbasi 1 Tahun", true), new("MampuAktivitas", "Mampu Aktivitas", true),
        new("Epileptik6Bulan", "Epileptik 6 Bulan", true), new("EfekSampingOAB", "Efek Samping OAB", true), new("HamilMenyusui", "Hamil Menyusui", true),
        new("Remisi", "Remisi"), new("TerapiRumatan", "Terapi Rumatan", true), new("Usia", "Usia"), new("AsamUrat", "Asam Urat"),
        new("RemisiSLE", "Remisi SLE"), new("Hamil", "Hamil", true),
    ];

    private readonly BpjsClient _client = client ?? new BpjsClient(settings);

    // Sama dengan SEP: BPJS menerima paling banyak 9 huruf kode petugas.
    private readonly string _petugas = kodePetugas.Replace(" ", "") is { Length: >= 9 } p ? p[..9] : kodePetugas;

    private static string Iso(DateOnly t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Nama(bool spri) => spri ? "SPRI" : "Surat kontrol";
    private static string Tabel(bool spri) => spri ? "bridging_surat_pri_bpjs" : "bridging_surat_kontrol_bpjs";

    /// <summary>Rencana kontrol: dari No.SEP, atau SEP terbaru pada No.Rawat.</summary>
    public async Task<SuratBpjs> MuatSepAsync(string nomor)
    {
        await using var db = await Db.OpenAsync(settings);
        var r = await db.FirstAsync("""
            SELECT no_sep,no_rawat,no_kartu,nomr,nama_pasien,tanggal_lahir,jkel,diagawal,nmdiagnosaawal FROM bridging_sep
            WHERE no_sep=@p0 OR no_rawat=@p0 ORDER BY (no_sep=@p0) DESC,tglsep DESC,no_sep DESC LIMIT 1
            """, nomor.Trim()) ?? throw new InvalidOperationException("SEP tidak ditemukan. Isi No.SEP atau No.Rawat yang sudah mempunyai SEP.");
        return new()
        {
            NoSep = r.S("no_sep"), NoRawat = r.S("no_rawat"), NoKartu = r.S("no_kartu"), NoRm = r.S("nomr"), Nama = r.S("nama_pasien"),
            TanggalLahir = TanggalTeks(r, "tanggal_lahir"), JenisKelamin = r.S("jkel"), Diagnosa = $"{r.S("diagawal")} {r.S("nmdiagnosaawal")}".Trim(),
        };
    }

    /// <summary>SPRI: dari No.Rawat; No.SEP diisi bila kunjungan itu sudah mempunyai SEP.</summary>
    public async Task<SuratBpjs> MuatKunjunganAsync(string noRawat)
    {
        await using var db = await Db.OpenAsync(settings);
        var r = await db.FirstAsync("""
            SELECT rp.no_rawat,p.no_peserta,p.no_rkm_medis,p.nm_pasien,p.tgl_lahir,p.jk,
                   (SELECT no_sep FROM bridging_sep s WHERE s.no_rawat=rp.no_rawat ORDER BY tglsep DESC,no_sep DESC LIMIT 1) AS no_sep
            FROM reg_periksa rp JOIN pasien p ON p.no_rkm_medis=rp.no_rkm_medis WHERE rp.no_rawat=@p0
            """, noRawat.Trim()) ?? throw new InvalidOperationException("Nomor rawat tidak ditemukan.");
        if (r.S("no_peserta").Trim().Length == 0) throw new InvalidOperationException("Pasien tidak mempunyai kepesertaan BPJS.");
        return new()
        {
            Spri = true, NoRawat = r.S("no_rawat"), NoSep = r.S("no_sep"), NoKartu = r.S("no_peserta").Trim(), NoRm = r.S("no_rkm_medis"),
            Nama = r.S("nm_pasien"), TanggalLahir = TanggalTeks(r, "tgl_lahir"), JenisKelamin = r.S("jk"),
        };
    }

    private static string TanggalTeks(Row r, string k) => r.Dt(k) is { Year: > 1 } t ? t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

    private static void Periksa(SuratBpjs s)
    {
        if (s.NoRawat.Length == 0 || (s.Spri ? s.NoKartu : s.NoSep).Length == 0) throw new InvalidOperationException("Pasien tidak boleh kosong.");
        if (s.KodeDokter.Length == 0) throw new InvalidOperationException("Dokter tidak boleh kosong.");
        if (s.KodePoli.Length == 0) throw new InvalidOperationException("Poli tidak boleh kosong.");
        if (s.Spri && s.Diagnosa.Length == 0) throw new InvalidOperationException("Diagnosa tidak boleh kosong.");
        if (s.Spri || s.StatusPrb.Length == 0) return;
        if (!StatusPrb.Contains(s.StatusPrb)) throw new InvalidOperationException("Status PRB tidak dikenal.");
        foreach (var i in IsianPrb)
        {
            var v = s.Prb.GetValueOrDefault(i.Kunci, "").Trim();
            if (v.Length == 0) continue;
            if (i.YaTidak ? !YaTidak.Contains(v) : v.Length > 5 || !decimal.TryParse(v, NumberStyles.Number & ~NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out _))
                throw new InvalidOperationException($"{i.Label}: isi angka paling banyak 5 huruf, desimal memakai titik.");
        }
    }

    private JsonObject Isi(SuratBpjs s, string noSurat)
    {
        var isi = new JsonObject();
        if (noSurat.Length > 0) isi[s.Spri ? "noSPRI" : "noSuratKontrol"] = noSurat;
        if (!s.Spri) isi["noSEP"] = s.NoSep;
        else if (noSurat.Length == 0) isi["noKartu"] = s.NoKartu;
        isi["kodeDokter"] = s.KodeDokter;
        isi["poliKontrol"] = s.KodePoli;
        isi["tglRencanaKontrol"] = Iso(s.TanggalRencana);
        isi["user"] = _petugas;
        if (!s.Spri && s.StatusPrb.Length > 0)
        {
            var data = new JsonObject();
            foreach (var i in IsianPrb)
            {
                var v = s.Prb.GetValueOrDefault(i.Kunci, "").Trim();
                // Angka dikirim sebagai angka, pilihan Ya/Tidak sebagai 0 atau 1, yang kosong sebagai null (sama dengan Khanza).
                data[i.Kunci] = v.Length == 0 ? null : JsonValue.Create(i.YaTidak ? v[0] - '0' : decimal.Parse(v, CultureInfo.InvariantCulture));
            }
            isi["formPRB"] = new JsonObject { ["kdStatusPRB"] = s.StatusPrb[..2], ["data"] = data };
        }
        return new() { ["request"] = isi };
    }

    private static (string Kolom, object? Nilai)[] Kolom(SuratBpjs s, string noSurat)
    {
        List<(string, object?)> k =
        [
            (s.Spri ? "no_rawat" : "no_sep", s.Spri ? s.NoRawat : s.NoSep), ("tgl_surat", s.TanggalSurat.ToDateTime(TimeOnly.MinValue)), ("no_surat", noSurat),
            ("tgl_rencana", s.TanggalRencana.ToDateTime(TimeOnly.MinValue)), ("kd_dokter_bpjs", s.KodeDokter), ("nm_dokter_bpjs", s.NamaDokter),
            ("kd_poli_bpjs", s.KodePoli), ("nm_poli_bpjs", s.NamaPoli),
        ];
        if (s.Spri) k.AddRange([("no_kartu", s.NoKartu), ("diagnosa", s.Diagnosa), ("no_sep", s.NoSep)]);
        else
        {
            k.Add(("status_prb", s.StatusPrb));
            k.AddRange(IsianPrb.Select(i => (i.Kunci, (object?)(s.StatusPrb.Length == 0 ? "" : s.Prb.GetValueOrDefault(i.Kunci, "").Trim()))));
        }
        return [.. k];
    }

    private static Task<int> SisipAsync(Db db, SuratBpjs s, string noSurat)
    {
        var k = Kolom(s, noSurat);
        return db.ExecAsync($"INSERT INTO {Tabel(s.Spri)} ({string.Join(',', k.Select(x => x.Kolom))}) VALUES ({string.Join(',', k.Select((_, i) => "@p" + i))})",
            k.Select(x => x.Nilai).ToArray());
    }

    /// <returns>Nomor surat dari BPJS dan catatan untuk petugas.</returns>
    public async Task<(string NoSurat, string Catatan)> SimpanAsync(SuratBpjs s)
    {
        Periksa(s);
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        var nomor = "";
        await using var db = await Db.OpenAsync(settings);
        await db.WithNamedLockAsync($"simrs.surat.{db.Conn.Database}.{s.NoKartu}", "Surat pasien ini sedang diproses di komputer lain.", async () =>
        {
            // Dicoba simpan lalu dibatalkan, supaya BPJS tidak dihubungi bila database rumah sakit menolak datanya.
            await db.BeginAsync();
            try { await SisipAsync(db, s, "UJI" + Guid.NewGuid().ToString("N")); }
            catch (MySqlException ex) { throw new InvalidOperationException($"Data belum bisa disimpan, jadi belum dikirim ke BPJS. {ex.Message}"); }
            finally { await db.DisposeTxAsync(); }

            try
            {
                var jawab = await _client.KirimAsync(HttpMethod.Post, LayananBpjs.VClaim,
                    s.Spri ? "/RencanaKontrol/InsertSPRI" : s.StatusPrb.Length > 0 ? "/RencanaKontrol/v2/Insert" : "/RencanaKontrol/insert", Isi(s, ""));
                nomor = jawab.Isi(s.Spri ? "noSPRI" : "noSuratKontrol").Teks().Trim();
                if (nomor.Length == 0) throw new HasilTidakPastiException("BPJS menerima permintaan, tetapi nomor surat tidak terbaca.");
            }
            catch (Exception ex) when (ex is HasilTidakPastiException || ex is BpjsException { Kode: ['5', ..] })
            {
                var ada = await CariDiBpjsAsync(db, s);
                if (ada is { Count: > 0 })
                    throw new SuratBelumTercatatException($"{ex.Message} Di BPJS sudah ada surat yang belum tercatat di SIMRS: {string.Join(", ", ada)}.", ada);
                throw new HasilTidakPastiException($"{ex.Message} {Nama(s.Spri)} mungkin sudah terbit. " +
                    "Periksa rencana kontrol pasien di BPJS sebelum menekan Simpan lagi.");
            }

            try { await CatatAsync(db, s, nomor); }
            catch (Exception ex)
            {
                throw new SuratBelumTercatatException(
                    $"{Nama(s.Spri)} {nomor} SUDAH TERBIT di BPJS, tetapi gagal disimpan di SIMRS. Catat nomornya dan jangan terbitkan ulang. ({ex.Message})", [nomor]);
            }
        });
        return (nomor, await BookingAsync(s));
    }

    private static async Task CatatAsync(Db db, SuratBpjs s, string noSurat) => await SisipAsync(db, s, noSurat);

    /// <summary>Mencatat surat yang sudah terbit di BPJS tetapi belum tersimpan, memakai isian yang sama.</summary>
    public async Task CatatAsync(SuratBpjs s, string noSurat)
    {
        Periksa(s);
        await using var db = await Db.OpenAsync(settings);
        await CatatAsync(db, s, noSurat);
    }

    /// <returns>null bila BPJS belum bisa diperiksa.</returns>
    private async Task<List<string>?> CariDiBpjsAsync(Db db, SuratBpjs s)
    {
        try
        {
            var daftar = (await _client.GetAsync(LayananBpjs.VClaim,
                $"/RencanaKontrol/ListRencanaKontrol/Bulan/{s.TanggalRencana:MM}/Tahun/{s.TanggalRencana:yyyy}/Nokartu/{Uri.EscapeDataString(s.NoKartu)}/filter/2")).Isi("list");
            var hasil = new List<string>();
            if (daftar.ValueKind != JsonValueKind.Array) return hasil;
            foreach (var h in daftar.EnumerateArray())
            {
                var nomor = h.Isi("noSuratKontrol").Teks().Trim();
                // jnsKontrol 1 adalah SPRI, 2 rencana kontrol.
                if (nomor.Length == 0 || h.Isi("tglRencanaKontrol").Teks() != Iso(s.TanggalRencana) || h.Isi("jnsKontrol").Teks() != (s.Spri ? "1" : "2")) continue;
                if (await db.CountAsync($"SELECT COUNT(*) FROM {Tabel(s.Spri)} WHERE no_surat=@p0", nomor) == 0) hasil.Add(nomor);
            }
            return hasil;
        }
        catch (Exception ex) when (ex is BpjsException or InvalidOperationException or InvalidDataException) { return null; }
    }

    public async Task UbahAsync(SuratBpjs s)
    {
        Periksa(s);
        if (s.NoSurat.Length == 0) throw new InvalidOperationException("Silakan pilih dulu data yang mau diganti.");
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        // Kunjungan dan SEP asal tidak berubah, sama dengan Khanza.
        string[] tetap = s.Spri ? ["no_rawat", "no_kartu", "no_surat"] : ["no_sep", "no_surat"];
        var k = Kolom(s, s.NoSurat).Where(x => !tetap.Contains(x.Kolom)).ToArray();
        if (await db.CountAsync($"SELECT COUNT(*) FROM {Tabel(s.Spri)} WHERE no_surat=@p0 FOR UPDATE", s.NoSurat) == 0)
            throw new InvalidOperationException("Surat tidak ditemukan. Tampilkan ulang datanya.");
        await db.ExecAsync($"UPDATE {Tabel(s.Spri)} SET {string.Join(',', k.Select((x, i) => $"{x.Kolom}=@p{i}"))} WHERE no_surat=@p{k.Length}",
            [.. k.Select(x => x.Nilai), s.NoSurat]);
        var jalur = s.Spri ? "/RencanaKontrol/UpdateSPRI" : s.StatusPrb.Length > 0 ? "/RencanaKontrol/v2/Update" : "/RencanaKontrol/Update";
        await KirimLaluCommitAsync(db, HttpMethod.Put, jalur, Isi(s, s.NoSurat), $"{Nama(s.Spri)} {s.NoSurat}", "ubah");
    }

    public async Task HapusAsync(bool spri, string noSurat)
    {
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.ExecAsync($"DELETE FROM {Tabel(spri)} WHERE no_surat=@p0", noSurat) == 0)
            throw new InvalidOperationException("Surat tidak ditemukan. Tampilkan ulang datanya.");
        await KirimLaluCommitAsync(db, HttpMethod.Delete, "/RencanaKontrol/Delete",
            new() { ["request"] = new JsonObject { ["t_suratkontrol"] = new JsonObject { ["noSuratKontrol"] = noSurat, ["user"] = _petugas } } },
            $"{Nama(spri)} {noSurat}", "hapus");
    }

    /// <summary>Perubahan lokal sudah dijalankan di transaksi; baru disahkan setelah BPJS menerima.</summary>
    private async Task KirimLaluCommitAsync(Db db, HttpMethod cara, string jalur, JsonObject isi, string surat, string kerja)
    {
        try { await _client.KirimAsync(cara, LayananBpjs.VClaim, jalur, isi); }
        catch (HasilTidakPastiException ex)
        {
            throw new HasilTidakPastiException($"{ex.Message} {surat} mungkin sudah ter{kerja} di BPJS, sedangkan data SIMRS belum berubah. Periksa sebelum mengulang.");
        }
        try { await db.CommitAsync(); }
        catch (Exception ex) { throw new HasilTidakPastiException($"{surat} sudah ter{kerja} di BPJS, tetapi data SIMRS gagal diperbarui. ({ex.Message})"); }
    }

    /// <summary>Booking registrasi dari surat kontrol, hanya bila JADIKANBOOKINGSURATKONTROLAPIBPJS=yes di database.xml.</summary>
    private async Task<string> BookingAsync(SuratBpjs s)
    {
        if (s.Spri || settings.KhanzaProperties.GetValueOrDefault("JADIKANBOOKINGSURATKONTROLAPIBPJS", "").Trim() != "yes") return "";
        const string gagal = "Surat tersimpan, tetapi booking registrasi gagal dibuat.";
        try
        {
            await using var db = await Db.OpenAsync(settings);
            var dokter = await db.StrAsync("SELECT kd_dokter FROM maping_dokter_dpjpvclaim WHERE kd_dokter_bpjs=@p0 LIMIT 1", s.KodeDokter);
            var poli = await db.StrAsync("SELECT kd_poli_rs FROM maping_poli_bpjs WHERE kd_poli_bpjs=@p0 LIMIT 1", s.KodePoli);
            if (dokter.Length == 0 || poli.Length == 0) return $"{gagal} Mapping dokter atau poli BPJS belum diisi.";
            var saring = settings.KhanzaProperties.GetValueOrDefault("URUTNOREG", "").Trim() switch
            {
                "poli" => "kd_poli=@p2", "dokter + poli" => "kd_dokter=@p1 AND kd_poli=@p2", _ => "kd_dokter=@p1",
            };
            var tanggal = s.TanggalRencana.ToDateTime(TimeOnly.MinValue);
            var noReg = await db.AutoNomorAsync(
                $"SELECT IFNULL(MAX(CONVERT(no_reg,SIGNED)),0) FROM booking_registrasi WHERE tanggal_periksa=@p0 AND {saring}", "", 3, tanggal, dokter, poli);
            await db.ExecAsync("""
                INSERT INTO booking_registrasi (tanggal_booking,jam_booking,no_rkm_medis,tanggal_periksa,kd_dokter,kd_poli,no_reg,kd_pj,limit_reg,waktu_kunjungan,status)
                VALUES (@p0,'08:00:00',@p1,@p2,@p3,@p4,@p5,(SELECT kd_pj FROM pasien WHERE no_rkm_medis=@p1),0,@p6,'belum')
                """, s.TanggalSurat.ToDateTime(TimeOnly.MinValue), s.NoRm, tanggal, dokter, poli, noReg, tanggal + DateTime.Now.TimeOfDay);
            return $"Booking registrasi nomor {noReg} dibuat.";
        }
        catch (MySqlException ex) { return $"{gagal} {ex.Message}"; }
    }

    public async Task<List<Row>> DaftarAsync(bool spri, DateOnly dari, DateOnly sampai, string cari)
    {
        var sumber = spri
            ? "bridging_surat_pri_bpjs k JOIN reg_periksa r ON r.no_rawat=k.no_rawat JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis"
            : "bridging_surat_kontrol_bpjs k JOIN bridging_sep s ON s.no_sep=k.no_sep";
        var pasien = spri
            ? "k.no_rawat,k.no_sep,k.no_kartu,p.no_rkm_medis AS nomr,p.nm_pasien AS nama_pasien,p.tgl_lahir AS tanggal_lahir,p.jk AS jkel,k.diagnosa"
            : "s.no_rawat,s.no_sep,s.no_kartu,s.nomr,s.nama_pasien,s.tanggal_lahir,s.jkel,CONCAT(s.diagawal,' ',s.nmdiagnosaawal) AS diagnosa";
        var kunci = spri ? "k.no_rawat,k.no_kartu,p.no_rkm_medis,p.nm_pasien" : "s.no_rawat,s.no_sep,s.no_kartu,s.nomr,s.nama_pasien";
        cari = cari.Trim();
        var saring = cari.Length == 0 ? "" : $" AND CONCAT_WS('\\n',{kunci},k.no_surat,k.nm_poli_bpjs,k.nm_dokter_bpjs) LIKE @p2";
        await using var db = await Db.OpenAsync(settings);
        // k.* lebih dulu supaya no_sep dan no_rawat dari tabel pasien yang dipakai.
        return await db.QueryAsync($"SELECT k.*,{pasien} FROM {sumber} WHERE k.tgl_surat BETWEEN @p0 AND @p1{saring} ORDER BY k.tgl_surat,k.no_surat",
            dari.ToDateTime(TimeOnly.MinValue), sampai.ToDateTime(TimeOnly.MinValue), "%" + cari + "%");
    }

    public static SuratBpjs DariBaris(Row r, bool spri)
    {
        DateOnly T(string k) => r.Dt(k) is { Year: > 1 } t ? DateOnly.FromDateTime(t) : DateOnly.FromDateTime(DateTime.Today);
        return new()
        {
            Spri = spri, NoSurat = r.S("no_surat"), NoRawat = r.S("no_rawat"), NoSep = r.S("no_sep"), NoKartu = r.S("no_kartu"), NoRm = r.S("nomr"),
            Nama = r.S("nama_pasien"), TanggalLahir = TanggalTeks(r, "tanggal_lahir"), JenisKelamin = r.S("jkel"), Diagnosa = r.S("diagnosa").Trim(),
            TanggalSurat = T("tgl_surat"), TanggalRencana = T("tgl_rencana"), KodeDokter = r.S("kd_dokter_bpjs"), NamaDokter = r.S("nm_dokter_bpjs"),
            KodePoli = r.S("kd_poli_bpjs"), NamaPoli = r.S("nm_poli_bpjs"), StatusPrb = spri ? "" : r.S("status_prb"),
            Prb = spri ? new Dictionary<string, string>() : IsianPrb.ToDictionary(i => i.Kunci, i => r.S(i.Kunci)),
        };
    }

    public async Task<List<Row>> CariSepAsync(string kata)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT no_sep,no_rawat,nomr,nama_pasien,tglsep,nmpolitujuan FROM bridging_sep
            WHERE CONCAT_WS('\n',no_sep,no_rawat,nomr,nama_pasien,no_kartu) LIKE @p0 ORDER BY tglsep DESC,no_sep DESC LIMIT 200
            """, "%" + kata.Trim() + "%");
    }

    public async Task<List<Row>> CariDiagnosaAsync(string kata)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("SELECT kd_penyakit,nm_penyakit FROM penyakit WHERE CONCAT(kd_penyakit,' ',nm_penyakit) LIKE @p0 ORDER BY kd_penyakit LIMIT 200",
            "%" + kata.Trim() + "%");
    }

    public async Task<byte[]?> LogoAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.ScalarAsync("SELECT bpjs FROM gambar LIMIT 1") as byte[];
    }
}

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

public sealed record RujukanBpjs
{
    public string NoRujukan { get; init; } = "";
    public string NoSep { get; init; } = "";
    public string NoRawat { get; init; } = "";
    public string NoKartu { get; init; } = "";
    public string NoRm { get; init; } = "";
    public string Nama { get; init; } = "";
    public string JenisKelamin { get; init; } = "";
    public DateOnly TanggalRujukan { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly TanggalKunjungan { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public string KodePpk { get; init; } = "";
    public string NamaPpk { get; init; } = "";
    /// <summary>"1" rawat inap, "2" rawat jalan.</summary>
    public string Jenis { get; init; } = "2";
    public string Catatan { get; init; } = "";
    public string KodeDiagnosa { get; init; } = "";
    public string NamaDiagnosa { get; init; } = "";
    public string Tipe { get; init; } = RujukanBpjsService.Tipe[0];
    public string KodePoli { get; init; } = "";
    public string NamaPoli { get; init; } = "";
}

/// <summary>Rujukan keluar VClaim: terbit (dari BPJSDataSEP), ganti dan hapus (BPJSRujukanKeluar).</summary>
public sealed class RujukanBpjsService(DatabaseSettings settings, string kodePetugas, BpjsClient? client = null)
{
    public const string Izin = "bpjs_rujukan_keluar";
    public static readonly string[] Tipe = ["0. Penuh", "1. Partial", "2. Rujuk Balik"];

    private readonly BpjsClient _client = client ?? new BpjsClient(settings);
    private readonly string _petugas = kodePetugas.Replace(" ", "") is { Length: >= 9 } p ? p[..9] : kodePetugas;

    private static string Iso(DateOnly t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static DateTime Waktu(DateOnly t) => t.ToDateTime(TimeOnly.MinValue);

    public async Task<RujukanBpjs> MuatSepAsync(string nomor)
    {
        await using var db = await Db.OpenAsync(settings);
        var r = await db.FirstAsync("""
            SELECT no_sep,no_rawat,no_kartu,nomr,nama_pasien,jkel,jnspelayanan,diagawal,nmdiagnosaawal FROM bridging_sep
            WHERE no_sep=@p0 OR no_rawat=@p0 ORDER BY (no_sep=@p0) DESC,tglsep DESC,no_sep DESC LIMIT 1
            """, nomor.Trim()) ?? throw new InvalidOperationException("SEP tidak ditemukan. Isi No.SEP atau No.Rawat yang sudah mempunyai SEP.");
        return new()
        {
            NoSep = r.S("no_sep"), NoRawat = r.S("no_rawat"), NoKartu = r.S("no_kartu"), NoRm = r.S("nomr"), Nama = r.S("nama_pasien"),
            JenisKelamin = r.S("jkel"), Jenis = r.S("jnspelayanan") is "1" ? "1" : "2", KodeDiagnosa = r.S("diagawal"), NamaDiagnosa = r.S("nmdiagnosaawal"),
        };
    }

    private static void Periksa(RujukanBpjs r)
    {
        foreach (var (nilai, nama) in new[] { (r.NoSep, "Pasien"), (r.KodePpk, "PPK Rujukan"), (r.KodeDiagnosa, "Diagnosa"), (r.Catatan, "Catatan") })
            if (string.IsNullOrWhiteSpace(nilai)) throw new InvalidOperationException($"{nama} tidak boleh kosong.");
        // Rujuk balik tidak memakai poli tujuan.
        if (r.KodePoli.Length == 0 && r.Tipe != Tipe[2]) throw new InvalidOperationException("Poli Tujuan tidak boleh kosong.");
        if (!Tipe.Contains(r.Tipe)) throw new InvalidOperationException("Tipe rujukan tidak dikenal.");
        if (r.TanggalKunjungan < r.TanggalRujukan) throw new InvalidOperationException("Tanggal rencana kunjungan sebelum tanggal rujukan.");
    }

    private JsonObject Isi(RujukanBpjs r, bool ubah)
    {
        var isi = new JsonObject();
        if (ubah) isi["noRujukan"] = r.NoRujukan;
        else isi["noSep"] = r.NoSep;
        isi["tglRujukan"] = Iso(r.TanggalRujukan);
        isi["tglRencanaKunjungan"] = Iso(r.TanggalKunjungan);
        isi["ppkDirujuk"] = r.KodePpk;
        isi["jnsPelayanan"] = r.Jenis;
        isi["catatan"] = r.Catatan;
        isi["diagRujukan"] = r.KodeDiagnosa;
        isi["tipeRujukan"] = r.Tipe[..1];
        isi["poliRujukan"] = r.KodePoli;
        isi["user"] = _petugas;
        return new() { ["request"] = new JsonObject { ["t_rujukan"] = isi } };
    }

    private async Task SisipAsync(Db db, RujukanBpjs r, string nomor)
    {
        await db.ExecAsync("""
            INSERT INTO bridging_rujukan_bpjs (no_sep,tglRujukan,tglRencanaKunjungan,ppkDirujuk,nm_ppkDirujuk,jnsPelayanan,catatan,diagRujukan,
                nama_diagRujukan,tipeRujukan,poliRujukan,nama_poliRujukan,no_rujukan,user)
            VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13)
            """, r.NoSep, Waktu(r.TanggalRujukan), Waktu(r.TanggalKunjungan), r.KodePpk, r.NamaPpk, r.Jenis, r.Catatan, r.KodeDiagnosa,
            r.NamaDiagnosa, r.Tipe, r.KodePoli, r.NamaPoli, nomor, _petugas);
        // Catatan rujukan RS; yang sudah diisi petugas dibiarkan.
        await db.ExecAsync("""
            INSERT IGNORE INTO rujuk (no_rujuk,no_rawat,rujuk_ke,tgl_rujuk,keterangan_diagnosa,kd_dokter,kat_rujuk,ambulance,keterangan,jam)
            SELECT @p0,no_rawat,LEFT(@p2,150),@p3,@p4,kd_dokter,'-','-',@p5,'12:00:01' FROM reg_periksa WHERE no_rawat=@p1
            """, nomor, r.NoRawat, r.NamaPpk, Waktu(r.TanggalRujukan), r.NamaDiagnosa, r.Catatan);
    }

    public async Task<string> SimpanAsync(RujukanBpjs r)
    {
        Periksa(r);
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        var nomor = "";
        await using var db = await Db.OpenAsync(settings);
        await db.WithNamedLockAsync($"simrs.rujukan.{db.Conn.Database}.{r.NoSep}", "Rujukan pasien ini sedang diproses di komputer lain.", async () =>
        {
            // Dicoba simpan lalu dibatalkan, supaya BPJS tidak dihubungi bila database rumah sakit menolak datanya.
            await db.BeginAsync();
            try { await SisipAsync(db, r, "UJI" + Guid.NewGuid().ToString("N")); }
            catch (MySqlException ex) { throw new InvalidOperationException($"Data belum bisa disimpan, jadi belum dikirim ke BPJS. {ex.Message}"); }
            finally { await db.DisposeTxAsync(); }

            try
            {
                var jawab = await _client.KirimAsync(HttpMethod.Post, LayananBpjs.VClaim, "/Rujukan/2.0/insert", Isi(r, ubah: false));
                nomor = jawab.Jalur("rujukan.noRujukan").Teks().Trim();
                if (nomor.Length == 0) throw new HasilTidakPastiException("BPJS menerima permintaan, tetapi nomor rujukan tidak terbaca.");
            }
            catch (Exception ex) when (ex is HasilTidakPastiException || ex is BpjsException { Kode: ['5', ..] })
            {
                var ada = await CariDiBpjsAsync(db, r);
                if (ada is { Count: > 0 })
                    throw new SuratBelumTercatatException($"{ex.Message} Di BPJS sudah ada rujukan untuk SEP ini yang belum tercatat di SIMRS: {string.Join(", ", ada)}.", ada);
                throw new HasilTidakPastiException($"{ex.Message} Rujukan mungkin sudah terbit. Periksa daftar rujukan keluar di BPJS sebelum menekan Simpan lagi.");
            }

            try { await CatatAsync(db, r, nomor); }
            catch (Exception ex)
            {
                throw new SuratBelumTercatatException(
                    $"Rujukan {nomor} SUDAH TERBIT di BPJS, tetapi gagal disimpan di SIMRS. Catat nomornya dan jangan terbitkan ulang. ({ex.Message})", [nomor]);
            }
        });
        return nomor;
    }

    private async Task CatatAsync(Db db, RujukanBpjs r, string nomor)
    {
        await db.BeginAsync();
        try
        {
            await SisipAsync(db, r, nomor);
            await db.CommitAsync();
        }
        finally { await db.DisposeTxAsync(); }
    }

    /// <summary>Mencatat rujukan yang sudah terbit di BPJS tetapi belum tersimpan, memakai isian yang sama.</summary>
    public async Task CatatAsync(RujukanBpjs r, string nomor)
    {
        Periksa(r);
        await using var db = await Db.OpenAsync(settings);
        await CatatAsync(db, r, nomor);
    }

    /// <returns>null bila BPJS belum bisa diperiksa.</returns>
    private async Task<List<string>?> CariDiBpjsAsync(Db db, RujukanBpjs r)
    {
        try
        {
            var daftar = (await _client.GetAsync(LayananBpjs.VClaim,
                $"/Rujukan/Keluar/List/tglMulai/{Iso(r.TanggalRujukan)}/tglAkhir/{Iso(r.TanggalRujukan)}")).Isi("list");
            var hasil = new List<string>();
            if (daftar.ValueKind != JsonValueKind.Array) return hasil;
            foreach (var h in daftar.EnumerateArray())
            {
                var nomor = h.Isi("noRujukan").Teks().Trim();
                if (nomor.Length == 0 || h.Isi("noSep").Teks() != r.NoSep) continue;
                if (await db.CountAsync("SELECT COUNT(*) FROM bridging_rujukan_bpjs WHERE no_rujukan=@p0", nomor) == 0) hasil.Add(nomor);
            }
            return hasil;
        }
        catch (Exception ex) when (ex is BpjsException or InvalidOperationException or InvalidDataException) { return null; }
    }

    public async Task UbahAsync(RujukanBpjs r)
    {
        Periksa(r);
        if (r.NoRujukan.Length == 0) throw new InvalidOperationException("Silakan pilih dulu data yang mau diganti.");
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.CountAsync("SELECT COUNT(*) FROM bridging_rujukan_bpjs WHERE no_rujukan=@p0 FOR UPDATE", r.NoRujukan) == 0)
            throw new InvalidOperationException("Rujukan tidak ditemukan. Tampilkan ulang datanya.");
        await db.ExecAsync("""
            UPDATE bridging_rujukan_bpjs SET tglRujukan=@p0,tglRencanaKunjungan=@p1,ppkDirujuk=@p2,nm_ppkDirujuk=@p3,jnsPelayanan=@p4,catatan=@p5,
                diagRujukan=@p6,nama_diagRujukan=@p7,tipeRujukan=@p8,poliRujukan=@p9,nama_poliRujukan=@p10 WHERE no_rujukan=@p11
            """, Waktu(r.TanggalRujukan), Waktu(r.TanggalKunjungan), r.KodePpk, r.NamaPpk, r.Jenis, r.Catatan, r.KodeDiagnosa, r.NamaDiagnosa, r.Tipe,
            r.KodePoli, r.NamaPoli, r.NoRujukan);
        await db.ExecAsync("UPDATE rujuk SET rujuk_ke=LEFT(@p0,150),tgl_rujuk=@p1,keterangan_diagnosa=@p2,keterangan=@p3 WHERE no_rujuk=@p4",
            r.NamaPpk, Waktu(r.TanggalRujukan), r.NamaDiagnosa, r.Catatan, r.NoRujukan);
        await KirimLaluCommitAsync(db, HttpMethod.Put, "/Rujukan/2.0/Update", Isi(r, ubah: true), r.NoRujukan, "ubah");
    }

    public async Task HapusAsync(string nomor)
    {
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.ExecAsync("DELETE FROM bridging_rujukan_bpjs WHERE no_rujukan=@p0", nomor) == 0)
            throw new InvalidOperationException("Rujukan tidak ditemukan. Tampilkan ulang datanya.");
        await db.ExecAsync("DELETE FROM rujuk WHERE no_rujuk=@p0", nomor);
        await KirimLaluCommitAsync(db, HttpMethod.Delete, "/Rujukan/delete",
            new() { ["request"] = new JsonObject { ["t_rujukan"] = new JsonObject { ["noRujukan"] = nomor, ["user"] = _petugas } } }, nomor, "hapus");
    }

    private async Task KirimLaluCommitAsync(Db db, HttpMethod cara, string jalur, JsonObject isi, string nomor, string kerja)
    {
        try { await _client.KirimAsync(cara, LayananBpjs.VClaim, jalur, isi); }
        catch (HasilTidakPastiException ex)
        {
            throw new HasilTidakPastiException($"{ex.Message} Rujukan {nomor} mungkin sudah ter{kerja} di BPJS, sedangkan data SIMRS belum berubah. Periksa sebelum mengulang.");
        }
        try { await db.CommitAsync(); }
        catch (Exception ex) { throw new HasilTidakPastiException($"Rujukan {nomor} sudah ter{kerja} di BPJS, tetapi data SIMRS gagal diperbarui. ({ex.Message})"); }
    }

    public async Task<List<Row>> DaftarAsync(DateOnly dari, DateOnly sampai, string cari)
    {
        cari = cari.Trim();
        var saring = cari.Length == 0 ? "" :
            " AND CONCAT_WS('\\n',s.no_rawat,s.nomr,s.nama_pasien,r.no_sep,r.no_rujukan,r.nm_ppkDirujuk,r.nama_diagRujukan,r.nama_poliRujukan) LIKE @p2";
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT r.*,s.no_rawat,s.no_kartu,s.nomr,s.nama_pasien,s.jkel,IF(r.jnsPelayanan='1','1. Rawat Inap','2. Rawat Jalan') AS jenis
            FROM bridging_rujukan_bpjs r JOIN bridging_sep s ON s.no_sep=r.no_sep
            WHERE r.tglRujukan BETWEEN @p0 AND @p1{saring} ORDER BY r.tglRujukan,r.no_rujukan
            """, Waktu(dari), Waktu(sampai), "%" + cari + "%");
    }

    public static RujukanBpjs DariBaris(Row r)
    {
        DateOnly T(string k) => r.Dt(k) is { Year: > 1 } t ? DateOnly.FromDateTime(t) : DateOnly.FromDateTime(DateTime.Today);
        return new()
        {
            NoRujukan = r.S("no_rujukan"), NoSep = r.S("no_sep"), NoRawat = r.S("no_rawat"), NoKartu = r.S("no_kartu"), NoRm = r.S("nomr"),
            Nama = r.S("nama_pasien"), JenisKelamin = r.S("jkel"), TanggalRujukan = T("tglRujukan"), TanggalKunjungan = T("tglRencanaKunjungan"),
            KodePpk = r.S("ppkDirujuk"), NamaPpk = r.S("nm_ppkDirujuk"), Jenis = r.S("jnsPelayanan"), Catatan = r.S("catatan"),
            KodeDiagnosa = r.S("diagRujukan"), NamaDiagnosa = r.S("nama_diagRujukan"), Tipe = r.S("tipeRujukan"),
            KodePoli = r.S("poliRujukan"), NamaPoli = r.S("nama_poliRujukan"),
        };
    }

    public async Task<byte[]?> LogoAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.ScalarAsync("SELECT bpjs FROM gambar LIMIT 1") as byte[];
    }
}

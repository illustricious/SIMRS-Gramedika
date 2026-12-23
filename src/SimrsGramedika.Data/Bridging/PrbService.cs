using System.Globalization;
using System.Text.Json.Nodes;
using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

public sealed record ObatPrb(string Kode, string Nama, string Jumlah, string Signa1, string Signa2);

public sealed record ProgramPrb
{
    public string NoSrb { get; init; } = "";
    public string NoSep { get; init; } = "";
    public string NoRawat { get; init; } = "";
    public string NoKartu { get; init; } = "";
    public string NoRm { get; init; } = "";
    public string Nama { get; init; } = "";
    public string Alamat { get; init; } = "";
    public string Email { get; init; } = "";
    public DateOnly Tanggal { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public string KodeProgram { get; init; } = "";
    public string NamaProgram { get; init; } = "";
    public string KodeDpjp { get; init; } = "";
    public string NamaDpjp { get; init; } = "";
    public string Keterangan { get; init; } = "";
    public string Saran { get; init; } = "";
    public IReadOnlyList<ObatPrb> Obat { get; init; } = [];
}

/// <summary>Program PRB di VClaim (BPJSProgramPRB).</summary>
public sealed class PrbService(DatabaseSettings settings, BpjsClient? client = null)
{
    public const string Izin = "bpjs_program_prb";

    private readonly BpjsClient _client = client ?? new BpjsClient(settings);

    private static DateTime Waktu(DateOnly t) => t.ToDateTime(TimeOnly.MinValue);

    public async Task<ProgramPrb> MuatSepAsync(string nomor)
    {
        await using var db = await Db.OpenAsync(settings);
        var r = await db.FirstAsync("""
            SELECT s.no_sep,s.no_rawat,s.no_kartu,s.nomr,s.nama_pasien,s.kddpjp,s.nmdpdjp,p.email,
                   CONCAT_WS(', ',p.alamat,kel.nm_kel,kec.nm_kec,kab.nm_kab) AS alamat
            FROM bridging_sep s JOIN pasien p ON p.no_rkm_medis=s.nomr
            LEFT JOIN kelurahan kel ON kel.kd_kel=p.kd_kel LEFT JOIN kecamatan kec ON kec.kd_kec=p.kd_kec LEFT JOIN kabupaten kab ON kab.kd_kab=p.kd_kab
            WHERE s.no_sep=@p0 OR s.no_rawat=@p0 ORDER BY (s.no_sep=@p0) DESC,s.tglsep DESC,s.no_sep DESC LIMIT 1
            """, nomor.Trim()) ?? throw new InvalidOperationException("SEP tidak ditemukan. Isi No.SEP atau No.Rawat yang sudah mempunyai SEP.");
        return new()
        {
            NoSep = r.S("no_sep"), NoRawat = r.S("no_rawat"), NoKartu = r.S("no_kartu"), NoRm = r.S("nomr"), Nama = r.S("nama_pasien"),
            Alamat = r.S("alamat"), Email = r.S("email"), KodeDpjp = r.S("kddpjp"), NamaDpjp = r.S("nmdpdjp"),
        };
    }

    private static void Periksa(ProgramPrb p)
    {
        foreach (var (nilai, nama) in new[]
                 {
                     (p.NoSep, "Pasien"), (p.NoKartu, "No.Kartu"), (p.KodeDpjp, "Dokter DPJP"), (p.KodeProgram, "Program PRB"),
                     (p.Keterangan, "Keterangan"), (p.Saran, "Saran"),
                 })
            if (string.IsNullOrWhiteSpace(nilai)) throw new InvalidOperationException($"{nama} tidak boleh kosong.");
        foreach (var o in p.Obat)
        {
            if (!double.TryParse(o.Jumlah, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) || n <= 0)
                throw new InvalidOperationException($"Jumlah {o.Nama} harus angka lebih dari nol.");
            if (o.Signa1.Length == 0 || o.Signa2.Length == 0) throw new InvalidOperationException($"Signa {o.Nama} belum diisi.");
        }
    }

    private static JsonObject Isi(ProgramPrb p, bool ubah)
    {
        var isi = new JsonObject();
        if (ubah) isi["noSrb"] = p.NoSrb;
        isi["noSep"] = p.NoSep;
        if (!ubah) isi["noKartu"] = p.NoKartu;
        isi["alamat"] = p.Alamat;
        isi["email"] = p.Email;
        if (!ubah) isi["programPRB"] = p.KodeProgram;
        isi["kodeDPJP"] = p.KodeDpjp;
        isi["keterangan"] = p.Keterangan;
        isi["saran"] = p.Saran;
        // Khanza mengirim kode DPJP sebagai user.
        isi["user"] = p.KodeDpjp;
        isi["obat"] = new JsonArray([.. p.Obat.Select(o => (JsonNode)new JsonObject
            { ["kdObat"] = o.Kode, ["signa1"] = o.Signa1, ["signa2"] = o.Signa2, ["jmlObat"] = o.Jumlah })]);
        return new() { ["request"] = new JsonObject { ["t_prb"] = isi } };
    }

    private static async Task SisipAsync(Db db, ProgramPrb p, string noSrb)
    {
        await db.ExecAsync("""
            INSERT INTO bridging_srb_bpjs (no_sep,no_srb,tgl_srb,alamat,email,kodeprogram,namaprogram,kodedpjp,nmdpjp,user,keterangan,saran)
            VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p7,@p9,@p10)
            """, p.NoSep, noSrb, Waktu(p.Tanggal), p.Alamat, p.Email, p.KodeProgram, p.NamaProgram, p.KodeDpjp, p.NamaDpjp, p.Keterangan, p.Saran);
        await SisipObatAsync(db, p, noSrb);
    }

    private static async Task SisipObatAsync(Db db, ProgramPrb p, string noSrb)
    {
        foreach (var o in p.Obat)
            await db.ExecAsync("INSERT INTO bridging_srb_bpjs_obat (no_sep,no_srb,kd_obat,nm_obat,jumlah,signa1,signa2) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                p.NoSep, noSrb, o.Kode, o.Nama, double.Parse(o.Jumlah, CultureInfo.InvariantCulture), o.Signa1, o.Signa2);
    }

    public async Task<string> SimpanAsync(ProgramPrb p)
    {
        Periksa(p);
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        var nomor = "";
        await using var db = await Db.OpenAsync(settings);
        await db.WithNamedLockAsync($"simrs.prb.{db.Conn.Database}.{p.NoSep}", "PRB pasien ini sedang diproses di komputer lain.", async () =>
        {
            await db.BeginAsync();
            try { await SisipAsync(db, p, "UJI" + Guid.NewGuid().ToString("N")[..7]); }
            catch (MySqlException ex) { throw new InvalidOperationException($"Data belum bisa disimpan, jadi belum dikirim ke BPJS. {ex.Message}"); }
            finally { await db.DisposeTxAsync(); }

            try
            {
                var jawab = await _client.KirimAsync(HttpMethod.Post, LayananBpjs.VClaim, "/PRB/insert", Isi(p, ubah: false));
                nomor = jawab.Isi("noSRB").Teks().Trim();
                if (nomor.Length == 0) throw new HasilTidakPastiException("BPJS menerima permintaan, tetapi nomor SRB tidak terbaca.");
            }
            catch (Exception ex) when (ex is HasilTidakPastiException || ex is BpjsException { Kode: ['5', ..] })
            {
                throw new HasilTidakPastiException($"{ex.Message} PRB mungkin sudah terbit. Periksa data PRB di VClaim sebelum menekan Simpan lagi.");
            }

            try
            {
                await db.BeginAsync();
                await SisipAsync(db, p, nomor);
                await db.CommitAsync();
            }
            catch (Exception ex)
            {
                throw new HasilTidakPastiException($"PRB {nomor} SUDAH TERBIT di BPJS, tetapi gagal disimpan di SIMRS. Catat nomornya dan jangan terbitkan ulang. ({ex.Message})");
            }
        });
        return nomor;
    }

    public async Task UbahAsync(ProgramPrb p)
    {
        Periksa(p);
        if (p.NoSrb.Length == 0) throw new InvalidOperationException("Silakan pilih dulu data yang mau diganti.");
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.CountAsync("SELECT COUNT(*) FROM bridging_srb_bpjs WHERE no_sep=@p0 AND no_srb=@p1 FOR UPDATE", p.NoSep, p.NoSrb) == 0)
            throw new InvalidOperationException("Data PRB tidak ditemukan. Tampilkan ulang datanya.");
        // Program tidak ikut berubah karena BPJS tidak menerimanya pada Update.
        await db.ExecAsync("""
            UPDATE bridging_srb_bpjs SET tgl_srb=@p0,alamat=@p1,email=@p2,kodedpjp=@p3,nmdpjp=@p4,user=@p3,keterangan=@p5,saran=@p6
            WHERE no_sep=@p7 AND no_srb=@p8
            """, Waktu(p.Tanggal), p.Alamat, p.Email, p.KodeDpjp, p.NamaDpjp, p.Keterangan, p.Saran, p.NoSep, p.NoSrb);
        await db.ExecAsync("DELETE FROM bridging_srb_bpjs_obat WHERE no_sep=@p0 AND no_srb=@p1", p.NoSep, p.NoSrb);
        await SisipObatAsync(db, p, p.NoSrb);
        await KirimLaluCommitAsync(db, HttpMethod.Put, "/PRB/Update", Isi(p, ubah: true), p.NoSrb, "ubah");
    }

    public async Task HapusAsync(ProgramPrb p)
    {
        _ = KredensialBpjs.Baca(settings, LayananBpjs.VClaim);
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (await db.ExecAsync("DELETE FROM bridging_srb_bpjs WHERE no_sep=@p0 AND no_srb=@p1", p.NoSep, p.NoSrb) == 0)
            throw new InvalidOperationException("Data PRB tidak ditemukan. Tampilkan ulang datanya.");
        await db.ExecAsync("DELETE FROM bridging_srb_bpjs_obat WHERE no_sep=@p0 AND no_srb=@p1", p.NoSep, p.NoSrb);
        await KirimLaluCommitAsync(db, HttpMethod.Delete, "/PRB/Delete",
            new() { ["request"] = new JsonObject { ["t_prb"] = new JsonObject { ["noSrb"] = p.NoSrb, ["noSep"] = p.NoSep, ["user"] = p.KodeDpjp } } },
            p.NoSrb, "hapus");
    }

    private async Task KirimLaluCommitAsync(Db db, HttpMethod cara, string jalur, JsonObject isi, string nomor, string kerja)
    {
        try { await _client.KirimAsync(cara, LayananBpjs.VClaim, jalur, isi); }
        catch (HasilTidakPastiException ex)
        {
            throw new HasilTidakPastiException($"{ex.Message} PRB {nomor} mungkin sudah ter{kerja} di BPJS, sedangkan data SIMRS belum berubah. Periksa sebelum mengulang.");
        }
        try { await db.CommitAsync(); }
        catch (Exception ex) { throw new HasilTidakPastiException($"PRB {nomor} sudah ter{kerja} di BPJS, tetapi data SIMRS gagal diperbarui. ({ex.Message})"); }
    }

    public async Task<List<Row>> DaftarAsync(DateOnly dari, DateOnly sampai, string cari)
    {
        cari = cari.Trim();
        var saring = cari.Length == 0 ? "" :
            " AND CONCAT_WS('\\n',s.no_rawat,s.nomr,s.nama_pasien,s.no_kartu,b.no_sep,b.no_srb,b.nmdpjp,b.namaprogram) LIKE @p2";
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"""
            SELECT b.*,s.no_rawat,s.no_kartu,s.nomr,s.nama_pasien FROM bridging_srb_bpjs b JOIN bridging_sep s ON s.no_sep=b.no_sep
            WHERE b.tgl_srb BETWEEN @p0 AND @p1{saring} ORDER BY b.tgl_srb,b.no_srb
            """, Waktu(dari), Waktu(sampai), "%" + cari + "%");
    }

    /// <summary>Data baris beserta daftar obatnya.</summary>
    public async Task<ProgramPrb> DariBarisAsync(Row r)
    {
        await using var db = await Db.OpenAsync(settings);
        var obat = (await db.QueryAsync("SELECT kd_obat,nm_obat,jumlah,signa1,signa2 FROM bridging_srb_bpjs_obat WHERE no_sep=@p0 AND no_srb=@p1",
                r.S("no_sep"), r.S("no_srb")))
            .Select(o => new ObatPrb(o.S("kd_obat"), o.S("nm_obat"), o.D("jumlah").ToString(CultureInfo.InvariantCulture), o.S("signa1"), o.S("signa2")))
            .ToList();
        return new()
        {
            NoSrb = r.S("no_srb"), NoSep = r.S("no_sep"), NoRawat = r.S("no_rawat"), NoKartu = r.S("no_kartu"), NoRm = r.S("nomr"),
            Nama = r.S("nama_pasien"), Alamat = r.S("alamat"), Email = r.S("email"),
            Tanggal = r.Dt("tgl_srb") is { Year: > 1 } t ? DateOnly.FromDateTime(t) : DateOnly.FromDateTime(DateTime.Today),
            KodeProgram = r.S("kodeprogram"), NamaProgram = r.S("namaprogram"), KodeDpjp = r.S("kodedpjp"), NamaDpjp = r.S("nmdpjp"),
            Keterangan = r.S("keterangan"), Saran = r.S("saran"), Obat = obat,
        };
    }

    public async Task<byte[]?> LogoAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.ScalarAsync("SELECT bpjs FROM gambar LIMIT 1") as byte[];
    }
}

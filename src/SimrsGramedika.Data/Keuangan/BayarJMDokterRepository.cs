using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

/// <summary>Satu baris jasa medis yang dipilih untuk dibayar. Kunci mengikuti kolom kunci tabel bayar_* di Khanza.</summary>
public sealed record JmKunci(string Kind, string NoRawat, string Kode, string Tgl, string Jam, int IdTemplate);

public sealed record JmKomponen(bool Ralan, bool Ranap, bool Operasi, bool Laborat, bool Radiologi)
{
    public static JmKomponen Semua { get; } = new(true, true, true, true, true);
}

/// <summary>
/// Bayar JM Dokter, mengikuti <c>KeuanganBayarJMDokter.java</c>. Daftar jasa dokter yang belum dibayar diambil dari tindakan ralan/ranap,
/// laboratorium (PJ, perujuk, rincian), radiologi (PJ, perujuk) dan operasi (tujuh peran). Yang dipilih disimpan ke bayar_jm_dokter
/// dan tabel bayar_* sesuai jenisnya, lalu dijurnal: debit rekening Utang Jasa Medik per komponen, kredit akun bayar.
/// Akun Host-to-Host Bank Mandiri ditolak (tetap di Khanza).
/// </summary>
public sealed class BayarJMDokterRepository(DatabaseSettings settings)
{
    public const string Key = "btnBayarJMDokter";
    private const string Perm = "bayar_jm_dokter";

    public static readonly string[] StatusDaftar = ["Semua", "Piutang Belum Lunas", "Piutang Sudah Lunas", "Sudah Bayar Non Piutang", "Belum Terclosing Kasir"];

    private sealed record Kind(string Id, string Label, string StatusExpr, string Src, string DokterCol, string Tgl, string Jam, string Kode,
        string Nama, string NamaCari, string Nominal, string Idt, string BayarTbl, string BayarKey, string BayarCols, string BayarNominal);

    private const string Dasar = "FROM reg_periksa r JOIN pasien ps ON ps.no_rkm_medis=r.no_rkm_medis JOIN penjab pj ON pj.kd_pj=r.kd_pj JOIN ";
    private const string Tindakan = "x.tgl_perawatan";

    private static Kind Ralanranap(string id, string label, string tabel, string jns, string bayar) => new(
        id, label, "", $"{tabel} x ON x.no_rawat=r.no_rawat JOIN {jns} jp ON jp.kd_jenis_prw=x.kd_jenis_prw", "x.kd_dokter",
        Tindakan, "x.jam_rawat", "x.kd_jenis_prw", "jp.nm_perawatan", "jp.nm_perawatan", "x.tarif_tindakandr", "0", bayar,
        "bt.kd_jenis_prw=x.kd_jenis_prw AND bt.tgl_perawatan=x.tgl_perawatan AND bt.jam_rawat=x.jam_rawat",
        "no_rawat,kd_jenis_prw,tgl_perawatan,jam_rawat,tarif_tindakandr", "tarif_tindakandr");

    private static Kind Lab(string id, string label, string dokterCol, string nominal, string bayar, string kolomNominal) => new(
        id, label, "x.status", "periksa_lab x ON x.no_rawat=r.no_rawat JOIN jns_perawatan_lab jp ON jp.kd_jenis_prw=x.kd_jenis_prw",
        dokterCol, "x.tgl_periksa", "x.jam", "x.kd_jenis_prw", "jp.nm_perawatan", "jp.nm_perawatan", nominal, "0", bayar,
        "bt.kd_jenis_prw=x.kd_jenis_prw AND bt.tgl_periksa=x.tgl_periksa AND bt.jam=x.jam",
        $"no_rawat,kd_jenis_prw,tgl_periksa,jam,{kolomNominal}", kolomNominal);

    private static Kind LabDetail(string id, string label, string dokterCol, string nominal, string bayar, string kolomNominal) => new(
        id, label, "p.status",
        "periksa_lab p ON p.no_rawat=r.no_rawat JOIN detail_periksa_lab x ON x.no_rawat=p.no_rawat AND x.kd_jenis_prw=p.kd_jenis_prw AND x.tgl_periksa=p.tgl_periksa AND x.jam=p.jam JOIN template_laboratorium tl ON tl.id_template=x.id_template",
        dokterCol, "x.tgl_periksa", "x.jam", "x.kd_jenis_prw", "tl.Pemeriksaan", "tl.Pemeriksaan", nominal, "x.id_template", bayar,
        "bt.kd_jenis_prw=x.kd_jenis_prw AND bt.tgl_periksa=x.tgl_periksa AND bt.jam=x.jam AND bt.id_template=x.id_template",
        $"no_rawat,kd_jenis_prw,tgl_periksa,jam,id_template,{kolomNominal}", kolomNominal);

    private static Kind Rad(string id, string label, string dokterCol, string nominal, string bayar, string kolomNominal) => new(
        id, label, "x.status", "periksa_radiologi x ON x.no_rawat=r.no_rawat JOIN jns_perawatan_radiologi jp ON jp.kd_jenis_prw=x.kd_jenis_prw",
        dokterCol, "x.tgl_periksa", "x.jam", "x.kd_jenis_prw", "jp.nm_perawatan", "jp.nm_perawatan", nominal, "0", bayar,
        "bt.kd_jenis_prw=x.kd_jenis_prw AND bt.tgl_periksa=x.tgl_periksa AND bt.jam=x.jam",
        $"no_rawat,kd_jenis_prw,tgl_periksa,jam,{kolomNominal}", kolomNominal);

    private static Kind Operasi(string id, string label, string peran, string dokterCol, string nominal, string bayar) => new(
        id, label, "x.status", "operasi x ON x.no_rawat=r.no_rawat JOIN paket_operasi jp ON jp.kode_paket=x.kode_paket",
        $"x.{dokterCol}", "DATE_FORMAT(x.tgl_operasi,'%Y-%m-%d')", "DATE_FORMAT(x.tgl_operasi,'%H:%i:%s')", "x.kode_paket",
        $"CONCAT(jp.nm_perawatan,'({peran})')", "jp.nm_perawatan", $"x.{nominal}", "0", bayar,
        "bt.kode_paket=x.kode_paket AND bt.tgl_operasi=x.tgl_operasi",
        $"no_rawat,kode_paket,tgl_operasi,{nominal}", nominal);

    // Urutan mengikuti tampilan Khanza. {s} diganti status Ralan/Ranap dari baris sumbernya.
    private static readonly Kind[] Kinds =
    [
        Ralanranap("RJDR", "Rawat Jalan Dr", "rawat_jl_dr", "jns_perawatan", "bayar_rawat_jl_dr"),
        Ralanranap("RJDRPR", "Rawat Jalan DrPr", "rawat_jl_drpr", "jns_perawatan", "bayar_rawat_jl_drpr"),
        Ralanranap("RIDR", "Rawat Inap Dr", "rawat_inap_dr", "jns_perawatan_inap", "bayar_rawat_inap_dr"),
        Ralanranap("RIDRPR", "Rawat Inap DrPr", "rawat_inap_drpr", "jns_perawatan_inap", "bayar_rawat_inap_drpr"),
        Operasi("OP1", "Operasi {s} Op1", "Operator 1", "operator1", "biayaoperator1", "bayar_operasi_operator1"),
        Operasi("OP2", "Operasi {s} Op2", "Operator 2", "operator2", "biayaoperator2", "bayar_operasi_operator2"),
        Operasi("OP3", "Operasi {s} Op3", "Operator 3", "operator3", "biayaoperator3", "bayar_operasi_operator3"),
        Operasi("OANAK", "Operasi {s} dr Anak", "dr Anak", "dokter_anak", "biayadokter_anak", "bayar_operasi_dokter_anak"),
        Operasi("OANES", "Operasi {s} dr Anastesi", "dr Anestesi", "dokter_anestesi", "biayadokter_anestesi", "bayar_operasi_dokter_anestesi"),
        Operasi("OPJANAK", "Operasi {s} dr PJ Anak", "dr Pj Anak", "dokter_pjanak", "biaya_dokter_pjanak", "bayar_operasi_dokter_pjanak"),
        Operasi("OUMUM", "Operasi {s} dr Umum", "dr Umum", "dokter_umum", "biaya_dokter_umum", "bayar_operasi_dokter_umum"),
        Lab("LABPJ", "Laborat {s} PJ", "x.kd_dokter", "x.tarif_tindakan_dokter", "bayar_periksa_lab", "tarif_tindakan_dokter"),
        LabDetail("LABPJD", "Laborat {s} PJ Detail", "p.kd_dokter", "x.bagian_dokter", "bayar_detail_periksa_lab", "bagian_dokter"),
        Lab("LABPRJ", "Laborat {s} Perujuk", "x.dokter_perujuk", "x.tarif_perujuk", "bayar_periksa_lab_perujuk", "tarif_perujuk"),
        LabDetail("LABPRJD", "Laborat {s} Perujuk Detail", "p.dokter_perujuk", "x.bagian_perujuk", "bayar_detail_periksa_lab_perujuk", "bagian_perujuk"),
        Rad("RADPJ", "Radiologi {s} PJ", "x.kd_dokter", "x.tarif_tindakan_dokter", "bayar_periksa_radiologi", "tarif_tindakan_dokter"),
        Rad("RADPRJ", "Radiologi {s} Perujuk", "x.dokter_perujuk", "x.tarif_perujuk", "bayar_periksa_radiologi_perujuk", "tarif_perujuk"),
    ];

    private static readonly Dictionary<string, Kind> PerId = Kinds.ToDictionary(k => k.Id);

    private static void Izin(AuthenticatedUser user)
    {
        if (!user.HasPermission(Perm)) throw new InvalidOperationException("Akun tidak memiliki hak untuk menu ini.");
    }

    private static string KlausaStatus(string status) => status switch
    {
        "Piutang Belum Lunas" => " AND r.status_bayar='Sudah Bayar' AND r.no_rawat IN (SELECT no_rawat FROM piutang_pasien WHERE status='Belum Lunas')",
        "Piutang Sudah Lunas" => " AND r.status_bayar='Sudah Bayar' AND r.no_rawat IN (SELECT no_rawat FROM piutang_pasien WHERE status='Lunas')",
        "Sudah Bayar Non Piutang" => " AND r.status_bayar='Sudah Bayar' AND r.no_rawat NOT IN (SELECT no_rawat FROM piutang_pasien)",
        "Belum Terclosing Kasir" => " AND r.status_bayar='Belum Bayar'",
        _ => "",
    };

    private static string Label(Kind k) => k.StatusExpr.Length == 0 ? $"'{k.Label}'" : $"CONCAT('{k.Label.Replace("{s}", "',{S},'")}')".Replace("{S}", k.StatusExpr);

    private static string Select(Kind k) =>
        $"SELECT '{k.Id}' AS kind,{k.Tgl} AS tgl,{k.Jam} AS jam,r.no_rawat,r.no_rkm_medis,ps.nm_pasien,r.kd_pj,{k.Kode} AS kode,{k.Nama} AS nama," +
        $"{Label(k)} AS jenis,{k.Nominal} AS nominal,{k.Idt} AS idt " + Dasar + k.Src;

    private static string BelumDibayar(Kind k) =>
        $"NOT EXISTS (SELECT 1 FROM bayar_jm_dokter bj JOIN {k.BayarTbl} bt ON bt.no_bayar=bj.no_bayar WHERE bj.kd_dokter=@p0 AND bt.no_rawat=r.no_rawat AND {k.BayarKey})";

    public async Task<List<(string Kode, string Nama)>> DokterAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kd_dokter,nm_dokter FROM dokter WHERE status='1' ORDER BY nm_dokter")).Select(r => (r.S("kd_dokter"), r.S("nm_dokter"))).ToList();
    }

    public async Task<List<(string Kode, string Nama)>> CaraBayarAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kd_pj,png_jawab FROM penjab WHERE status='1' ORDER BY png_jawab")).Select(r => (r.S("kd_pj"), r.S("png_jawab"))).ToList();
    }

    public Task<List<string>> AkunBayarAsync() => new BayarPemesananRepository(settings).AkunBayarAsync();

    public async Task<string> NomorBerikutnyaAsync(DateTime tanggal)
    {
        await using var db = await Db.OpenAsync(settings);
        return await NomorAsync(db, tanggal, false);
    }

    private static async Task<string> NomorAsync(Db db, DateTime tanggal, bool kunci)
    {
        var maks = await db.CountAsync($"SELECT IFNULL(MAX(CONVERT(RIGHT(no_bayar,3),SIGNED)),0) FROM bayar_jm_dokter WHERE tanggal=@p0{(kunci ? " FOR UPDATE" : "")}", tanggal.Date);
        if (maks >= 999) throw new InvalidOperationException("Nomor bayar JM untuk tanggal ini sudah penuh.");
        return $"JMD{tanggal:yyyyMMdd}{maks + 1:000}";
    }

    /// <summary>Daftar jasa dokter yang belum dibayar. Kolom: kind,tgl,jam,no_rawat,no_rkm_medis,nm_pasien,kd_pj,kode,nama,jenis,nominal,idt.</summary>
    public async Task<List<Row>> BelumDibayarAsync(AuthenticatedUser user, string kdDokter, string status, JmKomponen komponen, string? kdPj, string? cari)
    {
        Izin(user);
        if (string.IsNullOrWhiteSpace(kdDokter)) throw new ArgumentException("Pilih dokter yang jasa medisnya dibayar.");
        var hasil = new List<Row>();
        await using var db = await Db.OpenAsync(settings);
        foreach (var k in Kinds)
        {
            if (!Dipilih(k, komponen)) continue;
            var sql = Select(k) +
                $" WHERE {k.DokterCol}=@p0 AND (@p1='' OR r.kd_pj=@p1) AND {k.Nominal}>0{KlausaStatus(status)} AND {BelumDibayar(k)}" +
                (string.IsNullOrWhiteSpace(cari) ? "" :
                    $" AND (ps.nm_pasien LIKE @p2 OR {k.NamaCari} LIKE @p2 OR r.no_rawat LIKE @p2 OR r.no_rkm_medis LIKE @p2 OR {k.Tgl} LIKE @p2)") +
                $" ORDER BY {k.Tgl},{k.Jam},{k.NamaCari} LIMIT 5000";
            var p = string.IsNullOrWhiteSpace(cari) ? new object?[] { kdDokter, kdPj ?? "" } : [kdDokter, kdPj ?? "", $"%{cari.Trim()}%"];
            hasil.AddRange(await db.QueryAsync(sql, p));
        }
        return hasil.OrderBy(r => r.S("tgl")).ThenBy(r => r.S("jam")).ToList();
    }

    private static bool Dipilih(Kind k, JmKomponen c) => k.Id switch
    {
        "RJDR" or "RJDRPR" => c.Ralan,
        "RIDR" or "RIDRPR" => c.Ranap,
        var i when i.StartsWith("LAB") => c.Laborat,
        var i when i.StartsWith("RAD") => c.Radiologi,
        _ => c.Operasi,
    };

    private static string Grup(string jenis)
    {
        if (jenis.Contains("Rawat Jalan")) return "rj";
        if (jenis.Contains("Rawat Inap")) return "ri";
        if (jenis.Contains("Laborat Ralan")) return "labrj";
        if (jenis.Contains("Laborat Ranap")) return "labri";
        if (jenis.Contains("Radiologi Ralan")) return "radrj";
        if (jenis.Contains("Radiologi Ranap")) return "radri";
        if (jenis.Contains("Operasi Ralan")) return "oprj";
        if (jenis.Contains("Operasi Ranap")) return "opri";
        throw new InvalidOperationException($"Status jenis jasa tidak dikenal: {jenis}. Jasa ini hanya bisa dibayar bila statusnya Ralan atau Ranap.");
    }

    private static async Task<string> AkunBayarRekAsync(Db db, string namaBayar)
    {
        var rek = (await db.FirstAsync("SELECT kd_rek FROM akun_bayar_hutang WHERE nama_bayar=@p0", namaBayar))?.S("kd_rek") ?? "";
        if (rek.Length == 0) throw new InvalidOperationException("Akun bayar tidak punya rekening. Hubungi administrator.");
        if (await db.CountAsync("SELECT COUNT(*) FROM set_akun_mandiri WHERE kd_rek=@p0", rek) > 0)
            throw new InvalidOperationException("Akun Host-to-Host Bank Mandiri belum didukung di Gramedika. Lakukan di Khanza.");
        return rek;
    }

    private static async Task<Dictionary<string, string>> RekeningAsync(Db db)
    {
        var ralan = await db.FirstAsync("SELECT Utang_Jasa_Medik_Dokter_Tindakan_Ralan AS rj,Utang_Jasa_Medik_Dokter_Laborat_Ralan AS lab,Utang_Jasa_Medik_Dokter_Radiologi_Ralan AS rad,Utang_Jasa_Medik_Dokter_Operasi_Ralan AS op FROM set_akun_ralan LIMIT 1");
        var ranap = await db.FirstAsync("SELECT Utang_Jasa_Medik_Dokter_Tindakan_Ranap AS rj,Utang_Jasa_Medik_Dokter_Laborat_Ranap AS lab,Utang_Jasa_Medik_Dokter_Radiologi_Ranap AS rad,Utang_Jasa_Medik_Dokter_Operasi_Ranap AS op FROM set_akun_ranap LIMIT 1");
        return new()
        {
            ["rj"] = ralan?.S("rj") ?? "", ["ri"] = ranap?.S("rj") ?? "",
            ["labrj"] = ralan?.S("lab") ?? "", ["labri"] = ranap?.S("lab") ?? "",
            ["radrj"] = ralan?.S("rad") ?? "", ["radri"] = ranap?.S("rad") ?? "",
            ["oprj"] = ralan?.S("op") ?? "", ["opri"] = ranap?.S("op") ?? "",
        };
    }

    private static readonly Dictionary<string, string> NamaRekening = new()
    {
        ["rj"] = "Utang Jasa Medik Dokter Tindakan Ralan", ["ri"] = "Utang Jasa Medik Dokter Tindakan Ranap",
        ["labrj"] = "Utang Jasa Medik Dokter Laborat Ralan", ["labri"] = "Utang Jasa Medik Dokter Laborat Ranap",
        ["radrj"] = "Utang Jasa Medik Dokter Radiologi Ralan", ["radri"] = "Utang Jasa Medik Dokter Radiologi Ranap",
        ["oprj"] = "Utang Jasa Medik Dokter Operasi Ralan", ["opri"] = "Utang Jasa Medik Dokter Operasi Ranap",
    };

    /// <summary>Jumlah per komponen sesuai kolom bayar_jm_dokter; dipakai untuk menghitung total pilihan.</summary>
    public static Dictionary<string, double> HitungKomponen(IEnumerable<(string Jenis, double Nominal)> baris)
    {
        var hasil = NamaRekening.Keys.ToDictionary(k => k, _ => 0d);
        foreach (var (jenis, nominal) in baris) hasil[Grup(jenis)] += nominal;
        return hasil;
    }

    public async Task<string> SimpanAsync(AuthenticatedUser user, DateTime tanggal, string kdDokter, string namaBayar, string keterangan, IReadOnlyList<JmKunci> pilihan)
    {
        Izin(user);
        keterangan = (keterangan ?? "").Trim();
        if (string.IsNullOrWhiteSpace(kdDokter)) throw new ArgumentException("Pilih dokter.");
        if (string.IsNullOrWhiteSpace(namaBayar)) throw new ArgumentException("Pilih akun bayar.");
        if (keterangan.Length == 0) throw new ArgumentException("Keterangan wajib diisi.");
        if (keterangan.Length > 70) throw new ArgumentException("Keterangan maksimal 70 karakter.");
        if (pilihan.Count == 0) throw new ArgumentException("Pilih jasa yang dibayar.");
        if (pilihan.Distinct().Count() != pilihan.Count) throw new ArgumentException("Ada jasa yang terpilih ganda.");
        await using var db = await Db.OpenAsync(settings);
        var nomor = "";
        await db.WithNamedLockAsync($"simrs.bayarjm.{db.Conn.Database}", "Pembayaran JM sedang disimpan oleh pengguna lain.", async () =>
        {
            await db.BeginAsync();
            var dokter = await db.FirstAsync("SELECT nm_dokter FROM dokter WHERE kd_dokter=@p0", kdDokter) ?? throw new ArgumentException("Dokter tidak ditemukan.");
            var rekBayar = await AkunBayarRekAsync(db, namaBayar);
            var rekening = await RekeningAsync(db);
            // Nominal dibaca ulang dari sumber dan harus belum pernah dibayar, bukan dipercaya dari layar.
            var baris = new List<(Kind K, JmKunci Kunci, string Jenis, double Nominal)>();
            foreach (var p in pilihan)
            {
                if (!PerId.TryGetValue(p.Kind, out var k)) throw new ArgumentException($"Jenis jasa tidak dikenal: {p.Kind}.");
                var idt = k.Idt == "0" ? "" : " AND x.id_template=@p5";
                var sql = Select(k) +
                    $" WHERE {k.DokterCol}=@p0 AND r.no_rawat=@p1 AND {k.Kode}=@p2 AND {k.Tgl}=@p3 AND {k.Jam}=@p4 AND {k.Nominal}>0{idt} AND {BelumDibayar(k)} FOR UPDATE";
                var r = (await db.QueryAsync(sql, kdDokter, p.NoRawat, p.Kode, p.Tgl, p.Jam, p.IdTemplate)).FirstOrDefault()
                    ?? throw new InvalidOperationException($"Jasa {p.NoRawat} {p.Kode} sudah dibayar atau berubah. Muat ulang daftar.");
                baris.Add((k, p, r.S("jenis"), Math.Round(r.D("nominal"), 2)));
            }
            var total = baris.Select(b => (b.Jenis, b.Nominal)).ToList();
            var komponen = HitungKomponen(total);
            var bayar = Math.Round(komponen.Values.Sum(), 2);
            if (bayar <= 0) throw new ArgumentException("Total jasa yang dibayar harus lebih dari nol.");
            foreach (var (grup, nilai) in komponen)
                if (nilai > 0 && string.IsNullOrWhiteSpace(rekening[grup]))
                    throw new InvalidOperationException($"Rekening {NamaRekening[grup]} belum diatur pada set akun.");
            nomor = await NomorAsync(db, tanggal, true);
            await db.ExecAsync("INSERT INTO bayar_jm_dokter(no_bayar,tanggal,kd_dokter,besar_bayar,nama_bayar,keterangan,rawatjalan,rawatinap,labrawatjalan,labrawatinap,radrawatjalan,radrawatinap,operasiralan,operasiranap) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13)",
                nomor, tanggal.Date, kdDokter, bayar, namaBayar, keterangan,
                komponen["rj"], komponen["ri"], komponen["labrj"], komponen["labri"], komponen["radrj"], komponen["radri"], komponen["oprj"], komponen["opri"]);
            foreach (var (k, p, _, nominal) in baris)
            {
                // Nama tabel bayar dan kolom hanya dari daftar tetap di atas, nilai lewat parameter.
                var kolom = k.BayarCols.Split(',');
                var nilai = new List<object?> { nomor, p.NoRawat, p.Kode };
                if (k.BayarTbl.StartsWith("bayar_operasi")) nilai.Add($"{p.Tgl} {p.Jam}");
                else { nilai.Add(p.Tgl); nilai.Add(p.Jam); }
                if (k.Idt != "0") nilai.Add(p.IdTemplate);
                nilai.Add(nominal);
                if (nilai.Count != kolom.Length + 1) throw new InvalidOperationException("Susunan kolom bayar tidak cocok.");
                var param = string.Join(",", Enumerable.Range(0, nilai.Count).Select(i => "@p" + i));
                await db.ExecAsync($"INSERT INTO {k.BayarTbl}(no_bayar,{k.BayarCols}) VALUES({param})", [.. nilai]);
            }
            var jurnal = new List<JurnalLine>();
            foreach (var (grup, nilai) in komponen)
                if (nilai > 0) jurnal.Add(new JurnalLine(rekening[grup], NamaRekening[grup], nilai, 0));
            jurnal.Add(new JurnalLine(rekBayar, namaBayar, 0, bayar));
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, nomor, $"PEMBAYARAN JASA MEDIS DOKTER {kdDokter} {dokter.S("nm_dokter")}, OLEH {user.KodeLegacy}", [.. jurnal]);
            await db.CommitAsync();
        });
        return nomor;
    }

    /// <summary>Batalkan satu pembayaran JM: jurnal dibalik dan jasa kembali berstatus belum dibayar (baris rincian ikut terhapus).</summary>
    public async Task BatalAsync(AuthenticatedUser user, string noBayar)
    {
        Izin(user);
        await using var db = await Db.OpenAsync(settings);
        await db.WithNamedLockAsync($"simrs.bayarjm.{db.Conn.Database}", "Pembayaran JM sedang disimpan oleh pengguna lain.", async () =>
        {
            await db.BeginAsync();
            var h = await db.FirstAsync("SELECT kd_dokter FROM bayar_jm_dokter WHERE no_bayar=@p0 FOR UPDATE", noBayar)
                ?? throw new InvalidOperationException("Pembayaran tidak ditemukan. Muat ulang daftar.");
            if (await db.CountAsync("SELECT COUNT(*) FROM pembayaran_pihak_ke3_bankmandiri WHERE nomor_pembayaran=@p0", noBayar) > 0)
                throw new InvalidOperationException("Pembayaran ini lewat Host-to-Host Bank Mandiri. Batalkan di Khanza.");
            await JurnalPoster.BalikAsync(db, noBayar, $"PEMBATALAN PEMBAYARAN JASA MEDIS DOKTER {h.S("kd_dokter")}, OLEH {user.KodeLegacy}");
            await db.ExecAsync("DELETE FROM bayar_jm_dokter WHERE no_bayar=@p0", noBayar);
            await db.CommitAsync();
        });
    }

    public async Task<List<Row>> RiwayatAsync(AuthenticatedUser user, DateTime dari, DateTime sampai, string? cari)
    {
        Izin(user);
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT b.no_bayar,b.tanggal,b.kd_dokter,d.nm_dokter,b.rawatjalan,b.rawatinap,b.labrawatjalan,b.labrawatinap,b.radrawatjalan,b.radrawatinap,
                   b.operasiralan,b.operasiranap,b.besar_bayar,b.nama_bayar,b.keterangan
            FROM bayar_jm_dokter b LEFT JOIN dokter d ON d.kd_dokter=b.kd_dokter
            WHERE b.tanggal BETWEEN @p0 AND @p1
              AND (@p2='' OR CONCAT_WS(' ',b.no_bayar,b.kd_dokter,d.nm_dokter,b.nama_bayar,b.keterangan) LIKE CONCAT('%',@p2,'%'))
            ORDER BY b.tanggal DESC,b.no_bayar DESC
            LIMIT 3000
            """, dari.Date, sampai.Date, (cari ?? "").Trim());
    }
}

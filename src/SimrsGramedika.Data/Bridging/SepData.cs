using System.Globalization;
using System.Text.Json.Nodes;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Isian SEP. Kode pilihan disimpan sebagai angka depannya ("1", "2", ...) dan kosong berarti tidak dipilih.</summary>
public sealed record SepData
{
    public string NoRawat { get; init; } = "";
    public string NoRm { get; init; } = "";
    public string Nama { get; init; } = "";
    public string Nik { get; init; } = "";
    public string NoKartu { get; init; } = "";
    public string TanggalLahir { get; init; } = "";
    public string JenisKelamin { get; init; } = "";
    public string Peserta { get; init; } = "";
    public string Status { get; init; } = "";
    public string Prb { get; init; } = "";
    public DateOnly TanggalSep { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly TanggalRujukan { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public string NoRujukan { get; init; } = "";
    public string KodePpkRujukan { get; init; } = "";
    public string NamaPpkRujukan { get; init; } = "";
    public string KodePpk { get; init; } = "";
    public string NamaPpk { get; init; } = "";

    /// <summary>"1" rawat inap, "2" rawat jalan.</summary>
    public string Jenis { get; init; } = "2";

    public string Catatan { get; init; } = "-";
    public string KodeDiagnosa { get; init; } = "";
    public string NamaDiagnosa { get; init; } = "";
    public string KodePoli { get; init; } = "";
    public string NamaPoli { get; init; } = "";
    public string Kelas { get; init; } = "3";
    public string NaikKelas { get; init; } = "";
    public string Pembiayaan { get; init; } = "";
    public string PenanggungJawab { get; init; } = "";

    /// <summary>"1" faskes 1, "2" faskes 2 (RS).</summary>
    public string AsalRujukan { get; init; } = "1";

    public bool Eksekutif { get; init; }
    public bool Cob { get; init; }
    public bool Katarak { get; init; }
    public string NoTelp { get; init; } = "";
    public string LakaLantas { get; init; } = "0";
    public DateOnly TanggalKkl { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public string KeteranganKkl { get; init; } = "";
    public string NoLp { get; init; } = "";
    public bool Suplesi { get; init; }
    public string NoSepSuplesi { get; init; } = "";
    public string KodePropinsi { get; init; } = "";
    public string NamaPropinsi { get; init; } = "";
    public string KodeKabupaten { get; init; } = "";
    public string NamaKabupaten { get; init; } = "";
    public string KodeKecamatan { get; init; } = "";
    public string NamaKecamatan { get; init; } = "";
    public string NoSkdp { get; init; } = "";
    public string KodeDpjp { get; init; } = "";
    public string NamaDpjp { get; init; } = "";
    public string TujuanKunjungan { get; init; } = "0";
    public string FlagProsedur { get; init; } = "";
    public string Penunjang { get; init; } = "";
    public string Asesmen { get; init; } = "";
    public string KodeDpjpLayan { get; init; } = "";
    public string NamaDpjpLayan { get; init; } = "";

    public bool RawatInap => Jenis == "1";

    /// <summary>Pemeriksaan sebelum terbit atau ubah, urutannya sama dengan BPJSDataSEP Khanza.</summary>
    public void Periksa(bool terbit)
    {
        static void Isi(string nama, params string[] nilai)
        {
            if (nilai.Any(string.IsNullOrWhiteSpace)) throw new InvalidOperationException($"{nama} tidak boleh kosong.");
        }
        Isi("Pasien", NoRawat, Nama);
        Isi("Nomor Kartu", NoKartu);
        Isi("PPK Rujukan", KodePpkRujukan, NamaPpkRujukan);
        Isi("PPK Pelayanan", KodePpk, NamaPpk);
        Isi("Diagnosa", KodeDiagnosa, NamaDiagnosa);
        Isi("Catatan", Catatan);
        if (terbit && !RawatInap) Isi("Poli Tujuan", KodePoli, NamaPoli);
        if (LakaLantas == "1")
        {
            Isi("Keterangan", KeteranganKkl);
            Isi("Propinsi", NamaPropinsi);
            Isi("Kabupaten", NamaKabupaten);
            Isi("Kecamatan", NamaKecamatan);
        }
        Isi("DPJP", KodeDpjp, NamaDpjp);
    }

    private static string Tgl(DateOnly t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Angka(bool v) => v ? "1" : "0";
    private static string YaTidak(bool v) => v ? "1.Ya" : "0. Tidak";

    // Nama hanya keterangan; dipotong sesuai lebar kolom agar SEP yang sudah terbit tidak gagal disimpan.
    private static string Potong(string v, int panjang) => v.Length <= panjang ? v : v[..panjang];

    internal JsonObject IsiTerbit(string petugas) => Bungkus(new()
    {
        ["noKartu"] = NoKartu, ["tglSep"] = Tgl(TanggalSep), ["ppkPelayanan"] = KodePpk, ["jnsPelayanan"] = Jenis,
        ["klsRawat"] = IsiKelas(), ["noMR"] = NoRm,
        ["rujukan"] = new JsonObject
        {
            ["asalRujukan"] = AsalRujukan, ["tglRujukan"] = Tgl(TanggalRujukan), ["noRujukan"] = NoRujukan, ["ppkRujukan"] = KodePpkRujukan,
        },
        ["catatan"] = Catatan, ["diagAwal"] = KodeDiagnosa,
        ["poli"] = new JsonObject { ["tujuan"] = KodePoli, ["eksekutif"] = Angka(Eksekutif) },
        ["cob"] = new JsonObject { ["cob"] = Angka(Cob) },
        ["katarak"] = new JsonObject { ["katarak"] = Angka(Katarak) },
        ["jaminan"] = new JsonObject { ["lakaLantas"] = LakaLantas, ["noLP"] = NoLp, ["penjamin"] = IsiPenjamin() },
        ["tujuanKunj"] = TujuanKunjungan, ["flagProcedure"] = FlagProsedur, ["kdPenunjang"] = Penunjang, ["assesmentPel"] = Asesmen,
        ["skdp"] = new JsonObject { ["noSurat"] = NoSkdp, ["kodeDPJP"] = KodeDpjp },
        ["dpjpLayan"] = KodeDpjpLayan, ["noTelp"] = NoTelp, ["user"] = petugas,
    });

    internal JsonObject IsiUbah(string noSep, string petugas) => Bungkus(new()
    {
        ["noSep"] = noSep, ["klsRawat"] = IsiKelas(), ["noMR"] = NoRm, ["catatan"] = Catatan, ["diagAwal"] = KodeDiagnosa,
        ["poli"] = new JsonObject { ["tujuan"] = KodePoli, ["eksekutif"] = Angka(Eksekutif) },
        ["cob"] = new JsonObject { ["cob"] = Angka(Cob) },
        ["katarak"] = new JsonObject { ["katarak"] = Angka(Katarak) },
        ["jaminan"] = new JsonObject { ["lakaLantas"] = LakaLantas, ["penjamin"] = IsiPenjamin() },
        ["dpjpLayan"] = KodeDpjpLayan, ["noTelp"] = NoTelp, ["user"] = petugas,
    });

    internal static JsonObject Bungkus(JsonObject tSep) => new() { ["request"] = new JsonObject { ["t_sep"] = tSep } };

    private JsonObject IsiKelas() => new()
    {
        ["klsRawatHak"] = Kelas, ["klsRawatNaik"] = NaikKelas, ["pembiayaan"] = Pembiayaan, ["penanggungJawab"] = PenanggungJawab,
    };

    private JsonObject IsiPenjamin() => new()
    {
        ["tglKejadian"] = LakaLantas == "0" ? "" : Tgl(TanggalKkl), ["keterangan"] = KeteranganKkl,
        ["suplesi"] = new JsonObject
        {
            ["suplesi"] = Angka(Suplesi), ["noSepSuplesi"] = NoSepSuplesi,
            ["lokasiLaka"] = new JsonObject { ["kdPropinsi"] = KodePropinsi, ["kdKabupaten"] = KodeKabupaten, ["kdKecamatan"] = KodeKecamatan },
        },
    };

    /// <summary>Kolom yang boleh berubah lewat Ganti.</summary>
    internal (string Kolom, object? Nilai)[] KolomUbah(string petugas) =>
    [
        ("no_rawat", NoRawat), ("catatan", Catatan), ("diagawal", KodeDiagnosa), ("nmdiagnosaawal", Potong(NamaDiagnosa, 400)),
        ("kdpolitujuan", KodePoli), ("nmpolitujuan", Potong(NamaPoli, 50)), ("klsrawat", Kelas), ("klsnaik", NaikKelas),
        ("pembiayaan", Pembiayaan), ("pjnaikkelas", PenanggungJawab), ("lakalantas", LakaLantas), ("user", petugas),
        ("nomr", NoRm), ("nama_pasien", Potong(Nama, 100)), ("tanggal_lahir", TanggalLahir.Length == 0 ? null : TanggalLahir),
        ("peserta", Potong(Peserta, 100)), ("jkel", JenisKelamin.Length == 0 ? null : JenisKelamin),
        ("eksekutif", YaTidak(Eksekutif)), ("cob", YaTidak(Cob)), ("notelep", NoTelp), ("katarak", YaTidak(Katarak)),
        ("tglkkl", LakaLantas == "0" ? "0000-00-00" : Tgl(TanggalKkl)), ("keterangankkl", KeteranganKkl),
        ("suplesi", YaTidak(Suplesi)), ("no_sep_suplesi", NoSepSuplesi), ("kdprop", KodePropinsi), ("nmprop", Potong(NamaPropinsi, 50)),
        ("kdkab", KodeKabupaten), ("nmkab", Potong(NamaKabupaten, 50)), ("kdkec", KodeKecamatan), ("nmkec", Potong(NamaKecamatan, 50)),
        ("kddpjplayanan", KodeDpjpLayan), ("nmdpjplayanan", Potong(NamaDpjpLayan, 100)),
    ];

    internal (string Kolom, object? Nilai)[] KolomBaru(string noSep, string petugas) =>
    [
        ("no_sep", noSep), .. KolomUbah(petugas),
        ("tglsep", Tgl(TanggalSep)), ("tglrujukan", Tgl(TanggalRujukan)), ("no_rujukan", NoRujukan), ("kdppkrujukan", KodePpkRujukan),
        ("nmppkrujukan", Potong(NamaPpkRujukan, 200)), ("kdppkpelayanan", KodePpk), ("nmppkpelayanan", Potong(NamaPpk, 200)),
        ("jnspelayanan", Jenis), ("no_kartu", NoKartu),
        // Rawat jalan langsung dianggap pulang pada tanggal SEP, seperti Khanza.
        ("tglpulang", RawatInap ? "0000-00-00 00:00:00" : Tgl(TanggalSep)),
        ("asal_rujukan", AsalRujukan == "2" ? "2. Faskes 2(RS)" : "1. Faskes 1"),
        ("noskdp", NoSkdp), ("kddpjp", KodeDpjp), ("nmdpdjp", Potong(NamaDpjp, 100)), ("tujuankunjungan", TujuanKunjungan),
        ("flagprosedur", FlagProsedur), ("penunjang", Penunjang), ("asesmenpelayanan", Asesmen),
    ];
}

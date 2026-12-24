using System.Globalization;
using static SimrsGramedika.Data.Bridging.JenisIsian;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Layar baca data BPJS menurut tile Menu L. Alamat dan kolom mengikuti kelas bridging Khanza yang disebut di komentar.</summary>
public static class BpjsSpecs
{
    private static readonly IsianBpjs NoKartu = new("nokartu", "No. Kartu");
    private static readonly IsianBpjs NoRujukan = new("norujukan", "No. Rujukan");
    private static readonly IsianBpjs Tgl = new("tanggal", "Tanggal", Tanggal);
    private static readonly IsianBpjs Dari = new("dari", "Tanggal", Tanggal);
    private static readonly IsianBpjs Sampai = new("sampai", "s/d", Tanggal);

    private static string Pelayanan(string v) => v switch { "1" => "Rawat Inap", "2" => "Rawat Jalan", _ => v };
    private static string Kelamin(string v) => v switch { "L" => "Laki-Laki", "P" => "Perempuan", _ => v };
    private static string Uang(string v) =>
        double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var n) ? n.ToString("N0", CultureInfo.GetCultureInfo("id-ID")) : v;

    private static KolomBpjs[] Peserta(string awal) =>
    [
        new(awal + "nama", "Nama Pasien"), new(awal + "nik", "NIK"), new(awal + "noKartu", "No.Kartu"),
        new(awal + "mr.noMR", "Nomor RM"), new(awal + "mr.noTelepon", "Nomor Telp"),
        new(awal + "sex", "Jenis Kelamin", Kelamin), new(awal + "tglLahir", "Tgl. Lahir"),
        new(awal + "umur.umurSekarang", "Umur Sekarang"), new(awal + "umur.umurSaatPelayanan", "Umur Saat Pelayanan"),
        new($"{awal}statusPeserta.kode|{awal}statusPeserta.keterangan", "Status Peserta"),
        new($"{awal}jenisPeserta.kode|{awal}jenisPeserta.keterangan", "Jenis Peserta"),
        new($"{awal}hakKelas.kode|{awal}hakKelas.keterangan", "Hak Kelas"),
        new($"{awal}provUmum.kdProvider|{awal}provUmum.nmProvider", "Provider"), new(awal + "pisa", "Pisa"),
        new(awal + "tglCetakKartu", "Tgl. Cetak Kartu"), new(awal + "tglTAT", "Tgl. TAT"), new(awal + "tglTMT", "Tgl. TMT"),
        new(awal + "informasi.dinsos", "Dinsos"), new(awal + "informasi.noSKTM", "No.SKTM"),
        new(awal + "informasi.prolanisPRB", "Prolanis PRB"),
        new(awal + "cob.nmAsuransi", "COB Nama Asuransi"), new(awal + "cob.noAsuransi", "COB No. Asuransi"),
        new(awal + "cob.tglTAT", "COB Tanggal TAT"), new(awal + "cob.tglTMT", "COB Tanggal TMT"),
    ];

    private static readonly KolomBpjs[] KolomRujukan =
    [
        new("noKunjungan", "No.Kunjungan"), new("tglKunjungan", "Tanggal Kunjungan"),
        new("diagnosa.kode|diagnosa.nama", "Diagnosa"), new("keluhan", "Keluhan"),
        new("pelayanan.kode|pelayanan.nama", "Pelayanan"), new("poliRujukan.kode|poliRujukan.nama", "Poli Rujukan"),
        new("provPerujuk.kode|provPerujuk.nama", "Provider Perujuk"), .. Peserta("peserta."),
    ];

    private static BpjsSpec DataPeserta(string judul, IsianBpjs isian, string jalur) =>
        new(judul, [isian, new("tanggal", "Tgl. SEP", Tanggal)], [(jalur, "")], "peserta", Peserta(""))
        { Tegak = true, Keterangan = "Cek kepesertaan. Penerbitan SEP ada di Data Bridging SEP VClaim." };

    private static BpjsSpec Rujukan(string judul, IsianBpjs isian, string jalur) =>
        new(judul, [isian], [(jalur, "")], "rujukan", KolomRujukan) { Tegak = true };

    private static BpjsSpec Referensi(string judul, string nama, string daftar, IsianBpjs[] isian, params string[] jalur) =>
        new(judul, isian, jalur.Select(j => (j, "")).ToArray(), daftar, [new("kode", "Kode " + nama), new("nama", "Nama " + nama)]);

    /// <summary>Rujukan milik satu kartu untuk mengisi form SEP (BPJSCekRiwayatRujukanTerakhir).</summary>
    public static readonly BpjsSpec RujukanSep = new("Riwayat Rujukan", [NoKartu],
        [("/Rujukan/List/Peserta/{nokartu}", "PCare"), ("/Rujukan/RS/List/Peserta/{nokartu}", "RS")], "rujukan",
        [new("noKunjungan", "No.Rujukan"), new("tglKunjungan", "Tgl.Rujukan"), new("#", "Asal"), new("diagnosa.kode", "Kode ICD"),
         new("diagnosa.nama", "Diagnosa"), new("poliRujukan.kode", "Kode Poli"), new("poliRujukan.nama", "Poli Rujukan"),
         new("provPerujuk.kode", "Kode Perujuk"), new("provPerujuk.nama", "Perujuk")]);

    public static readonly IReadOnlyDictionary<string, BpjsSpec> Tiles = new Dictionary<string, BpjsSpec>
    {
        // BPJSAntreanPerTanggal, AplicareCekReferensiKamar
        ["btnBPJSAntreanPerTanggalMobileJKN"] = new("Antrean Per Tanggal Mobile JKN", [new("tanggal", "Tanggal", Tanggal)],
            [("/antrean/pendaftaran/tanggal/{tanggal}", "")], "",
            [new("kodebooking", "Kode Booking"), new("tanggal", "Tanggal"), new("kodepoli", "Kode Poli"), new("kodedokter", "Kode Dokter"),
             new("jampraktek", "Jam Praktek"), new("nik", "NIK"), new("nokapst", "No.Kartu"), new("nohp", "No.HP"), new("norekammedis", "No.RM"),
             new("jeniskunjungan", "Jenis Kunjungan"), new("nomorreferensi", "No.Referensi"), new("sumberdata", "Sumber Data"),
             new("ispeserta", "Peserta"), new("noantrean", "No.Antrean"), new("status", "Status")])
            { Layanan = LayananBpjs.MobileJkn },
        ["btnAplicareReferensiKamar"] = new("Referensi Kamar Aplicare", [], [("/rest/ref/kelas", "")], "list",
            [new("kodekelas", "Kode Kelas"), new("namakelas", "Nama Kelas")]) { Layanan = LayananBpjs.Aplicare },
        // BPJSCekDetailSEP2
        ["btnCekSEP"] = new("Cek Nomor SEP", [new("nosep", "No. SEP")], [("/SEP/{nosep}", "")], "",
            [new("noSep", "Nomor SEP"), new("tglSep", "Tanggal SEP"), new("jnsPelayanan", "Jenis Pelayanan"), new("kelasRawat", "Kelas Rawat"),
             new("diagnosa", "Diagnosa"), new("noRujukan", "Nomor Rujukan"), new("poli", "Poli/Unit/Spesialis"),
             new("poliEksekutif", "Poli Eksekutif", v => v switch { "0" => "0. Tidak", "1" => "1.Ya", _ => v }), new("catatan", "Catatan"),
             new("penjamin", "Penjamin"), new("kdStatusKecelakaan|nmstatusKecelakaan", "Status Kecelakaan"),
             new("lokasiKejadian.kdKec", "Kode Kecamatan"), new("lokasiKejadian.kdKab", "Kode Kabupaten"), new("lokasiKejadian.kdProp", "Kode Propinsi"),
             new("lokasiKejadian.ketKejadian", "Keterangan Kejadian"), new("lokasiKejadian.lokasi", "Lokasi"),
             new("lokasiKejadian.tglKejadian", "Tanggal Kejadian"), new("dpjp.kdDPJP|dpjp.nmDPJP", "Dokter Penanggung Jawab"),
             new("peserta.asuransi", "Asuransi"), new("peserta.hakKelas", "Hak Kelas"), new("peserta.jnsPeserta", "Jenis Peserta"),
             new("peserta.kelamin", "Jenis Kelamin", Kelamin), new("peserta.nama", "Nama Peserta"), new("peserta.noKartu", "Nomor Kartu"),
             new("peserta.noMr", "Nomor RM"), new("peserta.tglLahir", "Tanggal Lahir"), new("kontrol.kdDokter", "Kode Dokter Kontrol"),
             new("kontrol.nmDokter", "Nama Dokter Kontrol"), new("kontrol.noSurat", "Nomor Surat Kontrol")])
            { Tegak = true },
        // BPJSCekNoKartu, BPJSCekNIK
        ["btnCekBPJSKartu"] = DataPeserta("Cek No.Kartu VClaim", NoKartu, "/Peserta/nokartu/{nokartu}/tglSEP/{tanggal}"),
        ["btnCekBPJSNik"] = DataPeserta("Cek NIK VClaim", new("nik", "NIK"), "/Peserta/nik/{nik}/tglSEP/{tanggal}"),
        // BPJSCekRiwayatRujukanPCare/RS, BPJSCekNoRujukanPCare/RS, BPJSCekRujukanKartuPCare/RS
        ["btnCekBPJSRiwayatRujukanPCare"] = Rujukan("Riwayat Rujukan PCare di VClaim", NoKartu, "/Rujukan/List/Peserta/{nokartu}"),
        ["btnCekBPJSRiwayatRujukanRS"] = Rujukan("Riwayat Rujukan RS di VClaim", NoKartu, "/Rujukan/RS/List/Peserta/{nokartu}"),
        ["btnCekBPJSNomorRujukanPCare"] = Rujukan("Cek No.Rujukan PCare di VClaim", NoRujukan, "/Rujukan/{norujukan}"),
        ["btnCekBPJSNomorRujukanRS"] = Rujukan("Cek No.Rujukan RS di VClaim", NoRujukan, "/Rujukan/RS/{norujukan}"),
        ["btnCekBPJSRujukanKartuPCare"] = Rujukan("Cek Rujukan Kartu PCare di VClaim", NoKartu, "/Rujukan/Peserta/{nokartu}"),
        ["btnCekBPJSRujukanKartuRS"] = Rujukan("Cek Rujukan Kartu RS di VClaim", NoKartu, "/Rujukan/RS/Peserta/{nokartu}"),
        // BPJSCekTanggalRujukan: tab PCare dan RS digabung, dibedakan kolom Asal.
        ["btnCekBPJSTanggalRujukan"] = new("Tanggal Rujukan di VClaim", [Tgl],
            [("/Rujukan/List/TglRujukan/{tanggal}", "PCare"), ("/Rujukan/RS/List/TglRujukan/{tanggal}", "RS")], "rujukan",
            [new("#", "Asal"), new("no_rkm_medis", "No.M.R"), new("status_pasien", "Status Pasien"), new("no_sep", "SEP Terbit"), .. KolomRujukan])
            { RujukanLokal = true },
        // BPJSHistoriPelayanan
        ["btnBPJSHistoriPelayanan"] = new("Histori Pelayanan BPJS", [NoKartu, Dari, Sampai],
            [("/monitoring/HistoriPelayanan/NoKartu/{nokartu}/tglMulai/{dari}/tglAkhir/{sampai}", "")], "histori",
            [new("diagnosa", "Diagnosa"), new("jnsPelayanan", "Jenis Pelayanan", Pelayanan), new("kelasRawat", "Kelas Rawat"),
             new("namaPeserta", "Nama Peserta"), new("noKartu", "No.Kartu"), new("noSep", "No.SEP"), new("noRujukan", "No.Rujukan"),
             new("poli", "Poli"), new("ppkPelayanan", "PPK Pelayanan"), new("tglPlgSep", "Pulang SEP"), new("tglSep", "Tgl.SEP")]),
        // BPJSCekReferensi*
        ["btnCekBPJSDiagnosa"] = Referensi("Referensi Diagnosa VClaim", "Penyakit", "diagnosa", [new("cari", "Kode/Nama Penyakit")], "/referensi/diagnosa/{cari}"),
        ["btnCekBPJSPoli"] = Referensi("Referensi Poli VClaim", "Poli", "poli", [new("cari", "Kode/Nama Poli")], "/referensi/poli/{cari}"),
        ["btnCekBPJSFaskes"] = Referensi("Referensi Faskes VClaim", "Faskes", "faskes", [new("cari", "Kode/Nama Faskes")],
            "/referensi/faskes/{cari}/1", "/referensi/faskes/{cari}/2"),
        ["btnCekReferensiProsedurBPJS"] = Referensi("Referensi Prosedur VClaim", "Prosedur", "procedure", [new("cari", "Kode/Nama Prosedur")], "/referensi/procedure/{cari}"),
        ["btnCekReferensiKelasRawatBPJS"] = Referensi("Referensi Kelas Rawat VClaim", "Kelas", "list", [], "/referensi/kelasrawat"),
        ["btnCekReferensiDokterBPJS"] = Referensi("Referensi Dokter VClaim", "Dokter", "list", [new("cari", "Nama Dokter")], "/referensi/dokter/{cari}"),
        ["btnCekReferensiSpesialistikBPJS"] = Referensi("Referensi Spesialistik VClaim", "Spesialistik", "list", [], "/referensi/spesialistik"),
        ["btnCekReferensiRuangRawatBPJS"] = Referensi("Referensi Ruang Rawat VClaim", "Ruang", "list", [], "/referensi/ruangrawat"),
        ["btnCekReferensiCaraKeluarBPJS"] = Referensi("Referensi Cara Keluar VClaim", "Cara Keluar", "list", [], "/referensi/carakeluar"),
        ["btnCekReferensiPascaPulangBPJS"] = Referensi("Referensi Pasca Pulang VClaim", "Pasca Pulang", "list", [], "/referensi/pascapulang"),
        ["btnCekReferensiPropinsiBPJS"] = Referensi("Referensi Propinsi VClaim", "Propinsi", "list", [], "/referensi/propinsi"),
        ["btnCekReferensiKabupatenBPJS"] = Referensi("Referensi Kabupaten VClaim", "Kabupaten", "list", [new("propinsi", "Kode Propinsi")], "/referensi/kabupaten/propinsi/{propinsi}"),
        ["btnCekReferensiKecamatanBPJS"] = Referensi("Referensi Kecamatan VClaim", "Kecamatan", "list", [new("kabupaten", "Kode Kabupaten")], "/referensi/kecamatan/kabupaten/{kabupaten}"),
        ["btnCekReferensiDokterDPJPBPJS"] = new("Referensi Dokter DPJP VClaim", [new("spesialis", "Kode Spesialis"), Tgl],
            [("/referensi/dokter/pelayanan/1/tglPelayanan/{tanggal}/Spesialis/{spesialis}", "Rawat Inap"),
             ("/referensi/dokter/pelayanan/2/tglPelayanan/{tanggal}/Spesialis/{spesialis}", "Rawat Jalan")], "list",
            [new("kode", "Kode Dokter"), new("nama", "Nama Dokter"), new("#", "Pelayanan")]),
        ["btnBPJSReferensiDiagnosaPRB"] = Referensi("Referensi Diagnosa PRB VClaim", "Diagnosa", "list", [], "/referensi/diagnosaprb"),
        ["btnBPJSReferensiObatPRB"] = Referensi("Referensi Obat PRB VClaim", "Obat", "list", [new("cari", "Nama Obat")], "/referensi/obatprb/{cari}"),
        // BPJSPotensiPRB
        ["btnBPJSPotensiPRB"] = new("Potensi PRB di VClaim", [new("tahun", "Tahun", Tahun), new("bulan", "Bulan", Bulan)],
            [("/prbpotensi/tahun/{tahun}/bulan/{bulan}", "")], "list",
            [new("NamaPeserta", "Nama Peserta"), new("NomorKartu", "Nomor Kartu"), new("NOSEP", "No.SEP"), new("TanggalPelayanan", "Tgl.Pelayanan"),
             new("DiagnosaPotensiPRB", "Diagnosa Potensi PRB"), new("KategoriPenyakitPRB", "Kategori Penyakit PRB")]),
        // BPJSCekSuplesiJasaRaharja, BPJSCekDataIndukKecelakaan, BPJSCekKlaimJasaRaharja
        ["btnBPJSSuplesiJasaRaharja"] = new("Suplesi Jasa Raharja di VClaim", [NoKartu, Tgl],
            [("/sep/JasaRaharja/Suplesi/{nokartu}/tglPelayanan/{tanggal}", "")], "jaminan",
            [new("noRegister", "No.Registrasi"), new("noSep", "No.SEP"), new("noSepAwal", "No.SEP Awal"), new("noSuratJaminan", "No.Surat Jaminan"),
             new("tglKejadian", "Tgl.Kejadian"), new("tglSep", "Tgl.SEP")]),
        ["btnBPJSDataIndukKecelakaan"] = new("Data Induk Kecelakaan VClaim", [NoKartu], [("/sep/KllInduk/List/{nokartu}", "")], "list",
            [new("noSEP", "No.SEP"), new("tglKejadian", "Tgl.Kejadian"), new("ppkPelSEP", "PPK Pelayanan"), new("kdProp", "Kode Prop"),
             new("kdKab", "Kode Kab"), new("kdKec", "Kode Kec"), new("ketKejadian", "Keterangan Kejadian"), new("noSEPSuplesi", "No.SEP Suplesi")]),
        ["btnBPJSKlaimJasaRaharja"] = new("Klaim Jaminan Jasa Raharja VClaim", [Dari, Sampai],
            [("/monitoring/JasaRaharja/JnsPelayanan/2/tglMulai/{dari}/tglAkhir/{sampai}", "Ralan"),
             ("/monitoring/JasaRaharja/JnsPelayanan/1/tglMulai/{dari}/tglAkhir/{sampai}", "Ranap")], "jaminan",
            [new("sep.noSEP", "No.SEP"), new("sep.tglSEP", "Tgl.SEP"), new("sep.tglPlgSEP", "Tgl.Pulang"), new("sep.noMr", "No.R.M."),
             new("#", "Jenis Pelayanan"), new("sep.poli", "Poli"), new("sep.diagnosa", "Diagnosa"), new("sep.peserta.noKartu", "No.Kartu"),
             new("sep.peserta.nama", "Nama Pasien"), new("jasaRaharja.tglKejadian", "Tgl.Kejadian"), new("jasaRaharja.noRegister", "No.Register"),
             new("jasaRaharja.ketStatusDijamin", "Status Dijamin"), new("jasaRaharja.ketStatusDikirim", "Status Dikirim"),
             new("jasaRaharja.biayaDijamin", "Biaya Dijamin", Uang), new("jasaRaharja.plafon", "Plafon", Uang),
             new("jasaRaharja.jmlDibayar", "Jumlah Dibayar", Uang), new("jasaRaharja.resultsJasaRaharja", "Result")]),
        // BPJSCekDataSEPInternal
        ["btnBPJSDataSEPInternal"] = new("Data SEP Internal VClaim", [new("nosep", "No. SEP")], [("/SEP/Internal/{nosep}", "")], "list",
            [new("tujuanrujuk", "Kode P.R."), new("nmtujuanrujuk", "Nama Poli Rujukan"), new("nmpoliasal", "Poli Asal"), new("tglrujukinternal", "Tgl.Rujuk"),
             new("nosep", "No.SEP"), new("nosepref", "No.SEP Referensi"), new("ppkpelsep", "PPK Pelayanan"), new("nokapst", "No.Kartu"),
             new("tglsep", "Tanggal SEP"), new("nosurat", "No.Surat"), new("flaginternal", "Flag Internal"), new("kdpoliasal", "Kode Poli Asal"),
             new("kdpolituj", "Kode Poli Tujuan"), new("kdpenunjang", "Kode Penunjang"), new("nmpenunjang", "Nama Penunjang"), new("diagppk", "Diagnosa PPK"),
             new("kddokter", "Kode Dokter"), new("nmdokter", "Nama Dokter"), new("flagprosedur", "Flag Prosedur"), new("opsikonsul", "Opsi Konsul"),
             new("flagsep", "Flag SEP"), new("fuser", "FUser"), new("fdate", "FDate"), new("nmdiag", "Nama Diagnosa")])
            { Keterangan = "Hapus SEP internal ada di Data Bridging SEP VClaim, tab Data SEP Internal." },
        // BPJSDataFingerPrintPasien
        ["btnBPJSPasienFinger"] = new("Pasien Finger Print VClaim", [Tgl], [("/SEP/FingerPrint/List/Peserta/TglPelayanan/{tanggal}", "")], "list",
            [new("noKartu", "No.Kartu"), new("noSEP", "No.SEP")]),
        // BPJSCekReferensi*HFIS, memakai kredensial Mobile JKN
        ["btnBPJSReferensiPoliHFIS"] = new("Referensi Poli HFIS", [], [("/ref/poli", "")], "",
            [new("kdpoli", "Kode Poli"), new("nmpoli", "Nama Poli"), new("kdsubspesialis", "Kode Subspesialis"), new("nmsubspesialis", "Nama Subspesialis")])
            { Layanan = LayananBpjs.MobileJkn },
        ["btnBPJSReferensiDokterHFIS"] = new("Referensi Dokter HFIS", [], [("/ref/dokter", "")], "",
            [new("kodedokter", "Kode Dokter"), new("namadokter", "Nama Dokter")]) { Layanan = LayananBpjs.MobileJkn },
        ["btnBPJSReferensiJadwalHFIS"] = new("Referensi Jadwal HFIS", [new("poli", "Kode Poli"), Tgl], [("/jadwaldokter/kodepoli/{poli}/tanggal/{tanggal}", "")], "",
            [new("kodesubspesialis", "Kode Subspesialis"), new("namasubspesialis", "Nama Subspesialis"), new("kodepoli", "Kode Poli"), new("namapoli", "Nama Poli"),
             new("kodedokter", "Kode Dokter"), new("namadokter", "Nama Dokter"), new("hari", "Hari"), new("namahari", "Nama Hari"), new("libur", "Libur"),
             new("jadwal", "Jadwal"), new("kapasitaspasien", "Kapasitas")])
            { Layanan = LayananBpjs.MobileJkn, Keterangan = "Ubah jadwal ke HFIS belum tersedia di layar ini." },
    };
}

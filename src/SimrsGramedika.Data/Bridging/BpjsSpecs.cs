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

    private static KolomBpjs[] Kolom(string[] k) => k.Select(x => x.Split(':', 2)).Select(x => new KolomBpjs(x[0], x[1])).ToArray();

    private static BpjsSpec Satu(LayananBpjs layanan, string judul, IsianBpjs[] isian, string jalur, string daftar, string[] kolom) =>
        new(judul, isian, [(jalur, "")], daftar, Kolom(kolom)) { Layanan = layanan };

    private static BpjsSpec Apotek(string judul, IsianBpjs[] isian, string jalur, string daftar, params string[] kolom) =>
        Satu(LayananBpjs.Apotek, judul, isian, jalur, daftar, kolom);

    private static BpjsSpec Pcare(string judul, IsianBpjs[] isian, string jalur, params string[] kolom) =>
        Satu(LayananBpjs.PCare, judul, isian, jalur, "list", kolom);

    private static BpjsSpec Fktp(string judul, IsianBpjs[] isian, string jalur, params string[] kolom) =>
        Satu(LayananBpjs.Fktp, judul, isian, jalur, "list", kolom);

    private static BpjsSpec Faskes(string judul, IsianBpjs[] isian, string jalur) => Pcare(judul, isian, jalur, "kdppk:Kode PPK",
        "nmppk:Nama PPK", "alamatPpk:Alamat", "telpPpk:Telepon", "kelas:Kelas", "nmkc:Kantor Cabang", "distance:Jarak", "jadwal:Jadwal",
        "jmlRujuk:Jml. Rujuk", "kapasitas:Kapasitas", "persentase:Persentase");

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
        // ApotekBPJSCek*, PCareCek*, MobileJKNFKTPReferensi*
        ["btnBPJSReferensiDPHOApotek"] = Apotek("Referensi DPHO Apotek BPJS", [], "/referensi/dpho",
            "list", "kodeobat:Kode Obat", "namaobat:Nama Obat", "generik:Generik", "restriksi:Restriksi", "prb:PRB", "kronis:Kronis",
            "kemo:Kemo", "harga:Harga", "aktif:Aktif", "sedia:Sedia", "stok:Stok"),
        ["btnBPJSReferensiPoliApotek"] = Apotek("Referensi Poli Apotek BPJS", [new("cari", "Kode/Nama Poli")], "/referensi/poli/{cari}",
            "list", "kode:Kode", "nama:Nama"),
        ["btnBPJSReferensiFaskesApotek"] = Apotek("Referensi Faskes Apotek BPJS",
            [new("jenis", "Jenis", Pilihan, "1=Faskes 1", "2=Faskes 2/RS"), new("cari", "Nama Faskes")], "/referensi/ppk/{jenis}/{cari}",
            "list", "kode:Kode", "nama:Nama"),
        ["btnBPJSReferensiSpesialistikApotek"] = Apotek("Referensi Spesialistik Apotek BPJS", [], "/referensi/spesialistik",
            "list", "kode:Kode", "nama:Nama"),
        ["btnBPJSReferensiSettingPPKApotek"] = Apotek("Referensi Setting PPK Apotek BPJS", [new("cari", "Kode PPK Apotek")],
            "/referensi/settingppk/read/{cari}", "", "kode:Kode", "namaapoteker:Apoteker", "namakepala:Kepala", "jabatankepala:Jabatan",
            "nipkepala:NIP Kepala", "siup:SIUP", "alamat:Alamat", "kota:Kota", "namaverifikator:Verifikator", "nppverifikator:NPP",
            "namapetugasapotek:Petugas", "nippetugasapotek:NIP Petugas", "checkstock:Cek Stok") with { Tegak = true },
        ["btnBPJSReferensiObatApotek"] = Apotek("Referensi Obat Apotek BPJS",
            [new("jenis", "Jenis", Pilihan, "1=Obat PRB", "2=Obat Kronis Belum Stabil", "3=Obat Kemoterapi"), Tgl, new("cari", "Nama Obat")],
            "/referensi/obat/{jenis}/{tanggal}/{cari}", "list", "kode:Kode", "nama:Nama", "harga:Harga"),
        ["btnBPJSKunjunganSEPApotek"] = Apotek("Pencarian SEP Apotek BPJS", [new("cari", "No. SEP")], "/sep/{cari}", "",
            "noSep:No.SEP", "faskesasalresep:Kode Faskes Asal", "nmfaskesasalresep:Faskes Asal", "nokartu:No.Kartu", "namapeserta:Peserta",
            "jnskelamin:J.K.", "tgllhr:Tgl.Lahir", "pisat:Pisat", "kdjenispeserta:Kode Jenis", "nmjenispeserta:Jenis Peserta",
            "kodebu:Kode BU", "namabu:Badan Usaha", "tglsep:Tgl.SEP", "tglplgsep:Pulang", "jnspelayanan:Pelayanan", "nmdiag:Diagnosa",
            "poli:Poli", "flagprb:PRB", "namaprb:Nama PRB", "kodedokter:Kode Dokter", "namadokter:Dokter") with { Tegak = true },
        ["btnBPJSMonitoringKlaimApotek"] = Apotek("Monitoring Klaim Apotek BPJS",
            [new("bulan", "Bulan", Bulan), new("tahun", "Tahun", Tahun),
             new("jenis", "Jenis", Pilihan, "0=Semua", "1=Obat PRB", "2=Obat Kronis Belum Stabil", "3=Obat Kemoterapi"),
             new("status", "Status", Pilihan, "0=Belum diverifikasi", "1=Sudah Verifikasi")],
            "/monitoring/klaim/{bulan}/{tahun}/{jenis}/{status}", "listsep", "nosepapotek:No.SEP Apotek", "nosepaasal:No.SEP Asal",
            "nokartu:No.Kartu", "namapeserta:Peserta", "noresep:No.Resep", "nmjnsobat:Jenis Obat", "tglpelayanan:Tgl.Pelayanan",
            "biayapengajuan:Pengajuan", "biayasetujui:Disetujui"),
        ["btnBPJSRiwayatPelayananObatApotek"] = Apotek("Riwayat Pelayanan Obat Apotek BPJS", [NoKartu, Dari, Sampai],
            "/riwayatobat/{dari}/{sampai}/{nokartu}", "list.history", "nosjp:No.SJP", "tglpelayanan:Tgl.Pelayanan", "noresep:No.Resep",
            "kodeobat:Kode Obat", "namaobat:Nama Obat", "jmlobat:Jumlah"),
        ["btnBPJSRekapPesertaPRBObatApotek"] = Apotek("Rekap Peserta PRB Apotek BPJS", [new("tahun", "Tahun", Tahun), new("bulan", "Bulan", Bulan)],
            "/Prb/rekappeserta/tahun/{tahun}/bulan/{bulan}", "list", "No:No.", "NamaPeserta:Peserta", "NomorKaPst:No.Kartu", "Alamat:Alamat",
            "TglSRB:Tgl.SRB", "Diagnosa:Diagnosa", "Obat:Obat", "DPJP:DPJP", "AsalFaskes:Asal Faskes"),

        // PCareCekKartu (pendaftarannya di menu Pendaftaran PCare), BPJSCekSKDP (pencarian surat kontrol).
        ["btnPCareCekKartu"] = Pcare("Cek Kartu PCare", [NoKartu], "/peserta/{nokartu}", "noKartu:No.Kartu", "nama:Nama", "sex:J.K.",
            "tglLahir:Tgl.Lahir", "noKTP:NIK", "noHP:No. HP", "aktif:Aktif", "ketAktif:Keterangan", "hubunganKeluarga:Hubungan",
            "kdProviderPst.kdProvider|kdProviderPst.nmProvider:Provider", "jnsKelas.nama:Kelas", "jnsPeserta.nama:Jenis Peserta",
            "golDarah:Gol. Darah", "pstProl:Prolanis", "pstPrb:PRB", "tunggakan:Tunggakan") with { Daftar = "", Tegak = true },
        ["btnCekBPJSSKDP"] = new("Cek SKDP VClaim", [new("nosurat", "No. SKDP/Surat Kontrol")],
            [("/RencanaKontrol/noSuratKontrol/{nosurat}", "")], "",
            [new("noSuratKontrol", "No. Surat"), new("tglRencanaKontrol", "Rencana Kontrol"), new("tglTerbit", "Tgl. Terbit"),
             new("jnsKontrol", "Jenis"), new("poliTujuan|namaPoliTujuan", "Poli Tujuan"), new("kodeDokter|namaDokter", "Dokter"),
             new("sep.noSep", "No. SEP Asal"), new("sep.tglSep", "Tgl. SEP"), new("sep.jnsPelayanan", "Pelayanan"), new("sep.diagnosa", "Diagnosa"),
             new("sep.peserta.noKartu", "No.Kartu"), new("sep.peserta.nama", "Peserta"), new("sep.peserta.tglLahir", "Tgl.Lahir", null)])
            { Tegak = true },
        ["btnCekPCareDiagnosa"] = Pcare("Referensi Diagnosa PCare", [new("cari", "Kode/Nama Penyakit")], "/diagnosa/{cari}/0/500",
            "kdDiag:Kode", "nmDiag:Nama", "nonSpesialis:Non Spesialis"),
        ["btnCekPCareKesadaran"] = Pcare("Referensi Kesadaran PCare", [], "/kesadaran", "kdSadar:Kode", "nmSadar:Nama"),
        ["btnPCareReferensiDokter"] = Pcare("Referensi Dokter PCare", [], "/dokter/0/500", "kdDokter:Kode", "nmDokter:Nama"),
        ["btnPCareReferensiPoli"] = Pcare("Referensi Poli PCare", [], "/poli/fktp/0/500", "kdPoli:Kode", "nmPoli:Nama"),
        ["btnPCareReferensiProvider"] = Pcare("Referensi Provider PCare", [], "/provider/0/10000", "kdProvider:Kode", "nmProvider:Nama"),
        ["btnPCareReferensiStatusPulang"] = Pcare("Referensi Status Pulang PCare",
            [new("inap", "Rawat Inap", Pilihan, "false=Tidak", "true=Ya")], "/statuspulang/rawatInap/{inap}",
            "kdStatusPulang:Kode", "nmStatusPulang:Nama"),
        ["btnPCareReferensiSpesialis"] = Pcare("Referensi Spesialis PCare", [], "/spesialis", "kdSpesialis:Kode", "nmSpesialis:Nama"),
        ["btnPCareReferensiSubspesialis"] = Pcare("Referensi Subspesialis PCare", [new("kode", "Kode Spesialis")],
            "/spesialis/{kode}/subspesialis", "kdSubSpesialis:Kode", "nmSubSpesialis:Nama"),
        ["btnPCareReferensiSarana"] = Pcare("Referensi Sarana PCare", [], "/spesialis/sarana", "kdSarana:Kode", "nmSarana:Nama"),
        ["btnPCareReferensiKhusus"] = Pcare("Referensi Khusus PCare", [], "/spesialis/khusus", "kdKhusus:Kode", "nmKhusus:Nama"),
        ["btnPCareReferensiAlergi"] = Pcare("Referensi Alergi PCare", [new("jenis", "Jenis", Pilihan, "01=Makanan", "02=Udara", "03=Obat")],
            "/alergi/jenis/{jenis}", "kdAlergi:Kode", "nmAlergi:Nama"),
        ["btnPCareReferensiPrognosa"] = Pcare("Referensi Prognosa PCare", [], "/prognosa", "kdPrognosa:Kode", "nmPrognosa:Nama"),
        ["btnPCareReferensiObat"] = Pcare("Referensi Obat PCare", [new("cari", "Nama Obat")], "/obat/dpho/{cari}/0/10000",
            "kdObat:Kode", "nmObat:Nama", "sedia:Sedia"),
        ["btnPCareReferensiTindakan"] = Pcare("Referensi Tindakan PCare",
            [new("jenis", "Jenis", Pilihan, "10=RJTP", "20=RITP", "50=Promotif")], "/tindakan/kdTkp/{jenis}/0/10000",
            "kdTindakan:Kode", "nmTindakan:Nama", "maxTarif:Maks. Tarif"),
        ["btnPCareFaskesSubspesialis"] = Faskes("Faskes Rujukan Subspesialis PCare",
            [new("sub", "Kode Subspesialis"), new("sarana", "Kode Sarana"), new("tanggal", "Tgl. Rujuk", TanggalPcare)],
            "/spesialis/rujuk/subspesialis/{sub}/sarana/{sarana}/tglEstRujuk/{tanggal}"),
        ["btnPCareFaskesAlihRawat"] = Faskes("Faskes Alih Rawat PCare",
            [new("khusus", "Khusus", Pilihan, "IGD=Alih Rawat IGD", "HDL=Hemodialisa", "JIW=Jiwa", "KLT=Kusta", "PAR=TB-MDR",
                "KEM=Sarana Kemoterapi", "RAT=Sarana Radioterapi"), NoKartu, new("tanggal", "Tgl. Rujuk", TanggalPcare)],
            "/spesialis/rujuk/khusus/{khusus}/noKartu/{nokartu}/tglEstRujuk/{tanggal}"),
        ["btnPCareFaskesThalasemia"] = Faskes("Faskes Thalasemia dan Hemofili PCare",
            [new("khusus", "Khusus", Pilihan, "THA=Thalasemia", "HEM=Hemofili"), new("sub", "Kode Subspesialis"), NoKartu,
             new("tanggal", "Tgl. Rujuk", TanggalPcare)],
            "/spesialis/rujuk/khusus/{khusus}/subspesialis/{sub}/noKartu/{nokartu}/tglEstRujuk/{tanggal}"),
        ["btnCekPCareRujukan"] = Pcare("Cek Rujukan PCare", [new("cari", "No. Rujukan")], "/kunjungan/rujukan/{cari}",
            "noRujukan:No.Rujukan", "ppk:PPK", "tglKunjungan:Tgl.Kunjungan", "poli:Poli", "nokaPst:No.Kartu", "nmPst:Peserta",
            "tglLahir:Tgl.Lahir", "sex:J.K.", "diag1:Diagnosa", "dokter:Dokter", "tacc:TACC", "infoDenda:Info Denda") with { Daftar = "", Tegak = true },
        ["btnPCareClubProlanis"] = Pcare("Club Prolanis PCare", [new("kode", "Jenis", Pilihan, "01=Diabetes Melitus", "02=Hipertensi")],
            "/kelompok/club/{kode}", "clubId:Club ID", "nama:Nama", "jnsKelompok.nmProgram:Jenis", "tglMulai:Mulai", "tglAkhir:Akhir",
            "alamat:Alamat", "ketua_nama:Ketua", "ketua_noHP:No. HP"),
        ["btnReferensiPoliMobileJKNFKTP"] = Fktp("Referensi Poli Mobile JKN FKTP", [Tgl], "/ref/poli/tanggal/{tanggal}",
            "kodepoli:Kode Poli", "namapoli:Nama Poli", "kdsubspesialis:Kode Subspesialis", "nmsubspesialis:Subspesialis"),
        ["btnReferensiDokterMobileJKNFKTP"] = Fktp("Referensi Dokter Mobile JKN FKTP", [new("poli", "Kode Poli"), Tgl],
            "/ref/dokter/kodepoli/{poli}/tanggal/{tanggal}", "kodedokter:Kode Dokter", "namadokter:Nama Dokter",
            "jampraktek:Jam Praktek", "kapasitas:Kapasitas"),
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

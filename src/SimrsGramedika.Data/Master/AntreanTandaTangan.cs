namespace SimrsGramedika.Data.Master;

/// <summary>
/// Antrean tanda tangan surat (Menu P), seperti menu "Tanda Tangan"/"Ambil Photo" di jendela <c>Surat*</c> Khanza: antrean
/// dikosongkan, surat terpilih diantrekan, lalu foto bukti lama dihapus supaya aplikasi web Khanza mengisi yang baru.
/// Foto diambil di aplikasi web itu, bukan di Gramedika.
/// </summary>
public static class AntreanTandaTangan
{
    /// <summary>Perintah per tabel surat. Ditulis sebagai SQL utuh supaya peta fungsi bisa membacanya.</summary>
    private static readonly Dictionary<string, string> Perintah = new()
    {
        ["surat_pengajuan_cuti_pasien"] = "DELETE FROM antripengajuancutiperawatan;INSERT INTO antripengajuancutiperawatan(no_surat,no_rawat) SELECT no_surat,no_rawat FROM surat_pengajuan_cuti_pasien WHERE no_surat=@p0;DELETE FROM bukti_surat_pengajuan_cuti_pasien WHERE no_surat=@p0;",
        ["surat_penolakan_anjuran_medis"] = "DELETE FROM antripenolakananjuranmedis;INSERT INTO antripenolakananjuranmedis(no_surat,no_rawat) SELECT no_surat,no_rawat FROM surat_penolakan_anjuran_medis WHERE no_surat=@p0;DELETE FROM surat_penolakan_anjuran_medis_pembuat_pernyataan WHERE no_surat=@p0;",
        ["surat_penolakan_resusitasi"] = "DELETE FROM antripenolakanresusitasi;INSERT INTO antripenolakanresusitasi(no_pernyataan,no_rawat) SELECT no_pernyataan,no_rawat FROM surat_penolakan_resusitasi WHERE no_pernyataan=@p0;DELETE FROM bukti_surat_penolakan_resusitasi WHERE no_pernyataan=@p0;DELETE FROM bukti_surat_penolakan_resusitasi_saksikeluarga WHERE no_pernyataan=@p0;",
        ["permintaan_binrohtal"] = "DELETE FROM antripermintaanbinrohtal;INSERT INTO antripermintaanbinrohtal(no_surat,no_rawat) SELECT no_surat,no_rawat FROM permintaan_binrohtal WHERE no_surat=@p0;DELETE FROM bukti_permintaan_binrohtal WHERE no_surat=@p0;",
        ["surat_perlindungan_dari_kekerasan"] = "DELETE FROM antriperlindungandarikekerasan;INSERT INTO antriperlindungandarikekerasan(no_permintaan,no_rawat) SELECT no_surat,no_rawat FROM surat_perlindungan_dari_kekerasan WHERE no_surat=@p0;DELETE FROM surat_perlindungan_dari_kekerasan_pembuat_permintaan WHERE no_surat=@p0;",
        ["surat_permintaan_second_opinion"] = "DELETE FROM antripermintaansecondopinion;INSERT INTO antripermintaansecondopinion(no_pernyataan,no_rawat) SELECT no_pernyataan,no_rawat FROM surat_permintaan_second_opinion WHERE no_pernyataan=@p0;DELETE FROM bukti_surat_permintaan_second_opinion WHERE no_pernyataan=@p0;DELETE FROM bukti_surat_permintaan_second_opinion_saksikeluarga WHERE no_pernyataan=@p0;",
        ["surat_pernyataan_bersedia_dirujuk"] = "DELETE FROM antripernyataanbersediadirujuk;INSERT INTO antripernyataanbersediadirujuk(no_surat,no_rawat) SELECT no_surat,no_rawat FROM surat_pernyataan_bersedia_dirujuk WHERE no_surat=@p0;DELETE FROM surat_pernyataan_bersedia_dirujuk_pembuat_pernyataan WHERE no_surat=@p0",
        ["surat_kesediaan_menunggu_igd"] = "DELETE FROM antrikesediaanmenungguigd;INSERT INTO antrikesediaanmenungguigd(no_surat,no_rawat) SELECT no_surat,no_rawat FROM surat_kesediaan_menunggu_igd WHERE no_surat=@p0;DELETE FROM surat_kesediaan_menunggu_igd_pembuat_pernyataan WHERE no_surat=@p0",
        ["surat_permohonan_privasi"] = "DELETE FROM antripermintaanprivasi;INSERT INTO antripermintaanprivasi(no_surat,no_rawat) SELECT no_surat,no_rawat FROM surat_permohonan_privasi WHERE no_surat=@p0;DELETE FROM surat_permohonan_privasi_pembuat_permohonan WHERE no_surat=@p0;",
        ["surat_pernyataan_memilih_dpjp"] = "DELETE FROM antripernyataanmemilihdpjp;INSERT INTO antripernyataanmemilihdpjp(no_pernyataan,no_rawat) SELECT no_pernyataan,no_rawat FROM surat_pernyataan_memilih_dpjp WHERE no_pernyataan=@p0;DELETE FROM bukti_surat_pernyataan_memilih_dpjp WHERE no_pernyataan=@p0;DELETE FROM bukti_surat_pernyataan_memilih_dpjp_saksikeluarga WHERE no_pernyataan=@p0;",
        ["surat_pernyataan_pasien_umum"] = "DELETE FROM antripernyataanumum;INSERT INTO antripernyataanumum(no_pernyataan,no_rawat) SELECT no_surat,no_rawat FROM surat_pernyataan_pasien_umum WHERE no_surat=@p0;DELETE FROM surat_pernyataan_pasien_umum_pembuat_pernyataan WHERE no_surat=@p0;",
        ["surat_persetujuan_pemeriksaan_hiv"] = "DELETE FROM antripersetujuanpemeriksaanhiv;INSERT INTO antripersetujuanpemeriksaanhiv(no_persetujuan,no_rawat) SELECT no_surat,no_rawat FROM surat_persetujuan_pemeriksaan_hiv WHERE no_surat=@p0;DELETE FROM surat_persetujuan_pemeriksaan_hiv_pembuat_persetujuan WHERE no_surat=@p0;",
        ["persetujuan_penolakan_tindakan"] = "DELETE FROM antripersetujuan;INSERT INTO antripersetujuan(no_pernyataan,no_rawat) SELECT no_pernyataan,no_rawat FROM persetujuan_penolakan_tindakan WHERE no_pernyataan=@p0;DELETE FROM bukti_persetujuan_penolakan_tindakan_penerimainformasi WHERE no_pernyataan=@p0;DELETE FROM bukti_persetujuan_penolakan_tindakan_saksikeluarga WHERE no_pernyataan=@p0;",
        ["persetujuan_penundaan_pelayanan"] = "DELETE FROM antripenundaanpelayanan;INSERT INTO antripenundaanpelayanan(no_surat,no_rawat) SELECT no_surat,no_rawat FROM persetujuan_penundaan_pelayanan WHERE no_surat=@p0;DELETE FROM bukti_persetujuan_penundaan_pelayanan WHERE no_surat=@p0;",
        ["surat_persetujuan_rawat_inap"] = "DELETE FROM antripersetujuanrawatinap;INSERT INTO antripersetujuanrawatinap(no_persetujuan,no_rawat) SELECT no_surat,no_rawat FROM surat_persetujuan_rawat_inap WHERE no_surat=@p0;DELETE FROM surat_persetujuan_rawat_inap_pembuat_pernyataan WHERE no_surat=@p0;",
        ["surat_persetujuan_umum"] = "DELETE FROM antripersetujuanumum;INSERT INTO antripersetujuanumum(no_surat,no_rawat) SELECT no_surat,no_rawat FROM surat_persetujuan_umum WHERE no_surat=@p0;DELETE FROM surat_persetujuan_umum_pembuat_pernyataan WHERE no_surat=@p0;",
        ["surat_pulang_atas_permintaan_sendiri"] = "DELETE FROM antriaps;INSERT INTO antriaps(no_pernyataan,no_rawat) SELECT no_surat,no_rawat FROM surat_pulang_atas_permintaan_sendiri WHERE no_surat=@p0;DELETE FROM surat_pulang_atas_permintaan_sendiri_pembuat_pernyataan WHERE no_surat=@p0;DELETE FROM surat_pulang_atas_permintaan_sendiri_saksi_keluarga WHERE no_surat=@p0;",
        ["surat_serah_terima_barang_anggota_tubuh"] = "DELETE FROM antriserahterimabarang;INSERT INTO antriserahterimabarang(no_pernyataan,no_rawat) SELECT no_pernyataan,no_rawat FROM surat_serah_terima_barang_anggota_tubuh WHERE no_pernyataan=@p0;DELETE FROM surat_serah_terima_barang_anggota_tubuh_bukti WHERE no_pernyataan=@p0;",
    };

    public static MasterAction Untuk(string tabelSurat) => new("Antrekan Tanda Tangan", Perintah[tabelSurat],
        "Antrekan surat terpilih untuk tanda tangan? Antrean sebelumnya diganti dan foto tanda tangan lama surat ini DIHAPUS.");
}

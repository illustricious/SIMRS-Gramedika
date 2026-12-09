# Peta fungsi Khanza → Gramedika

Dihasilkan `node tools/peta-fungsi.mjs --java ../simrs-khanza/src`. Jangan diubah tangan. Rincian per jendela ada di
[peta-fungsi.tsv](peta-fungsi.tsv), per tile di [peta-tile.tsv](peta-tile.tsv). Cara membaca dan hasil cek sampel ada di
[AUDIT_PETA_FUNGSI.md](AUDIT_PETA_FUNGSI.md).

**Ini analisis statis pada tingkat tabel.** "Belum ada" cukup dapat dipercaya. "Ada" adalah batas atas: tabelnya ditulis
Gramedika, tetapi validasi, jurnal, cetak dan cabang layarnya belum tentu setara.

## Ringkasan

| Ukuran | Ada | Total | Persen |
|---|---:|---:|---:|
| Pasangan tabel dan aksi tulis (tambah/ubah/hapus) yang dilakukan jendela Java | 1256 | 2202 | 57% |
| Tabel yang ditulis jendela Java dan juga ditulis Gramedika | 557 | 980 | 57% |
| Jendela Java yang menulis data, seluruh tulisannya ada | 415 | 743 | 56% |
| Jendela Java yang menulis data, minimal sebagian ada | 551 | 743 | 74% |

Angka di atas tidak memasukkan bridging, tabel sementara, catatan sistem, jurnal dan riwayat stok.

Dari 415 jendela yang seluruh tulisannya ada, 181 tercakup oleh layar master generik (tambah/ubah/hapus satu tabel).

## Jendela alur inti

Aksi tulis adalah pasangan tabel dan tambah/ubah/hapus. "Ada" di sini juga batas atas.

| Jendela | Status | Aksi tulis ada | Contoh tabel yang aksinya belum ada |
|---|---:|---:|---:|
| DlgReg | tulis sebagian | 61/187 | aturan_pakai, bayar_detail_periksa_lab_perujuk, bayar_detail_periksa_lab, bayar_operasi_dokter_anak, bayar_operasi_dokter_anestesi, bayar_operasi_dokter_pjanak |
| DlgIGD | tulis sebagian | 59/165 | aturan_pakai, bayar_detail_periksa_lab_perujuk, bayar_detail_periksa_lab, bayar_operasi_dokter_anak, bayar_operasi_dokter_anestesi, bayar_operasi_dokter_pjanak |
| DlgRawatJalan | tulis ada | 20/20 | - |
| DlgRawatInap | tulis ada | 18/18 | - |
| DlgKamarInap | tulis ada | 11/11 | - |
| DlgKasirRalan | tulis sebagian | 107/236 | aturan_pakai, bayar_detail_periksa_lab_perujuk, bayar_detail_periksa_lab, bayar_operasi_dokter_anak, bayar_operasi_dokter_anestesi, bayar_operasi_dokter_pjanak |
| DlgBilingRalan | tulis sebagian | 22/27 | tagihan_bpd_jabar, tagihan_bpd_jateng, tagihan_bpd_papua, tagihan_briva, tagihan_mandiri |
| DlgBilingRanap | tulis sebagian | 25/30 | tagihan_bpd_jabar, tagihan_bpd_jateng, tagihan_bpd_papua, tagihan_briva, tagihan_mandiri |
| DlgPeriksaLaboratorium | tulis ada | 6/6 | - |
| DlgPeriksaRadiologi | tulis sebagian | 6/8 | gambar_radiologi, order_out |
| DlgDaftarPermintaanResep | tulis sebagian | 6/8 | bukti_penyerahan_resep_obat, permintaan_stok_obat_pasien |
| DlgPasien | tulis sebagian | 14/45 | bayar_piutang, booking_periksa_diterima, booking_registrasi, bridging_dukcapil, diagnosa_corona, pasien_corona |

## Sisa pekerjaan menurut jenis

Jendela yang menulis data dan belum seluruhnya ada: 328. Setiap jendela dihitung sekali, pada baris pertama yang cocok.

| Jenis | Jendela | Di antaranya sebagian | Dibuka dari alur inti |
|---|---:|---:|---:|
| Transaksi stok (riwayat stok, sebagian besar juga jurnal) | 56 | 32 | 4 |
| Pembayaran, tagihan dan jurnal tanpa stok | 40 | 11 | 6 |
| Formulir rekam medis dengan satu tabel isi | 11 | 6 | 9 |
| Formulir rekam medis dengan tabel tambahan | 33 | 3 | 29 |
| Surat dan persetujuan | 39 | 11 | 30 |
| Restore data terhapus | 15 | 13 | 0 |
| Lainnya (master, permintaan, pengaturan, pelayanan) | 134 | 60 | 21 |

## Semua jendela Java

| Status | Jendela |
|---|---:|
| tulis ada | 415 |
| tulis sebagian | 136 |
| hanya baca | 188 |
| baca ada | 505 |
| baca sebagian | 12 |
| belum ada | 5 |
| tanpa data | 29 |
| bridging | 241 |
| **Total** | 1531 |

## Per folder source Java

| Folder | Jendela | Menulis data | Tulis ada | Sebagian | Hanya baca | Belum ada | Aksi tulis tercakup |
|---|---:|---:|---:|---:|---:|---:|---:|
| bridging | 237 | 0 | 0 | 0 | 0 | 0 | - |
| dapur | 35 | 19 | 2 | 0 | 17 | 0 | 9% |
| grafikanalisa | 148 | 0 | 0 | 0 | 0 | 0 | - |
| informasi | 11 | 0 | 0 | 0 | 0 | 0 | - |
| inventaris | 35 | 30 | 16 | 0 | 14 | 0 | 54% |
| inventory | 117 | 63 | 31 | 22 | 9 | 1 | 63% |
| ipsrs | 43 | 22 | 3 | 0 | 19 | 0 | 13% |
| kepegawaian | 73 | 44 | 44 | 0 | 0 | 0 | 100% |
| keuangan | 168 | 71 | 24 | 8 | 37 | 2 | 50% |
| laporan | 107 | 11 | 3 | 1 | 7 | 0 | 26% |
| parkir | 3 | 2 | 2 | 0 | 0 | 0 | 100% |
| pcraicra | 12 | 10 | 0 | 9 | 1 | 0 | 51% |
| permintaan | 17 | 17 | 10 | 7 | 0 | 0 | 74% |
| perpustakaan | 16 | 12 | 9 | 2 | 1 | 0 | 70% |
| rekammedis | 252 | 228 | 184 | 9 | 34 | 1 | 73% |
| restore | 18 | 18 | 3 | 13 | 2 | 0 | 54% |
| setting | 34 | 30 | 18 | 11 | 1 | 0 | 79% |
| simrskhanza | 71 | 54 | 22 | 25 | 7 | 0 | 46% |
| smsui | 3 | 0 | 0 | 0 | 0 | 0 | - |
| surat | 47 | 43 | 4 | 11 | 28 | 0 | 17% |
| toko | 34 | 24 | 3 | 16 | 5 | 0 | 18% |
| tranfusidarah | 10 | 10 | 2 | 2 | 6 | 0 | 14% |
| viabarcode | 24 | 20 | 20 | 0 | 0 | 0 | 100% |
| widget | 1 | 0 | 0 | 0 | 0 | 0 | - |
| ziscsr | 15 | 15 | 15 | 0 | 0 | 0 | 100% |

## Per menu dashboard

Hanya menghitung tile yang jendela Java-nya menulis data. "Khusus" berarti tile dibuka dengan layar buatan sendiri; kemampuan
tulisnya lihat status jendelanya. "?" berarti jendela Java tidak terpetakan dari `frmUtama`.

| Menu | Tile | Java menulis | Bisa isi (master/formulir) | Layar khusus | Hanya tampil | Ditunda/lain | ? |
|---|---:|---:|---:|---:|---:|---:|---:|
| A | 34 | 32 | 8 | 23 | 1 | 0 | 1 |
| B | 16 | 14 | 0 | 14 | 0 | 0 | 0 |
| C | 61 | 41 | 39 | 2 | 0 | 0 | 2 |
| D | 75 | 33 | 11 | 12 | 10 | 0 | 0 |
| E | 33 | 15 | 5 | 0 | 10 | 0 | 0 |
| F | 27 | 13 | 4 | 0 | 9 | 0 | 0 |
| G | 28 | 27 | 16 | 0 | 11 | 0 | 0 |
| H | 3 | 2 | 1 | 1 | 0 | 0 | 0 |
| I | 60 | 2 | 1 | 0 | 1 | 0 | 1 |
| J | 96 | 6 | 4 | 0 | 2 | 0 | 0 |
| K | 87 | 54 | 22 | 0 | 32 | 0 | 0 |
| L | 183 | 97 | 0 | 0 | 0 | 97 | 3 |
| M | 255 | 242 | 194 | 6 | 42 | 0 | 1 |
| N | 11 | 11 | 2 | 0 | 9 | 0 | 0 |
| O | 113 | 0 | 0 | 0 | 0 | 0 | 0 |
| P | 45 | 43 | 12 | 0 | 31 | 0 | 0 |
| Q | 16 | 12 | 10 | 0 | 2 | 0 | 0 |
| R | 10 | 10 | 9 | 0 | 1 | 0 | 0 |
| S | 25 | 18 | 5 | 0 | 13 | 0 | 0 |
| T | 16 | 16 | 16 | 0 | 0 | 0 | 0 |
| U | 30 | 29 | 21 | 8 | 0 | 0 | 0 |

Tile di luar menu L: 1041. Yang di Java menulis data tetapi tile Gramedika hanya menampilkan:
**174**.

## Celah terpenting

Diurutkan menurut berapa alur inti (registrasi, IGD, rawat jalan, rawat inap, kamar, kasir, penunjang, farmasi, pasien) yang
membuka jendela itu, lalu jumlah pembuka. Urutan ini ukuran keterhubungan, bukan frekuensi pemakaian di rumah sakit.

| Jendela | Modul | Alur inti | Pembuka | Tulis belum ada (tabel|aksi) |
|---|---:|---:|---:|---:|
| DlgPeresepanDokter | inventory | 7 | 9 | antrianiterasi tambah |
| RMTransferPasienAntarRuang | rekammedis | 6 | 8 | antripersetujuantransferantarruang hapus, antripersetujuantransferantarruang tambah, bukti_persetujuan_transfer_pasien_antar_ruang hapus |
| DlgPeriksaRadiologi | simrskhanza | 6 | 7 | gambar_radiologi tambah, order_out ubah |
| RMHasilPemeriksaanEcho | rekammedis | 6 | 7 | hasil_pemeriksaan_echo_gambar hapus, hasil_pemeriksaan_echo hapus, hasil_pemeriksaan_echo tambah, hasil_pemeriksaan_echo ubah |
| RMHasilPemeriksaanEchoPediatrik | rekammedis | 6 | 7 | hasil_pemeriksaan_echo_pediatrik_gambar hapus, hasil_pemeriksaan_echo_pediatrik hapus, hasil_pemeriksaan_echo_pediatrik tambah, hasil_pemeriksaan_echo_pediatrik ubah |
| RMHasilPemeriksaanEKG | rekammedis | 6 | 7 | hasil_pemeriksaan_ekg_gambar hapus, hasil_pemeriksaan_ekg hapus, hasil_pemeriksaan_ekg tambah, hasil_pemeriksaan_ekg ubah |
| RMHasilPemeriksaanOCT | rekammedis | 6 | 7 | hasil_pemeriksaan_oct_gambar hapus, hasil_pemeriksaan_oct hapus, hasil_pemeriksaan_oct tambah, hasil_pemeriksaan_oct ubah |
| RMHasilPemeriksaanSlitLamp | rekammedis | 6 | 7 | hasil_pemeriksaan_slit_lamp_gambar hapus, hasil_pemeriksaan_slit_lamp hapus, hasil_pemeriksaan_slit_lamp tambah, hasil_pemeriksaan_slit_lamp ubah |
| RMHasilPemeriksaanTreadmill | rekammedis | 6 | 7 | hasil_pemeriksaan_treadmill_gambar hapus, hasil_pemeriksaan_treadmill hapus, hasil_pemeriksaan_treadmill tambah, hasil_pemeriksaan_treadmill ubah |
| RMPelaksanaanInformasiEdukasi | rekammedis | 6 | 7 | antripelaksanaanedukasi hapus, antripelaksanaanedukasi tambah, bukti_pelaksanaan_informasi_edukasi hapus, pelaksanaan_informasi_edukasi hapus, pelaksanaan_informasi_edukasi tambah (+1) |
| RMPengkajianRestrain | rekammedis | 6 | 7 | antripengkajianrestrain hapus, antripengkajianrestrain tambah, pengkajian_restrain_yang_menyetujui hapus, pengkajian_restrain hapus, pengkajian_restrain tambah (+1) |
| RMPenilaianAwalMedisHemodialisa | rekammedis | 6 | 7 | penilaian_medis_hemodialisa hapus, penilaian_medis_hemodialisa tambah, penilaian_medis_hemodialisa ubah |
| RMPenilaianBayiBaruLahir | rekammedis | 6 | 7 | penilaian_bayi_baru_lahir hapus, penilaian_bayi_baru_lahir tambah, penilaian_bayi_baru_lahir ubah, riwayat_persalinan_pasien hapus, riwayat_persalinan_pasien tambah |
| SuratKontrol | surat | 6 | 7 | booking_registrasi hapus, booking_registrasi tambah, booking_registrasi ubah, skdp_bpjs hapus, skdp_bpjs tambah (+1) |
| DlgKabupaten | simrskhanza | 3 | 30 | kabupaten hapus |
| DlgKelurahan | simrskhanza | 3 | 30 | kelurahan hapus |
| DlgKecamatan | simrskhanza | 3 | 29 | kecamatan hapus |
| DlgResepObat | inventory | 5 | 9 | obat_racikan ubah |
| RMHasilEndoskopiFaringLaring | rekammedis | 5 | 6 | hasil_endoskopi_faring_laring_gambar hapus, hasil_endoskopi_faring_laring hapus, hasil_endoskopi_faring_laring tambah, hasil_endoskopi_faring_laring ubah |
| RMHasilEndoskopiHidung | rekammedis | 5 | 6 | hasil_endoskopi_hidung_gambar hapus, hasil_endoskopi_hidung hapus, hasil_endoskopi_hidung tambah, hasil_endoskopi_hidung ubah |
| RMHasilEndoskopiTelinga | rekammedis | 5 | 6 | hasil_endoskopi_telinga_gambar hapus, hasil_endoskopi_telinga hapus, hasil_endoskopi_telinga tambah, hasil_endoskopi_telinga ubah |
| RMHasilPemeriksaanUSG | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_gambar hapus, hasil_pemeriksaan_usg hapus, hasil_pemeriksaan_usg tambah, hasil_pemeriksaan_usg ubah |
| RMHasilPemeriksaanUSGAbdomen | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_abdomen_gambar hapus, hasil_pemeriksaan_usg_abdomen hapus, hasil_pemeriksaan_usg_abdomen tambah, hasil_pemeriksaan_usg_abdomen ubah |
| RMHasilPemeriksaanUSGGynecologi | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_gynecologi_gambar hapus, hasil_pemeriksaan_usg_gynecologi hapus, hasil_pemeriksaan_usg_gynecologi tambah, hasil_pemeriksaan_usg_gynecologi ubah |
| RMHasilPemeriksaanUSGNeonatus | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_neonatus_gambar hapus, hasil_pemeriksaan_usg_neonatus hapus, hasil_pemeriksaan_usg_neonatus tambah, hasil_pemeriksaan_usg_neonatus ubah |
| RMHasilPemeriksaanUSGUrologi | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_urologi_gambar hapus, hasil_pemeriksaan_usg_urologi hapus, hasil_pemeriksaan_usg_urologi tambah, hasil_pemeriksaan_usg_urologi ubah |
| DlgCariObat | inventory | 4 | 6 | pcare_obat_diberikan tambah |
| DlgCariObat2 | inventory | 4 | 6 | pcare_obat_diberikan tambah |
| DlgCariTagihanOperasi | simrskhanza | 4 | 6 | operasi ubah |
| SuratPernyataanMemilihDPJP | surat | 4 | 6 | antripernyataanmemilihdpjp tambah, bukti_surat_pernyataan_memilih_dpjp_saksikeluarga hapus, bukti_surat_pernyataan_memilih_dpjp hapus, surat_pernyataan_memilih_dpjp hapus, surat_pernyataan_memilih_dpjp tambah (+1) |
| DlgDataInsidenKeselamatan | laporan | 4 | 5 | insiden_keselamatan_pasien hapus, insiden_keselamatan_pasien tambah, insiden_keselamatan_pasien ubah |
| RMDataResumePasien | rekammedis | 4 | 5 | resume_pasien hapus |
| RMPenilaianAwalKeperawatanIGD | rekammedis | 4 | 5 | penilaian_awal_keperawatan_igd_masalah hapus, penilaian_awal_keperawatan_igd_masalah tambah, penilaian_awal_keperawatan_igd hapus, penilaian_awal_keperawatan_igd tambah, penilaian_awal_keperawatan_igd ubah (+2) |
| RMTriaseIGD | rekammedis | 4 | 5 | data_triase_igddetail_skala1 hapus, data_triase_igddetail_skala1 tambah, data_triase_igddetail_skala2 hapus, data_triase_igddetail_skala2 tambah, data_triase_igddetail_skala3 hapus (+11) |
| SuratPengajuanCutiPerawatan | surat | 4 | 5 | antripengajuancutiperawatan hapus, antripengajuancutiperawatan tambah, bukti_surat_pengajuan_cuti_pasien hapus, surat_pengajuan_cuti_pasien hapus, surat_pengajuan_cuti_pasien tambah (+1) |
| SuratPenolakanAnjuranMedis | surat | 4 | 5 | antripenolakananjuranmedis hapus, antripenolakananjuranmedis tambah, surat_penolakan_anjuran_medis_pembuat_pernyataan hapus, surat_penolakan_anjuran_medis hapus, surat_penolakan_anjuran_medis tambah (+1) |
| SuratPenolakanResusitasi | surat | 4 | 5 | antripenolakanresusitasi tambah, bukti_surat_penolakan_resusitasi_saksikeluarga hapus, bukti_surat_penolakan_resusitasi hapus, surat_penolakan_resusitasi hapus, surat_penolakan_resusitasi tambah (+1) |
| SuratPermintaanBinrohtal | surat | 4 | 5 | antripermintaanbinrohtal hapus, antripermintaanbinrohtal tambah, bukti_permintaan_binrohtal hapus, permintaan_binrohtal hapus, permintaan_binrohtal tambah (+1) |
| SuratPermintaanPerlindunganDariKekerasan | surat | 4 | 5 | antriperlindungandarikekerasan hapus, antriperlindungandarikekerasan tambah, surat_perlindungan_dari_kekerasan_pembuat_permintaan hapus, surat_perlindungan_dari_kekerasan hapus, surat_perlindungan_dari_kekerasan tambah (+1) |
| SuratPermintaanSecondOpinion | surat | 4 | 5 | antripermintaansecondopinion tambah, bukti_surat_permintaan_second_opinion_saksikeluarga hapus, bukti_surat_permintaan_second_opinion hapus, surat_permintaan_second_opinion hapus, surat_permintaan_second_opinion tambah (+1) |
| SuratPermohonanPrivasi | surat | 4 | 5 | antripermintaanprivasi hapus, antripermintaanprivasi tambah, surat_permohonan_privasi_pembuat_permohonan hapus, surat_permohonan_privasi hapus, surat_permohonan_privasi tambah (+1) |
| SuratPernyataanPasienUmum | surat | 4 | 5 | antripernyataanumum hapus, antripernyataanumum tambah, surat_pernyataan_pasien_umum_pembuat_pernyataan hapus, surat_pernyataan_pasien_umum hapus, surat_pernyataan_pasien_umum tambah (+1) |
| SuratPersetujuanPemeriksaanHIV | surat | 4 | 5 | antripersetujuanpemeriksaanhiv hapus, antripersetujuanpemeriksaanhiv tambah, surat_persetujuan_pemeriksaan_hiv_pembuat_persetujuan hapus, surat_persetujuan_pemeriksaan_hiv hapus, surat_persetujuan_pemeriksaan_hiv tambah (+1) |
| SuratPersetujuanPenolakanTindakan | surat | 4 | 5 | antripersetujuan hapus, antripersetujuan tambah, bukti_persetujuan_penolakan_tindakan_penerimainformasi hapus, bukti_persetujuan_penolakan_tindakan_saksikeluarga hapus, persetujuan_penolakan_tindakan hapus (+2) |
| SuratPersetujuanPenundaanPelayanan | surat | 4 | 5 | antripenundaanpelayanan hapus, antripenundaanpelayanan tambah, bukti_persetujuan_penundaan_pelayanan hapus, persetujuan_penundaan_pelayanan hapus, persetujuan_penundaan_pelayanan tambah (+1) |
| SuratPersetujuanUmum | surat | 4 | 5 | antripersetujuanumum hapus, antripersetujuanumum tambah, surat_persetujuan_umum_pembuat_pernyataan hapus, surat_persetujuan_umum hapus, surat_persetujuan_umum tambah (+1) |
| SuratPulangAtasPermintaanSendiri | surat | 4 | 5 | antriaps hapus, antriaps tambah, surat_pulang_atas_permintaan_sendiri_pembuat_pernyataan hapus, surat_pulang_atas_permintaan_sendiri_saksi_keluarga hapus, surat_pulang_atas_permintaan_sendiri hapus (+2) |
| SuratSakitPihak2 | surat | 4 | 5 | suratsakitpihak2 tambah, suratsakitpihak2 ubah |
| SuratSerahTerimaBarangAnggotaTubuh | surat | 4 | 5 | antriserahterimabarang hapus, antriserahterimabarang tambah, surat_serah_terima_barang_anggota_tubuh_bukti hapus, surat_serah_terima_barang_anggota_tubuh hapus, surat_serah_terima_barang_anggota_tubuh tambah (+1) |
| DlgBilingRalan | keuangan | 3 | 13 | tagihan_bpd_jabar tambah, tagihan_bpd_jateng tambah, tagihan_bpd_papua tambah, tagihan_briva tambah, tagihan_mandiri tambah |
| SuratKeteranganCovid | surat | 3 | 6 | surat_keterangan_covid tambah, surat_keterangan_covid ubah |
| SuratPersetujuanRawatInap | surat | 3 | 5 | antripersetujuanrawatinap hapus, antripersetujuanrawatinap tambah, surat_persetujuan_rawat_inap_pembuat_pernyataan hapus, surat_persetujuan_rawat_inap hapus, surat_persetujuan_rawat_inap tambah (+1) |
| DlgPasien | simrskhanza | 2 | 14 | bayar_piutang ubah, booking_periksa_diterima ubah, booking_registrasi ubah, bridging_dukcapil ubah, diagnosa_corona ubah (+26) |
| DlgPenjualan | inventory | 3 | 4 | detail_obat_racikan_jual tambah, obat_racikan_jual tambah |
| DlgRujukMasuk | simrskhanza | 3 | 4 | rujuk_masuk hapus |
| RMLayananKedokteranFisikRehabilitasi | rekammedis | 3 | 4 | bukti_layanan_kedokteran_fisik_rehabilitasi hapus |
| RMMCU | rekammedis | 3 | 4 | penilaian_mcu hapus, penilaian_mcu tambah, penilaian_mcu ubah |
| RMPenilaianAwalKeperawatanBayiAnak | rekammedis | 3 | 4 | penilaian_awal_keperawatan_ralan_bayi_masalah hapus, penilaian_awal_keperawatan_ralan_bayi_masalah tambah, penilaian_awal_keperawatan_ralan_bayi hapus, penilaian_awal_keperawatan_ralan_bayi tambah, penilaian_awal_keperawatan_ralan_bayi ubah (+4) |
| RMPenilaianAwalKeperawatanGigi | rekammedis | 3 | 4 | penilaian_awal_keperawatan_gigi_masalah hapus, penilaian_awal_keperawatan_gigi_masalah tambah, penilaian_awal_keperawatan_gigi hapus, penilaian_awal_keperawatan_gigi tambah, penilaian_awal_keperawatan_gigi ubah (+2) |
| RMPenilaianAwalKeperawatanKebidanan | rekammedis | 3 | 4 | penilaian_awal_keperawatan_kebidanan hapus, penilaian_awal_keperawatan_kebidanan tambah, penilaian_awal_keperawatan_kebidanan ubah, riwayat_persalinan_pasien hapus, riwayat_persalinan_pasien tambah |

## Jurnal atau riwayat stok belum terlihat

Jendela yang sebagian tulisannya ada, memposting jurnal atau riwayat stok di Java, tetapi berkas Gramedika penulisnya tidak
melakukannya. Perlu diperiksa satu per satu; 15 jendela.

| Jendela | Modul | Tanda | Alur inti |
|---|---:|---:|---:|
| TokoPemesanan | toko | jurnal, riwayat stok | 0 |
| TokoCariPembelian | toko | jurnal, riwayat stok | 0 |
| TokoCariPemesanan | toko | jurnal, riwayat stok | 0 |
| TokoCariPenjualan | toko | jurnal, riwayat stok | 0 |
| TokoCariPiutang | toko | jurnal, riwayat stok | 0 |
| TokoCariReturBeli | toko | jurnal, riwayat stok | 0 |
| TokoCariReturJual | toko | jurnal, riwayat stok | 0 |
| TokoCariReturPiutang | toko | jurnal, riwayat stok | 0 |
| TokoInputStok | toko | riwayat stok | 0 |
| TokoPembelian | toko | jurnal, riwayat stok | 0 |
| TokoPenjualan | toko | jurnal, riwayat stok | 0 |
| TokoPiutang | toko | jurnal, riwayat stok | 0 |
| TokoReturBeli | toko | jurnal, riwayat stok | 0 |
| TokoReturJual | toko | jurnal, riwayat stok | 0 |
| TokoReturPiutang | toko | jurnal, riwayat stok | 0 |

## Tabel yang sama sekali belum pernah ditulis

423 tabel. Tiga puluh yang paling banyak dipakai jendela Java: `pembayaran_pihak_ke3_bankmandiri` (15), `utd_stok_medis` (7), `utd_stok_penunjang` (7), `dapurpemesanan` (6), `inventaris_pemesanan` (6), `ipsrspemesanan` (6), `riwayat_persalinan_pasien` (6), `inventaris` (5), `pcare_obat_diberikan` (5), `penilaian_awal_keperawatan_kebidanan_ranap` (5), `resep_luar` (5), `returpasien` (5), `bayar_detail_periksa_lab` (4), `bayar_detail_periksa_lab_perujuk` (4), `bayar_operasi_dokter_anak` (4), `bayar_operasi_dokter_anestesi` (4), `bayar_operasi_dokter_pjanak` (4), `bayar_operasi_dokter_umum` (4), `bayar_operasi_operator1` (4), `bayar_operasi_operator2` (4), `bayar_operasi_operator3` (4), `bayar_periksa_lab` (4), `bayar_periksa_lab_perujuk` (4), `bayar_periksa_radiologi` (4), `bayar_periksa_radiologi_perujuk` (4), `bayar_rawat_inap_dr` (4), `bayar_rawat_inap_drpr` (4), `bayar_rawat_jl_dr` (4), `bayar_rawat_jl_drpr` (4), `booking_registrasi` (4).

## Batas analisis

- Kode Data yang tidak dirujuk antarmuka tidak dihitung (3 berkas: `DokterRepository.cs`, `PenunjangRepository.cs`, `RawatJalanRepository.cs`).
- 4 panggilan simpan/ubah/hapus di jendela Java memakai nama tabel dari variabel dan tidak terbaca.
- Layar Java yang memposting jurnal atau riwayat stok dan hanya tersentuh editor master generik dinilai "hanya baca".
  Angka pasangan dan tabel tidak dikoreksi dengan aturan ini.
- Penulisan Gramedika yang nama tabelnya dirakit saat jalan atau lewat EF Core didaftar tangan di skrip.
- Perintah "kosongkan tabel" Menu U bisa menghapus tabel apa pun dan sengaja tidak dihitung.
- Logika di kelas Java yang bukan jendela (misalnya pembantu jurnal dan stok) tidak dihitung ke jendela pemanggilnya.
- Cetakan Jasper, validasi, hak akses, bridging dan pengaturan tidak dibandingkan.

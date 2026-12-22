# Peta fungsi Khanza → Gramedika

Dihasilkan `node tools/peta-fungsi.mjs --java ../simrs-khanza/src`. Jangan diubah tangan. Rincian per jendela ada di
[peta-fungsi.tsv](peta-fungsi.tsv), per tile di [peta-tile.tsv](peta-tile.tsv). Cara membaca dan hasil cek sampel ada di
[AUDIT_PETA_FUNGSI.md](AUDIT_PETA_FUNGSI.md).

**Ini analisis statis pada tingkat tabel.** "Belum ada" cukup dapat dipercaya. "Ada" adalah batas atas: tabelnya ditulis
Gramedika, tetapi validasi, jurnal, cetak dan cabang layarnya belum tentu setara.

## Ringkasan

| Ukuran | Ada | Total | Persen |
|---|---:|---:|---:|
| Pasangan tabel dan aksi tulis (tambah/ubah/hapus) yang dilakukan jendela Java | 1971 | 2202 | 90% |
| Tabel yang ditulis jendela Java dan juga ditulis Gramedika | 893 | 980 | 91% |
| Jendela Java yang menulis data, seluruh tulisannya ada | 615 | 743 | 83% |
| Jendela Java yang menulis data, minimal sebagian ada | 712 | 743 | 96% |

Angka di atas tidak memasukkan bridging, tabel sementara, catatan sistem, jurnal dan riwayat stok.

Dari 615 jendela yang seluruh tulisannya ada, 251 tercakup oleh layar master generik (tambah/ubah/hapus satu tabel).

## Jendela alur inti

Aksi tulis adalah pasangan tabel dan tambah/ubah/hapus. "Ada" di sini juga batas atas.

| Jendela | Status | Aksi tulis ada | Contoh tabel yang aksinya belum ada |
|---|---:|---:|---:|
| DlgReg | tulis ada | 187/187 | - |
| DlgIGD | tulis ada | 165/165 | - |
| DlgRawatJalan | tulis ada | 20/20 | - |
| DlgRawatInap | tulis ada | 18/18 | - |
| DlgKamarInap | tulis ada | 11/11 | - |
| DlgKasirRalan | tulis sebagian | 215/236 | bayar_detail_periksa_lab_perujuk, bayar_detail_periksa_lab, bayar_operasi_dokter_anak, bayar_operasi_dokter_anestesi, bayar_operasi_dokter_pjanak, bayar_operasi_dokter_umum |
| DlgBilingRalan | tulis sebagian | 22/27 | tagihan_bpd_jabar, tagihan_bpd_jateng, tagihan_bpd_papua, tagihan_briva, tagihan_mandiri |
| DlgBilingRanap | tulis sebagian | 25/30 | tagihan_bpd_jabar, tagihan_bpd_jateng, tagihan_bpd_papua, tagihan_briva, tagihan_mandiri |
| DlgPeriksaLaboratorium | tulis ada | 6/6 | - |
| DlgPeriksaRadiologi | tulis sebagian | 6/8 | gambar_radiologi, order_out |
| DlgDaftarPermintaanResep | tulis ada | 8/8 | - |
| DlgPasien | tulis ada | 45/45 | - |

## Sisa pekerjaan menurut jenis

Jendela yang menulis data dan belum seluruhnya ada: 128. Setiap jendela dihitung sekali, pada baris pertama yang cocok.

| Jenis | Jendela | Di antaranya sebagian | Dibuka dari alur inti |
|---|---:|---:|---:|
| Transaksi stok (riwayat stok, sebagian besar juga jurnal) | 14 | 14 | 2 |
| Pembayaran, tagihan dan jurnal tanpa stok | 22 | 18 | 5 |
| Formulir rekam medis dengan satu tabel isi | 1 | 1 | 1 |
| Formulir rekam medis dengan tabel tambahan | 17 | 17 | 15 |
| Surat dan persetujuan | 0 | 0 | 0 |
| Restore data terhapus | 15 | 13 | 0 |
| Lainnya (master, permintaan, pengaturan, pelayanan) | 59 | 34 | 7 |

## Semua jendela Java

| Status | Jendela |
|---|---:|
| tulis ada | 615 |
| tulis sebagian | 97 |
| hanya baca | 28 |
| baca ada | 506 |
| baca sebagian | 11 |
| belum ada | 4 |
| tanpa data | 29 |
| bridging | 241 |
| **Total** | 1531 |

## Per folder source Java

| Folder | Jendela | Menulis data | Tulis ada | Sebagian | Hanya baca | Belum ada | Aksi tulis tercakup |
|---|---:|---:|---:|---:|---:|---:|---:|
| bridging | 237 | 0 | 0 | 0 | 0 | 0 | - |
| dapur | 35 | 19 | 18 | 1 | 0 | 0 | 94% |
| grafikanalisa | 148 | 0 | 0 | 0 | 0 | 0 | - |
| informasi | 11 | 0 | 0 | 0 | 0 | 0 | - |
| inventaris | 35 | 30 | 29 | 1 | 0 | 0 | 97% |
| inventory | 117 | 63 | 43 | 12 | 7 | 1 | 75% |
| ipsrs | 43 | 22 | 19 | 3 | 0 | 0 | 89% |
| kepegawaian | 73 | 44 | 44 | 0 | 0 | 0 | 100% |
| keuangan | 168 | 71 | 41 | 21 | 7 | 2 | 80% |
| laporan | 107 | 11 | 8 | 0 | 3 | 0 | 74% |
| parkir | 3 | 2 | 2 | 0 | 0 | 0 | 100% |
| pcraicra | 12 | 10 | 9 | 0 | 1 | 0 | 77% |
| permintaan | 17 | 17 | 11 | 6 | 0 | 0 | 81% |
| perpustakaan | 16 | 12 | 9 | 2 | 1 | 0 | 70% |
| rekammedis | 252 | 228 | 210 | 18 | 0 | 0 | 96% |
| restore | 18 | 18 | 3 | 13 | 2 | 0 | 54% |
| setting | 34 | 30 | 18 | 11 | 1 | 0 | 79% |
| simrskhanza | 71 | 54 | 39 | 9 | 6 | 0 | 89% |
| smsui | 3 | 0 | 0 | 0 | 0 | 0 | - |
| surat | 47 | 43 | 43 | 0 | 0 | 0 | 100% |
| toko | 34 | 24 | 24 | 0 | 0 | 0 | 100% |
| tranfusidarah | 10 | 10 | 10 | 0 | 0 | 0 | 100% |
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
| D | 75 | 33 | 11 | 14 | 8 | 0 | 0 |
| E | 33 | 15 | 5 | 9 | 1 | 0 | 0 |
| F | 27 | 13 | 4 | 9 | 0 | 0 | 0 |
| G | 28 | 27 | 23 | 4 | 0 | 0 | 0 |
| H | 3 | 2 | 1 | 1 | 0 | 0 | 0 |
| I | 60 | 2 | 1 | 0 | 1 | 0 | 1 |
| J | 96 | 6 | 4 | 0 | 2 | 0 | 0 |
| K | 87 | 54 | 24 | 20 | 10 | 0 | 0 |
| L | 183 | 97 | 0 | 0 | 0 | 97 | 3 |
| M | 255 | 242 | 227 | 8 | 7 | 0 | 1 |
| N | 11 | 11 | 3 | 6 | 2 | 0 | 0 |
| O | 113 | 0 | 0 | 0 | 0 | 0 | 0 |
| P | 45 | 43 | 42 | 1 | 0 | 0 | 0 |
| Q | 16 | 12 | 10 | 0 | 2 | 0 | 0 |
| R | 10 | 10 | 9 | 0 | 1 | 0 | 0 |
| S | 25 | 18 | 5 | 11 | 2 | 0 | 0 |
| T | 16 | 16 | 16 | 0 | 0 | 0 | 0 |
| U | 30 | 29 | 21 | 8 | 0 | 0 | 0 |

Tile di luar menu L: 1041. Yang di Java menulis data tetapi tile Gramedika hanya menampilkan:
**37**.

## Celah terpenting

Diurutkan menurut berapa alur inti (registrasi, IGD, rawat jalan, rawat inap, kamar, kasir, penunjang, farmasi, pasien) yang
membuka jendela itu, lalu jumlah pembuka. Urutan ini ukuran keterhubungan, bukan frekuensi pemakaian di rumah sakit.

| Jendela | Modul | Alur inti | Pembuka | Tulis belum ada (tabel|aksi) |
|---|---:|---:|---:|---:|
| DlgPeresepanDokter | inventory | 7 | 9 | antrianiterasi tambah |
| DlgPeriksaRadiologi | simrskhanza | 6 | 7 | gambar_radiologi tambah, order_out ubah |
| RMHasilPemeriksaanEcho | rekammedis | 6 | 7 | hasil_pemeriksaan_echo_gambar hapus |
| RMHasilPemeriksaanEchoPediatrik | rekammedis | 6 | 7 | hasil_pemeriksaan_echo_pediatrik_gambar hapus |
| RMHasilPemeriksaanEKG | rekammedis | 6 | 7 | hasil_pemeriksaan_ekg_gambar hapus |
| RMHasilPemeriksaanOCT | rekammedis | 6 | 7 | hasil_pemeriksaan_oct_gambar hapus |
| RMHasilPemeriksaanSlitLamp | rekammedis | 6 | 7 | hasil_pemeriksaan_slit_lamp_gambar hapus |
| RMHasilPemeriksaanTreadmill | rekammedis | 6 | 7 | hasil_pemeriksaan_treadmill_gambar hapus |
| DlgKabupaten | simrskhanza | 3 | 30 | kabupaten hapus |
| DlgKelurahan | simrskhanza | 3 | 30 | kelurahan hapus |
| DlgKecamatan | simrskhanza | 3 | 29 | kecamatan hapus |
| RMHasilEndoskopiFaringLaring | rekammedis | 5 | 6 | hasil_endoskopi_faring_laring_gambar hapus |
| RMHasilEndoskopiHidung | rekammedis | 5 | 6 | hasil_endoskopi_hidung_gambar hapus |
| RMHasilEndoskopiTelinga | rekammedis | 5 | 6 | hasil_endoskopi_telinga_gambar hapus |
| RMHasilPemeriksaanUSG | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_gambar hapus |
| RMHasilPemeriksaanUSGAbdomen | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_abdomen_gambar hapus |
| RMHasilPemeriksaanUSGGynecologi | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_gynecologi_gambar hapus |
| RMHasilPemeriksaanUSGNeonatus | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_neonatus_gambar hapus |
| RMHasilPemeriksaanUSGUrologi | rekammedis | 5 | 6 | hasil_pemeriksaan_usg_urologi_gambar hapus |
| DlgCariObat | inventory | 4 | 6 | pcare_obat_diberikan tambah |
| DlgCariObat2 | inventory | 4 | 6 | pcare_obat_diberikan tambah |
| RMTriaseIGD | rekammedis | 4 | 5 | data_triase_igd tambah |
| DlgBilingRalan | keuangan | 3 | 13 | tagihan_bpd_jabar tambah, tagihan_bpd_jateng tambah, tagihan_bpd_papua tambah, tagihan_briva tambah, tagihan_mandiri tambah |
| RMLayananKedokteranFisikRehabilitasi | rekammedis | 3 | 4 | bukti_layanan_kedokteran_fisik_rehabilitasi hapus |
| DlgPermintaanStokPasien | inventory | 3 | 3 | detail_permintaan_stok_obat_pasien hapus, detail_permintaan_stok_obat_pasien tambah, permintaan_stok_obat_pasien tambah |
| DlgCariPerawatanRalan | keuangan | 2 | 3 | pcare_tindakan_ralan_diberikan tambah |
| DlgCariPerawatanRanap | keuangan | 2 | 3 | pcare_tindakan_ranap_diberikan tambah |
| DlgIKBBayi | simrskhanza | 2 | 3 | bridging_dukcapil tambah |
| InventoryResepLuar | inventory | 2 | 2 | resep_luar_obat tambah, resep_luar_racikan_detail tambah, resep_luar_racikan tambah, resep_luar tambah |
| DlgBilingRanap | keuangan | 1 | 10 | tagihan_bpd_jabar tambah, tagihan_bpd_jateng tambah, tagihan_bpd_papua tambah, tagihan_briva tambah, tagihan_mandiri tambah |
| DlgKtgPerawatan | simrskhanza | 0 | 4 | kategori_perawatan hapus, kategori_perawatan tambah |
| DlgPenanggungJawab | simrskhanza | 0 | 3 | penjab_dokumen_kerjasama hapus, penjab_dokumen_kerjasama tambah |
| DlgSetHarga | setting | 0 | 3 | set_harga_obat hapus, setpenjualanumum hapus |
| InventorySuratPemesanan | inventory | 0 | 3 | detail_surat_pemesanan_medis tambah, surat_pemesanan_medis tambah |
| KeuanganCariPiutangJasaPerusahaan | keuangan | 0 | 3 | piutang_jasa_perusahaan hapus |
| KeuanganHutangAsetIventarisBelumLunas | keuangan | 0 | 3 | pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganHutangDapurBelumLunas | keuangan | 0 | 3 | pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganHutangNonMedisBelumLunas | keuangan | 0 | 3 | pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganHutangObatBelumLunas | keuangan | 0 | 3 | pembayaran_pihak_ke3_bankmandiri tambah |
| DlgCariPengambilanUTD | inventory | 0 | 2 | utd_pengambilan_medis hapus |
| DlgCariPenjualan | inventory | 0 | 2 | penjualan hapus |
| DlgCariPermintaanLab | permintaan | 0 | 2 | detail_permintaan_lab tambah, lis_order_detail tambah, lis_order tambah |
| DlgCariPermintaanRadiologi | permintaan | 0 | 2 | order_in tambah |
| DlgKtgPenyakit | laporan | 0 | 2 | kategori_penyakit hapus, kategori_penyakit tambah |
| DlgPengeluaranHarian | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| DlgPerusahaan | simrskhanza | 0 | 2 | password_perusahaan_pasien hapus, password_perusahaan_pasien tambah, password_perusahaan_pasien ubah |
| DlgPoli | simrskhanza | 0 | 2 | poliklinik ubah |
| DlgRekening | keuangan | 0 | 2 | subrekening hapus, subrekening tambah |
| InventoryCariResepLuar | inventory | 0 | 2 | resep_luar_obat hapus, resep_luar_obat tambah, resep_luar_racikan ubah, resep_luar hapus |
| IPSRSCariPengambilanPenunjangUTD | ipsrs | 0 | 2 | utd_pengambilan_penunjang hapus |
| KeuanganBayarBebanHutangLain | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPemesananAset | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPemesananDapur | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPemesananFarmasi | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPemesananNonMedis | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPesanToko | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah, toko_bayar_pemesanan hapus, toko_bayar_pemesanan tambah, tokopemesanan ubah |
| LaporanSisaDietPasien | laporan | 0 | 2 | sisa_diet_pasien hapus, sisa_diet_pasien tambah |
| MasterTemplatePemeriksaanDokter | rekammedis | 0 | 2 | template_pemeriksaan_dokter_detail_permintaan_lab tambah, template_pemeriksaan_dokter_penyakit tambah, template_pemeriksaan_dokter_permintaan_lab tambah, template_pemeriksaan_dokter_permintaan_radiologi tambah, template_pemeriksaan_dokter_prosedur tambah (+5) |
| DapurCariPemesanan | dapur | 0 | 1 | bukti_pemesanan_dapur hapus, bukti_pemesanan_dapur tambah |
| DlgAturanPakai | inventory | 0 | 1 | master_aturan_pakai tambah |

## Jurnal atau riwayat stok belum terlihat

Jendela yang sebagian tulisannya ada, memposting jurnal atau riwayat stok di Java, tetapi berkas Gramedika penulisnya tidak
melakukannya. Perlu diperiksa satu per satu; 39 jendela.

| Jendela | Modul | Tanda | Alur inti |
|---|---:|---:|---:|
| DapurPemesanan | dapur | riwayat stok | 0 |
| DapurPengeluaran | dapur | riwayat stok | 0 |
| IPSRSCariPengambilanPenunjangUTD | ipsrs | riwayat stok | 0 |
| IPSRSPemesanan | ipsrs | riwayat stok | 0 |
| IPSRSPengeluaran | ipsrs | riwayat stok | 0 |
| TokoPemesanan | toko | riwayat stok | 0 |
| DapurCariHibah | dapur | riwayat stok | 0 |
| DapurCariPembelian | dapur | riwayat stok | 0 |
| DapurCariPemesanan | dapur | riwayat stok | 0 |
| DapurCariPengeluaran | dapur | riwayat stok | 0 |
| DapurCariReturBeli | dapur | riwayat stok | 0 |
| DapurHibah | dapur | riwayat stok | 0 |
| DapurInputStok | dapur | riwayat stok | 0 |
| DapurPembelian | dapur | riwayat stok | 0 |
| DapurReturBeli | dapur | riwayat stok | 0 |
| IPSRSCariHibah | ipsrs | riwayat stok | 0 |
| IPSRSCariPembelian | ipsrs | riwayat stok | 0 |
| IPSRSCariPemesanan | ipsrs | riwayat stok | 0 |
| IPSRSCariPengeluaran | ipsrs | riwayat stok | 0 |
| IPSRSCariReturBeli | ipsrs | riwayat stok | 0 |
| IPSRSHibah | ipsrs | riwayat stok | 0 |
| IPSRSInputStok | ipsrs | riwayat stok | 0 |
| IPSRSPembelian | ipsrs | riwayat stok | 0 |
| IPSRSPengambilanPenunjangUTD | ipsrs | riwayat stok | 0 |
| IPSRSReturBeli | ipsrs | riwayat stok | 0 |
| TokoCariPembelian | toko | riwayat stok | 0 |
| TokoCariPemesanan | toko | riwayat stok | 0 |
| TokoCariPenjualan | toko | riwayat stok | 0 |
| TokoCariPiutang | toko | riwayat stok | 0 |
| TokoCariReturBeli | toko | riwayat stok | 0 |
| TokoCariReturJual | toko | riwayat stok | 0 |
| TokoCariReturPiutang | toko | riwayat stok | 0 |
| TokoInputStok | toko | riwayat stok | 0 |
| TokoPembelian | toko | riwayat stok | 0 |
| TokoPenjualan | toko | riwayat stok | 0 |
| TokoPiutang | toko | riwayat stok | 0 |
| TokoReturBeli | toko | riwayat stok | 0 |
| TokoReturJual | toko | riwayat stok | 0 |
| TokoReturPiutang | toko | riwayat stok | 0 |

## Tabel yang sama sekali belum pernah ditulis

87 tabel. Tiga puluh yang paling banyak dipakai jendela Java: `pembayaran_pihak_ke3_bankmandiri` (15), `bangsal` (2), `booking_mcu_perusahaan_berhasil_registrasi` (2), `pengajuan_barang_medis` (2), `resep_luar_obat` (2), `resep_luar_racikan` (2), `surat_pemesanan_medis` (2), `toko_bayar_pemesanan` (2), `utd_pengambilan_medis` (2), `utd_pengambilan_penunjang` (2), `antrianiterasi` (1), `balasan_pengaduan` (1), `booking_mcu_perusahaan_pasien_baru` (1), `booking_periksa` (1), `booking_periksa_balasan` (1), `bukti_layanan_kedokteran_fisik_rehabilitasi` (1), `bukti_pemesanan` (1), `bukti_pemesanan_dapur` (1), `bukti_pemesanan_logistik` (1), `bukti_penagihan_piutang` (1), `detail_pengajuan_barang_medis` (1), `detail_permintaan_lab` (1), `detail_permintaan_stok_obat_pasien` (1), `detail_surat_pemesanan_medis` (1), `diet` (1), `hasil_endoskopi_faring_laring_gambar` (1), `hasil_endoskopi_hidung_gambar` (1), `hasil_endoskopi_telinga_gambar` (1), `hasil_pemeriksaan_echo_gambar` (1), `hasil_pemeriksaan_echo_pediatrik_gambar` (1).

## Batas analisis

- Kode Data yang tidak dirujuk antarmuka tidak dihitung (4 berkas: `DokterRepository.cs`, `Master/HapusBilaTakDipakai.cs`, `PenunjangRepository.cs`, `RawatJalanRepository.cs`).
- 4 panggilan simpan/ubah/hapus di jendela Java memakai nama tabel dari variabel dan tidak terbaca.
- Layar Java yang memposting jurnal atau riwayat stok dan hanya tersentuh editor master generik dinilai "hanya baca".
  Angka pasangan dan tabel tidak dikoreksi dengan aturan ini.
- Penulisan Gramedika yang nama tabelnya dirakit saat jalan atau lewat EF Core didaftar tangan di skrip.
- Perintah "kosongkan tabel" Menu U bisa menghapus tabel apa pun dan sengaja tidak dihitung.
- Logika di kelas Java yang bukan jendela (misalnya pembantu jurnal dan stok) tidak dihitung ke jendela pemanggilnya.
- Cetakan Jasper, validasi, hak akses, bridging dan pengaturan tidak dibandingkan.

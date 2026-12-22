# Peta fungsi Khanza → Gramedika

Dihasilkan `node tools/peta-fungsi.mjs --java ../simrs-khanza/src`. Jangan diubah tangan. Rincian per jendela ada di
[peta-fungsi.tsv](peta-fungsi.tsv), per tile di [peta-tile.tsv](peta-tile.tsv). Cara membaca dan hasil cek sampel ada di
[AUDIT_PETA_FUNGSI.md](AUDIT_PETA_FUNGSI.md).

**Ini analisis statis pada tingkat tabel.** "Belum ada" cukup dapat dipercaya. "Ada" adalah batas atas: tabelnya ditulis
Gramedika, tetapi validasi, jurnal, cetak dan cabang layarnya belum tentu setara.

## Ringkasan

| Ukuran | Ada | Total | Persen |
|---|---:|---:|---:|
| Pasangan tabel dan aksi tulis (tambah/ubah/hapus) yang dilakukan jendela Java | 2151 | 2202 | 98% |
| Tabel yang ditulis jendela Java dan juga ditulis Gramedika | 972 | 980 | 99% |
| Jendela Java yang menulis data, seluruh tulisannya ada | 710 | 743 | 96% |
| Jendela Java yang menulis data, minimal sebagian ada | 740 | 743 | 100% |

Angka di atas tidak memasukkan bridging, tabel sementara, catatan sistem, jurnal dan riwayat stok.

Dari 710 jendela yang seluruh tulisannya ada, 297 tercakup oleh layar master generik (tambah/ubah/hapus satu tabel).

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

Jendela yang menulis data dan belum seluruhnya ada: 33. Setiap jendela dihitung sekali, pada baris pertama yang cocok.

| Jenis | Jendela | Di antaranya sebagian | Dibuka dari alur inti |
|---|---:|---:|---:|
| Transaksi stok (riwayat stok, sebagian besar juga jurnal) | 5 | 5 | 2 |
| Pembayaran, tagihan dan jurnal tanpa stok | 21 | 19 | 5 |
| Formulir rekam medis dengan satu tabel isi | 0 | 0 | 0 |
| Formulir rekam medis dengan tabel tambahan | 2 | 2 | 0 |
| Surat dan persetujuan | 0 | 0 | 0 |
| Restore data terhapus | 0 | 0 | 0 |
| Lainnya (master, permintaan, pengaturan, pelayanan) | 5 | 4 | 1 |

## Semua jendela Java

| Status | Jendela |
|---|---:|
| tulis ada | 710 |
| tulis sebagian | 30 |
| hanya baca | 3 |
| baca ada | 513 |
| baca sebagian | 5 |
| belum ada | 0 |
| tanpa data | 29 |
| bridging | 241 |
| **Total** | 1531 |

## Per folder source Java

| Folder | Jendela | Menulis data | Tulis ada | Sebagian | Hanya baca | Belum ada | Aksi tulis tercakup |
|---|---:|---:|---:|---:|---:|---:|---:|
| bridging | 237 | 0 | 0 | 0 | 0 | 0 | - |
| dapur | 35 | 19 | 18 | 1 | 0 | 0 | 97% |
| grafikanalisa | 148 | 0 | 0 | 0 | 0 | 0 | - |
| informasi | 11 | 0 | 0 | 0 | 0 | 0 | - |
| inventaris | 35 | 30 | 29 | 1 | 0 | 0 | 99% |
| inventory | 117 | 63 | 60 | 3 | 0 | 0 | 98% |
| ipsrs | 43 | 22 | 21 | 1 | 0 | 0 | 97% |
| kepegawaian | 73 | 44 | 44 | 0 | 0 | 0 | 100% |
| keuangan | 168 | 71 | 51 | 17 | 3 | 0 | 94% |
| laporan | 107 | 11 | 11 | 0 | 0 | 0 | 100% |
| parkir | 3 | 2 | 2 | 0 | 0 | 0 | 100% |
| pcraicra | 12 | 10 | 10 | 0 | 0 | 0 | 100% |
| permintaan | 17 | 17 | 15 | 2 | 0 | 0 | 95% |
| perpustakaan | 16 | 12 | 12 | 0 | 0 | 0 | 100% |
| rekammedis | 252 | 228 | 226 | 2 | 0 | 0 | 99% |
| restore | 18 | 18 | 18 | 0 | 0 | 0 | 100% |
| setting | 34 | 30 | 30 | 0 | 0 | 0 | 100% |
| simrskhanza | 71 | 54 | 51 | 3 | 0 | 0 | 94% |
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
| D | 75 | 33 | 12 | 16 | 5 | 0 | 0 |
| E | 33 | 15 | 6 | 9 | 0 | 0 | 0 |
| F | 27 | 13 | 4 | 9 | 0 | 0 | 0 |
| G | 28 | 27 | 23 | 4 | 0 | 0 | 0 |
| H | 3 | 2 | 1 | 1 | 0 | 0 | 0 |
| I | 60 | 2 | 2 | 0 | 0 | 0 | 1 |
| J | 96 | 6 | 5 | 0 | 1 | 0 | 0 |
| K | 87 | 54 | 25 | 20 | 9 | 0 | 0 |
| L | 183 | 97 | 0 | 0 | 0 | 97 | 3 |
| M | 255 | 242 | 227 | 8 | 7 | 0 | 1 |
| N | 11 | 11 | 5 | 6 | 0 | 0 | 0 |
| O | 113 | 0 | 0 | 0 | 0 | 0 | 0 |
| P | 45 | 43 | 42 | 1 | 0 | 0 | 0 |
| Q | 16 | 12 | 12 | 0 | 0 | 0 | 0 |
| R | 10 | 10 | 10 | 0 | 0 | 0 | 0 |
| S | 25 | 18 | 5 | 12 | 1 | 0 | 0 |
| T | 16 | 16 | 16 | 0 | 0 | 0 | 0 |
| U | 30 | 29 | 21 | 8 | 0 | 0 | 0 |

Tile di luar menu L: 1041. Yang di Java menulis data tetapi tile Gramedika hanya menampilkan:
**24**.

## Celah terpenting

Diurutkan menurut berapa alur inti (registrasi, IGD, rawat jalan, rawat inap, kamar, kasir, penunjang, farmasi, pasien) yang
membuka jendela itu, lalu jumlah pembuka. Urutan ini ukuran keterhubungan, bukan frekuensi pemakaian di rumah sakit.

| Jendela | Modul | Alur inti | Pembuka | Tulis belum ada (tabel|aksi) |
|---|---:|---:|---:|---:|
| DlgPeriksaRadiologi | simrskhanza | 6 | 7 | gambar_radiologi tambah, order_out ubah |
| DlgCariObat | inventory | 4 | 6 | pcare_obat_diberikan tambah |
| DlgCariObat2 | inventory | 4 | 6 | pcare_obat_diberikan tambah |
| DlgBilingRalan | keuangan | 3 | 13 | tagihan_bpd_jabar tambah, tagihan_bpd_jateng tambah, tagihan_bpd_papua tambah, tagihan_briva tambah, tagihan_mandiri tambah |
| DlgCariPerawatanRalan | keuangan | 2 | 3 | pcare_tindakan_ralan_diberikan tambah |
| DlgCariPerawatanRanap | keuangan | 2 | 3 | pcare_tindakan_ranap_diberikan tambah |
| DlgIKBBayi | simrskhanza | 2 | 3 | bridging_dukcapil tambah |
| DlgBilingRanap | keuangan | 1 | 10 | tagihan_bpd_jabar tambah, tagihan_bpd_jateng tambah, tagihan_bpd_papua tambah, tagihan_briva tambah, tagihan_mandiri tambah |
| KeuanganHutangAsetIventarisBelumLunas | keuangan | 0 | 3 | pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganHutangDapurBelumLunas | keuangan | 0 | 3 | pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganHutangNonMedisBelumLunas | keuangan | 0 | 3 | pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganHutangObatBelumLunas | keuangan | 0 | 3 | pembayaran_pihak_ke3_bankmandiri tambah |
| DlgCariPermintaanLab | permintaan | 0 | 2 | detail_permintaan_lab tambah, lis_order_detail tambah, lis_order tambah |
| DlgCariPermintaanRadiologi | permintaan | 0 | 2 | order_in tambah |
| DlgPengeluaranHarian | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarBebanHutangLain | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPemesananAset | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPemesananDapur | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPemesananFarmasi | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPemesananNonMedis | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganBayarPesanToko | keuangan | 0 | 2 | pembayaran_pihak_ke3_bankmandiri hapus, pembayaran_pihak_ke3_bankmandiri tambah, toko_bayar_pemesanan hapus, toko_bayar_pemesanan tambah, tokopemesanan ubah |
| MasterTemplatePemeriksaanDokter | rekammedis | 0 | 2 | template_pemeriksaan_dokter hapus |
| DapurCariPemesanan | dapur | 0 | 1 | bukti_pemesanan_dapur tambah |
| DlgCariPemesanan | inventory | 0 | 1 | bukti_pemesanan tambah |
| DlgKasirRalan | simrskhanza | 0 | 1 | bayar_detail_periksa_lab_perujuk hapus, bayar_detail_periksa_lab hapus, bayar_operasi_dokter_anak hapus, bayar_operasi_dokter_anestesi hapus, bayar_operasi_dokter_pjanak hapus (+16) |
| DlgLhtPembayaranPihakKe3BankMandiri | keuangan | 0 | 1 | pembayaran_pihak_ke3_bankmandiri ubah |
| InventarisCariPemesanan | inventaris | 0 | 1 | inventaris_bukti_pemesanan tambah |
| IPSRSCariPemesanan | ipsrs | 0 | 1 | bukti_pemesanan_logistik tambah |
| KeuanganBayarJMDokter | keuangan | 0 | 1 | pembayaran_pihak_ke3_bankmandiri tambah |
| KeuanganCariBayarJMDokter | keuangan | 0 | 1 | pembayaran_pihak_ke3_bankmandiri hapus |
| KeuanganCariPenagihanPiutangPasien | keuangan | 0 | 1 | bukti_penagihan_piutang tambah |
| KeuanganHutangToko | keuangan | 0 | 1 | pembayaran_pihak_ke3_bankmandiri tambah, toko_bayar_pemesanan tambah, tokopemesanan ubah |
| RMPelaporanEfekSampingObat | rekammedis | 0 | 0 | monitoring_efek_samping_obat hapus, monitoring_efek_samping_obat tambah, monitoring_efek_samping_obat ubah |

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

8 tabel. Tiga puluh yang paling banyak dipakai jendela Java: `pembayaran_pihak_ke3_bankmandiri` (15), `toko_bayar_pemesanan` (2), `detail_permintaan_lab` (1), `lis_order` (1), `lis_order_detail` (1), `monitoring_efek_samping_obat` (1), `order_in` (1), `order_out` (1).

## Batas analisis

- Kode Data yang tidak dirujuk antarmuka tidak dihitung (4 berkas: `DokterRepository.cs`, `Master/HapusBilaTakDipakai.cs`, `PenunjangRepository.cs`, `RawatJalanRepository.cs`).
- 4 panggilan simpan/ubah/hapus di jendela Java memakai nama tabel dari variabel dan tidak terbaca.
- Layar Java yang memposting jurnal atau riwayat stok dan hanya tersentuh editor master generik dinilai "hanya baca".
  Angka pasangan dan tabel tidak dikoreksi dengan aturan ini.
- Penulisan Gramedika yang nama tabelnya dirakit saat jalan atau lewat EF Core didaftar tangan di skrip.
- Perintah "kosongkan tabel" Menu U bisa menghapus tabel apa pun dan sengaja tidak dihitung.
- Logika di kelas Java yang bukan jendela (misalnya pembantu jurnal dan stok) tidak dihitung ke jendela pemanggilnya.
- Cetakan Jasper, validasi, hak akses, bridging dan pengaturan tidak dibandingkan.

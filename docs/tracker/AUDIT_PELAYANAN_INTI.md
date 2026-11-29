# Audit awal pelayanan inti — 24 November 2026

Audit statis terbatas pada jalur berikut, bukan audit seluruh tombol. Sumber pembanding adalah Java di `../simrs-khanza/src` dan kode kerja Avalonia. Status di bawah tidak menyatakan siap produksi. Uji transaksi memakai data sintetis; belum diuji pada salinan database RS.

| Alur | Bukti dan temuan | Pekerjaan berikutnya |
|---|---|---|
| Farmasi: pembelian langsung | `inventory/DlgPembelian.java` menyimpan `pembelian`/`detailbeli`, stok gudang, riwayat `Pengadaan`, data batch, opsi pembaruan harga, dan jurnal debit `Pengadaan_Obat` + PPN Masukan / kredit akun bayar. `PembelianRepository` dan `PembelianView` kini mengimplementasikan alur tersebut dari tile `btnPembelian`; pemesanan/penerimaan kredit tetap di `btnPemesanan`. | `PembelianTests` lulus pada MariaDB sintetis; klik layar, pemakaian bersama Java dan database RS belum diuji. Pembelian langsung dibayar penuh melalui akun bayar dan tidak membuat utang supplier. Saat batch aktif, layar baru mewajibkan tanggal kedaluwarsa agar stok tidak tercatat tanpa `data_batch`; handler Java hanya memeriksa nomor batch dan melewatkan pembuatan `data_batch` bila tanggal kosong. |
| Farmasi: retur pembelian | `inventory/DlgReturBeli.java` menyimpan `returbeli`/`detreturbeli`, mengurangi stok depo dan sisa batch, mencatat riwayat `Retur Beli`, lalu menjurnal debit `Retur_Ke_Suplayer` dan kredit `Kontra_Retur_Ke_Suplayer`. `ReturBeliView` memulai retur dari satu faktur pembelian, membatasi jumlah kumulatif dengan jumlah asal/stok, dan dapat membatalkan retur tersimpan dengan mengembalikan stok serta membalik jurnal yang tersimpan. | Fixture mencakup retur nonbatch dan batch, konversi unit ke satuan terkecil, batas retur ulang, jurnal, rollback dan pembatalan. `ReturBeliTests` lulus pada MariaDB sintetis; layar, penggunaan bersama Java dan database RS belum diuji. Cetak belum tersedia; retur dibatasi ke satu faktur per dokumen. Pembatalan memakai pembalik dari jurnal asli yang tersimpan. Handler Java menghitung ulang akun dan mengulang sisi debit/kredit yang sama; perubahan ini mencegah saldo jurnal tetap bertambah ketika transaksi dibatalkan dan menjaga akun asal bila pengaturan sudah berubah. |
| Farmasi: penjualan dan retur jual | Jual Bebas batch dan nonbatch menulis nota dan pelunasan. `inventory/DlgReturJual.java` menjadi acuan retur dari nota asal: header `returjual`, rincian `detreturjual`, stok masuk, riwayat dan jurnal. Retur mensyaratkan nota lunas dan membatasi jumlah kumulatif per barang, batch dan faktur. | `ReturJualTests` mencakup skenario nonbatch, sedangkan `PelunasanPenjualanTests` mencakup dua batch dan pembatalannya setelah verifikasi Kasir. Retur mendukung PDF dan pembatalan Admin Utama dengan pembalik stok, sisa batch dan jurnal. PPN, ongkir, racikan, diskon dan biaya tambahan masih terbuka. Klik manual, database RS dan penggunaan bersama Java masih terbuka. |
| Laboratorium | `LabPeriksaRepository.SaveAsync`/`DeleteAsync` menulis atau menghapus pemeriksaan dalam transaksi, tetapi guard billing `EnsureNotLockedAsync` dilakukan sebelum transaksi dan kode tersebut belum memposting jurnal. Java `DlgPeriksaLaboratorium.java:3094` menyiapkan jurnal. | Jangan menilai setara atau siap operasional: audit semua kategori, jurnal dan pembalik, stok/BHP, permintaan/hasil, izin, rollback serta perlombaan dengan billing. |
| Radiologi | `RadiologiPeriksaRepository.SaveAsync`/`DeleteAsync` menulis pemeriksaan, hasil, dan BHP; guard billing dilakukan sebelum transaksi dan kode tersebut belum memposting jurnal. Java `DlgPeriksaRadiologi.java:2294` menyiapkan jurnal. | Audit jurnal/pembalik, konsekuensi stok BHP, hak akses, permintaan/hasil dan penguncian lintas koneksi sebelum menyatakan aman. |
| Kasir | `KasirRepository.MarkPaidAsync` dan `BayarRanapAsync` mengunci `reg_periksa`; rawat inap membatasi komponen yang dapat dilunasi dan memposting jurnal. Tes dua koneksi fixture menunjukkan simpan tindakan menunggu kunci kunjungan lalu menolak setelah billing dikomit. | Tes arah sebaliknya juga lulus menggunakan `KasirRepository.MarkPaidAsync`; uji interaksi dengan klien Java yang belum terbukti mengikuti kunci yang sama. Audit rincian, deposit, pelunasan, rollback dan hak `kasir_ralan`/`billing_ralan`/`billing_ranap` per cabang. |
| IGD | `IgdView.OnSimpanClick` membuat registrasi lewat `RegistrasiRepository`; edit/hapus pada layar ini masih placeholder. `IgdRepository.SaveTriaseAsync` menyimpan triase; pemilihan poli menggunakan daftar kode tetap. | Cocokkan alur registrasi, triase, izin, kode poli yang dikonfigurasi RS, validasi dan perubahan data dengan `DlgIGD.java` dan dialog triase. |
| Pasien | `PasienRepository.NextNoRekamMedisAsync` menggunakan jumlah pasien + 1 dengan pola `D`; `DlgPasien.java:10030` memakai konfigurasi penomoran Khanza. Hitungan ini dapat bertabrakan ketika nomor tidak berurutan atau pengguna membuat pasien bersamaan. | Implementasikan aturan penomoran yang dikonfigurasi Khanza dan pengujian konkurensi, periksa duplikasi identitas, seluruh field dan hak simpan/ubah/hapus. |

Jalur-jalur lain, seluruh popup, pengujian hak akses per aksi, serta rekonsiliasi data dan jurnal belum diaudit. Jangan menggunakan daftar ini sebagai pengganti audit per kontrol di `status.json`.

## Pelunasan registrasi dan jual bebas (25 November 2026)

- **Kasir Rawat Jalan** dapat mencatat pelunasan biaya registrasi saja memakai satu akun pembayaran tanpa biaya admin. Pembanding `keuangan/DlgBilingRalan.java` memakai nomor `/RJ`, billing, detail akun, jurnal registrasi dan riwayat Sadewa. Semua perubahan dan status lunas dikomit bersama setelah konteks dan nilai yang dikonfirmasi diperiksa ulang. Bukti lunas tersedia sebagai PDF dari rincian yang tersimpan.
- **Jual Bebas** di Farmasi untuk pasien dengan nomor RM merekam nota `PJ` pada lokasi `F.A`. Penjualan batch memakai harga dan HPP dari batch/faktur. Katalog diurutkan menurut kedaluwarsa dan memakai pengaturan pembulatan pada profil. Cabang nonbatch tetap memakai harga kelipatan Rp100. PPN, biaya tambahan, racikan, diskon dan jenis penjualan selain Jual Bebas masih terbuka.
- Saat `set_nota.verifikasi_penjualan_di_kasir` aktif, Farmasi menyimpan nota berstatus `Belum Dibayar`. Pilih **Penjualan Farmasi** di Kasir untuk mengisi akun bayar dan jumlah diterima. Mengikuti `inventory/DlgCariPenjualan.java:1554`, stok, batch, riwayat, jurnal kas/pendapatan dan HPP/persediaan, serta Sadewa baru dicatat pada pembayaran. Aplikasi mengunci nota dan memeriksa ulang total dan stok sebelum menulis. Jika stok kurang atau jurnal gagal, transaksi dibalik dan nota tetap menunggu. Hak `kasir_ralan` diperlukan untuk verifikasi. Akun bayar, status dan seluruh dampak transaksi disimpan bersama, berbeda dari Java yang mengubah akun sebelum transaksi.
- **Retur Jual Bebas batch** memakai harga jual yang tersimpan di nota asal dan menambah stok serta sisa batch pada faktur yang sama. Bila Admin Utama membatalkan retur, stok dan sisa batch dikurangi kembali dan jurnal asal dibalik. Jika salah satunya sudah tidak cukup, pembatalan gagal tanpa perubahan. Pembatalan memakai pasangan debit/kredit dari jurnal yang tersimpan, termasuk ketika rekening di pengaturan sudah berubah.
- **Pelunasan tindakan Ranap** tetap diblokir. `DlgRawatInap.java` memposting debit suspensi dan kredit pendapatan saat input, sementara `DlgBilingRanap.java:7566` juga mengkredit pendapatan saat pelunasan. Rekonsiliasi kedua posting pada konfigurasi RS diperlukan sebelum membuka cabang ini. Deposit, layanan lain, pelunasan campuran, perubahan stok batch dan penggunaan bersamaan dengan klien Java belum diuji.
- `PelunasanPenjualanTests` pada skema Khanza kosong di MariaDB memeriksa nota/detail, status, mutasi, jurnal, bukti tersimpan, izin dan rollback ketika pembayaran kurang atau rekening tidak dikonfigurasi. Uji ini memakai data sintetis dan membandingkan efek database dengan cabang sumber Java, tanpa menjalankan klien Java.

## Tagihan gabungan Rawat Jalan (26 November 2026)

- Kasir memakai tarif tindakan yang tersimpan, pemeriksaan Lab dan Radiologi yang tercatat, biaya item Lab berdasarkan kunci pemeriksaan, serta total pemberian obat termasuk embalase dan tuslah. Permintaan yang menunggu tetap terlihat sebagai penghalang pelunasan sampai dituntaskan atau dibatalkan. Penjualan tunai Farmasi tetap memiliki nota sendiri. PPN obat mengikuti flag legacy di set_nota.
- Pelunasan memuat ulang tagihan dengan kunci kunjungan. Perubahan rincian mengharuskan konfirmasi ulang. Pemeriksaan Lab/Radiologi dan input obat lewat Barcode memakai kunci yang sama. Snapshot billing, nota, jurnal dan status lunas dikomit bersama. Bukti PDF membaca snapshot billing.
- Pemetaan pendapatan merujuk DlgBilingRalan.java. Jika saldo suspen untuk kunjungan sudah terbentuk saat pelayanan, pelunasan mengkredit rekening suspen agar pendapatan tidak dicatat ulang. Selisih yang belum diposting masuk rekening pendapatan layanan. Saldo suspen tidak wajar atau alokasi ambigu menghentikan transaksi. Ini berbeda dari kode pelunasan Java yang mengkredit pendapatan langsung. Saldo dan pemetaan rekening RS perlu direkonsiliasi sebelum penggunaan operasional bersamaan dengan Java.
- Ruang lingkup pelunasan menggunakan satu akun bayar tanpa biaya admin. Deposit, piutang, retur obat kunjungan, operasi, tagihan obat langsung, tambahan dan potongan tetap diarahkan ke Kasir Khanza.

Sejak 28 November 2026 piutang dapat dicatat di Kasir ([bagian piutang](#piutang-pasien-28-november-2026)).

## Penguncian pelunasan dan cetak ulang kuitansi (26 November 2026)

- Kasir hanya mencatat pelunasan melalui transaksi yang menyimpan nota, rincian pembayaran, billing, jurnal dan status bayar. Jalur lama yang hanya menandai status lunas telah dihapus.
- Kuitansi PDF memakai nomor dan waktu dari nota, rincian billing, serta akun dan nominal dari detail pembayaran. Tombol cetak ulang membaca snapshot pelunasan tanpa menulis nota atau jurnal tambahan.
- Uji Avalonia headless mengirim dua klik dan memeriksa bahwa satu dialog konfirmasi terbuka. Uji MariaDB memakai dua koneksi kasir, lalu memaksa kegagalan insert detail jurnal setelah header disimpan untuk memverifikasi rollback. Dua kali baca kuitansi mengembalikan pembayaran yang sama dengan jumlah nota dan jurnal tetap.

## Piutang pasien (28 November 2026)

Kasir dapat menyimpan tagihan sebagai piutang dengan uang muka, dan jendela **Piutang Pasien** mencatat serta membatalkan cicilan (`KasirRepository.Piutang.cs`, `PiutangPasienService`, pembanding `DlgBilingRalan`, `DlgBilingRanap`, `DlgBayarPiutang`). Rincian, perbedaan dari Khanza dan bagian yang belum ada di [log 12](../handover/12-SESSION-2026-11-27.md#piutang-pasien). Uji memakai MariaDB sintetis; belum diuji pada database RS atau bersama klien Java.

## Deposit, tambahan dan potongan biaya di Kasir (28 November 2026)

Bagian ini menggantikan batas pada dua bagian sebelumnya untuk deposit rawat inap, tambahan dan potongan biaya. Pembanding: `DlgBilingRalan.java` dan `DlgBilingRanap.java` (`MnTambahan`, `MnPotongan`, `isKembali` dan simpan nota).

- Kasir menambah dan menghapus **Tambahan Biaya** (hak `tambahan_biaya`) dan **Potongan Biaya** (hak `potongan_biaya`) pada kunjungan yang belum ditagih (`KasirRepository.Penyesuaian.cs`, `PenyesuaianWindow`). Nama paling panjang 60 huruf, unik per kunjungan; nilai lebih dari nol, paling banyak empat desimal. Perubahan memakai kunci kunjungan yang sama dengan pelunasan. Biaya bayi rawat gabung dicatat pada No. Rawat ibu.
- Keduanya masuk tagihan Rawat Jalan dan Rawat Inap sebagai baris `Tambahan` dan `Potongan` (negatif), disimpan ke `billing` seperti Khanza, dan dijurnal ke `Tambahan_Ralan`/`Potongan_Ralan` atau `Tambahan_Ranap`/`Potongan_Ranap`.
- Potongan yang melebihi tagihan, atau nilai negatif pada tabel tambahan/potongan, menahan pelunasan. Tagihan yang habis oleh potongan disimpan tanpa akun bayar dan tetap dijurnal.
- Deposit rawat inap (jumlah `deposit.besar_deposit`) mengurangi yang harus dibayar. Nota menyimpan `Uang_Muka`, jurnal mendebit `Uang_Muka_Ranap`, dan `tagihan_sadewa` mencatat total tagihan dengan jumlah bayar total dikurangi deposit.
- Deposit melebihi tagihan: tanpa pembayaran baru, selisih dikredit ke `Sisa_Uang_Muka_Ranap` dan dicatat di `pengembalian_deposit`; `tagihan_sadewa` tidak ditulis, mengikuti Khanza. Judul jurnalnya "PEMBAYARAN", sedangkan Khanza menulis "PIUTANG" pada cabang ini.
- Piutang bersama deposit: `piutang_pasien.uangmuka` berisi uang muka ditambah deposit.
- Kuitansi PDF menampilkan deposit yang diperhitungkan dan sisa yang dikembalikan.
- Masih diarahkan ke Kasir Khanza: deposit pada kunjungan rawat jalan (billing Khanza tidak memperhitungkannya), deposit atau penyesuaian pada bayi rawat gabung, kunjungan yang sudah punya catatan pengembalian deposit, tambahan per baris di `temporary_tambahan_potongan`, retur obat, obat langsung, dan biaya service.
- Belum ada: tombol input deposit di layar Kasir (deposit tetap dari layar **Deposit Pasien**).
- `KasirPenyesuaianTests` lulus pada MariaDB sintetis. Alur tambah biaya lalu bayar diklik lewat tes headless sementara dengan database sementara. Belum diuji: database RS atau salinannya dan bersamaan dengan klien Java.

## Batal nota di Kasir (28 November 2026)

Tombol **Batalkan Nota** di Kasir (`KasirRepository.Batal.cs`) tampil pada kunjungan yang sudah punya nota. Pembanding: menu **Hapus Nota Salah** (`MnHapusTagihan`) pada `DlgBilingRalan.java` dan `DlgBilingRanap.java`.

- Hak `hapus_nota_salah` ditambah hak billing jenis kunjungannya (`billing_ranap`, atau `kasir_ralan`/`billing_ralan`).
- Konfirmasi menampilkan nomor nota, uang yang tercatat diterima, deposit dan pengembalian deposit. Rencana yang dikonfirmasi diperiksa ulang di dalam transaksi; bila nota berubah, pembatalan ditolak.
- Dalam satu transaksi: jurnal dibalik, lalu `billing`, nota dan detail penerimaannya, `piutang_pasien` dan detailnya, `tagihan_sadewa`, `pengembalian_deposit` (rawat inap) serta tagihan bank berstatus `Pending` (BPD Jateng, Papua, Jabar, Mandiri, BRIVA) dihapus, dan `status_bayar` kembali `Belum Bayar`. Deposit pasien tidak dihapus.
- Bayi rawat gabung dibuka bersama ibunya, kecuali bayi yang punya baris `billing` sendiri. Pembatalan dari No. Rawat bayi tanpa nota diarahkan ke ibunya.
- Judul jurnal mengikuti Khanza: `PEMBATALAN PEMBAYARAN ...` atau `PEMBATALAN PIUTANG ...`.

Berbeda dari Khanza:

- **Jurnal dibalik dari jurnal pelunasan yang tersimpan**, baris demi baris. Khanza menghitung ulang dari rincian billing dan pengaturan rekening saat pembatalan, sehingga bisa berbeda bila rekening sudah diganti. Yang dipakai adalah jurnal terbaru di antara pelunasan dan pembatalan kunjungan itu, dan total debetnya harus mencakup uang diterima ditambah piutang.
- Ditolak bila sudah ada cicilan (`bayar_piutang`), piutang sudah masuk penagihan (`detail_penagihan_piutang`), atau status maupun sisa piutang sudah berubah. Khanza tidak memeriksanya.
- Ditolak bila jurnal pelunasan tidak ditemukan atau tidak cocok, termasuk billing parsial, dan bila kunjungan punya nota rawat jalan sekaligus rawat inap. Selesaikan lewat Khanza.

Nota rawat jalan yang disimpan aplikasi ini tidak bisa dibatalkan lewat Khanza: `billing.no` kosong, sedangkan Khanza menganggap nota tanpa baris `No.Nota` sebagai billing parsial. Batalkan dari aplikasi ini.

Belum ada: batal billing parsial, pembatasan tanggal pembatalan (Khanza juga tidak membatasinya), dan pencatatan alasan pembatalan.

`KasirBatalNotaTests` lulus pada MariaDB sintetis. Bayar lalu batalkan nota rawat jalan diklik lewat tes headless sementara dengan database sementara. Belum diuji: database RS atau salinannya dan bersamaan dengan klien Java.

## Validasi, pembatalan dan penyerahan resep (27 November 2026)

Layar **Farmasi > Daftar Resep Dokter** (`DaftarResepView`, `PilihObatWindow`, `ValidasiResepService`) kini dapat memproses resep, sebelumnya baca saja. Pembanding: `inventory/DlgDaftarPermintaanResep.java`, `DlgCariObat.java`, `DlgCariObat2.java`, `DlgPemberianObat.java` dan `webapps/penyerahanresep`.

- Hak `beri_obat` untuk validasi, pembatalan dan penyerahan; `resep_dokter` hanya melihat.
- Rawat jalan: depo `set_depo_ralan`, cadangan `set_lokasi`; harga kolom `ralan` atau `h_beli` ditambah `set_harga_obat_ralan`; rekening `set_akun_ralan`.
- Rawat inap: kamar aktif (atau terakhir) menentukan kelas dan bangsal; depo `set_depo_ranap`, lalu stok bangsal atau depo utama sesuai `set_lokasi.asal_stok`; harga kolom kelas atau `h_beli` ditambah `set_harga_obat_ranap`; rekening `set_akun_ranap`.
- Pembulatan per Rp100 mengikuti pengaturan koneksi (PEMBULATANHARGAOBAT). Mode batch memakai satu batch berkadaluarsa terdekat per obat. Java rawat inap pada cabang kenaikan harga mengurutkan kadaluarsa terjauh; di sini disamakan dengan rawat jalan.
- Racikan: `obat_racikan` dan `detail_obat_racikan`. Obat yang sama di dalam dan di luar racikan digabung menjadi satu baris `detail_pemberian_obat`, karena kunci utamanya tidak memuat racikan; jumlah, embalase, tuslah dan total dijumlahkan.
- Jumlah (0 sampai jumlah resep), embalase dan tuslah dapat diubah; awalnya dari `set_embalase`, untuk setiap baris termasuk bahan racikan.
- Tambah atau ganti obat: obat aktif berstok di depo, aturan pakai wajib untuk obat di luar racikan. Pengganti bahan racikan tetap dalam racikannya. Resep dokter tidak diubah.
- Validasi menulis seluruh perubahan dalam satu transaksi. Harga atau batch yang berubah sejak dimuat, stok kurang, billing terverifikasi, kunjungan batal, obat nonaktif yang tetap diberikan atau rekening kosong membatalkan seluruhnya.
- Batal validasi: seluruh resep. Stok, `data_batch`, riwayat (`Hapus`), catatan obat dan racikan dikembalikan, jurnal dibalik, resep menunggu lagi. Ditolak bila sudah diserahkan, billing, ada retur obat itu pada kunjungan, tidak ada catatan pada waktu validasi, ada resep lain pada waktu yang sama, atau lewat 48 jam bagi selain Admin Utama.
- Urutan kunci: kunjungan, resep, stok. Dua validasi atau dua pembatalan bersamaan hanya satu yang berhasil.
- Penyerahan mengisi waktu serah resep rawat jalan.
- `ValidasiResepTests` lulus pada MariaDB sintetis. Belum diuji: database RS atau salinannya, penggunaan bersamaan dengan klien Java, dan klik dialog konfirmasi di aplikasi.
- Belum ada: resep pulang di layar ini, hapus per obat, pilihan depo dan jenis harga, hitung kandungan/kapasitas racikan, ubah nama atau jumlah bungkus racikan, input parsial, telaah resep, etiket, antrean apotek, foto bukti, kirim obat PCare.

## Jurnal Laboratorium dan Radiologi (27 November 2026)

Bagian ini menggantikan temuan 24 November pada tabel di atas untuk jurnal dan letak cek billing: cek billing sudah berada di dalam transaksi dengan kunci kunjungan, dan jurnal kini diposting (`PenunjangJurnal`, dipakai `LabPeriksaRepository` PK/PA/MB dan `RadiologiPeriksaRepository`).

- Simpan: suspen/pendapatan, jasa dokter, petugas, KSO, sarana, perujuk, menejemen, serta HPP/persediaan BHP, mengikuti `DlgPeriksaLaboratorium*.java` dan `DlgPeriksaRadiologi.java`; rekening dari `set_akun_ralan`/`set_akun_ranap`. Radiologi menambahkan nilai `beri_bhp_radiologi` ke BHP. Rekening yang kosong membatalkan seluruh simpan.
- Item permintaan berstatus bayar `Sudah` tidak dijurnal. Item di luar permintaan tetap dijurnal; Java melewatkannya.
- Hapus: jurnal dibalik dalam transaksi yang sama. Jurnal tidak menyimpan kunci pemeriksaan, sehingga saldo suspen kunjungan dibandingkan dengan nilai seluruh pemeriksaan unit itu. Saldo nol (data versi aplikasi sebelumnya) dihapus tanpa pembalik; saldo kurang dari nilai pemeriksaan ditolak dan diarahkan ke Khanza. Java selalu membalik.
- Data yang pernah disimpan versi aplikasi sebelumnya tetap tanpa jurnal dan perlu direkonsiliasi bagian keuangan.
- `JurnalPenunjangTests` lulus pada MariaDB sintetis (batasan relasi dilepas pada skema uji ini). Belum diuji: database RS atau salinannya, bersamaan dengan klien Java, dan klik di aplikasi.
- Masih terbuka: audit hak akses per aksi, perubahan tarif/pemeriksaan tersimpan, gambar radiologi dan alur permintaan penuh.

## Obat langsung dan retur obat di Kasir (29 November 2026)

Pembanding: `keuangan/DlgBilingRalan.java` dan `DlgBilingRanap.java`, khususnya `MnObatLangsung`, `MnReturJual`, `prosesCariObat`, `prosesCariKamar`, perhitungan tagihan, serta jurnal Ranap.

- **Obat & BHP Langsung** dapat diatur atau dihapus sebelum nota dibuat. Nilainya masuk tagihan Ralan maupun Ranap sebagai jenis `Obat`; biaya mengikuti pengaturan PPN obat Khanza, dan jurnal pendapatan mengikuti akun obat yang dipakai Khanza. Perubahan memakai kunci kunjungan, memeriksa izin billing dan menolak kunjungan yang sudah ditagih.
- **Retur Obat Ranap** memilih obat yang diberikan pada kunjungan, membatasi jumlah dengan sisa kumulatif, dan memakai HPP pada `detail_pemberian_obat`. Satu dokumen hanya untuk satu lokasi stok asal. Penyimpanan dalam transaksi yang sama menulis `returjual`/`detreturjual`, menaikkan `gudangbarang` dan batch bila ada, serta mencatat `riwayat_barang_medis`. Hak `retur_dari_pembeli` diperlukan. Tagihan menampilkan kuantitas dan nilai retur negatif; jurnal pelunasan memetakan retur, HPP dan persediaan ke akun Ranap.
- **Retur Obat Ralan** dapat dicatat hanya sebelum nota dibuat. `DlgBilingRalan.java` tidak menyediakan retur kontekstual dan `set_akun_ralan` tidak memiliki rekening khusus retur; aplikasi menambah alur koreksi pra-billing dengan rekening kontra-pendapatan `Retur_Dari_pembeli` dari `set_akun`, serta HPP dan persediaan Ralan. Ini perlu direkonsiliasi oleh keuangan sebelum operasional.
- **Pembatalan retur** tersedia sebelum billing untuk Ralan dan Ranap. Stok dikurangi kembali, batch dikurangi bila digunakan, riwayat dicatat sebagai `Hapus`, dan dokumen dihapus. Pembatalan ditolak bila stok sudah terpakai, batch berubah, atau tagihan/nota telah disimpan. Karena retur kontekstual belum membuat jurnal sebelum billing, pembatalan tidak membuat jurnal balik.
- Berbeda dari pemeriksaan jumlah di Java yang hanya membandingkan dengan jumlah pemberian, aplikasi mengurangi retur terdahulu saat menghitung sisa. Pengelompokan sisa retur juga memakai lokasi, obat, batch dan faktur agar retur di satu lokasi tidak mengurangi persediaan lokasi lain.
- Pembatalan validasi resep di Farmasi menolak obat dengan retur Kasir aktif pada kunjungan, lokasi, obat, batch dan faktur yang sama. Retur harus dibatalkan melalui Kasir lebih dulu agar stok dari jumlah yang sama tidak dikembalikan dua kali.
- Fixture `ResepBatchReturSebagianPelunasanDanBatalNotaTerekonsiliasi` menjalankan validasi resep batch, retur sebagian, penyerahan, pelunasan, batal nota dan batal retur. Pemeriksaannya mencakup saldo stok gudang dan batch, kuitansi tersimpan, saldo per rekening, serta penolakan pembatalan retur saat nota aktif. Batal nota mempertahankan retur pra-billing dan membalik jurnal pelunasan. Batal retur setelah nota dibuka mengurangi stok dan memulihkan nilai tagihan.
- Kategori rincian retur dikirim sebagai parameter SQL agar Kasir mengenalinya sebagai `Retur Obat`. Kategori yang salah sebelumnya membuat pelunasan ditolak karena baris negatif dianggap komponen tagihan yang belum didukung.
- Jurnal retur Ranap memakai rekening HPP secara eksplisit. Di `DlgBilingRanap.java`, baris berlabel HPP memasukkan kode HPP tetapi filter pencarian baris yang sudah ada memakai kode rekening persediaan; implementasi ini tidak menggabungkan kredit HPP ke baris persediaan.
- `KasirObatLangsungReturTests` lulus bersama 41 tes skema penuh pada MariaDB sintetis. Cakupannya juga meliputi simpan/hapus nominal, retur Ralan dan Ranap, pembatasan jumlah, stok, riwayat, pembatalan, dan penguncian setelah lunas. Skenario pelunasan batch memakai Ralan tanpa PPN. Klik manual, database RS, rekonsiliasi akun dan PPN RS, serta penggunaan bersamaan dengan klien Java masih terbuka.
- Belum tersedia: retur bayi rawat gabung melalui tagihan ibu, retur setelah nota tersimpan, batal retur setelah billing, serta pilihan baris tagihan yang diikutkan seperti centang billing Khanza. Jalur tersebut tetap diselesaikan melalui Khanza.

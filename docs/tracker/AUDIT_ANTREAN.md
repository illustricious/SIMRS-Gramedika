# Audit antrean dibandingkan Khanza — 29 November 2026

## Kesimpulan

**Belum siap sebagai pengganti penuh antrean operasional Khanza.** Pemeriksaan ini menggunakan source Khanza lokal dan data sintetis, tidak membuktikan alur pada perangkat rumah sakit. Beberapa papan dan pencatatan nomor ada, tetapi pengambilan tiket, suara angka dan uji bersama perangkat/klien lain masih terbuka.

| Bagian | Perbandingan dan status |
|---|---|
| Nomor registrasi/poli | `RegistrasiService` menghasilkan `no_reg` berdasarkan profil urutan dokter, poli atau dokter+poli, dengan dasar registrasi atau booking serta kuota opsional. `NomorAntreanTests` menguji pilihan itu pada fixture. Dua loket bersamaan dan pencocokan konfigurasi nyata belum diuji. |
| Tiket antrean loket | Menu Cetak Antrian Loket masih `Pending`; tidak ada alur kiosk/tiket `antriloketcetak` di Gramedika. |
| Pemanggilan loket | Layar operator dan display memakai tabel `antriloket`, polling lima detik, dan hanya bunyi bel. Khanza `KhanzaAntrianLoket` juga membacakan nomor dan loket menggunakan rekaman; fitur suara angka belum ada. Antrian Loket 2 belum ada. Tabel ini MyISAM: penggantian delete+insert tidak menjadi atomik hanya karena dibungkus transaksi. Panggilan yang sama dapat tidak dibunyikan ulang jika display tidak melihat perubahan. |
| Papan poli | Ada papan jadwal dan daftar pasien per dokter/poli berdasarkan `reg_periksa`, serta pembaca penanda `antripoli`. Java `DlgKasirRalan.ppMasukPoliBtnPrint` menulis `antripoli` dan `mutasi_berkas`; tombol Panggil Masuk Poli pada Kasir Gramedika kini menjalankan kedua efek itu untuk pengguna berhak `kasir_ralan`. Gramedika menolak kunjungan batal, ranap atau bukan hari ini karena papan menampilkan antrean hari ini; Java tidak memeriksa hal ini. Panggilan berkas dan penanda tidak atomik lintas MyISAM/InnoDB, dan kegagalan penanda setelah berkas tersimpan dilaporkan terpisah. |
| Farmasi | Papan Apotek 2, racikan dan nonracikan membaca resep dan penanda `antriapotek2/3`. Tombol Panggil Validasi dan Panggil Penyerahan di Daftar Resep kini mengirim penanda untuk resep rawat jalan dengan izin `beri_obat`; tombol dapat diulang dan tidak mengubah status resep. Khanza mengirimnya saat membuka alur validasi/penyerahan, jadi langkah eksplisit berbeda. Apotek versi 1 belum tersedia. |
| Lab/radiologi | Papan PK/PA/MB dan radiologi tersedia. Kode hasil Lab menulis penanda hasil; Radiologi menulis penanda sampel dan hasil. Pembaca papan serta seluruh rangkaian panggilan perlu uji ujung ke ujung; penulis panggilan sampel Lab belum ditemukan dalam pencarian ini. |

## Batas sinkronisasi dan uji

- Papan Khanza PHP dan Gramedika memakai penanda yang sama dan mengubah status menjadi `0` setelah dibaca. Papan yang lebih dulu membaca bisa menghabiskan sinyal sehingga papan lain tidak berbunyi. Varian Apotek 2 racikan/nonracikan juga melakukan reset bersama seperti PHP Khanza. Penggunaan beberapa papan dan Java bersamaan belum diuji.
- Penanda farmasi dan loket di skema acuan memakai MyISAM. Panggilan farmasi meniru `DELETE` lalu `INSERT` Java, bukan transaksi atomik; panggilan bersamaan atau gangguan di antara kedua perintah dapat kehilangan sinyal.
- Fixture sintetis menguji urutan nomor registrasi, pengiriman dan panggil ulang validasi/penyerahan farmasi, pembacaan serta reset penanda papan; pemanggilan poli dan pencatatan berkas juga diuji termasuk izin, panggil ulang, validasi kunjungan dan kegagalan penanda. Uji klik headless memilih resep dan mengirim panggilan; uji Kasir juga mengklik panggilan poli dan memeriksa berkas serta penanda; uji loket memastikan polling tidak menimpa input yang sedang diketik dan mengosongkan display bila penanda dihapus. Bunyi sebenarnya, speaker, printer, antrean multi-loket, koneksi terputus, jam/tanggal lintas komputer, dan pemakaian nyata bersama Khanza belum diuji.
- Untuk kesiapan operasional, butuh skenario alur yang dipakai rumah sakit dan pengujian dengan data sintetis serta perangkat yang akan digunakan. Akses ke salinan database RS memerlukan persetujuan pemilik sistem; jangan memakai database produksi untuk uji.

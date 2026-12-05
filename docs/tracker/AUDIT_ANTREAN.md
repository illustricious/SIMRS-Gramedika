# Audit antrean dibandingkan Khanza — 29 November 2026

## Antrean Apotek 1 — 5 Desember 2026

Menu Anjungan & Antrian → Antrian Apotek → Antrian Apotek membuka operator dan papan C#. Nomor loket 1–9 dan nomor antrean disimpan sebagai satu panggilan aktif di `antriapotek`, sesuai `KhanzaAntrianApotek/src/khanzaantrianapotek/DlgAntrian.java`. Stop mengosongkan panggilan. Reset mengembalikan isian nomor ke 1. Papan memuat ulang setiap 5 detik dan mendukung layar penuh. Gramedika mengunci tabel MyISAM saat mengganti panggilan dan memakai bel saat pasangan nomor berubah. Pengucapan angka dari arsip suara Java belum tersedia.

Fixture skema penuh sintetis lulus, termasuk panggilan serentak dengan nomor berbeda, penggantian dan stop. Tes headless memeriksa menu dan pembuatan jendela; klik operator, perangkat suara, dan penggunaan bersama klien Java belum diuji.

Nomor yang sedang diketik pada panel operator tidak ditimpa bila panggilan lain terbaca saat kotak nomor memiliki fokus. Tampilan panggilan tetap diperbarui.

## Dashboard desktop — 5 Desember 2026

Enam entri Dashboard membuka layar C# yang membaca tabel Khanza langsung. Info Bed tersedia per bangsal dan kelas. Jadwal dokter, jadwal operasi dan antrean Mobile JKN memakai tanggal server. Info Bed & Jadwal Dokter menggabungkan dua tampilan dalam tab. Layar memuat ulang setiap 10 detik saat terbuka. Jadwal Operasi dan Info Pasien Mobile JKN mengikuti izin `booking_operasi` dan `referensi_mobilejkn_bpjs`. Antrean Mobile JKN menampilkan data yang sudah tersimpan di Khanza.

## Kesimpulan

Pengambilan tiket, pencatatan nomor dan beberapa papan tersedia. Pemeriksaan memakai sumber Khanza lokal dan data sintetis. Suara angka serta pengujian perangkat dan klien Java masih terbuka.

| Bagian | Perbandingan dan status |
|---|---|
| Nomor registrasi/poli | `RegistrasiService` menghasilkan `no_reg` berdasarkan profil urutan dokter, poli atau dokter+poli, dengan dasar registrasi atau booking serta kuota opsional. `NomorAntreanTests` menguji pilihan itu pada fixture. Dua loket bersamaan dan pencocokan konfigurasi nyata belum diuji. |
| Tiket antrean loket | Cetak Antrian Loket mengambil nomor harian di `antriloketcetak` sesuai tanggal server, mulai dari 001. Tiket PDF 80 mm memakai identitas instansi. Cetak ulang tiket terakhir selama jendelanya terbuka. |
| Pemanggilan loket | Antrian Loket 2 memakai `antriloket` per loket, dengan Antri, Ulangi, Stop, Reset dan display terpisah. Aplikasi membunyikan bel dan menyarankan nomor terbesar + 1 dari panggilan aktif. Reset hanya menghapus panggilan loket terpilih agar loket lain tetap tampil. Loket model lama memakai tabel yang sama dan dapat menghapus semua panggilan. |

Antrian Loket 2 mengunci tabel MyISAM saat memilih antara INSERT dan UPDATE karena skema Khanza belum punya kunci unik per loket. Fixture menguji dua loket memanggil bersamaan, pengulangan nomor dan stop satu loket tanpa menghapus loket lain. Panggilan tersimpan sampai dihentikan. Display dalam aplikasi yang sama berbunyi ulang saat operator menekan Ulangi. Klien lain yang memantau tabel hanya bisa mendeteksi perubahan nilai. Pembacaan nomor dengan rekaman Khanza, konsumsi otomatis mode `player`, dan pengujian bersama Java pada perangkat fisik masih terbuka.
| Papan poli | Ada papan jadwal dan daftar pasien per dokter/poli berdasarkan `reg_periksa`, serta pembaca penanda `antripoli`. Java `DlgKasirRalan.ppMasukPoliBtnPrint` menulis `antripoli` dan `mutasi_berkas`; tombol Panggil Masuk Poli pada Kasir Gramedika kini menjalankan kedua efek itu untuk pengguna berhak `kasir_ralan`. Gramedika menolak kunjungan batal, ranap atau bukan hari ini karena papan menampilkan antrean hari ini; Java tidak memeriksa hal ini. Panggilan berkas dan penanda tidak atomik lintas MyISAM/InnoDB, dan kegagalan penanda setelah berkas tersimpan dilaporkan terpisah. |
| Farmasi | Papan Apotek 2, racikan dan nonracikan membaca resep dan penanda `antriapotek2/3`. Tombol Panggil Validasi dan Panggil Penyerahan di Daftar Resep kini mengirim penanda untuk resep rawat jalan dengan izin `beri_obat`; tombol dapat diulang dan tidak mengubah status resep. Khanza mengirimnya saat membuka alur validasi/penyerahan, jadi langkah eksplisit berbeda. Apotek versi 1 belum tersedia. |
| Lab/radiologi | Papan PK/PA/MB dan radiologi tersedia. Simpan waktu sampel rawat jalan kini mengaktifkan penanda Lab PK/PA/MB, seperti DlgCariPermintaanLab Java; rawat inap tidak memicu papan rawat jalan. Gramedika mengirim sinyal langsung setelah simpan; Java menawarkan pilihan cetak lebih dulu. Kode hasil Lab menulis penanda hasil; Radiologi menulis penanda sampel dan hasil. Fixture menguji ketiga kategori, rawat inap, papan dan kegagalan penanda; klik headless diuji untuk PK. Speaker dan alur operasional penuh masih perlu diuji. |

Antrian Loket 2 mengunci tabel MyISAM saat memilih antara INSERT dan UPDATE karena skema Khanza belum punya kunci unik per loket. Fixture menguji dua loket memanggil bersamaan, pengulangan nomor dan stop satu loket tanpa menghapus loket lain. Panggilan tersimpan sampai dihentikan. Display dalam aplikasi yang sama berbunyi ulang saat operator menekan Ulangi. Klien lain yang memantau tabel hanya bisa mendeteksi perubahan nilai. Pembacaan nomor dengan rekaman Khanza, konsumsi otomatis mode `player`, dan pengujian bersama Java pada perangkat fisik masih terbuka.

## Batas sinkronisasi dan uji

- Tiket dipisah dari panggilan operator seperti di Khanza. Benturan nomor pada kunci tanggal dan nomor memicu pengambilan ulang kandidat. PDF dibuka di penampil sistem untuk dicetak. Pemilihan printer dan hasil cetak fisik belum diuji.

- Papan Khanza PHP dan Gramedika memakai penanda yang sama dan mengubah status menjadi `0` setelah dibaca. Papan yang lebih dulu membaca bisa menghabiskan sinyal sehingga papan lain tidak berbunyi. Varian Apotek 2 racikan/nonracikan juga melakukan reset bersama seperti PHP Khanza. Penggunaan beberapa papan dan Java bersamaan belum diuji.
- Penanda sampel Lab hanya menyimpan status, bukan nomor permintaan. Papan mencari sampel rawat jalan terbaru menurut tanggal dan jam; bila petugas memilih waktu mundur atau beberapa sampel masuk berdekatan, identitas yang tampil dapat berbeda dari permintaan yang baru disimpan. Ini mengikuti pola Khanza dan belum diuji operasional.
- Penanda farmasi, sampel Lab dan loket di skema acuan memakai MyISAM. Panggilan farmasi dan sampel Lab meniru `DELETE` lalu `INSERT` Java, bukan transaksi atomik; waktu sampel tetap tersimpan bila penanda gagal dan kegagalannya dilaporkan; panggilan bersamaan atau gangguan di antara kedua perintah dapat kehilangan sinyal.
- Fixture sintetis menguji urutan nomor registrasi, pengiriman dan panggil ulang validasi/penyerahan farmasi, pembacaan serta reset penanda papan; pemanggilan poli dan pencatatan berkas juga diuji termasuk izin, panggil ulang, validasi kunjungan dan kegagalan penanda. Uji klik headless memilih resep dan mengirim panggilan; uji Kasir juga mengklik panggilan poli dan memeriksa berkas serta penanda; uji loket memastikan polling tidak menimpa input yang sedang diketik dan mengosongkan display bila penanda dihapus. Bunyi sebenarnya, speaker, printer, antrean multi-loket, koneksi terputus, jam/tanggal lintas komputer, dan pemakaian nyata bersama Khanza belum diuji.
- Untuk kesiapan operasional, butuh skenario alur yang dipakai rumah sakit dan pengujian dengan data sintetis serta perangkat yang akan digunakan. Akses ke salinan database RS memerlukan persetujuan pemilik sistem; jangan memakai database produksi untuk uji.

## Antrian Unit/Poliklinik 1 (1 Desember 2026)

Menu `MnRekapHadir4` Java membuka `KhanzaAntrianPoli/DlgAntrian.java`. Gramedika menyediakan tiga pasangan poli dan dokter, sepuluh pasien berstatus Belum hari ini berdasarkan jam registrasi, Antri, Ulang, Batal dan display terpisah. Panggilan mengubah `reg_periksa.stts` menjadi Sudah dalam transaksi dengan penguncian baris; display panggilan berada dalam proses operator, seperti display lokal Java, dan tidak menggunakan penanda `antripoli` milik papan nomor 2.

Perbedaan: pembatalan mengembalikan pasien terakhir menjadi Belum tanpa mengubah `jam_reg` dan tanpa otomatis memanggil pasien berikutnya. Ada konfirmasi untuk memastikan pasien belum diperiksa dan penolakan bila sudah ditagih; status Sudah saja tidak membuktikan pasien belum diperiksa sehingga operator tetap harus memastikannya. Java mengubah jam registrasi dan memanggil berikutnya; pemanggilan unit ketiga Java memperbarui baris indeks 1 meskipun menampilkan baris 0, yang tidak diikuti. Ikatan jam diurutkan juga dengan nomor rawat agar deterministik. Panggilan saat ini berbunyi bel, belum membaca angka seperti Java. Iklan/gambar dan teks berjalan belum dipindahkan. Pilihan dan panggilan display tidak disimpan saat aplikasi ditutup. Speaker, perangkat dan penggunaan bersama klien Java belum diuji.

## Logout dan jendela antrean (1 Desember 2026)

Logout mencegah aktivitas antrean baru, menonaktifkan jendela operator dan papan, menunggu aktivitas yang telah dimulai selesai, lalu menutup seluruh jendela antrean beserta display miliknya sebelum menampilkan login. Sesi berikutnya dapat membuka antrean kembali. Jendela antrean yang sudah ditutup tetapi masih memiliki operasi berjalan tetap dihitung. Tes headless memeriksa penantian aktivitas, penolakan aktivitas baru, penutupan jendela dan sesi baru; uji manual multi-monitor belum dilakukan.

# Handover SIMRS Gramedika

Status 10 Desember 2026. Repo `illustricious/SIMRS-Gramedika`, branch `master`. Aplikasi desktop C#, .NET 10, Avalonia, dengan skema MySQL/MariaDB SIMRS Khanza. Rujuk `AGENTS.md` untuk aturan pemilik dan larangan yang mengikat.

## Posisi saat ini

Sesi 134 (terbaru) menyelesaikan keluarga hutang/piutang menu K dan sebagian besar menu M: puluhan formulir klinis dari DDL, tiga layar khusus (Data HAIs, Klasifikasi Pasien Ranap, Insiden Keselamatan), Peminjaman Berkas RM, ubah/hapus Triase IGD, Ambil Foto Layanan Program KFR, riwayat persalinan per pasien, dan Data TNI/POLRI pasien. Fixture lengkap lulus: fixture 135, skema penuh 78, tanpa database 295 lulus/87 dilewati. Peta fungsi 1.533/2.202 pasangan (70%), 467 dari 743 jendela seluruh tulisannya ada, 629 minimal sebagian (angka sempat dikoreksi: rincian formulir kini terhitung). Klik UI dan data RS belum diverifikasi; rekening hutang dan jasa medik perlu dicocokkan dengan keuangan. Sesi 134 juga menambah transaksi gudang non medis dan dapur: opname, stok keluar, pengadaan, penerimaan (bisa diisi dari surat pemesanan), retur ke suplier, hibah, serta surat pemesanan, permintaan, dan pengajuan (status dan hapus di tab Daftar), ditambah hapus permintaan stok obat pasien. Semua lewat service transaksional dengan jurnal lewat JurnalPoster; rincian dan bedanya dari Khanza ada di log 134. Peta fungsi 1.656/2.202 pasangan (75%), 494 dari 743 jendela seluruh tulisannya ada (66%), 681 minimal sebagian (92%). Tes terakhir: fixture 135, skema penuh 97, tanpa database 300 lulus/101 dilewati. Layar baru belum pernah diklik di jendela asli dan data RS belum dipakai. Belum ada: Stok Keluar dari permintaan Disetujui dan pembukaan layar berikutnya otomatis setelah status; toko (kasir) dan input bank darah UTD. EXE lokal 0.6.0-alpha.202612131111 dibuild di dist, tidak dipush dan tidak ditag. Saran lanjutan ada di akhir [sesi 134](134-SESSION-2026-12-10.md). Sebelumnya, sesi 131 menambah hapus aman pada Instansi/Perusahaan Pasien bila belum dipakai pasien. Build, fixture, dan klik UI belum dijalankan. Lihat [sesi 131](131-SESSION-2026-12-10.md).

Sesi 130 mengaktifkan hapus pada master Suku/Bangsa, Bahasa, dan Cacat Fisik dengan pengecekan agar referensi yang dipakai pasien tidak terhapus. Implementasi menambah tiga aksi tabel; build, fixture, dan klik UI belum dijalankan. Lihat [sesi 130](130-SESSION-2026-12-10.md).

Sesi 129 menambahkan hapus resume Ralan dan Ranap; lihat [sesi 129](129-SESSION-2026-12-10.md) untuk aturan dan verifikasi.

Sesi 128 memperbaiki penyimpanan rincian agar ID integrasi pada pilihan yang tetap dipilih tidak hilang; lihat [sesi 128](128-SESSION-2026-12-10.md).

Riwayat sesi 127 tersedia di [sesi 127](127-SESSION-2026-12-10.md); risiko ID integrasi yang dilaporkan di sana ditangani pada sesi 128.

Lanjutan verifikasi FormKlinis, izin Bayi/Anak, dan batas BMI MCU ada di [sesi 126](126-SESSION-2026-12-10.md). Fixture saat itu belum lulus; hasil terbaru lihat sesi 128 dan 129. Periksa juga kondisi Git sebelum melanjutkan.

Commit setelah sesi 114: `53af194` menambah komunikasi antarunit, rekonsiliasi obat, reaksi transfusi dan transfer antar ruang; `58c3d88` menambah Surat Kontrol serta 14 formulir hasil pemeriksaan penunjang. Commit `b7587a2` memuat sesi 115–119; `afacb36` memuat sesi 120–122 dan Geriatri. Sesi 123 memverifikasi Geriatri; sesi 124 menambah Keperawatan Bayi/Anak dan riwayat imunisasi; sesi 125 memperluas Triase IGD menjadi simpan multi-tabel. Build UI lulus; dua transaksi fixture Triase primer/sekunder lulus dan seluruh 51 tes skema penuh lulus. Pada sesi 125 fixture keseluruhan gagal pada lima pemeriksaan FormKlinis dan empat tes tanpa database; masalah ini ditangani dan fixture lengkap lulus pada sesi 129. Klik UI manual Triase dan Bayi/Anak belum dilakukan. Lihat [sesi 115](115-SESSION-2026-12-09.md), [sesi 116](116-SESSION-2026-12-09.md), [sesi 117](117-SESSION-2026-12-09.md), [sesi 118](118-SESSION-2026-12-10.md), [sesi 119](119-SESSION-2026-12-10.md), [sesi 120](120-SESSION-2026-12-10.md), [sesi 121](121-SESSION-2026-12-10.md), [sesi 122](122-SESSION-2026-12-10.md), [sesi 123](123-SESSION-2026-12-10.md), [sesi 124](124-SESSION-2026-12-10.md), [sesi 125](125-SESSION-2026-12-10.md) dan [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md).

Penilaian Awal Medis Ralan Fisik & Rehabilitasi sudah mendukung tambah, ubah, hapus dan PDF melalui FormKlinis. Menu M, sidebar Rawat Jalan dan Formulir Rekam Medis membuka penilaian dari kunjungan terpilih. Perbedaan pilihan kesadaran antara Java dan skema tercatat di [audit rehabilitasi](../tracker/AUDIT_REKAM_MEDIS.md#penilaian-awal-medis-ralan-fisik--rehabilitasi---9-desember-2026). Transaksi MariaDB dan PDF belum diuji.

Dokumentasi Tindakan ESWL sekarang bisa ditambah, diubah, dihapus dan dicetak dari Menu M atau kunjungan terpilih. Izin dokter pemilik dan batas 48 jam dari waktu selesai mengikuti Java. Build Debug, pemeriksaan skema dan izin tile, serta layar headless lulus. Transaksi MariaDB dan cetakan belum terverifikasi. Lihat [audit ESWL](../tracker/AUDIT_REKAM_MEDIS.md#dokumentasi-tindakan-eswl---9-desember-2026).

Catatan Persalinan sudah bisa ditambah, diubah, dihapus dan dicetak dari kunjungan terpilih. Jalur akses tersedia lewat Menu M, sidebar Rawat Jalan serta Catatan & Monitoring di konteks pasien. Build, pemeriksaan skema dan layar headless lulus. CRUD pada fixture MariaDB belum diuji. Lihat [audit Catatan Persalinan](../tracker/AUDIT_REKAM_MEDIS.md#catatan-persalinan---9-desember-2026).

Time-Out Sebelum Insisi dan Sign-Out Sebelum Menutup Luka sudah mendukung tambah, ubah, hapus dan PDF melalui FormKlinis. Keduanya bisa dibuka dari Menu M, sidebar Rawat Jalan dan submenu RM Operasi. Rincian akses dan cetak ada di [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#time-out-sebelum-insisi-dan-sign-out-sebelum-menutup-luka---9-desember-2026).

Submenu RM Operasi di Registrasi, IGD dan konteks Rawat Inap memakai daftar yang sama, mengikuti urutan 15 pilihan DlgReg Khanza. Formulir yang kini terhubung dari Registrasi mencakup Check List Post Operasi, Pengkajian Paska Operasi dan Observasi Ruang Operasi. Setiap pilihan tetap memakai izin formulir dan nomor rawat terpilih.

Dashboard baca-saja Perjalanan Pasien ditambahkan pada sesi 113: Rawat Jalan hari ini dan Rawat Inap dengan kamar aktif, berikut indikator catatan klinis, order lab/radiologi, resep, serta pembayaran. Build Debug lulus; fixture, klik UI dan verifikasi dengan database operasional belum dilakukan. Rincian batas indikator ada di [audit dashboard](../tracker/AUDIT_PERJALANAN_PASIEN.md) dan [sesi 113](113-SESSION-2026-12-09.md).

Build Debug sesi 114 berhasil, dan `tools/uji-fixture.ps1` kemudian lulus seluruhnya di luar sandbox (fixture 118, alur 1, skema penuh 49, tanpa database 269).

Peta statis terbaru mencatat 1.340/2.202 pasangan tabel-aksi tulis (61%), seluruh aksi untuk 420/743 jendela Java dan minimal sebagian untuk 576. Peta memasukkan aksi tabel anak Gigi, IGD, dan Geriatri dari dump spesifikasi sementara karena parser belum membaca `RincianKlinis` otomatis. Angka merupakan batas atas: tabel-aksi yang sama belum membuktikan kesetaraan validasi atau cetak. Detail di [audit peta fungsi](../tracker/AUDIT_PETA_FUNGSI.md) dan [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md).

Verifikasi untuk Geriatri ditutup pada sesi 123. Yang belum selesai dari sesi 120–121 adalah fixture, klik UI, dan tampilan PDF untuk Keperawatan Gigi dan IGD. Sesi 124 menambah Keperawatan Bayi/Anak dengan imunisasi per pasien, build UI lulus; fixture dan klik UI belum dijalankan. Sesi 125 memperluas Triase IGD ke primer/sekunder dan rincian skala; dua fixture terarah lulus dan build UI lulus. Pada sesi 125 skrip fixture mencatat lima kegagalan FormKlinis dan empat tes tanpa database; fixture lengkap kemudian lulus pada sesi 129. Peta sekarang 1.340/2.202 pasangan tabel-aksi, 420/743 jendela dengan semua aksi dan 576/743 dengan sebagian atau seluruh aksi. Jalankan generator peta dengan dump `--spek` terbaru agar tidak mengganti katalog formulir spesifik dengan dump lama.

EXE dan beberapa direktori publish lama masih ada di `dist/` (diabaikan Git); jangan hapus tanpa diminta. Folder fixture sekitar 3 GB tidak disentuh karena proses `mysqld` sedang berjalan. EXE tidak disimpan di Git.

## Mulai bekerja

1. Baca `AGENTS.md`, lalu dokumen ini, [README handover](README.md), [sesi 14](14-SESSION-2026-11-28.md), [arsitektur](02-ARCHITECTURE.md), dan [runbook](01-RUNBOOK.md).
2. Cek `git status --short` dan `git log -5 --oneline` sebelum mengubah berkas.
3. Sumber Java acuan harus ada di `..\simrs-khanza\src`. Ikuti handler Java dan skema `docs/audit/schema_sik.sql`.
4. Gunakan skema serta data sintetis. Jangan memakai database rumah sakit tanpa persetujuan pemilik sistem.
5. Commit, push, build EXE, dan GitHub Release hanya bila diminta. EXE tidak pernah di-commit atau diunggah.

## Pola dan perintah proyek

- Data dan transaksi berada di `src/SimrsGramedika.Data`; UI Avalonia di `src/SimrsGramedika.UI`; tes di `src/SimrsGramedika.Tests`.
- Layar umum memakai `MasterSpec`/`ReportSpec`; aturan layar dibahas di [arsitektur](02-ARCHITECTURE.md).
- Untuk verifikasi fixture sintetis: `$env:MSBuildEnableWorkloadResolver = 'false'`, lalu `powershell -ExecutionPolicy Bypass -File tools\uji-fixture.ps1`.
- Tracker fitur: `node tools/tracker.mjs`. Peta fungsi: `node tools/peta-fungsi.mjs --java ..\simrs-khanza\src`; jangan edit laporan otomatis secara manual.
- Aktifkan hook sekali per clone: `git config core.hooksPath .githooks`. Hook dapat memperbarui laporan tracker saat commit.
- Hentikan aplikasi sebelum build ulang karena DLL dapat terkunci. Folder `bin`/`obj` boleh dibangun ulang; jangan menghapus MariaDB portabel `dist/mariadb-11.4.8-winx64` atau arsip `dist/mariadb-test-11.4.8.zip` yang dipakai fixture.

## Batas verifikasi saat ini

Fixture MariaDB, cetak PDF, klik UI, database rumah sakit, dan penggunaan berdampingan dengan klien Java untuk sesi 120–122 belum diverifikasi. Peta fungsi membaca pasangan tabel-aksi secara statis; ia tidak memastikan validasi, jurnal, cetak, izin, atau semua cabang alur setara.

## Keputusan pemilik

- Ikuti perilaku Khanza. Perbedaan hanya bila lebih akurat/efisien dan dicatat di audit.
- Aturan klinis hanya berubah dengan dasar resmi WHO atau Kemenkes.
- Perbedaan yang sudah disetujui dan pertanyaan yang menunggu jawaban ada di [sesi 14](14-SESSION-2026-11-28.md#pertanyaan-yang-belum-dijawab-pemilik).

Riwayat rinci fitur dan uji tetap diarsipkan sebagai [log sesi](README.md); ringkasan usang yang pernah disalin ke handover ini telah dibuang.

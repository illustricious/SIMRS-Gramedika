# Handover SIMRS Gramedika

Status 10 Desember 2026. Repo `illustricious/SIMRS-Gramedika`, branch `master`. Aplikasi desktop C#, .NET 10, Avalonia, dengan skema MySQL/MariaDB SIMRS Khanza. Rujuk `AGENTS.md` untuk aturan pemilik dan larangan yang mengikat.

## Posisi saat ini

Commit setelah sesi 114: `53af194` menambah komunikasi antarunit, rekonsiliasi obat, reaksi transfusi dan transfer antar ruang; `58c3d88` menambah Surat Kontrol serta 14 formulir hasil pemeriksaan penunjang. `58c3d88` lokal dan belum di-push. Sesi 115 menambahkan Pengkajian Level Kecemasan Rawat Inap Anak; sesi 116 Penilaian MCU; sesi 117 Penilaian Awal Medis Hemodialisa; sesi 118 Keperawatan Ralan Mata; sesi 119 Keperawatan Ralan Umum dengan dua relasi anak. Perubahan sesi 115–119 belum di-commit. Build Debug lulus; fixture MariaDB, PDF dan klik UI belum dijalankan. Lihat [sesi 115](115-SESSION-2026-12-09.md), [sesi 116](116-SESSION-2026-12-09.md), [sesi 117](117-SESSION-2026-12-09.md), [sesi 118](118-SESSION-2026-12-10.md), [sesi 119](119-SESSION-2026-12-10.md) dan [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md).

Penilaian Awal Medis Ralan Fisik & Rehabilitasi sudah mendukung tambah, ubah, hapus dan PDF melalui FormKlinis. Menu M, sidebar Rawat Jalan dan Formulir Rekam Medis membuka penilaian dari kunjungan terpilih. Perbedaan pilihan kesadaran antara Java dan skema tercatat di [audit rehabilitasi](../tracker/AUDIT_REKAM_MEDIS.md#penilaian-awal-medis-ralan-fisik--rehabilitasi---9-desember-2026). Transaksi MariaDB dan PDF belum diuji.

Dokumentasi Tindakan ESWL sekarang bisa ditambah, diubah, dihapus dan dicetak dari Menu M atau kunjungan terpilih. Izin dokter pemilik dan batas 48 jam dari waktu selesai mengikuti Java. Build Debug, pemeriksaan skema dan izin tile, serta layar headless lulus. Transaksi MariaDB dan cetakan belum terverifikasi. Lihat [audit ESWL](../tracker/AUDIT_REKAM_MEDIS.md#dokumentasi-tindakan-eswl---9-desember-2026).

Catatan Persalinan sudah bisa ditambah, diubah, dihapus dan dicetak dari kunjungan terpilih. Jalur akses tersedia lewat Menu M, sidebar Rawat Jalan serta Catatan & Monitoring di konteks pasien. Build, pemeriksaan skema dan layar headless lulus. CRUD pada fixture MariaDB belum diuji. Lihat [audit Catatan Persalinan](../tracker/AUDIT_REKAM_MEDIS.md#catatan-persalinan---9-desember-2026).

Time-Out Sebelum Insisi dan Sign-Out Sebelum Menutup Luka sudah mendukung tambah, ubah, hapus dan PDF melalui FormKlinis. Keduanya bisa dibuka dari Menu M, sidebar Rawat Jalan dan submenu RM Operasi. Rincian akses dan cetak ada di [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#time-out-sebelum-insisi-dan-sign-out-sebelum-menutup-luka---9-desember-2026).

Submenu RM Operasi di Registrasi, IGD dan konteks Rawat Inap memakai daftar yang sama, mengikuti urutan 15 pilihan DlgReg Khanza. Formulir yang kini terhubung dari Registrasi mencakup Check List Post Operasi, Pengkajian Paska Operasi dan Observasi Ruang Operasi. Setiap pilihan tetap memakai izin formulir dan nomor rawat terpilih.

Dashboard baca-saja Perjalanan Pasien ditambahkan pada sesi 113: Rawat Jalan hari ini dan Rawat Inap dengan kamar aktif, berikut indikator catatan klinis, order lab/radiologi, resep, serta pembayaran. Build Debug lulus; fixture, klik UI dan verifikasi dengan database operasional belum dilakukan. Rincian batas indikator ada di [audit dashboard](../tracker/AUDIT_PERJALANAN_PASIEN.md) dan [sesi 113](113-SESSION-2026-12-09.md).

Build Debug sesi 114 berhasil, dan `tools/uji-fixture.ps1` kemudian lulus seluruhnya di luar sandbox (fixture 118, alur 1, skema penuh 49, tanpa database 269).

Peta statis terbaru mencatat 1.328/2.202 pasangan tabel-aksi tulis (60%), seluruh aksi untuk 422/743 jendela Java dan minimal sebagian untuk 571. Peta memasukkan Keperawatan Mata dan Keperawatan Ralan Umum beserta tabel anaknya. Angka merupakan batas atas: tabel-aksi yang sama belum membuktikan kesetaraan validasi atau cetak. Detail di [audit peta fungsi](../tracker/AUDIT_PETA_FUNGSI.md).

Perubahan terbaru yang belum dibangun atau diuji:

- Registrasi dapat membatasi dokter menurut poli dan hari praktik jika `JADWALDOKTERDIREGISTRASI=aktif`.
- Jadwal Praktik mendukung tambah, ubah dan hapus. Update menggunakan kunci jadwal lama; hapus meminta konfirmasi.
- Display antrean mendukung hapus pengumuman dan gambar, dengan pemeriksaan izin serta konfirmasi.
- Peta mengenali aksi tabel dinamis `runtext` dan `runtextapotek`.
- Pengkajian Pre Anestesi kini memakai FormKlinis untuk tambah, ubah, hapus dan cetak; sesi 109 belum dibangun atau diuji.
- Catatan Anestesi-Sedasi kini memakai FormKlinis dengan data tim operasi, pemeriksaan, monitoring, ASA dan rencana anestesi; sesi 110 belum dibangun atau diuji.
- Pintasan tiga form anestesi kini tersedia di menu sidebar Rawat Jalan dan submenu RM Operasi pada konteks Registrasi/IGD dan Rawat Inap; sesi 111 belum dibangun atau diuji.
- Sign-In Sebelum Anestesi kini mendukung tambah/ubah/hapus di FormKlinis, dengan pemilik Petugas OK atau dokter anestesi; sesi 112 belum dibangun atau diuji.

Lihat [sesi 100-105 dan 109-112](README.md#mulai-sesi-berikutnya), [audit Registrasi](../tracker/AUDIT_REGISTRASI.md), [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md), dan [prioritas](../tracker/PRIORITAS.md). Perubahan sesi 100-112 menjadi bagian workspace saat ini. EXE dan beberapa direktori publish lama masih ada di `dist/` (diabaikan Git); jangan hapus tanpa diminta. Folder fixture sekitar 3 GB juga tidak disentuh karena proses `mysqld` sedang berjalan. EXE tidak disimpan di Git.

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

Fitur sesi 100-105 dan 109 belum dibangun, dijalankan lewat UI, atau diuji fixture pada sesi ini. Database rumah sakit dan penggunaan berdampingan dengan klien Java belum diuji. Peta fungsi membaca pasangan tabel-aksi secara statis; ia tidak memastikan validasi, jurnal, cetak, izin, atau semua cabang alur setara.

## Keputusan pemilik

- Ikuti perilaku Khanza. Perbedaan hanya bila lebih akurat/efisien dan dicatat di audit.
- Aturan klinis hanya berubah dengan dasar resmi WHO atau Kemenkes.
- Perbedaan yang sudah disetujui dan pertanyaan yang menunggu jawaban ada di [sesi 14](14-SESSION-2026-11-28.md#pertanyaan-yang-belum-dijawab-pemilik).

Riwayat rinci fitur dan uji tetap diarsipkan sebagai [log sesi](README.md); ringkasan usang yang pernah disalin ke handover ini telah dibuang.

# Handover SIMRS Gramedika

Status 9 Desember 2026. Repo `illustricious/SIMRS-Gramedika`, branch `master`. Aplikasi desktop C#, .NET 10, Avalonia, dengan skema MySQL/MariaDB SIMRS Khanza. Rujuk `AGENTS.md` untuk aturan pemilik dan larangan yang mengikat.

## Posisi saat ini

Dashboard baca-saja Perjalanan Pasien ditambahkan pada sesi 113: Rawat Jalan hari ini dan Rawat Inap dengan kamar aktif, berikut indikator catatan klinis, order lab/radiologi, resep, serta pembayaran. Build Debug lulus; fixture, klik UI dan verifikasi dengan database operasional belum dilakukan. Rincian batas indikator ada di [audit dashboard](../tracker/AUDIT_PERJALANAN_PASIEN.md) dan [sesi 113](113-SESSION-2026-12-09.md).

Peta statis mencatat 1.206/2.202 pasangan tabel-aksi tulis (55%); semua aksi untuk 400/743 jendela Java dan sedikitnya sebagian untuk 535. Angka adalah batas atas, bukan bukti setara alur. Detail di [audit peta fungsi](../tracker/AUDIT_PETA_FUNGSI.md).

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

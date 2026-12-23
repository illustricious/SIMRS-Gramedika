# Handover SIMRS Gramedika

Status 23 Desember 2026. Repo `illustricious/SIMRS-Gramedika`, branch `master`. Aplikasi desktop C#, .NET 10, Avalonia, dengan skema MySQL/MariaDB SIMRS Khanza. Rujuk `AGENTS.md` untuk aturan pemilik dan larangan yang mengikat.

## Posisi saat ini

Rincian terbaru di [sesi 140](140-SESSION-2026-12-23.md) (bridging BPJS) dan [sesi 139](139-SESSION-2026-12-23.md).

- Peta fungsi statis (di luar bridging): 2.155/2.202 pasangan tabel-aksi tulis (98%), 973/980 tabel, 711/743 jendela seluruh tulisannya ada.
- Layar: 1.080/1.224 tile. Sisa 144 seluruhnya Menu L. Bridging selain SATUSEHAT dikerjakan di aplikasi ini; SATUSEHAT dikirim layanan Rust milik pemilik, jangan dibuat ulang.
- Tracker: baru 13 aksi berstatus selesai. Angka peta berarti kode penulisnya ada, bukan perilakunya sudah terbukti sama.
- Versi sumber `0.6.5-alpha.202612191456`. EXE tidak dibuild pada sesi 139.

Pekerjaan berikutnya:

0. Bridging: urutan lanjutan ada di [BRIDGING_BPJS](../audit/BRIDGING_BPJS.md#urutan-berikutnya).
1. Cocokkan tombol layar transaksi farmasi, inventaris, lab, dan radiologi dengan Java; tambah Hapus dan Ganti di IGD.
2. Klik manual di jendela asli dan uji pada salinan database rumah sakit yang aman (perlu persetujuan pemilik sistem).
3. Tanyakan pemilik: "Hapus Semua" di kasir ralan, dan apakah gaya warna percobaan (Kasir, Hemodialisa) diterapkan ke semua layar.
4. Perbaiki timeout sesekali pada `RegistrasiGabungService.TabelAdaAsync`.

Riwayat sesi sebelumnya ada di [README handover](README.md).

## Mulai bekerja

1. Baca `AGENTS.md`, lalu dokumen ini, [README handover](README.md), [sesi 140](140-SESSION-2026-12-23.md), [arsitektur](02-ARCHITECTURE.md), dan [runbook](01-RUNBOOK.md).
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

Klik manual di jendela asli, tema gelap, cetak pada perangkat, database rumah sakit, dan penggunaan berdampingan dengan klien Java belum diverifikasi. Peta fungsi membaca pasangan tabel-aksi secara statis; ia tidak memastikan validasi, jurnal, cetak, izin, atau semua cabang alur setara.

## Keputusan pemilik

- Ikuti perilaku Khanza. Perbedaan hanya bila lebih akurat/efisien dan dicatat di audit.
- Aturan klinis hanya berubah dengan dasar resmi WHO atau Kemenkes.
- Tata letak tombol mengikuti Khanza. Teks aplikasi dan balasan ke pemilik tidak memakai em dash.
- Perbedaan yang sudah disetujui dan pertanyaan yang menunggu jawaban ada di [sesi 14](14-SESSION-2026-11-28.md#pertanyaan-yang-belum-dijawab-pemilik).

Riwayat rinci fitur dan uji tetap diarsipkan sebagai [log sesi](README.md); ringkasan usang yang pernah disalin ke handover ini telah dibuang.

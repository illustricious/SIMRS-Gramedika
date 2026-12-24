# Handover SIMRS Gramedika

Status 23 Desember 2026. Repo GitHub `illustricious/SIMRS-Gramedika`, branch `master`. Aplikasi desktop C#, .NET 10, dan Avalonia memakai skema MySQL/MariaDB Khanza. Folder `simrs-khanza` berada di samping repo Avalonia dan dipakai sebagai referensi sumber Java.

## Mulai sesi berikutnya

Agen AI baru mulai dari [AGENTS.md](../../AGENTS.md) dan [handover 15](15-HANDOVER-AGEN-LAIN.md).

Sesi terbaru: [log 140](140-SESSION-2026-12-23.md) (bridging BPJS: cek data dan SEP). Sebelumnya [log 139](139-SESSION-2026-12-23.md) (tombol ala Khanza, em dash, Tentang Program). Sebelumnya [log 135](135-SESSION-2026-12-14.md) membuat sembilan layar Toko (menu S) bisa input: penjualan, retur jual, piutang, bayar piutang, retur piutang, pengadaan, retur ke suplier, dan opname; fixture lengkap lulus (skema penuh 115, tanpa database 307 lulus/112 dilewati), klik UI belum. Sebelumnya [log 134](134-SESSION-2026-12-10.md) mengisi menu K (hutang/piutang, bayar JM dokter), sebagian besar menu M (formulir klinis, layar khusus, peminjaman berkas, triase, KFR, riwayat persalinan, TNI/POLRI), dan transaksi gudang non medis/dapur (opname, stok keluar, pengadaan, penerimaan, retur, hibah, surat/permintaan/pengajuan); fixture 135, skema penuh 97, tanpa database 300 lulus/101 dilewati, klik UI belum. Sebelumnya [log 131](131-SESSION-2026-12-10.md) menambah hapus aman Instansi/Perusahaan Pasien bila tidak dipakai; implementasi belum diuji. [Log 130](130-SESSION-2026-12-10.md) mengaktifkan hapus aman untuk Suku/Bangsa, Bahasa, dan Cacat Fisik. [Log 129](129-SESSION-2026-12-10.md) menambah hapus resume Ralan dan Ranap; [log 128](128-SESSION-2026-12-10.md) mempertahankan ID integrasi pada rincian klinis yang tetap dipilih; [log 127](127-SESSION-2026-12-10.md) dan [log 126](126-SESSION-2026-12-10.md) memuat perbaikan FormKlinis dan fixture. Fixture lengkap terakhir pada sesi 129 lulus: backup 5 lulus/1 dilewati, fixture 127/127, alur 1/1, skema penuh 51/51, tanpa database 272 lulus/75 dilewati. Klik UI manual dan penggunaan bersamaan dengan Java belum diverifikasi.

1. Buka [handover terbaru](15-HANDOVER-AGEN-LAIN.md) dan [log sesi terbaru](140-SESSION-2026-12-23.md). Rincian fitur 27 dan 28 November ada di [log 12](12-SESSION-2026-11-27.md).
2. Cek `git status --short` dan `git log -5 --oneline`. Commit source, EXE lokal di `dist/`, dan release GitHub adalah tiga hal terpisah.
3. Jalankan `powershell -ExecutionPolicy Bypass -File tools\uji-fixture.ps1` untuk memastikan keadaan awal ([runbook](01-RUNBOOK.md#skrip-tes-fixture)).
4. Buka [peta fungsi](../tracker/AUDIT_PETA_FUNGSI.md), [tracker HTML](../tracker/GRAFIK.html) dan [prioritas](../tracker/PRIORITAS.md). Angka 1.181 dari 1.224 adalah cakupan tile yang punya layar, bukan kesetaraan fungsi. Tile Menu L yang belum ada berjumlah 43 (42 SATUSEHAT dan Kirim FHIR Smart Klaim). SATUSEHAT dikirim layanan terpisah milik pemilik; bridging lain dikerjakan di sini ([BRIDGING_BPJS](../audit/BRIDGING_BPJS.md)).
5. Gunakan skema sintetis. Akses database rumah sakit memerlukan persetujuan pemilik sistem; jangan arahkan pengembangan ke database produksi.

| Dokumen | Isi |
|---|---|
| [Runbook](01-RUNBOOK.md) | Build, uji, EXE, dan pembaruan tracker |
| [Arsitektur](02-ARCHITECTURE.md) | Peta kode, izin, transaksi, dan cara menambah layar atau formulir |
| [Status Menu](03-MENU-STATUS.md) | Cakupan dashboard dan keterbatasan per menu |
| [Arsip](04-HISTORY.md) | Catatan kerja awal |
| [Log 05](05-SESSION-2026-11-22.md) · [Log 06](06-SESSION-2026-11-23.md) · [Log 07](07-SESSION-2026-11-24.md) · [Log 08](08-SESSION-2026-11-24.md) · [Log 09](09-SESSION-2026-11-24.md) · [Log 10](10-SESSION-2026-11-26.md) · [Log 11](11-SESSION-2026-11-27.md) · [Log 12](12-SESSION-2026-11-27.md) · [Log 13](13-SESSION-2026-11-28.md) · [Log 14](14-SESSION-2026-11-28.md) | Riwayat kerja per sesi |
| [Log 16](16-SESSION-2026-11-29.md) | Penilaian Awal Medis Spesialis |
| [Log 17](17-SESSION-2026-11-29.md) | Obat langsung dan retur obat Ranap di Kasir |
| [Log 18](18-SESSION-2026-11-29.md) | Retur obat Ralan dan pembatalan retur sebelum billing |
| [Log 19](19-SESSION-2026-11-29.md) | Komposer Piutang Obat & BHP |
| [Log 20](20-SESSION-2026-11-29.md) | Subtotal pada cetak ulang nota Kasir |
| [Log 21](21-SESSION-2026-11-29.md) | Nota Kasir berlayout Khanza dengan subtotal per kelompok |
| [Log 97](97-SESSION-2026-12-08.md) | Hapus massal SOAPIE Rawat Jalan |
| [Log 98](98-SESSION-2026-12-08.md) | Saran kode dan nonaktifkan Master Tarif Rawat Jalan |
| [Log 99](99-SESSION-2026-12-08.md) | Nonaktifkan massal Master Tarif Ralan |
| [Log 100](100-SESSION-2026-12-08.md) | Filter dokter sesuai jadwal poli dan hari registrasi |
| [Log 101](101-SESSION-2026-12-08.md) | Pemetaan pasangan tabel-aksi tulis untuk rujukan keluar |
| [Log 102](102-SESSION-2026-12-08.md) | Regenerasi peta pasangan dengan dump spesifikasi terkini |
| [Log 103](103-SESSION-2026-12-08.md) | Pemetaan aksi ubah saran dan kesan lab |
| [Log 104](104-SESSION-2026-12-08.md) | Aksi ubah dan hapus jadwal praktik dokter |
| [Log 105](105-SESSION-2026-12-08.md) | Hapus pengumuman display antrean |
| [Log 109](109-SESSION-2026-12-08.md) | Pengkajian Pre Anestesi melalui FormKlinis |
| [Log 110](110-SESSION-2026-12-08.md) | Catatan Anestesi-Sedasi melalui FormKlinis |
| [Log 111](111-SESSION-2026-12-08.md) | Pintasan RM Operasi di menu pasien |
| [Log 112](112-SESSION-2026-12-08.md) | Sign-In Sebelum Anestesi melalui FormKlinis |
| [Log 113](113-SESSION-2026-12-09.md) | Dashboard Perjalanan Pasien |
| [Log 114](114-SESSION-2026-12-09.md) | Formulir operasi, ESWL, persalinan dan rehabilitasi; hasil verifikasi |
| [Log 115](115-SESSION-2026-12-09.md) | Surat Kontrol, hasil penunjang dan formulir kecemasan anak |
| [Log 116](116-SESSION-2026-12-09.md) | Penilaian MCU dengan rumus BMI dan risiko lingkar pinggang |
| [Log 117](117-SESSION-2026-12-09.md) | Penilaian Awal Medis Hemodialisa dan tanggal kondisional |
| [Log 118](118-SESSION-2026-12-10.md) | Pengkajian Awal Keperawatan Ralan Mata dengan daftar masalah |
| [Log 119](119-SESSION-2026-12-10.md) | Pengkajian Awal Keperawatan Ralan Umum dengan masalah dan rencana |
| [Log 120](120-SESSION-2026-12-10.md) | Pengkajian Awal Keperawatan Gigi dengan masalah dan rencana |
| [Log 121](121-SESSION-2026-12-10.md) | Pengkajian Awal Keperawatan IGD dengan masalah dan rencana |
| [Log 122](122-SESSION-2026-12-10.md) | Pengkajian Awal Keperawatan Ralan Geriatri dengan Frailty Phenotype |
| [Log 123](123-SESSION-2026-12-10.md) | Verifikasi fixture, layar dan PDF Keperawatan Ralan Geriatri |
| [Log 124](124-SESSION-2026-12-10.md) | Rewrite Keperawatan Bayi/Anak dan riwayat imunisasi |
| [Log 125](125-SESSION-2026-12-10.md) | Triase IGD multi-tabel dan fixture primer/sekunder |
| [Log 126](126-SESSION-2026-12-10.md) | Verifikasi FormKlinis, izin bayi/anak dan BMI MCU |
| [Log 127](127-SESSION-2026-12-10.md) | Izin Hemodialisa dan fixture FormKlinis |
| [Log 128](128-SESSION-2026-12-10.md) | Mempertahankan ID integrasi rincian klinis |
| [Log 129](129-SESSION-2026-12-10.md) | Hapus resume rawat jalan dan rawat inap |
| [Log 130](130-SESSION-2026-12-10.md) | Hapus aman master referensi pasien |
| [Log 131](131-SESSION-2026-12-10.md) | Hapus aman perusahaan pasien |
| [Log 139](139-SESSION-2026-12-23.md) | Tombol mengikuti Khanza, em dash, Tentang Program, angka dan sisa pekerjaan terbaru |
| [Log 140](140-SESSION-2026-12-23.md) | Bridging BPJS: cek NIK, peserta, rujukan, referensi, HFIS, Dukcapil; terbit, ubah, hapus dan tanggal pulang SEP |
| [Log 138](138-SESSION-2026-12-19.md) | Batal transaksi Toko dan gudang, build 0.6.5 alpha |
| [Log 135](135-SESSION-2026-12-14.md) | Toko/Minimarket/Koperasi (menu S) bisa input: penjualan, retur, piutang, bayar piutang, pengadaan, retur ke suplier, opname |
| [Log 136](136-SESSION-2026-12-17.md) | Wizard Client/Server, pasang MariaDB, pengajuan/surat pemesanan/penerimaan Toko |
| [Log 134](134-SESSION-2026-12-10.md) | Menu K hutang/piutang dan JM dokter, menu M (formulir, layar khusus, berkas, triase, KFR, persalinan, TNI/POLRI), transaksi gudang non medis dan dapur |
| [Handover agen lain](15-HANDOVER-AGEN-LAIN.md) | Posisi, aturan pemilik, lingkungan, uji klik dan pekerjaan berikutnya |

## Posisi terakhir

Peta statis 23 Desember: 2.155/2.202 pasangan tabel-aksi tulis (98%), 711/743 jendela seluruh tulisannya ada, di luar bridging. Sisa 47 pasangan dan pekerjaan berikutnya ada di [sesi 139](139-SESSION-2026-12-23.md).

Build lama masih berada di `dist/` dan belum masuk Git; penghapusannya diblokir kebijakan otomatis. Data fixture lokal tidak dihapus karena proses `mysqld` masih berjalan. Log sesi terindeks di atas dipertahankan sebagai arsip, sementara ringkasan status lama yang berulang telah diringkas.


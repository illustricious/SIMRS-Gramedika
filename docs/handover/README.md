# Handover SIMRS Gramedika

Status 8 Desember 2026. Repo GitHub `illustricious/SIMRS-Gramedika`, branch `master`. Aplikasi desktop C#, .NET 10, dan Avalonia memakai skema MySQL/MariaDB Khanza. Folder `simrs-khanza` berada di samping repo Avalonia dan dipakai sebagai referensi sumber Java.

## Mulai sesi berikutnya

Agen AI baru mulai dari [AGENTS.md](../../AGENTS.md) dan [handover 15](15-HANDOVER-AGEN-LAIN.md).

1. Buka [handover terbaru](15-HANDOVER-AGEN-LAIN.md) dan [log sesi 99](99-SESSION-2026-12-08.md), [sesi 98](98-SESSION-2026-12-08.md), [sesi 97](97-SESSION-2026-12-08.md) untuk progres. Rincian fitur 27 dan 28 November ada di [log 12](12-SESSION-2026-11-27.md).
2. Cek `git status --short` dan `git log -5 --oneline`. Commit source, EXE lokal di `dist/`, dan release GitHub adalah tiga hal terpisah.
3. Jalankan `powershell -ExecutionPolicy Bypass -File tools\uji-fixture.ps1` untuk memastikan keadaan awal ([runbook](01-RUNBOOK.md#skrip-tes-fixture)).
4. Buka [peta fungsi](../tracker/AUDIT_PETA_FUNGSI.md), [tracker HTML](../tracker/GRAFIK.html) dan [prioritas](../tracker/PRIORITAS.md). Angka 1.041 dari 1.224 adalah cakupan tile yang punya layar, bukan kesetaraan fungsi. Tile Menu L yang ditunda berjumlah 183; pemilik menyiapkan bridging sebagai aplikasi terpisah ([log 12](12-SESSION-2026-11-27.md#bridging-di-aplikasi-terpisah)).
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
| [Handover agen lain](15-HANDOVER-AGEN-LAIN.md) | Posisi, aturan pemilik, lingkungan, uji klik dan pekerjaan berikutnya |

Sesi 38–39 mencatat billing parsial dan persiapan installer lintas platform.

## Posisi terakhir

- Sesi 99 menambahkan nonaktifkan massal pilihan tarif secara atomik di Master Tarif Ralan ([log sesi 99](99-SESSION-2026-12-08.md)).
- Sesi 98 menambahkan saran nomor `RJxxxxx` dan aksi nonaktifkan tarif pada Master Tarif Rawat Jalan. Audit juga mencocokkan tombol rincian tarif PA Billing Parsial yang sudah tersedia ([log sesi 98](98-SESSION-2026-12-08.md)).
- Sesi 97 menambahkan penghapusan beberapa SOAPIE Rawat Jalan terpilih dalam satu transaksi dengan pemeriksaan izin, pemilik, batas 48 jam dan konflik data ([log sesi 97](97-SESSION-2026-12-08.md)).

- Sesi 96 menambahkan tanggal dan jam registrasi baru yang mengikuti aturan `TANGGALMUNDUR` Khanza ([log sesi 96](96-SESSION-2026-12-07.md)).
- Sesi 95 menambahkan pencarian master diagnosis pada formulir Rujukan Keluar ([log sesi 95](95-SESSION-2026-12-07.md)).
- Sesi 94 menambahkan tab daftar Rujukan Keluar berfilter lintas kunjungan dan cetak PDF berkop ([log sesi 94](94-SESSION-2026-12-07.md)).
- Sesi 93 menambahkan hapus rujukan keluar per kunjungan dengan konfirmasi dan penguncian pasangan nomor rawat/rujuk ([log sesi 93](93-SESSION-2026-12-07.md)).
- Sesi 92 menambahkan pintasan Skor Bromage pada menu klik kanan daftar Rawat Inap ([log sesi 92](92-SESSION-2026-12-07.md)).
- Sesi 91 memverifikasi kelima formulir pasca-anestesi, memperbaiki cast skor otomatis di layar FormKlinis, dan mencatat hasil fixture penuh serta klik headless ([log sesi 91](91-SESSION-2026-12-07.md)).
- Sesi 90 merapikan ringkasan dan menggabungkan perubahan fitur klinis sesi 85–89 dalam commit lokal. Tidak ada push atau build EXE; lihat [log sesi 90](90-SESSION-2026-12-07.md).
- Skor Bromage, Steward, Aldrette, Check List Kesiapan Anestesi, dan Hemodialisa kini lulus build, fixture sintetis, buka/klik headless, simpan/ubah/hapus dan PDF sintetis. Pintu pintas Bromage juga muncul pada menu klik kanan Rawat Inap; interaksi pintasan dan pemakaian berdampingan dengan Java masih terbuka ([audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md)).
- Asuhan Gizi mencakup input, pilihan alergi, saran hitung antropometri, laporan dan PDF generik ([sesi 83](83-SESSION-2026-12-07.md)).
- Pengkajian Tambahan Risiko Melarikan Diri dan Perilaku Kekerasan memakai FormKlinis dengan pemetaan faktor/skor Java; build UI lulus ([sesi 82](82-SESSION-2026-12-07.md)).
- Pengkajian Tambahan Risiko Bunuh Diri memakai FormKlinis dengan pemetaan skor persis dari handler Java; build UI lulus ([sesi 81](81-SESSION-2026-12-07.md)).
- Awal Fisioterapi memakai FormKlinis untuk semua kolom per kunjungan, termasuk validasi tambah/ubah sesuai Java; build UI lulus ([sesi 80](80-SESSION-2026-12-07.md)).
- Check List Pemberian Fibrinolitik memakai FormKlinis dengan kesimpulan usulan dari 15 pilihan, laporan Menu M dan akses lewat pencari formulir. Build UI lulus; tes dan fixture belum dijalankan ([sesi 79](79-SESSION-2026-12-07.md)).
- Pengkajian Korban Kekerasan memakai FormKlinis dengan seluruh isian, pemilik pegawai, laporan Menu M, dan akses dari Registrasi serta katalog Rawat Inap ([sesi 78](78-SESSION-2026-12-07.md)). Build UI lulus; tes, fixture, klik, PDF, dan penggunaan bersama Java belum diverifikasi.
- Penilaian GRACE Score memakai mesin FormKlinis, menghitung kategori dan skor sesuai handler Java, serta memiliki laporan Menu M dan aksi isi/ubah per kunjungan ([sesi 76](76-SESSION-2026-12-07.md)). Build UI lulus; tes, fixture, klik, PDF dan penggunaan bersama Java belum diverifikasi.
- Penilaian BISHOP Score memakai mesin FormKlinis dengan kategori dari skor pilihan Java dan laporan Menu M; tersedia lewat katalog formulir Rawat Jalan, Rawat Inap, Registrasi, dan menu pasien ([sesi 77](77-SESSION-2026-12-07.md)). Build UI lulus; tes, fixture, klik, PDF dan penggunaan bersama Java belum diverifikasi.

- Farmasi memvalidasi, membatalkan dan menyerahkan resep, serta meretur obat pulang seluruhnya atau sebagian. Lab dan Radiologi memposting dan membalik jurnal.
- Halaman Tindakan Rawat Jalan bertab seperti Java, dengan menu klinis di kiri. Sembilan puluh sembilan formulir rekam medis bisa diisi, diubah, dihapus dan dicetak; 21 penilaian awal medis spesialis lulus fixture dan tes layar headless, belum diuji manual atau pada database RS ([log 16](16-SESSION-2026-11-29.md)). Kelompok sebelumnya mencakup 19 lembar observasi ([log 12](12-SESSION-2026-11-27.md#lembar-observasi-dan-pemantauan)) dan 40 skrining serta penilaian risiko ([log 14](14-SESSION-2026-11-28.md)).
- Rawat inap: tindakan bisa diubah dan dihapus dengan jurnal pembalik, pemeriksaan obstetri dan ginekologi bisa diisi, dan ada Hapus Data Salah untuk baris kamar ([log 12](12-SESSION-2026-11-27.md#fitur-rawat-inap)).
- Rawat gabung ibu dan bayi bisa dibuat dan dilepas, bayi tampil di bawah ibunya, dan Kasir menagih keduanya dalam satu nota ([log 12](12-SESSION-2026-11-27.md#rawat-gabung-ibu-dan-bayi)).
- Operasi/VK rawat inap bisa diinput dan dihapus beserta obat kamar operasi, laporan dan jurnalnya, dan ikut tagihan rawat inap ([log 12](12-SESSION-2026-11-27.md#operasi-rawat-inap)).
- Dokter bisa mengirim dan mengubah resep racikan rawat jalan ([log 12](12-SESSION-2026-11-27.md#resep-racikan-dari-dokter)).
- Kasir bisa menyimpan tagihan sebagai piutang, menerima cicilan dan membatalkannya ([log 12](12-SESSION-2026-11-27.md#piutang-pasien)).
- Tile **Piutang Obat & BHP** sudah memiliki komposer pembuatan piutang dengan stok, batch, riwayat dan jurnal; daftar nota tersimpan, cicilan, dan pembatalannya belum dipindahkan ([log 19](19-SESSION-2026-11-29.md)).
- Cetak ulang nota Kasir mengikuti layout nota Khanza (A4, `LaporanBilling.php` dan `LaporanBilling2.php`) dengan subtotal tiap kelompok biaya ([log 21](21-SESSION-2026-11-29.md)). Klik cetak di aplikasi belum diuji.
- Kasir menagih tambahan biaya, potongan biaya dan deposit rawat inap; ada juga empat lembar EWS ([log 14](14-SESSION-2026-11-28.md#kasir-deposit-tambahan-dan-potongan)).
- Kasir bisa membatalkan nota pelunasan atau piutang dan membalik jurnalnya ([log 14](14-SESSION-2026-11-28.md#batal-nota)).
- Tile Kelahiran Bayi bisa menyimpan, mengubah dan menghapus data kelahiran serta mencetak Surat Keterangan Lahir ([log 14](14-SESSION-2026-11-28.md#kelahiran-bayi)).
- Layar Rawat Inap bisa mengirim resep dokter serta permintaan lab dan radiologi ([log 14](14-SESSION-2026-11-28.md#order-rawat-inap)).
- Cek "kunjungan sudah ditagih" disatukan di `TagihanKunjungan` dan mengikuti Khanza (hanya baris `billing`).
- Pengaturan tanggal mundur Khanza tersedia pada profil koneksi.
- Order rawat jalan yang belum diproses bisa dibatalkan; layar laporan generik bisa dicetak PDF berkop.
- Peta fungsi: analisis statis terakhir menunjukkan 1.182 dari 2.202 pasangan tabel-aksi tulis dan semua aksi tulis untuk 389 dari 743 jendela Java; 529 punya sedikitnya pemetaan sebagian. Peta ini dibuat sebelum formulir sesi 83, 85 dan 86, jadi belum memuat ketiganya. Angka batas atas, bukan jaminan setara alur. Cakupan tile 1.041 dari 1.224; 183 tile Menu L ditunda. [Audit peta](../tracker/AUDIT_PETA_FUNGSI.md).
- Layar Rawat Inap dan menu klinis Rawat Jalan punya tombol pencarian formulir ([log 14](14-SESSION-2026-11-28.md#tombol-formulir)).
- Tes fixture terakhir 30 November lulus (backup 3, fixture 91, alur penunjang 1, skema penuh 47, tanpa database 239 lulus dan 63 dilewati). Sesi 45 mencatat 240 tes tanpa database lulus dan 63 dilewati.
- Belum diuji pada database RS, bersama klien Java, atau dengan klik di aplikasi memakai database. EXE lokal terbaru Windows x64 `0.5.0-alpha.202612071212` dibuat di sesi 84; rincian dan SHA-256 di [sesi 84](84-SESSION-2026-12-07.md). Build tetap lokal, tidak di-commit atau diunggah. Pre-release GitHub tertinggal dari source.

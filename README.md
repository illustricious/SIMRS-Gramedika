# SIMRS Gramedika

Penulisan ulang [SIMRS Khanza](https://github.com/mas-elkhanza/SIMRS-Khanza), sistem informasi rumah sakit sumber terbuka, dengan C#
(.NET 10) dan Avalonia UI. Bisa berjalan di Windows dan Linux, memakai database MySQL/MariaDB Khanza (`sik`) yang sudah ada,
beserta akun dan hak aksesnya.

[![Padanan tabel](docs/tracker/badge-tabel.svg)](#progres) [![Menu punya layar](docs/tracker/badge-layar.svg)](#progres) [![Diaudit selesai](docs/tracker/badge-audit.svg)](#progres)

> **Masih beta.** Banyak layar hanya bisa melihat data, sebagian besar tombol lama belum diaudit, dan transaksi baru diuji pada
> database sintetis. Baca [Sebelum memakai data asli](#sebelum-memakai-data-asli).

## Progres

[![Peta progres: satu kotak satu menu Khanza](docs/tracker/progres.svg)](docs/tracker/progres.svg)

Satu kotak adalah satu menu di dashboard Khanza, dikelompokkan menurut menu A sampai U. Warnanya membandingkan tabel database yang
dipakai jendela Java dengan yang dipakai di sini.

| Warna | Arti |
|---|---|
| Putih | sudah diaudit selesai |
| Hijau | semua tabel yang ditulis Khanza juga ditulis |
| Biru | jendela tampilan, semua tabelnya dibaca |
| Kuning | baru sebagian tabel, atau tercatat masih kurang |
| Merah | ada layar, tabelnya belum tersentuh |
| Pink | ada layar, tidak ada tabel untuk dibandingkan |
| Abu-abu | belum ada layar |

**Cara membacanya:** ini analisis kode, bukan uji perilaku. Tabel yang sama bisa ditulis dengan aturan, hak akses, atau hasil cetak
yang berbeda, jadi angkanya batas atas, bukan tanda siap dipakai.

### Tiga ukuran yang berbeda

| Ukuran (24 Desember 2026) | Angka |
|---|---:|
| Menu yang punya layar | 1.182 dari 1.224 |
| Pasangan tabel dan aksi tulis Java yang juga ada di sini ([peta fungsi](docs/tracker/PETA_FUNGSI.md)) | 2.157 dari 2.202 |
| Jendela Java penulis data yang seluruh tulisannya ada | 711 dari 743 |
| Tombol, popup, dan jendela yang sudah diaudit ([pelacak](docs/tracker/RINGKASAN.md)) | 1.673 dari 14.619 |
| Di antaranya dinyatakan selesai | 13 |

"Selesai" mensyaratkan bukti untuk seluruh alur, sehingga fitur yang sudah jalan pun sering masih tercatat "sebagian".
Pemetaan tabel tidak memasukkan bridging, jurnal, dan riwayat stok pada dua baris tabel dan jendela di atas.

Menu yang paling banyak sisanya adalah **L (bridging)**: 141 dari 183 sudah punya layar (42 sisanya SATUSEHAT). Yang sudah ada antara lain pengecekan data
BPJS, SEP, surat kontrol dan SPRI, rujukan keluar dan khusus, PRB, mapping VClaim, monitoring klaim, antrean dan pendaftaran Mobile JKN, ketersediaan kamar Aplicare, Sisrute, SIRANAP, ICare, INA-CBG, Apotek Online, PCare, Inhealth, Smart Klaim FHIR, dan mapping bridging; sebagian layarnya lebih sempit dari Khanza
([catatan](docs/audit/BRIDGING_BPJS.md)). Semuanya **belum dicoba ke server BPJS asli**. SATUSEHAT dikirim oleh layanan terpisah milik
pengelola proyek.

### Memperbarui angka dan gambar

```bash
node tools/peta-fungsi.mjs --java ../simrs-khanza/src   # hanya bila perbandingan tabel perlu disegarkan
node tools/tracker.mjs                                  # peta, badge, dan laporan pelacak
```

CI gagal bila laporan yang di-commit sudah kedaluwarsa.

## Yang sudah bisa dipakai

Alur berikut menulis ke database dengan mengikuti source Java untuk tabel, hak akses, dan jurnal bila disebut. Batasannya ada di
dokumen audit.

| Bagian | Tersedia |
|---|---|
| Registrasi ([audit](docs/tracker/AUDIT_REGISTRASI.md)) | Daftar kunjungan dengan nomor antrean Khanza, pasien baru, catatan dan status pasien, pasien meninggal, rujukan internal, masuk dan keluar, surat sakit, cetak berkop |
| IGD | Registrasi dan triase |
| Rawat jalan ([audit](docs/tracker/AUDIT_RAWAT_JALAN.md)) | Halaman kunjungan bertab, SOAPIE, catatan dokter, tindakan dengan jurnal, ICD-10 dan ICD-9, resep termasuk racikan, permintaan lab dan radiologi, resume medis |
| Rawat inap ([audit](docs/tracker/AUDIT_RAWAT_INAP.md)) | Masuk kamar, SOAPIE, tindakan dengan jurnal, pemeriksaan obstetri, rawat gabung, operasi, resume pulang, resep pulang sampai retur |
| Rekam medis ([audit](docs/tracker/AUDIT_REKAM_MEDIS.md)) | Isi, ubah, hapus, dan cetak formulir klinis (skor pemulihan, asesmen spesialis, skrining, lembar observasi, gizi, hemodialisa, checklist bedah, dan lain-lain) |
| Farmasi | Validasi resep termasuk racikan, penyerahan, penjualan bebas, hibah, UDD rawat inap, pembelian, retur, mutasi, stok opname |
| Laboratorium dan radiologi | Simpan hasil, jurnal saat simpan dan dibalik saat hapus |
| Kasir ([audit](docs/tracker/AUDIT_PELAYANAN_INTI.md)) | Billing gabungan ralan dan ranap, cetak ulang nota, piutang pasien dan cicilan, deposit, tambahan dan potongan biaya, retur obat sebelum billing |
| Keuangan | Jurnal manual, tarif dan rekening, hutang pemasok, hutang lain, piutang jasa, pembayaran jasa medis |
| Logistik non medis dan dapur | Stok opname, pengeluaran, pembelian, penerimaan, retur, hibah, pemesanan, permintaan |
| Toko dan koperasi | Penjualan tunai dan kredit, retur, pembelian, pemesanan, penerimaan, stok opname |
| Bridging BPJS | SEP, surat kontrol, SPRI, rujukan, PRB, mapping, monitoring klaim, referensi Apotek dan PCare, pendaftaran PCare (belum diuji ke server asli) |
| LIS dan RIS | LICA, Sysmex, ELIMS, TERAS, MEDQLAB, SMARTLAB, SOFTMEDIX, VANSLAB, SLIMS, RIS FUJI, dan RIS Care Stream (belum diuji ke alat atau server asli) |

Klik kanan baris pasien membuka menu yang disaring menurut hak akses Khanza. Laporan bisa diekspor ke CSV atau PDF berkop. Surat
rujukan, surat sakit, dan resume rawat jalan memuat kode QR dokter seperti Khanza, **bukan** tanda tangan elektronik tersertifikasi.

### Prioritas berikutnya

1. Jalankan transaksi pada salinan aman database rumah sakit, lalu cocokkan jurnal dan stok dengan Khanza Java.
2. Uji pemakaian bersamaan dengan klien Java.
3. Tutup celah alur inti: deposit rawat jalan, billing sebagian, retur setelah billing, retur bayi rawat gabung.
4. Uji bridging BPJS dengan kredensial uji.
5. Lanjutkan audit tombol dan alur ([daftar kerja](docs/tracker/PRIORITAS.md)).

## Seberapa besar proyek ini

Sumber acuan (snapshot `6da4e15`, 2 November 2026): 1.678 file Java (sekitar 2,2 juta baris termasuk kode tampilan Swing), 1.492
berkas `.form`, 1.326 laporan Jasper, 62 folder aplikasi web pendamping, dan 1.199 tabel di [dump skema](docs/audit/schema_sik.sql).

Penulisan ulang sejauh ini (commit pertama 3 November 2026, dihitung 23 Desember 2026, termasuk baris kosong dan komentar):

| Proyek | File C# | Baris C# | Isi |
|---|---:|---:|---|
| `SimrsGramedika.UI` | 212 | 38.519 | Aplikasi desktop, ditambah 40 file AXAML (4.466 baris) |
| `SimrsGramedika.Data` | 264 | 50.398 | Repositori, layanan, spesifikasi layar, jurnal |
| `SimrsGramedika.Tests` | 126 | 16.011 | Tes xUnit, UI headless, fixture database |
| `SimrsGramedika.Core` | 13 | 1.992 | Entitas, autentikasi, peta hak akses |
| `SimrsGramedika.Config` | 3 | 368 | Profil koneksi per pengguna |
| **Total** | **618** | **107.288** | 111.754 baris termasuk AXAML |

Jumlah baris bukan ukuran progres: banyak layar dibuat dari spesifikasi pendek.

## Teknis

| Lapisan | Teknologi |
|---|---|
| Bahasa dan runtime | C#, .NET 10 |
| Tampilan | Avalonia 12, tema terang dan gelap |
| Database | MySQL/MariaDB lewat MySqlConnector; EF Core (Pomelo) pada layar klinis awal |
| Cetak | QuestPDF, QRCoder |
| Tes | xUnit, Avalonia.Headless dengan Skia |
| Paket | Inno Setup, DEB, RPM, DMG ([catatan installer](installer/README.md)) |
| Pelacak | Node.js 22 |

- **Satu jendela, banyak halaman.** Dashboard A sampai U dibangun dari katalog 1.224 menu lama dan disaring menurut hak akses akun.
- **Layar dari spesifikasi.** `MasterSpec` dan `ReportSpec` menjelaskan sebagian besar layar; alur rumit punya layar dan layanan sendiri.
- **Skema lama dulu.** Aplikasi bekerja pada tabel Khanza agar datanya tetap terbaca Khanza. Tabel tambahan disertai skrip SQL:
  [serah resep pulang](docs/migrations/20261125_serah_resep_pulang.sql) dan
  [kepemilikan rumah](docs/audit/menu_t_kepemilikan_rumah.sql).
- **Transaksi aman.** Alur pelayanan dan billing mengunci baris kunjungan, memeriksa ulang status, lalu menyimpan dokumen, stok, dan
  jurnal sekaligus atau tidak sama sekali.

Selengkapnya di [arsitektur](docs/handover/02-ARCHITECTURE.md).

```
src/SimrsGramedika.Config   profil koneksi
src/SimrsGramedika.Core     tipe domain, peta hak akses lama
src/SimrsGramedika.Data     repositori dan layanan di atas skema sik
src/SimrsGramedika.UI       aplikasi desktop Avalonia
src/SimrsGramedika.Tests    tes unit, UI headless, fixture, dan smoke database
installer/                  paket Windows, Linux, macOS
tools/                      pelacak fitur dan skrip uji
docs/handover               serah terima, runbook, log sesi
docs/tracker                pelacak kesetaraan dan audit per alur
docs/audit                  skema, status dan sisa per menu
```

## Build, tes, pasang

Butuh .NET SDK 10 untuk build, database SIMRS Khanza (MySQL 5.7+ atau MariaDB 10.4+), dan Windows 10/11 atau Linux desktop berbasis
Debian/Ubuntu. Paket macOS dibuat tetapi hanya ditandatangani ad-hoc.

```bash
dotnet build SimrsGramedika.sln
dotnet test SimrsGramedika.sln
dotnet run --project src/SimrsGramedika.UI
```

Saat pertama dibuka, aplikasi menanyakan apakah komputer ini **Client** (isi koneksi database) atau **Server** (pasang MariaDB dan
buat database baru berstruktur Khanza beserta admin utama). Jalur Server belum diuji dari awal sampai akhir. Profil disimpan per
pengguna (`%APPDATA%\SimrsGramedika` di Windows, `~/.config/SimrsGramedika` di Linux), tidak pernah di repo.

### Tes

- Suite fixture penuh terakhir yang seluruhnya lulus (19 Desember 2026): 135 fixture, 121 skema penuh, 10 pasang server.
- 24 Desember 2026: suite fixture lulus (135 fixture, 173 skema penuh, 10 pasang server), 345 tes tanpa database lulus (165 dilewati)
  dan 34 tes SEP/bridging pada database sintetis lulus.
- 23 Desember 2026: semua menu dibuka otomatis pada skema kosong ([hasil](docs/tracker/AUDIT_UJI_LAYAR.md)).

Tes yang lulus tidak mencakup semua formulir atau cabang, dan hasil cetak belum diperiksa. Di Windows, `tools\uji-fixture.ps1`
menjalankan MariaDB sementara beserta seluruh suite ([runbook](docs/handover/01-RUNBOOK.md)). Smoke test baca saja terhadap database
yang dikonfigurasi:

```bash
SIMRS_DB_SMOKE=1 dotnet test SimrsGramedika.sln
```

### Unduh

Pre-release terakhir: [0.7.0 beta](https://github.com/illustricious/SIMRS-Gramedika/releases/tag/v0.7.0-beta.202612241516)
(24 Desember 2026).

| Platform | x64 / amd64 | arm64 |
|---|---|---|
| Windows (Setup EXE, butuh .NET 10 Runtime) | ada | ada |
| Linux .deb dan .rpm | ada | ada |
| macOS .dmg (ad-hoc, tanpa notarisasi) | Intel | Apple Silicon |

Paket-paket itu belum dicoba dipasang atau dijalankan. Versi lama ada di
[halaman Releases](https://github.com/illustricious/SIMRS-Gramedika/releases). Cara memaketkan sendiri: [installer/README.md](installer/README.md).

## Sebelum memakai data asli

- Jangan mengembangkan atau mencoba pada database produksi. Pakai salinan, dengan persetujuan pemilik data.
- Belum ada yang diverifikasi pada salinan database rumah sakit atau bersamaan dengan klien Khanza Java.
- Pemetaan rekening dan jurnal perlu direkonsiliasi tim keuangan.
- Rilis sampai `0.3.0-alpha.202611261200` menyimpan pemeriksaan lab dan radiologi **tanpa jurnal**. Rilis sampai `0.2.5-alpha` juga
  mencatat penjualan farmasi pada tabel yang salah. Data dari versi itu perlu direkonsiliasi.

## Dokumentasi

- [Serah terima pengembang](docs/handover/README.md) dan [runbook](docs/handover/01-RUNBOOK.md)
- [Pelacak fitur](docs/tracker/README.md) dan [prioritas](docs/tracker/PRIORITAS.md)
- [Audit layanan inti](docs/tracker/AUDIT_PELAYANAN_INTI.md)

## Kredit

Berdasarkan model data dan aturan bisnis SIMRS Khanza karya Windiarto Nugroho dan kontributor. Proyek ini penulisan ulang mandiri dan
tidak berafiliasi dengan pembuat aslinya.

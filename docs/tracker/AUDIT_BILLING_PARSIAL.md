# Audit billing parsial rawat jalan — 30 November 2026

Acuan: `keuangan/DlgBilingParsialRalan.java` pada sumber Khanza dan `schema_sik.sql`.

## Yang tersedia

Kasir menampilkan tindakan dokter, paramedis dan gabungan, registrasi, permintaan laboratorium PK/PA/MB, rincian laboratorium PK/MB, radiologi, serta obat Ralan. Daftar menunjukkan status dan nilai yang belum dibayar, serta dapat dicetak sebagai PDF.

Baris Laboratorium PA kini memiliki tombol **Rincian Tarif PA** yang membaca bagian RS, BHP, perujuk, dokter, petugas, KSO, manajemen, dan total dari `jns_perawatan_lab` untuk pemeriksaan dan kunjungan yang dipilih. Rincian ini hanya untuk memeriksa asal tarif; pembayaran tetap memakai satu baris pemeriksaan PA dan total tarifnya.

Tombol Riwayat menampilkan pembayaran dan pembatalan yang tercatat oleh Gramedika untuk kunjungan tersebut, termasuk waktu, layanan, akun bayar, jumlah, status dan petugas. Catatan pembatalan tetap ada meskipun nota aktif sudah habis.

Komponen berstatus `Belum` dapat dibayar satu per satu dengan akun bayar tanpa biaya admin. Pembayaran mengunci kunjungan, membaca ulang nilai dan status baris sumber memakai kunci lengkap, lalu menulis penanda sumber, nota `/PS`, billing, `detail_nota_jalan`, `tagihan_sadewa`, jurnal, dan catatan korelasi dalam satu transaksi. Pembatalan satu komponen yang dibayar Gramedika membalik penanda, jurnal yang tersimpan, penerimaan dan billing. Ketika seluruh komponen dibatalkan dan total billing nol, nota dihapus dan status kunjungan kembali `Belum Bayar`.

Pembuatan nomor nota `/PS` diseri-kan dengan named lock per database dan tanggal sampai baris nota tersimpan. Kunci unik `nota_jalan.no_nota` tetap menjadi pengaman bila klien Java membuat nomor bersamaan; transaksi yang bentrok akan dibatalkan.

Migrasi tambahan [20261130_billing_parsial.sql](../migrations/20261130_billing_parsial.sql) wajib dipasang sebelum fitur transaksi dipakai. Tabel `grm_billing_parsial` menyimpan kunci sumber, indeks billing dan rincian jurnal untuk pembatalan tepat sasaran. Aplikasi memberi pesan bila migrasi belum ada.

## Perbedaan dan batas Khanza

- Kunci tindakan mencakup dokter/petugas serta tanggal dan jam. Handler Java tidak selalu mencocokkan dokter/petugas saat simpan atau batal; dua tindakan sejenis pada waktu sama dapat terkena bersama. Gramedika mengharuskan tepat satu baris sumber berubah.
- Gramedika hanya membatalkan komponen yang dibayar Gramedika dan tercatat pada tabel korelasi. Pembatalan komponen yang dibayar Java tetap dikelola di Khanza. Ini mencegah pembalikan jurnal tanpa identitas sumber yang lengkap.
- Pembayaran tindakan dan penunjang memerlukan saldo akun suspense yang cukup pada jurnal kunjungan. Jika belum ada atau tidak cukup, pembayaran ditolak agar tidak mencatat pelunasan tanpa kewajiban yang telah terbentuk. Registrasi langsung mengkredit akun pendapatan registrasi.
- Skema PA tidak memiliki tabel rincian item bertarif seperti PK/MB. `detail_periksa_labpa` menyimpan uraian hasil klinis, sehingga tidak dibuat sebagai komponen tagihan tambahan. Query PA pada `DlgBilingParsialRalan.java` merujuk tabel permintaan PK pada beberapa join; Gramedika memakai `permintaan_labpa` dan `permintaan_pemeriksaan_labpa` sesuai relasi skema. Pembuatan komponen baru dari dialog billing Java belum tersedia. Akun bayar dengan PPN atau biaya admin belum didukung.
- Status `Suspen` pada tindakan mengikuti Khanza. Permintaan penunjang menjadi `Sudah`; obat dan registrasi memakai tabel penanda permintaan.
- Data rumah sakit dan pemakaian bersamaan klien Java belum diuji. Migrasi perlu diterapkan dan akun suspense perlu direkonsiliasi sebelum penggunaan operasional.

## Bukti uji

Fixture sintetis `BillingParsialTests` memeriksa pembayaran dan pembatalan registrasi, tindakan dan pemeriksaan PA, dua komponen pada satu nota dengan pembatalan salah satu komponen, dua kunjungan yang dibayar serentak dengan nomor nota berbeda, saldo suspense dan akun kas yang kembali setelah batal, serta rollback nota, penanda, jurnal dan tabel korelasi ketika penulisan billing gagal. Fixture PA juga mencocokkan rincian tarif terhadap `jns_perawatan_lab`, lalu memastikan pembayaran dan pembatalan hanya mengubah status pemeriksaan PA serta jumlah nota yang tepat. Pada 30 November 2026, `tools/uji-fixture.ps1` lulus: backup tanpa TLS 3, fixture 89, alur penunjang 1, skema penuh 44, dan tes tanpa database 235 lulus dengan 60 dilewati. Build Debug lulus. Uji klik manual dan penggunaan bersama Java belum dilakukan.

Guard tagihan penuh di modul lain tetap perlu diaudit per layanan sebelum input lanjutan setelah nota parsial. `KasirRepository` mengelompokkan rincian per jenis/nama/tarif, sehingga daftar agregatnya tidak dipakai untuk memilih sumber pembayaran parsial.

Penghapusan permintaan dari layar Laboratorium dan Radiologi kini mengunci `reg_periksa` dan permintaan, membaca ulang status sampel, lalu menolak bila sudah ada billing. Fixture alur penunjang memakai dua koneksi: penghapusan menunggu kunci kunjungan dan ditolak ketika billing disimpan oleh transaksi lain. Perlindungan ini mengikuti urutan kunci Gramedika; transaksi bersamaan dari klien Java belum diuji.

## Celah hak akses dan penjamin (1 Desember 2026)

Audit `DlgReg.java` menemukan pintasan Billing Parsial Java mensyaratkan hak `billing_parsial`, pengaturan `AKTIFKANBILLINGPARSIAL=yes`, serta penjamin kunjungan dalam `set_input_parsial`; Java juga menolak pasien yang pernah masuk kamar inap dari jalur ini dan menawarkan pemeriksaan piutang lama. Jalur Kasir Gramedika saat ini memeriksa `billing_ralan` atau `kasir_ralan`, dan kesetaraan pemeriksaan penjamin/pengaturan belum tersedia. Jangan anggap hak dan kelayakan jalur parsial sudah setara Khanza. Pintasan Registrasi tetap nonaktif sampai aturan tersebut dirancang dan diuji bersama transaksi dan profil konfigurasi.

Pembayaran baru kini juga mensyaratkan `billing_parsial` di samping hak billing/kasir yang sudah ada, memeriksa `set_input_parsial` setelah mengunci kunjungan, dan menolak kunjungan yang memiliki riwayat `kamar_inap`. Ini lebih ketat daripada pintasan Java karena juga mensyaratkan hak billing/kasir. Pemeriksaan aktivasi `AKTIFKANBILLINGPARSIAL`, hak `hapus_nota_salah` untuk pembatalan, penawaran piutang lama, serta uji operasional masih terbuka. Pembatalan pembayaran lama tidak terhalang perubahan penjamin.

Pengaturan profil `Aktifkan billing parsial rawat jalan` kini bawaan mati dan diimpor dari `AKTIFKANBILLINGPARSIAL`; pembayaran baru ditolak saat mati. Pembatalan memerlukan `hapus_nota_salah` dan tetap tersedia ketika aktivasi dimatikan, agar pembayaran Gramedika yang sudah ada dapat dibalik. Tombol mengikuti hak tersebut. Pemeriksaan piutang lama dan pintasan Registrasi masih terbuka. Pengaturan berlaku per profil komputer dan harus diselaraskan dengan konfigurasi Khanza.

## Pintasan dari Registrasi (1 Desember 2026)

Klik kanan kunjungan Rawat Jalan lalu pilih **Billing/Pembayaran Pasien → Billing Parsial**. Gramedika memeriksa ulang hak, aktivasi, kunjungan aktif, penjamin, dan riwayat kamar sebelum membuka dialog. Kelayakan penjamin diperiksa sebelum penawaran tunggakan. Transaksi membacanya kembali setelah mengunci kunjungan.

Seperti Khanza, penawaran memakai piutang `Belum Lunas` tertua dari nomor RM kunjungan tersebut dan pengguna bisa langsung melanjutkan billing parsial. Pembayaran tunggakan membuka dialog Piutang Pasien pada nomor rawat piutang tersebut dan memerlukan `bayar_piutang`. Pengguna tanpa hak itu diberi informasi dan dapat melanjutkan billing parsial. Hak akses billing tambahan Gramedika tetap berlaku.

`BillingParsialTests` memeriksa aktivasi, izin, penjamin, riwayat kamar, pemilihan piutang tertua, serta pembatasan dialog ke nomor rawat piutang yang cocok persis. `MenuCScreensTests` menguji aksi menu dan konteks baris yang diklik. Dialog belum diuji manual.

## Kelanjutan nota Khanza (1 Desember 2026)

Nota /PS buatan Khanza dapat menerima komponen baru bila rincian penerimaan tanpa PPN cocok dengan total Sadewa dan billing masih ada. Nomor nota dipertahankan. Korelasi sumber dan jurnal disimpan untuk pembayaran baru. Pembatalan hanya berlaku pada komponen yang dibayar Gramedika. Pembatalan komponen Gramedika mempertahankan penerimaan dan nota lama. Jangan mengedit nota yang sama secara bersamaan di kedua klien sebelum alur lintas klien diverifikasi.

# Audit billing parsial rawat jalan — 30 November 2026

Acuan: `keuangan/DlgBilingParsialRalan.java` pada sumber Khanza dan `schema_sik.sql`.

## Yang tersedia

Kasir menampilkan tindakan dokter, paramedis dan gabungan, registrasi, permintaan laboratorium PK/PA/MB, rincian laboratorium PK/MB, radiologi, serta obat Ralan. Daftar menunjukkan status dan nilai yang belum dibayar, serta dapat dicetak sebagai PDF.

Tombol Riwayat menampilkan pembayaran dan pembatalan yang tercatat oleh Gramedika untuk kunjungan tersebut, termasuk waktu, layanan, akun bayar, jumlah, status dan petugas. Catatan pembatalan tetap ada meskipun nota aktif sudah habis.

Komponen berstatus `Belum` dapat dibayar satu per satu dengan akun bayar tanpa biaya admin. Pembayaran mengunci kunjungan, membaca ulang nilai dan status baris sumber memakai kunci lengkap, lalu menulis penanda sumber, nota `/PS`, billing, `detail_nota_jalan`, `tagihan_sadewa`, jurnal, dan catatan korelasi dalam satu transaksi. Pembatalan satu komponen yang dibayar Gramedika membalik penanda, jurnal yang tersimpan, penerimaan dan billing. Ketika seluruh komponen dibatalkan dan total billing nol, nota dihapus dan status kunjungan kembali `Belum Bayar`.

Pembuatan nomor nota `/PS` diseri-kan dengan named lock per database dan tanggal sampai baris nota tersimpan. Kunci unik `nota_jalan.no_nota` tetap menjadi pengaman bila klien Java membuat nomor bersamaan; transaksi yang bentrok akan dibatalkan.

Migrasi tambahan [20261130_billing_parsial.sql](../migrations/20261130_billing_parsial.sql) wajib dipasang sebelum fitur transaksi dipakai. Tabel `grm_billing_parsial` menyimpan kunci sumber, indeks billing dan rincian jurnal untuk pembatalan tepat sasaran. Aplikasi memberi pesan bila migrasi belum ada.

## Perbedaan dan batas Khanza

- Kunci tindakan mencakup dokter/petugas serta tanggal dan jam. Handler Java tidak selalu mencocokkan dokter/petugas saat simpan atau batal; dua tindakan sejenis pada waktu sama dapat terkena bersama. Gramedika mengharuskan tepat satu baris sumber berubah.
- Gramedika hanya membatalkan komponen yang dibayar Gramedika dan tercatat pada tabel korelasi. Nota `/PS` yang berasal dari Java tetap dikelola di Khanza. Ini mencegah pembalikan jurnal tanpa identitas sumber yang lengkap.
- Pembayaran tindakan dan penunjang memerlukan saldo akun suspense yang cukup pada jurnal kunjungan. Jika belum ada atau tidak cukup, pembayaran ditolak agar tidak mencatat pelunasan tanpa kewajiban yang telah terbentuk. Registrasi langsung mengkredit akun pendapatan registrasi.
- Rincian lab PA dan pembuatan komponen baru dari dialog billing Java belum tersedia. Akun bayar dengan PPN atau biaya admin belum didukung.
- Status `Suspen` pada tindakan mengikuti Khanza. Permintaan penunjang menjadi `Sudah`; obat dan registrasi memakai tabel penanda permintaan.
- Nota parsial Java yang sudah ada, data rumah sakit, dan pemakaian bersamaan klien Java belum diuji. Migrasi perlu diterapkan dan akun suspense perlu direkonsiliasi sebelum penggunaan operasional.

## Bukti uji

Fixture sintetis `BillingParsialTests` memeriksa pembayaran dan pembatalan registrasi serta tindakan, dua komponen pada satu nota dengan pembatalan salah satu komponen, dua kunjungan yang dibayar serentak dengan nomor nota berbeda, saldo suspense dan akun kas yang kembali setelah batal, serta rollback nota, penanda, jurnal dan tabel korelasi ketika penulisan billing gagal. Pada 30 November 2026, `tools/uji-fixture.ps1` lulus: backup tanpa TLS 3, fixture 89, alur penunjang 1, skema penuh 44, dan tes tanpa database 235 lulus dengan 60 dilewati. Build Debug lulus. Uji klik manual dan penggunaan bersama Java belum dilakukan.

Guard tagihan penuh di modul lain tetap perlu diaudit per layanan sebelum input lanjutan setelah nota parsial. `KasirRepository` mengelompokkan rincian per jenis/nama/tarif, sehingga daftar agregatnya tidak dipakai untuk memilih sumber pembayaran parsial.

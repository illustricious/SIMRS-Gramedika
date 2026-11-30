# Audit awal billing parsial rawat jalan

Acuan `keuangan/DlgBilingParsialRalan.java` dan `KasirRepository` pada 30 November 2026. Ini catatan penelusuran, bukan fitur yang sudah dapat dipakai.

- Java memilih komponen secara individual: tindakan dokter/paramedis, permintaan lab dan detail lab, radiologi, obat dan registrasi. Tindakan yang sudah ada ditandai `Suspen`; permintaan penunjang ditandai `Sudah`; obat dicatat di `permintaan_obat`, dan registrasi di `permintaan_registrasi`. Untuk komponen baru Java juga dapat membuat tindakan dan permintaan.
- Nota memakai akhiran `/PS` dan disimpan di `nota_jalan`; rincian masuk `billing`, penerimaan ke `detail_nota_jalan`, jurnal dan `tagihan_sadewa` diperbarui, lalu `reg_periksa.status_bayar` menjadi `Sudah Bayar`. Pembatalan memilih komponen dan membalik penanda serta jurnal; nota dan billing dihapus jika jumlahnya habis.
- Gramedika saat ini menolak nota `/PS` dan mengarahkan pengguna ke Khanza. `KasirRincian` hanya menyimpan nama, nilai dan jenis, bukan identitas baris sumber; memilih baris berdasarkan nama dan nilai dapat mengenai tindakan yang salah atau menggandakan pembayaran. `TagihanKunjungan` menganggap setiap baris billing sebagai tagihan yang sudah dikunci; ini perlu ditinjau untuk input pelayanan lanjutan pada nota parsial.
- Sebelum membuka transaksi perlu identitas lengkap tiap baris sumber, penghitungan ulang di bawah kunci kunjungan, penanda yang cocok, jurnal per komponen, operasi berulang, pembatalan sebagian, serta interoperabilitas dengan nota `/PS` Java. Fixture harus memeriksa dua transaksi bersamaan, data berubah, rollback dan perhitungan ulang. Jangan mengaktifkan pembayaran memakai agregat rincian yang ada sekarang.

Belum ada transaksi pembayaran atau pembatalan, layar, tes transaksi, atau uji bersama Java/database rumah sakit. `BillingParsialService.DaftarTindakanAsync` mulai menyediakan pembacaan tindakan dengan kunci lengkap dan pemeriksaan izin; daftar tersebut belum dihubungkan ke layar dan tidak melakukan perubahan data.

## Temuan identitas dan pembatalan

Kunci tindakan dokter adalah `(no_rawat, kd_jenis_prw, kd_dokter, tgl_perawatan, jam_rawat)`; tindakan petugas menggunakan `nip`, dan gabungan menggunakan keduanya. Handler Java pada simpan dan pembatalan mencocokkan tanggal, jam, kunjungan dan jenis, tetapi tidak menyertakan dokter/petugas. Dua tindakan dengan jenis dan waktu sama tetapi petugas berbeda dapat sama-sama terkena. Implementasi Gramedika harus memakai kunci primer lengkap dan memeriksa tepat satu baris yang berubah; ini perbedaan keselamatan dari Java.

Pembatalan Java memperlakukan tindakan `Suspen` dengan mengembalikannya ke `Belum`, sedangkan tindakan `Sudah` dihapus; ia menambahkan baris billing negatif dan jurnal pembalik. Ia mengurangi saldo `detail_nota_jalan` dan `tagihan_sadewa`, dan baru menghapus nota serta membuka status kunjungan bila jumlah `billing.totalbiaya` menjadi nol. Pembedaan asal tindakan ini perlu dipertahankan, termasuk saat menerima nota yang dibuat Java. Permintaan pemeriksaan memakai kunci `(noorder, kd_jenis_prw)` dan permintaan obat memakai `(tanggal, jam, no_rawat, kode_brng)`.

Guard saat ini menyamakan keberadaan baris billing dengan kunjungan tertagih penuh. Mengubah guard secara global hanya berdasarkan akhiran `/PS` belum cukup: setiap layanan perlu memeriksa status pembayaran komponennya agar komponen yang telah dibayar tidak diubah. Selain itu `KasirRepository` mengelompokkan rincian per jenis/nama/tarif, sehingga tidak dapat menjadi sumber pilihan tindakan individual.

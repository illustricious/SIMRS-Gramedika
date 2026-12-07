# Prioritas pekerjaan dan progress

Diperbarui 7 Desember 2026. Cakupan layar tersedia di [ringkasan otomatis](RINGKASAN.md), dan celah fungsi ada di [audit peta fungsi](AUDIT_PETA_FUNGSI.md). Lihat [sesi 86](../handover/86-SESSION-2026-12-07.md) untuk posisi formulir terbaru.

Laboratorium dan Radiologi memakai palet serta header Registrasi. Panel filter dan tombol aksi juga dirapikan pada layar layanan yang disentuh, termasuk IGD, Farmasi, Rawat Jalan dan Rawat Inap. Uji visual interaktif setelah login masih terbuka.

Profil koneksi Windows sudah memakai DPAPI dan publisher installer menjadi `illustricious`. Menu native macOS tersedia di kode dan telah diuji strukturnya. Uji menu serta dekorasi jendela pada perangkat Mac masih terbuka. Registrasi menampilkan SEP, surat kontrol, dan rujukan keluar BPJS yang sudah tersimpan pada kunjungan terpilih.

| Urutan | Pekerjaan | Kondisi sekarang dan kriteria selesai |
|---|---|---|
| Saat ini | Registrasi (DlgReg) | Tambah, hapus satu baris, dan cetak daftar rujukan internal tersedia. Rujukan masuk mendukung tambah, ubah, dan pencarian perujuk. Draf rujukan dapat disimpan dalam satu transaksi dengan registrasi baru. Pasien baru dari dialog dengan penomoran RM Khanza tersedia. Cetak daftar sudah berkop RS. Rujukan keluar dan surat cuti sakit dapat ditambah, diubah dan dicetak. Berikutnya, uji dialog dan cetak dari aplikasi. Lihat [audit](AUDIT_REGISTRASI.md). |
| 0 | Verifikasi build dan tes | Build Debug dan suite tes berjalan dengan fixture MariaDB sintetis untuk Registrasi. Tinjau advisori NuGet untuk MySqlConnector 2.5.0 serta peringatan EF1002 di `RanapMenuRepository`. |
| 1 | Uji keselamatan alur pada database uji | Jalankan fixture Rawat Jalan dan Rawat Inap dengan data sintetis, lalu uji aplikasi pada salinan database rumah sakit yang aman. Uji dua koneksi terhadap billing/tindakan dan kesesuaian jurnal; periksa rollback, hak akses, dan hasil dengan Khanza Java. Jangan gunakan database produksi untuk eksperimen. |
| 2 | Rawat Jalan: tindakan dan kelengkapan klinis | Resep (termasuk racikan), permintaan lab/radiologi, ubah dan batal order yang belum diproses, serta resume dan cetaknya tersedia. Validasi, pembatalan dan penyerahan resep tersedia di Farmasi. Operasi Rawat Jalan masuk billing total. Kasir dapat melanjutkan nota parsial Java yang cocok tanpa PPN. Pembatalan pembayaran lama tetap di Khanza. Masih terbuka: rincian lab PA, cetak/template/hapus massal SOAPIE, master tarif, dan uji UI pada salinan database. [Audit](AUDIT_RAWAT_JALAN.md), [billing parsial](AUDIT_BILLING_PARSIAL.md). |
| 3 | Rawat Inap: tindakan, kamar dan SOAPIE | Pulang, resep pulang dan returnya, ubah/hapus tindakan dengan jurnal pembalik, obstetri dan ginekologi, Hapus Data Salah, rawat gabung ibu dan bayi, operasi, resep dokter dan permintaan lab/radiologi, serta data kelahiran bayi tersedia. Penggabungan dua kunjungan yang sudah memiliki kamar aktif tersedia. Rekonsiliasi akun pelunasan dengan data RS dan uji operasional masih terbuka. [Audit](AUDIT_RAWAT_INAP.md), [log 12](../handover/12-SESSION-2026-11-27.md#fitur-rawat-inap). |
| 4 | Audit dan lengkapi pelayanan inti | Tagihan gabungan Rawat Jalan dan Rawat Inap, piutang pasien dengan cicilan, komposer Piutang Obat & BHP, obat langsung, retur obat sebelum billing, pembelian langsung dan retur supplier punya alur transaksi. Piutang Obat mendukung daftar, rincian, cetak PDF, cicilan dan pembatalannya, serta pembatalan nota tanpa cicilan aktif. Fixture sintetis nonbatch lulus; batch, klik layar dan pemakaian bersama Java belum diuji. Jual Bebas batch dan nonbatch mendukung verifikasi Kasir dan retur pembeli untuk nota lunas tanpa PPN, racikan, diskon dan biaya tambahan. Retur Ralan perlu rekonsiliasi akun. Koreksi nota lunas tanpa piutang atau deposit kini dapat digabung dengan retur. Retur bayi gabung masih terbuka. Jurnal Lab, Radiologi, operasi, piutang dan retur perlu dicocokkan dengan Khanza pada salinan database. [Audit pelayanan inti](AUDIT_PELAYANAN_INTI.md). |
| 5 | Layar menu lain dan laporan | Uji layar dan query pada salinan database nyata, khususnya menu K, N, P, Q, R, S, J dan I. Lengkapi transaksi, laporan/cetak dan grafik berdasarkan kebutuhan operasional; banyak layar masih baca saja. FormKlinis kini mencakup Check List Kesiapan Anestesi dan Hemodialisa, Asuhan Gizi, Awal Fisioterapi, Check List Pemberian Fibrinolitik, serta penilaian risiko bunuh diri, melarikan diri dan perilaku kekerasan, selain formulir spesialis, skrining, observasi dan catatan gizi. Build bersih; fixture sintetis penuh lulus. Lima formulir pasca-anestesi lulus buka/klik headless, CRUD dan PDF sintetis. Verifikasi berdampingan dengan Java dan cetak pada perangkat masih terbuka ([audit](AUDIT_REKAM_MEDIS.md)). Cocokkan akun keuangan dengan bagan akun rumah sakit. |
| 6 | Bridging Menu L | 183 tile ditunda di aplikasi ini; pemilik menyiapkan bridging sebagai aplikasi terpisah yang cakupannya belum dipetakan. Inventarisasi kebutuhan dan spesifikasi integrasi BPJS/PCare, INA-CBG, Kemenkes dan pihak lain; siapkan kredensial serta lingkungan uji masing-masing sebelum implementasi dan uji end-to-end. |

Audit antrean dan kesiapan operasional: [AUDIT_ANTREAN.md](AUDIT_ANTREAN.md). Antrian Loket 2 menyediakan panel operator dan display per loket dengan bel. Tiket loket harian tersedia sebagai PDF 80 mm. Suara angka dan uji printer serta klien Java masih terbuka. Panggilan poli dari Kasir serta panggilan validasi dan penyerahan Farmasi ke Apotek 2 sudah tersedia. Antrian Unit/Poliklinik 1 menyediakan tiga unit dan display; suara angka dan uji perangkat masih terbuka.

Cetak daftar dan nota Piutang Obat sudah tersedia sebagai PDF. Pembatalan nota tanpa cicilan aktif kini tersedia; uji operasional masih terbuka. Lihat [audit](AUDIT_PELAYANAN_INTI.md#pembatalan-nota-piutang-obat--30-november-2026).

Untuk setiap batch: cocokkan handler dan aturan Java, dokumentasikan hak akses dan efek database, implementasikan dan uji alur termasuk kesalahan serta operasi bersamaan yang relevan, lalu perbarui bukti `status.json` dan jalankan `node tools/tracker.mjs`. Status “selesai” mensyaratkan bukti alur, bukan sekadar layar terbuka.

Registrasi membuka Billing Parsial dengan pemeriksaan kelayakan dan penawaran pembayaran tunggakan. Uji operasional alur tersebut masih terbuka. [Audit billing parsial](AUDIT_BILLING_PARSIAL.md#pintasan-dari-registrasi-1-desember-2026)

Perkembangan 3 Desember: Edukasi Pasien & Keluarga Rawat Jalan ditambahkan sebagai formulir per kunjungan. Uji fixture belum dijalankan pada sesi ini; rincian perbedaan dari Java dan batas yang belum diperiksa ada di [audit rekam medis](AUDIT_REKAM_MEDIS.md#edukasi-pasien--keluarga-rawat-jalan-3-desember-2026).


Perkembangan 3 Desember: Pengkajian Ulang Nyeri kini bisa diisi berkali-kali per kunjungan. Tes belum dijalankan; batas implementasi tercatat pada [audit rekam medis](AUDIT_REKAM_MEDIS.md#pengkajian-ulang-nyeri-3-desember-2026).

Perkembangan 5 Desember: Catatan ADIME Gizi kini mendukung isian per kunjungan, bukan hanya daftar. Rincian aturan dan batas cetak tercatat di [audit rekam medis](AUDIT_REKAM_MEDIS.md#catatan-adime-gizi--5-desember-2026).

Perkembangan 5 Desember: Pengkajian Pasien Penyakit Menular dan Imunitas Rendah kini bisa diisi per kunjungan. Lihat [audit rekam medis](AUDIT_REKAM_MEDIS.md#pengkajian-penyakit-menular-dan-imunitas-rendah--5-desember-2026).

Perkembangan 5 Desember: Pengkajian Tambahan Pasien Geriatri bisa diisi per kunjungan. Lihat [audit rekam medis](AUDIT_REKAM_MEDIS.md#pengkajian-tambahan-pasien-geriatri--5-desember-2026).

Perkembangan 5 Desember: Pengkajian Pasien Keracunan bisa diisi per kunjungan. Lihat [audit rekam medis](AUDIT_REKAM_MEDIS.md#pengkajian-pasien-keracunan--5-desember-2026).

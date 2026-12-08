# Handover untuk agen AI lain (29 November 2026)

Ditulis saat pemilik berpindah dari Claude ke ChatGPT. Dokumen ini cukup untuk mulai bekerja tanpa riwayat percakapan. Aturan wajib ada di [AGENTS.md](../../AGENTS.md).

## Proyek

Menulis ulang SIMRS Khanza (Java Swing) menjadi aplikasi C#, .NET 10 dan Avalonia, memakai database Khanza yang sama sehingga bisa berdampingan dengan klien Java. Targetnya fungsi yang setara, bukan hanya layar. Bridging (BPJS, Satu Sehat, dan sejenisnya, Menu L) ditunda di repo ini; pemilik menyiapkannya sebagai aplikasi terpisah ([log 12](12-SESSION-2026-11-27.md#bridging-di-aplikasi-terpisah)).

## Posisi terbaru

Master Tarif Rawat Jalan menyarankan kode `RJxxxxx` dan dapat menonaktifkan beberapa tarif terpilih dalam satu transaksi tanpa menghapus riwayat. Hasil PA di Billing Parsial memiliki tombol **Rincian Tarif PA**; item tagihan PA tetap satu per pemeriksaan sesuai skema. Build Debug lulus; tes/fixture dan klik UI belum dijalankan. Lihat [sesi 99](99-SESSION-2026-12-08.md), [sesi 98](98-SESSION-2026-12-08.md), dan [prioritas](../tracker/PRIORITAS.md).

Hapus beberapa SOAPIE terpilih kini tersedia pada pemeriksaan Rawat Jalan. Pilihan dihapus dalam satu transaksi setelah izin, pemilik, batas 48 jam dan konflik data diperiksa. Build Debug lulus; fixture, klik UI dan pemakaian bersama Java belum diuji. Lihat [sesi 97](97-SESSION-2026-12-08.md) dan [audit Rawat Jalan](../tracker/AUDIT_RAWAT_JALAN.md#hapus-beberapa-soapie-terpilih--8-desember-2026).

Registrasi baru menerima tanggal dan jam pilihan sesuai `TANGGALMUNDUR`; ketika terkunci, UI menonaktifkan kontrol dan layanan memakai waktu sekarang untuk non-Admin Utama. Edit kunjungan tetap mempertahankan waktu awal. Build Debug sesi 96 lulus dengan 0 error dan 6 warning lama. Lihat [sesi 96](96-SESSION-2026-12-07.md) dan [audit Registrasi](../tracker/AUDIT_REGISTRASI.md).

Rujukan Keluar mendukung tambah, ubah, hapus terkonfirmasi, cetak surat per rujukan, daftar lintas kunjungan dengan periode/pencarian serta PDF daftar berkop, dan pencarian diagnosis master seperti DlgCariPenyakit. Daftar memakai filter seperti DlgRujuk Java; buka/ubah mempertahankan pilihan nomor rujuk. Build lulus; tes/fixture dan klik UI untuk daftar/pemilih diagnosis belum dijalankan ([sesi 93](93-SESSION-2026-12-07.md), [sesi 94](94-SESSION-2026-12-07.md), [sesi 95](95-SESSION-2026-12-07.md), [audit Registrasi](../tracker/AUDIT_REGISTRASI.md)).

Skor Bromage Pasca Anestesi memakai FormKlinis. Skala tunggal empat pilihan menghasilkan nilai 0–3, default pilihan terakhir, dan keterangan ruang pemulihan dengan ambang <=2 sesuai Java. Menu M, katalog Operasi & Anestesi, submenu RM Operasi Registrasi, serta menu klik kanan pasien Rawat Inap menyediakan akses dengan pemeriksaan izin. Build dan fixture lengkap lulus; layar ini juga lulus buka/klik headless dan PDF sintetis bersama empat formulir pasca-anestesi lain ([sesi 91](91-SESSION-2026-12-07.md)). Rute khusus Rawat Inap baru di-build, belum diuji interaksinya. Lihat [sesi 89](89-SESSION-2026-12-07.md), [sesi 92](92-SESSION-2026-12-07.md), dan [audit](../tracker/AUDIT_REKAM_MEDIS.md#skor-bromage-pasca-anestesi--7-desember-2026).

Skor Steward Pasca Anestesi memakai FormKlinis: tiga kriteria, skor 0–2, total otomatis, dan keterangan pemindahan pada ambang 5 mengikuti Java. Laporan Menu M dan katalog kelompok Operasi & Anestesi menyediakan Isi/Ubah; submenu RM Operasi di Registrasi juga memiliki pintasan. Build, fixture lengkap, buka/klik headless, simpan/ubah/hapus sintetis, dan PDF lulus pada sesi 91. Lihat [sesi 88](88-SESSION-2026-12-07.md) dan [audit](../tracker/AUDIT_REKAM_MEDIS.md#skor-steward-pasca-anestesi--7-desember-2026).

Skor Aldrette Pasca Anestesi memakai FormKlinis untuk lima kriteria, skor otomatis 0–2, total dan keterangan pemindahan sesuai Java. Menu M dan submenu RM Operasi pada konteks Registrasi menyediakan Isi/Ubah. Build, fixture lengkap, buka/klik headless, simpan/ubah/hapus sintetis, dan PDF lulus pada sesi 91. Lihat [sesi 87](87-SESSION-2026-12-07.md) dan [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#skor-aldrette-pasca-anestesi--7-desember-2026).

Check List Kesiapan Anestesi memakai FormKlinis untuk sesi bertanggal, berisi 38 pilihan checklist Ya/Tidak, dokter anestesi, petugas pemilik, tindakan, teknik, dan keterangan sesuai Java. Laporan Menu M dan katalog Formulir Rekam Medis menyediakan akses Isi/Ubah. Build, fixture lengkap, buka/klik headless, simpan/ubah/hapus sintetis, dan PDF lulus pada sesi 91. Lihat [sesi 86](86-SESSION-2026-12-07.md) dan [audit](../tracker/AUDIT_REKAM_MEDIS.md#check-list-kesiapan-anestesi--7-desember-2026).

Hemodialisa memakai FormKlinis untuk sesi bertanggal dengan lima belas isian wajib, diagnosis ICD-10, dokter pemilik, pemeriksaan waktu registrasi, batas 48 jam, dan kunci tanggal sesuai Java. Laporan Menu M menyediakan semua isian dan aksi Isi/Ubah; katalog pasien dan Rawat Inap memuat form tersebut. Build, fixture lengkap, buka/klik headless, simpan/ubah/hapus sintetis, dan PDF lulus pada sesi 91. Lihat [sesi 85](85-SESSION-2026-12-07.md) dan [audit](../tracker/AUDIT_REKAM_MEDIS.md#hemodialisa--7-desember-2026).

Build EXE lokal Windows x64 `0.5.0-alpha.202612071212` selesai dan bertahan pada pemeriksaan startup 5 detik. SHA-256 dan warning build ada di [sesi 84](84-SESSION-2026-12-07.md). Artefak tetap lokal, tidak masuk commit dan tidak menjadi GitHub Release.

Asuhan Gizi tersedia sebagai FormKlinis untuk satu catatan per tanggal; seluruh 25 isian, tujuh pilihan alergi, perhitungan IMT, serta BB/U dan TB/U untuk umur bulan dipetakan dari Java. Menu M menyediakan laporan dan Isi/Ubah, sedangkan Rawat Jalan, Rawat Inap, Registrasi dan menu pasien memakai katalog formulir. Build Debug lulus dengan 0 error dan 2 warning lama; tes/fixture belum dijalankan. Cetak PDF generik menggantikan Jasper. Lihat [sesi 83](83-SESSION-2026-12-07.md) dan [audit](../tracker/AUDIT_REKAM_MEDIS.md#asuhan-gizi--7-desember-2026).

Pengkajian Tambahan Risiko Melarikan Diri dan Perilaku Kekerasan kini memakai FormKlinis. Skor statik/dinamis, total, dan level menyalin aturan Java; laporan Menu M dan pintasan Registrasi tersedia. Build UI lulus dengan 0 error dan 6 warning lama; tes/fixture belum dijalankan. Lihat [sesi 82](82-SESSION-2026-12-07.md) dan [audit](../tracker/AUDIT_REKAM_MEDIS.md#pengkajian-tambahan-risiko-melarikan-diri-dan-perilaku-kekerasan--7-desember-2026).

Pengkajian Tambahan Risiko Bunuh Diri memakai FormKlinis; skor statik/dinamis, total dan level dihitung sesuai handler Java. Laporan Menu M, pencari formulir dan submenu Registrasi tersedia. Build UI lulus dengan 0 error dan 6 warning lama; tes dan fixture belum dijalankan. Lihat [sesi 81](81-SESSION-2026-12-07.md) dan [audit](../tracker/AUDIT_REKAM_MEDIS.md#pengkajian-tambahan-risiko-bunuh-diri--7-desember-2026).

Awal Fisioterapi kini didefinisikan sebagai FormKlinis satu catatan per kunjungan dengan seluruh isian, izin dan pemilik pegawai. Validasi Java yang berbeda saat tambah dan ubah memakai opsi `WajibUbah` baru. Build UI lulus dengan 0 error dan 6 warning lama; tes dan fixture belum dijalankan. Lihat [sesi 80](80-SESSION-2026-12-07.md) dan [audit](../tracker/AUDIT_REKAM_MEDIS.md#awal-fisioterapi--7-desember-2026).

Check List Pemberian Fibrinolitik kini memakai FormKlinis dengan pilihan kontraindikasi/risiko tinggi, kesimpulan usulan yang tetap dapat diedit, laporan Menu M dan rute pencari formulir. Aturan pemilik petugas, batas 48 jam, waktu registrasi, dan tanggal mundur mengikuti Java. Build UI lulus dengan 0 error dan 6 warning yang sudah ada; tes serta fixture belum dijalankan. Lihat [sesi 79](79-SESSION-2026-12-07.md) dan [audit](../tracker/AUDIT_REKAM_MEDIS.md#check-list-pemberian-fibrinolitik--7-desember-2026).

Pengkajian Korban Kekerasan kini memakai FormKlinis, memuat riwayat dan temuan fisik, dengan pemeriksa pegawai sebagai pemilik catatan. Formulir tersedia dari submenu Pengkajian Lain-lain pada Registrasi dan katalog Formulir Rekam Medis Rawat Inap. Waktu ubah/hapus, pemeriksaan waktu registrasi, dan tanggal mundur mengikuti Java yang tidak membatasinya. Build UI lulus dengan 0 error dan 6 warning lama; tes dan fixture belum dijalankan. Lihat [sesi 78](78-SESSION-2026-12-07.md) dan [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#pengkajian-korban-kekerasan--7-desember-2026).

Penilaian BISHOP Score kini memakai FormKlinis, menghitung lima skor pilihan, total dan kategori seperti handler Java, serta tersedia melalui laporan Menu M dan katalog formulir Rawat Jalan, Rawat Inap, Registrasi, dan menu pasien. Build UI lulus dengan 0 error dan 6 warning lama; tes dan fixture belum dijalankan. Klik UI, PDF, dan penggunaan bersama Java belum diverifikasi. Lihat [sesi 77](77-SESSION-2026-12-07.md) dan [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#penilaian-bishop-score--7-desember-2026).

Penilaian GRACE Score kini memakai FormKlinis untuk input, menghitung delapan komponen skor dan kategori sesuai handler Java, serta menyediakan laporan Menu M dengan aksi isi/ubah per kunjungan. Build UI lulus dengan 0 error dan 2 warning lama; tes dan fixture belum dijalankan. Klik UI, PDF, dan penggunaan bersama Java belum diverifikasi. Rincian di [sesi 76](76-SESSION-2026-12-07.md) dan [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#penilaian-grace-score--7-desember-2026).

Pengkajian Derajat Dehidrasi kini memakai mesin FormKlinis, termasuk pemetaan enam kriteria, total dan interpretasi sesuai handler Java, serta akses dari Menu M, menu klinis Rawat Jalan, Registrasi dan Formulir Rekam Medis Rawat Inap. Interpretasi disarankan otomatis tetapi tetap dapat diedit. Build test project lulus dengan 0 error dan 8 warning lama; eksekusi tes dan `tools/peta-fungsi.mjs` terhalang testhost yang gagal tersambung setelah 30/90/180 detik. Klik UI, cetak Jasper, fixture database, dan penggunaan bersama Java belum diverifikasi. Rincian di [sesi 75](75-SESSION-2026-12-05.md) dan [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#pengkajian-derajat-dehidrasi--5-desember-2026).

Pengkajian Pasien Keracunan dapat diisi per kunjungan; lihat [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#pengkajian-pasien-keracunan--5-desember-2026).

Pengkajian Tambahan Pasien Geriatri dapat diisi per kunjungan; lihat [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#pengkajian-tambahan-pasien-geriatri--5-desember-2026).

Pengkajian Pasien Penyakit Menular dan Imunitas Rendah dapat diisi per kunjungan; rincian dan batasnya di [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#pengkajian-penyakit-menular-dan-imunitas-rendah--5-desember-2026).

Catatan ADIME Gizi kini dapat diisi melalui katalog formulir per kunjungan; aturan dan keterbatasan di [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#catatan-adime-gizi--5-desember-2026).

Antrean Apotek 1 memiliki operator dan papan desktop melalui menu Anjungan & Antrian. Panggilan memakai tabel `antriapotek`; bel menggantikan pengucapan angka Java. Rincian dan batasnya di [audit antrean](../tracker/AUDIT_ANTREAN.md#antrean-apotek-1--5-desember-2026).

Peta fungsi yang diperbarui mencatat 1.155 dari 2.202 pasangan tabel dan aksi tulis (52%); ini analisis statis dan batas atas, bukan ukuran kesetaraan alur.

Fixture sintetis 5 Desember lulus: backup 5 (1 dilewati), fixture 112, alur penunjang 1, skema penuh 49, serta tes tanpa database 263 (67 dilewati). Klik operator apotek dan penggunaan bersama Java belum diuji.

Enam layar Dashboard yang sebelumnya membuka PHP kini tampil langsung di C#. Antrean Foto KFR juga bisa dibuka dari Anjungan & Antrian. Simpan dan pratinjau berkas foto di Gramedika memakai migrasi `20261205_bukti_foto_kfr.sql`. Presensi Pegawai memiliki pratinjau tab C# mengikuti webapps; belum terhubung ke data, kamera, atau barcode. Portal lama tetap dipakai untuk input. Penggajian masih webapps. Lihat [audit presensi](../tracker/AUDIT_PRESENSI.md) dan [audit antrean](../tracker/AUDIT_ANTREAN.md#dashboard-desktop--5-desember-2026).

Layanan KFR bisa mengirim kunjungan tersimpan ke antrean kamera Khanza dan mengecek apakah bukti foto sudah tercatat. Penggantian permintaan aktif dan pelepasan tautan bukti sebelumnya dikonfirmasi dari formulir. Lihat [audit kamera KFR](../tracker/AUDIT_REKAM_MEDIS.md#kamera-layanan-kfr--5-desember-2026).

Laporan Tindakan Medis mendukung beberapa laporan per kunjungan, dibedakan berdasarkan tanggal dan jam. Menu M menyediakan pencarian menurut dokter, petugas dan isi laporan. Aturan pemilik serta perbedaan pemeriksaan aksi Ganti dari Java dicatat di [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#laporan-tindakan-medis--5-desember-2026).

Layanan Kedokteran Fisik & Rehabilitasi bisa dibuat, diubah, dihapus, dan dicetak per kunjungan. Catatan baru berstatus Belum Selesai. Perubahan pengkajian mempertahankan status yang dikelola dari Program KFR. Laporan Admisi dan Resume TOLAC kini dapat dicetak atau diekspor berdasarkan filter. Lihat [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#layanan-kedokteran-fisik--rehabilitasi--4-desember-2026).

## Posisi sesi 70

Admisi & Skoring TOLAC melengkapi daftar yang sebelumnya hanya baca. Skor Flamm–Geiger dan peluang VBAC mengikuti handler Java, dengan keputusan tetap dipilih oleh dokter. Perubahan berada di workspace bersama perapian bilah bawah Registrasi, IGD, Rawat Jalan, dan Rawat Inap. Lihat [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#admisi--skoring-tolac--4-desember-2026).

## Posisi sesi 69

Resume Hasil Persalinan TOLAC dapat diisi per kunjungan, diubah dan dihapus oleh dokter pemilik atau Admin Utama, serta dicetak sebagai PDF satu resume. Jalurnya tersedia di Menu M, area kerja Rawat Jalan dan menu klik kanan pasien. Lihat [sesi 69](69-SESSION-2026-12-03.md).

## Posisi sesi 66

Sesi 66 melanjutkan lima tile berstatus sebagian. Piutang Obat sudah memiliki pembatalan nota dan dukungan batch; bukti tracker diperbarui karena keterangannya tertinggal. Retur Dari Pembeli tetap membatasi variasi yang belum punya aturan nilai retur aman. Kelahiran Bayi kini mencetak daftar PDF dan menyediakan enam grafik terfilter periode/jenis kelamin; bridging Dukcapil masih terbuka. Form Edukasi menarik saran bahasa dari profil pasien; Pengkajian Ulang Nyeri dan Edukasi menampilkan seluruh isian pada daftar. Solusi berhasil dibuild; fixture/UI belum dijalankan. Lokasi `database.xml` yang disebut pemilik berisi konfigurasi Khanza terenkripsi, bukan spesifikasi Dukcapil; tidak dibuka atau dipakai. Lihat [sesi 66](66-SESSION-2026-12-03.md).

## Posisi sesi 67 (sebelum form A)

Audit peta menunjukkan 1.120/2.202 pasangan tabel dan aksi tulis (51%). Ditambahkan tambah/ubah Master Masalah MPP yang dapat dibuka dari daftar Evaluasi Awal MPP; penghapusan ditahan karena foreign key di dump skema mengarah ke master keperawatan, bukan master MPP. Form Evaluasi Awal MPP sendiri masih belum direplikasi dan tetap jadi celah fitur berikutnya. Dukcapil ditunda; konfigurasi terenkripsi tidak dibuka. Rincian dan hasil build di [sesi 67](67-SESSION-2026-12-03.md).

## Posisi terbaru sesi 68

Evaluasi Awal MPP kini memakai formulir klinis untuk induk dan daftar masalah terpilih, termasuk pencarian master, ubah/hapus sesuai pemilik, daftar dan cetak kode masalah. Parent dan detail disimpan dalam satu transaksi. Build berhasil (0 error, 8 warning); fixture dan UI belum diuji. Ketidakcocokan foreign key dalam dump schema masih membatasi verifikasi simpan detail. Lihat [sesi 68](68-SESSION-2026-12-03.md).

## Posisi terbaru sesi 65

Sesi 65 menambahkan Pengkajian Ulang Nyeri sebagai catatan berulang per kunjungan dengan hak petugas, seluruh pilihan dan validasi wajib. Handler Java tidak memberlakukan kunci tanggal, waktu registrasi atau batas 48 jam; aturan itu dimatikan. Tes/build belum dijalankan; daftar dan PDF Jasper khusus belum setara. Lihat [sesi 65](65-SESSION-2026-12-03.md).

Sesi 64 menambahkan Edukasi Pasien & Keluarga Rawat Jalan ke katalog `FormKlinis`; fixture memuat tabel dan master bahasa. Tes belum dijalankan. Perbedaan utama: bahasa harus dipilih dari lookup, sedangkan Java mengambilnya dari profil pasien; daftar/cetak Jasper belum disamakan. Rincian di [sesi 64](64-SESSION-2026-12-03.md).

Catatan Pengkajian Paska Operasi dapat diisi menggunakan mesin formulir; fixture awal 95 lulus. Commit yang diminta gagal karena `.git` tidak dapat ditulis. Lihat [sesi 63](63-SESSION-2026-12-02.md).

## Posisi terbaru sesi 62

Skrip fixture memakai direktori kerja yang lebih pendek dan impor terpisah per database; seluruh suite lulus. Rincian di [sesi 62](62-SESSION-2026-12-02.md).

## Posisi terbaru sesi 61

Catatan Implementasi MPP Form B kini memakai mesin formulir klinis; 93 tes fixture lulus. Impor skema penuh gagal dan masih perlu diagnosis. Rincian di [sesi 61](61-SESSION-2026-12-02.md).

## Posisi terbaru sesi 60

Master Sekolah mulai tersedia melalui formulir skrining merokok. Tes layar dan regenerasi peta fungsi belum selesai; batas fitur dan perbedaan Java ada di [sesi 60](60-SESSION-2026-12-02.md).

## Posisi terbaru sesi 59

Skrip installer memakai ikon shortcut berkas terpisah per versi; mode ekspor SQL opsional untuk Khanza Sanitize tersedia dan diuji pada data serta skema sintetis. Installer lokal `0.4.5-alpha.202612011504` sudah dibuat dan uji buka sampai Login lulus. Lihat [sesi 59](59-SESSION-2026-12-01.md) dan [audit backup](../tracker/AUDIT_BACKUP.md).

## Posisi terbaru sesi 58

Backup Database menyediakan ekspor kunjungan parsial berdasarkan tanggal registrasi. Ekspor ini bukan backup penuh dan tidak memuat data master. Installer lokal `0.4.5-alpha.202612011442` sudah dibuat; hasil tes, checksum dan perbandingan `../sik.sql` ada di [sesi 58](58-SESSION-2026-12-01.md) dan [audit backup](../tracker/AUDIT_BACKUP.md).

## Posisi terbaru sesi 57

Build framework-dependent Windows x64 0.4.5 alpha dan installer ringkas sudah disiapkan; keduanya membutuhkan .NET 10 Runtime. Periksa status Git dan Release; ukuran, checksum dan batas uji di [sesi 57](57-SESSION-2026-12-01.md).

## Posisi terbaru sesi 56

Logout sekarang menutup jendela antrean setelah aktivitas yang berjalan selesai. EXE lokal 0.4.5-alpha.202612011135 dibuat sebelum perbaikan ini. Lihat [sesi 56](56-SESSION-2026-12-01.md).

## Posisi terbaru sesi 55

Antrian Unit/Poliklinik 1 menyediakan tiga pasangan poli–dokter, pemanggilan, pembatalan dan display; batas serta perbedaan dari Java dicatat pada [audit antrean](../tracker/AUDIT_ANTREAN.md#antrian-unitpoliklinik-1-1-desember-2026). Judul dan tipografi dashboard mengikuti gaya halaman lain. EXE single-file lokal `0.4.5-alpha.202612011135` lulus uji buka sampai Login; checksum dan batas uji di [sesi 55](55-SESSION-2026-12-01.md).

## Posisi terbaru sesi 54

Check List Pre Operasi mendukung dua petugas, dengan hak ubah/hapus untuk salah satu petugas dan cetak PDF bersama. Peta fungsi mencatat 1.106 dari 2.202 pasangan tabel dan aksi tulis (50%), hasil analisis statis dan batas atas. Lihat [sesi 54](54-SESSION-2026-12-01.md) dan periksa status Git sebelum melanjutkan.

## Posisi terbaru sesi 53

Pengkajian Pre Operasi dan Pre Induksi tersedia sebagai formulir dokter per waktu pemeriksaan. Tema dipilih dari menu utama setelah login. Peta fungsi mencatat 1.103 dari 2.202 pasangan tabel dan aksi tulis (50%), hasil analisis statis dan batas atas. Tes sintetis lulus. EXE Windows portabel lokal `0.4.0-alpha.202612011043` lulus uji buka sampai login. Lihat [sesi 53](53-SESSION-2026-12-01.md) untuk checksum dan pekerjaan terbuka.

## Posisi terbaru sesi 52

Pengkajian Pre Induksi tersedia dan pemilihan tema dikembalikan ke menu utama setelah login. Peta fungsi mencatat 1.100 dari 2.202 pasangan tabel dan aksi tulis (50%), hasil analisis statis dan batas atas. Lihat [sesi 52](52-SESSION-2026-12-01.md).

## Posisi terbaru sesi 51

Pengkajian Psikologi Klinis dan kalender tanggal psikotes tersedia. Peta fungsi mencatat 1.097 dari 2.202 pasangan tabel dan aksi tulis (50%), hasil analisis statis dan batas atas. Lihat [sesi 51](51-SESSION-2026-12-01.md).

## Posisi terbaru sesi 50

Pengkajian Psikologi kini tersedia sebagai formulir per kunjungan. Peta fungsi mencatat 1.094 dari 2.202 pasangan tabel dan aksi tulis (50%), hasil analisis statis dan batas atas. Lihat [sesi 50](50-SESSION-2026-12-01.md).

## Posisi terbaru sesi 49

Koreksi nota dengan retur obat, kelanjutan nota parsial Khanza yang memenuhi syarat, dan penggabungan kunjungan rawat inap aktif tersedia. Lihat [sesi 49](49-SESSION-2026-12-01.md).

## Posisi terbaru sesi 48

Pengkajian Terapi Wicara tersedia sebagai formulir per kunjungan. Peta fungsi mencatat 1.091 dari 2.202 pasangan tabel dan aksi tulis (50%), hasil analisis statis dan batas atas. Lihat [sesi 48](48-SESSION-2026-12-01.md).

## Posisi terbaru sesi 47

Registrasi dapat membuka Billing Parsial setelah pemeriksaan kelayakan dan penawaran pembayaran tunggakan. Lihat [sesi 47](47-SESSION-2026-12-01.md).

## Posisi terbaru sesi 46

Formulir Penatalaksanaan Terapi Okupasi ditambahkan; lihat [sesi 46](46-SESSION-2026-12-01.md). Peta fungsi terbaru mencatat 1.088 dari 2.202 pasangan tabel-aksi tulis (49%); ini analisis statis dan batas atas. Periksa status Git sebelum melanjutkan.

## Posisi terbaru sesi 45

Profil Windows terenkripsi dengan DPAPI, metadata publisher Windows menjadi `illustricious`, dan macOS memperoleh bilah judul serta menu sistem. Lihat [sesi 45](45-SESSION-2026-11-30.md) untuk hasil tes, EXE lokal, dan batas verifikasi.

## Posisi terbaru sesi 41

Penghapusan permintaan Lab dan Radiologi kini memakai kunci kunjungan dan memeriksa ulang billing dalam transaksi. Uji dua koneksi sintetis lulus; lihat [log sesi 41](41-SESSION-2026-11-30.md). Perubahan lokal lain tetap ada; periksa `git status -sb` sebelum bekerja.

## Posisi terbaru sesi 39

Tema Hijau dan Pink serta Koneksi Database ringkas sudah diuji headless. Paket kandidat Windows x64 dan Debian amd64 berhasil dibuat secara lokal. Workflow rilis v0.4.0 alpha menambahkan DMG Intel dan Apple Silicon serta checksum. Lihat [log sesi 39](39-SESSION-2026-11-30.md) dan [panduan installer](../../installer/README.md).

## Posisi terbaru sesi 30

Billing parsial di Kasir kini mendukung daftar dan PDF komponen Ralan, pembayaran satu komponen, pembatalan pembayaran Gramedika, serta riwayat bayar/batal. Tombol batal hanya aktif untuk pembayaran Gramedika yang masih aktif. Nomor nota `/PS` diseri-kan antar klien Gramedika; fixture membayar dua kunjungan serentak dan seluruh suite sintetis lulus (3 backup, 89 fixture, 1 alur penunjang, 44 skema penuh, 235 tanpa database; 60 dilewati). Migrasi `docs/migrations/20261130_billing_parsial.sql` wajib dipasang sebelum transaksi. Nota parsial buatan Java tetap ditangani Khanza; rincian lab PA dan komponen baru dari dialog billing belum tersedia. Build Debug lulus dengan peringatan lama; UI belum diklik manual, database RS dan penggunaan bersama Java belum diuji. Lihat [sesi 38](38-SESSION-2026-11-30.md) dan [audit](../tracker/AUDIT_BILLING_PARSIAL.md).

Commit pembayaran parsial awal `d22d5ca`; perubahan riwayat dan penomoran nota menyusul pada commit berikutnya. Periksa `git log -2` dan `git status -sb` saat memulai sesi baru. Repo terakhir berada 3 commit di depan `origin/master` sebelum commit lanjutan; belum ada push. Folder `Logo/` tetap lokal dan EXE tidak di-commit.

Cetak rincian satu retur pembelian tersedia; lihat [sesi 37](37-SESSION-2026-11-30.md).

Kasir dapat menampilkan tindakan parsial secara baca saja; transaksi parsial belum tersedia. EXE lokal baru dan batasnya di [sesi 36](36-SESSION-2026-11-30.md).

Rincian barang retur pembelian tersedia pada daftar; lihat [sesi 35](35-SESSION-2026-11-30.md).

Daftar retur pembelian dapat dicetak sebagai PDF; billing parsial masih dalam tahap pondasi baca saja. Lihat [sesi 34](34-SESSION-2026-11-30.md).

Logo lengkap dipakai pada halaman login; cetak ulang nota Piutang Obat tersedia sebagai PDF. Lihat [log sesi 33](33-SESSION-2026-11-30.md).

Daftar Piutang Obat memiliki cetak PDF hasil pencarian; batasnya dicatat di [audit pelayanan inti](../tracker/AUDIT_PELAYANAN_INTI.md#cetak-daftar-piutang-obat--30-november-2026). Periksa status Git dan hasil tes sebelum melanjutkan.

Perbaikan backup untuk server tanpa TLS tersedia di workspace; batas dan cara kerjanya di [log sesi 31](31-SESSION-2026-11-30.md). Periksa status Git sebelum melanjutkan.

Source sesi 28–30 dicakup commit terbaru atas permintaan pemilik. EXE portabel lokal baru dan checksum ada di [log sesi 30](30-SESSION-2026-11-30.md); EXE tidak diunggah. Folder `Logo/` tetap lokal. Periksa status push melalui Git.

## Posisi terbaru sesi 29

Commit sampai `fdbc137` sudah di-push ke GitHub atas permintaan pemilik. Perubahan lokal sesi 28 dan ikon aplikasi baru belum di-commit atau di-push; tidak ada EXE baru. Lihat [log sesi 29](29-SESSION-2026-11-30.md).

## Posisi terbaru sesi 28

Penyimpanan waktu sampel laboratorium rawat jalan kini menyalakan penanda antrean PK/PA/MB. Perubahan belum di-commit; lihat [log sesi 28](28-SESSION-2026-11-30.md) dan [audit antrean](../tracker/AUDIT_ANTREAN.md).

## Posisi terbaru sesi 27

Panggil Masuk Poli dari Kasir tersedia dengan status berkas dan penanda Khanza. Batas MyISAM dan uji tercatat di [audit antrean](../tracker/AUDIT_ANTREAN.md) dan [log sesi 27](27-SESSION-2026-11-29.md). Perubahan sesi 22–27 dicakup commit setelah sesi tersebut atas permintaan pemilik.

## Posisi terbaru sesi 26

Antrean belum siap menggantikan Khanza sepenuhnya. Panggilan farmasi Apotek 2 dan perbaikan polling loket ditambah dan diuji sintetis; tiket loket, pemanggil poli dan suara angka belum ada. Lihat [audit](../tracker/AUDIT_ANTREAN.md) dan [log sesi 26](26-SESSION-2026-11-29.md). Perubahan sesi 22–26 belum di-commit.

## Posisi terbaru sesi 25

Pembatalan cicilan Piutang Obat tersedia dan mengembalikan saldo melalui penghapusan pembayaran serta jurnal pembalik atomik. Fixture sintetis dan klik headless lulus; detail serta batasnya di [log sesi 25](25-SESSION-2026-11-29.md). Perubahan sesi 22–25 belum di-commit.

## Posisi terbaru sesi 24

Pembayaran cicilan Piutang Obat dan jurnal atomik tersedia, dengan uji sintetis termasuk dua pembayaran bersamaan. Pembatalan pembayaran dan uji bersama Java belum tersedia; lihat [log sesi 24](24-SESSION-2026-11-29.md). Perubahan sesi 22–24 belum di-commit.

## Posisi terbaru sesi 23

Daftar Piutang Obat kini menghitung sisa setelah cicilan, diskon dan tidak terbayar, serta menampilkan riwayat dengan hak bayar_piutang. Lihat [log sesi 23](23-SESSION-2026-11-29.md); input dan pembatalan cicilan belum tersedia.

## Posisi terbaru sesi 22

Commit lokal `58f7eab` menyimpan fixture transaksi Piutang Obat. Workspace sesudahnya menambahkan daftar, pencarian dan rincian nota Piutang Obat; pengujian dan batasnya ada di [log sesi 22](22-SESSION-2026-11-29.md). Perubahan sesi 22 belum di-commit atau di-push.

## Posisi terakhir

| Hal | Keadaan |
|---|---|
| Commit fitur terakhir | `7cc55dd` retur obat Kasir dan pembatalannya; sudah di-push ke `origin/master`. Sebelumnya `2df2d19` retur farmasi dan 21 penilaian awal medis spesialis. |
| Push | `master` dan `origin/master` sama-sama di `7cc55dd`; push berhasil 29 November 2026. |
| EXE lokal terbaru | `dist/SIMRS-Gramedika-0.3.0-alpha.202611291138-win-x64-single.exe`, build Windows self-contained lokal 29 November, 63.883.867 byte, SHA-256 `FD42FBCFB9465E0D57DAD2B1DB57AA2AA3711914A401CC204104A953968CCBA7`; tidak dilacak Git. |
| Build lama di `dist/` | `202611280738`, belum diminta dihapus. `202611280241` sudah ada di Recycle Bin (dipindah 28 November 07.42, bukan oleh agen) |
| Release GitHub | Tidak dibuat; pre-release lama tertinggal dari source |
| Tes | 29 November: fixture 87, alur penunjang 1, skema penuh 40, tanpa database 234 lulus dan 54 dilewati. Retur Jual, retur Kasir dan katalog 99 formulir termasuk. |
| Peta fungsi | 1.037 dari 2.202 pasangan tabel-aksi tulis (47%) setelah regenerasi, analisis statis dan batas atas |
| Formulir rekam medis | 99 (21 batch baru belum diuji fixture/UI) |

### Perubahan lokal setelah handover ini

Pada 28 November, atas pilihan pemilik, ditambahkan **Pembelian Obat & BHP** (`PembelianView`, `PembelianRepository`) dan **Retur Ke Suplier** (`ReturBeliView`, `ReturBeliRepository`) mengikuti handler Java masing-masing, beserta fixture transaksi. Ringkasan dan batas uji ada di [log sesi 15](15-SESSION-2026-11-28.md) dan [audit pelayanan inti](../tracker/AUDIT_PELAYANAN_INTI.md). `uji-fixture.ps1` lulus pada 28 November sesudahnya (termasuk `PembelianTests` dan `ReturBeliTests`). Klik layar, database RS dan klien Java belum diuji.

Perubahan lokal berikutnya menambahkan **Retur Dari Pembeli** (`ReturJualView`, `ReturJualRepository`) untuk nota Jual Bebas lunas nonbatch tanpa diskon/biaya tambahan. Layar menyediakan input, daftar, PDF dan pembatalan Admin Utama yang mengurangi stok serta membalik jurnal. Fixture `ReturJualTests` lulus dalam skrip fixture; tes layar headless lulus. Belum diuji klik manual, database RS, atau penggunaan bersamaan dengan Java. Lihat batas dan rincian pada [log sesi 15](15-SESSION-2026-11-28.md#retur-dari-pembeli-farmasi).

Perubahan lokal terbaru menambahkan **21 penilaian awal medis spesialis** ke `FormPenilaianAwalMedis.cs` (815 isian), sehingga katalog menjadi 99 formulir. Aturan pemilik dokter, satu catatan per kunjungan, hak akses dan waktu dikelola mesin `FormKlinis`; 105 entri jendela/aksi ditandai sebagian di tracker. Seluruh fixture dan tes layar headless lulus. Pemeriksaan statis dan tes cocokkan tabel, kolom, pilihan, serta batas teks dengan skema. Lima tabel berbeda dari pilihan Kesadaran Java karena enum DDL lebih sempit; audit mencatat nama tabel dan batasnya. Belum diuji klik manual atau database RS. Rincian ada di [log sesi 16](16-SESSION-2026-11-29.md) dan [audit rekam medis](../tracker/AUDIT_REKAM_MEDIS.md#penilaian-awal-medis-spesialis-29-november-2026).

Perubahan terbaru menambahkan **obat langsung Kasir** serta **Retur Obat Ralan dan pembatalan retur sebelum Billing**. Retur tersedia bagi kunjungan Ralan/Ranap sebelum nota, dibatasi sisa kumulatif, mengembalikan stok/batch, dan ditandai `Hapus` pada riwayat saat dibatalkan. Pembatalan ditolak sesudah billing atau jika stok sudah terpakai. Retur Ralan adalah tambahan di luar alur Kasir Java, memakai akun retur pembeli dan akun HPP/persediaan Ralan; rekonsiliasi akun perlu dilakukan sebelum pemakaian operasional. Build Release dan seluruh fixture sintetis lulus (40 tes skema penuh); belum diuji klik manual, database RS, pelunasan penuh/jurnal, atau penggunaan bersama Java. Perubahan di-commit sebagai `7cc55dd` dan di-push ke `master`; EXE lokal tidak dilacak Git. Rincian ada di [log sesi 18](18-SESSION-2026-11-29.md) dan [audit pelayanan inti](../tracker/AUDIT_PELAYANAN_INTI.md#obat-langsung-dan-retur-obat-di-kasir-29-november-2026).

Perubahan lokal terbaru menambahkan **komposer Piutang Obat & BHP** di `PiutangObatView`/`PiutangObatRepository`, mengikuti `inventory/DlgPiutang.java`: menulis header dan detail, mengurangi stok gudang/batch, mencatat riwayat dan jurnal dalam satu transaksi. Tile `btnPiutang` sekarang membuka layar komposer. Build berhasil; fixture, klik layar, database RS, dan penggunaan bersama Java belum diuji. Daftar/cari nota tersimpan, cetak, pembayaran/cicilan serta pembatalan dari `DlgCariPiutang` belum dipindahkan. [Log sesi 19](19-SESSION-2026-11-29.md) dan [audit pelayanan inti](../tracker/AUDIT_PELAYANAN_INTI.md) mencatat batasnya.

Sesi 21 menggantikan format nota di paragraf berikut dengan layout nota Khanza ([log sesi 21](21-SESSION-2026-11-29.md)).

Perubahan lokal terbaru juga memperbaiki **cetak ulang nota Kasir**: subtotal Tindakan & Penunjang terpisah dari Obat & BHP, PPN dan komponen lain, sebelum Grand Total. Grand Total tetap memakai snapshot billing tersimpan. Build berhasil; fixture dan klik cetak belum dijalankan. Preview sintetis tersimpan lokal di `dist/preview-nota-kasir-sintetis.pdf` dan `.png`. Lihat [log sesi 20](20-SESSION-2026-11-29.md) dan [audit pelayanan inti](../tracker/AUDIT_PELAYANAN_INTI.md).

### Catatan uji EXE `202611281617`

Dibuka 12 kali dengan folder konfigurasi kosong. Sepuluh kali jendela **Koneksi Database** muncul dan bertahan. Dua kali proses selesai sendiri; kode keluar hanya terekam pada salah satunya, yaitu 0. Log Application Windows tidak memuat catatan galat aplikasi pada rentang uji. Dengan folder konfigurasi kosong, kode awal keluar secara normal bila jendela koneksi ditutup, dan komputernya sedang dipakai, jadi dugaan terkuat jendelanya ditutup dari luar. **Belum terbukti.** Sembilan percobaan terakhir yang diukur (enam build ini, tiga build `202611280738`) semuanya bertahan. Bila pemilik melaporkan aplikasi menutup sendiri, mulai dari `App.axaml.cs`. Login, menu dan database belum diuji pada build ini.

Commit lokal `581bb3c` memperbaiki pelunasan dan pembatalan retur rawat jalan. EXE portabel lokal `202611291255` dari commit itu lulus uji buka sampai Koneksi Database. Sesudahnya, perubahan workspace menambahkan Jual Bebas batch dan verifikasi pembayaran lewat **Kasir → Penjualan Farmasi**. Fixture sintetis lulus (87 fixture, 1 alur penunjang, 41 skema penuh, dan 234 tes tanpa database dengan 55 dilewati). Batas PPN, racikan, diskon, biaya tambahan, dan uji operasional ada di [audit pelayanan inti](../tracker/AUDIT_PELAYANAN_INTI.md).

Workspace juga memuat **Retur Dari Pembeli untuk Jual Bebas batch**. Uji skema penuh mencakup dua batch pada satu nota, salah faktur, batas jumlah per batch, serta rollback ketika pembatalan gagal. Seluruh fixture sintetis lulus kembali dengan jumlah yang sama.

## Lingkungan

Pengembangan dilakukan di Windows 11.

- .NET SDK 10, Node 22 atau lebih baru, Python 3 (untuk `tools/survei-formulir.py`), PowerShell 5.1.
- Set `$env:MSBuildEnableWorkloadResolver = 'false'` sebelum build. Opsi build yang dipakai: `-m:1 -p:UseSharedCompilation=false -p:NuGetAudit=false`.
- Aktifkan hook sekali per clone: `git config core.hooksPath .githooks`. Hook memperbarui laporan tracker pada setiap commit.
- **Sumber Java acuan** tidak ada di repo ini. Letakkan di sebelah folder repo: `git clone https://github.com/mas-elkhanza/simrs-khanza ../simrs-khanza`, lalu `git -C ../simrs-khanza checkout 6da4e15deb`. Salinan lokal pemilik hanya berbeda karena berkas `.jasper` dan hasil build dihapus; tidak ada berkas `.java` di `src` yang berbeda menurut `git status`.
- **MariaDB portabel** untuk tes: `dist/mariadb-test-11.4.8.zip` (tidak di git). Di komputer lain, unduh paket ZIP MariaDB 11.4 untuk Windows dan beri `-MariaDb <folder>` pada skrip.
- Lingkungan Linux atau cloud: `dotnet test` tetap jalan dan tes database dilewati. Skrip fixture hanya untuk Windows; langkah manual ada di [runbook](01-RUNBOOK.md#menjalankan-fixture-satu-per-satu). Katakan terus terang bila tes database tidak bisa dijalankan.

## Cara kerja yang sudah dipakai

1. Baca handler dan aturan di Java (`..\simrs-khanza\src`) sebelum menulis: validasi, hak akses, tabel yang ditulis, jurnal, penomoran.
2. Cocokkan nama tabel dan kolom dengan `docs/audit/schema_sik.sql`.
3. Logika dan SQL di `SimrsGramedika.Data`, layar di `SimrsGramedika.UI`. Tulisan yang berkaitan harus satu transaksi.
4. Tes fixture baru: kelas tes dengan atribut yang melewati diri bila `SIMRS_<NAMA>_FIXTURE_PORT` kosong, database `simrs_<nama>_fixture`, lalu daftarkan di kamus `$lain` pada `tools/uji-fixture.ps1`. Contoh: `KasirBatalNotaTests`.
5. Layar baru ditambahkan ke `MenuCScreensTests`, lalu diklik dengan tes headless sementara (di bawah).
6. Perbarui dokumen audit terkait, `PRIORITAS.md`, log sesi dan handover, `docs/tracker/status.json`; jalankan `node tools/peta-fungsi.mjs --java ../simrs-khanza/src` lalu `node tools/tracker.mjs`. Samakan angka progres di handover.
7. Laporkan apa adanya: yang sudah diuji, yang belum, dan perbedaan dari Khanza. Database rumah sakit belum pernah diuji.

### Uji klik headless

Tulis `src/SimrsGramedika.Tests/ZzSementaraKlikTests.cs`, jalankan skrip, lihat gambarnya, lalu **hapus** tes itu dan folder `TestResults`.

```powershell
powershell -ExecutionPolicy Bypass -File tools\klik-headless.ps1
```

Contoh berikut sudah dijalankan dan lulus:

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.RekamMedis;

namespace SimrsGramedika.Tests;

public class ZzSementaraKlikTests
{
    [Fact]
    public void Klik()
    {
        var shots = Environment.GetEnvironmentVariable("ZZ_SHOTS");
        if (shots is null) return;
        var galat = new List<string>();
        var thread = new Thread(() =>
        {
            try { Jalankan(shots); }
            catch (Exception ex) { galat.Add(ex.ToString()); }
        });
        thread.Start();
        thread.Join();
        Assert.True(galat.Count == 0, string.Join("\n", galat));
    }

    private static void Tunggu(Func<bool> syarat, string apa)
    {
        var batas = DateTime.Now.AddSeconds(20);
        while (!syarat())
        {
            if (DateTime.Now > batas) throw new TimeoutException(apa);
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }
        for (var i = 0; i < 30; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
    }

    private static void Jalankan(string shots)
    {
        AppBuilder.Configure<SimrsGramedika.UI.App>().UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
        var settings = DatabaseSettings.Load();
        // Panggilan database di thread UI harus lewat Task.Run; menunggu langsung membuat tes macet.
        var db = Task.Run(() => Db.OpenAsync(settings)).GetAwaiter().GetResult();
        void Sql(string q) => Task.Run(() => db.ExecAsync(q)).GetAwaiter().GetResult();
        // Data sintetis boleh hanya mengisi kolom yang dipakai.
        Sql("SET SESSION sql_mode='', FOREIGN_KEY_CHECKS=0");
        Sql("INSERT INTO pegawai(nik,nama,stts_aktif) VALUES ('BD01','Bidan Sintetis','AKTIF')");

        AppSession.CurrentUser = new() { UserId = "uji", Permissions = new HashSet<string> { "kelahiran_bayi" } };
        var view = new KelahiranBayiView();
        var window = new Window { Width = 1366, Height = 768, Content = view };
        window.Show();
        var muat = view.ReloadAsync();
        Tunggu(() => muat.IsCompleted, "muat layar");
        Directory.CreateDirectory(shots);
        window.CaptureRenderedFrame()!.Save(Path.Combine(shots, "contoh.png"));
        window.Close();
        Task.Run(() => db.DisposeAsync().AsTask()).GetAwaiter().GetResult();
    }
}
```

Untuk klik: `button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))`. Kontrol yang dibuat dari kode dicari dengan `view.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "...")`, bukan `FindControl`. Dialog ada di `window.OwnedWindows`.

## Jebakan yang pernah terjadi

- Berkas repo bercampur CRLF dan LF, sebagian ber-BOM. Pertahankan bila mengubah lewat skrip, dan pastikan teks yang diganti cocok tepat satu kali.
- Perintah panjang berkutip di Bash gagal; tulis skrip ke berkas dulu.
- EF Core mengembalikan entitas yang sudah dilacak dengan nilai lama. Kosongkan `ChangeTracker` atau pakai context baru sebelum membaca ulang baris yang diubah lewat SQL.
- Baris tabel lama bisa berisi `NULL` pada kolom yang di entitas dianggap tidak kosong. Jangan memuat entitas utuh hanya untuk mengunci baris.
- `AppSession` ada di namespace `SimrsGramedika.Core.Auth`.
- Koneksi memakai `GuidFormat=None`; tanpa itu kolom 36 karakter dibaca sebagai GUID.
- Urutan kunci transaksi: baris `reg_periksa` lebih dulu ([arsitektur](02-ARCHITECTURE.md#urutan-kunci-transaksi)). Cek "sudah ditagih" lewat `TagihanKunjungan`.
- ID di `status.json` harus ada di `fitur.tsv` (menu popup `popup|berkas|...|Nama`, tombol `aksi|berkas|Nama`). `peta-fungsi.mjs` berhenti bila berkas baru merakit nama tabel tetapi belum didaftarkan di skrip.
- Matikan aplikasi yang sedang berjalan sebelum build ulang. Folder induk memuat proyek lain; jangan sentuh proses atau berkasnya.

## Pekerjaan berikutnya

Pembelian langsung, retur beli, retur dari pembeli Farmasi, obat langsung dan retur obat Ranap Kasir sudah dikerjakan dan lulus tes fixture; belum diuji klik manual atau pada database RS.

| Calon | Acuan dan catatan |
|---|---|
| Piutang obat | `inventory/DlgPiutang.java`. Telusuri perilaku Java, tabel transaksinya, mutasi stok dan jurnal sebelum implementasi. |
| Formulir rekam medis kelompok berikutnya | Penilaian awal medis spesialis sudah lulus fixture dan tes layar headless; berikutnya lain-lain (19), lalu gizi, nyeri ulang, TOLAC dan edukasi. Lihat [log sesi 16](16-SESSION-2026-11-29.md). |
| Operasi rawat jalan | Operasi baru tersedia untuk rawat inap. |
| Sisa kelahiran bayi | Buka dari Rawat Inap atau Pasien, cetak daftar, label, templat surat rumah sakit. |
| Sisa Kasir dan Farmasi | Retur bayi rawat gabung, retur kunjungan setelah nota tersimpan, dan interoperabilitas pembatalan nota parsial Java. Retur Ralan adalah tambahan di luar Kasir Java, akun perlu direkonsiliasi. |
| Uji pada salinan database RS | Perlu persetujuan pemilik sistem. Daftar menu yang dipakai harian akan memperjelas prioritas. |

Prioritas lengkap: [PRIORITAS.md](../tracker/PRIORITAS.md) dan [peta fungsi](../tracker/AUDIT_PETA_FUNGSI.md).

## Keputusan dan pertanyaan pemilik

Sudah diputuskan:

- Batal nota sementara mengikuti Khanza: tanpa batas tanggal dan tanpa kolom alasan.
- Perbedaan dari Khanza diterima bila lebih akurat dan efisien.
- Skor Warna Kulit EWS Neonatus tidak dijumlahkan karena dasar WHO atau Kemenkes tidak ditemukan.

Belum dijawab: lihat [log 14](14-SESSION-2026-11-28.md#pertanyaan-yang-belum-dijawab-pemilik).

## Prompt pembuka

> Baca `AGENTS.md` dan `docs/handover/15-HANDOVER-AGEN-LAIN.md`. Cek `git status -sb` dan `git log -5`, lalu jalankan `tools\uji-fixture.ps1` bila lingkungannya mendukung. Laporkan hasilnya singkat dalam bahasa Indonesia santai, lalu tunggu saya memilih pekerjaan. Jangan commit atau push sebelum saya minta.

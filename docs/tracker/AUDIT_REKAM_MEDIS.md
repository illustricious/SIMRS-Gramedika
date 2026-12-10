# Audit formulir rekam medis (29 November 2026)

## Pengkajian Awal Keperawatan Bayi/Anak — 10 Desember 2026

`penilaian_awal_keperawatan_ralan_bayi` tersedia sebagai FormKlinis satu catatan per kunjungan dengan pemilik petugas dan izin Java `penilaian_awal_keperawatan_anak`. Form mencakup pengkajian, skrining gizi empat item, dan skala nyeri lima komponen; tabel masalah/rencana memakai master anak dan relasi yang sama dengan Java. Riwayat imunisasi pasien memakai tabel terpisah `riwayat_imunisasi`, berdasarkan nomor RM, dengan pilihan master dan dosis 1–6 seperti Java. Keluhan utama, RPD, RPO, dan petugas wajib sesuai handler Java. PDF memakai laporan umum. Build dan uji fixture/UI/PDF belum dijalankan.

## Pengkajian Awal Keperawatan Ralan Geriatri — 10 Desember 2026

Form `penilaian_awal_keperawatan_ralan_geriatri` memakai FormKlinis untuk satu catatan per kunjungan, pemilik petugas, hak `penilaian_awal_keperawatan_ralan_geriatri`, dan 77 isian sesuai seluruh kolom non-kunci pada skema. Daftar masalah dan rencana memakai tabel relasi Geriatri; rencana disaring menurut masalah yang dipilih.

Pilihan edukasi dan Frailty Phenotype mengikuti `RMPenilaianAwalKeperawatanRalanGeriatri.java`. Nilai setiap item Frailty memakai indeks pilihan Java, skor total dijumlahkan, dan statusnya mengikuti batas Java: 0 Sehat, 1–2 Sedikit Lemah, 3–4 Lemah, di atas 4 Sangat Lemah. BMI dan skor skrining gizi juga mengikuti pola form Keperawatan Ralan umum. Java mewajibkan Keluhan Utama, RPD, RPO dan petugas; waktu registrasi, pemilik, izin, dan batas perubahan mengikuti FormKlinis. Cetak menggunakan PDF umum, bukan Jasper khusus.

Pemetaan statis dilengkapi dump spesifikasi sementara untuk tabel utama dan dua relasi, karena parser belum menurunkan `FormKlinis.Rincian` secara otomatis. Build Data Debug berhasil. Verifikasi sintetis sesi 123: simpan, ubah, hapus, muat relasi dan pembuatan PDF lulus; uji headless membangun layar serta mengaktifkan tombol Kosongkan. PDF umum tiga halaman dirender dan ditinjau; seluruh isian, kedua relasi, dan tanda tangan terbaca tanpa terpotong, tetapi halaman ketiga hanya berisi baris rencana terakhir dan tanda tangan. Suite fixture keseluruhan masih memiliki kegagalan pada formulir lain dan satu tabel fixture yang belum disertakan.

## Pengkajian Awal Keperawatan IGD — 10 Desember 2026

Form `penilaian_awal_keperawatan_igd` memakai FormKlinis untuk satu catatan per kunjungan, pemilik petugas, izin `penilaian_awal_keperawatan_igd`, dan 66 isian yang tersimpan oleh `RMPenilaianAwalKeperawatanIGD.java`. Daftar masalah dan rencana ditulis ke `penilaian_awal_keperawatan_igd_masalah` dan `penilaian_awal_keperawatan_ralan_rencana_igd` dalam transaksi yang sama dengan catatan utama; rencana mengikuti masalah terpilih.

Kolom tambahan FHIR pada tabel utama dibiarkan mengikuti default skema, seperti isi kosong yang dikirim Java. Relasi masalah mengisi `id_condition_masalah` dan rencana mengisi `id_careplan_rencana` dengan `-`, sesuai literal SQL Java. Mesin `RincianKlinis` kini mendukung nilai tetap untuk kolom tambahan. Isian wajib, pilihan enum, batas teks, kepemilikan petugas, batas 48 jam, waktu registrasi, dan kunci tanggal mengikuti Java.

Build Debug lulus dengan tujuh peringatan di berkas lain. Ke-66 kolom isian cocok dengan urutan simpan Java. Peta statis ditambah spesifikasi sementara untuk relasi anak. Fixture MariaDB, PDF khusus Jasper, dan klik UI belum diuji.

## Pengkajian Awal Keperawatan Gigi — 10 Desember 2026

Form `penilaian_awal_keperawatan_gigi` memakai FormKlinis untuk satu catatan per kunjungan, pemilik petugas, hak `penilaian_awal_keperawatan_gigi`, dan 57 kolom sesuai urutan simpan `RMPenilaianAwalKeperawatanGigi.java`. Dua daftar anak menyimpan masalah (`penilaian_awal_keperawatan_gigi_masalah`) dan rencana (`penilaian_awal_keperawatan_ralan_rencana_gigi`) dalam transaksi yang sama dengan formulir. Rencana keperawatan disaring menurut masalah yang dipilih; relasi dan master memakai FK yang sesuai pada skema.

Enum, panjang kolom, label, Keluhan Utama dan Petugas wajib, serta batas ubah/hapus 48 jam, pemeriksaan waktu registrasi, dan kunci tanggal mengikuti handler Java. BMI dihitung dari BB dan TB, dibulatkan satu desimal; hasil risiko jatuh tetap dipilih manual. Form tersedia lewat katalog Formulir Rekam Medis dan memakai PDF umum FormKlinis, bukan Jasper khusus gigi.

Build Debug lulus dengan tujuh peringatan di berkas lain. Regenerasi peta fungsi menjalankan satu tes layar headless dan lulus. Fixture MariaDB, CRUD terisolasi, PDF dan klik UI belum diuji. Peta statis belum mengenali konfigurasi tabel anak generik `Rincian`, sehingga dua tabel anak masih ditandai belum disentuh.

## Pengkajian Level Kecemasan Rawat Inap Anak — 9 Desember 2026

Formulir `penilaian_level_kecemasan_ranap_anak` kini memakai FormKlinis untuk mencatat 84 gejala bernilai 0–4, total skor, dan keterangan. Definisi kolom, urutan simpan, bagian formulir, serta batas kategori mengikuti `RMPenilaianLevelKecemasanRanapAnak.java`; pemiliknya petugas dengan izin `penilaian_level_kecemasan_ranap_anak`. Seperti handler Java, ubah/hapus mengikuti kepemilikan petugas dan tidak menambahkan batas 48 jam, pemeriksaan waktu registrasi, atau kunci tanggal mundur.

Kategori skor mengikuti Java: <14 tidak mengalami kecemasan; 14–20 ringan; 21–27 sedang; 28–41 berat; >41 sangat berat. Formulir tersedia lewat tile Menu M dan katalog Formulir Rekam Medis/konteks pasien. Cetak memakai PDF umum FormKlinis. Build Debug lulus; masih ada 9 peringatan kompilasi di berkas lain. Fixture MariaDB, PDF, dan klik UI belum diverifikasi.

## Penilaian Awal Medis Ralan Fisik & Rehabilitasi - 9 Desember 2026

FormKlinis membuka tambah, ubah, hapus dan cetak PDF dari Menu M, sidebar Rawat Jalan dan Formulir Rekam Medis pada kunjungan terpilih. Satu nomor rawat memiliki satu penilaian. Keluhan utama dan dua riwayat penyakit wajib, serta lima tanggal terapi diisi sesuai kolom wajib pada skema. Dokter pemilik dan Admin Utama boleh mengubah atau menghapus. Formulir ini mengikuti handler Java yang tidak menambahkan batas 48 jam atau pembatasan waktu berdasarkan registrasi.

Pilihan kesadaran mengikuti enum basis data `Compos Mentis`, `Apatis`, `Delirum`. Pilihan Java `Somnolen`, `Sopor`, dan `Koma` tidak tersedia pada enum skema dan berisiko ditolak atau disimpan sebagai nilai kosong. Temuan fisik dimulai dari pilihan Tidak Diperiksa seperti di Java. Cetak memakai PDF umum Gramedika. Transaksi MariaDB dan PDF belum diuji.

## Dokumentasi Tindakan ESWL - 9 Desember 2026

Formulir tambah, ubah, hapus dan PDF tersedia di Menu M, sidebar klinis Rawat Jalan dan konteks kunjungan. Catatan memakai kunci nomor rawat dan waktu mulai, sehingga satu kunjungan bisa memiliki beberapa catatan. Pilihan dokter, asisten/perawat, diagnosis, tindakan dan uraian wajib seperti pada `RMHasilTindakanESWL.java`. Isian lain mencakup obat dan parameter tindakan.

Dokter pemilik dapat mengubah atau menghapus catatan dalam 48 jam sejak waktu selesai. Waktu mulai untuk akun biasa diperiksa terhadap waktu registrasi. Admin Utama dapat memilih dokter dan mengoreksi catatan lama. PDF memakai templat umum Gramedika dan QR pemilik catatan. Transaksi MariaDB dan keluaran PDF belum diverifikasi.

## Catatan Persalinan - 9 Desember 2026

Menu M, sidebar Rawat Jalan, serta Catatan & Monitoring dari konteks Registrasi, IGD dan Rawat Inap membuka Catatan Persalinan untuk kunjungan terpilih. FormKlinis menyimpan satu catatan per nomor rawat, dengan waktu mulai dan selesai, dokter penanggung jawab, bidan, waktu tiap kala, data bayi dan plasenta, perdarahan, kondisi ibu, dan pengobatan. Pilihan dan batas isian mengikuti skema serta form Java.

Akun biasa memakai kode petugasnya sendiri. Untuk ubah/hapus, bidan pemilik dibatasi 48 jam sejak catatan mulai. Waktu mulai catatan akun biasa harus lolos pemeriksaan terhadap waktu registrasi. Admin Utama dapat memilih bidan dan mengoreksi catatan lama. PDF memakai templat umum Gramedika, dengan kode dokter pada isian dan QR petugas pemilik.

Build Debug, pemeriksaan skema dan izin tile, serta konstruksi layar Avalonia headless lulus. Transaksi dan PDF Catatan Persalinan belum diuji pada fixture MariaDB.

## Time-Out Sebelum Insisi dan Sign-Out Sebelum Menutup Luka - 9 Desember 2026

Kedua formulir tersedia dari daftar Menu M, sidebar klinis Rawat Jalan, serta submenu **Data Rekam Medis → RM Operasi** di Registrasi, IGD dan konteks kunjungan Rawat Inap. Formulir memakai kolom, panjang isian, pilihan enum dan kunci `no_rawat + tanggal` dari skema Khanza. SN/CN, tindakan dan dua dokter wajib seperti di Java. FormKlinis juga meminta perawat OK dari master petugas agar catatan memiliki pemilik.

- **Time-Out** mencatat verifikasi verbal, penandaan area, penayangan pemeriksaan, antibiotik, antisipasi perdarahan, sterilisasi dan verifikasi preoperatif. Admin Utama, perawat OK dan dokter anestesi yang tercatat dapat mengubah atau menghapus.
- **Sign-Out** mencatat konfirmasi tindakan, kasa, instrumen, alat tajam, spesimen, peninjauan tim dan perhatian fase pemulihan. Dokter bedah yang tercatat juga bisa mengubah atau menghapus.

Kedua formulir punya izin masing-masing dan mengikuti handler Java yang tidak menerapkan batas 48 jam, batas waktu registrasi, atau penguncian tanggal mundur. Ubah dan hapus memeriksa pemilik dan versi baris yang masih tersimpan. Cetakan per catatan memakai PDF generik Gramedika dengan identitas QR untuk perawat OK dan dokter anestesi, ditambah dokter bedah pada Sign-Out. Format dan cetakan daftar Jasper belum dipadankan.

Build Debug dan pemeriksaan DDL, daftar, serta izin tile lulus. MariaDB fixture melaporkan siap, tetapi pemeriksaan koneksi loopback gagal di lingkungan pengujian. Uji simpan, ubah, hapus, PDF dan klik UI belum terverifikasi.

## Pengkajian Pre Anestesi - 8 Desember 2026

`btnPenilaianPreAnastesi` kini memakai FormKlinis untuk seluruh kolom tabel `penilaian_pre_anestesi`. Diagnosis dan rencana tindakan wajib diisi; pemilik adalah dokter, sesuai izin `penilaian_pre_anestesi`. Pilihan kebiasaan, ASA, dan rencana anestesi memakai nilai enum yang tercantum di skema Khanza. Tanggal operasi dan waktu mulai puasa menggunakan editor tanggal-jam; tanggal operasi juga tidak boleh mendahului registrasi dan ikut diperiksa pada batas ubah/hapus 48 jam.

Form tersedia melalui Menu M, katalog Formulir Rekam Medis, dan menu klinis Rawat Jalan. Layar memakai FormKlinis generik dan PDF bersama, bukan laporan Jasper khusus. Implementasi belum dibangun atau diuji fixture/klik pada sesi ini; penggunaan berdampingan dengan Khanza Java juga belum diperiksa.

## Skor Bromage Pasca Anestesi — 7 Desember 2026

Tile `btnSkorBromagePascaAnestesi` memakai FormKlinis pada tabel `skor_bromage_pasca_anestesi`, satu skor per kunjungan dan waktu. Pilihan tunggal untuk gerakan tungkai memetakan nilai 0–3 berdasarkan urutan Java; nilai awal adalah pilihan terakhir (3), juga mengikuti `emptTeks()` Java. Keterangan hasil menyebut pasien dapat dipindahkan dari ruang pemulihan bila nilai <= 2. Keputusan keluar dan instruksi tetap teks bebas. Petugas login menjadi pemilik (`nip`); dokter dipilih dari master dokter. Menu klik kanan pada daftar Rawat Inap juga menyediakan pintasan RM Operasi khusus Bromage dengan pemeriksaan izin form.

Laporan Menu M menyediakan seluruh isian dan aksi Isi/Ubah. Form juga tersedia di katalog kelompok Operasi & Anestesi dan submenu RM Operasi dari konteks pasien Registrasi. Izin, pemilik, batas 48 jam, waktu minimal registrasi, dan kunci tanggal mengikuti Java melalui FormKlinis. Build, fixture lengkap (termasuk CRUD, query laporan dan PDF sintetis), serta buka/klik headless untuk kelima formulir pasca-anestesi lulus pada sesi 91. Penggunaan berdampingan dengan Java belum diverifikasi. Aksi khusus Rawat Inap belum mendapat rute tersendiri.

## Skor Steward Pasca Anestesi — 7 Desember 2026

Tile `btnSkorStewardPascaAnestesi` memakai FormKlinis pada tabel `skor_steward_pasca_anestesi`, satu skor per kunjungan dan waktu. Tiga kriteria kesadaran, respirasi, dan aktivitas motorik memakai tiga pilihan Java; tiap nilai 0–2 dan total dihitung otomatis. Keterangan keputusan menampilkan aturan Java: skor minimal 5 berarti pasien bisa dipindahkan ke ruang perawatan. Keputusan keluar dan instruksi berupa teks bebas. Petugas login menjadi pemilik (`nip`); dokter dipilih terpisah dari master dokter.

Laporan Menu M menyediakan seluruh isian dan aksi Isi/Ubah. Katalog Formulir Rekam Medis menempatkannya di kelompok Operasi & Anestesi; submenu RM Operasi pada konteks pasien Registrasi juga menyediakan rute. Hak akses, pemilik, batas 48 jam, waktu minimal registrasi, dan kunci tanggal mengikuti handler Java melalui FormKlinis. PDF generik menggantikan cetak Java. Build, fixture lengkap (simpan/ubah/hapus, laporan dan PDF sintetis), serta buka/klik headless untuk kelima formulir pasca-anestesi lulus pada sesi 91. Penggunaan berdampingan dengan Java belum diverifikasi.

## Skor Aldrette Pasca Anestesi — 7 Desember 2026

Tile `btnSkorAldrettePascaAnestesi` memakai FormKlinis pada tabel `skor_aldrette_pasca_anestesi`, satu skor per kunjungan dan waktu. Lima kriteria aktivitas, respirasi, tekanan darah, kesadaran, dan warna kulit mengikuti tiga pilihan Java; setiap skor 0–2 dan total dihitung otomatis. Keterangan keputusan menampilkan aturan Java: pasien dapat dipindahkan bila total minimal 8. Keputusan keluar dan instruksi tetap menjadi catatan teks, sebagaimana Java. Petugas login adalah pemilik (`nip`); dokter dipilih terpisah dari master dokter.

Menu M menyediakan laporan seluruh isian dan aksi Isi/Ubah. Formulir juga tersedia di katalog dalam kelompok Operasi & Anestesi dan submenu RM Operasi pada konteks pasien Registrasi. Batas 48 jam, pemeriksaan waktu registrasi, kunci tanggal mundur, dan izin mengikuti aturan FormKlinis/Java. PDF generik menggantikan laporan Java. Build, fixture lengkap (simpan/ubah/hapus, laporan dan PDF sintetis), serta buka/klik headless untuk kelima formulir pasca-anestesi lulus pada sesi 91. Penggunaan berdampingan dengan Java belum diverifikasi.

## Check List Kesiapan Anestesi — 7 Desember 2026

Tile `btnChecklistKesiapanAnestesi` memakai FormKlinis pada tabel `checklist_kesiapan_anestesi`, satu checklist per kunjungan per waktu. Form mencakup tindakan dan teknik anestesi, dokter anestesi, 38 pilihan Ya/Tidak dengan nilai awal Tidak, dan keterangan lainnya. Label mengikuti enam kelompok Java: listrik, gas medis, mesin anestesi, manajemen jalan napas, lain-lain, serta obat-obat. Dokter dipilih dari tabel `dokter`; akun petugas yang login menjadi asisten dan pemilik pada kolom `nip`.

Simpan mewajibkan kunjungan, dokter, petugas, tindakan, teknik, dan pilihan checklist. Batas ubah/hapus 48 jam, kepemilikan petugas, waktu minimal registrasi, Admin Utama, dan penguncian tanggal `TANGGALMUNDUR` mengikuti handler Java. Menu M menampilkan seluruh isian dan aksi Isi/Ubah. Katalog Formulir Rekam Medis menyediakan form ini pada konteks pasien. Cetak memakai PDF generik sebagai pengganti HTML/Jasper Java. Tabel masuk fixture sintetis. Build bersih; fixture lengkap (simpan/ubah/hapus, laporan dan PDF sintetis) serta buka/klik headless lulus untuk kelima formulir pasca-anestesi pada sesi 91. Penggunaan berdampingan dengan Java belum diverifikasi.

## Catatan Anestesi-Sedasi - 8 Desember 2026

Tile `btnCatatanAnastesiSedasi` sekarang memakai FormKlinis pada tabel `catatan_anestesi_sedasi`. Semua kolom klinis tersedia: tim operasi, diagnosis dan tindakan, pemeriksaan pre-induksi, pilihan alat dan monitoring, status ASA/alergi, perencanaan anestesi, serta keputusan lanjut atau batal. Dokter anestesi menjadi pemilik catatan; dokter bedah dan dua petugas dipilih dari master dan wajib diisi bersama tiga kolom diagnosis/tindakan wajib pada handler simpan Java. Nilai enum mengikuti DDL dan Java. Daftar Menu M, formulir per kunjungan, ubah/hapus, dan PDF generik memakai alur bersama.

Waktu minimal registrasi, kunci tanggal mundur, izin, pemilik dokter anestesi, dan batas ubah/hapus 48 jam mengikuti handler Java. Tanggal catatan dan identitas tim disimpan mengikuti kunci tabel. Menu M, katalog formulir, dan submenu RM Operasi pada konteks pasien kini membuka form. Perbedaan: PDF generik menggantikan HTML/Jasper Java; cetak daftar khusus belum disamakan. Build, fixture, klik UI, dan pemakaian berdampingan dengan Khanza belum dijalankan.

## Sign-In Sebelum Anestesi - 8 Desember 2026

Tile `btnSignInSebelumAnestesi` memakai FormKlinis pada tabel `signin_sebelum_anestesi`. Form mencakup SN/CN, tindakan, dokter bedah/anestesi, konfirmasi identitas, area operasi, alergi, risiko aspirasi/perdarahan, jalur IV dan kesiapan alat/obat. Enum dan batas teks mengikuti DDL/handler Java. Pemilik utama memakai `nip_perawat_ok`; pemilik kedua `kd_dokter_anestesi`, sehingga kedua petugas tersimpan dapat mengubah dan menghapus. FormKlinis kini dapat mencari nama master dan QR pemilik kedua dengan tipe berbeda.

Java tidak menerapkan batas 48 jam, batas waktu registrasi, atau kunci tanggal mundur pada handler ini; pengaturan itu dinonaktifkan. Java hanya mensyaratkan SN/CN, tindakan, dan dokter bedah/anestesi. Gramedika juga meminta pemilik utama Petugas OK dipilih karena mesin form mensyaratkan pemilik catatan; ini menjaga identitas FK dan izin pemilik, tetapi lebih ketat dari jalur simpan Java yang membolehkan NIP Petugas OK kosong. Menu M, menu klinis Rawat Jalan, submenu RM Operasi Registrasi dan konteks Rawat Inap membuka formulir. PDF generik menggantikan HTML/Jasper; build, fixture, klik UI, dan penggunaan berdampingan dengan Java belum diuji.

## Hemodialisa — 7 Desember 2026

Tile `btnHemodialisa` memakai FormKlinis untuk tabel `hemodialisa`, satu sesi per kunjungan dan waktu. Lima belas isian mengikuti pemeriksaan simpan/ubah Java: durasi, akses, dialist, transfusi, penarikan cairan, QB/QD, enam hasil laboratorium, catatan lain, serta diagnosis ICD-10. Diagnosis dipilih dari master `penyakit`. Dokter (`kd_dokter`) menjadi pemilik catatan.

Batas ubah/hapus 48 jam, pemeriksaan waktu registrasi, dan penguncian tanggal `TANGGALMUNDUR` mengikuti Java; selain Admin Utama, hanya dokter pemilik yang dapat mengubah atau menghapus. Menu M menyediakan laporan seluruh isian dan aksi Isi/Ubah; katalog formulir pada menu pasien dan Rawat Inap juga memuat form ini. PDF generik menggantikan Jasper. Build bersih; fixture lengkap (simpan/ubah/hapus, laporan dan PDF sintetis) serta buka/klik headless lulus untuk kelima formulir pasca-anestesi pada sesi 91. Penggunaan berdampingan dengan Java belum diverifikasi.

## Asuhan Gizi — 7 Desember 2026

Tile `btnAsuhanGizi` kini memakai FormKlinis pada tabel `asuhan_gizi`, satu catatan per kunjungan per tanggal. Form mencakup seluruh 25 kolom isian; BB, TB, IMT, ukuran antropometri, persentase, pemeriksaan biokimia dan fisik/klinis, tujuh alergi makanan, pola makan, riwayat personal, diagnosis, intervensi, dan monitoring. Semua kolom wajib mengikuti pemeriksaan simpan dan ubah Java kecuali tujuh pilihan alergi. Petugas (`nip`) menjadi pemilik catatan. IMT dihitung mengikuti rumus Java; BB/U dan TB/U dihitung untuk umur dalam bulan dan tetap bisa diisi manual untuk satuan umur lain.

Handler Java tidak menerapkan batas 48 jam atau waktu minimal registrasi. Pengaturan `TANGGALMUNDUR` mengunci tanggal sesuai Java. Menu M menyediakan laporan terfilter dan aksi Isi/Ubah; Rawat Jalan, Rawat Inap, Registrasi, dan menu pasien membuka formulir melalui katalog umum. PDF generik menggantikan Jasper. Tabel masuk fixture sintetis. Build Debug lulus dengan 0 error dan 2 warning lama (CS8601, EF1002); tes/fixture, klik UI, simpan sintetis, PDF, dan penggunaan bersama Java belum diverifikasi.

## Pengkajian Tambahan Risiko Melarikan Diri dan Perilaku Kekerasan — 7 Desember 2026

Tile `btnPenilaianTambahanMelarikanDiri` dan `btnPenilaianTambahanPerilakuKekerasan` memakai FormKlinis pada tabel masing-masing, satu catatan per kunjungan. Keduanya memuat seluruh faktor statik/dinamis, skor tiap faktor, jumlah per kelompok, faktor pencegahan, skor total dan level. Pilihan mengikuti Java (`Tidak`, `Ya`, `Tidak Tahu`); setiap jawaban Ya bernilai 1 untuk faktor statik dan 2 untuk dinamis, lainnya 0. Level mengikuti ambang database/Java: Rendah (<7), Sedang (7–14), Tinggi (>14). Teks faktor pencegahan tidak mengubah skor.

Izin dan pemilik petugas mengikuti Java. Kedua handler tidak menerapkan batas 48 jam, pemeriksaan waktu registrasi atau kunci tanggal mundur. Menu M menyediakan laporan dan aksi Isi/Ubah; Rawat Jalan memakai pencari formulir, Registrasi menyediakan pintasan Pengkajian Lain-lain, dan Rawat Inap/menu pasien menyediakan katalog. PDF generik menggantikan cetak HTML Java. Kedua tabel masuk fixture sintetis. Build UI lulus dengan 0 error dan 6 warning lama; tes/fixture, klik UI, simpan sintetis, PDF dan penggunaan bersama Java belum diverifikasi.

## Pengkajian Tambahan Risiko Bunuh Diri — 7 Desember 2026

Tile `btnPenilaianTambahanBunuhDiri` memakai FormKlinis untuk satu catatan per kunjungan di `penilaian_tambahan_bunuh_diri`. Semua 7 faktor statik dan 7 faktor dinamis memakai pilihan Java `Tidak`, `Ya`, `Tidak Tahu`; jawaban Ya menghasilkan skor 1 pada faktor statik dan 2 pada faktor dinamis, sedangkan pilihan lain bernilai 0. Jumlah per kelompok dan total dihitung otomatis. Level juga disalin dari Java: Rendah (<7), Sedang (7–14), Tinggi (>14). Faktor pencegahan tetap merupakan isian teks bebas; sistem tidak menambah pengaruh skor.

Petugas pemilik dan izin `penilaian_tambahan_bunuh_diri` mengikuti Java. Java tidak menerapkan batas 48 jam, cek waktu registrasi atau kunci tanggal mundur. Menu M menyediakan laporan penuh dan aksi Isi/Ubah; Rawat Jalan memakai pencari formulir, Registrasi memiliki pintasan di Pengkajian Lain-lain, dan Rawat Inap/menu pasien memiliki katalog. PDF generik menggantikan cetak HTML Java. Tabel masuk fixture sintetis. Build UI lulus dengan 0 error dan 6 warning lama; tes/fixture, klik UI, simpan sintetis, cetak dan penggunaan bersama Java belum diverifikasi.

## Awal Fisioterapi — 7 Desember 2026

Tile `btnFisioterapi` memakai FormKlinis untuk satu catatan per kunjungan di `penilaian_fisioterapi`. Form mencakup seluruh 40 kolom klinis, pilihan dan batas panjang DDL. Petugas pegawai (`nip`) menjadi pemilik. `Keluhan Utama` dan `Riwayat Penyakit Sekarang` wajib saat membuat catatan; saat ubah, Tekanan Darah, HR, RR, Suhu, Nyeri Tekan, Nyeri Gerak dan Nyeri Diam juga wajib seperti handler Java. Definisi `WajibUbah` ditambahkan agar mesin dapat membedakan kewajiban tambah dan ubah.

Menu M menyediakan laporan terfilter dan aksi Isi/Ubah; menu klinis Rawat Jalan memakai tile `btnFisioterapi`, sementara Rawat Inap dan menu pasien menyediakan katalog umum. Java tidak menerapkan batas 48 jam, cek waktu registrasi atau kunci tanggal mundur; FormKlinis mengikuti itu. PDF generik menggantikan cetak HTML Java. Tabel didaftarkan di fixture sintetis. Build UI lulus dengan 0 error dan 6 warning lama; tes/fixture, klik UI, penyimpanan sintetis, PDF dan penggunaan bersama Java belum diverifikasi.

## Check List Pemberian Fibrinolitik — 7 Desember 2026

Tile `btnChecklistPemberianFibrinolitik` sekarang memakai FormKlinis untuk satu checklist per kunjungan di `checklist_pemberian_fibrinolitik`. Semua 15 pilihan Ya/Tidak, keterangan, kesimpulan, EKG pre/post Streptase, dan Troponin masuk form. Pemilik catatan adalah petugas (`nip`). Kesimpulan diusulkan otomatis mengikuti handler Java: aman hanya jika seluruh kontraindikasi dan risiko tinggi bernilai Tidak; kolom kesimpulan tetap dapat diedit, sama seperti layar Java.

Menu M menyediakan laporan rentang tanggal dan pencarian dengan aksi Isi/Ubah Formulir. Rute juga tersedia melalui pencari Formulir Rekam Medis pada Rawat Jalan, Rawat Inap, Registrasi, dan menu konteks pasien. Aturan batas 48 jam, waktu registrasi dan tanggal mundur mengikuti Java. Form generik dan PDF per catatan menggantikan keluaran HTML Java. Panjang `kesimpulan` mengikuti DDL varchar(150), sedangkan Java membatasi kotak teks 300 karakter; batas penyimpanan database menjadi batas aplikasi. Tabel masuk fixture sintetis. Build UI lulus dengan 0 error dan 6 warning yang sudah ada; tes dan fixture tidak dijalankan. Klik UI, simpan sintetis, PDF, dan pemakaian bersama Java belum diverifikasi.

## Penilaian GRACE Score — 7 Desember 2026

Tile `btnPenilaianGRACEScore` sekarang memakai FormKlinis untuk menyimpan satu catatan per kunjungan ke `penilaian_grace_scor`. Delapan komponen skor dan kategori Low/Intermediate/High Risk dihitung dengan ambang serta angka poin dari `RMPenilaianGRACE.java`. Umur baru mengikuti umur kunjungan bila belum tersimpan; nilai pada catatan lama dipertahankan. Field Heart Rate, SBP, dan Creatinine wajib; angka diperiksa terhadap batas kolom database.

Menu M menampilkan laporan berdasarkan rentang tanggal dan kata kunci, dengan aksi Isi/Ubah Formulir untuk kunjungan terpilih. Form generik dan PDF per catatan menggantikan daftar serta formulir HTML Java. Izin dokter, kepemilikan catatan, batas 48 jam, pemeriksaan waktu registrasi dan kunci tanggal mundur mengikuti handler Java. Fixture mendaftarkan tabel untuk skema sintetis. Build UI lulus dengan 0 error dan 2 warning lama (CS8601 dan EF1002). Tes fitur dan fixture tidak dijalankan; klik UI, PDF, fixture database, dan penggunaan bersama Java belum diverifikasi.

## Penilaian BISHOP Score — 7 Desember 2026

Tile `btnPenilaianBISHOPScore` kini memakai FormKlinis untuk satu catatan per kunjungan. Lima pilihan serviks menghasilkan skor 0–3 sesuai urutan pilihan Java; total 0–15 dikategorikan `Belum Matang` (<6), `Menengah` (6–7), atau `Matang` (≥8). Laporan Menu M menyediakan filter tanggal/pencarian serta aksi Isi/Ubah Formulir. Formulir juga masuk ke katalog rekam medis Rawat Jalan, Rawat Inap, Registrasi, dan menu pasien. Hak dokter pemilik, batas 48 jam, pemeriksaan waktu registrasi, dan kunci tanggal mundur memakai aturan FormKlinis yang sama dengan handler Java.

Form generik dan PDF per catatan menggantikan formulir serta keluaran HTML/WPS/CSV Java. Tabel ditambahkan ke fixture sintetis. Build UI lulus dengan 0 error dan 6 warning yang sudah ada (CS8601, EF1002, dan empat AVLN3001). Tes fitur dan fixture tidak dijalankan; klik UI, simpan/ubah/hapus sintetis, PDF, dan penggunaan bersama Java belum diverifikasi.

## Pengkajian Korban Kekerasan — 7 Desember 2026

Tile `btnPenilaianKorbanKekerasan` memakai FormKlinis untuk satu catatan per kunjungan di `penilaian_korban_kekerasan`. Form memuat riwayat, kondisi sosial, keterangan kejadian, kebutuhan pendampingan dan temuan pemeriksaan fisik. Pegawai pemeriksa menjadi pemilik pada kolom `nip` (FK ke `pegawai.nik`). Hak ubah/hapus mengikuti pemilik atau Admin Utama. Handler Java tidak memeriksa batas 48 jam, waktu registrasi atau kunci tanggal mundur; ketiganya dimatikan.

Menu M menyediakan laporan terfilter dan aksi isi/ubah; Registrasi menampilkan formulir pada submenu Pengkajian Lain-lain dan katalog Rawat Inap menyediakannya untuk kunjungan terpilih. Form generik dan PDF per catatan menggantikan keluaran HTML/WPS/CSV Java. Pemeriksaan lama kekerasan membatasi input pada rentang kolom `tinyint` bertanda; Java membatasi panjang dua karakter dan menyerahkan konversi pada MySQL. Build UI lulus dengan 0 error dan 6 warning lama. Tes dan fixture tidak dijalankan; klik UI, simpan/ubah/hapus sintetis, PDF dan penggunaan bersama Java belum diverifikasi.

## Mesin formulir

Satu definisi per formulir di `Data/RekamMedis/FormKlinis.cs`; aturan di `FormKlinisService`, layar di `UI/Modules/RekamMedis/FormKlinisView.cs`, cetak di `FormKlinisReport.cs`.

| Formulir | Sumber Java | Pemilik | Batas ubah/hapus 2 x 24 jam | Waktu minimal registrasi |
|---|---|---|---|---|
| Catatan Keperawatan Rawat Jalan | `RMDataCatatanKeperawatanRalan.java` | petugas | ya | ya |
| Catatan Observasi IGD | `RMDataCatatanObservasiIGD.java` | petugas | ya | ya |
| Skrining Gizi Lanjut | `RMDataSkriningGiziLanjut.java` | petugas | ya | ya |
| Penilaian Lanjutan Risiko Jatuh Dewasa | `RMPenilaianLanjutanRisikoJatuhDewasa.java` | petugas | tidak | tidak |
| Penilaian Awal Medis Rawat Jalan | `RMPenilaianAwalMedisRalanDewasa.java` | dokter | ya | ya |
| Check List Kriteria Masuk dan Keluar HCU, ICU, NICU, PICU, Isolasi (10 formulir) | `RMChecklistKriteria*.java` | pegawai | ya | ya |

Definisi sepuluh check list ada di `Data/RekamMedis/FormKriteriaRuang.cs`; label, urutan, pilihan dan isian awal disalin dari layar Java, termasuk salah ketiknya (misalnya "SBP > 08 mmHg" pada Keluar ICU). Isian awal check list Keluar HCU, Keluar ICU dan Keluar Isolasi adalah "Ya", sama seperti Java; konfirmasi ke pengguna klinis belum dilakukan. Keluar Isolasi tidak menawarkan "Tidak Berlaku" walau kolomnya menerima.

Aturan bersama:

- Hak menu formulir diperlukan untuk melihat, menyimpan, mengubah, menghapus dan mencetak.
- Selain Admin Utama, pemilik catatan adalah akun yang login dan harus terdaftar sebagai petugas atau dokter. Hanya pemilik yang boleh mengubah atau menghapus. Batas waktu dan waktu registrasi tidak berlaku bagi Admin Utama.
- Ubah dan hapus mengunci baris dan ditolak bila catatan berubah sejak dimuat.
- Skor gizi dan skala Morse dihitung ulang di layanan saat disimpan.

Klik kanan pasien mengelompokkan formulir: Pengkajian & Catatan, Observasi & Pemantauan, Kriteria Ruang Rawat, Peringatan Dini (EWS), Skrining, serta Risiko Jatuh, Dekubitus & Fungsional.

Dibuka dari:

- Tile Menu M, tombol **Isi / Ubah Formulir** pada daftar.
- Klik kanan pasien → Data Rekam Medis → Formulir Rekam Medis.
- Layar Rawat Inap, tombol **Formulir Rekam Medis** untuk pasien terpilih.
- Menu klinis Rawat Jalan: tombol Khanza yang formulirnya sudah ada, ditambah **Cari Formulir Rekam Medis…** di paling atas untuk semua formulir.

Kedua tombol baru membuka pencarian (`UI/Modules/RekamMedis/PilihFormulir.cs`) yang hanya memuat formulir yang boleh diakses akun. Tombol menu klinis memakai hak formulirnya; pada Khanza tombol Observasi CHBP tampil memakai hak observasi post partum, di sini memakai `catatan_observasi_chbp`.

## Lembar observasi dan pemantauan (28 November 2026)

Definisi di `Data/RekamMedis/FormObservasi.cs`. Semuanya satu baris per waktu, batas ubah/hapus 2 x 24 jam, waktu minimal registrasi, dan ikut kunci tanggal mundur. Pemilik petugas, kecuali Monitoring TOLAC (pegawai, kolom `nip`).

| Formulir | Sumber Java |
|---|---|
| Observasi Rawat Inap, Kebidanan, Post Partum/Post SC, Rawat Bayi, CHBP | `RMDataCatatanObservasiRanap*.java`, `...Bayi`, `...CHBP` |
| Observasi Induksi Persalinan, Ruang Operasi, Restrain Nonfarmakologi, Ventilator | `RMDataCatatanObservasi*.java` |
| Observasi Hemodialisa, Cairan Hemodialisa | `RMDataCatatanObservasiHemodialisa.java`, `RMDataCatatanCairanHemodialisa.java` |
| Keseimbangan Cairan, Cek GDS | `RMDataCatatanKeseimbanganCairan.java`, `RMDataCatatanCekGDS.java` |
| Follow Up DBD, Reaksi Tranfusi, Selama TOLAC | `RMDataFollowUpDBD.java`, `RMDataMonitoringReaksiTranfusi.java`, `RMDataMonitoringTOLAC.java` |
| Intervensi Nyeri Farmakologi dan Non Farmakologi | `RMDataIntervensiNyeri*.java` |
| Monitoring & Evaluasi Asuhan Gizi | `RMDataMonitoringAsuhanGizi.java` |

Perbedaan khusus kelompok ini:

- Keseimbangan cairan selalu dihitung (input dikurangi output) dan tidak bisa diketik. Kolom `keseimbangan` hanya 4 karakter, jadi hasil seperti `-1250` atau `262.5` ditolak dengan pesan; di layar Java hasil yang terlalu panjang tidak masuk ke kotaknya.
- Cetak satu catatan per halaman; Khanza mencetak tabel banyak catatan. Formulir kosong Khanza (cetak untuk diisi tangan) dan grafik tidak ada.
- Tombol menu klinis dan layar Rawat Inap ditambahkan sesudah kelompok ini ditulis; lihat daftar "Dibuka dari" di atas.

## Skrining dan penilaian risiko (28 November 2026)

Empat puluh dua formulir di `Data/RekamMedis/FormSkrining.cs`: 7 penilaian risiko dan fungsional, serta 35 skrining. Klik kanan pasien mengelompokkannya ke **Skrining** dan **Risiko Jatuh, Dekubitus & Fungsional**.

Aturan waktu mengikuti handler tiap jendela:

- Satu per kunjungan: skrining dengan kunci `no_rawat`. Hampir semuanya memakai batas 2 x 24 jam, waktu minimal registrasi dan kunci tanggal mundur; skrining nutrisi anak, dewasa dan lansia tidak memakai ketiganya.
- Banyak catatan per kunjungan (penilaian lanjutan, dekubitus, neonatus, gizi kehamilan, MPP): sebagian besar tanpa batas waktu. Skrining MPP satu catatan per tanggal, tanpa jam.

Pilihan, isian awal, nilai tiap pilihan, ambang kesimpulan dan batas panjang diambil dari layar Java. Pada 33 formulir yang punya hitungan, 600 isian acak per formulir dibandingkan dengan method Java yang diterjemahkan ke JavaScript (170.913 nilai, tanpa selisih di luar perbedaan di bawah). Alat pembandingnya sementara dan tidak disimpan. Label disalin dari layar Java; yang terpotong dua baris atau tanpa konteks ditulis ulang.

Isian "usulan" (misalnya kesimpulan CURB-65, SRQ, ACRS, AMT, ESAT, TBC, TOLAC, hasil gigi dan mulut, tindak lanjut thalassemia) terisi otomatis tetapi bisa diganti; saran baru hanya diterapkan bila isian sumbernya berubah.

| Formulir | Sumber Java |
|---|---|
| Penilaian Lanjutan Risiko Jatuh Anak | `RMPenilaianLanjutanRisikoJatuhAnak.java` |
| Penilaian Lanjutan Risiko Jatuh Geriatri | `RMPenilaianLanjutanRisikoJatuhGeriatri.java` |
| Penilaian Lanjutan Risiko Jatuh Lansia | `RMPenilaianLanjutanRisikoJatuhLansia.java` |
| Penilaian Lanjutan Risiko Jatuh Psikiatri | `RMPenilaianLanjutanRisikoJatuhPsikiatri.java` |
| Penilaian Lanjutan Skrining Fungsional | `RMPenilaianLanjutanSkriningFungsional.java` |
| Penilaian Risiko Dekubitus | `RMPenilaianRisikoDekubitus.java` |
| Penilaian Lanjutan Risiko Jatuh Neonatus | `RMPenilaianRisikoJatuhNeonatus.java` |
| Skrining Gizi Kehamilan/Obstetri/Nifas | `RMDataSkriningGiziKehamilan.java` |
| Skrining Adiksi Nikotin (Fagerstrom) | `RMSkriningAdiksiNikotin.java` |
| Skrining Anemia | `RMSkriningAnemia.java` |
| Skrining CURB-65 | `RMSkriningCURB65.java` |
| Skrining Diabetes Melitus | `RMSkriningDiabetesMelitus.java` |
| Skrining Frailty Syndrome | `RMSkriningFrailtySyndrome.java` |
| Skrining Hipertensi | `RMSkriningHipertensi.java` |
| Skrining Indra Pendengaran | `RMSkriningIndraPendengaran.java` |
| Skrining Instrumen ACRS | `RMSkriningInstrumenACRS.java` |
| Skrining Instrumen AMT | `RMSkriningInstrumenAMT.java` |
| Skrining Instrumen ESAT | `RMSkriningInstrumenESAT.java` |
| Skrining Instrumen SDQ (Usia 11-18 Tahun) | `RMSkriningInstrumenSDQ.java` |
| Skrining Kanker Kolorektal | `RMSkriningKankerKolorektal.java` |
| Skrining Kekerasan Pada Perempuan | `RMSkriningKekerasanPadaPerempuan.java` |
| Skrining Kesehatan Gigi & Mulut Balita | `RMSkriningKesehatanGigiMulutBalita.java` |
| Skrining Kesehatan Gigi & Mulut Dewasa | `RMSkriningKesehatanGigiMulutDewasa.java` |
| Skrining Kesehatan Gigi & Mulut Lansia | `RMSkriningKesehatanGigiMulutLansia.java` |
| Skrining Kesehatan Gigi & Mulut Anak Sekolah & Remaja | `RMSkriningKesehatanGigiMulutRemaja.java` |
| Skrining Kesehatan Penglihatan | `RMSkriningKesehatanPenglihatan.java` |
| Skrining Manager Pelayanan Pasien | `RMSkriningMPP.java` |
| Skrining Nutrisi Pasien Anak | `RMSkriningNutrisiAnak.java` |
| Skrining Nutrisi Pasien Dewasa | `RMSkriningNutrisiDewasa.java` |
| Skrining Nutrisi Pasien Lansia | `RMSkriningNutrisiLansia.java` |
| Skrining Obesitas | `RMSkriningObesitas.java` |
| Skrining PUMA | `RMSkriningPUMA.java` |
| Skrining Pneumonia Severity Index | `RMSkriningPneumoniaSeverityIndex.java` |
| Skrining Risiko Kanker Paru | `RMSkriningRisikoKankerParu.java` |
| Skrining Risiko Kanker Payudara | `RMSkriningRisikoKankerPayudara.java` |
| Skrining Risiko Kanker Serviks | `RMSkriningRisikoKankerServiks.java` |
| Skrining Merokok Usia Sekolah & Remaja | `RMSkriningMerokokUsiaSekolahRemaja.java` |
| Skrining Instrumen Mental Emosional Anak | `RMSkriningInstrumenMentalEmosional.java` |
| Skrining Instrumen SRQ | `RMSkriningSRQ.java` |
| Skrining TBC | `RMSkriningTBC.java` |
| Skrining TOLAC (Poli Kebidanan) | `RMSkriningTOLAC.java` |
| Skrining Thalassemia | `RMSkriningTalasemia.java` |

Perbedaan dari Khanza pada kelompok ini:

- **SDQ.** Layar Java membandingkan ambang "Ambang/Boderline" tiap subskala dan skor kesulitan dengan total 25 butir, dan satu cabang masalah perilaku menulis ke kotak emosional. Di sini tiap kesimpulan memakai nilai subskalanya sendiri, jadi hasilnya bisa berbeda dari Khanza. Pemilik menyetujui perbedaan ini (28 November): beda dari Khanza diterima bila lebih akurat dan efisien.
- **Risiko jatuh anak** total 12 ke atas: layar Java tidak menampilkan teks tingkat risiko; di sini tampil "Risiko Tinggi (>= 12)". Teks ini tidak disimpan.
- **Thalassemia.** Java mengikuti hasil lab yang terakhir diubah; di sini saran rujuk muncul bila salah satu hasil tidak normal.
- Nilai yang di Java bisa diketik (kotak skor, pilihan nilai nutrisi dewasa) di sini selalu dihitung.
- Skrining yang menghitung IMT, hipertensi dan anemia menolak simpan bila angka yang dibutuhkan kosong atau tidak masuk akal; Khanza menyimpannya.
- Mengikuti Khanza apa adanya, perlu dikonfirmasi pengguna klinis: pada TBC dengan kontak erat, satu gejala dijawab Tidak sudah menghasilkan "Kontak Erat"; ejaan "Risikio Berat" (nutrisi anak) dan "?70" (interpretasi PSI) mengikuti enum tabel; Java menulis "11,9 - 11 g/dl'" dengan tanda petik, di sini nilai enumnya.

Catatan tambahan:

- **Skrining Merokok Usia Sekolah:** form input klik kanan memuat pemilih `master_sekolah` dan menyimpan kode sekolah ke `skrining_perilaku_merokok_sekolah_remaja`. Fixture sintetis mencakup lookup, simpan, ubah dan hapus; klik manual belum dijalankan.
- **Mental Emosional:** form input memakai data dan tabel `skrining_instrumen_acrs`, sama seperti layar Java; izin menu tetap `skrining_instrumen_mental_emosional`. Fixture sintetis umum lulus; klik manual belum dijalankan.
- MPP Form B tersedia sejak 2 Desember; rincian dan batas ada di [sesi 61](../handover/61-SESSION-2026-12-02.md).

## Catatan Pengkajian Paska Operasi (2 Desember 2026)

Sembilan isian tersedia melalui mesin formulir dengan pemilik dokter dan hak `catatan_pengkajian_paska_operasi`. Fixture sintetis lulus; PDF generik belum dibandingkan dengan cetakan Java dan uji manual belum dilakukan. Lihat [sesi 63](../handover/63-SESSION-2026-12-02.md).

## Master Sekolah (2 Desember 2026)

Master Sekolah dapat dibuka dari skrining merokok usia sekolah. Pencarian, tambah, ubah, hapus sekolah yang tidak dipakai, saran kode dan pemilihan tersedia di kode. Untuk mencegah hilangnya catatan karena foreign key `ON DELETE CASCADE`, penghapusan sekolah yang dipakai ditolak; ini berbeda dari Java. Fixture sintetis lulus; uji klik manual belum dilakukan. Rincian di [sesi 60](../handover/60-SESSION-2026-12-02.md).

## Peringatan dini / EWS (28 November 2026)

Empat lembar di `Data/RekamMedis/FormEws.cs`. Satu baris per waktu, pemilik petugas, batas ubah/hapus 2 x 24 jam, waktu minimal registrasi dan ikut kunci tanggal mundur.

| Formulir | Sumber Java |
|---|---|
| Pemantauan EWS Pasien Dewasa | `RMPemantauanEWSD.java` |
| Pemantauan PEWS Pasien Anak | `RMPemantauanPEWS.java` |
| Pemantauan EWS Pasien Neonatus | `RMPemantauanEWSNeonatus.java` |
| Pemantauan MEOWS Pasien Obstetri | `RMPemantauanMEOWS.java` |

Skor, total dan kalimat tindak lanjut dibandingkan dengan method Java yang diterjemahkan ke JavaScript pada seluruh 218.344 kombinasi pilihan; isian awal dicocokkan dengan `emptTeks`. Alat pembanding sementara tidak disimpan. Total dan tindak lanjut juga ditampilkan di bawah bagian isian agar terlihat tanpa menggulung.

- **EWS Neonatus, Warna Kulit:** layar Java mewajibkan, menyimpan dan mencetak skornya (Pucat = 2), tetapi `isjml` tidak menjumlahkannya. Di sini sama; layar menampilkan peringatan bila skornya tidak nol. Pemilik meminta dijumlahkan hanya bila sesuai aturan WHO atau Kemenkes. Pencarian web 28 November tidak menemukan skor peringatan dini neonatus resmi dari WHO maupun naskah pedoman Kemenkes yang memuat tabel skornya (portal pelatihan Kemenkes hanya mencantumkan sesinya), jadi syarat itu belum terpenuhi. Bila SPO rumah sakit menjumlahkannya, hapus `diluarTotal` pada `FormEws.cs`. Selisihnya: 2 poin pada 2.160 dari 4.320 kombinasi, dan tindak lanjut naik pada 1.023.
- Kalimat tindak lanjut disalin apa adanya, termasuk salah ketik pada EWS Dewasa.
- Code Blue (Neonatus, MEOWS) dipilih petugas, tidak terisi dari skor, sama seperti Java.
- Cetak satu catatan per halaman; formulir grafik cetak Khanza (`rptFormulirPemantauan*`) tidak ada.

## Perbedaan dari Khanza

- Cetakan memakai satu susunan umum, bukan templat Jasper tiap formulir. QR bukan tanda tangan elektronik tersertifikasi.
- Pengaturan profil **Izinkan tanggal mundur** (`TANGGALMUNDUR`) berlaku pada empat formulir yang di Java juga menguncinya; Penilaian Lanjutan Risiko Jatuh Dewasa tidak ikut. Lihat [arsitektur](../handover/02-ARCHITECTURE.md#tanggal-mundur).
- Layar formulir menampilkan satu kunjungan; pencarian dan filter tanggal lintas pasien tetap di daftar Menu M.
- Isian baru memakai pilihan pertama seperti Khanza, termasuk "Normal" pada pemeriksaan fisik.
- Uraian catatan keperawatan dibatasi 1000 karakter sesuai kolom; layar Java mengizinkan 2000.

## Pengujian

`FormKlinisTests`: definisi dicocokkan dengan DDL (kolom, enum, panjang, kunci), skor, hitungan cairan, keterhubungan tile, lalu simpan/ubah/hapus/cetak semua formulir pada MariaDB sintetis (batasan relasi dilepas) termasuk hak akses, pemilik, batas waktu, duplikat dan dua perubahan bersamaan. Layar diisi dan disimpan lewat uji headless sementara. Belum diuji: klik di aplikasi asli, database RS atau salinannya, dan bersamaan dengan klien Java.

## Menambah formulir

Pencocokan struktur pada 27 November: 171 formulir `rekammedis` tampak hanya menulis satu tabel; selain 5 formulir pertama, **115** punya bentuk kunci, satu pemilik dan tipe kolom yang sudah didukung. Angka itu dari pencocokan pola dan dihitung sebelum pemilik `pegawai` didukung, jadi sepuluh check list kriteria tidak mengurangi 115. Label, isian wajib, pilihan, rumus skor dan aturan tiap formulir tetap harus dibaca dari Java sebelum ditambahkan. Yang belum didukung: pemilik ganda, kunci bentuk lain, kolom tanggal atau desimal, dan formulir yang menulis tabel tambahan.

Pada 28 November, survei ulang sebelum lembar observasi mencatat 139 jendela satu tabel yang belum ditulis, 117 di antaranya cocok menurut pola tabel; 19 sudah ditambahkan. Kelompok sisa terbesar waktu itu: skrining dan penilaian risiko, lalu penilaian awal medis per spesialis. Sesudah 40 formulir skrining dan risiko, `tools/survei-formulir.py` mencatat 79 jendela satu tabel yang belum ditulis, 57 cocok pola.

Langkah: tambah satu `FormKlinis` pada katalog, tambahkan tabelnya ke fixture, jalankan `FormKlinisTests`, lalu perbarui `status.json`.


## Penilaian awal medis spesialis (29 November 2026)

Ditambahkan 21 formulir satu baris per kunjungan ke `Data/RekamMedis/FormPenilaianAwalMedis.cs`, berisi **815 isian**. Label, pilihan, kewajiban isian dan panjang teks mengikuti formulir Java serta batas kolom pada DDL Khanza. Hak akses dokter, penyimpanan, ubah, hapus, daftar dan cetak memakai mesin `FormKlinis` yang sama.

Semua formulir hanya menerima satu catatan per kunjungan. Enam belas mengikuti batas ubah/hapus 48 jam, waktu minimal registrasi dan penguncian tanggal mundur. Lima yang tidak menerapkan aturan waktu tersebut: Rawat Jalan Orthopedi, Paru, Penyakit Dalam, Rawat Inap Dewasa dan Rawat Inap Kandungan.

| Sumber Java | Tabel Khanza |
|---|---|
| `RMPenilaianAwalMedisIGD.java` | `penilaian_medis_igd` |
| `RMPenilaianAwalMedisIGDPsikiatri.java` | `penilaian_medis_ralan_gawat_darurat_psikiatri` |
| `RMPenilaianAwalMedisRalanAnak.java` | `penilaian_medis_ralan_anak` |
| `RMPenilaianAwalMedisRalanBedah.java` | `penilaian_medis_ralan_bedah` |
| `RMPenilaianAwalMedisRalanBedahMulut.java` | `penilaian_medis_ralan_bedah_mulut` |
| `RMPenilaianAwalMedisRalanGeriatri.java` | `penilaian_medis_ralan_geriatri` |
| `RMPenilaianAwalMedisRalanJantung.java` | `penilaian_medis_ralan_jantung` |
| `RMPenilaianAwalMedisRalanKandungan.java` | `penilaian_medis_ralan_kandungan` |
| `RMPenilaianAwalMedisRalanKulitDanKelamin.java` | `penilaian_medis_ralan_kulitdankelamin` |
| `RMPenilaianAwalMedisRalanMata.java` | `penilaian_medis_ralan_mata` |
| `RMPenilaianAwalMedisRalanNeurologi.java` | `penilaian_medis_ralan_neurologi` |
| `RMPenilaianAwalMedisRalanOrthopedi.java` | `penilaian_medis_ralan_orthopedi` |
| `RMPenilaianAwalMedisRalanParu.java` | `penilaian_medis_ralan_paru` |
| `RMPenilaianAwalMedisRalanPenyakitDalam.java` | `penilaian_medis_ralan_penyakit_dalam` |
| `RMPenilaianAwalMedisRalanPsikiatrik.java` | `penilaian_medis_ralan_psikiatrik` |
| `RMPenilaianAwalMedisRalanTHT.java` | `penilaian_medis_ralan_tht` |
| `RMPenilaianAwalMedisRalanUrologi.java` | `penilaian_medis_ralan_urologi` |
| `RMPenilaianAwalMedisRanapDewasa.java` | `penilaian_medis_ranap` |
| `RMPenilaianAwalMedisRanapJantung.java` | `penilaian_medis_ranap_jantung` |
| `RMPenilaianAwalMedisRanapKandungan.java` | `penilaian_medis_ranap_kandungan` |
| `RMPenilaianAwalMedisRanapPsikiatrik.java` | `penilaian_medis_ranap_psikiatrik` |

Tiga kandidat tidak dimasukkan karena tidak cocok dengan struktur satu tabel yang didukung: `RMPenilaianAwalMedisHemodialisa` dan `RMPenilaianAwalMedisRalanRehabMedik` memakai kolom tanggal tambahan; `RMPenilaianAwalMedisRanapNeonatus` juga menulis tabel `riwayat_persalinan_pasien`.

Pilihan Kesadaran mengikuti enum DDL. Ada selisih dari layar Java pada lima tabel (Bedah, Kulit dan Kelamin, Neurologi, Orthopedi, Paru): Java menawarkan Somnolen, Sopor, Koma, sedangkan enum tabel hanya menerima Compos Mentis, Apatis, Delirum. Aplikasi membatasi pilihan ke enum DB agar penyimpanan tidak ditolak; nilai Java yang tidak tersedia tidak dipetakan ke nilai lain. Tabel fixture skema penuh sudah memasukkan seluruh 21 tabel; **fixture dan klik UI batch ini belum dijalankan**. Build solusi berhasil. Perilaku formulir belum diverifikasi pada database rumah sakit atau bersamaan dengan klien Java.

# Konseling Farmasi (30 November 2026)

`RMKonselingFarmasi.java` dipadankan dengan formulir klinis per kunjungan `btnKonselingFarmasi`. Diagnosa, obat/dosis/pemakaian, keluhan dan tindak lanjut wajib; alergi opsional dan pilihan pernah konseling mengikuti Java. Simpan, ubah, hapus, hak `konseling_farmasi`, petugas pemilik, batas 48 jam, waktu registrasi dan kunci tanggal memakai mesin formulir bersama. Tabel hanya mengizinkan satu catatan per kunjungan.

Fixture sintetis `FormKlinisTests` mencakup simpan, ubah, hapus, izin, kepemilikan, batas waktu dan PDF generik. Katalog dan kolom juga diperiksa terhadap skema. Cetak memakai PDF generik, bukan templat Jasper khusus Java; daftar dan pencarian lintas kunjungan serta tampilan dan cetak manual masih perlu dibandingkan. Belum diuji pada salinan database RS atau bersama klien Java. Karena itu status tetap sebagian.

# Catatan Keperawatan Rawat Inap (30 November 2026)

`RMDataCatatanKeperawatanRanap.java` dipadankan dengan `btnCatatanKeperawatanRanap`. Catatan disimpan per tanggal dan jam, dengan uraian wajib, hak `catatan_keperawatan_ranap`, petugas pemilik, batas 48 jam, waktu registrasi dan kunci tanggal melalui mesin formulir bersama. Beberapa catatan pada satu kunjungan diuji dengan fixture sintetis, termasuk penghapusan satu catatan tanpa menghapus yang lain.

Uraian dibatasi 1.000 karakter sesuai kolom pada skema Khanza; kontrol Java menerima 2.000 karakter meski kolom hanya 1.000. Cetak memakai PDF generik, belum templat Jasper khusus atau daftar dan pencarian lintas kunjungan yang setara. Klik manual, hasil cetak dan penggunaan bersama klien Java atau salinan database RS belum diuji. Status tetap sebagian.

## Pengkajian pasien terminal (30 November 2026)

`RMPenilaianPasienTerminal.java` tersedia sebagai formulir yang dapat diisi dari klik kanan pasien pada Registrasi → Data Rekam Medis → Pengkajian Lain-lain → Pengkajian Pasien Terminal. Formulir menyimpan satu catatan per kunjungan ke `penilaian_pasien_terminal`, dengan hak `penilaian_pasien_terminal` dan pemilik petugas (`nip`). Field wajib dan pilihan mengikuti Java serta enum DDL. Mesin `FormKlinis` menangani validasi, simpan, ubah, hapus dan cetak.

Java tidak menerapkan batas 48 jam, kunci tanggal mundur atau waktu minimal registrasi pada handler form ini; definisi baru mengikuti perilaku tersebut. Klik menu dan routing diuji headless, serta fixture FormKlinis menguji siklus data memakai MariaDB sintetis. Klik manual, cetak dibandingkan dengan Jasper, penggunaan bersama klien Java dan database rumah sakit belum diuji.

## Uji Fungsi/Prosedur KFR (30 November 2026)

`RMUjiFungsiKFR.java` kini tersedia dari klik kanan Registrasi → Data Rekam Medis → RM Rehab Medik → Uji Fungsi/Prosedur KFR dan tile Menu M. Form menyimpan satu catatan per kunjungan ke `uji_fungsi_kfr`, dengan hak `uji_fungsi_kfr` dan pemilik dokter (`kd_dokter`). Lima uraian wajib serta batas kolom 50/100 karakter mengikuti Java dan DDL. Java tidak membatasi jam registrasi, tanggal mundur atau waktu ubah/hapus; definisi mengikuti perilaku tersebut.

Fixture FormKlinis menguji operasi tulis dengan MariaDB sintetis; routing menu dan izin diuji headless. Cetak Jasper khusus Java, klik manual, database rumah sakit dan penggunaan bersamaan dengan klien Java belum diuji.

## Penatalaksanaan terapi okupasi (1 Desember 2026)

Formulir `penatalaksanaan_terapi_okupasi` tersedia melalui katalog formulir dan area kerja Rawat Jalan. Mengikuti `RMPenatalaksanaanTerapiOkupasi.java`: satu catatan per kunjungan, petugas pemilik, enam isian wajib, pemeriksaan tanggal registrasi, batas perubahan/penghapusan 48 jam dan pengaturan tanggal mundur; Admin Utama mendapat pengecualian sebagaimana mesin formulir. Pilihan dan panjang kolom mengikuti skema. Fixture sintetis menguji simpan, ubah, hapus, validasi dan hak akses melalui mesin bersama. Tata letak dan cetak belum diuji manual; database rumah sakit dan penggunaan bersama Java belum diuji. Menu Rehab Medik pada klik kanan Registrasi juga membuka formulir untuk pasien terpilih; navigasi diuji headless.

## Pengkajian Terapi Wicara (1 Desember 2026)

`RMPenilaianTerapiWicara.java` dipadankan dengan formulir satu catatan per kunjungan. Ada 59 isian, dengan Diagnosa Terapi Wicara, Diagnosa Medis, dan Anamnesa wajib. Hak `penilaian_terapi_wicara` dan kepemilikan petugas dipakai untuk simpan, ubah, dan hapus. Waktu dapat dipilih seperti di handler Java, tanpa pemeriksaan waktu registrasi atau batas perubahan 48 jam.

Pilihan nada memakai enum Khanza, termasuk nilai lama `Nada` agar catatan yang menyimpannya tetap dapat dibuka. Isian baru memakai bawaan `Resonansi` dari Java. Formulir tersedia dari Registrasi, area kerja Rawat Jalan, dan daftar Menu M. Cetak memakai PDF formulir bersama. Uji manual, perbandingan hasil cetak Jasper, database RS, dan pemakaian bersama Java masih terbuka.

## Pengkajian Psikologi (1 Desember 2026)

Formulir `RMPenilaianPsikologi.java` tersedia di Menu M, area kerja Rawat Jalan, dan klik kanan Registrasi → Data Rekam Medis → Pengkajian Lain-lain. Enam belas isian tersimpan sebagai satu catatan per kunjungan dengan hak `penilaian_psikologi` dan pemilik petugas. Lima uraian wajib, batas ubah/hapus 48 jam, pemeriksaan waktu registrasi, dan kunci tanggal mengikuti handler Java.

Pilihan mengikuti enum database agar catatan lama dengan nilai `Tegas` tetap terbaca. Pilihan spasi dari Java dihilangkan karena tidak diterima skema. Ciri yang Menyolok menerima maksimal 500 karakter sesuai kolom, sedangkan Java menerima hingga 1.000. Cetak memakai PDF formulir bersama. Uji manual, Jasper, database RS, dan klien Java belum dilakukan.

## Pengkajian Psikologi Klinis (1 Desember 2026)

Formulir `RMPenilaianPsikologiKlinis.java` menyediakan 50 isian per kunjungan dan tersedia dari Registrasi → Data Rekam Medis → Pengkajian Lain-lain, area kerja Rawat Jalan, dan Menu M. Hak `penilaian_psikologi_klinis`, kepemilikan petugas, empat uraian wajib, batas 48 jam, pemeriksaan waktu registrasi, serta kunci tanggal catatan mengikuti Java.

Tanggal pelaksanaan psikotes memiliki kalender tersendiri dan memakai hari ini pada draf baru seperti di Java. Kolom tanggal opsional tetap dapat memuat catatan lama yang kosong. Pilihan tujuan mengikuti enum database sehingga spasi dari Java tidak ditawarkan. Cetak memakai PDF formulir bersama.

## Pengkajian Pre Induksi (1 Desember 2026)

Formulir `RMPenilaianPreInduksi.java` menyediakan 41 isian dengan kunci nomor rawat dan waktu pemeriksaan. Hak `penilaian_pre_induksi` dan kepemilikan dokter berlaku. Perencanaan, infus perifer, obat-obatan teknik regional, dan hasil wajib. Pilihan dan batas teks mengikuti skema. Empat pilihan Ya/Tidak dibuka pada Tidak seperti di Java. Handler Java tidak membatasi tanggal registrasi, tanggal mundur, atau waktu ubah/hapus 48 jam.

Tersedia dari Registrasi → Data Rekam Medis → RM Operasi, area kerja Rawat Jalan, pemilih formulir Rawat Inap, dan daftar Menu M. Cetak menggunakan PDF formulir bersama. Cetak Jasper dan penggunaan bersama Khanza belum diuji.

## Pengkajian Pre Operasi (1 Desember 2026)

RMPenilaianPreOperasi.java dipadankan dengan tujuh isian pada penilaian_pre_operasi. Ringkasan Klinik dan Diagnosa Pre Operasi wajib. Nomor rawat dan waktu pemeriksaan membedakan catatan. Hak penilaian_pre_operasi, kepemilikan dokter, batas ubah/hapus 48 jam, waktu minimal registrasi dan kunci tanggal mengikuti Java. Cetak memakai PDF formulir bersama. Klik manual, perbandingan Jasper, dan penggunaan bersama klien Java belum diuji.

## Check List Pre Operasi (1 Desember 2026)

`RMChecklistPreOperasi.java` dipadankan dengan tabel `checklist_pre_operasi`, berkunci nomor rawat dan waktu. SN/CN, tindakan, dokter bedah dan dokter anestesi wajib; kedua petugas dipilih dari daftar. Hak `checklist_pre_operasi`, pemeriksaan waktu registrasi, kunci tanggal dan batas 48 jam berlaku. Admin Utama atau salah satu dari dua petugas tersimpan dapat mengubah dan menghapus catatan. Data lama diperiksa sebelum diubah untuk mencegah penimpaan perubahan pengguna lain.

Formulir tersedia dari klik kanan Registrasi → RM Operasi, area kerja Rawat Jalan, pemilih formulir Rawat Inap dan daftar Menu M. Cetak memakai formulir PDF bersama dengan identitas dan QR kedua petugas, bukan templat Jasper; nilai pilihan dokter dan petugas kedua ditampilkan sebagai kode. Berbeda dari Java, kedua petugas wajib dipilih sebelum simpan; ini menghindari referensi petugas kosong. Klik manual, hasil cetak Jasper, database RS dan pemakaian bersamaan dengan Java belum diuji.

## Edukasi Pasien & Keluarga Rawat Jalan (3 Desember 2026)

Tile `btnEdukasiPasienKeluargaRJ` memakai formulir satu catatan per kunjungan pada `edukasi_pasien_keluarga_rj`. Definisi mencakup kolom klinis, pilihan enum mengikuti DDL dan handler Java, kolom wajib mengikuti batas `NOT NULL`, serta bahasa sehari-hari dapat dipilih dari `bahasa_pasien`. Petugas menjadi pemilik; penyimpanan mengikuti pemeriksaan waktu registrasi, tanggal mundur, dan batas ubah/hapus 48 jam dari Java.

Form memakai layar dan PDF generik `FormKlinis`, bukan daftar multi-kunjungan serta cetak Jasper Java. Java mengisi bahasa sehari-hari dari data demografi pasien dan menampilkan informasinya baca-saja; di form generik bahasa dipilih dari master karena mesin formulir belum menyediakan nilai awal baca-saja dari data pasien. Fixture formklinis telah ditambah tabel formulir dan master bahasa; tes belum dijalankan pada sesi ini. Uji klik manual, cetak, database RS dan penggunaan bersama klien Java belum dilakukan.

## Pengkajian Ulang Nyeri (3 Desember 2026)

Tile `btnPenilaianUlangNyeri` menyimpan catatan berulang berdasarkan kunjungan dan waktu ke `penilaian_ulang_nyeri`. Sebelas isian wajib, enum termasuk nilai ejaan lama `Tertiban` dan `Medengar Musik`, serta batas teks mengikuti DDL dan pilihan Java. Petugas menjadi pemilik; Java tidak membatasi tanggal mundur, waktu registrasi, atau umur ubah/hapus, sehingga aturan formulir disetel sama.

Form memakai mesin `FormKlinis`, bukan daftar multi-kunjungan dan Jasper `rptFormulirPenilaianUlangNyeri`. Data dan tabel fixture sudah terdaftar; tes belum dijalankan pada sesi ini. Klik manual, cetak Jasper, salinan database rumah sakit dan penggunaan bersama Java belum diuji.

## Laporan Tindakan Medis — 5 Desember 2026

`RMLaporanTindakan.java` dipadankan dengan formulir yang menyimpan ke `laporan_tindakan` berdasarkan nomor rawat dan waktu. Petugas pendamping dan tindakan medis wajib diisi. Menu M menampilkan seluruh isian dan identitas dokter serta petugas, dengan filter periode, pencarian, PDF per catatan, dan ekspor CSV. Formulir juga tersedia melalui area kerja Rawat Jalan dan menu Rekam Medis pada konteks pasien.

Kode Java pada aksi Ganti membandingkan kode petugas pendamping dengan kolom dokter. Gramedika memakai dokter pemilik pada catatan tersimpan untuk pemeriksaan ubah dan hapus. Admin Utama dapat memilih dokter. Batas 48 jam, waktu minimal registrasi, dan kunci tanggal mengikuti aturan formulir. Cetakan memakai templat Gramedika.

## Resume Hasil Persalinan TOLAC — 3 Desember 2026

Tile Menu M membuka daftar resume dan formulir untuk kunjungan terpilih. Rawat Jalan membuka formulir di area kerja, sedangkan menu klik kanan pasien di Registrasi dan Rawat Inap menempatkannya di Observasi & Pemantauan.

Formulir mengikuti `RMHasilPersalinanTOLAC.java` dengan satu resume per kunjungan, hak dokter pemilik atau Admin Utama, batas ubah/hapus 48 jam, pemeriksaan waktu registrasi dan pengaturan tanggal mundur. Simpan dan ubah mewajibkan indikasi bila TOLAC gagal serta berat lahir dan dua nilai APGAR bila luaran Hidup. Isian angka diperiksa sebelum penyimpanan, dengan APGAR 0–10 sesuai Java.

Gramedika memakai cetak PDF satu resume dari formulir per kunjungan. Laporan daftar terfilter tersedia melalui Menu M. Khanza punya templat Jasper khusus.

## Admisi & Skoring TOLAC — 4 Desember 2026

Formulir satu catatan per kunjungan mengikuti `RMAdmisiSkoringTOLAC.java` dan menyimpan ke `admisi_skoring_tolac`. Formulir memeriksa isian pemeriksaan wajib dan menghitung lima komponen Flamm–Geiger, total, serta rentang peluang VBAC seperti Java. Pilihan keputusan tetap diisi dokter dan tidak diubah oleh perhitungan. Dokter pemilik dan Admin Utama memakai aturan waktu registrasi, 48 jam, dan tanggal mundur dari mesin formulir sesuai perannya.

Akses tersedia dari daftar Menu M, area kerja Rawat Jalan, dan submenu Observasi & Pemantauan. Gramedika memakai PDF satu catatan. Laporan daftar terfilter tersedia melalui Menu M. Templat Jasper khusus belum tersedia. Mesin formulir memerlukan tanggal catatan yang valid, sebagaimana catatan yang disimpan melalui formulir Java.

## Cetak daftar Admisi dan Resume TOLAC — 4 Desember 2026

Dari daftar Menu M, filter periode dan kata kunci, lalu pilih Cetak PDF atau Ekspor CSV. Keduanya mengikuti hasil yang terakhir ditampilkan. Daftar memuat identitas pasien dan dokter, tanggal catatan, dan seluruh isian yang dipakai formulir. PDF menampilkan tiap catatan dalam dua kolom label–nilai agar skor dan keterangan panjang tetap bisa dibaca. Khanza juga menyediakan keluaran HTML dan WPS, serta templat Jasper tersendiri untuk cetak formulir.

## Layanan Kedokteran Fisik & Rehabilitasi — 4 Desember 2026

Formulir `RMLayananKedokteranFisikRehabilitasi` tersedia di Menu M, area kerja Rawat Jalan, dan Pengkajian & Catatan dari menu klik kanan pasien. Satu catatan per kunjungan, dengan anamnesis wajib dan batas panjang teks dari skema. Hak dokter pemilik dan Admin Utama, aturan tanggal registrasi, batas 48 jam, dan tanggal mundur mengikuti handler Java.

Simpan memberi status awal Belum Selesai. Ubah hanya menulis isian klinis sehingga status yang dikelola di Program KFR tetap tersimpan. Hapus mengikuti relasi cascade skema Khanza dan konfirmasi Gramedika menyebut dampaknya pada sesi tertaut. Cetak satu catatan memakai PDF Gramedika. Panel foto dan templat Jasper Java tetap terbuka.

### Kamera Layanan KFR — 5 Desember 2026

Tombol Ambil Foto meneruskan layanan terpilih ke satu slot antrean kamera Khanza melalui `antrilayanankedokteranfisikrehabilitasi`. Sesuai aksi Ambil di Java, permintaan lama diganti dan tautan bukti sebelumnya untuk kunjungan terpilih dihapus. Gramedika menampilkan dampaknya sebelum pengguna mengonfirmasi dan mengunci tabel selama pergantian slot. Tombol Cek Bukti Foto membaca apakah kamera sudah menyimpan referensi foto baru. Pengambilan gambar tetap dilakukan di halaman kamera Khanza. Pratinjau foto dan cetak Jasper Program KFR masih terbuka.

Alur desktop menggantikan tombol tersebut dengan Antrekan Foto dan Bukti Foto. Stasiun lain membuka kunjungan aktif dari Anjungan & Antrian → Antrean Foto KFR. Foto JPEG atau PNG dipilih dan dikonfirmasi dalam aplikasi dengan pratinjau. Migrasi `20261205_bukti_foto_kfr.sql` menyimpan bukti terpusat dan menghapusnya melalui relasi ketika layanan induk dihapus. Bukti lama Khanza dipertahankan dan keberadaannya tetap ditampilkan. Pemotretan langsung dari webcam dan penayangan foto lama masih terbuka. Terapkan migrasi di skema uji sebelum menggunakan Bukti Foto.

## Catatan ADIME Gizi — 5 Desember 2026

Formulir `catatan_adime_gizi` tersedia dari Menu M, menu klinis Rawat Jalan, dan pencari formulir Rawat Inap. Catatan berulang menurut waktu, dengan petugas pemilik dan hak `catatan_adime_gizi`. Asesmen dan monitoring wajib; panjang keenam isian mengikuti skema. Pemeriksaan waktu registrasi, kunci tanggal, dan batas ubah/hapus 48 jam mengikuti handler Java. PDF formulir bersama menggantikan Jasper khusus; daftar lintas kunjungan memakai laporan Menu M. Klik manual, perbandingan cetak Jasper, dan pemakaian bersama Java belum diuji.

## Pengkajian penyakit menular dan imunitas rendah — 5 Desember 2026

Kedua formulir memakai tabel `penilaian_pasien_penyakit_menular` dan `penilaian_pasien_imunitas_rendah`, satu catatan per kunjungan, dengan dokter pemilik dan izin masing-masing. Keluhan, riwayat penyakit keluarga, diagnosa utama dan tambahan wajib; pilihan mengikuti Java dan skema. Handler Java tidak menerapkan batas 48 jam, kunci tanggal mundur, maupun pemeriksaan waktu registrasi. Form tersedia melalui Menu M, menu klinis Rawat Jalan, pencari formulir Rawat Inap dan menu pasien. PDF menggunakan formulir bersama, belum Jasper khusus. Fixture sintetis menguji penyimpanan, perubahan, penghapusan, validasi dan hak; klik manual, cetak Jasper dan penggunaan bersama Java belum diuji.

## Pengkajian tambahan pasien geriatri — 5 Desember 2026

Formulir `penilaian_tambahan_geriatri` tersedia di Menu M, Rawat Jalan, pencari formulir Rawat Inap dan menu pasien. Satu catatan per kunjungan; pegawai pemilik atau Admin Utama boleh mengubah dan menghapus dengan hak `penilaian_tambahan_pasien_geriatri`. Diagnosa medis wajib. Pertanyaan, pilihan dan nilai awal mengikuti Java; urutan pilihan riwayat imun mengikuti enum database sedangkan nilai awal tetap Tidak. Handler Java tidak menerapkan batas 48 jam, kunci tanggal mundur atau pemeriksaan waktu registrasi. PDF formulir bersama menggantikan Jasper khusus. Klik manual, perbandingan cetak Jasper dan pemakaian bersama Java belum diuji.

## Pengkajian pasien keracunan - 5 Desember 2026

Formulir `penilaian_pasien_keracunan` mendukung satu catatan per kunjungan dan hak `penilaian_pasien_keracunan`. Keluhan, riwayat penyakit sekarang, nama dan jumlah bahan serta diagnosis wajib sesuai handler simpan dan ubah Java. Dokter pemilik atau Admin Utama boleh mengubah dan menghapus. Handler Java tidak menerapkan batas 48 jam, kunci tanggal mundur atau pemeriksaan waktu registrasi. Form tersedia melalui Menu M, Rawat Jalan, pencari formulir Rawat Inap dan menu pasien. Cetak memakai PDF formulir bersama, bukan Jasper khusus; klik manual, perbandingan cetak dan penggunaan bersama Java belum diuji.

## Pengkajian Derajat Dehidrasi - 5 Desember 2026

`RMPenilaianDerajatDehidrasi.java` tersedia melalui Menu M, menu klinis Rawat Jalan, submenu Pengkajian Lain-lain pada Registrasi, serta katalog Formulir Rekam Medis pada Rawat Inap dan menu pasien. Enam pilihan klinis masing-masing menghasilkan nilai 1-3; total dan interpretasi mengikuti handler Java: 6 adalah Tanpa Dehidrasi, 7-12 Dehidrasi Ringan-Sedang, dan 13 ke atas Dehidrasi Berat. Daftar catatan menampilkan semua 14 kolom formulir, termasuk keenam kriteria dan skor per kriteria, seperti tabel Java. Hak dokter pemilik, izin `penilaian_derajat_dehidrasi`, batas ubah/hapus 48 jam, pemeriksaan waktu registrasi, dan kunci tanggal mundur mengikuti Java.

Gramedika memakai PDF generik per catatan sebagai pengganti cetak Jasper Java. Total dihitung otomatis; hasil interpretasi disarankan dari total tetapi tetap dapat diketik, seperti Java. Tes pemetaan skor dan fixture umum sudah ditambahkan, tetapi test runner gagal tersambung ke proses `testhost` sebelum tes dimulai. Klik manual, perbandingan Jasper, database rumah sakit dan penggunaan bersama Java belum diuji.

## Konsultasi dan informasi obat — 9 Desember 2026

Konsultasi Medik, Konsultasi Perawat dan Pelayanan Informasi Obat kini bisa dibuat, diubah, dihapus dan dijawab. Dibuka dari tile, menu klinis Rawat Jalan, dan klik kanan pasien (grup Permintaan). Kode: `KomunikasiUnit.cs` dan `KomunikasiView.cs`.

Mengikuti Java: nomor `KM`/`KP`/`PIO` + tanggal + empat angka; isian wajib; selain admin, pengirim dan apoteker adalah akun login; dokter yang dikonsuli bukan diri sendiri; jawaban konsultasi hanya oleh dokter yang dikonsuli atau admin; permintaan terjawab tidak bisa diubah; selain admin hanya melihat konsultasi yang ia kirim atau terima.

Perbedaan: hapus mengikuti aturan ubah (Java menghapus tanpa pemeriksaan, padahal jawaban ikut terhapus). Daftar per kunjungan menampilkan seluruh riwayatnya dan daftar dibatasi 500 baris.

Belum ada: cetak, tombol Riwayat Perawatan dari layar ini, dan pemberitahuan permintaan baru. Layar belum diklik langsung; tes fixture hanya mencakup layanan data.

## Rekonsiliasi obat, reaksi transfusi, transfer antar ruang — 9 Desember 2026

- **Laporan Reaksi Transfusi** dan **Transfer Pasien Antar Ruang** memakai mesin formulir (muncul di menu klik kanan dan tile). Mengikuti Java: reaksi transfusi mengikuti batas 48 jam, kunci tanggal dan waktu registrasi; komponen "Lainnya" wajib diisi komponennya dan volume hanya angka. Transfer tidak punya batas waktu; dua petugas (menyerahkan dan menerima) sama-sama boleh mengubah dan menghapus, dan selain admin salah satunya harus akun login (opsi baru `HarusSalahSatuPemilik`).
- **Rekonsiliasi Obat** layar sendiri (`RekonsiliasiObat.cs`, `RekonsiliasiObatView.cs`): wawancara beserta daftar obat disimpan satu transaksi, nomor `RO` + tanggal + empat angka, tanpa ubah (seperti Java). Konfirmasi apoteker menimpa konfirmasi sebelumnya; yang sudah dikonfirmasi hanya bisa dihapus pemegang hak konfirmasi. Selain admin, petugas wawancara dan apoteker adalah akun login.
- Batas: bukti persetujuan transfer (foto), cetak ketiganya, dan pengisian alergi otomatis dari data pasien belum ada. Layar belum diklik langsung.

## Surat Kontrol — 9 Desember 2026

Surat kontrol (`skdp_bpjs`) bisa dibuat, diubah dan dihapus (`SuratKontrol.cs`, `SuratKontrolView.cs`). Dibuka dari tile Surat Kontrol, menu klinis Rawat Jalan, dan klik kanan pasien (grup Permintaan); dari dua jalur terakhir daftar hanya memuat pasien itu.

Mengikuti Java (SuratKontrol.java): "Tanggal Kontrol" disimpan sebagai tanggal_datang dan tanggal periksa booking, "Tanggal Surat" sebagai tanggal_rujukan; tahun mengikuti tanggal kontrol; nomor surat 6 angka per tahun; nomor antri booking 3 angka mengikuti URUTNOREG; booking dibuat hanya bila JADIKANBOOKINGSURATKONTROL=yes (dibaca dari properti Khanza yang diimpor); kuota jadwal dokter berlaku untuk selain Admin Utama bila JADWALDOKTERDIREGISTRASI aktif.

Perbedaan: nomor surat dan antri dihitung ulang di server saat simpan (di bawah kunci) bukan memakai angka di layar; booking yang sudah berstatus Terdaftar tidak diubah atau dihapus saat surat diubah atau dihapus (Java menghapusnya); surat tidak bisa dipindah ke tahun lain; satu pasien hanya satu booking per tanggal kontrol (kunci tabel) dan ditolak dengan pesan jelas.

Belum ada: cetak surat, pilihan jadwal dokter di dialog dokter (kuota dibaca langsung dari jadwal), dan layar belum diklik langsung. Surat Kontrol BPJS (VClaim) adalah bridging dan tidak termasuk.

## Hasil pemeriksaan penunjang — 9 Desember 2026

Empat belas formulir hasil dokter kini bisa diisi lewat mesin formulir (`FormPenunjang.cs`): USG Kandungan, Abdomen, Gynecologi, Neonatus, Urologi; EKG; Echo dan Echo Pediatrik; Treadmill; Slit Lamp; OCT; Endoskopi Faring/Laring, Hidung dan Telinga. Muncul di klik kanan pasien (grup "Hasil Pemeriksaan Penunjang") dan lewat tombol "Isi / Ubah Formulir" pada tile. Definisi dihasilkan dari source Java dan skema: label dari header tabel Java, urutan dari query Java, panjang yang lebih pendek antara Java dan skema, kolom wajib dari `textKosong`.

Mengikuti Java: satu catatan per kunjungan, pemilik dokter (selain admin akun login), batas 48 jam, kunci tanggal TANGGALMUNDUR dan waktu registrasi. Treadmill: keterangan protokol hanya wajib saat ubah (begitu di Java).

Perbedaan: izin USG Abdomen memakai `hasil_pemeriksaan_usg_abdomen` seperti hak tile-nya; layar Java memakai `hasil_usg_gynecologi` (kemungkinan salah salin).

Belum ada: foto/gambar hasil (tabel `*_gambar` dan unggah ke webapps Khanza, tombol DICOM dan Ambil), cetak, serta layar belum diklik langsung. Tabel `*_gambar` tidak disentuh sehingga gambar yang dibuat Khanza tetap utuh.

## Penilaian MCU — 9 Desember 2026

Penilaian MCU rawat jalan (`penilaian_mcu`) kini memakai mesin FormKlinis (`FormMcu.cs`), dengan 98 kolom isi dari tabel, satu catatan per kunjungan, pemilik dokter, izin `penilaian_mcu`, tile Penilaian MCU, dan menu Formulir Rekam Medis/konteks pasien. Label dan urutan isian mengikuti header serta urutan simpan `RMMCU.java`; batas teks tidak melebihi panjang kolom skema. Kesimpulan, anjuran, dokter, dan hasil hitung BMI/risiko merupakan syarat simpan di Java.

Rumus BMI mengikuti Java: BB/(TB/100)², dibulatkan satu angka desimal; kelasnya `<18,5`, `18,5–22,9`, `23–24,9`, `25–29,9`, dan `≥30`. Risiko lingkar pinggang mengikuti ambang 90 cm untuk laki-laki dan 80 cm untuk perempuan, lalu matriks berdasarkan kelas BMI. Ubah/hapus mengikuti pemilik, kunci tanggal `TANGGALMUNDUR`, batas 48 jam, dan waktu registrasi seperti handler Java; Admin Utama mengikuti pengecualian mesin.

Perbedaan skema dan pilihan Java yang dipertahankan agar nilai baru valid untuk enum database: `sinus_frontalis` memakai sentinel skema `=` (Java menampilkan `-`); `bibir` tidak menawarkan `-` karena skema tidak menerimanya; `perkusi_dada` dan `bunyi_tambahan` menawarkan `-` sesuai skema meski Java tidak; nilai `ictus_cordis` mengikuti spasi awal pada enum skema (` Teraba`). Perbedaan ini perlu direkonsiliasi terhadap skema Khanza yang benar-benar dipakai sebelum mengubah sentinel.

Build Debug seluruh solusi lulus. Belum diverifikasi dengan fixture MariaDB, PDF, atau klik UI.

## Penilaian Awal Medis Hemodialisa — 9 Desember 2026

Form Penilaian Awal Medis Hemodialisa (`penilaian_medis_hemodialisa`) memakai FormKlinis dengan 86 kolom isian, satu catatan per kunjungan, pemilik dokter, izin simpan `penilaian_medis_ralan_hemodialisa`, tile `btnPenilaianAwalMedisHemodialisa`, dan kelompok Penilaian Awal Medis. Label, panjang, pilihan enum dan kolom wajib mengikuti `RMPenilaianAwalMedisHemodialisa.java` serta skema. Semua pilihan enum cocok dengan skema.

Tiga tanggal riwayat (`dialisis_pertama`, `tanggal_cpad`, `tanggal_transplantasi`) memakai tanggal mandiri. Sepuluh tanggal pemeriksaan hanya aktif bila pilihan pemeriksaannya `Ya`; bila `Tidak`, tanggal dikosongkan di layar dan disimpan sebagai `0000-00-00`, mengikuti SQL Java. Pembacaan menggunakan `DATE_FORMAT` untuk mempertahankan sentinel nol tanpa meminta driver mengubahnya menjadi `DateTime`. Tanggal kondisional yang aktif wajib diisi. Perubahan mesin menangani aturan ini untuk formulir mana pun yang mendeklarasikannya.

Handler Java juga menerapkan kunci tanggal `TANGGALMUNDUR`, kepemilikan dokter, batas 48 jam dan waktu registrasi; form memakai aturan bawaan FormKlinis yang sama. Build Debug seluruh solusi lulus. Fixture MariaDB, PDF dan klik UI belum dijalankan.

## Pengkajian Awal Keperawatan Ralan Mata — 10 Desember 2026

`RMPenilaianAwalKeperawatanMata.java` kini tersedia melalui katalog Formulir Rekam Medis dan konteks kunjungan, dengan satu catatan per kunjungan, petugas pemilik, izin `penilaian_awal_keperawatan_mata`, 83 isian, serta daftar masalah keperawatan yang dapat dipilih majemuk. Simpan dan ubah menulis catatan utama dan daftar masalah di satu transaksi; hapus menghapus relasi sebelum catatan induk. Label, pilihan, panjang skema dan syarat simpan mengikuti Java. BMI memakai rumus BB/(TB/100)² satu desimal; nilai skrining gizi dan total dihitung otomatis. Pilihan risiko jatuh tetap manual seperti Java.

Ada ketidaksamaan pada skema acuan: `penilaian_awal_keperawatan_mata_masalah.kode_masalah` memiliki FK ke `master_masalah_keperawatan`, sementara UI Java memilih dari `master_masalah_keperawatan_mata`. Form desktop hanya menampilkan kode mata yang juga ada pada master umum agar relasi baru pasti memenuhi FK; bila master tidak memiliki kode bersama, masalah tersebut tidak dapat dipilih sampai skema/master diselaraskan. Struktur tidak diubah. Ini perbedaan yang dibatasi oleh integritas referensial dan perlu diperiksa pada skema Khanza rumah sakit sebelum pemakaian.

PDF memakai laporan bersama Gramedika dengan nama masalah yang dipilih; belum setara dengan Jasper mata Java yang menyertakan aset ilustrasi mata/sidik jari. Build Debug seluruh solusi lulus. Fixture MariaDB, perbandingan PDF/Jasper dan klik UI belum dijalankan.

## Pengkajian Awal Keperawatan Ralan Umum — 10 Desember 2026

Form `penilaian_awal_keperawatan_ralan` tersedia lewat Formulir Rekam Medis dan konteks kunjungan. Ada 54 isian, satu catatan per kunjungan, pemilik petugas dan izin `penilaian_awal_keperawatan_ralan`. Keluhan utama, riwayat penyakit dahulu, riwayat pengobatan, dan petugas wajib seperti handler Java. BMI serta skor dua komponen skrining gizi dihitung otomatis dengan pemetaan nilai dan urutan pilihan Java.

Masalah keperawatan dan rencana merupakan dua daftar terpilih yang disimpan dalam transaksi sama dengan catatan utama. Rencana yang tersedia mengikuti masalah yang dipilih, seperti Java; pilihan lama yang sudah tersimpan tetap ditampilkan walau masalah pasangannya dihapus. Ketiga tabel anak dan kedua master memakai FK yang sejalan. Hapus menghapus kedua tabel anak sebelum induknya. Pemilik, waktu registrasi, batas 48 jam, dan penguncian tanggal mengikuti handler Java.

Cetak memakai PDF umum FormKlinis dan menampilkan nama masalah serta rencana. Jasper Java memuat hash sidik jari petugas; tanda tangan elektronik itu belum ditambahkan pada PDF Gramedika. Build Debug seluruh solusi lulus. Fixture MariaDB, PDF dan klik UI belum dijalankan.
# Verifikasi BMI MCU dan hak Bayi/Anak — 10 Desember 2026

- Formulir Bayi/Anak memakai izin `penilaian_awal_keperawatan_anak`, sesuai peta tile Khanza.
- Pada MCU, jika hasil BMI tidak muat pada kolom Khanza `varchar(6)`, formulir menolak penyimpanan dengan meminta pemeriksaan berat dan tinggi badan. Ini pengaman tambahan pada rewrite untuk mencegah nilai terpotong; kesetaraan dengan perilaku Java untuk input ekstrem belum diverifikasi.
- Tes sintetis terarah untuk kedua perubahan dan pemeriksaan hitungan lulus. Pengujian klinis dan penggunaan database rumah sakit belum dilakukan.

## Hapus resume rawat jalan dan rawat inap — 10 Desember 2026

- Java `RMDataResumePasien` dan `RMDataResumePasienRanap` mengizinkan dokter penulis atau Admin Utama menghapus resume melalui hak `data_resume_pasien`, dengan menghapus baris `resume_pasien` atau `resume_pasien_ranap` berdasarkan nomor rawat.
- Editor rewrite sekarang menyediakan tombol hapus dengan konfirmasi. Layanan memeriksa nomor RM, mengunci kunjungan dan resume, serta menolak snapshot lama termasuk ketika diagnosis/prosedur yang tersalin ke resume berubah. Konfirmasi dan pemeriksaan perubahan merupakan pengaman tambahan terhadap Java. Diagnosis dan prosedur kunjungan tidak dihapus.
- Pengujian menggunakan data sintetis; pengujian klik UI manual, klien Java bersamaan, dan database operasional belum dilakukan.

## Akses Hemodialisa dan ID integrasi IGD — 10 Desember 2026

- `frmUtama`, `DlgRawatJalan`, dan tombol simpan/ubah/hapus `RMPenilaianAwalMedisHemodialisa` memakai izin `penilaian_medis_ralan_hemodialisa`. Peta tile dan menu rewrite diperbaiki mengikuti Java; peta yang dihasilkan sebelumnya menunjuk izin berbeda.
- Pada keperawatan IGD, Java mengisi ID integrasi kosong saat menambah dan tidak menimpanya saat mengubah. Skema memberi default string kosong, dan layanan rewrite memakai default pada insert serta tidak memasukkan kolom-kolom tersebut ke update. Ini bukan implementasi pengiriman SATUSEHAT. Sejak sesi 128, rincian yang masih dipilih tidak dibuat ulang, sehingga ID Condition/CarePlan-nya tetap ada; rincian yang dilepas dihapus dan rincian baru memakai sentinel `-`. Ini perbedaan dari implementasi rewrite sebelumnya dan berlaku pada semua formulir dengan rincian. Fixture sintetis memeriksa ID yang dipertahankan, penambahan dan penghapusan, tanpa menguji sinkronisasi eksternal.
- Ditambahkan daftar pengkajian keperawatan mata melalui katalog laporan. Uji klik dan transaksi pada data produksi belum dilakukan.

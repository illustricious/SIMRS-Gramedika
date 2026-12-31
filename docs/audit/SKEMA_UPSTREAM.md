# Perbandingan skema dengan upstream Khanza - 9 Desember 2026

Dibandingkan: `sik.sql` pada `6da4e15` (acuan, 2 November 2026) dan `f259563` (upstream 9 Desember 2026, 71 commit sesudahnya). Yang dibandingkan hanya definisi tabel; data awal (`INSERT`) tidak. `docs/audit/schema_sik.sql` sama dengan acuan untuk semua tabel bersama, ditambah 8 tabel yang tidak ada di `sik.sql`.

## Ringkasan

| Perubahan | Jumlah |
|---|---:|
| Tabel baru | 39 |
| Tabel hilang | 0 |
| Tabel berubah | 55 |
| - mendapat kolom baru (semuanya di akhir tabel) | 33 |
| - kolom teks diperlebar | 25 |
| - relasi diubah menjadi `ON DELETE CASCADE` (`pcra_icra_..._prakonstruksi_*`) | 7 |
| Kolom hilang atau diganti nama | 0 |

Satu tabel bisa masuk lebih dari satu baris rincian.

## Dampak ke Gramedika

**Tulis ke database: tidak ditemukan yang rusak.** Tidak ada `INSERT` tanpa daftar kolom yang mengenai tabel berubah (pencarian statis), dan `FormKlinisService` selalu menyebut nama kolom. `tools/uji-fixture.ps1` yang diarahkan ke skema terbaru lulus: backup 5 (1 dilewati), fixture 118, alur penunjang 1, skema penuh 49, tanpa database 269 (67 dilewati). Tes tidak mencakup semua layar.

Dua celah muncul bila Gramedika dipakai berdampingan dengan Khanza versi terbaru:

### 1. Tabel alergi pasien (`alergi_pasien`) belum dikenal - prioritas

Tabel baru: satu baris per nomor rekam medis, `alergi varchar(80)`. Di Java terbaru, `DlgRawatJalan`, `DlgRawatInap` dan formulir penilaian awal medis serta keperawatan menyimpan/memperbarui alergi ke tabel ini dan membacanya kembali. Gramedika belum menulis atau membacanya, sehingga:

- alergi yang diisi lewat Gramedika tidak muncul sebagai alergi pasien di Khanza baru;
- alergi yang dicatat di Khanza baru tidak terisi otomatis di Gramedika.

Rincian perilaku (kapan disimpan, nilai kosong, urutan prioritas) belum diaudit.

### 2. Batas panjang alergi lebih pendek

17 formulir penilaian medis yang bisa diisi di Gramedika kini punya kolom alergi `varchar(80)` di upstream, sebelumnya 50: ralan umum, bedah, bedah mulut, gawat darurat psikiatri, geriatri, jantung, mata, neurologi, orthopedi, paru, penyakit dalam, psikiatrik, rehab medik, THT, urologi, serta ranap jantung dan psikiatrik. Catatan berisi lebih dari batas lama akan ditolak saat diubah di Gramedika.

Batas tidak boleh langsung dinaikkan: pada database yang belum di-upgrade kolomnya masih 50. Aplikasi perlu membaca panjang kolom dari database, atau versi skema minimum ditetapkan.

## Tidak mendesak

- Kolom `id_observation_*`, `id_condition_*`, `id_careplan_*`, `id_composition` pada tabel penilaian: penampung ID bridging, bawaan kosong.
- 25 kolom hak akses baru di `user`: untuk fitur baru, bawaan `NULL`.
- Fitur baru (masuk antrean): PCRA/ICRA, spirometri, USG kepala/mammae/testis, laporan MESO, penilaian awal medis gigi dan mulut, profil ringkas rawat jalan, surat kesediaan menunggu IGD dan pernyataan bersedia dirujuk. Sebagian commit PCRA/CRA berlabel "Belum fix".

## Belum dilakukan

Acuan Java dan `schema_sik.sql` **belum** dipindahkan ke versi terbaru. Perubahan perilaku pada file Java yang sudah ada belum diperiksa. Versi skema database rumah sakit belum diketahui.

## Tindak lanjut: alergi pasien (9 Desember 2026)

Celah 1 dan 2 di atas sudah ditangani.

- SOAPIE rawat jalan, SOAPIE rawat inap dan penilaian medis (`penilaian_medis_*`) menyimpan alergi yang tidak kosong ke `alergi_pasien` saat tambah dan ubah. Hapus catatan tidak menghapus alergi pasien, seperti Java.
- Draf baru di tiga layar itu terisi dari `alergi_pasien`.
- Batas panjang alergi pada penilaian medis dibaca dari kolom database (50 atau 80).
- Database tanpa tabel `alergi_pasien` tetap berjalan; baca kosong dan simpan dilewati.

Berbeda dari Java: catatan dan alergi pasien disimpan dalam satu transaksi (Java menyimpannya terpisah dan mengabaikan kegagalan).

Belum: penilaian awal keperawatan dan hemodialisa (Gramedika belum punya input-nya), klik UI, dan uji berdampingan dengan klien Java.

## Acuan dipindahkan ke `ea9d85c` (24 Desember 2026)

`docs/audit/schema_sik.sql` sekarang mengikuti `sik.sql` upstream `ea9d85c` (155 commit sesudah `6da4e15`): 60 tabel baru, tidak ada tabel atau kolom yang hilang.

Perubahan perilaku yang sudah diikuti:

- Gabung No. Rawat ditolak bila kedua kunjungan sudah berisi data berkunci sama (`Sequel.bentrokNoRawat`).
- Keseimbangan jurnal dibandingkan sampai pecahan (dulu dipotong ke bilangan bulat).
- Pilihan form baru: kesadaran Somnolen/Sopor/Koma pada enam penilaian medis ralan, pilihan `-` pada MCU, skor MNA butir D menjadi 2, ejaan tanpa spasi depan. Database lama tetap diterima.

Belum:

- Fitur baru upstream: PCRA/ICRA, asesmen keperawatan intensif, MESO, medis gigi dan mulut beserta odontogram, dua surat IGD.
- Batas panjang isian lain yang diperlebar (selain alergi penilaian medis) masih memakai batas lama.
- Perubahan Java dibandingkan lewat teks SQL, bukan dibaca baris per baris; perbaikan di luar SQL bisa terlewat.

## Formulir upstream yang sudah dibuat (26 Desember 2026)

Spirometri, USG kepala, mammae, dan testis, profil ringkas rawat jalan, MoCA-Ina, dan keperawatan invasif non bedah (acuan `1e5a6e1`). Kolom, pilihan, dan panjang dibaca dari Java dan `sik.sql`.

Belum disamakan: cetakan khusus Khanza, isian otomatis dari data pasien (misalnya alergi dan diagnosis pada profil ringkas), dan lampiran gambar USG (Orthanc). Menu muncul di klik kanan pasien dan Menu Klinis rawat jalan, bukan tile Menu Utama.

Label Kiriman Dari dan Diagnosa Klinis pada 11 formulir hasil penunjang lama tadinya tertukar (mengikuti header tabel Java, bukan label isiannya). Sekarang mengikuti label isian. Catatan yang sudah disimpan lewat aplikasi ini dengan label lama mungkin terisi terbalik.


Menyusul pada hari yang sama: Surat Pernyataan Bersedia Dirujuk dan Surat Bersedia Menunggu di IGD/UGD (Menu P), dengan antrean tanda tangan. Cetaknya masih di Khanza, dan belum ada pintasan dari klik kanan IGD atau registrasi seperti di Java. Masih belum: asesmen keperawatan intensif, MESO, medis gigi beserta odontogram, dan PCRA/ICRA.

31 Desember 2026: Laporan MESO (`MesoSpecs`, Menu M) sudah dibuat, dengan skor Naranjo dan rincian obat. Berbeda dari Java: obat diisi di jendela sendiri sesudah laporan disimpan, sehingga syarat minimal satu obat dicurigai tidak dipaksakan. Belum: cetakan formulir ESO dan pencarian jumlah obat (`RMCariJumlahObatMeso`).

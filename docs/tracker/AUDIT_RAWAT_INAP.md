# Audit Rawat Inap

23 November 2026, diperbarui dengan catatan lanjutan 24 November. Pemeriksaan statis atas `DlgRawatInap.java`, jalur masuk dari `DlgKamarInap.java`, dan implementasi Avalonia. Bukti per kontrol ada di [fitur.tsv](fitur.tsv).

| Sumber Java | Dinilai | Kurang | Sebagian | Selesai | Belum diaudit |
|---|---:|---:|---:|---:|---:|
| `DlgRawatInap.java` | 164 | 150 | 14 | 0 | 0 |
| `DlgKamarInap.java` | 40 | 9 | 25 | 6 | 232 |

Audit kamar mencakup jendela, seluruh 32 aksi yang diinventarisasi, dan tujuh popup utama. Sisa popup kamar meliputi formulir, laporan, surat, dan cabang lain. Kesetaraannya belum diverifikasi.

## Pemetaan alur

| Alur | Bukti Java | Implementasi Avalonia |
|---|---|---|
| Daftar, masuk, pulang, dan pindah kamar | `DlgKamarInap.java:5552`, `:5578`, `:5853`, `:7163`, `:7298`, `:20074` | `RawatInapView` dan `RawatInapRepository` memuat daftar, memasukkan pasien, menutup segmen, dan membuka segmen baru saat pindah. Waktu keluar atau pindah memakai waktu simpan. Cabang tindak lanjut rujuk dan meninggal, penggabungan ranap, serta semua variasi perhitungan dan filter Java belum setara atau belum diverifikasi. |
| Jenis bayar dan diagnosis sementara | `DlgKamarInap.java:7583`, `:11382`, `:11398` | Satu panel Ganti. Jenis bayar berlaku untuk kunjungan. Diagnosis sementara berlaku untuk segmen kamar yang dipilih. Java menyimpan kedua jenis diagnosis berdasarkan `no_rawat`. |
| Buka layanan klinis dari kamar | `DlgKamarInap.java:6310` membuka `DlgRawatInap` dengan konteks pasien, kamar, dan penjamin. Handler juga memeriksa verifikasi billing dan menangani kunjungan gabungan. | Tombol **SOAPIE** membuka pemeriksaan untuk nomor rawat yang dipilih. Rute menuju tindakan dan konteks pasien gabungan masih tertunda. |
| Tindakan dokter, petugas, gabungan | `DlgRawatInap.java:11661` menangani simpan, termasuk pemeriksaan billing. Handler hapus mulai di `:4412` dan ubah di `:5317`. | `RanapMenuRepository.TindakanAsync` memuat daftar baca-saja pada layar terpisah. Input, ubah, hapus, dan pemilihan pelaksana dari kunjungan belum tersedia. |
| SOAPIE | `DlgRawatInap.java:11939` menyimpan ke `pemeriksaan_ranap` dengan NIK pegawai. Akun biasa hanya dapat menyimpan atas NIK sendiri. `:10444` memuat riwayat, `:5399` menangani ubah, `:4816` menangani hapus, `:7295` membuka lima catatan terakhir, dan `:8886` menangani salin SOAPIE. | Riwayat dan simpan/ubah/hapus satu catatan tersedia di `PemeriksaanRanapWindow`. Lima SOAPIE terakhir dan salin narasi tersedia untuk draf baru pasien yang sama. Cetak dan hapus banyak baris masih tertunda. |
| Obstetri dan ginekologi | `DlgRawatInap.java:2558`, `:2907`, `:10533`, `:10652` | Kedua tab pemeriksaan belum tersedia dari kunjungan ranap. Tombol formulir terkait dicatat berdasarkan handler. Kesetaraan tile terpisah belum diverifikasi. |
| Resep, obat dan BHP, lab, radiologi, resume, formulir | Handler di `DlgRawatInap.java` meneruskan konteks kunjungan ke dialog klinis, misalnya `:6624`, `:6661`, `:6730`, `:6747`, `:6853`. | Menu pasien menampilkan beberapa label, tetapi cabang ini belum tersambung ke dialog klinis dari baris kamar. Riwayat pasien dapat dibuka lewat `PatientHistoryWindow`. |

## Perbaikan integritas data

1. **Pasien tujuan bisa berubah saat formulir terbuka.** Panel Pulang, Pindah, dan Ganti kini menyimpan pilihan baris saat dibuka, termasuk kunci segmen kamar. Memilih pasien lain di tabel atau memuat ulang daftar tidak mengganti target formulir. Klik Simpan kedua diabaikan selama operasi pertama berlangsung.
2. **Jenis bayar bisa tersimpan walau diagnosis gagal.** `RawatInapRepository.GantiDataKamarAsync` mengunci kunjungan dan segmen, memeriksa perubahan bersamaan pada field yang diedit, lalu menyimpan keduanya dalam satu transaksi. Field yang tidak diedit dipertahankan. Guard billing tetap berlaku untuk perubahan jenis bayar. Pilihan penjamin membawa kode dari objek penjamin, sehingga nama tampilan yang sama tidak menentukan kode.
3. **Kamar booking muncul pada pilihan pindah meski operasi menolaknya.** Pemilih kamar tujuan hanya memuat kamar kosong dan tetap menampilkan tarif sesuai penjamin. Formulir masuk tetap dapat menawarkan kamar yang dipesan untuk kunjungan tersebut.

`BillingRanapTests.MasukPindahPulangPelunasan_MenjagaTarifDanJurnal` mencakup penyimpanan diagnosis dan rollback ketika jenis bayar tidak memenuhi foreign key. Verifikasi ke salinan MariaDB belum dilakukan pada sesi ini.

## Celah berikutnya yang berisiko terhadap data

- Jalankan ulang fixture C# SOAPIE dan transaksi kamar di MariaDB uji serta catat cakupannya. Catatan awal terkendala koneksi; [sesi 24 November](../handover/07-SESSION-2026-11-24.md) kemudian mencatat tes dengan fixture Rawat Inap aktif. Ini belum membuktikan seluruh alur UI atau penguncian lintas koneksi.
- Uji penguncian tindakan dan billing dengan dua koneksi MariaDB sebelum membuka perubahan tindakan. Verifikasi juga jurnal pada simpan, ubah, dan hapus.
- Koreksi data kamar salah dan penggabungan kunjungan memengaruhi okupansi serta status registrasi. Jalur pulang perlu mencocokkan tindak lanjut menurut status, termasuk meninggal dan rujuk.

## Tarif, billing, dan jurnal tindakan

| Kategori | Sumber nilai saat tindakan dicatat | Sumber nilai saat billing ranap |
|---|---|---|
| Dokter | `jns_perawatan_inap.total_byrdr` disalin ke `rawat_inap_dr.biaya_rawat` | `rawat_inap_dr.biaya_rawat` |
| Petugas | `jns_perawatan_inap.total_byrpr` disalin ke `rawat_inap_pr.biaya_rawat` | `jns_perawatan_inap.total_byrpr` saat billing |
| Dokter dan petugas | `jns_perawatan_inap.total_byrdrpr` disalin ke `rawat_inap_drpr.biaya_rawat` | `rawat_inap_drpr.biaya_rawat` |

Bukti sumber: `DlgRawatInap.java:9719`, `:9730`, `:9741`, dan `keuangan/DlgBilingRanap.java:149`, `:159`, `:176`. Uji SQL mengubah ketiga tarif master setelah tindakan disimpan. Tarif billing petugas berubah dari 1.800 ke 1.801. Tarif billing dokter tetap 1.700 dan gabungan tetap 2.100. `KasirRepository.MuatRincianTindakanObatAsync` sudah memakai sumber nilai yang sama.

`fungsi/sekuel.java:1443` menghitung baris `billing` atau registrasi `Batal`. Handler Java memeriksa aturan itu saat simpan, ubah, dan hapus. Uji SQL mengonfirmasi predikat billing hanya mengenai nomor rawat yang memiliki billing. Urutan kunci lintas koneksi belum diuji.

Simpan tindakan dan jurnal satu transaksi di Java (`DlgRawatInap.java:11661`). Hapus membalik jurnal komponen lama (misalnya `:4524`). Ubah membalik nilai lama dan memposting nilai baru (misalnya `:12123`, `:12177`). Akun tindakan dibaca dari `set_akun_ranap`. `JurnalPoster` dapat digunakan untuk posting di transaksi yang sama. Saat audit awal, pelunasan masih diblokir bila kunjungan punya tindakan. Lihat pembaruan verifikasi fixture di bawah.


## Simpan PDF SOAPIE (24 November)

`PemeriksaanRanapWindow` dapat menyimpan catatan SOAPIE terpilih sebagai PDF setelah memeriksa izin `tindakan_ranap` dan memuat ulang catatan. Hasil PDF belum diverifikasi visual atau disamakan dengan template Jasper Khanza. Tindakan rawat inap dengan jurnal, koreksi kamar dan alur pulang yang tersisa tetap terbuka.

## Input tindakan dan penguncian billing (25 November 2026)

- **Rawat Inap → pilih pasien → Input Tindakan** mendukung dokter, petugas dan gabungan. Form disediakan untuk segmen kamar aktif dengan hak `tindakan_ranap`. Tarif mengikuti penjamin, bangsal dan kelas sesuai `set_tarif`. Waktu tindakan dibatasi oleh waktu masuk segmen dan waktu server.
- Simpan memakai kunci baris registrasi yang sama dengan Kasir dan operasi kamar. Layanan memeriksa registrasi batal, status bayar, baris billing, nota dan perubahan segmen sebelum mencatat tindakan. Nilai per tindakan disalin dari tarif yang diperiksa ulang. Tindakan dan jurnal dari `set_akun_ranap` dikomit bersama.
- `TindakanRanapInputTests` memakai MariaDB sintetis dengan database `simrs_tindakan_ranap_fixture` dan `SIMRS_TINDAKAN_RANAP_FIXTURE_PORT`. Tes memeriksa ketiga kategori, jurnal seimbang, penolakan tanpa izin, pelaksana salah, tarif berubah, duplikat, rollback saat rekening jurnal tidak ditemukan, serta dua koneksi yang berebut kunci registrasi. Tindakan menunggu transaksi billing dan ditolak setelah transaksi tersebut dikomit.
- Ubah/hapus tindakan, jurnal pembalik, uji visual, input pada segmen yang sudah ditutup, serta penguncian saat klien Java digunakan bersamaan masih terbuka. Perubahan alur kamar dan pulang tetap menjadi tahap berikutnya.

## Resume dan penutupan kamar (25 November 2026)

- Tombol **Resume Pulang** memakai izin `data_resume_pasien` seperti `DlgRawatInap.java`. Dokter menyimpan ringkasan perawatan, kondisi keluar, obat pulang, edukasi dan kontrol pada `resume_pasien_ranap`. Kode diagnosis dan prosedur Ranap disalin saat pembuatan. Perubahan berikutnya memeriksa kepemilikan dan data lama. Resume tersimpan dapat diekspor sebagai PDF dari segmen pulang terakhir.
- Tombol **Pulang** memakai izin `kamar_inap`. Petugas memilih status dan mengonfirmasi waktu keluar. Validasi mencegah waktu sebelum masuk atau di masa depan, status tidak lengkap, dan penutupan saat ada beberapa segmen aktif pada kunjungan yang sama. Biaya dihitung dari waktu keluar yang dicatat. Segmen dan okupansi kamar disimpan bersama. Daftar beralih ke tanggal pulang serta memilih kembali kunjungan untuk membuka Resume atau Kasir.
- Status rujuk dan meninggal menampilkan tindak lanjut yang harus dicatat di Khanza. Penyerahan obat, pencatatan rujuk/meninggal dan pelunasan dengan tindakan atau obat tetap memerlukan alur Khanza. Uji aplikasi bersama klien Java dan uji visual PDF masih terbuka.
- Fixture `PulangRanapTests` memeriksa izin resume, konflik data, kode klinis, tarif kamar berdasarkan waktu keluar, penutupan segmen, perubahan okupansi dan pemisahan status pulang dari status bayar.

- Rawat Inap membuat permintaan obat pulang per kunjungan dengan izin `permintaan_resep_pulang` dan penomoran `RPyyyyMMdd####` sesuai Khanza. Farmasi dengan izin `resep_pulang` memvalidasi dan memutasi stok beserta riwayat stok secara atomik. Setelah obat diserahkan, Farmasi mencatat penerima, akun dan waktu pada tabel tambahan dari [migrasi](../migrations/20261125_serah_resep_pulang.sql). Status Resep Pulang menampilkan tahap menunggu validasi, divalidasi dan diserahkan. Permintaan yang belum divalidasi bisa diubah atau dibatalkan dari Status Resep Pulang. Pembatalan yang bertabrakan dengan validasi Farmasi diserialkan pada kunci kunjungan. Farmasi mengonfirmasi daftar obat terbaru dan harus memuat ulang jika isi berubah saat konfirmasi. Petugas Rawat Inap dapat menyimpan PDF bukti serah terima yang sudah dicatat. Retur seluruh obat setelah validasi dan sebelum serah terima dijelaskan pada bagian 27 November di bawah.

## Pelunasan gabungan Rawat Inap (26 November 2026)

- Kamar memakai tarif dan lama inap yang disimpan saat pindah/pulang. Pelunasan diblokir selama kamar aktif atau waktu keluarnya belum lengkap. Biaya masuk termasuk rekening kamar, sedangkan biaya harian memakai rekening harian. Pembanding Java DlgBilingRanap.java memakai ttl_biaya dan biaya_sekali (baris 117, 5478), biaya_harian, serta akun Kamar_Inap dan Harian_Ranap (7554 dan sekitarnya).
- Tagihan mencakup tindakan Ranap beserta tindakan Ralan pada nomor rawat yang sama (149–180, 5728–5743), pemeriksaan Lab dengan biaya item, Radiologi, pemberian obat tercatat termasuk biaya tambahannya, dan resep pulang dari resep_pulang (121–125, 5559–5612). Permintaan tertunda menahan pelunasan. Validasi Farmasi memindahkan stok terlebih dahulu dan serah terima tetap dapat dicatat sesudah pelunasan. PPN legacy mengikuti set_nota untuk pemberian obat reguler.
- Akun pendapatan mengikuti cabang pelunasan Java (7548–7605). Bila layanan sudah membentuk saldo suspen, pelunasan mengkredit suspen sebesar saldo dan hanya mengkredit pendapatan untuk sisanya. Java pada cabang yang diperiksa mengkredit pendapatan langsung. Saldo negatif, akun suspen yang ambigu, atau saldo di atas tagihan menahan pelunasan. Cocokkan saldo dan konfigurasi rekening pada salinan database RS sebelum penggunaan operasional.
- Fixture BillingRanapTests mencocokkan total melalui perhitungan SQL independen, memeriksa jurnal seimbang dan per akun, lalu mencetak ulang data kuitansi dari snapshot. Pengujian menggunakan MariaDB sintetis. Klien Java dan database RS belum dijalankan bersama. Saat bagian ini ditulis, deposit, piutang, retur, operasi, penyesuaian dan penggabungan kunjungan masih diarahkan ke Kasir Khanza; [operasi, rawat gabung](../handover/12-SESSION-2026-11-27.md#rawat-gabung-ibu-dan-bayi) dan [piutang](../handover/12-SESSION-2026-11-27.md#piutang-pasien) menyusul.

## Retur obat pulang setelah validasi (27 November 2026)

- Farmasi → Resep Pulang → **Retur Validasi Resep** (izin `resep_pulang`). Seluruh baris `resep_pulang` pada waktu validasi dikembalikan ke depo/batch asal dengan riwayat "Resep Pulang/Hapus", lalu dihapus. Permintaan kembali "Belum" sehingga bisa dikoreksi, dibatalkan, atau divalidasi ulang. Seperti `DlgResepPulang.java`, tidak ada jurnal.
- Ditolak: kunjungan sudah ditagih, validasi sudah berubah, tidak ada baris pengeluaran, ada permintaan lain pada waktu validasi yang sama, atau obat sudah dicatat diserahkan (diarahkan ke Khanza).
- Retur sebagian: dialog menampilkan setiap baris pengeluaran (obat, depo, batch) dengan jumlah yang bisa dikurangi; 0 berarti tidak diretur. Sisa tetap tercatat dengan total disesuaikan, permintaan tetap "Sudah" dan siap diserahkan. Bila semua habis, hasilnya sama dengan retur seluruhnya. Jumlah yang sudah berubah sejak dialog dibuka ditolak. Khanza hanya menghapus per baris; mengurangi jumlah dalam satu baris adalah tambahan Gramedika. Rincian permintaan dokter tidak diubah.
- Daftar yang bisa diretur menyaring kunjungan yang sudah punya `billing`, bukan status bayar.
- Perbaikan: serah terima dan validasi resep pulang membaca No. Rawat sebelum transaksi. Sebelumnya dua pencatatan serah terima bersamaan dapat lolos cek ganda, dan cek billing saat validasi dapat memakai data lama.
- `ResepPulangTests` lulus pada MariaDB sintetis, termasuk dua retur bersamaan. Database RS, klien Java bersamaan dan klik di aplikasi belum diuji.

## Koreksi tindakan, obstetri/ginekologi dan hapus data kamar (27 November 2026)

Bagian ini menggantikan keterangan "belum tersedia" di atas untuk tiga alur berikut.

- Ubah dan hapus tindakan dokter, petugas dan gabungan dengan jurnal pembalik (`TindakanRanapInputService`), mengikuti `DlgRawatInap.java:4412` dan `:5317`.
- Tab Obstetri dan Ginekologi dari baris kamar (`ObgynRanapWindow`, tabel `pemeriksaan_obstetri_ranap` dan `pemeriksaan_ginekologi_ranap`).
- Hapus Data Salah (`RawatInapRepository.HapusDataSalahAsync`), mengikuti `DlgKamarInap.java:7464` dengan dua pengaman tambahan yang dijelaskan di [log 12](../handover/12-SESSION-2026-11-27.md#fitur-rawat-inap).

Diuji pada fixture MariaDB sintetis. Penguncian dengan dua koneksi hanya diuji pada simpan tindakan, belum pada ubah dan hapus. Klik di aplikasi dengan database, dan penggunaan bersama Khanza belum diuji atau belum tersedia.

## Rawat gabung (27 November 2026)

`RawatGabungService` mengikuti `DlgKamarInap.java:8349` dan `:8483`; tagihan gabungan mengikuti `DlgBilingRanap.java:4935`. Rincian, perbedaan dan batasnya di [log 12](../handover/12-SESSION-2026-11-27.md#rawat-gabung-ibu-dan-bayi). Belum dibandingkan dengan nota Khanza pada data rumah sakit.

## Operasi/VK (27 November 2026)

`OperasiService` mengikuti `DlgTagihanOperasi.java:2906` dan `DlgCariTagihanOperasi.java:1832`; baris tagihan mengikuti `DlgBilingRanap.prosesCariOperasi`. Rincian, perbedaan dan batasnya di [log 12](../handover/12-SESSION-2026-11-27.md#operasi-rawat-inap). Jurnal belum dibandingkan dengan Khanza pada data rumah sakit.

## Resep dokter dan permintaan penunjang (28 November 2026)

Layar Rawat Inap mendapat tombol **Resep Dokter**, **Permintaan Lab** dan **Permintaan Radiologi**; klik kanan pasien rawat inap (**Obat** dan **Permintaan**) membuka layar yang sama. Layar dan layanan memakai milik rawat jalan (`OrderRalanView`, `OrderRalanService` dengan `ranap`). Pembanding: `DlgPeresepanDokter.java`, `DlgPermintaanLaboratorium.java`, `DlgPermintaanRadiologi.java`, serta menu di `DlgKamarInap.java` dan tombol di `DlgRawatInap.java`.

- Hak `resep_dokter`, `permintaan_lab`, `permintaan_radiologi`. Resep termasuk racikan; lab PK, PA dan MB.
- Order disimpan dengan status `ranap`, sehingga masuk daftar rawat inap di Farmasi, Lab dan Radiologi, dan menahan pelunasan sampai diproses atau dibatalkan.
- Tarif pemeriksaan mengikuti kelas kamar yang sedang ditempati (atau `-`) bila `set_tarif` membatasi kelas. Bayi rawat gabung memakai kamar ibu, dengan order atas No. Rawat bayi.
- Pengirim adalah dokter yang login. Admin Utama mengirim atas nama DPJP, atau dokter registrasi bila belum ada DPJP.
- Ubah dan batal: sebelum diproses atau dibayar, oleh dokter pengirim atau Admin Utama, sama dengan rawat jalan.

Lebih ketat daripada Khanza:

- Pasien harus sedang menempati kamar. Khanza hanya memeriksa billing; obat untuk dibawa pulang di sini memakai Resep Pulang.
- Akun biasa harus terhubung ke dokter dan tidak bisa memilih dokter lain, sehingga perawat belum bisa memasukkan order atas nama dokter.

Belum ada: stok dan harga obat saat meresepkan, template dan salin resep, cetak resep dan permintaan, input parsial, serta dokter perujuk pilihan.

`OrderRanapTests` lulus pada MariaDB sintetis. Tombol sampai resep terkirim diklik lewat tes headless sementara. Belum diuji: database RS atau salinannya dan bersamaan dengan klien Java.

## Data kelahiran bayi (28 November 2026)

Tile Menu M **Kelahiran Bayi** kini bisa menambah, mengubah dan menghapus data kelahiran serta mencetak Surat Keterangan Lahir (`KelahiranBayiService`, `KelahiranBayiView`, `KelahiranBayiReport`). Sebelumnya hanya menampilkan daftar. Pembanding: `DlgIKBBayi.java`. Hak `kelahiran_bayi`.

- Bayi yang belum terdaftar didaftarkan sebagai pasien baru dengan isian bawaan Khanza (`-`, penanggung jawab ayah) dan penomoran RM Khanza. Pasien yang sudah terdaftar bisa dipilih; identitasnya tidak diubah.
- No. SKL kosong dibuat otomatis `0001/RM-SKL/bulan/tahun` menurut bulan lahir; No. SKL boleh diisi sendiri dan harus unik.
- Penolong (data pegawai), nama bayi, jam lahir dan APGAR menit 1, 5 dan 10 wajib. Nilai APGAR dijumlahkan otomatis.
- **Pilih Ibu** mengisi nama, umur dan alamat ibu, serta nama ayah bila penanggung jawab ibu adalah suami.
- Hapus hanya menghapus data kelahiran dan catatan `bridging_dukcapil`; data pasien tetap ada.

Berbeda dari Khanza:

- Pendaftaran pasien dan data kelahiran satu transaksi. Khanza menghapus pasien secara terpisah bila data kelahirannya gagal disimpan.
- Ubah dan hapus ditolak bila data sudah berubah sejak dibuka.
- APGAR hanya menerima 0, 1 atau 2.
- Saat mengubah, nama keluarga pasien hanya diganti dengan nama ayah bila penanggung jawabnya memang ayah. Khanza selalu menimpanya.
- No. RM tidak bisa diganti dari layar ini.

Belum ada: bridging Dukcapil, cetak daftar, grafik, label informasi bayi, kartu berobat dari layar ini, dan tiga templat Surat Keterangan Lahir Khanza (surat di sini susunan sendiri, tanpa QR). Layar ini belum dibuka dari Rawat Inap atau Pasien.

`KelahiranBayiTests` lulus pada MariaDB sintetis. Simpan, ubah dan hapus diklik lewat tes headless sementara dengan database sementara; surat hanya dilihat sebagai gambar. Belum diuji: printer, database RS atau salinannya, dan bersamaan dengan klien Java.

## Penggabungan kunjungan yang sudah ada (1 Desember 2026)

Dari Rawat Gabung Ibu dan Bayi, masukkan No. Rawat bayi yang sudah memiliki kamar aktif. Gramedika memeriksa kedua registrasi dan tagihan, menolak konflik waktu masuk, menutup segmen aktif bayi sebagai Pindah Kamar dan memindahkan riwayat segmen ke ibu seperti Khanza. Durasi dan biaya segmen aktif dihitung saat ditutup. Kamar bayi dikosongkan jika tidak lagi ditempati. Transaksi klinis tetap memakai No. Rawat bayi. Ketika gabungan dilepas, segmen yang sudah dipindah tetap berada pada kunjungan ibu.

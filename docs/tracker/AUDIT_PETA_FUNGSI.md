# Audit peta fungsi Khanza → Gramedika

Pemetaan seluruh jendela dan tile Khanza terhadap Gramedika. Angka ada di [PETA_FUNGSI.md](PETA_FUNGSI.md) (dibuat otomatis),
rincian di [peta-fungsi.tsv](peta-fungsi.tsv) per jendela Java dan [peta-tile.tsv](peta-tile.tsv) per tile.

Peta 10 Desember 2026 mencatat **1.340/2.202 pasangan tabel–aksi tulis**, **420/743 jendela dengan seluruh aksi tulis**, dan **576/743 jendela dengan minimal sebagian**. Dump spesifikasi sementara memuat Keperawatan Gigi, IGD, dan Geriatri serta aksi tambah/hapus pada enam tabel anak. Generator peta belum membaca konfigurasi `RincianKlinis` secara langsung; dump sementara ditambah manual untuk menyertakan tabel relasi. Satu tes layar headless pada sesi 120 lulus; regenerasi terakhir memakai dump yang ada tanpa menjalankan tes. Angka hanya mencocokkan tabel-aksi, bukan bukti kesetaraan validasi atau cetak.

Peta diregenerasi 8 Desember 2026 dari source Java terbaru dan kode sumber C#; dump spesifikasi generik terbaru dibuat dengan refleksi langsung (1.246 spesifikasi, 141 formulir), tanpa menjalankan suite tes. Hasil terbaru: 1.206/2.202 pasangan tabel-aksi tulis (55%), semua aksi tulis untuk 400/743 jendela, dan minimal sebagian untuk 535/743 jendela. Snapshot segar sebelumnya mendapat 18 pasangan dari tambah/ubah/hapus enam formulir: Asuhan Gizi, Hemodialisa, Check List Kesiapan Anestesi, Aldrette, Bromage, dan Steward. `saran_kesan_lab|ubah` terpetakan lewat penggantian narasi atomik di Gramedika dan penghapusan lalu insert/update di Java; DlgCariPeriksaLab dan DlgCariPeriksaLabMB lengkap pada tingkat tabel-aksi. `rujuk|hapus` terpetakan ke `RujukanKeluarService.HapusAsync`. `jadwal|ubah` dan `jadwal|hapus` sudah tersedia di layar Jadwal Praktik, mengikuti kunci Java. Layar Display kini mendukung hapus konfigurasi `runtext` dan `runtextapotek`; pemetaan nama tabel dinamis di repository juga mencatat aksi ini. Kedua perubahan fitur belum dibangun atau diuji. Angka ini analisis statis dan batas atas, bukan bukti kesetaraan validasi, jurnal, cetak, atau cabang alur. Temuan cek sampel di bawah tetap dicatat sebagai riwayat metode.

## Cara kerja

`node tools/peta-fungsi.mjs --java ../simrs-khanza/src` (Node 22+, .NET SDK 10):

1. **Java.** Untuk tiap kelas `JDialog`/`JFrame`: tabel yang ditambah, diubah, dihapus (panggilan `Sequel.menyimpan/mengedit/meghapus`
   dan SQL literal), tabel yang dibaca, tanda jurnal (`jur.simpanJurnal`, `tampjurnal`) dan riwayat stok (`catatRiwayat`).
2. **Gramedika.** SQL literal pada kode yang dirujuk antarmuka; layar generik dan formulir dibaca dari objek aplikasinya
   (`PetaFungsiDumpTests`); penulisan lewat EF Core atau nama tabel rakitan didaftar tangan di skrip. Skrip berhenti bila ada
   berkas baru yang merakit nama tabel tetapi belum didaftar.
3. **Cocokkan** per pasangan tabel dan aksi, lalu klasifikasikan jendela dan tile.

Bridging (241 jendela, termasuk 237 di folder `bridging`) dipisah. Tabel sementara, `trackersql`, `jurnal`, `detailjurnal` dan `riwayat_barang_medis` tidak dihitung sebagai fungsi.

## Arti status jendela

| Status | Arti | Tingkat percaya |
|---|---|---|
| tulis ada | Semua aksi tulisnya juga dilakukan Gramedika | Batas atas |
| tulis sebagian | Sebagian aksi tulisnya ada | Batas atas; bagian "kurang" cukup dapat dipercaya |
| hanya baca | Tabelnya dibaca, tidak ada aksi tulis yang setara | Cukup dapat dipercaya |
| belum ada | Tabelnya tidak disentuh | Cukup dapat dipercaya |
| baca ada / sebagian | Jendela tanpa tulis; tabelnya dibaca di suatu tempat | Lemah: tidak berarti laporan atau grafiknya setara |

## Hasil cek sampel

Cek tangan membandingkan baris tulis Java dengan berkas penulis Gramedika. Alur penuh, validasi dan cetak tidak dibandingkan,
dan tidak ada yang dijalankan di database.

| Sampel | Diperiksa | Hasil |
|---|---:|---|
| Acak, "tulis ada" | 12 | 12 cocok pada tingkat tabel (sebagian besar layar master) |
| Acak, "tulis sebagian" | 8 | 6 cocok; 2 terlalu tinggi karena master barang dianggap bagian dari transaksi stok |
| Acak, "hanya baca" dan "belum ada" yang menulis data | 10 | 10 cocok: tidak ada perintah tulis ke tabel utamanya |
| Alur inti berstatus "tulis ada/sebagian" | 14 | 11 wajar; 3 terlalu tinggi |

Sesudah sampel pertama, aturan "transaksi stok yang hanya tersentuh editor master = hanya baca" ditambahkan. Sesudah sampel kedua
ditemukan penulisan antrean yang nama tabelnya dirakit dan sudah didaftarkan. Sampel tidak diulang penuh sesudah kedua perbaikan.

Tiga contoh yang masih terlalu tinggi di peta, karena dinilai per tabel:

- `DlgBilingParsialRalan` "sebagian": Gramedika tidak punya billing parsial sama sekali; tabelnya ditulis alur lain.
- `DlgIKBBayi` "sebagian": saat sampel dicek, data bayi (`pasien_bayi`) tidak ditulis. Layar Kelahiran Bayi ditambahkan 28 November.
- `DlgPermintaanRadiologi` "tulis ada": saat sampel dicek, Gramedika hanya membuat order rawat jalan. Cabang rawat inap ditambahkan 28 November.

Perkiraan dari sampel kecil: sekitar 1 dari 5 jendela alur inti yang berstatus "ada" dinilai lebih tinggi dari kenyataan.
Perlakukan angka "tulis ada" sebagai langit-langit.

## Posisi 29 November 2026

| Ukuran | Hasil | Yang diperiksa |
|---|---:|---|
| Tile dashboard di luar Menu L | 1.041 dari 1.041 punya layar | Rute UI. Menu L memuat 183 tile bridging yang ditunda. |
| Aksi tulis di luar bridging | 1.037 dari 2.202 tercakup (47%) | Pasangan tabel dan operasi tambah, ubah, hapus pada tingkat jendela. Sisa 1.165 pasangan. |
| Jendela Java yang menulis data | 347 dari 743 punya seluruh padanan tulis; 396 belum lengkap | Dari 396 itu, 146 punya sebagian padanan dan 250 belum punya padanan tulis di jendela tersebut. Sebanyak 155 terhubung dari alur inti Java. |
| Tile dengan pengisian data di Java | 232 baru menampilkan data di Gramedika | Terbanyak M Rekam Medis 99, K 32, P 31, S 13, lalu D/G masing-masing 11. |
| Audit eksplisit per kontrol | 2.239 dari 2.652 popup dan 9.803 dari 10.673 aksi belum diaudit | Tracker semua kelompok Java, termasuk bridging. Angka menunjukkan pekerjaan verifikasi. Satu fitur bisa punya beberapa kontrol. |

Dari 347 jendela dengan seluruh padanan tulis, 179 tercakup oleh master generik satu tabel. Dari 396 jendela yang belum lengkap, kategori otomatis mendeteksi 62 formulir rekam medis satu tabel isi, 36 formulir dengan tabel tambahan, 58 transaksi stok, 43 transaksi pembayaran/tagihan/jurnal tanpa stok, 39 surat/persetujuan, 16 restore, dan 142 lainnya. Setiap jendela masuk satu kategori. Jumlah per kategori berbeda dari jumlah per folder karena transaksi stok dan jurnal diklasifikasikan lebih dulu.

### Kelompok dengan sisa terbesar

| Kelompok | Sisa jendela tulis menurut folder | Contoh yang perlu dikerjakan |
|---|---:|---|
| Rekam medis | 98 | Preoperasi dan anestesi, pemantauan pascaoperasi, gizi/ADIME, assessment lanjutan, rekonsiliasi obat, transfer antar ruang, serta hasil EKG/ECHO dengan lampiran. Katalog saat ini memuat 99 formulir yang bisa diisi. |
| Keuangan | 48 | Billing parsial dan pembatalannya, koreksi retur kunjungan setelah nota, serta cabang pembayaran lain. Integrasi bank dikerjakan menurut lingkup yang dipilih. |
| Surat | 39 | Surat yang memakai templat khusus, dokumen persetujuan, serta alur pengisian sampai cetak. Nomor surat, pihak yang menandatangani, QR dan keluaran cetak perlu dicocokkan per surat. |
| Farmasi dan persediaan medis (`inventory`) | 34 | Pembuatan Piutang Obat & BHP, telaah dan antrean resep, bukti penyerahan, serta cabang Jual Bebas dengan PPN, diskon, racikan, atau biaya tambahan. Pembelian langsung, retur supplier, dan retur pembeli batch sudah tersedia untuk cakupan yang diaudit. |
| Layanan utama (`simrskhanza`) | 34 | Operasi rawat jalan, gambar Radiologi, serta aksi klinis dan administratif yang dibuka dari Registrasi/IGD. |
| Toko, IPSRS/nonmedis, Dapur dan Inventaris | 71 gabungan | Pemesanan, pengadaan, pengeluaran, penjualan atau retur sesuai modul. Fokus pada alur transaksi dan rekonsiliasi stok. Banyak master barang sudah bisa diisi. |
| Restore dan transfusi darah | 16 dan 8 | Pemulihan data terhapus, donor, penyerahan darah dan pergerakan stok UTD. |
| Permintaan dan konsultasi | 10 | Permintaan/jawaban konsultasi medik, konsultasi perawat, dan pelayanan informasi obat dari awal sampai selesai. |

### Pemeriksaan jalur penting

- **Billing parsial rawat jalan** muncul sebagai `tulis sebagian` karena beberapa tabel juga dipakai modul lain. Klik kanan Registrasi belum punya jalur billing parsial. Pelunasan total, piutang pasien, cicilan, deposit dan pembatalan nota sudah memiliki jalur tersendiri. Audit juga mencatat nota Ralan buatan Gramedika belum dapat dibatalkan di Khanza karena format baris `No.Nota`. [Audit pelayanan inti](AUDIT_PELAYANAN_INTI.md#batal-nota-di-kasir-28-november-2026)
- **Operasi** muncul sebagai `tulis ada` pada `DlgTagihanOperasi`. Entri tindakan yang tersambung ke `OperasiWindow` ada di Rawat Inap. Rawat Jalan memiliki Jadwal Operasi dari Registrasi. Input tindakan, obat operasi dan billing operasi Ralan masih terbuka. [Audit rawat jalan](AUDIT_RAWAT_JALAN.md) · [Audit rawat inap](AUDIT_RAWAT_INAP.md)
- **Piutang Obat & BHP** punya layar daftar. Peta masih menemukan `piutang|tambah` dan `detailpiutang|tambah` belum tercakup. Piutang pasien di Kasir sudah tersedia dan memakai alur tersendiri. [Audit pelayanan inti](AUDIT_PELAYANAN_INTI.md)
- **Farmasi dan Radiologi** sudah punya alur kerja utama. Cabang yang tersisa mencakup antrean/foto bukti penyerahan resep serta gambar hasil Radiologi. **Copy Resep** dari Registrasi sudah membuat draf untuk pasien yang sama di workspace dan lulus fixture. [Audit Registrasi](AUDIT_REGISTRASI.md) · [Audit pelayanan inti](AUDIT_PELAYANAN_INTI.md)
- **Laporan dan cetak** perlu audit keluaran tersendiri. Peta menandai 790 jendela non-bridging yang memanggil cetak Jasper. Jumlah ini adalah inventaris jendela dengan cetakan Java. Bandingkan isi, angka, format surat dan keluaran printer untuk laporan prioritas. Peta juga mencatat 148 jendela di folder grafik dengan fokus baca/visualisasi. [Peta fungsi](PETA_FUNGSI.md)

## Yang tidak dicakup

Validasi, hak akses, penomoran, isi jurnal, cetakan Jasper, grafik, bridging (241 jendela; pemilik menyiapkannya di aplikasi terpisah yang tidak ikut dipetakan), layanan latar, aplikasi KhanzaHMS
selain `src`, perilaku saat dipakai bersamaan, dan kebenaran angka pada data rumah sakit. Frekuensi pemakaian juga tidak diketahui:
urutan "celah terpenting" memakai keterhubungan antar jendela. Daftar menu yang benar-benar dipakai rumah sakit akan jauh lebih
berguna untuk menentukan prioritas.

## Saran urutan kerja

1. **Pilot alur harian.** Catat menu yang dipakai per unit, lalu uji Registrasi → layanan → penunjang/Farmasi → Kasir dalam skenario tunai, piutang, koreksi dan batal. Rekonsiliasi nota, jurnal, stok/batch, dan hak akses. Fixture sintetis menjadi baseline. Salinan database RS dan uji dua klien memerlukan persetujuan pemilik sistem.
2. **Celah transaksi yang menghambat pilot.** Dahulukan Operasi Rawat Jalan atau Billing Parsial menurut pemakaian. Naikkan Piutang Obat & BHP bila Farmasi menjual secara kredit. Audit pembatalan lintas klien sebelum memakai dua aplikasi bergantian.
3. **Naikkan cakupan dalam batch.** Mulai dari formulir satu tabel yang cocok dengan `FormKlinis`. Pilih kelompok perioperatif, gizi, atau penilaian lanjutan sesuai kebutuhan unit. Kerjakan konsultasi, transfer dan dokumen berlampiran sebagai alur terpisah dengan pemeriksaan tabel anak dan hak akses.
4. **Lengkapi keluaran dan unit pendukung.** Ambil daftar surat/laporan yang dicetak rutin, lalu uji isi dan printer. Lanjutkan pengadaan, pengeluaran dan retur nonmedis/Toko/Dapur per unit.


## Beda dari Java: hapus referensi dan master (19 Desember 2026)

Hapus referensi TNI/POLRI dan 22 master (`HapusMaster`) ditolak selama data masih dipakai. Java langsung menghapus dan mengandalkan
kunci asing; pada relasi CASCADE (insiden keselamatan pasien, retur toko milik member) Java ikut menghapus data pemakainya.
Antrean tanda tangan surat dan formulir rekam medis mengikuti Java (antrean diganti, bukti lama dihapus), dengan konfirmasi lebih dulu.

## Beda dari Java: batal transaksi Toko, non medis dan dapur (19 Desember 2026)

Batal transaksi ditolak bila nota atau faktur sudah punya retur atau cicilan atau pembayaran, bila stok akan minus, atau bila penerimaan bukan lagi
Belum Dibayar. Java tidak memeriksa hal-hal ini sendiri.

## Cek ulang celah peta (2026-12-21)

Hasil periksa kode, bukan perkiraan:

| Celah di peta | Hasil | Bukti |
|---|---|---|
| Triase IGD tambah (`data_triase_igd`) | Bukan celah, ditulis lewat EF Core | `IgdRepository.SaveTriaseAsync` (`TriaseIgdSet.Add`) |
| `obat_racikan_jual` / `detail_obat_racikan_jual` tambah | **Celah nyata**: hanya dibaca (penjualan tunai dan retur jual menolak nota berracikan), tidak ada yang menulis | `PenjualanTunaiService`, `ReturJualRepository` |
| `returpasien` tambah/hapus (Retur Obat Ranap, `DlgCariObat3`) | **Celah nyata**: hanya daftar baca (`MenuDLists.ReturPasien`) dan pengecekan; `KasirRepository.ReturObat` menulis `returjual`, bukan `returpasien` | `MenuDLists.cs`, `KasirRepository.ReturObat.cs` |
| `bukti_layanan_kedokteran_fisik_rehabilitasi` hapus | Bukan celah, desain berbeda: foto disimpan di `gramedika_bukti_foto_kfr`, tabel Khanza hanya dibaca | `KameraKfrService` |
| 15 tabel `*_gambar` hapus | Bukan celah: unggahan lewat Orthanc/PACS (`ApiOrthanc`) | sumber Java `RMHasil*` |
| `bayar_*`, `tagihan_*` bank, `order_out`, `pcare_*` | Bukan celah: Hapus Semua tidak disalin, bridging bank/RIS/PCare ditunda | catatan Kasir/Billing |
| Hibah Obat & BHP tambah/hapus | Sudah dikerjakan (`HibahObatRepository`, `HibahObatView`, uji `HibahObatTests`) | fixture skema penuh 123 lulus |

Koreksi atas laporan sebelumnya: racikan jual dan retur obat pasien sempat saya sebut false negative, ternyata keduanya celah nyata. Antrean berikutnya: Retur Obat Ranap (`returpasien`), racikan di penjualan, Retur Piutang Obat.

Pembaruan returpasien: hanya **hapus** retur yang berdiri sendiri di Khanza (`DlgReturObatPasien`), dan itu sudah dikerjakan (`ReturPasienRepository`, aksi "Hapus Retur" di daftar Retur Obat Ranap, uji di `HibahObatTests`). Beda dari Java: satu transaksi, stok depo tidak boleh minus, billing yang sudah dibayar atau bernota menolak. **Input** retur berasal dari layar Pemberian Obat Ranap (`DlgCariObat3`) yang belum ada di Gramedika, jadi `returpasien` tambah tetap celah sampai layar itu dibuat.

Pembaruan Pemberian Obat Ranap (`DlgCariObat3`): dikerjakan di `PemberianObatRanapService` dan `PemberianObatRanapView`, dibuka dari menu klik kanan pasien rawat inap (Obat → Pemberian Obat Ranap (UDD)). Menulis ulang `detail_pemberian_obat` status Ranap per tanggal (jam 07, 12, 16, 20), dan retur menulis `returpasien` serta mengembalikan stok ke depo. Dengan ini `returpasien` tambah bukan celah lagi. Beda dari Java: satu transaksi; total pemberian tidak boleh melebihi stok masuk (Java hanya membandingkan per baris); retur tidak boleh melebihi sisa; billing yang sudah dibayar atau bernota menolak. Kolom K (bagi kapasitas) dibawa apa adanya seperti Java, termasuk dosis tersimpan yang tampil sudah terbagi saat dimuat ulang. Uji: `PemberianObatRanapTests`. Belum ada: cetak `rptObatPasien` dan klik di jendela asli.

Pembaruan racikan jual (`DlgPenjualan`, tab Racikan): dikerjakan di `PenjualanTunaiService.SimpanAsync` (parameter `PenjualanRacikanInput`) dan tab Racikan di `InputPenjualanView`. Menulis `obat_racikan_jual` (no racik 1..98, nama, metode, jml racik, aturan pakai, keterangan), obat penyusun ke `detailjual` dan `detail_obat_racikan_jual`, stok, riwayat, dan jurnal sekali dengan nota. Verifikasi Kasir sekarang menerima nota berracikan. Batasan yang sama dengan jual bebas lama dipertahankan: tanpa diskon, tambahan, embalase/tuslah, ongkir atau PPN; barang dan batch yang sama tidak boleh muncul dua kali dalam satu nota (juga antar racikan, karena kunci `detailjual`). Retur jual (`ReturJualRepository`) masih menolak nota berracikan. Uji: `PenjualanRacikanTests`. Belum ada: cetak aturan pakai racikan dan klik di jendela asli.

Pembaruan Retur Piutang Obat & BHP (`DlgReturPiutang`, `DlgCariReturPiutang`): dikerjakan di `ReturPiutangObatService` dan `ReturPiutangObatView` (tile `btnReturPiutang`, hak `retur_piutang_pasien`). Menulis `returpiutang` + `detreturpiutang`, menambah `gudangbarang` dan `data_batch` (bila batch aktif), riwayat 'Retur Piutang', serta jurnal `Retur_Piutang_Obat` terhadap `Kontra_Retur_Piutang_Obat`; daftar dan batal retur (stok dikurangi, jurnal dibalik, header dihapus). Beda dari Java (lebih akurat): obat dipilih dari rincian nota piutang pasien itu (Java memakai tabel sementara dan menerima nota bebas), jumlah retur tidak boleh melebihi sisa nota, satu transaksi, dan batal memakai jurnal asal serta ditolak bila stok depo sudah terpakai. Diuji lewat suite fixture `RETUR_PIUTANG`.

Pembaruan Pengeluaran Harian dan Pemasukan Lain-Lain (`DlgPengeluaranHarian`, `DlgPemasukanLain`): dikerjakan di `KasHarianService` dan `KasHarianView` (tile `btnPengeluaran`, `btnPemasukanLain`; sebelumnya hanya laporan baca saja). Menulis `pengeluaran_harian` / `pemasukan_lain` dengan jurnal dari rekening kategori (pengeluaran: debet `kd_rek`, kredit `kd_rek2`; pemasukan sebaliknya), batal membalik jurnal asal, dan pengeluaran dapat memvalidasi `pengajuan_biaya`. Beda dari Java: kategori wajib punya kedua rekening, batal memakai jurnal asal dan nilai tersimpan. Belum: pembayaran Host-to-Host Bank Mandiri (bridging; kategori semacam itu ditolak dengan pesan) dan cetak. Uji: suite `KAS_HARIAN`. Catatan alat: fixture server dinaikkan ke `--max-connections=1000` karena 128 tes paralel melewati batas 151 bawaan.

Pembaruan Piutang Belum Lunas (`KeuanganPiutangBelumLunas`, tile `btnPiutangBelumLunas`, hak `piutang_pasien2` atau `bayar_piutang`): dikerjakan di `PiutangPasienService.BelumLunasPerAkunAsync` / `BayarBanyakAsync` dan `PiutangBelumLunasView`. Pelunasan banyak nota pasien untuk satu akun piutang: `bayar_piutang`, `piutang_pasien` (status Lunas bila sisa ≤ 1) dan `detail_piutang_pasien`, jurnal per nota, dalam satu transaksi (sisa berubah atau melebihi → semua batal). Beda dari Java: sisa dibaca dari akun piutang saja (Java mengurangkan cicilan lagi dari sisa yang sudah berkurang), tanggal bayar dipilih di layar. Belum: Lebih Bayar Piutang (pemasukan lain otomatis dari nilai paket kapitasi), status `penagihan_piutang`, dan cetak. Hutang Obat/Non Medis/Aset/Dapur: pembayaran sudah ada di layar Bayar Pesan masing-masing (`BayarPemesananRepository`); sisanya hanya Host-to-Host Mandiri (bridging) dan `bukti_pemesanan` (berkas). Uji: suite `PIUTANG_MASSAL`.

Pembaruan retur jual nota racikan (`DlgReturJual`): `ReturJualRepository` tidak lagi menolak nota yang punya `obat_racikan_jual`. Sama seperti Java, bahan racikan diretur per baris `detailjual` (stok, batch, riwayat, jurnal) dan data racikannya tidak diubah. Batasan lama tetap: hanya Jual Bebas lunas tanpa PPN, ongkir, diskon, tambahan, embalase atau tuslah. Diuji di suite `RACIKAN_JUAL`.

Pembaruan Piutang Peminjaman Uang (`KeuanganPiutangPeminjamanUang`, `...BelumLunas`, `KeuanganBayarPiutangPeminjamanUang`; tile `btnPiutangLainLain`, `btnPiutangPeminjamanUangBelumLunas`, `btnBayarPiutangLainLain`, sebelumnya hanya laporan): dikerjakan di `PiutangUangService` dan `PiutangUangView` (tiga tab). Pinjaman menulis `piutang_lainlain` dengan jurnal debet rekening peminjam, kredit akun bayar; pelunasan satu atau banyak nota menulis `bayar_piutang_lainlain` dengan jurnal kebalikannya (lunas bila sisa ≤ 1). Beda dari Java: pinjaman yang sudah dicicil tidak bisa dihapus, bayar tidak boleh melebihi sisa, batal memakai jurnal asal, jurnal batal pinjaman memakai nota yang dihapus (Java memakai isi kotak No. Nota), bayar banyak nota memakai keterangan jurnal yang sama dengan bayar tunggal. Belum: cetak. Uji: suite `PIUTANG_UANG`.

Pembaruan klik dua kali Registrasi (`DlgReg.tbPetugas`): aksi per kolom di `RegistrasiView.KlikGanda.cs` (No. Reg → Kamar Inap, No. Rawat → Tindakan Ralan, Tanggal → Pemberian Obat, Jam → Periksa Lab, Kode Dokter → Rujukan Masuk, Dokter Dituju → cetak bukti register). Kolom Pasien sama seperti Java: tidak ada aksi klik dua kali.

Pembaruan Penagihan Piutang Pasien (`KeuanganPenagihanPiutangPasien`, `KeuanganCariPenagihanPiutangPasien`; tile `btnPenagihanPiutangPasien`, hak `penagihan_piutang_pasien`, sebelumnya hanya laporan): dikerjakan di `PenagihanPiutangService` dan `PenagihanPiutangView`. Susun tagihan per penjamin (`penagihan_piutang` + `detail_penagihan_piutang`), daftar dan rincian, ubah status, hapus (hanya Admin Utama, seperti Java). Pelunasan banyak nota di Piutang Belum Lunas kini memperbarui status tagihan yang memuat nota itu (Java hanya lewat menu Verifikasi). Beda dari Java: pasien tanpa nota atau perusahaan tetap tampil, satu no. rawat satu baris, sisa dibaca ulang saat simpan. Belum: cetak surat tagihan, bukti tagihan (`bukti_penagihan_piutang`, berkas), dan menu Verifikasi. Uji: suite `PENAGIHAN_PIUTANG` dan `PIUTANG_MASSAL`.

Pembaruan Inventaris Aset (`InventarisBarang`, `InventarisKoleksi`, `InventarisSirkulasi`, `InventarisPermintaanPerbaikan`, `InventarisPerbaikan`, `InventarisPemeliharaan`; sebelumnya hanya laporan): enam tile menjadi form tambah/ubah/hapus di `MenuGAsetSpecs`, dengan status barang mengikuti Java (Dipinjam, Perbaikan, Ada, Rusak) dan aksi Kembalikan serta Hapus Permintaan. Beda dari Java: satu transaksi, data yang masih dipakai tidak bisa dihapus, tanggal kembali kosong disimpan NULL, barang harus 'Ada' saat dipinjam, permintaan perbaikan untuk barang dipinjam ditolak. Belum: cetak (termasuk label/barcode inventaris) dan gambar barang. Uji: suite `INVENTARIS_ASET`.

Pembaruan sisa Inventaris Aset: `PengajuanInventaris` (form dengan Setujui/Tolak, hanya Admin Utama atau P.J. terkait), `InventarisSirkulasiCSSD` (`CssdSirkulasiView`: ambil, sterilisasi, kembali), serta `InventarisPembelian`, `InventarisPemesanan`, `InventarisHibah` beserta pembatalannya (`AsetPengadaanService`, `AsetPengadaanView`). Jurnal: debet akun aset (+ PPN Masukan), kredit kas / hutang aset / pendapatan hibah. Suplier diambil dari `inventaris_suplier` sesuai FK. Beda dari Java: satu transaksi, batal memakai jurnal asal, penerimaan yang sudah dibayar/titip faktur tidak bisa dibatalkan, CSSD yang sudah diproses tidak bisa dihapus. Belum: cetak, berkas bukti penerimaan (`inventaris_bukti_pemesanan`). Uji: suite `PENGADAAN_ASET`.

Pembaruan UTD: `UTDDonor`, `UTDCekalDarah`, `UTDPemisahanDarah` (`UtdDonorView`, `UtdService`), `UTDMedisRusak`, `UTDPenunjangRusak` (`UtdRusakView`), dan `UTDStokDarah` (form `MasterSpec`). Beda dari Java: satu transaksi; stok BHP UTD tidak boleh minus; donasi dengan uji saring reaktif tidak bisa dipisah menjadi komponen (dasar: WHO, *Screening donated blood for transfusion-transmissible infections*, 2009: darah reaktif tidak dipakai); donor yang sudah dipisah/dicekal dan kantong yang sudah diambil tidak bisa dihapus; status Diambil hanya lewat penyerahan. Seperti Java, pencekalan tidak otomatis memusnahkan kantong; layar memperingatkan bila masih ada. Belum: cetak. Uji: suite `UTD`.

Pembaruan Penyerahan Darah: `UTDPenyerahanDarah` dan verifikasi/batal `UTDCariPenyerahanDarah` (`UtdPenyerahanService`, `UtdPenyerahanView`). Seperti Java: jurnal sebesar jumlah harga kantong (PPN hanya di nota), verifikasi kasir menurut `set_nota`. Beda dari Java: satu transaksi; kantong kadaluarsa atau dari donor yang dicekal ditolak (dasar: WHO, darah kadaluarsa/reaktif tidak ditransfusikan); stok BHP tidak boleh minus; batal memakai jurnal asal.

Pembaruan batch penutup celah (22 Desember 2026). Beda yang disengaja dari Java:

- Data rujukan dan "Data Sampah" (`ReferensiTerkait`): hapus permanen ditolak bila data masih dirujuk tabel lain (Java ikut menghapus lewat CASCADE).
- Batal transaksi gudang farmasi (`FarmasiBatalService`): faktur yang sudah diretur atau dibayar ditolak, dan stok tidak boleh minus.
- Batal keuangan: jurnal dibalik dari jurnal aslinya (`JurnalPoster.BalikAsync`), bukan disusun ulang dari `set_akun` saat ini. Piutang jasa perusahaan yang sudah dicicil tidak bisa dihapus. Status faktur titip dihitung dari pembayarannya. Uraian jurnal bayar pesanan toko "BARANG TOKO" (Java: "BARANG NON MEDIS").
- Pembayaran JM lewat Host-to-Host Bank Mandiri dibatalkan di Khanza, bukan di sini.
- Hapus riwayat login hanya untuk Admin Utama.
- Perpustakaan: masa berlaku anggota, batas pinjam, dan ketersediaan eksemplar diperiksa; pinjaman yang belum kembali tidak bisa dihapus.
- Booking MCU perusahaan: registrasi mengikuti aturan registrasi Gramedika (termasuk kuota jadwal dokter bila diaktifkan) dengan biaya registrasi 0 seperti Khanza. Nomor booking dari konfirmasi pasien baru memuat tanggal (`MCUyyyyMMdd0001`) karena nomor Khanza berulang antar tanggal.

Yang sengaja belum dibuat:

- Bridging (BPJS/PCare, Apotek BPJS, SatuSehat, Inhealth, bank, LIS, PACS, Dukcapil): butuh layanan luar, sebagian memindahkan uang.
- Unggah bukti (`bukti_*`): berkasnya diunggah lewat web Khanza.
- `RMPelaporanEfekSampingObat`: tidak pernah dibuka dari mana pun di Java.
- Hapus baris `bayar_*` di `DlgKasirRalan`: hanya lewat "Hapus Semua", yang menghapus seluruh kunjungan beserta data tagihan dan medisnya. Menunggu keputusan pemilik.

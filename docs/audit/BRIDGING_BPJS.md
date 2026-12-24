# Bridging BPJS dan Dukcapil

Status 23 Desember 2026. Kode: `src/SimrsGramedika.Data/Bridging`, layar: `Modules/Bridging/BpjsView.cs` (baca) dan `SepView.cs` (SEP) dan `SuratBpjsView.cs` (surat kontrol, SPRI). SATUSEHAT tidak dibuat di sini karena dikirim layanan Rust milik pemilik.

**Belum pernah dicoba ke server BPJS atau Dukcapil asli.** Uji memakai server tiruan dan data sintetis. Tanda tangan dan dekripsi dicocokkan dengan keluaran kelas Java Khanza (`ApiBPJSLZString`, `ApiBPJSEnc`).

## Kredensial

Khanza memakai kredensial milik rumah sakit sendiri yang diterbitkan BPJS atau Dukcapil, bukan kredensial bersama Khanza. Nilainya ada di `setting/database.xml` tiap komputer, terenkripsi AES dengan kunci yang sama untuk semua pemasangan dan tertulis di source publik. Siapa pun yang memegang berkas itu bisa membukanya, jadi berkasnya harus dijaga seperti kata sandi.

Gramedika membacanya dari impor `database.xml` di Pengaturan Koneksi, lalu menyimpannya di profil pengguna (DPAPI di Windows). Tidak ada nilai di repo.

| Layanan | Kunci |
|---|---|
| VClaim | `URLAPIBPJS`, `CONSIDAPIBPJS`, `SECRETKEYAPIBPJS`, `USERKEYAPIBPJS` |
| HFIS / Mobile JKN | `URLAPIMOBILEJKN`, `CONSIDAPIMOBILEJKN`, `SECRETKEYAPIMOBILEJKN`, `USERKEYAPIMOBILEJKN` |
| Dukcapil | `URLDUKCAPIL`, `USERDUKCAPIL`, `PASSDUKCAPIL`, `IPUSERDUKCAPIL` |

## Yang sudah ada

- 36 tile Menu L hanya baca, termasuk Cek Nomor SEP (`BpjsSpecs.Tiles`): cek peserta lewat NIK dan kartu, rujukan PCare dan RS, histori pelayanan, referensi VClaim, potensi PRB, Jasa Raharja, SEP internal, finger print, dan referensi HFIS.
- Form Pasien: klik kanan pada No. KTP atau No. Peserta untuk cek ke BPJS atau Dukcapil, seperti `jPopupMenu2` di `DlgPasien`.

- Data Bridging SEP VClaim (`SepView`, `SepService`, dari `BPJSDataSEP`): terbit, ganti, hapus, hapus SEP internal, tanggal pulang, pengajuan dan aproval backdate/finger, status finger, ambil SEP di VClaim, cetak daftar, dan Print SEP Model 1. Dibuka dari Menu L atau klik kanan pasien, SEP BPJS.

- Surat Kontrol VClaim dan Surat PRI VClaim (`SuratBpjsView`, `SuratBpjsService`, dari `BPJSSuratKontrol` dan `BPJSSPRI`): terbit, ganti, hapus, form PRB, poli dan jadwal dokter dari BPJS, cetak surat dan daftar, serta booking registrasi bila `JADIKANBOOKINGSURATKONTROLAPIBPJS=yes`. Dibuka dari Menu L, klik kanan data SEP, atau klik kanan pasien, Surat Kontrol BPJS.

- Data Rujukan Keluar VClaim (`RujukanKeluarView`, `RujukanBpjsService`): terbit (di Khanza dari layar SEP), ganti, hapus, cetak surat dan daftar.
- Program PRB di VClaim (`PrbView`, `PrbService`): terbit, ganti, hapus, obat PRB, cetak surat dan daftar. Keduanya juga dibuka dari klik kanan data SEP; rujukan keluar dari klik kanan pasien.

- Mapping Poli VClaim dan Mapping Dokter DPJP VClaim (`MappingBpjsView`), Rujukan Khusus VClaim (`RujukanKhususView`, juga dari Data Rujukan Keluar), Monitoring Verifikasi Klaim (`MonitoringKlaimView`).

- Antrean Mobile JKN: Antrean Per Tanggal, Task ID, Referensi Pendaftaran, dan Batal Pendaftaran (`MobileJknView`); Referensi Kamar Aplicare.
- Ketersediaan Kamar Aplicare (`AplicareKamarView`): simpan, ganti, hapus, hitung dari kamar. Buat, ubah, dan hapus dikirim ke Aplicare; perubahan lokal hanya disimpan bila diterima.

## Kemenkes, ICare, dan INA-CBG

- Sisrute: referensi faskes, alasan, diagnosa; rujukan masuk (lihat dan jawab); rujukan keluar (kirim, ganti, batal).
- SIRANAP: ketersediaan kamar. ICare: riwayat perawatan dibuka di peramban.
- INA-CBG: Coder NIK dan tiga menu Klaim Baru, yang membuka `webapps/inacbg` di peramban seperti Khanza.

Perbedaan dari Khanza dan yang belum ada:

- Perubahan lokal hanya disimpan bila server Kemenkes menerima. Sertifikat TLS diperiksa.
- Rujukan masuk belum punya tombol Registrasi dan cetak; rujukan keluar belum punya cetak surat.
- SIRANAP: urutan kode di alamat hapus di Khanza tidak seragam; yang dipakai di sini kelas lalu ruang. Rumus `terpakai` mengikuti Khanza apa adanya.
- Klaim INA-CBG membawa akun HYBRIDWEB di alamat, sama dengan Khanza, sehingga bisa tersimpan di riwayat peramban.
- Smart Klaim BPJS (mapping dan kirim FHIR) belum dibuat.
- Semuanya baru diuji dengan server tiruan.

## SEP: supaya tidak ganda atau hilang

1. Data dicoba simpan ke `bridging_sep` lalu dibatalkan. Bila database menolak, BPJS tidak dihubungi.
2. Satu kartu diproses satu komputer pada satu waktu (named lock MySQL). Komputer yang memakai Khanza Java tidak ikut lock ini.
3. Bila jawaban BPJS tidak diterima atau tidak terbaca, histori pelayanan diperiksa. SEP yang ternyata terbit disebut nomornya dan harus disimpan lewat Ambil SEP di VClaim. Tekan Simpan berikutnya memeriksa histori dulu. Catatan ini hanya diingat selama aplikasi terbuka; setelah aplikasi ditutup, penolakan ganda bergantung pada BPJS.
4. Bila SEP terbit tetapi penyimpanan gagal, nomornya ditampilkan di dialog.
5. Ganti, hapus, dan tanggal pulang dijalankan di transaksi lokal yang baru disahkan sesudah BPJS menerima.

Bila `ADDANTRIANAPIMOBILEJKN=yes` di `database.xml`, antrean onsite Mobile JKN dikirim sebelum SEP rawat jalan, sama dengan Khanza. Bila antrean gagal, SEP tidak diterbitkan.

## Perbedaan dari Khanza

- Sertifikat TLS diperiksa. Khanza menerima sertifikat apa pun, sehingga kredensial dan data pasien bisa disadap.
- Kredensial, NIK, dan isi jawaban tidak ditulis ke log. Khanza mencetaknya ke konsol.
- Cek yang gagal tidak mengosongkan form Pasien; hanya nilai yang diberikan server yang mengisi isian. Khanza menimpa dengan teks kosong.
- NIK harus 16 angka sebelum server dihubungi.
- Server dihubungi saat Tampilkan ditekan, tidak saat layar dibuka.
- Tab PCare dan RS pada Tanggal Rujukan, serta rawat inap dan jalan pada DPJP, digabung dengan kolom pembeda.
- SEP, Ganti: Khanza menyimpan Eksekutif, COB, Katarak, dan Suplesi sebagai "0"/"1" ke kolom enum, sehingga "1" terbaca "0. Tidak" dan "0" menjadi kosong. Di sini nilainya disimpan utuh.
- SEP, menu finger: di Khanza label Aproval dan Pengajuan SEP Finger tertukar alamatnya. Di sini label sesuai alamat.
- SEP, batas ganda memakai No. Kartu di form. Khanza memakai variabel yang kosong bila layar dibuka dari Menu Utama.
- SEP, Simpan ditolak bila isian berasal dari SEP yang sudah ada.
- SEP, Ambil SEP di VClaim menolak nomor milik peserta lain, dan juga mencatat rujukan masuk.
- SEP, tombol Histori Pelayanan mengisi No. Rujukan dengan No. SEP; Khanza memakai sel yang diklik.
- Surat kontrol dan SPRI: simpan lokal dicoba dulu sebelum BPJS dihubungi. Bila jawaban tidak diterima, daftar rencana kontrol di BPJS diperiksa dan nomor yang belum tercatat bisa disimpan ke SIMRS. Khanza tidak memeriksa. Nama isian jawaban daftar itu (`noSuratKontrol`, `jnsKontrol`, `tglRencanaKontrol`) belum dibuktikan ke server asli.
- Surat kontrol dan SPRI: Hapus minta konfirmasi; Khanza langsung menghapus.
- Form PRB: nilai harus angka paling banyak 5 huruf sebelum dikirim. Bila Status PRB kosong, isian PRB tidak disimpan.
- Rujukan keluar: Ganti menyimpan juga Tgl. Rujukan dan memperbarui tujuan di catatan rujukan; Khanza tidak. Bila jawaban simpan tidak diterima, daftar rujukan keluar di BPJS diperiksa (nama isiannya belum dibuktikan ke server asli).
- PRB: program tidak bisa diganti sesudah terbit karena tidak dikirim pada Update. Obat dipilih satu per satu, tanggal Tgl.SRB hanya disimpan lokal. Bila jawaban simpan tidak diterima tidak ada pemeriksaan otomatis; petugas memeriksa di VClaim.
- Cetak surat rujukan dan rujuk balik memuat isi laporan Khanza, tata letaknya tidak sama persis.
- Rujukan khusus: hanya untuk No.Rujukan yang ada di Data Rujukan Keluar (dicek sebelum dikirim ke BPJS); tanpa prosedur dikirim daftar kosong (Khanza mengirim JSON tidak sah); Hapus juga membuang baris utamanya (Khanza menyisakannya).
- Mapping: satu kode poli VClaim hanya untuk satu unit RS, ditolak dengan pesan sebelum menyentuh database.
- Pembagian dengan service Rust (`bridging-rust`): antrean, task ID, dan pembatalan dikirim Rust. Tombol Batal di sini hanya menulis `referensi_mobilejkn_bpjs_batal` berstatus `Belum`. Untuk Aplicare, Rust hanya mengirim `update` (tiap 15 menit); buat dan hapus kamar dikirim dari layar ini.
- Antrean Per Tanggal menampilkan satu tanggal per pencarian; Task ID dibatasi 500 kunjungan.
- Antrean memakai jadwal pada tanggal SEP; Khanza memakai hari ini.
- Klaim Jasa Raharja: Khanza mengisi 19 nilai untuk 18 judul kolom sehingga isinya bergeser sejak Diagnosa. Di sini kolom Poli diberi judul sendiri.

## Apotek, PCare, Inhealth, mapping, dan layar lain

Semua tile menu L di luar SATUSEHAT sudah membuka layar. Sebagian layarnya lebih sempit dari Khanza:

- PCare: yang dikirim hanya pendaftaran (simpan dan hapus), kegiatan kelompok beserta pesertanya, dan penghapusan obat serta tindakan. Kunjungan, rujukan, dan penambahan obat atau tindakan belum dikirim. Cek Kartu hanya mengecek; di Khanza bisa langsung mendaftarkan.
- Pendaftaran PCare yang berhasil dicatat lokal; Khanza juga menulis antrean Mobile JKN FKTP, di sini tidak.
- Hapus obat dan tindakan PCare hanya membatalkan di PCare dan catatan PCare lokal. Stok, tagihan, dan jurnal dibatalkan dari layar asalnya; Khanza membatalkannya sekaligus.
- Obat ApOL dan Permintaan Resep Iterasi hanya melihat. Kirim resep ke Apotek Online belum ada.
- Pasien Corona dan Diagnosa Corona hanya melihat data lokal, tanpa input dan tanpa kirim ke Kemenkes. Perawatan Corona bisa diisi.
- Reklasifikasi Ralan dan Ranap merangkum tabel `billing`, jadi hanya kunjungan yang tagihannya sudah diproses; kolomnya tidak sama dengan laporan Khanza.
- Cek SKDP hanya mencari nomor surat kontrol di VClaim; layar Khanza juga membuat SEP dari sana.
- Tagihan Inhealth berupa daftar dan cetak PDF.
- Rekap Keluar Duta Parking membaca database parkir terpisah (kunci `*DUTAPARKING` di database.xml). Profil yang diimpor sebelum 24 Desember 2026 harus diimpor ulang.
- Referensi TACC berasal dari daftar tetap, isinya sama dengan cache Khanza.
- Belum satu pun dicoba ke server Apotek, PCare, atau Inhealth asli; nama isian jawaban diambil dari sumber Khanza.

## Smart Klaim FHIR

Kirim menyusun JSON (10 jenis resource yang bisa dicentang) untuk diperiksa, Simpan mengirimnya. Isi dan ID resource mengikuti `SmartKlaimBPJSKirimFHIR`. Perbedaan:

- JSON dibangun sebagai objek, jadi tanda kutip dan baris baru di isian tidak merusak berkas.
- Bulan SEP dikirim benar; Khanza membuang angka 0 sehingga Oktober terkirim sebagai 1.
- Simpan minta konfirmasi, dan kirim ulang memperbarui tanggal kirim.
- Sertifikat server diperiksa; Khanza menerima sertifikat apa pun.

Resource obat, radiologi, dan laboratorium memakai mapping dan data SATUSEHAT, sama seperti Khanza. Kunci database.xml: `URLAPISMARTCLAIM`, `CONSIDAPISMARTCLAIM`, `SECRETKEYAPISMARTCLAIM`, `USERKEYAPISMARTCLAIM`. Belum dicoba ke server asli, dan isi resource obat, alat, radiologi, serta lab belum diuji dengan data (hanya query-nya yang dijalankan).

## LIS dan RIS

Data Permintaan Laboratorium Patologi Klinis, tombol Bridging LIS:

| LIS | Jalur | Kirim | Ambil hasil | Kunci database.xml |
|---|---|---|---|---|
| VANSLAB, ELIMS, SLIMS | database perantara | ya | ya | `HOST/PORT/DATABASE/USER/PAS` + nama |
| Sysmex | database (`LIS_ORDER`, `RESDT`) | ya | ya, dicocokkan nama pemeriksaan | sama, akhiran `SYSMEX` |
| SMARTLAB | database (`HisToLis*`) | ya | tidak ada di Khanza | sama, akhiran `SMARTLAB` |
| LICA | web service | ya | ya | `HOSTWSLICA`, `KEYWSLICA` |
| SOFTMEDIX | web service | ya | ya | `URLAPISOFTMEDIX`, `PRODUCT/VERSION/USERID/KEYSOFTMEDIX` |
| MEDQLAB | web service | ya | ya | `URLAPIMEDQLAB`, `CONSIDAPIMEDQLAB`, `SECRETKEYAPIMEDQLAB` |
| TERAS | halaman PHP di server web | membuka browser | membuka browser | `HOSTHYBRIDWEB`, `PORTWEB`, `HYBRIDWEB` |

Data Permintaan Radiologi, tombol Bridging RIS: RIS FUJI kirim (`order_in`) dan ambil (`order_out`, eksposi dan ekspertise), RIS Care Stream kirim (`URLCARESTREAM`). Tombol ambil Care Stream di Khanza tidak punya aksi, jadi tidak dibuat.

Perbedaan dari Khanza:

- Hasil hanya mengisi form; tersimpan sesudah Simpan. Jawaban web service tidak disimpan dulu ke `temporary_permintaan_lab`.
- Item tanpa hasil tetap tampil tetapi tidak dicentang.
- Kirim ulang ditolak pada jalur database (tabelnya tanpa kunci unik). Jalur web service mengikuti jawaban server.
- Rincian ditulis sebelum kepala order pada VANSLAB, ELIMS, SLIMS, dan Sysmex; isian dipotong sesuai lebar kolom pada tiga yang pertama.
- JSON disusun dengan benar (Khanza menyambung teks) dan sertifikat TLS diperiksa.
- RIS FUJI: Khanza mengirim nomor tanpa awalan `PR` tetapi mencari hasil dengan awalan; di sini konsisten tanpa awalan.

Belum diuji ke LIS atau RIS asli. Kolom tabel Sysmex, SMARTLAB, dan `order_in` tidak ada di repo Khanza, jadi diisi berurutan seperti Java dan hanya diuji pada tiruan. Profil yang sudah diimpor harus diimpor ulang. Gambar Orthanc belum dibuat.

## Belum ada

- SATUSEHAT: dikerjakan service Rust terpisah.

- Tile Cek NIK, Cek No.Kartu, dan empat tile cek rujukan di Khanza juga bisa menerbitkan SEP. Di sini tile itu hanya mengecek; SEP diterbitkan dari Data Bridging SEP VClaim.
- Print SEP Model 2 sampai 4, dan menu di layar SEP untuk SEP Apotek.
- Setelah tanggal pulang, Khanza menawarkan membuka Kamar Inap; di sini hanya pesan pengingat.
- Ubah jadwal HFIS.
- Dukcapil Jakarta, yang mengirim kata sandi di alamat URL.

## Urutan berikutnya

1. Coba layar baca dengan kredensial rumah sakit (perlu persetujuan pemilik sistem), mulai dari referensi poli.
2. Coba SEP di lingkungan uji (development) BPJS sebelum dipakai untuk pasien.
3. Sisa menu VClaim di layar SEP (SEP Apotek, klaim Jasa Raharja perlu kredensial).
4. Antrean Mobile JKN dan task ID tetap dikirim service Rust; jangan dibuat ulang di sini. Service Java yang masih berjalan harus dimatikan per modul agar tidak mengirim ganda ([recon](BRIDGING_RECON.md)).
5. Lengkapi PCare (kunjungan dan rujukan) dan kirim resep Apotek Online bila rumah sakit memakainya.

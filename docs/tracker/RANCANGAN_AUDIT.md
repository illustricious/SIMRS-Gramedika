# Rancangan audit item non-tile

Tracker menghitung setiap tombol, pilihan klik kanan dan jendela di source Java, sehingga angkanya belasan ribu. Memeriksa satu per satu tidak efisien. [AUDIT_OTOMATIS.md](AUDIT_OTOMATIS.md) memilahnya; jalankan ulang dengan `node tools/audit-otomatis.mjs` setelah `tracker.mjs` dan `peta-fungsi.mjs`. Hook commit dan CI belum menjalankannya.

## Arti kelompok

| Kelompok | Dasar | Tidak membuktikan |
|---|---|---|
| sudah dinilai manual | status di `status.json` | - |
| tercakup mesin layar | jendela dibuka tile berlayar generik dan mesinnya punya tombol itu | filter, kolom dan isi sama dengan Java |
| indikasi ada | Gramedika menulis tabel yang sama untuk aksi itu | validasi, izin, jurnal; alurnya bisa berbeda |
| indikasi sebagian / kurang | sebagian atau seluruh tabel tidak ditulis | cukup dapat dipercaya sebagai celah, tetap analisis statis |
| cek manual | tidak bisa disimpulkan otomatis, termasuk semua cetak di luar status manual | - |
| prioritas rendah | urutan tabel, grafik, bridging | - |

Simpan/ubah/hapus dikenali dari nama kontrol `BtnSimpan`, `BtnEdit`, `BtnHapus`. Tombol bernama lain masuk cek manual.

## Urutan kerja manual

1. Kasir Ralan, IGD, Kamar Inap, Pasien, lalu Billing, Resep, Lab dan Radiologi (daftar di laporan).
2. Untuk tiap jendela: kelompokkan menu yang membuka layar sama, periksa sekali, lalu catat per ID di `status.json` dengan bukti.
3. "Selesai" hanya bila validasi, izin, jurnal dan cetak sudah diperiksa.
4. Item di luar alur inti diperiksa saat modulnya dikerjakan.

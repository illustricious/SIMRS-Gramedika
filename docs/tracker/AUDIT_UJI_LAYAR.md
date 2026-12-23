# Uji otomatis semua layar (23 Desember 2026)

```powershell
powershell -ExecutionPolicy Bypass -File tools\klik-headless.ps1 -SemuaLayar
```

Membuka setiap tile Menu Utama sebagai Admin Utama pada skema Khanza kosong, menekan tombol Cari/Tampilkan/Semua/Refresh
dan membuka tiap tab, lalu mencatat pengecualian dan pesan merah. Kira-kira 12 menit. Rincian: [uji-semua-layar.tsv](uji-semua-layar.tsv).

| Hasil | Tile |
|---|---:|
| Terbuka tanpa error | 1.029 |
| Butuh pengaturan atau tabel tambahan di database uji | 4 |
| Kategori L, memang belum dibuat (ditunda) | 183 |
| **Jumlah** | **1.216** |

## Temuan yang diperbaiki

- Data Petugas (`btnPegawai`): setiap memuat daftar, menyimpan, atau menonaktifkan petugas memunculkan "Object reference not set".

## Butuh setelan

- Penjualan farmasi: pengaturan Jual Bebas.
- Pasien dan Kelahiran Bayi: `set_urut_no_rkm_medis`.
- Kepemilikan Rumah Dankes: `docs/audit/menu_t_kepemilikan_rumah.sql`.

Keempatnya belum diuji lebih jauh daripada pesan tersebut.

## Yang tidak dibuktikan uji ini

Database kosong: isi data, hitungan, jurnal, hak akses selain Admin Utama, cetakan, serta tombol simpan, ubah dan hapus tidak
diuji di sini. Sebagian tombol simpan dan hapus diuji oleh tes fixture (`tools\uji-fixture.ps1`). Ini bukan audit kesetaraan
dengan Java; status resmi per item tetap di `status.json`.

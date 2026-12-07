# Audit Presensi Pegawai

## Migrasi native tahap awal - 5 Desember 2026

Menu **Presensi Pegawai** membuka pratinjau C# yang mengikuti struktur `webapps/presensi`: tab Input Presensi, Presensi Datang, Presensi Pulang, dan Cari Presensi. Form input menampilkan area kamera, pilihan jam masuk departemen, nomor kartu, serta tombol Ambil Foto, Simpan, dan Kosong. Tab daftar menampilkan kolom seperti tabel PHP.

Ini pratinjau visual saja: belum membaca atau menulis database; tombol aksi, kamera, dan pencarian masih nonaktif. Portal `webapps/presensi` tetap menjadi jalur operasional. Form Java memindai barcode kartu, mengambil foto dengan kamera, menilai keterlambatan dari jadwal dan `set_keterlambatan`, menyimpan status sementara, lalu memindahkannya ke `rekap_presensi` saat pulang.

Build test project berhasil dengan 0 error; warning yang tersisa berasal dari bagian XAML dan tes lain. Fixture MariaDB, klik UI, kamera, pemindaian barcode, cetak laporan, dan penggunaan bersama Java belum diuji.

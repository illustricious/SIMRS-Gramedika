# Dashboard Perjalanan Pasien — 9 Desember 2026

Dashboard **Perjalanan Pasien** ditambahkan ke menu atas Informasi → Dashboard. Isinya kunjungan Rawat Jalan tanggal server hari ini dan kunjungan Rawat Inap yang masih memiliki kamar aktif (`kamar_inap.stts_pulang='-'`). Data diperbarui otomatis tiap 10 detik dan layar hanya baca.

Indikator mengambil sumber berikut:

- Jenis rawat, tanggal/jam daftar, status kunjungan dan pembayaran: `reg_periksa`.
- Pasien, poli, dokter dan kamar/bangsal aktif: `pasien`, `poliklinik`, `dokter`, `kamar_inap`, `kamar`, `bangsal`.
- Catatan klinis: keberadaan pemeriksaan di `pemeriksaan_ralan` atau `pemeriksaan_ranap`.
- Order laboratorium: jumlah header dari `permintaan_lab`, `permintaan_labpa`, dan `permintaan_labmb`; yang belum memiliki tanggal hasil ditandai “belum hasil”.
- Radiologi: jumlah `permintaan_radiologi`; order tanpa tanggal hasil ditandai “belum hasil”.
- Farmasi: jumlah `resep_obat`; tanggal penyerahan nol ditandai “belum diserahkan”.

Ini ringkasan administratif dari kolom yang tersimpan, bukan penentu bahwa pelayanan klinis telah selesai atau hasil sudah diverifikasi. Petugas tetap membuka modul terkait untuk meninjau rincian dan mengonfirmasi tindak lanjut. Menu hanya ditampilkan bagi pengguna yang dapat melihat tile Registrasi. Query membaca data; tidak ada perubahan status atau penulisan ke database.

Build Debug UI berhasil. Belum diuji pada fixture sintetis, klik UI, atau data operasional; indikator tanggal nol dan perilaku tabel tetap perlu diverifikasi terhadap versi database Khanza yang dipakai.

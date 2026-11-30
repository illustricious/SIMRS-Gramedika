# Rancangan rilis v0.4.0

- Jalankan **Actions → Build installers → Run workflow** dengan versi `0.4.0-rc.1` untuk menghasilkan paket kandidat. Tag alpha bertimestamp `v0.4.0-alpha.yyyyMMddHHmm` memublikasikan paket beserta SHA-256 setelah paket kandidat lolos uji dan pemilik menyetujui publikasi.
- Windows x64 memakai Setup EXE Inno Setup. Aplikasi dipaketkan sebagai satu EXE dan memakai [.NET 10 Runtime Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0#runtime-10.0) yang dipasang terpisah.
- Debian/Ubuntu amd64 memakai `.deb`. macOS memakai dua `.dmg`, untuk Intel x64 dan Apple Silicon arm64. Paket Linux dan macOS sudah membawa runtime. DMG dari CI memakai tanda tangan ad hoc dan belum dinotarisasi Apple.
- Uji pemasangan baru, peningkatan versi, pembukaan aplikasi, serta penghapusan paket pada target masing-masing. Periksa bahwa profil koneksi dan tema tetap terbaca setelah peningkatan versi. Gunakan database sintetis untuk login dan uji migrasi.
- Sebelum tag final, selaraskan versi proyek serta catatan rilis. Sebutkan migrasi SQL yang wajib dipasang, termasuk billing parsial, dan batas cakupan fitur.

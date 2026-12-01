# Runbook: jalankan, build, tes, release

Semua perintah dari folder repo `SimrsGramedika`. Prasyarat: .NET SDK 10, Windows 10/11 (atau Linux Debian/Ubuntu).

## Koneksi database

Aplikasi menyimpan profil koneksi dan tema di folder data pengguna `SimrsGramedika`. Di Windows lokasinya `%APPDATA%\SimrsGramedika`, dan `database.settings.json` dienkripsi oleh DPAPI untuk akun Windows yang menyimpan. Profil teks lama di folder tersebut dimigrasikan saat dibaca. Di Linux dan macOS, profil disimpan sebagai JSON dengan izin baca dan tulis untuk pemilik. Hapus atau ubah nama folder `SimrsGramedika` saat aplikasi tertutup untuk mereset pengaturan lokal. Untuk lingkungan uji, `SIMRS_CONFIG_DIR` dapat mengganti lokasi tersebut.

Di jendela **Koneksi Database**, aktifkan **billing parsial rawat jalan** pada profil bila diperlukan; bawaan mati. Samakan opsi ini dengan konfigurasi Khanza pada setiap komputer. Pilih **Impor database.xml** untuk mengisi draf profil dari berkas Java Properties Khanza. Aplikasi membaca kolom koneksi dan pilihan yang didukung. Periksa isian, lalu pilih **Simpan & Gunakan**. Pemetaan meliputi alamat web, opsi farmasi, tanggal mundur dan nomor registrasi. Properti tambahan termasuk kredensial bridging disimpan pada profil lokal; kolom terenkripsi yang dikenal didekripsi mengikuti sumber Khanza. Nilai tidak ditampilkan di formulir. Di Windows seluruh profil dilindungi DPAPI; di Linux/macOS disimpan sebagai JSON dengan izin khusus pemilik. Aplikasi bridging terpisah belum terhubung ke profil ini.

Di macOS, menu Program, Presensi, Informasi, Anjungan & Antrian, Bantuan dan Tema berada pada menu bar sistem. Jendela memakai kontrol native macOS. Baris pintasan layanan tetap berada di dalam aplikasi.

Pilihan tema Biru, Hijau, Pink, dan Gelap tersedia di kanan atas layar login. Tema langsung diterapkan dan disimpan untuk layar utama serta pembukaan berikutnya. Pada jendela sempit, foto disembunyikan dan pemilih tema tetap tersedia.

Untuk pengembangan, `DatabaseSettings.Load()` juga membaca variabel lingkungan `SIMRS_DB_HOST`, `SIMRS_DB_PORT`, `SIMRS_DB_NAME`, `SIMRS_DB_USER`, `SIMRS_DB_PASSWORD`. Pengaturan tersimpan didahulukan. Akun dev dan data dummy lama dicatat di [04-HISTORY.md](04-HISTORY.md) (bagian "MULAI DARI SINI"). Jangan arahkan pengembangan ke database produksi.

Login memakai akun Khanza (`user`/`petugas`). Hak akses menentukan tile yang tampil.

## Jalankan, build, tes

```powershell
dotnet run --project src\SimrsGramedika.UI\SimrsGramedika.UI.csproj
dotnet build
dotnet test
```

- Matikan instance aplikasi yang masih berjalan sebelum build ulang, kalau tidak DLL terkunci: `Get-Process SimrsGramedika.UI | Stop-Process -Force`.
- Tes integrasi ke database nyata melewati diri sendiri bila DB tidak terjangkau (return, bukan gagal). Satu tes billing ranap selalu dilewati tanpa DB.
- Tes layar (`MenuCScreensTests`) membangun semua layar dalam Avalonia headless. Variabel opsional: `SIMRS_DB_SMOKE=1` memuat data juga, `SIMRS_SCREENSHOT_DIR=<folder>` menyimpan PNG per layar. Layar menu baru **wajib** ditambahkan ke tes ini.

## Skrip tes fixture

```powershell
powershell -ExecutionPolicy Bypass -File tools\uji-fixture.ps1
```

Skrip membuat MariaDB sementara di `127.0.0.1:33177` berisi struktur dari `schema_sik.sql` tanpa data rumah sakit, menjalankan suite fixture registrasi, validasi resep, jurnal penunjang, resep pulang, formulir rekam medis, cek tagihan dan alur penunjang rawat jalan, kemudian tiga belas suite pada skema penuh (antrean, diagnosa, kasir farmasi, pasien, pulang, tindakan rawat jalan, rawat inap, rujukan, tindakan rawat inap, kunci tanggal, rawat gabung, operasi, piutang), lalu seluruh tes tanpa database. Server dan datanya dihapus setelah selesai. Skrip berhenti bila port sudah dipakai, dan memakai folder konfigurasi kosong agar profil koneksi tersimpan tidak dibaca.

MariaDB portabel: skrip mengekstrak `dist\mariadb-test-11.4.8.zip` (tidak di git) ke folder TEMP, atau beri `-MariaDb <folder berisi bin\mariadbd.exe>`. Fixture baru ditambahkan ke daftar tabel dan filter di skrip.

## Uji klik headless

`tools\klik-headless.ps1` menjalankan tes sementara `ZzSementaraKlikTests` pada MariaDB sementara. Cara dan contohnya di [handover 15](15-HANDOVER-AGEN-LAIN.md#uji-klik-headless).

## Exe tunggal lokal (portabel)

```powershell
$v = "0.3.5-alpha.$(Get-Date -Format yyyyMMddHHmm)"
dotnet publish src\SimrsGramedika.UI -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none -p:DebugSymbols=false -p:Version=$v -o dist\single-win-x64 `
  -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1
```

Hasilnya `SimrsGramedika.UI.exe` (sekitar 59 MB, .NET sudah termasuk) dan satu folder `LatoFont`. Exe berjalan sendiri tanpa folder itu. Ganti nama menjadi `SIMRS-Gramedika-<versi>-win-x64-single.exe`. Folder `dist/` di-gitignore. Pada mesin pengembang ini set `$env:MSBuildEnableWorkloadResolver = 'false'` sebelum build. Pemilik pernah meminta build lama dibersihkan (27 November, dipindah ke Recycle Bin); hapus hanya bila diminta. Exe hanya diunggah sebagai aset Release GitHub bila pemilik proyek memintanya (`gh release create ... --prerelease`), tidak pernah di-commit ke repo.

## Installer (Windows/Linux/macOS)

Lihat `installer/README.md`. Windows lokal: `powershell -ExecutionPolicy Bypass -File installer\build-installers.ps1 -Only win -Arch x64` (butuh Inno Setup 6, `winget install JRSoftware.InnoSetup`). Keluaran ke `dist\`.

## Versi dan release

- Versi dasar di `src/SimrsGramedika.UI/SimrsGramedika.UI.csproj` (`<Version>0.3.5-alpha</Version>`). Build alpha menambah stempel waktu: `0.3.5-alpha.yyyyMMddHHmm`.
- Seri alpha 0.1.5, 0.2.0, 0.2.5, dan 0.3.5 dibuild lokal. `.github/workflows/release.yml` mengecualikan tag `v0.1.5-alpha.*`, `v0.2.0-alpha.*`, `v0.2.5-alpha.*`, dan `v0.3.5-alpha.*`. Tag `v*` lain, termasuk seri 0.3.0, memicu CI semua platform dan Release GitHub. Jalankan manual lewat Actions untuk artefak saja.
- Catatan rilis lama dan checksum disimpan lokal di `publish/release-tools/` (tidak di git).

## Langkah rilis exe tunggal (ringkas)

1. `dotnet build` dan `dotnet test` harus bersih. Matikan aplikasi yang berjalan.
2. Naikkan `<Version>` di `SimrsGramedika.UI.csproj` bila seri berubah; tambahkan pola tag baru ke pengecualian `release.yml`.
3. Publish (perintah di atas), salin ke `dist\SIMRS-Gramedika-<versi>-win-x64-single.exe`, hitung SHA-256, jalankan sebentar untuk memastikan tidak crash.
4. Update README, handover, dan tracker; `node tools/tracker.mjs`; commit dan push (tanpa exe).
5. `gh release create v<versi> <exe> --prerelease --target master --title "SIMRS Gramedika <versi>" --notes-file <catatan>`; catatan berbahasa Inggris dengan SHA-256. Hanya atas permintaan pemilik.

## Tracker fitur

Lihat `docs/tracker/README.md`. Ringkas: `node tools/tracker.mjs` (Node 22+) membaca `LegacyMenuCatalog.cs`, snapshot source Java (`java.jsonl`), kode produksi, dan `status.json`, lalu menulis ulang `fitur.tsv`, `RINGKASAN.md`, `POPUP_REGISTRASI.md`, dan `grafik-data.js`. Commit semua laporan bersama `status.json`; CI (`.github/workflows/tracker.yml`) gagal bila laporan kedaluwarsa.

- Tile berstatus otomatis **layar tersedia** bila kuncinya (`btnXxx`, tanpa membedakan huruf besar/kecil) dirutekan di kode produksi (selain katalog, peta hak akses, `DashboardIcons.cs`, dan tes). Tile Menu L otomatis **ditunda**.
- **selesai/sebagian/kurang** hanya lewat `status.json` dengan bukti (path implementasi atau tes). Layar baca-saja untuk alur yang di Java menyimpan data = sebagian.
- Snapshot Java baru: `node tools/tracker.mjs --java ..\simrs-khanza\src`.

## Jebakan lingkungan

1. **Perintah shell terlalu panjang** (`ENAMETOOLONG`) pada Windows: jangan kirim file besar lewat heredoc. Tulis lewat editor.
2. **Build gagal karena DLL terkunci** bila aplikasi atau exe hasil publish masih berjalan. Hentikan dulu.
3. **Kolom AUTO_INCREMENT diisi 0** diganti MySQL menjadi nomor urut kecuali `sql_mode` memuat `NO_AUTO_VALUE_ON_ZERO`. Penting untuk tabel lookup baru.
4. **Enum C# `.ToString()` tidak sama dengan nilai enum MySQL legacy** (mis. `"Sudah Bayar"`). Selalu petakan eksplisit (`HasConversion`).
5. **Ukuran:** folder `bin`/`obj` bisa >1,5 GB. Aman dihapus, akan dibuat ulang saat build.
6. **MariaDB lokal** bukan service Windows. Cek prosesnya sebelum bekerja bila memakai DB dev lokal.
7. Tabel yang dibutuhkan fitur baru tetapi tidak ada di DB dev: ambil `CREATE TABLE`-nya dari `docs/audit/schema_sik.sql` (struktur saja, tanpa data).

## Menjalankan fixture satu per satu

Skrip tes fixture di atas sudah menjalankan semuanya. Untuk menjalankan satu suite secara manual, buat database lokal kosong `simrs_<nama>_fixture` dari `docs/audit/schema_sik.sql` tanpa INSERT data (foreign key dimatikan saat membuat tabel; nama tabel yang berulang memakai definisi pertama), set `SIMRS_<NAMA>_FIXTURE_PORT`, lalu `dotnet test src/SimrsGramedika.Tests/SimrsGramedika.Tests.csproj -p:NuGetAudit=false -m:1`. Fixture menyisipkan data sintetis dan butuh skema kosong setiap putaran. Suite obat pulang juga butuh `docs/migrations/20261125_serah_resep_pulang.sql`.

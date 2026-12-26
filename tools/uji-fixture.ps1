# Menjalankan tes fixture pada MariaDB sementara berisi data sintetis, lalu seluruh tes.
#
#   powershell -ExecutionPolicy Bypass -File tools\uji-fixture.ps1
#   powershell -ExecutionPolicy Bypass -File tools\uji-fixture.ps1 -MariaDb C:\alat\mariadb-11.4.8-winx64
#
# MariaDB portabel (folder berisi bin\mariadbd.exe). Tanpa -MariaDb, skrip mengekstrak
# dist\mariadb-test-11.4.8.zip ke folder TEMP. Server hanya mendengar di 127.0.0.1, memakai
# data baru di dist setiap kali, dan dimatikan serta dihapus setelah selesai.
param(
    [string]$MariaDb = '',
    [int]$Port = 33177,
    [switch]$HanyaFixture
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
Set-Location $repo

if (-not $MariaDb) {
    $MariaDb = Join-Path $env:TEMP 'simrs-mariadb\mariadb-11.4.8-winx64'
    if (-not (Test-Path "$MariaDb\bin\mariadbd.exe")) {
        $zip = Join-Path $repo 'dist\mariadb-test-11.4.8.zip'
        if (-not (Test-Path $zip)) { throw 'MariaDB tidak ditemukan. Unduh paket ZIP MariaDB 11.4 untuk Windows lalu beri -MariaDb <folder>.' }
        Expand-Archive $zip -DestinationPath (Join-Path $env:TEMP 'simrs-mariadb') -Force
    }
}
$bin = Join-Path $MariaDb 'bin'
if (-not (Test-Path "$bin\mariadbd.exe")) { throw "bin\mariadbd.exe tidak ada di $MariaDb" }

# Port harus bebas, supaya skrip tidak pernah menulis ke server lain.
try { $cek = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Port); $cek.Start(); $cek.Stop() }
catch { throw "Port $Port sedang dipakai. Matikan prosesnya atau pilih -Port lain." }

$kerja = Join-Path (Join-Path $repo 'dist') ('fixture-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force "$kerja\config" | Out-Null

$schema = Get-Content docs\audit\schema_sik.sql -Raw -Encoding UTF8
$relasi = ',\s*CONSTRAINT [^\r\n]*?(?=,?\r?\n)'

# Satu database fixture berisi tabel terpilih dari skema Khanza, tanpa data.
function New-SqlFixture([string]$Nama, [string[]]$Tabel, [switch]$TanpaRelasi) {
    $sql = "DROP DATABASE IF EXISTS $Nama;`nCREATE DATABASE $Nama;`nUSE $Nama;`nSET FOREIGN_KEY_CHECKS=0;`n"
    # ranap_gabung dibaca oleh cek tagihan dan pencarian kamar, jadi selalu disertakan.
    foreach ($t in @($Tabel) + 'ranap_gabung' | Select-Object -Unique) {
        $c = [regex]::Match($schema, '(?s)CREATE TABLE `' + $t + '` \(.*?ENGINE=[^;]*;')
        if (-not $c.Success) { throw "tabel $t tidak ditemukan di schema_sik.sql" }
        $ddl = if ($TanpaRelasi) { $c.Value -replace $relasi, '' } else { $c.Value }
        $sql += $ddl + "`n"
    }
    $sql
}

function Import-Sql([string]$Sql, [string]$Nama) {
    $berkas = Join-Path $kerja "$Nama.sql"
    [IO.File]::WriteAllText($berkas, $Sql, (New-Object Text.UTF8Encoding $false))
    cmd /c "`"$bin\mariadb.exe`" --no-defaults --host=127.0.0.1 --port=$Port --user=root < `"$berkas`""
    if ($LASTEXITCODE -ne 0) { throw "gagal memuat $Nama" }
}

$sql = New-SqlFixture simrs_registrasi_fixture ('pasien reg_periksa kamar_inap billing catatan_pasien set_validasi_catatan mutasi_berkas dokter pasien_mati rujuk rawat_inap_dr periksa_lab periksa_radiologi operasi detail_pemberian_obat databarang suratsakit kelurahan kecamatan kabupaten pegawai sidikjari' -split ' ')
$sql += New-SqlFixture simrs_resep_fixture ('pasien dokter poliklinik penjab reg_periksa billing resep_obat resep_dokter resep_dokter_racikan bangsal set_depo_ralan set_lokasi set_embalase set_harga_obat_ralan kodesatuan databarang data_batch gudangbarang riwayat_barang_medis detail_pemberian_obat aturan_pakai set_akun_ralan rekening jurnal detailjurnal metode_racik resep_dokter_racikan_detail obat_racikan detail_obat_racikan set_depo_ranap set_harga_obat_ranap kamar kamar_inap set_akun_ranap returpasien returjual detreturjual setting antriapotek2 antriapotek3 bukti_penyerahan_resep_obat' -split ' ')
$sql += New-SqlFixture simrs_penunjang_fixture ('pasien reg_periksa kamar_inap kamar billing periksa_lab detail_periksa_lab detail_periksa_labpa detail_periksa_labpa_gambar saran_kesan_lab periksa_radiologi hasil_radiologi gambar_radiologi beri_bhp_radiologi permintaan_lab permintaan_pemeriksaan_lab permintaan_detail_permintaan_lab permintaan_labpa permintaan_pemeriksaan_labpa permintaan_radiologi permintaan_pemeriksaan_radiologi antrilabpk2 antrilabpa2 antriradiologi2 set_akun_ralan set_akun_ranap rekening jurnal detailjurnal' -split ' ') -TanpaRelasi
$sql += New-SqlFixture simrs_resep_pulang_fixture ('pasien dokter bangsal kamar reg_periksa kamar_inap databarang data_batch gudangbarang permintaan_resep_pulang detail_permintaan_resep_pulang resep_pulang riwayat_barang_medis billing set_harga_obat_ranap' -split ' ') -TanpaRelasi
$sql += ((Get-Content docs\migrations\20261125_serah_resep_pulang.sql -Raw -Encoding UTF8) -replace $relasi, '') + "`n"
$sql += New-SqlFixture simrs_formklinis_fixture ('penilaian_mcu penilaian_medis_hemodialisa penilaian_awal_keperawatan_mata penilaian_awal_keperawatan_mata_masalah master_masalah_keperawatan_mata penilaian_awal_keperawatan_ralan penilaian_awal_keperawatan_ralan_masalah penilaian_awal_keperawatan_ralan_rencana master_masalah_keperawatan master_rencana_keperawatan penilaian_awal_keperawatan_gigi penilaian_awal_keperawatan_gigi_masalah penilaian_awal_keperawatan_ralan_rencana_gigi master_masalah_keperawatan_gigi master_rencana_keperawatan_gigi penilaian_awal_keperawatan_igd penilaian_awal_keperawatan_igd_masalah penilaian_awal_keperawatan_ralan_rencana_igd master_masalah_keperawatan_igd master_rencana_keperawatan_igd penilaian_awal_keperawatan_ralan_bayi penilaian_awal_keperawatan_ralan_bayi_masalah penilaian_awal_keperawatan_ralan_rencana_anak master_masalah_keperawatan_anak master_rencana_keperawatan_anak penilaian_level_kecemasan_ranap_anak penilaian_pasien_keracunan checklist_kesiapan_anestesi hemodialisa penyakit penilaian_dehidrasi penilaian_grace_scor penilaian_bishop_scor penilaian_korban_kekerasan checklist_pemberian_fibrinolitik penilaian_fisioterapi penilaian_tambahan_bunuh_diri penilaian_tambahan_beresiko_melarikan_diri penilaian_tambahan_perilaku_kekerasan penilaian_tambahan_geriatri penilaian_pasien_imunitas_rendah penilaian_pasien_penyakit_menular catatan_adime_gizi asuhan_gizi konseling_farmasi catatan_keperawatan_ranap pasien reg_periksa petugas dokter pegawai sidikjari setting master_sekolah bahasa_pasien edukasi_pasien_keluarga_rj penilaian_ulang_nyeri laporan_tindakan admisi_skoring_tolac hasil_persalinan_tolac mpp_evaluasi mpp_evaluasi_masalah catatan_pengkajian_paska_operasi mpp_evaluasi_catatan skrining_perilaku_merokok_sekolah_remaja catatan_keperawatan_ralan catatan_observasi_igd skrining_gizi penilaian_awal_keperawatan_ralan_geriatri penilaian_awal_keperawatan_ralan_masalah_geriatri penilaian_awal_keperawatan_ralan_rencana_geriatri master_masalah_keperawatan_geriatri master_rencana_keperawatan_geriatri penilaian_lanjutan_resiko_jatuh_dewasa penilaian_medis_ralan penilaian_medis_igd penilaian_medis_ralan_gawat_darurat_psikiatri penilaian_medis_ralan_anak penilaian_medis_ralan_bedah penilaian_medis_ralan_bedah_mulut penilaian_medis_ralan_geriatri penilaian_medis_ralan_jantung penilaian_medis_ralan_kandungan penilaian_medis_ralan_kulitdankelamin penilaian_medis_ralan_mata penilaian_medis_ralan_neurologi penilaian_medis_ralan_orthopedi penilaian_medis_ralan_paru penilaian_medis_ralan_penyakit_dalam penilaian_medis_ralan_psikiatrik penilaian_medis_ralan_tht penilaian_medis_ralan_urologi penilaian_medis_ranap penilaian_medis_ranap_jantung penilaian_medis_ranap_kandungan penilaian_medis_ranap_psikiatrik checklist_kriteria_masuk_hcu checklist_kriteria_keluar_hcu checklist_kriteria_masuk_icu checklist_kriteria_keluar_icu checklist_kriteria_masuk_nicu checklist_kriteria_keluar_nicu checklist_kriteria_masuk_picu checklist_kriteria_keluar_picu checklist_kriteria_masuk_isolasi checklist_kriteria_keluar_isolasi catatan_observasi_ranap catatan_observasi_ranap_kebidanan catatan_observasi_ranap_postpartum catatan_observasi_bayi catatan_observasi_chbp catatan_observasi_induksi_persalinan catatan_observasi_ruang_ok catatan_observasi_restrain_nonfarma catatan_observasi_ventilator catatan_observasi_hemodialisa catatan_cairan_hemodialisa catatan_keseimbangan_cairan catatan_cek_gds follow_up_dbd pemantauan_pews_dewasa pemantauan_pews_anak pemantauan_ews_neonatus pemantauan_meows_obstetri monitoring_reaksi_tranfusi monitoring_tolac intervensi_nyeri_farmakologi intervensi_nyeri_nonfarmakologi monitoring_asuhan_gizi skrining_gizi_kehamilan penilaian_lanjutan_resiko_jatuh_anak penilaian_lanjutan_resiko_jatuh_geriatri penilaian_lanjutan_resiko_jatuh_lansia penilaian_lanjutan_resiko_jatuh_psikiatri penilaian_lanjutan_skrining_fungsional penilaian_risiko_dekubitus penilaian_risiko_jatuh_neonatus skrining_adiksi_nikotin skrining_anemia skrining_curb65 skrining_diabetes_melitus skrining_frailty_syndrome skrining_hipertensi skrining_indra_pendengaran skrining_instrumen_acrs skrining_instrumen_amt skrining_instrumen_esat skrining_instrumen_sdq skrining_kanker_kolorektal skrining_kekerasan_pada_perempuan skrining_kesehatan_gigi_mulut_balita skrining_kesehatan_gigi_mulut_dewasa skrining_kesehatan_gigi_mulut_lansia skrining_kesehatan_gigi_mulut_remaja skrining_kesehatan_penglihatan mpp_skrining skrining_nutrisi_anak skrining_nutrisi_dewasa skrining_nutrisi_lansia skrining_obesitas skrining_puma skrining_pneumonia_severity_index skrining_risiko_kanker_paru skrining_risiko_kanker_payudara skrining_risiko_kanker_serviks skrining_instrumen_srq skrining_tbc skrining_tolac skrining_thalassemia penilaian_pasien_terminal antrilayanankedokteranfisikrehabilitasi bukti_layanan_kedokteran_fisik_rehabilitasi layanan_kedokteran_fisik_rehabilitasi uji_fungsi_kfr penatalaksanaan_terapi_okupasi penilaian_terapi_wicara penilaian_psikologi penilaian_psikologi_klinis penilaian_pre_induksi penilaian_pre_operasi checklist_pre_operasi skor_aldrette_pasca_anestesi skor_steward_pasca_anestesi skor_bromage_pasca_anestesi timeout_sebelum_insisi signout_sebelum_menutup_luka catatan_persalinan hasil_tindakan_eswl penilaian_medis_ralan_rehab_medik penilaian_pre_anestesi catatan_anestesi_sedasi signin_sebelum_anestesi laporan_reaksi_transfusi transfer_pasien_antar_ruang hasil_pemeriksaan_ekg hasil_pemeriksaan_echo hasil_pemeriksaan_echo_pediatrik hasil_pemeriksaan_oct hasil_pemeriksaan_slit_lamp hasil_pemeriksaan_treadmill hasil_pemeriksaan_usg hasil_pemeriksaan_usg_abdomen hasil_pemeriksaan_usg_gynecologi hasil_pemeriksaan_usg_neonatus hasil_pemeriksaan_usg_urologi hasil_endoskopi_faring_laring hasil_endoskopi_hidung hasil_endoskopi_telinga pelaksanaan_informasi_edukasi pengkajian_restrain perencanaan_pemulangan penilaian_awal_keperawatan_ranap penilaian_awal_keperawatan_ranap_masalah penilaian_awal_keperawatan_ranap_rencana penilaian_awal_keperawatan_ranap_bayi penilaian_awal_keperawatan_ranap_bayi_masalah penilaian_awal_keperawatan_ranap_bayi_rencana penilaian_awal_keperawatan_ranap_neonatus penilaian_awal_keperawatan_ranap_neonatus_masalah penilaian_awal_keperawatan_ranap_neonatus_rencana master_masalah_keperawatan_neonatus master_rencana_keperawatan_neonatus penilaian_awal_keperawatan_kebidanan penilaian_awal_keperawatan_kebidanan_ranap penilaian_awal_keperawatan_ralan_psikiatri penilaian_awal_keperawatan_ralan_masalah_psikiatri penilaian_awal_keperawatan_ralan_rencana_psikiatri master_masalah_keperawatan_psikiatri master_rencana_keperawatan_psikiatri penilaian_medis_ranap_neonatus penilaian_bayi_baru_lahir hasil_pemeriksaan_spirometri hasil_pemeriksaan_usg_kepala hasil_pemeriksaan_usg_mammae hasil_pemeriksaan_usg_testis profil_ringkas_rawat_jalan penilaian_awal_fungsi_kognitif_moca_ina penilaian_awal_keperawatan_invasif_non_bedah' -split ' ') -TanpaRelasi
$sql += ((Get-Content 'docs/migrations/20261205_bukti_foto_kfr.sql' -Raw -Encoding UTF8) + "`n")

$sql += New-SqlFixture simrs_komunikasi_fixture ('pasien bahasa_pasien reg_periksa dokter petugas konsultasi_medik jawaban_konsultasi_medik konsultasi_perawat jawaban_konsultasi_perawat pelayanan_informasi_obat jawaban_pio_apoteker rekonsiliasi_obat rekonsiliasi_obat_detail_obat rekonsiliasi_obat_konfirmasi transfer_pasien_antar_ruang skdp_bpjs booking_registrasi jadwal poliklinik' -split ' ') -TanpaRelasi
$sql += New-SqlFixture simrs_tagihan_fixture ('billing nota_inap' -split ' ') -TanpaRelasi
$sql += New-SqlFixture simrs_sekolah_fixture ('master_sekolah skrining_perilaku_merokok_sekolah_remaja' -split ' ')

# AlurPenunjangRalanTests memakai nama database yang sama dengan tes jurnal, tetapi butuh skema penuh yang masih kosong.
$penuh = "DROP DATABASE IF EXISTS simrs_penunjang_fixture;`nCREATE DATABASE simrs_penunjang_fixture;`nUSE simrs_penunjang_fixture;`nSET FOREIGN_KEY_CHECKS=0;`n"
$sudah = New-Object 'System.Collections.Generic.HashSet[string]'
foreach ($c in [regex]::Matches($schema, '(?s)CREATE TABLE `\w+` \(.*?ENGINE=[^;]*;')) {
    $nama = [regex]::Match($c.Value, 'CREATE TABLE `(\w+)`').Groups[1].Value
    if ($sudah.Add($nama)) { $penuh += ($c.Value -replace $relasi, '') + "`n" }  # nama berulang berasal dari skema bridging
}

# Suite lain mensyaratkan skema penuh berelasi yang masih kosong, satu database per suite.
$lain = [ordered]@{
    ANTREAN = 'NomorAntreanTests'; DIAGNOSA = 'DiagnosaRalanTests'; KASIR_FARMASI = 'PelunasanPenjualanTests'
    PASIEN = 'PasienBaruTests'; PULANG = 'PulangRanapTests'; RALAN = 'TindakanRalanInputTests'
    RANAP = 'BillingRanapTests'; RUJUKAN = 'RujukanInternalTests'; TINDAKAN_RANAP = 'TindakanRanapInputTests'
    KUNCI = 'KunciTanggalTests'; GABUNG = 'RawatGabungTests'; OPERASI = 'OperasiTests'
    PIUTANG = 'PiutangPasienTests'; BIAYA = 'KasirPenyesuaianTests'; ORDER_RANAP = 'OrderRanapTests'
    BATAL = 'KasirBatalNotaTests'; PARSIAL = 'BillingParsialTests'; BAYI = 'KelahiranBayiTests'; PEMBELIAN = 'PembelianTests'; RETUR_BELI = 'ReturBeliTests'
    PIUTANG_OBAT = 'PiutangObatTests'
    RETUR_JUAL = 'ReturJualTests'
    OBAT_KASIR = 'KasirObatLangsungReturTests'
    IGD = 'TriaseIgdTests'
    TITIP = 'TitipFakturTests'
    BAYAR_PESAN = 'BayarPemesananTests'
    VALIDASI_TAGIHAN = 'ValidasiTagihanTests'
    BEBAN_HUTANG = 'BebanHutangLainTests'
    PIUTANG_JASA = 'PiutangJasaPerusahaanTests'
    BAYAR_JM = 'BayarJMDokterTests'
    CATATAN_RANAP = 'CatatanRanapTests'; PEMINJAMAN_BERKAS = 'PeminjamanBerkasTests'; PROGRAM_KFR = 'KameraProgramKfrTests'; RIWAYAT_PERSALINAN = 'RiwayatPersalinanTests'; PASIEN_MILITER = 'PasienMiliterTests'; PASIEN_GABUNG = 'PasienGabungTests'; REGISTRASI_GABUNG = 'RegistrasiGabungTests'; PASIEN_PASSWORD = 'PasienPasswordTests'; SURAT = 'SuratPersetujuanTests'; STOK_HAPUS = 'PermintaanStokHapusTests'; OPNAME_LOGISTIK = 'LogistikOpnameTests'; STOK_KELUAR_LOGISTIK = 'LogistikStokKeluarTests'; PENGADAAN_LOGISTIK = 'LogistikPengadaanTests'; PENERIMAAN_LOGISTIK = 'LogistikPenerimaanTests'; RETUR_LOGISTIK = 'LogistikReturBeliTests'; HIBAH_LOGISTIK = 'LogistikHibahTests'; DOKUMEN_LOGISTIK = 'LogistikDokumenTests'; TOKO_PENJUALAN = 'TokoPenjualanTests'; TOKO_RETUR_JUAL = 'TokoReturJualTests'; TOKO_PIUTANG = 'TokoPiutangTests'; TOKO_RETUR_PIUTANG = 'TokoReturPiutangTests'; TOKO_BAYAR_PIUTANG = 'TokoBayarPiutangTests'; TOKO_PENGADAAN = 'TokoPengadaanTests'; TOKO_RETUR_BELI = 'TokoReturBeliTests'; TOKO_OPNAME = 'TokoOpnameTests'; TOKO_PENERIMAAN = 'TokoPenerimaanTests'; HAPUS_MASTER = 'HapusMasterTests'; RM_TTD = 'AntreanTandaTanganFormTests'; TOKO_BATAL = 'TokoBatalTests'; LOGISTIK_BATAL = 'LogistikBatalTests'; UBAH_LAMA = 'KasirUbahLamaInapTests'; HIBAH_OBAT = 'HibahObatTests'; UDD_RANAP = 'PemberianObatRanapTests'; RACIKAN_JUAL = 'PenjualanRacikanTests'; RETUR_PIUTANG = 'ReturPiutangObatTests'; KAS_HARIAN = 'KasHarianTests'; PIUTANG_MASSAL = 'PiutangBelumLunasTests'; PIUTANG_UANG = 'PiutangUangTests'; PENAGIHAN_PIUTANG = 'PenagihanPiutangTests'; INVENTARIS_ASET = 'InventarisAsetTests'; PENGADAAN_ASET = 'AsetPengadaanTests'; UTD = 'UtdTests'; BPJS = 'BpjsLokalTests'; SEP = 'Tests.SepTests'; REFERENSI = 'ReferensiTerkaitTests'; FARMASI_BATAL = 'FarmasiBatalTests'; LAYANAN = 'LayananTerkaitTests'
}
$tabelPenuh = New-Object 'System.Collections.Generic.HashSet[string]'
$ddlPenuh = ''
foreach ($c in [regex]::Matches($schema, '(?s)CREATE TABLE `\w+` \(.*?ENGINE=[^;]*;')) {
    if ($tabelPenuh.Add([regex]::Match($c.Value, 'CREATE TABLE `(\w+)`').Groups[1].Value)) { $ddlPenuh += $c.Value + "`n" }
}
$server = $null
$gagal = @()
$configLama = $env:SIMRS_CONFIG_DIR
try {
    $ErrorActionPreference = 'Continue'
    & "$bin\mariadb-install-db.exe" "--datadir=$kerja\data" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'mariadb-install-db gagal' }
    $server = Start-Process "$bin\mariadbd.exe" -ArgumentList '--no-defaults', '--skip-ssl', "--datadir=`"$kerja\data`"", "--port=$Port", '--bind-address=127.0.0.1', '--max-connections=1000', '--console' -PassThru -WindowStyle Hidden -RedirectStandardOutput "$kerja\server.out" -RedirectStandardError "$kerja\server.err"
    $siap = $false
    for ($i = 0; $i -lt 60 -and -not $siap; $i++) {
        Start-Sleep -Milliseconds 500
        & "$bin\mariadb-admin.exe" --no-defaults --host=127.0.0.1 "--port=$Port" --user=root ping 2>$null | Out-Null
        $siap = $LASTEXITCODE -eq 0
    }
    if (-not $siap) { Get-Content "$kerja\server.err" -Tail 20; throw 'MariaDB tidak siap' }
    Import-Sql $sql 'fixture'

    # Tes tidak boleh membaca profil koneksi pengguna yang tersimpan di komputer ini.
    Get-ChildItem Env:SIMRS_* | ForEach-Object { Remove-Item "Env:$($_.Name)" }
    $env:SIMRS_CONFIG_DIR = "$kerja\config"
    $env:MSBuildEnableWorkloadResolver = 'false'
    $umum = '-m:1', '-p:UseSharedCompilation=false', '-p:NuGetAudit=false', '-nologo', '-v', 'minimal', '--blame-hang-timeout', '180s'
    $proyek = 'src\SimrsGramedika.Tests\SimrsGramedika.Tests.csproj'
    $saring = ' error |\[FAIL\]|Failed |Error Message|Expected|Actual|Exception|Passed!|Failed!|at Simrs'

    foreach ($n in 'REGISTRASI', 'RESEP', 'PENUNJANG', 'RESEP_PULANG', 'FORMKLINIS', 'KOMUNIKASI', 'TAGIHAN', 'SEKOLAH') { Set-Item "Env:SIMRS_${n}_FIXTURE_PORT" "$Port" }
    $pathLama = $env:PATH
    try {
        $env:PATH = "$bin;$pathLama"
        '== backup tanpa TLS'
        dotnet test $proyek @umum --filter 'FullyQualifiedName~DatabaseBackupTests' | Select-String $saring
        if ($LASTEXITCODE -ne 0) { $gagal += 'backup' }
    }
    finally { $env:PATH = $pathLama }
    $kelas = 'RegistrasiMenuTests', 'ValidasiResepTests', 'JurnalPenunjangTests', 'ResepPulangTests', 'FormKlinisTests', 'TagihanKunjunganTests', 'MasterSekolahTests', 'KomunikasiTests'
    '== fixture'
    dotnet test $proyek @umum --filter (($kelas | ForEach-Object { "FullyQualifiedName~$_" }) -join '|') | Select-String $saring
    if ($LASTEXITCODE -ne 0) { $gagal += 'fixture' }
    if ($HanyaFixture) {
        if ($gagal.Count -gt 0) { throw "GAGAL: $($gagal -join ', ')" }
        'Fixture terarah lulus.'
        return
    }

    '== alur penunjang rawat jalan'
    Import-Sql $penuh 'penuh'
    dotnet test $proyek @umum --filter 'FullyQualifiedName~AlurPenunjangRalanTests' | Select-String $saring
    if ($LASTEXITCODE -ne 0) { $gagal += 'alur' }

    '== fixture skema penuh'
    Get-ChildItem Env:SIMRS_*_FIXTURE_PORT | ForEach-Object { Remove-Item "Env:$($_.Name)" }
    foreach ($n in $lain.Keys) {
        $db = "simrs_$($n.ToLower())_fixture"
        $sqlDb = "DROP DATABASE IF EXISTS $db;`nCREATE DATABASE $db;`nUSE $db;`nSET FOREIGN_KEY_CHECKS=0;`n" + $ddlPenuh
        if ($n -eq 'PROGRAM_KFR') { $sqlDb += (Get-Content 'docs/migrations/20261211_bukti_foto_program_kfr.sql' -Raw -Encoding UTF8) + "`n" }
        if ($n -eq 'PARSIAL') { $sqlDb += (Get-Content 'docs/migrations/20261130_billing_parsial.sql' -Raw -Encoding UTF8) + "`n" }
        Import-Sql $sqlDb "skema-$n"
    }
    foreach ($n in $lain.Keys) { Set-Item "Env:SIMRS_${n}_FIXTURE_PORT" "$Port" }
    dotnet test $proyek @umum --filter (($lain.Values | ForEach-Object { "FullyQualifiedName~$_" }) -join '|') | Select-String $saring
    if ($LASTEXITCODE -ne 0) { $gagal += 'skema-penuh' }

    # Pemasangan server membuat dan membuang database sendiri (ribuan DDL); jalankan terpisah supaya tidak mengganggu suite lain.
    '== pasang server'
    Set-Item 'Env:SIMRS_SETUP_SERVER_FIXTURE_PORT' "$Port"
    dotnet test $proyek @umum --filter 'FullyQualifiedName~ServerSetupTests' | Select-String $saring
    if ($LASTEXITCODE -ne 0) { $gagal += 'pasang-server' }

    '== seluruh tes tanpa database'
    Get-ChildItem Env:SIMRS_*_FIXTURE_PORT | ForEach-Object { Remove-Item "Env:$($_.Name)" }
    dotnet test $proyek @umum | Select-String $saring
    if ($LASTEXITCODE -ne 0) { $gagal += 'penuh' }
}
finally {
    $ErrorActionPreference = 'Continue'
    Get-ChildItem Env:SIMRS_* -ErrorAction SilentlyContinue | ForEach-Object { Remove-Item "Env:$($_.Name)" }
    if ($configLama) { $env:SIMRS_CONFIG_DIR = $configLama }
    if ($server) {
        & "$bin\mariadb-admin.exe" --no-defaults --host=127.0.0.1 "--port=$Port" --user=root shutdown 2>$null
        if (-not $server.WaitForExit(15000)) { $server.Kill() }
    }
    # Hanya direktori sementara bernama acak untuk eksekusi ini yang dihapus.
    try { [IO.Directory]::Delete($kerja, $true) } catch { "Folder sementara belum terhapus: $kerja" }
}

if ($gagal) { "GAGAL: $($gagal -join ', ')"; exit 1 }
'SEMUA LULUS'

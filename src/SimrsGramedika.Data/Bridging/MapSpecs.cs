using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Tabel induk untuk memilih kode lokal dan menampilkan namanya.</summary>
public sealed record MapRef(string Tabel, string Kode, string Nama);

/// <summary>Satu kolom tabel mapping.</summary>
/// <param name="Aes">Kunci AES Khanza bila kolom disimpan terenkripsi.</param>
public sealed record MapKolom(string Nama, string Label, int Maks, MapRef? Ref = null, bool Kunci = false, string? Aes = null, bool Angka = false);

/// <summary>Layar mapping atau pengaturan akun yang isinya satu tabel. Semua nama tabel dan kolom ditulis di kode.</summary>
public sealed record MapSpec(string Judul, string Tabel, params MapKolom[] Kolom);

public static class MapSpecs
{
    private static readonly MapRef Barang = new("databarang", "kode_brng", "nama_brng"), Poli = new("poliklinik", "kd_poli", "nm_poli"),
        Dokter = new("dokter", "kd_dokter", "nm_dokter"), Ralan = new("jns_perawatan", "kd_jenis_prw", "nm_perawatan"),
        Ranap = new("jns_perawatan_inap", "kd_jenis_prw", "nm_perawatan"), Rekening = new("rekening", "kd_rek", "nm_rek");

    private static MapKolom Lokal(string kolom, string label, MapRef r) => new(kolom, label, 20, r, Kunci: true);
    private static MapKolom Akun => Lokal("kd_rek", "Akun Rekening", Rekening);
    private static MapKolom Rahasia(string kolom, string label, string aes) => new(kolom, label, 100, Aes: aes);

    private static MapSpec Inhealth(string judul, string tabel, string label, MapRef r, string kolom = "kd_jenis_prw") =>
        new(judul, tabel, Lokal(kolom, label, r), new MapKolom("kd_inhealth", "Kode Inhealth", 20));

    private static MapSpec Tindakan(string judul, string tabel, MapRef r) => new(judul, tabel, Lokal("kd_jenis_prw", "Tindakan", r),
        new MapKolom("kd_tindakan_pcare", "Kode PCare", 15), new MapKolom("nm_tindakan_pcare", "Nama PCare", 100));

    private static MapSpec Smart(string judul, string tabel, string kolom, string label, MapRef r) => new(judul, tabel,
        Lokal(kolom, label, r), new MapKolom("kode_snomed", "Kode SNOMED", 20), new MapKolom("display", "Display", 300),
        new MapKolom("system", "System", 100));

    private static MapSpec BankUser(string judul, string tabel) =>
        new(judul, tabel, Akun, Rahasia("usere", "User", "nur"), Rahasia("passworde", "Password", "windi"));

    public static readonly IReadOnlyDictionary<string, MapSpec> Tiles = new Dictionary<string, MapSpec>
    {
        ["btnBPJSMapingObatApotek"] = new("Mapping Obat Apotek BPJS", "maping_obat_apotek_bpjs", Lokal("kode_brng", "Obat", Barang),
            new("kode_brng_apotek_bpjs", "Kode Apotek BPJS", 15, Kunci: true), new("nama_brng_apotek_bpjs", "Nama Apotek BPJS", 80)),
        ["btnMappingProsedurSmartKlaimBPJS"] = Smart("Mapping Prosedur Smart Klaim BPJS", "mapping_prosedur_smart_klaim_bpjs", "icd9", "ICD 9",
            new("icd9", "kode", "deskripsi_panjang")),
        ["btnMappingPenyakitSmartKlaimBPJS"] = Smart("Mapping Penyakit Smart Klaim BPJS", "mapping_penyakit_smart_klaim_bpjs", "icd10", "ICD 10",
            new("penyakit", "kd_penyakit", "nm_penyakit")),
        ["btnReferensiKamarInhealth"] = new("Referensi Jenis Pelayanan Ruang Inap Inhealth", "inhealth_jenpel_ruang_rawat",
            Lokal("kd_kamar", "Kamar", new("kamar", "kd_kamar", "kd_bangsal")), new("kode_jenpel_ruang_rawat", "Kode Jenis Pelayanan", 20),
            new("nama_jenpel_ruang_rawat", "Nama Jenis Pelayanan", 100), new("tarif", "Tarif", 15, Angka: true)),
        ["btnMappingPoliInhealth"] = new("Mapping Poli Inhealth", "inhealth_maping_poli", Lokal("kd_poli_rs", "Poli", Poli),
            new("kd_poli_inhealth", "Kode Poli Inhealth", 15), new("nm_poli_inhealth", "Nama Poli Inhealth", 40)),
        ["btnMappingDokterInhealth"] = Inhealth("Mapping Dokter Inhealth", "inhealth_maping_dokter", "Dokter", Dokter, "kd_dokter"),
        ["btnMappingTindakanRalanInhealth"] = Inhealth("Mapping Tindakan Ralan Inhealth", "inhealth_tindakan_ralan", "Tindakan", Ralan),
        ["btnMappingTindakanRanapInhealth"] = Inhealth("Mapping Tindakan Ranap Inhealth", "inhealth_tindakan_ranap", "Tindakan", Ranap),
        ["btnMappingTindakanRadiologiInhealth"] = Inhealth("Mapping Tindakan Radiologi Inhealth", "inhealth_tindakan_radiologi", "Tindakan",
            new("jns_perawatan_radiologi", "kd_jenis_prw", "nm_perawatan")),
        ["btnMappingTindakanLaboratInhealth"] = Inhealth("Mapping Tindakan Laborat Inhealth", "inhealth_tindakan_laborat", "Tindakan",
            new("jns_perawatan_lab", "kd_jenis_prw", "nm_perawatan")),
        ["btnMappingTindakanOperasiInhealth"] = Inhealth("Mapping Tindakan Operasi Inhealth", "inhealth_tindakan_operasi", "Paket Operasi",
            new("paket_operasi", "kode_paket", "nm_perawatan"), "kode_paket"),
        ["btnPCareMapingObat"] = new("Mapping Obat PCare", "maping_obat_pcare", Lokal("kode_brng", "Obat", Barang),
            new("kode_brng_pcare", "Kode PCare", 15), new("nama_brng_pcare", "Nama PCare", 80)),
        ["btnPCareMapingTindakan"] = Tindakan("Mapping Tindakan Ralan PCare", "maping_tindakan_pcare", Ralan),
        ["btnPCareMapingTindakanRanap"] = Tindakan("Mapping Tindakan Ranap PCare", "maping_tindakan_ranap_pcare", Ranap),
        ["btnPCareMapingDokter"] = new("Mapping Dokter PCare", "maping_dokter_pcare", Lokal("kd_dokter", "Dokter", Dokter),
            new("kd_dokter_pcare", "Kode Dokter PCare", 20), new("nm_dokter_pcare", "Nama Dokter PCare", 50)),
        ["btnPCareMapingPoli"] = new("Mapping Poli PCare", "maping_poliklinik_pcare", Lokal("kd_poli_rs", "Poli", Poli),
            new("kd_poli_pcare", "Kode Poli PCare", 5), new("nm_poli_pcare", "Nama Poli PCare", 50)),
        ["btnAkunRekeningHtHBankJateng"] = BankUser("Akun Rekening Host to Host Bank Jateng", "set_akun_bankjateng"),
        ["btnAkunRekeningHtHBankPapua"] = BankUser("Akun Rekening Host to Host Bank Papua", "set_akun_bankpapua"),
        ["btnAkunRekeningHtHBankJabar"] = new("Akun Rekening Host to Host Bank Jabar", "set_akun_bankjabar", Akun, new("kode_bank", "Kode Bank", 3)),
        ["btnIntegrasiBRIApi"] = new("Integrasi BRI API", "set_akun_bankbri", Akun, Rahasia("consumer_key", "Consumer Key", "nur"),
            Rahasia("consumer_secret", "Consumer Secret", "windi"), Rahasia("institution_code", "Institution Code", "nur"),
            Rahasia("briva_no", "No. BRIVA", "windi"), Rahasia("urlapi", "URL API", "dewi")),
        ["btnHostToHostBankMandiri"] = new("Host to Host Bank Mandiri", "set_akun_mandiri", Akun,
            new("kd_rek_biaya", "Akun Biaya", 15, Rekening), Rahasia("username", "Username", "nur"), Rahasia("password", "Password", "windi"),
            Rahasia("client_id", "Client ID", "nur"), Rahasia("client_secret", "Client Secret", "windi"), new("kode_rs", "Kode RS", 5),
            new("kode_mcm", "Kode MCM", 8), new("no_rekening", "No. Rekening", 30)),
        ["btnPerawatanPasienCorona"] = new("Perawatan Pasien Corona", "perawatan_corona",
            Lokal("no_rawat", "Kunjungan", new("reg_periksa", "no_rawat", "no_rkm_medis")),
            new("pemulasaraan_jenazah", "Pemulasaraan Jenazah", 30),
            new("kantong_jenazah", "Kantong Jenazah", 30),
            new("peti_jenazah", "Peti Jenazah", 30),
            new("plastik_erat", "Plastik Erat", 30),
            new("desinfektan_jenazah", "Desinfektan Jenazah", 30),
            new("mobil_jenazah", "Mobil Jenazah", 30),
            new("desinfektan_mobil_jenazah", "Desinfektan Mobil", 30),
            new("covid19_status_cd", "Status Covid-19", 30),
            new("nomor_kartu_t", "Nomor Kartu T", 30),
            new("episodes1", "Episode 1", 30),
            new("episodes2", "Episode 2", 30),
            new("episodes3", "Episode 3", 30),
            new("episodes4", "Episode 4", 30),
            new("episodes5", "Episode 5", 30),
            new("episodes6", "Episode 6", 30),
            new("covid19_cc_ind", "Comorbidity/Complexity", 30)),
        ["btnMandiriMetodePembayaran"] = new("Metode Pembayaran Bank Mandiri", "metode_pembayaran_bankmandiri",
            new("kode_metode", "Kode Metode", 5, Kunci: true), new("nama_metode", "Nama Metode", 40),
            new("biaya_transaksi", "Biaya Transaksi", 15, Angka: true)),
        ["btnMandiriBankTujuanTRansfer"] = new("Bank Tujuan Transfer Mandiri", "bank_tujuan_transfer_bankmandiri",
            new("kode_bank", "Kode Bank", 10, Kunci: true), new("nama_bank", "Nama Bank", 60)),
        ["btnMandiriKodeTransaksiTujuanTRansfer"] = new("Kode Transaksi Tujuan Transfer Mandiri", "kodetransaksi_tujuan_transfer_bankmandiri",
            Lokal("kode_metode", "Metode", new("metode_pembayaran_bankmandiri", "kode_metode", "nama_metode")),
            Lokal("kode_bank", "Bank Tujuan", new("bank_tujuan_transfer_bankmandiri", "kode_bank", "nama_bank")),
            new("kode_transaksi", "Kode Transaksi", 15)),
    };
}

public sealed class MapRepository(DatabaseSettings settings)
{
    private static string Baca(MapKolom k) => k.Aes is null ? $"m.`{k.Nama}`" : $"CAST(AES_DECRYPT(m.`{k.Nama}`,'{k.Aes}') AS CHAR)";
    private static string Nilai(MapKolom k, int i) => k.Aes is null ? $"@p{i}" : $"AES_ENCRYPT(@p{i},'{k.Aes}')";

    public async Task<List<Row>> DaftarAsync(MapSpec s, string cari)
    {
        var pilih = new List<string>();
        foreach (var k in s.Kolom)
        {
            pilih.Add($"{Baca(k)} AS `{k.Nama}`");
            if (k.Ref is { } r) pilih.Add($"(SELECT r.`{r.Nama}` FROM `{r.Tabel}` r WHERE r.`{r.Kode}`=m.`{k.Nama}`) AS `nama_{k.Nama}`");
        }
        await using var db = await Db.OpenAsync(settings);
        var rows = await db.QueryAsync($"SELECT {string.Join(',', pilih)} FROM `{s.Tabel}` m ORDER BY m.`{s.Kolom[0].Nama}`");
        cari = cari.Trim();
        if (cari.Length == 0) return rows;
        // Kolom rahasia tidak ikut dicari.
        var dicari = s.Kolom.Where(k => k.Aes is null).SelectMany(k => k.Ref is null ? new[] { k.Nama } : [k.Nama, "nama_" + k.Nama]).ToList();
        return rows.Where(r => dicari.Any(k => r.S(k).Contains(cari, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    public async Task<List<Row>> PilihAsync(MapRef r, string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync($"SELECT `{r.Kode}` AS kode,`{r.Nama}` AS nama FROM `{r.Tabel}` " +
            $"WHERE CONCAT_WS(' ',`{r.Kode}`,`{r.Nama}`) LIKE @p0 ORDER BY `{r.Nama}` LIMIT 300", "%" + cari.Trim() + "%");
    }

    /// <param name="lama">Baris yang diganti, atau null untuk data baru.</param>
    public async Task SimpanAsync(MapSpec s, IReadOnlyList<string> nilai, Row? lama)
    {
        for (var i = 0; i < s.Kolom.Length; i++)
        {
            var k = s.Kolom[i];
            if (nilai[i].Trim().Length == 0) throw new InvalidOperationException($"{k.Label} tidak boleh kosong.");
            if (nilai[i].Trim().Length > k.Maks) throw new InvalidOperationException($"{k.Label} paling panjang {k.Maks} karakter.");
            if (k.Angka && !double.TryParse(nilai[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
                throw new InvalidOperationException($"{k.Label} harus berupa angka (tanpa pemisah ribuan).");
        }
        var isi = nilai.Select(v => (object?)v.Trim()).ToList();
        var kunci = s.Kolom.Where(k => k.Kunci).ToList();
        await using var db = await Db.OpenAsync(settings);
        var sama = lama is not null && kunci.All(k => lama.S(k.Nama) == nilai[Array.IndexOf(s.Kolom, k)].Trim());
        if (!sama && await db.CountAsync($"SELECT COUNT(*) FROM `{s.Tabel}` WHERE {Syarat(kunci, 0)}",
                [.. kunci.Select(k => isi[Array.IndexOf(s.Kolom, k)])]) > 0)
            throw new InvalidOperationException("Data dengan kode itu sudah ada.");
        if (lama is null)
            await db.ExecAsync($"INSERT INTO `{s.Tabel}` ({string.Join(',', s.Kolom.Select(k => $"`{k.Nama}`"))}) VALUES " +
                               $"({string.Join(',', s.Kolom.Select(Nilai))})", [.. isi]);
        else if (await db.ExecAsync($"UPDATE `{s.Tabel}` SET {string.Join(',', s.Kolom.Select((k, i) => $"`{k.Nama}`={Nilai(k, i)}"))} " +
                                    $"WHERE {Syarat(kunci, isi.Count)}", [.. isi, .. kunci.Select(k => (object?)lama.S(k.Nama))]) == 0)
            throw new InvalidOperationException("Data tidak ditemukan. Tampilkan ulang datanya.");
    }

    public async Task HapusAsync(MapSpec s, Row r)
    {
        var kunci = s.Kolom.Where(k => k.Kunci).ToList();
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync($"DELETE FROM `{s.Tabel}` WHERE {Syarat(kunci, 0)}", [.. kunci.Select(k => (object?)r.S(k.Nama))]);
    }

    private static string Syarat(List<MapKolom> kunci, int awal) =>
        string.Join(" AND ", kunci.Select((k, i) => $"`{k.Nama}`=@p{awal + i}"));
}

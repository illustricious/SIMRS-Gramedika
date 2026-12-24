using System.Globalization;
using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.RekamMedis;

public sealed record KunjunganKlinis(string NoRawat, string NoRekamMedis, string Pasien, string JenisKelamin,
    DateTime? TanggalLahir, string Umur, DateTime Registrasi)
{
    public string BahasaPasien { get; init; } = "";

    /// <summary>Menambahkan jenis kelamin dan umur untuk rumus formulir.</summary>
    public void IsiKonteks(IDictionary<string, string> isi)
    {
        var umur = Umur.Split(' ', 2);
        isi[FormKlinis.KunciJk] = JenisKelamin == "Perempuan" ? "P" : "L";
        isi[FormKlinis.KunciUmur] = umur[0];
        isi[FormKlinis.KunciSatuanUmur] = umur.Length > 1 ? umur[1] : "";
        isi[FormKlinis.KunciBahasa] = BahasaPasien;
    }
}

/// <summary>Satu catatan tersimpan; dipakai juga sebagai pembanding agar perubahan orang lain tidak tertimpa.</summary>
public sealed record CatatanKlinis(DateTime Waktu, string Pemilik, string NamaPemilik,
    IReadOnlyDictionary<string, string> Isi)
{
    public IReadOnlyList<string> MasalahMpp { get; init; } = [];
    public IReadOnlyDictionary<string, IReadOnlyList<string>> KodeRincian { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
    internal bool SamaDengan(CatatanKlinis lain) => Waktu == lain.Waktu && Pemilik == lain.Pemilik &&
        Isi.Count == lain.Isi.Count && Isi.All(x => lain.Isi.TryGetValue(x.Key, out var v) && v == x.Value) &&
        MasalahMpp.SequenceEqual(lain.MasalahMpp) && KodeRincian.Count == lain.KodeRincian.Count &&
        KodeRincian.All(x => lain.KodeRincian.TryGetValue(x.Key, out var kode) && x.Value.SequenceEqual(kode));
}

public sealed record CetakKlinis(KunjunganKlinis Kunjungan, CatatanKlinis Catatan, string IdPemilik,
    string? NamaPemilikKedua = null, string? IdPemilikKedua = null)
{
    public (string Nama, string Id)? DokterBedah { get; init; }
    public IReadOnlyDictionary<string, string> NamaRincian { get; init; } = new Dictionary<string, string>();
}

/// <summary>
/// Aturan bersama formulir rekam medis Khanza: hak menu untuk semua aksi; selain Admin Utama pemilik catatan adalah
/// akun yang login, hanya pemilik yang boleh mengubah atau menghapus, dengan batas waktu bila formulirnya memintanya.
/// Formulir dua petugas mengizinkan pemilihan keduanya dan memeriksa salah satu petugas tersimpan.
/// </summary>
public sealed class FormKlinisService(DatabaseSettings settings, AuthenticatedUser user, FormKlinis form, string noRawat)
{
    private static readonly TimeSpan Batas = TimeSpan.FromHours(48);

    /// <summary>Kolom alergi penilaian medis, yang oleh Khanza juga dicatat sebagai alergi pasien.</summary>
    private string? KolomAlergi => form.Tabel.StartsWith("penilaian_medis_", StringComparison.Ordinal)
        ? form.Isian.FirstOrDefault(i => i.Kolom is "alergi" or "riwayat_alergi")?.Kolom
        : null;

    /// <summary>
    /// Untuk penilaian medis: kolom alergi, panjangnya di database ini (50 pada skema lama, 80 pada yang baru)
    /// dan alergi pasien yang sudah tercatat. Null untuk formulir lain.
    /// </summary>
    public async Task<(string Kolom, int Maks, string Tercatat)?> AlergiAsync()
    {
        PastikanIzin();
        if (KolomAlergi is not { } kolom) return null;
        await using var db = await Db.OpenAsync(settings);
        return (kolom, await MaksKolomAsync(db, kolom), await AlergiPasien.BacaAsync(settings, noRawat));
    }

    private async Task<int> MaksKolomAsync(Db db, string kolom) => (int)await db.CountAsync(
        "SELECT CHARACTER_MAXIMUM_LENGTH FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME=@p0 AND COLUMN_NAME=@p1",
        form.Tabel, kolom);

    public async Task<(KunjunganKlinis Kunjungan, IReadOnlyList<CatatanKlinis> Catatan)> MuatAsync()
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var kunjungan = await KunjunganAsync(db);
        var urut = form.KolomJam is null ? $"s.{form.KolomTanggal} DESC" : $"s.{form.KolomTanggal} DESC,s.{form.KolomJam} DESC";
        var rows = await db.QueryAsync($"{Pilih} WHERE s.no_rawat=@p0 ORDER BY {urut}", noRawat);
        return (kunjungan, rows.Select(Baca).ToList());
    }

    /// <summary>Pemilik akun atau null bila pemilik harus dipilih sendiri.</summary>
    public async Task<(string Kode, string Nama)?> PemilikAkunAsync()
    {
        PastikanIzin();
        if (user.IsAdminUtama || form.KolomPemilikKedua is not null) return null;
        await using var db = await Db.OpenAsync(settings);
        return (user.UserId, await NamaPemilikAsync(db, user.UserId));
    }

    public async Task<IReadOnlyList<Row>> CariPemilikAsync(string kata)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var (tabel, kode, nama) = TabelPemilik;
        return await db.QueryAsync(
            $"SELECT {kode} AS kode,{nama} AS nama FROM {tabel} WHERE CONCAT_WS(' ',{kode},{nama}) LIKE @p0 ORDER BY {nama} LIMIT 100",
            $"%{kata.Trim()}%");
    }

    /// <summary>Memuat pilihan lookup statis yang didefinisikan oleh formulir.</summary>
    public async Task<List<(string Kode, string Nama)>> LookupAsync(string sql)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync(sql)).Select(r => (r.S("kode"), r.S("nama"))).ToList();
    }

    public async Task<List<(string Kode, string Nama)>> MasalahMppAsync()
    {
        PastikanIzin();
        if (form.Tabel != "mpp_evaluasi") return [];
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync("SELECT kode_masalah AS kode,nama_masalah AS nama FROM master_masalah_mpp ORDER BY kode_masalah"))
            .Select(r => (r.S("kode"), r.S("nama"))).ToList();
    }

    public async Task<List<(string Kode, string Nama, string Induk)>> LookupRincianAsync(string sql)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        return (await db.QueryAsync(sql)).Select(r => (r.S("kode"), r.S("nama"), r.S("induk"))).ToList();
    }

    /// <summary>Akun ini tidak boleh memilih tanggal dan jam catatan.</summary>
    public bool TanggalTerkunci => form.IkutKunciTanggal && KunciTanggal.Aktif(settings, user.IsAdminUtama);

    private async Task<Dictionary<string, HashSet<string>>> EnumDbAsync(Db db) => (await db.QueryAsync(
            "SELECT COLUMN_NAME k,COLUMN_TYPE t FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME=@p0 AND DATA_TYPE='enum'",
            form.Tabel))
        .ToDictionary(r => r.S("k"), r => System.Text.RegularExpressions.Regex.Matches(r.S("t"), "'((?:[^']|'')*)'")
            .Select(m => m.Groups[1].Value.Replace("''", "'")).ToHashSet(StringComparer.Ordinal), StringComparer.OrdinalIgnoreCase);

    /// <summary>Database yang belum di-upgrade masih memakai ejaan atau skor lama; simpan dalam bentuk yang diterimanya.</summary>
    private string SesuaiDatabase(string kolom, string teks, HashSet<string> diterima)
    {
        if (diterima.Contains(teks)) return teks;
        if (diterima.Contains(" " + teks)) return " " + teks;
        // MNA butir D: skor "tidak" adalah 2; skema lama hanya menerima 1.
        return form.Tabel == "skrining_nutrisi_lansia" && kolom == "nilai4" && teks == "2" && diterima.Contains("1") ? "1" : teks;
    }

    public Task SimpanAsync(DateTime waktu, string pemilik, IReadOnlyDictionary<string, string> isi,
        IReadOnlyCollection<string>? masalahMpp = null, IReadOnlyDictionary<string, IReadOnlyCollection<string>>? kodeRincian = null) =>
        TulisAsync(null, waktu, pemilik, isi, masalahMpp, kodeRincian);

    public Task UbahAsync(CatatanKlinis lama, DateTime waktu, string pemilik, IReadOnlyDictionary<string, string> isi,
        IReadOnlyCollection<string>? masalahMpp = null, IReadOnlyDictionary<string, IReadOnlyCollection<string>>? kodeRincian = null) =>
        TulisAsync(lama, waktu, pemilik, isi, masalahMpp, kodeRincian);

    private async Task TulisAsync(CatatanKlinis? lama, DateTime waktu, string pemilik, IReadOnlyDictionary<string, string> isi,
        IReadOnlyCollection<string>? masalahMpp, IReadOnlyDictionary<string, IReadOnlyCollection<string>>? kodeRincian)
    {
        PastikanIzin();
        waktu = waktu.AddTicks(-(waktu.Ticks % TimeSpan.TicksPerSecond));
        pemilik = (user.IsAdminUtama || form.KolomPemilikKedua is not null ? pemilik : user.UserId).Trim();

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        if (lama is not null) await KunciAsync(db, lama);
        waktu = await KunciTanggal.WaktuAsync(db, TanggalTerkunci, waktu, lama?.Waktu);
        var kunjungan = await KunjunganAsync(db);
        var maksAlergi = KolomAlergi is { } alergi ? await MaksKolomAsync(db, alergi) : 0;
        var enumDb = await EnumDbAsync(db);
        var nilai = Periksa(isi, lama, kunjungan, maksAlergi);
        if (pemilik.Length == 0) throw new InvalidOperationException($"Pilih {form.SebutanPemilik} terlebih dahulu.");
        await NamaPemilikAsync(db, pemilik);
        if (form.HarusSalahSatuPemilik && form.KolomPemilikKedua is { } kedua && !user.IsAdminUtama &&
            !pemilik.Equals(user.UserId, StringComparison.OrdinalIgnoreCase) &&
            !nilai[kedua].Equals(user.UserId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Harus salah satu petugas sesuai user login.");
        if (!user.IsAdminUtama && form.CekWaktuRegistrasi && waktu < kunjungan.Registrasi)
            throw new InvalidOperationException($"Waktu catatan minimal {kunjungan.Registrasi:dd-MM-yyyy HH:mm:ss}, sesuai waktu registrasi.");
        if (!user.IsAdminUtama)
        {
            foreach (var kolomWaktu in form.KolomCekWaktuRegistrasi)
            {
                var teksWaktu = nilai.GetValueOrDefault(kolomWaktu, "");
                if (teksWaktu.Length > 0 && DateTime.ParseExact(teksWaktu, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) < kunjungan.Registrasi)
                    throw new InvalidOperationException($"{form.Isian.First(i => i.Kolom == kolomWaktu).Label} tidak boleh sebelum waktu registrasi {kunjungan.Registrasi:dd-MM-yyyy HH:mm:ss}.");
            }
        }

        var kolom = new List<string> { "no_rawat", form.KolomTanggal };
        var args = new List<object?> { noRawat, form.KolomJam is null && !form.TanggalSaja ? waktu : waktu.Date };
        if (form.KolomJam is { } jam)
        {
            kolom.Add(jam);
            args.Add(waktu.TimeOfDay);
        }
        kolom.Add(form.KolomPemilik);
        args.Add(pemilik);
        foreach (var isian in form.Isian)
        {
            kolom.Add(isian.Kolom);
            var teks = nilai[isian.Kolom];
            if (isian.TanggalJam)
            {
                args.Add(teks.Length == 0 ? null : DateTime.ParseExact(teks, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                continue;
            }
            if (isian.Tanggal)
            {
                args.Add(teks.Length == 0
                    ? isian.NilaiTanggalKosong
                    : DateOnly.ParseExact(teks, "yyyy-MM-dd", CultureInfo.InvariantCulture));
                continue;
            }
            if (teks.Length > 0 && enumDb.TryGetValue(isian.Kolom, out var diterima)) teks = SesuaiDatabase(isian.Kolom, teks, diterima);
            // Pilihan dan angka hitungan yang kosong disimpan NULL; teks kosong tetap string kosong seperti Khanza.
            args.Add(teks.Length == 0 && isian.KosongSebagaiNull &&
                (isian.Pilihan is not null || isian.Otomatis || isian.LookupSql is not null) ? null : teks);
        }

        if (lama is null && form.NilaiSaatTambah is { } awal)
        {
            kolom.Add(awal.Kolom);
            args.Add(awal.Nilai);
        }

        try
        {
            if (lama is null)
                await db.ExecAsync($"INSERT INTO {form.Tabel} ({string.Join(',', kolom)}) VALUES ({string.Join(',', kolom.Select((_, i) => $"@p{i}"))})",
                    args.ToArray());
            else
            {
                var set = string.Join(',', kolom.Select((k, i) => $"{k}=@p{i}"));
                var (syarat, kunci) = Kunci(lama, args.Count);
                await db.ExecAsync($"UPDATE {form.Tabel} SET {set} WHERE {syarat}", [.. args, .. kunci]);
            }
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new InvalidOperationException(form.SatuPerKunjungan
                ? "Kunjungan ini sudah punya penilaian. Pilih data yang ada untuk mengubahnya."
                : form.TanggalSaja ? "Sudah ada catatan pada tanggal tersebut. Ganti tanggalnya."
                : "Sudah ada catatan pada waktu tersebut. Ganti jamnya.", ex);
        }
        if (form.Tabel == "mpp_evaluasi") await SimpanMasalahMppAsync(db, lama?.Waktu ?? waktu, waktu, masalahMpp ?? []);
        if (form.Rincian.Length > 0) await SimpanRincianAsync(db, kodeRincian ?? new Dictionary<string, IReadOnlyCollection<string>>());
        if (KolomAlergi is { } kolomAlergi) await AlergiPasien.SimpanAsync(db, noRawat, nilai[kolomAlergi]);
        await db.CommitAsync();
    }

    private async Task SimpanRincianAsync(Db db, IReadOnlyDictionary<string, IReadOnlyCollection<string>> pilihan)
    {
        foreach (var rincian in form.Rincian)
        {
            var dipilih = (pilihan.TryGetValue(rincian.Tabel, out var kode) ? kode : [])
                .Select(x => x.Trim()).Where(x => x.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var ada = (await db.QueryAsync($"SELECT {rincian.KolomKode} AS kode FROM {rincian.Tabel} WHERE no_rawat=@p0 FOR UPDATE", noRawat))
                .Select(row => row.S("kode")).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var dihapus in ada.Except(dipilih, StringComparer.OrdinalIgnoreCase))
                await db.ExecAsync($"DELETE FROM {rincian.Tabel} WHERE no_rawat=@p0 AND {rincian.KolomKode}=@p1", noRawat, dihapus);
            // Pertahankan baris yang masih dipilih agar ID integrasi yang telah diisi tidak hilang.
            foreach (var item in dipilih.Except(ada, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if (rincian.KolomNilaiTambahan is { Length: > 0 } kolomTambahan)
                        await db.ExecAsync($"INSERT INTO {rincian.Tabel} (no_rawat,{rincian.KolomKode},{kolomTambahan}) VALUES (@p0,@p1,@p2)",
                            noRawat, item, rincian.NilaiTambahan ?? "");
                    else
                        await db.ExecAsync($"INSERT INTO {rincian.Tabel} (no_rawat,{rincian.KolomKode}) VALUES (@p0,@p1)", noRawat, item);
                }
                catch (MySqlException ex) when (ex.Number == 1452)
                {
                    throw new InvalidOperationException($"Kode {rincian.Judul} {item} tidak ditemukan pada master yang dirujuk skema. Penyimpanan dibatalkan.", ex);
                }
            }
        }
    }

    private async Task SimpanMasalahMppAsync(Db db, DateTime waktuLama, DateTime waktuBaru, IReadOnlyCollection<string> kode)
    {
        await db.ExecAsync("DELETE FROM mpp_evaluasi_masalah WHERE no_rawat=@p0 AND tanggal=@p1", noRawat, waktuLama);
        foreach (var item in kode.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                await db.ExecAsync("INSERT INTO mpp_evaluasi_masalah (no_rawat,tanggal,kode_masalah) VALUES (@p0,@p1,@p2)", noRawat, waktuBaru, item);
            }
            catch (MySqlException ex) when (ex.Number == 1452)
            {
                throw new InvalidOperationException("Skema mpp_evaluasi_masalah tidak cocok dengan Master Masalah MPP. Penyimpanan dibatalkan; periksa foreign key kode_masalah sebelum melanjutkan.", ex);
            }
        }
    }

    public async Task HapusAsync(CatatanKlinis lama)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        await KunciAsync(db, lama);
        var (syarat, kunci) = Kunci(lama, 0);
        if (form.Tabel == "mpp_evaluasi")
            await db.ExecAsync("DELETE FROM mpp_evaluasi_masalah WHERE no_rawat=@p0 AND tanggal=@p1", noRawat, lama.Waktu);
        foreach (var rincian in form.Rincian)
            await db.ExecAsync($"DELETE FROM {rincian.Tabel} WHERE no_rawat=@p0", noRawat);
        await db.ExecAsync($"DELETE FROM {form.Tabel} WHERE {syarat}", kunci);
        await db.CommitAsync();
    }

    public async Task<CetakKlinis> CetakAsync(CatatanKlinis catatan)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        var (syarat, kunci) = Kunci(catatan, 0, "s.");
        var row = await db.FirstAsync($"{Pilih} WHERE {syarat}", kunci)
            ?? throw new InvalidOperationException("Catatan sudah tidak ada. Muat ulang daftar.");
        var terbaru = Baca(row);
        var kodeKedua = form.KolomPemilikKedua is { } kolom ? terbaru.Isi.GetValueOrDefault(kolom, "") : "";
        var namaKedua = kodeKedua.Length > 0 ? await NamaAnggotaTimAsync(db, kodeKedua, form.JenisPemilikKedua ?? form.Pemilik) : null;
        var idKedua = kodeKedua.Length > 0 ? await TandaTanganSurat.IdAsync(db, kodeKedua) : null;
        var kodeBedah = form.KolomPemilikKetiga is { } ketiga ? terbaru.Isi.GetValueOrDefault(ketiga, "") : "";
        var namaRincian = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rincian in form.Rincian)
        {
            if (!terbaru.KodeRincian.TryGetValue(rincian.Tabel, out var kode) || kode.Count == 0) continue;
            namaRincian[rincian.Tabel] = (await db.FirstAsync(
                $"SELECT GROUP_CONCAT(d.nama ORDER BY d.kode SEPARATOR ', ') AS nama FROM {rincian.Tabel} x " +
                $"JOIN ({rincian.LookupSql}) d ON d.kode=x.{rincian.KolomKode} WHERE x.no_rawat=@p0", noRawat))?.S("nama") ?? "";
        }
        return new(await KunjunganAsync(db), terbaru, await TandaTanganSurat.IdAsync(db, terbaru.Pemilik), namaKedua, idKedua)
        {
            DokterBedah = kodeBedah.Length == 0 ? null :
                (await NamaAnggotaTimAsync(db, kodeBedah, PemilikForm.Dokter), await TandaTanganSurat.IdAsync(db, kodeBedah)),
            NamaRincian = namaRincian,
        };
    }

    /// <summary>Mengunci baris tersimpan, memastikan belum berubah, lalu memeriksa hak ubah/hapus pada data itu.</summary>
    private async Task KunciAsync(Db db, CatatanKlinis lama)
    {
        var (syarat, kunci) = Kunci(lama, 0, "s.");
        var row = await db.FirstAsync($"{Pilih} WHERE {syarat} FOR UPDATE", kunci);
        if (row is null || !Baca(row).SamaDengan(lama))
            throw new InvalidOperationException("Catatan sudah diubah atau dihapus. Muat ulang daftar.");
        if (user.IsAdminUtama) return;
        var tersimpan = Baca(row);
        if (!tersimpan.Pemilik.Equals(user.UserId, StringComparison.OrdinalIgnoreCase) &&
            !PemilikTambahanCocok(form.KolomPemilikKedua) &&
            !PemilikTambahanCocok(form.KolomPemilikKetiga))
            throw new InvalidOperationException(form.KolomPemilikKedua is null
                ? $"Hanya bisa diubah atau dihapus oleh {form.SebutanPemilik} yang bersangkutan."
                : "Hanya salah satu pemilik catatan yang tersimpan yang boleh mengubah atau menghapus catatan ini.");

        bool PemilikTambahanCocok(string? kolom) => kolom is not null &&
            tersimpan.Isi.GetValueOrDefault(kolom, "").Equals(user.UserId, StringComparison.OrdinalIgnoreCase);

        var sekarang = (DateTime)(await db.ScalarAsync("SELECT NOW()"))!;
        if (form.Batas48Jam && sekarang - tersimpan.Waktu > Batas)
            throw new InvalidOperationException("Perubahan atau penghapusan data tidak boleh lebih dari 2 x 24 jam.");
        foreach (var kolom in form.KolomBatas48Jam)
        {
            var teksWaktu = tersimpan.Isi.GetValueOrDefault(kolom, "");
            if (teksWaktu.Length > 0 && DateTime.TryParseExact(teksWaktu, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var waktuKolom) && sekarang - waktuKolom > Batas)
                throw new InvalidOperationException("Perubahan atau penghapusan data tidak boleh lebih dari 2 x 24 jam dari tanggal operasi.");
        }
    }

    private Dictionary<string, string> Periksa(IReadOnlyDictionary<string, string> isi, CatatanKlinis? lama,
        KunjunganKlinis kunjungan, int maksAlergi)
    {
        var nilai = form.Isian.ToDictionary(i => i.Kolom, i => (isi.GetValueOrDefault(i.Kolom) ?? "").Trim());
        kunjungan.IsiKonteks(nilai);
        form.Hitung?.Invoke(nilai);
        foreach (var isian in form.Isian.Where(i => i.Tanggal && i.AktifJikaKolom is not null))
            if (nilai.GetValueOrDefault(isian.AktifJikaKolom!) != (isian.AktifJikaNilai ?? "Ya"))
                nilai[isian.Kolom] = "";
        foreach (var isian in form.Isian.Where(i => !i.Otomatis))
        {
            var teks = nilai[isian.Kolom];
            var tanggalWajibSaatAktif = isian.Tanggal && isian.AktifJikaKolom is { } kolomAktif &&
                nilai.GetValueOrDefault(kolomAktif) == (isian.AktifJikaNilai ?? "Ya");
            if ((isian.Wajib || lama is not null && isian.WajibUbah || tanggalWajibSaatAktif) && teks.Length == 0)
                throw new ArgumentException($"{isian.Label} wajib diisi.");
            var maks = maksAlergi > 0 && isian.Kolom == KolomAlergi ? maksAlergi : isian.Maks;
            if (maks > 0 && teks.Length > maks)
                throw new ArgumentException($"{isian.Label} maksimum {maks} karakter.");
            if (isian.Tanggal && teks.Length > 0 &&
                (!DateOnly.TryParseExact(teks, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tanggal) ||
                    tanggal.Year < 1000))
                throw new ArgumentException($"{isian.Label} tidak valid.");
            if (isian.TanggalJam && teks.Length > 0 &&
                (!DateTime.TryParseExact(teks, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tanggalJam) || tanggalJam.Year < 1000))
                throw new ArgumentException($"{isian.Label} harus berformat yyyy-MM-dd HH:mm:ss.");
            // Nilai lama di luar daftar (misalnya dari versi Khanza lain) boleh dipertahankan, tidak boleh dibuat baru.
            if (isian.Pilihan is { } pilihan && !pilihan.Contains(teks) && lama?.Isi.GetValueOrDefault(isian.Kolom) != teks)
                throw new ArgumentException($"Pilih {isian.Label} dari daftar.");
        }
        if (form.Periksa?.Invoke(nilai) is { } pesan) throw new ArgumentException(pesan);
        return nilai;
    }

    private string Pilih
    {
        get
        {
            var (tabel, kode, nama) = TabelPemilik;
            var masalah = form.Tabel == "mpp_evaluasi"
                ? ",(SELECT GROUP_CONCAT(x.kode_masalah ORDER BY x.kode_masalah SEPARATOR ',') FROM mpp_evaluasi_masalah x WHERE x.no_rawat=s.no_rawat AND x.tanggal=s.tanggal) AS __masalah_mpp"
                : "";
            var relasi = string.Concat(form.Rincian.Select((rincian, index) =>
                $",(SELECT GROUP_CONCAT(x.{rincian.KolomKode} ORDER BY x.{rincian.KolomKode} SEPARATOR ',') FROM {rincian.Tabel} x WHERE x.no_rawat=s.no_rawat) AS __rincian{index}"));
            if (!form.Isian.Any(i => i.NilaiTanggalKosong is not null))
                return $"SELECT s.*,m.{nama} AS nama_pemilik{masalah}{relasi} FROM {form.Tabel} s LEFT JOIN {tabel} m ON m.{kode}=s.{form.KolomPemilik}";
            var kolom = new List<string> { $"s.no_rawat AS no_rawat", $"s.{form.KolomTanggal} AS {form.KolomTanggal}" };
            if (form.KolomJam is { } jam) kolom.Add($"s.{jam} AS {jam}");
            kolom.Add($"s.{form.KolomPemilik} AS {form.KolomPemilik}");
            kolom.AddRange(form.Isian.Select(i => i.NilaiTanggalKosong is null
                ? $"s.{i.Kolom} AS {i.Kolom}"
                : $"DATE_FORMAT(s.{i.Kolom},'%Y-%m-%d') AS {i.Kolom}"));
            return $"SELECT {string.Join(",", kolom.Distinct(StringComparer.OrdinalIgnoreCase))},m.{nama} AS nama_pemilik{masalah}{relasi} FROM {form.Tabel} s LEFT JOIN {tabel} m ON m.{kode}=s.{form.KolomPemilik}";
        }
    }

    private (string Tabel, string Kode, string Nama) TabelPemilik => form.Pemilik switch
    {
        PemilikForm.Dokter => ("dokter", "kd_dokter", "nm_dokter"),
        PemilikForm.Pegawai => ("pegawai", "nik", "nama"),
        _ => ("petugas", "nip", "nama"),
    };

    private static async Task<string> NamaAnggotaTimAsync(Db db, string kode, PemilikForm jenis)
    {
        var (tabel, kolom, nama) = jenis switch
        {
            PemilikForm.Dokter => ("dokter", "kd_dokter", "nm_dokter"),
            PemilikForm.Pegawai => ("pegawai", "nik", "nama"),
            _ => ("petugas", "nip", "nama"),
        };
        return (await db.FirstAsync($"SELECT {nama} AS nama FROM {tabel} WHERE {kolom}=@p0", kode))?.S("nama")
            ?? throw new InvalidOperationException($"Anggota tim {kode} tidak terdaftar sebagai {jenis.ToString().ToLowerInvariant()}.");
    }

    private (string Syarat, object?[] Args) Kunci(CatatanKlinis catatan, int mulai, string awalan = "")
    {
        var syarat = $"{awalan}no_rawat=@p{mulai}";
        if (form.SatuPerKunjungan) return (syarat, [noRawat]);
        syarat += $" AND {awalan}{form.KolomTanggal}=@p{mulai + 1}";
        if (form.KolomJam is not { } jam) return (syarat, [noRawat, catatan.Waktu]);
        return ($"{syarat} AND {awalan}{jam}=@p{mulai + 2}", [noRawat, catatan.Waktu.Date, catatan.Waktu.TimeOfDay]);
    }

    private CatatanKlinis Baca(Row row)
    {
        var waktu = row.Dt(form.KolomTanggal) ?? throw new InvalidOperationException("Tanggal catatan tidak terbaca.");
        if (form.KolomJam is { } jam && row[jam] is TimeSpan t) waktu = waktu.Date + t;
        return new(waktu, row.S(form.KolomPemilik), row.S("nama_pemilik"),
            form.Isian.ToDictionary(i => i.Kolom, i => i.TanggalJam
                ? row.Dt(i.Kolom)?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? ""
                : i.Tanggal && i.NilaiTanggalKosong is { } sentinel
                    ? row.S(i.Kolom) == sentinel ? "" : row.S(i.Kolom)
                : i.Tanggal
                ? row.Dt(i.Kolom)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? ""
                : Convert.ToString(row[i.Kolom], CultureInfo.InvariantCulture) ?? ""))
        {
            MasalahMpp = form.Tabel == "mpp_evaluasi" && row.S("__masalah_mpp").Length > 0
                ? row.S("__masalah_mpp").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : [],
            KodeRincian = form.Rincian.Select((rincian, index) => new
                {
                    rincian.Tabel,
                    Kode = row.S($"__rincian{index}").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                })
                .ToDictionary(x => x.Tabel, x => (IReadOnlyList<string>)x.Kode, StringComparer.OrdinalIgnoreCase),
        };
    }

    private async Task<KunjunganKlinis> KunjunganAsync(Db db)
    {
        var r = await db.FirstAsync("""
            SELECT r.no_rkm_medis,p.nm_pasien,p.jk,p.tgl_lahir,r.umurdaftar,r.sttsumur,r.tgl_registrasi,r.jam_reg,
                   COALESCE(b.nama_bahasa,'') bahasa_pasien
            FROM reg_periksa r JOIN pasien p ON p.no_rkm_medis=r.no_rkm_medis
            LEFT JOIN bahasa_pasien b ON b.id=p.bahasa_pasien WHERE r.no_rawat=@p0
            """, noRawat) ?? throw new InvalidOperationException("Kunjungan tidak ditemukan.");
        var registrasi = (r.Dt("tgl_registrasi") ?? DateTime.MinValue).Date + (r["jam_reg"] is TimeSpan jam ? jam : TimeSpan.Zero);
        return new(noRawat, r.S("no_rkm_medis"), r.S("nm_pasien"), r.S("jk") == "P" ? "Perempuan" : "Laki-Laki",
            r.Dt("tgl_lahir"), $"{r.S("umurdaftar")} {r.S("sttsumur")}".Trim(), registrasi)
            { BahasaPasien = r.S("bahasa_pasien") };
    }

    private async Task<string> NamaPemilikAsync(Db db, string kode)
    {
        var (tabel, kolom, nama) = TabelPemilik;
        var row = await db.FirstAsync($"SELECT {nama} AS nama FROM {tabel} WHERE {kolom}=@p0", kode)
            ?? throw new InvalidOperationException(user.IsAdminUtama
                ? $"{kode} tidak terdaftar sebagai {form.SebutanPemilik}."
                : $"Akun yang login bukan {form.SebutanPemilik}.");
        return row.S("nama");
    }

    private void PastikanIzin()
    {
        if (!user.HasPermission(form.Izin)) throw new UnauthorizedAccessException($"Akun tidak memiliki hak {form.Judul}.");
        if (string.IsNullOrWhiteSpace(noRawat)) throw new ArgumentException("Pilih kunjungan terlebih dahulu.");
    }
}

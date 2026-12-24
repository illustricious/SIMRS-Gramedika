using System.Text.Json.Nodes;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Coder INA-CBG dan alamat halaman klaim. Klaimnya sendiri diproses aplikasi web webapps/inacbg milik Khanza.</summary>
public sealed class InacbgService(DatabaseSettings settings)
{
    public async Task<List<Row>> CoderAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT c.nik,p.nama,c.no_ik FROM inacbg_coder_nik c JOIN pegawai p ON p.nik=c.nik
            WHERE CONCAT_WS(' ',c.nik,p.nama,c.no_ik) LIKE @p0 ORDER BY p.nama
            """, "%" + cari.Trim() + "%");
    }

    public async Task<List<Row>> PegawaiAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("SELECT nik,nama FROM pegawai WHERE CONCAT_WS(' ',nik,nama) LIKE @p0 ORDER BY nama LIMIT 200",
            "%" + cari.Trim() + "%");
    }

    public async Task SimpanAsync(string nik, string noIk, bool ganti)
    {
        if (nik.Length == 0 || noIk.Trim().Length == 0) throw new InvalidOperationException("Pegawai dan NIK coder wajib diisi.");
        await using var db = await Db.OpenAsync(settings);
        if (!ganti && await db.CountAsync("SELECT COUNT(*) FROM inacbg_coder_nik WHERE nik=@p0", nik) > 0)
            throw new InvalidOperationException("Pegawai ini sudah terdaftar sebagai coder.");
        var ubah = await db.ExecAsync(ganti ? "UPDATE inacbg_coder_nik SET no_ik=@p1 WHERE nik=@p0"
            : "INSERT INTO inacbg_coder_nik (nik,no_ik) VALUES (@p0,@p1)", nik, noIk.Trim());
        if (ubah == 0) throw new InvalidOperationException("Data coder tidak ditemukan atau tidak berubah.");
    }

    public async Task HapusAsync(string nik)
    {
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("DELETE FROM inacbg_coder_nik WHERE nik=@p0", nik);
    }

    public async Task<string> NoIkAsync(string nik)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.StrAsync("SELECT no_ik FROM inacbg_coder_nik WHERE nik=@p0", nik) ?? "";
    }

    /// <summary>Alamat login otomatis halaman klaim, sama dengan yang dibuka Khanza.</summary>
    public string AlamatKlaim(string halaman, string coder)
    {
        var p = settings.KhanzaProperties;
        string user = p.GetValueOrDefault("USERHYBRIDWEB", ""), sandi = p.GetValueOrDefault("PASHYBRIDWEB", "");
        if (settings.WebUrl.Length == 0 || user.Length == 0 || sandi.Length == 0)
            throw new InvalidOperationException("Alamat web atau akun HYBRIDWEB belum ada. Impor database.xml Khanza lewat Pengaturan Koneksi.");
        if (coder.Length == 0) throw new InvalidOperationException("Akun ini belum punya NIK coder INA-CBG. Daftarkan di menu Coder NIK INACBG.");
        return Integrasi.Alamat(settings.WebUrl, "WebUrl").AbsoluteUri.TrimEnd('/') + "/inacbg/login.php?act=login" +
               $"&usere={Uri.EscapeDataString(user)}&passwordte={Uri.EscapeDataString(sandi)}&page={halaman}&codernik={Uri.EscapeDataString(coder)}";
    }
}

/// <summary>Riwayat Perawatan ICare BPJS: server mengembalikan alamat halaman riwayat peserta.</summary>
public sealed class IcareService(DatabaseSettings settings, BpjsClient? client = null)
{
    private readonly BpjsClient _client = client ?? new(settings);

    public async Task<List<Row>> DokterAsync(string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT kd_dokter_bpjs AS kode,nm_dokter_bpjs AS nama FROM maping_dokter_dpjpvclaim
            WHERE CONCAT_WS(' ',kd_dokter_bpjs,nm_dokter_bpjs) LIKE @p0 ORDER BY nm_dokter_bpjs
            """, "%" + cari.Trim() + "%");
    }

    public async Task<Uri> AlamatAsync(string noKartu, string kodeDokter)
    {
        if (noKartu.Trim().Length == 0) throw new InvalidOperationException("Nomor kartu atau NIK peserta wajib diisi.");
        if (!long.TryParse(kodeDokter.Trim(), out var dokter)) throw new InvalidOperationException("Kode dokter BPJS harus berupa angka.");
        var jawab = await _client.KirimAsync(HttpMethod.Post, LayananBpjs.ICare, "/validate",
            new JsonObject { ["param"] = noKartu.Trim(), ["kodedokter"] = dokter });
        return Integrasi.Alamat(jawab.Isi("url").Teks(), "Alamat ICare");
    }
}

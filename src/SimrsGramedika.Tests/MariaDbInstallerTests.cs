using System.Security.Cryptography;
using SimrsGramedika.Data.Setup;

namespace SimrsGramedika.Tests;

public sealed class MariaDbInstallerTests
{
    private sealed class PelakuPalsu(int kodeGagalDiLangkah = -1) : IPelakuProses
    {
        public List<(string Berkas, string[] Args, bool Admin, string? Stdin)> Panggilan { get; } = [];
        public Task<(int, string)> JalankanAsync(string berkas, IReadOnlyList<string> argumen, bool admin, string? stdin, CancellationToken ct)
        {
            Panggilan.Add((berkas, argumen.ToArray(), admin, stdin));
            return Task.FromResult(Panggilan.Count - 1 == kodeGagalDiLangkah ? (1, "galat: contoh password hunter2secret") : (0, ""));
        }
    }

    private sealed class UnduhPalsu(byte[] isi) : IPengunduh
    {
        public string? Url { get; private set; }
        public Task UnduhAsync(string url, string tujuan, IProgress<string>? lapor, CancellationToken ct)
        {
            Url = url;
            File.WriteAllBytes(tujuan, isi);
            return Task.CompletedTask;
        }
    }

    private sealed class Lapor : IProgress<string>
    {
        public List<string> Isi { get; } = [];
        public void Report(string value) => Isi.Add(value);
    }

    [Fact]
    public void Rencana_Windows_UnduhPeriksaLaluMsiSenyap()
    {
        var r = MariaDbInstaller.BuatRencana(JenisOs.Windows, "Rahasia12345", Path.GetTempPath(), 3307);
        Assert.Equal(2, r.Langkah.Count);
        Assert.StartsWith("https://archive.mariadb.org/", r.Langkah[0].UnduhDari);
        Assert.Equal(MariaDbInstaller.Sha256Msi, r.Langkah[0].Sha256);
        Assert.Equal(64, MariaDbInstaller.Sha256Msi.Length);
        var msi = r.Langkah[1];
        Assert.Equal("msiexec", msi.Berkas);
        Assert.True(msi.ButuhAdmin);
        Assert.Contains("/qn", msi.Argumen!);
        Assert.Contains("PORT=3307", msi.Argumen!);
        Assert.Contains("SERVICENAME=MariaDB", msi.Argumen!);
        Assert.DoesNotContain(msi.Argumen!, a => a.Contains("Rahasia12345"));   // rahasia hanya ditempel saat dijalankan
        Assert.Equal("root", r.Admin.User);
        Assert.Equal("Rahasia12345", r.Admin.Password);
        Assert.Equal(3307, r.Admin.Port);
    }

    [Theory]
    [InlineData(JenisOs.Debian, "apt-get")]
    [InlineData(JenisOs.Rpm, "dnf")]
    public void Rencana_Linux_PaketLayananDanAkunAdmin(JenisOs os, string pemasang)
    {
        var r = MariaDbInstaller.BuatRencana(os, "Rahasia12345");
        Assert.Equal([pemasang, "systemctl", "mariadb"], r.Langkah.Select(l => l.Berkas).ToArray());
        Assert.All(r.Langkah, l => Assert.True(l.ButuhAdmin));
        var akun = r.Langkah[2];
        Assert.Contains("CREATE USER IF NOT EXISTS 'simrs_admin'@'localhost'", akun.Stdin);
        Assert.Contains("WITH GRANT OPTION", akun.Stdin);
        Assert.DoesNotContain(akun.Argumen!, a => a.Contains("Rahasia12345")); // password lewat stdin, bukan argumen
        Assert.Equal(MariaDbInstaller.AdminLinux, r.Admin.User);
    }

    [Fact]
    public void Rencana_PasswordAcakBilaKosong_DanDitolakBilaBerbahaya()
    {
        var a = MariaDbInstaller.BuatRencana(JenisOs.Debian);
        var b = MariaDbInstaller.BuatRencana(JenisOs.Debian);
        Assert.True(a.Admin.Password.Length >= 24);
        Assert.NotEqual(a.Admin.Password, b.Admin.Password);
        foreach (var buruk in new[] { "pendek", "ada spasi123", "kutip'123456", "kutip\"123456", "garis\\miring1" })
            Assert.Throws<ServerSetupException>(() => MariaDbInstaller.BuatRencana(JenisOs.Debian, buruk));
        Assert.Throws<ServerSetupException>(() => MariaDbInstaller.BuatRencana(JenisOs.Windows, null, "", 0));
    }

    [Theory]
    [InlineData(JenisOs.MacOs, "Homebrew")]
    [InlineData(JenisOs.Lain, "manual")]
    public void Rencana_OsBelumDidukung_PesanJelas(JenisOs os, string kata)
        => Assert.Contains(kata, Assert.Throws<ServerSetupException>(() => MariaDbInstaller.BuatRencana(os)).Message);

    [Fact]
    public async Task Pasang_Linux_MenjalankanBerurutanDanPasswordTidakBocorKeLaporan()
    {
        var r = MariaDbInstaller.BuatRencana(JenisOs.Debian, "Rahasia12345");
        var pelaku = new PelakuPalsu();
        var lapor = new Lapor();
        await MariaDbInstaller.PasangAsync(r, pelaku, new UnduhPalsu([]), lapor);
        Assert.Equal(["apt-get", "systemctl", "mariadb"], pelaku.Panggilan.Select(p => p.Berkas).ToArray());
        Assert.Equal(["install", "-y", "mariadb-server"], pelaku.Panggilan[0].Args);
        Assert.Contains("Rahasia12345", pelaku.Panggilan[2].Stdin);
        Assert.DoesNotContain(lapor.Isi, s => s.Contains("Rahasia12345"));
        Assert.Equal("MariaDB terpasang", lapor.Isi[^1]);
    }

    [Fact]
    public async Task Pasang_LangkahGagal_BerhentiDanMenyaringPassword()
    {
        var r = MariaDbInstaller.BuatRencana(JenisOs.Debian, "hunter2secret");
        var pelaku = new PelakuPalsu(kodeGagalDiLangkah: 1);
        var e = await Assert.ThrowsAsync<ServerSetupException>(() => MariaDbInstaller.PasangAsync(r, pelaku, new UnduhPalsu([])));
        Assert.Equal(2, pelaku.Panggilan.Count);      // langkah ke-3 tidak dijalankan
        Assert.Contains("gagal", e.Message);
        Assert.DoesNotContain("hunter2secret", e.Message);
    }

    [Fact]
    public async Task Pasang_Windows_ChecksumCocok_MsiDijalankanDenganPasswordTertempel()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var isi = "bukan msi sungguhan"u8.ToArray();
            var r = MariaDbInstaller.BuatRencana(JenisOs.Windows, "Rahasia12345", folder);
            var langkah = r.Langkah.ToList();
            langkah[0] = langkah[0] with { Sha256 = Convert.ToHexString(SHA256.HashData(isi)).ToLowerInvariant() };
            var pelaku = new PelakuPalsu();
            var unduh = new UnduhPalsu(isi);
            await MariaDbInstaller.PasangAsync(r with { Langkah = langkah }, pelaku, unduh);
            Assert.Equal(MariaDbInstaller.UrlMsi, unduh.Url);
            var p = Assert.Single(pelaku.Panggilan);
            Assert.Equal("msiexec", p.Berkas);
            Assert.Contains("PASSWORD=Rahasia12345", p.Args);
            Assert.True(p.Admin);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public async Task Pasang_Windows_ChecksumSalah_BerkasDibuangDanTidakDijalankan()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var r = MariaDbInstaller.BuatRencana(JenisOs.Windows, "Rahasia12345", folder);
            var pelaku = new PelakuPalsu();
            var e = await Assert.ThrowsAsync<ServerSetupException>(() => MariaDbInstaller.PasangAsync(r, pelaku, new UnduhPalsu("berkas palsu"u8.ToArray())));
            Assert.Contains("Checksum", e.Message);
            Assert.Empty(pelaku.Panggilan);
            Assert.Empty(Directory.GetFiles(folder));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public async Task Pasang_MenolakUnduhanTanpaHttps()
    {
        var r = new RencanaPasang(JenisOs.Windows, [new("x", UnduhDari: "http://contoh.test/a.msi", UnduhKe: "a.msi")], new() , "");
        await Assert.ThrowsAsync<ServerSetupException>(() => MariaDbInstaller.PasangAsync(r, new PelakuPalsu(), new UnduhPalsu([])));
    }
}

using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Setup;

namespace SimrsGramedika.Tests;

public sealed class ServerSetupTests
{
    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("SIMRS_SETUP_SERVER_FIXTURE_PORT"), out _))
                Skip = "Memerlukan server MariaDB sementara (tahap SETUP_SERVER).";
        }
    }

    [Fact]
    public void Skema_BawaanTerbacaTanpaDuplikat()
    {
        var t = SkemaKhanza.Bawaan();
        Assert.True(t.Count > 1000);
        Assert.Equal(t.Count, t.Select(x => x.Nama).Distinct().Count());
        Assert.Contains(t, x => x.Nama == "admin");
        Assert.Contains(t, x => x.Nama == "reg_periksa");
        Assert.DoesNotContain(t, x => x.Ddl.Contains("INSERT INTO", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Skema_Baca_MengambilYangPertamaBilaDobel()
    {
        var t = SkemaKhanza.Baca("CREATE TABLE `a` (\n `x` int\n) ENGINE=InnoDB;\nCREATE TABLE `a` (\n `y` int\n) ENGINE=InnoDB;\nCREATE TABLE `b` (\n `z` int\n) ENGINE=MyISAM;");
        Assert.Equal(["a", "b"], t.Select(x => x.Nama).ToArray());
        Assert.Contains("`x`", t[0].Ddl);
    }

    [Theory]
    [InlineData("1sik", "simrs", "localhost")]
    [InlineData("sik; DROP DATABASE x", "simrs", "localhost")]
    [InlineData("sik", "si`mrs", "localhost")]
    [InlineData("sik", "simrs", "loc alhost")]
    [InlineData("sik", "simrs", "x'; --")]
    public async Task Pasang_MenolakNamaTidakAman(string db, string user, string host)
    {
        var svc = new ServerSetupService(new DatabaseSettings { Port = 1 });
        await Assert.ThrowsAsync<ServerSetupException>(() => svc.PasangAsync(new ServerSetupOptions(db, user, host)));
    }

    [Fact]
    public async Task Periksa_ServerMati_TidakMelempar()
    {
        var s = await new ServerSetupService(new DatabaseSettings { Host = "127.0.0.1", Port = 1 }).PeriksaAsync();
        Assert.False(s.Terhubung);
        Assert.False(string.IsNullOrEmpty(s.Galat));
    }

    private static DatabaseSettings Root() => new() { Host = "127.0.0.1", User = "root", Port = int.Parse(Environment.GetEnvironmentVariable("SIMRS_SETUP_SERVER_FIXTURE_PORT")!) };

    /// <summary>Menjalankan SELECT skalar; profil dengan user aplikasi memakai databasenya, root memakai koneksi server.</summary>
    private static async Task<long> Hitung(DatabaseSettings s, string sql)
    {
        await using var c = new MySqlConnection(s.User == "root" ? s.ToServerConnectionString() : s.ToConnectionString());
        await c.OpenAsync();
        await using var cmd = new MySqlCommand(sql, c);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    private static async Task Jalankan(DatabaseSettings s, string sql)
    {
        await using var c = new MySqlConnection(s.User == "root" ? s.ToServerConnectionString() : s.ToConnectionString());
        await c.OpenAsync();
        await using var cmd = new MySqlCommand(sql, c);
        await cmd.ExecuteNonQueryAsync();
    }

    [FixtureFact]
    public async Task Pasang_MembuatDatabaseUserDanAdminUtama()
    {
        var root = Root();
        var svc = new ServerSetupService(root);
        var status = await svc.PeriksaAsync();
        Assert.True(status.Terhubung);
        Assert.True(status.Mariadb);
        Assert.Contains("information_schema", status.Database);

        var langkah = new List<string>();
        var hasil = await svc.PasangAsync(new ServerSetupOptions("simrs_setup_a", "simrs_a", "localhost", NamaProfil: "Server Uji"), new Progress<string>(langkah.Add));
        var jumlah = SkemaKhanza.Bawaan().Count;
        Assert.Equal(jumlah, hasil.JumlahTabel);
        Assert.True(hasil.PasswordAplikasiDibuat);
        Assert.Equal("Server Uji", hasil.Profil.Name);
        Assert.Equal("simrs_setup_a", hasil.Profil.Database);
        Assert.True(hasil.Profil.Password.Length >= 24);
        Assert.True(hasil.AdminUtamaPassword.Length >= 16);
        Assert.NotEmpty(langkah);

        // Profil hasil bisa masuk dan melihat semua tabel; Admin Utama cocok dengan cara login Khanza.
        Assert.Equal(jumlah, await Hitung(hasil.Profil, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()"));
        Assert.Equal(1, await Hitung(hasil.Profil, $"SELECT COUNT(*) FROM admin WHERE usere=AES_ENCRYPT('admin','nur') AND passworde=AES_ENCRYPT('{hasil.AdminUtamaPassword}','windi')"));
        Assert.Equal(0, await Hitung(hasil.Profil, "SELECT COUNT(*) FROM admin WHERE usere=AES_ENCRYPT('admin','nur') AND passworde=AES_ENCRYPT('salah','windi')"));
        // Kunci asing ikut terbentuk, seperti di Khanza.
        Assert.True(await Hitung(hasil.Profil, "SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS WHERE TABLE_SCHEMA=DATABASE() AND CONSTRAINT_TYPE='FOREIGN KEY'") > 100);
        // User aplikasi hanya berhak atas database itu: tidak bisa membuat database lain.
        await Assert.ThrowsAnyAsync<MySqlException>(() => Jalankan(hasil.Profil, "CREATE DATABASE simrs_setup_liar"));
        Assert.Equal(0, await Hitung(root, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA='simrs_setup_a' AND TABLE_NAME='nama_yang_tidak_ada'"));

        // Database berisi tabel dan user yang sudah ada tidak boleh ditimpa.
        var ada = await Assert.ThrowsAsync<ServerSetupException>(() => svc.PasangAsync(new ServerSetupOptions("simrs_setup_a", "simrs_b")));
        Assert.Contains("sudah berisi", ada.Message);
        var userAda = await Assert.ThrowsAsync<ServerSetupException>(() => svc.PasangAsync(new ServerSetupOptions("simrs_setup_b", "simrs_a")));
        Assert.Contains("sudah ada", userAda.Message);
        Assert.Equal(0, await Hitung(root, "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME='simrs_setup_b'"));
        Assert.Equal(jumlah, await Hitung(hasil.Profil, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()"));

        await Jalankan(root, "DROP DATABASE simrs_setup_a");
        await Jalankan(root, "DROP USER 'simrs_a'@'localhost'");
        await Jalankan(root, "DROP USER 'simrs_a'@'127.0.0.1'");
    }

    [FixtureFact]
    public async Task Pasang_Gagal_MembatalkanSemuaYangDibuat()
    {
        var root = Root();
        var rusak = new List<(string Nama, string Ddl)>
        {
            ("admin", "CREATE TABLE `admin` (`usere` text, `passworde` text) ENGINE=MyISAM;"),
            ("rusak", "CREATE TABLE `rusak` (`x` int, KEY `k` (`tidak_ada`)) ENGINE=InnoDB;"),
        };
        var svc = new ServerSetupService(root, rusak);

        // Database baru: dibatalkan seluruhnya, termasuk user.
        await Assert.ThrowsAnyAsync<Exception>(() => svc.PasangAsync(new ServerSetupOptions("simrs_setup_c", "simrs_c")));
        Assert.Equal(0, await Hitung(root, "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME='simrs_setup_c'"));
        Assert.Equal(0, await Hitung(root, "SELECT COUNT(*) FROM mysql.user WHERE User='simrs_c'"));

        // Database kosong yang sudah ada: tetap ada, tetapi tabel buatan pemasangan dibuang.
        await Jalankan(root, "CREATE DATABASE simrs_setup_d");
        await Assert.ThrowsAnyAsync<Exception>(() => svc.PasangAsync(new ServerSetupOptions("simrs_setup_d", "simrs_d")));
        Assert.Equal(1, await Hitung(root, "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME='simrs_setup_d'"));
        Assert.Equal(0, await Hitung(root, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA='simrs_setup_d'"));
        Assert.Equal(0, await Hitung(root, "SELECT COUNT(*) FROM mysql.user WHERE User='simrs_d'"));
        await Jalankan(root, "DROP DATABASE simrs_setup_d");

        // Database yang sudah berisi tidak disentuh sama sekali.
        await Jalankan(root, "CREATE DATABASE simrs_setup_e");
        await Jalankan(root, "CREATE TABLE simrs_setup_e.milik_rs (id int)");
        await Assert.ThrowsAsync<ServerSetupException>(() => svc.PasangAsync(new ServerSetupOptions("simrs_setup_e", "simrs_e")));
        Assert.Equal(1, await Hitung(root, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA='simrs_setup_e'"));
        await Jalankan(root, "DROP DATABASE simrs_setup_e");
    }
}

using System.Globalization;
using MySqlConnector;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

public sealed record TiketLoket(DateTime Waktu, string Nomor);

public sealed class TiketLoketRepository(DatabaseSettings settings)
{
    public async Task<TiketLoket> PratinjauAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        return await NomorBerikutnyaAsync(db);
    }

    public async Task<TiketLoket> AmbilAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        for (var percobaan = 1; ; percobaan++)
        {
            var tiket = await NomorBerikutnyaAsync(db);
            try
            {
                await db.ExecAsync("INSERT INTO antriloketcetak(tanggal,jam,nomor) VALUES (@p0,@p1,@p2)",
                    tiket.Waktu.Date, tiket.Waktu.TimeOfDay, tiket.Nomor);
                return tiket;
            }
            catch (MySqlException ex) when (ex.Number == 1062 && percobaan < 8)
            {
                // Java and Gramedika share the unique key on (tanggal, nomor).
            }
            catch (MySqlException ex) when (ex.Number == 1062)
            {
                throw new InvalidOperationException("Nomor sedang diambil dari loket lain. Coba lagi.", ex);
            }
        }
    }

    private static async Task<TiketLoket> NomorBerikutnyaAsync(Db db)
    {
        var data = (await db.FirstAsync("""
            SELECT NOW() AS waktu, COALESCE(MAX(CAST(nomor AS UNSIGNED)),0) AS terbesar
            FROM antriloketcetak WHERE tanggal=CURRENT_DATE
            """))!;
        var terbesar = data.D("terbesar");
        if (terbesar >= 9999)
            throw new InvalidOperationException("Nomor antrean hari ini sudah mencapai batas 9999.");
        return new(data.Dt("waktu")!.Value, ((int)terbesar + 1).ToString("D3", CultureInfo.InvariantCulture));
    }
}

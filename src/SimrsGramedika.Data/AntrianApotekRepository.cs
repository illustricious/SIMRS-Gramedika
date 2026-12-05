using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data;

public sealed class AntrianApotekRepository(DatabaseSettings settings)
{
    public async Task<AntrianLoketCall?> BacaAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        var row = await db.FirstAsync("SELECT loket,antrian FROM antriapotek LIMIT 1");
        return row is null ? null : new((int)row.D("loket"), (int)row.D("antrian"));
    }

    public async Task PanggilAsync(int loket, int nomor)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(loket, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(loket, 9);
        ArgumentOutOfRangeException.ThrowIfNegative(nomor);
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("LOCK TABLES antriapotek WRITE");
        try
        {
            var ada = await db.CountAsync("SELECT COUNT(*) FROM antriapotek WHERE loket=@p0 AND antrian=@p1", loket, nomor);
            if (ada == 0)
                await db.ExecAsync("INSERT INTO antriapotek(loket,antrian) VALUES (@p0,@p1)", loket, nomor);
            else if (ada > 1)
                await db.ExecAsync("DELETE FROM antriapotek WHERE loket=@p0 AND antrian=@p1 LIMIT @p2", loket, nomor, ada - 1);
            await db.ExecAsync("DELETE FROM antriapotek WHERE loket<>@p0 OR antrian<>@p1", loket, nomor);
        }
        finally { await db.ExecAsync("UNLOCK TABLES"); }
    }

    public async Task StopAsync()
    {
        await using var db = await Db.OpenAsync(settings);
        await db.ExecAsync("DELETE FROM antriapotek");
    }
}

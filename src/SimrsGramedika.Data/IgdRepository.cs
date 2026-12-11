using Microsoft.EntityFrameworkCore;
using SimrsGramedika.Core.Entities;

namespace SimrsGramedika.Data;

/// <summary>Row for the "belum triase" IGD queue.</summary>
public record IgdAntrianItem(
    string NoRawat, string NoRekamMedis, string NamaPasien,
    DateOnly? TanggalRegistrasi, TimeOnly? JamRegistrasi, string? NamaPoli);

public interface IIgdRepository
{
    /// <summary>reg_periksa rows at an IGD/UGD poliklinik with no data_triase_igd row yet.</summary>
    Task<IReadOnlyList<IgdAntrianItem>> GetAntrianBelumTriaseAsync(DateOnly fromDate, DateOnly toDate, CancellationToken ct = default);

    Task<IReadOnlyList<MasterTriaseKasus>> GetMacamKasusAsync(CancellationToken ct = default);

    /// <summary>Real INSERT into data_triase_igd.</summary>
    Task SaveTriaseAsync(TriaseIgd triase, TriaseIgdLanjutan lanjutan, CancellationToken ct = default);
}

public class IgdRepository(SimrsGramedikaDbContext db) : IIgdRepository
{
    /// <summary>
    /// Khanza's "IGD" isn't a separate patient-type flag — it's just a
    /// poliklinik like any other (kd_poli). These are the codes whose
    /// nm_poli matched "IGD"/"UGD"/"GAWAT" on the real DB when this was
    /// written (see docs/handover/04-HISTORY.md) — hardcoded rather than a
    /// nm_poli LIKE query so this stays stable if someone renames a poli.
    /// </summary>
    private static readonly string[] IgdKodePoli = ["IGD", "U0020", "IGD2", "IGD3", "IGDK"];

    public async Task<IReadOnlyList<IgdAntrianItem>> GetAntrianBelumTriaseAsync(DateOnly fromDate, DateOnly toDate, CancellationToken ct = default)
    {
        var sudahTriase = db.TriaseIgdSet.Select(t => t.NoRawat);

        var query =
            from r in db.RegPeriksaSet
            join p in db.PasienSet on r.NoRekamMedis equals p.NoRekamMedis
            join poli in db.PoliklinikSet on r.KodePoli equals poli.KodePoli into poliJoin
            from poli in poliJoin.DefaultIfEmpty()
            where r.TanggalRegistrasi >= fromDate && r.TanggalRegistrasi <= toDate
                  && r.KodePoli != null && IgdKodePoli.Contains(r.KodePoli)
                  && !sudahTriase.Contains(r.NoRawat)
            orderby r.TanggalRegistrasi descending, r.JamRegistrasi descending
            select new IgdAntrianItem(
                r.NoRawat, r.NoRekamMedis, p.NamaPasien,
                r.TanggalRegistrasi, r.JamRegistrasi, poli != null ? poli.NamaPoli : null);

        return await query.ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MasterTriaseKasus>> GetMacamKasusAsync(CancellationToken ct = default)
        => await db.MasterTriaseKasusSet.OrderBy(m => m.MacamKasus).ToListAsync(ct);

    public async Task<IReadOnlyList<PegawaiPilihan>> CariPetugasTriaseAsync(string pencarian, CancellationToken ct = default)
    {
        var kata = pencarian.Trim();
        return await db.PegawaiSet.AsNoTracking().Where(p => p.Nik != "-" &&
                (kata == "" || p.Nik.Contains(kata) || p.Nama.Contains(kata)))
            .OrderBy(p => p.Nama).ThenBy(p => p.Nik).Take(50)
            .Select(p => new PegawaiPilihan(p.Nik, p.Nama)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TriaseKriteria>> GetKriteriaSkalaAsync(int tingkat, CancellationToken ct = default)
    {
        var query = tingkat switch
        {
            1 => db.Database.SqlQuery<TriaseKriteria>($"SELECT kode_skala1 AS Kode,pengkajian_skala1 AS Nama FROM master_triase_skala1 ORDER BY kode_skala1"),
            2 => db.Database.SqlQuery<TriaseKriteria>($"SELECT kode_skala2 AS Kode,pengkajian_skala2 AS Nama FROM master_triase_skala2 ORDER BY kode_skala2"),
            3 => db.Database.SqlQuery<TriaseKriteria>($"SELECT kode_skala3 AS Kode,pengkajian_skala3 AS Nama FROM master_triase_skala3 ORDER BY kode_skala3"),
            4 => db.Database.SqlQuery<TriaseKriteria>($"SELECT kode_skala4 AS Kode,pengkajian_skala4 AS Nama FROM master_triase_skala4 ORDER BY kode_skala4"),
            5 => db.Database.SqlQuery<TriaseKriteria>($"SELECT kode_skala5 AS Kode,pengkajian_skala5 AS Nama FROM master_triase_skala5 ORDER BY kode_skala5"),
            _ => throw new ArgumentOutOfRangeException(nameof(tingkat))
        };
        return await query.ToListAsync(ct);
    }

    private static void PeriksaLanjutan(TriaseIgdLanjutan lanjutan)
    {
        if (string.IsNullOrWhiteSpace(lanjutan.Keluhan) || string.IsNullOrWhiteSpace(lanjutan.Catatan) ||
            string.IsNullOrWhiteSpace(lanjutan.NikPetugas) || lanjutan.KodeSkala.Count == 0 ||
            lanjutan.KodeSkala.Any(k => k.Length != 3))
            throw new InvalidOperationException("Isi anamnesa/keluhan, catatan, petugas dan pilih setidaknya satu kriteria triase.");
        if (lanjutan.Primer && lanjutan.Plan is not ("Ruang Resusitasi" or "Ruang Kritis") ||
            !lanjutan.Primer && lanjutan.Plan is not ("Zona Kuning" or "Zona Hijau"))
            throw new InvalidOperationException("Keputusan triase tidak sesuai kategori.");
    }

    public async Task SaveTriaseAsync(TriaseIgd triase, TriaseIgdLanjutan lanjutan, CancellationToken ct = default)
    {
        PeriksaLanjutan(lanjutan);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TriaseIgdSet.Add(triase);
        await db.SaveChangesAsync(ct);
        await TulisLanjutanAsync(triase, lanjutan, ct);
        await tx.CommitAsync(ct);
    }

    private async Task TulisLanjutanAsync(TriaseIgd triase, TriaseIgdLanjutan lanjutan, CancellationToken ct)
    {
        var skala = lanjutan.Primer ? new[] { 1, 2 } : new[] { 3, 4, 5 };
        if (lanjutan.Primer)
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO data_triase_igdprimer(no_rawat,keluhan_utama,kebutuhan_khusus,catatan,plan,tanggaltriase,nik,id_observation_skala) VALUES({triase.NoRawat},{lanjutan.Keluhan},{lanjutan.KebutuhanKhusus},{lanjutan.Catatan},{lanjutan.Plan},{triase.TanggalKunjungan},{lanjutan.NikPetugas},'')", ct);
        else
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO data_triase_igdsekunder(no_rawat,anamnesa_singkat,catatan,plan,tanggaltriase,nik,id_observation_skala) VALUES({triase.NoRawat},{lanjutan.Keluhan},{lanjutan.Catatan},{lanjutan.Plan},{triase.TanggalKunjungan},{lanjutan.NikPetugas},'')", ct);

        foreach (var kode in lanjutan.KodeSkala.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var tersimpan = false;
            foreach (var tingkat in skala)
            {
                var ada = tingkat switch
                {
                    1 => await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM master_triase_skala1 WHERE kode_skala1 = {kode}").SingleAsync(ct),
                    2 => await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM master_triase_skala2 WHERE kode_skala2 = {kode}").SingleAsync(ct),
                    3 => await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM master_triase_skala3 WHERE kode_skala3 = {kode}").SingleAsync(ct),
                    4 => await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM master_triase_skala4 WHERE kode_skala4 = {kode}").SingleAsync(ct),
                    5 => await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM master_triase_skala5 WHERE kode_skala5 = {kode}").SingleAsync(ct),
                    _ => 0
                };
                if (ada > 0)
                {
                    switch (tingkat)
                    {
                        case 1: await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO data_triase_igddetail_skala1(no_rawat,kode_skala1) VALUES({triase.NoRawat},{kode})", ct); break;
                        case 2: await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO data_triase_igddetail_skala2(no_rawat,kode_skala2) VALUES({triase.NoRawat},{kode})", ct); break;
                        case 3: await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO data_triase_igddetail_skala3(no_rawat,kode_skala3) VALUES({triase.NoRawat},{kode})", ct); break;
                        case 4: await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO data_triase_igddetail_skala4(no_rawat,kode_skala4) VALUES({triase.NoRawat},{kode})", ct); break;
                        case 5: await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO data_triase_igddetail_skala5(no_rawat,kode_skala5) VALUES({triase.NoRawat},{kode})", ct); break;
                    }
                    tersimpan = true;
                    break;
                }
            }
            if (!tersimpan) throw new InvalidOperationException($"Kriteria skala {kode} tidak ditemukan pada kategori triase yang dipilih.");
        }
    }

    private static readonly string[] TabelAnak =
    [
        "data_triase_igdprimer", "data_triase_igdsekunder", "data_triase_igddetail_skala1", "data_triase_igddetail_skala2",
        "data_triase_igddetail_skala3", "data_triase_igddetail_skala4", "data_triase_igddetail_skala5",
    ];

    private async Task HapusAnakAsync(string noRawat, CancellationToken ct)
    {
        foreach (var tabel in TabelAnak)
            await db.Database.ExecuteSqlRawAsync($"DELETE FROM {tabel} WHERE no_rawat = {{0}}", [noRawat], ct);
    }

    /// <summary>Petugas (nik) yang mengisi triase, dari baris primer atau sekunder.</summary>
    private async Task<string> PemilikAsync(string noRawat, CancellationToken ct)
    {
        var nik = await db.Database.SqlQuery<string>($"SELECT nik AS Value FROM data_triase_igdprimer WHERE no_rawat = {noRawat} UNION SELECT nik AS Value FROM data_triase_igdsekunder WHERE no_rawat = {noRawat}").ToListAsync(ct);
        return nik.FirstOrDefault() ?? "";
    }

    private async Task PastikanBolehAsync(string noRawat, string userId, bool adminUtama, string aksi, CancellationToken ct)
    {
        if (!await db.TriaseIgdSet.AnyAsync(t => t.NoRawat == noRawat, ct)) throw new InvalidOperationException("Data triase tidak ditemukan.");
        if (!adminUtama && !string.Equals(await PemilikAsync(noRawat, ct), userId, StringComparison.Ordinal))
            throw new InvalidOperationException($"Hanya bisa {aksi} oleh petugas yang bersangkutan.");
    }

    private sealed record BarisLanjutan(string Keluhan, string Kebutuhan, string Catatan, string Plan, string Nik);

    /// <summary>Triase yang tersimpan beserta kategori, petugas dan kode skalanya, untuk diubah. <c>null</c> bila tidak ada.</summary>
    public async Task<(TriaseIgd Triase, TriaseIgdLanjutan Lanjutan)?> GetTriaseAsync(string noRawat, CancellationToken ct = default)
    {
        var triase = await db.TriaseIgdSet.AsNoTracking().SingleOrDefaultAsync(t => t.NoRawat == noRawat, ct);
        if (triase is null) return null;
        var primer = (await db.Database.SqlQuery<BarisLanjutan>($"SELECT keluhan_utama AS Keluhan,kebutuhan_khusus AS Kebutuhan,catatan AS Catatan,plan AS Plan,nik AS Nik FROM data_triase_igdprimer WHERE no_rawat = {noRawat}").ToListAsync(ct)).FirstOrDefault();
        var sekunder = primer is null
            ? (await db.Database.SqlQuery<BarisLanjutan>($"SELECT anamnesa_singkat AS Keluhan,'-' AS Kebutuhan,catatan AS Catatan,plan AS Plan,nik AS Nik FROM data_triase_igdsekunder WHERE no_rawat = {noRawat}").ToListAsync(ct)).FirstOrDefault()
            : null;
        var baris = primer ?? sekunder ?? new BarisLanjutan("", "-", "", "", "");
        var kode = new List<string>();
        kode.AddRange(await db.Database.SqlQuery<string>($"SELECT kode_skala1 AS Value FROM data_triase_igddetail_skala1 WHERE no_rawat = {noRawat}").ToListAsync(ct));
        kode.AddRange(await db.Database.SqlQuery<string>($"SELECT kode_skala2 AS Value FROM data_triase_igddetail_skala2 WHERE no_rawat = {noRawat}").ToListAsync(ct));
        kode.AddRange(await db.Database.SqlQuery<string>($"SELECT kode_skala3 AS Value FROM data_triase_igddetail_skala3 WHERE no_rawat = {noRawat}").ToListAsync(ct));
        kode.AddRange(await db.Database.SqlQuery<string>($"SELECT kode_skala4 AS Value FROM data_triase_igddetail_skala4 WHERE no_rawat = {noRawat}").ToListAsync(ct));
        kode.AddRange(await db.Database.SqlQuery<string>($"SELECT kode_skala5 AS Value FROM data_triase_igddetail_skala5 WHERE no_rawat = {noRawat}").ToListAsync(ct));
        return (triase, new TriaseIgdLanjutan(sekunder is null, baris.Keluhan, baris.Kebutuhan, baris.Catatan, baris.Plan, baris.Nik, kode));
    }

    /// <summary>Mengganti isi triase; seperti Java, baris primer, sekunder dan skala lama dihapus lalu ditulis ulang.</summary>
    public async Task UbahTriaseAsync(TriaseIgd triase, TriaseIgdLanjutan lanjutan, string userId, bool adminUtama, CancellationToken ct = default)
    {
        PeriksaLanjutan(lanjutan);
        await PastikanBolehAsync(triase.NoRawat, userId, adminUtama, "diganti", ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lama = await db.TriaseIgdSet.SingleAsync(t => t.NoRawat == triase.NoRawat, ct);
        lama.TanggalKunjungan = triase.TanggalKunjungan;
        lama.CaraMasuk = triase.CaraMasuk;
        lama.AlatTransportasi = triase.AlatTransportasi;
        lama.AlasanKedatangan = triase.AlasanKedatangan;
        lama.KeteranganKedatangan = triase.KeteranganKedatangan;
        lama.KodeKasus = triase.KodeKasus;
        lama.TekananDarah = triase.TekananDarah;
        lama.Nadi = triase.Nadi;
        lama.Pernapasan = triase.Pernapasan;
        lama.Suhu = triase.Suhu;
        lama.SaturasiO2 = triase.SaturasiO2;
        lama.Nyeri = triase.Nyeri;
        await db.SaveChangesAsync(ct);
        await HapusAnakAsync(triase.NoRawat, ct);
        await TulisLanjutanAsync(lama, lanjutan, ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>Menghapus triase beserta baris primer, sekunder dan skala; hanya Admin Utama atau petugas pengisinya.</summary>
    public async Task HapusTriaseAsync(string noRawat, string userId, bool adminUtama, CancellationToken ct = default)
    {
        await PastikanBolehAsync(noRawat, userId, adminUtama, "dihapus", ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await HapusAnakAsync(noRawat, ct);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM data_triase_igd WHERE no_rawat = {0}", [noRawat], ct);
        await tx.CommitAsync(ct);
    }
}

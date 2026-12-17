using System.Reflection;
using System.Text.RegularExpressions;

namespace SimrsGramedika.Data.Setup;

/// <summary>
/// Struktur tabel SIMRS Khanza yang ikut terpasang di aplikasi (docs/audit/schema_sik.sql, hanya CREATE TABLE tanpa data).
/// Dump sumber memuat beberapa tabel dua kali; yang pertama dipakai, sama seperti skrip fixture.
/// </summary>
public static partial class SkemaKhanza
{
    public const string NamaResource = "schema_sik.sql";

    [GeneratedRegex(@"CREATE TABLE `(\w+)` \(.*?ENGINE=[^;]*;", RegexOptions.Singleline)]
    private static partial Regex Pola();

    /// <summary>Daftar (nama tabel, DDL) tanpa duplikat, dengan urutan seperti di dump.</summary>
    public static IReadOnlyList<(string Nama, string Ddl)> Baca(string sql)
    {
        var sudah = new HashSet<string>(StringComparer.Ordinal);
        var hasil = new List<(string, string)>();
        foreach (Match m in Pola().Matches(sql))
            if (sudah.Add(m.Groups[1].Value)) hasil.Add((m.Groups[1].Value, m.Value));
        return hasil;
    }

    /// <summary>Skema yang dibundel di assembly ini.</summary>
    public static IReadOnlyList<(string Nama, string Ddl)> Bawaan()
    {
        using var s = typeof(SkemaKhanza).Assembly.GetManifestResourceStream(NamaResource)
            ?? throw new InvalidOperationException("Skema Khanza tidak ikut terpasang di aplikasi.");
        using var r = new StreamReader(s);
        return Baca(r.ReadToEnd());
    }
}

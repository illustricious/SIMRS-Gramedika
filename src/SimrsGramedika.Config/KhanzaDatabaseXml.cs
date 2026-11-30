using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace SimrsGramedika.Config;

public static class KhanzaDatabaseXml
{
    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
    {
        "HOST", "PORT", "DATABASE", "USER", "PAS", "HOSTHYBRIDWEB", "PORTWEB", "HYBRIDWEB",
        "AKTIFKANBATCHOBAT", "PEMBULATANHARGAOBAT", "TANGGALMUNDUR", "HPPFARMASI",
        "URUTNOREG", "BASENOREG", "JADWALDOKTERDIREGISTRASI",
    };

    public static DatabaseSettings Read(Stream stream)
    {
        XElement? root;
        try
        {
            // Java Properties writes a DOCTYPE. Ignore it and never resolve its external DTD.
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = 256 * 1024,
            });
            root = XDocument.Load(reader).Root;
        }
        catch (XmlException)
        {
            throw new InvalidDataException("Berkas bukan database.xml Khanza yang valid.");
        }
        if (root?.Name != "properties") throw new InvalidDataException("Elemen properties Khanza tidak ditemukan.");

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var el in root.Elements("entry"))
            if ((string?)el.Attribute("key") is { } key && Supported.Contains(key))
                fields[key] = el.Value;

        string Value(string key) => fields.GetValueOrDefault(key, "");
        bool Active(string key) => Value(key).Trim().ToLowerInvariant() is "yes" or "true" or "aktif" or "1";
        var cipher = !TryPort(Value("PORT"), out _);
        string Connection(string key)
        {
            var raw = Value(key);
            if (!cipher || raw.Length == 0) return raw;
            try
            {
                // Compatibility with the public Khanza EnkripsiAES implementation.
                using var aes = Aes.Create();
                aes.Key = "Bar12345Bar12345"u8.ToArray();
                var plain = aes.DecryptCbc(Convert.FromBase64String(raw), "sayangsamakhanza"u8, PaddingMode.PKCS7);
                try { return new UTF8Encoding(false, true).GetString(plain); }
                finally { CryptographicOperations.ZeroMemory(plain); }
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException or DecoderFallbackException)
            {
                throw new InvalidDataException($"Kolom {key} tidak dapat dibaca dalam format Khanza.");
            }
        }

        var host = Connection("HOST").Trim();
        var db = Connection("DATABASE").Trim();
        var user = Connection("USER").Trim();
        if (host.Length == 0 || db.Length == 0 || user.Length == 0 || !TryPort(Connection("PORT"), out var port))
            throw new InvalidDataException("HOST, DATABASE, USER dan PORT yang valid wajib ada di database.xml.");
        var webHost = Connection("HOSTHYBRIDWEB").Trim();
        var webPath = Value("HYBRIDWEB").Trim().Trim('/');
        var web = "";
        if (webHost.Length > 0)
        {
            if (Uri.CheckHostName(webHost.Trim('[', ']')) == UriHostNameType.Unknown)
                throw new InvalidDataException("HOSTHYBRIDWEB harus berupa alamat server.");
            var webPort = Value("PORTWEB");
            if (webPort.Length > 0 && !TryPort(webPort, out _))
                throw new InvalidDataException("PORTWEB di database.xml tidak valid.");
            web = new UriBuilder("http", webHost.Trim('[', ']'), TryPort(webPort, out var wp) ? wp : 80,
                webPath.Length == 0 ? "webapps" : webPath).Uri.AbsoluteUri.TrimEnd('/');
        }

        return new DatabaseSettings
        {
            Name = "Impor Khanza", Host = host, Port = port, Database = db, User = user, Password = Connection("PAS"),
            WebUrl = web, AktifkanBatchObat = Active("AKTIFKANBATCHOBAT"), PembulatanHargaObat = Active("PEMBULATANHARGAOBAT"),
            TanggalMundur = Value("TANGGALMUNDUR").Trim().ToLowerInvariant() is not ("no" or "false" or "0"),
            HppFarmasi = Value("HPPFARMASI").Trim().ToLowerInvariant() == "h_beli" ? "h_beli" : "dasar",
            UrutNoReg = Value("URUTNOREG").Trim().ToLowerInvariant() switch { "poli" => "poli", "dokter + poli" => "dokter + poli", _ => "dokter" },
            BaseNoReg = Value("BASENOREG").Trim().ToLowerInvariant() == "booking" ? "booking" : "registrasi",
            JadwalDokterDiRegistrasi = Active("JADWALDOKTERDIREGISTRASI"),
        };
    }

    private static bool TryPort(string value, out int port) =>
        int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is >= 1 and <= 65535;
}

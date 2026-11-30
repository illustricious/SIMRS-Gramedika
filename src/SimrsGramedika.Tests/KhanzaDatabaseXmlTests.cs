using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using SimrsGramedika.Config;

namespace SimrsGramedika.Tests;

public class KhanzaDatabaseXmlTests
{
    [Fact]
    public void BacaJavaPropertiesTanpaMengaksesDtd()
    {
        var doc = new XDocument(new XDocumentType("properties", null, "http://127.0.0.1:1/properties.dtd", null),
            new XElement("properties",
                Entry("HOST", Encode("db.example.test")), Entry("PORT", Encode("3307")),
                Entry("DATABASE", Encode("sik_uji")), Entry("USER", Encode("contoh")),
                Entry("PAS", Encode(" contoh;uji ")), Entry("HOSTHYBRIDWEB", Encode("web.example.test")),
                Entry("PORTWEB", "8080"), Entry("HYBRIDWEB", "/webapps/"),
                Entry("AKTIFKANBATCHOBAT", "yes"), Entry("TANGGALMUNDUR", "no"),
                Entry("HPPFARMASI", "h_beli"), Entry("URUTNOREG", "dokter + poli"),
                Entry("BASENOREG", "booking"), Entry("JADWALDOKTERDIREGISTRASI", "aktif"),
                Entry("SECRETKEYAPIBPJS", "diabaikan")));
        using var stream = new MemoryStream();
        doc.Save(stream);
        stream.Position = 0;
        var data = KhanzaDatabaseXml.Read(stream);
        Assert.Equal(("db.example.test", 3307, "sik_uji", "contoh", " contoh;uji "),
            (data.Host, data.Port, data.Database, data.User, data.Password));
        Assert.Equal("http://web.example.test:8080/webapps", data.WebUrl);
        Assert.Equal((true, false, "h_beli", "dokter + poli", "booking", true),
            (data.AktifkanBatchObat, data.TanggalMundur, data.HppColumn, data.UrutNoReg, data.BaseNoReg, data.JadwalDokterDiRegistrasi));

        if (Environment.GetEnvironmentVariable("SIMRS_UJI_XML_KHANZA") is { Length: > 0 } path)
        {
            using var actual = File.OpenRead(path);
            var example = KhanzaDatabaseXml.Read(actual);
            Assert.True(example.Host.Length > 0 && example.Database.Length > 0 && example.Port > 0);
        }
    }

    [Fact]
    public void TerimaVarianPolosDanTolakPortRusakTanpaMembocorkanNilai()
    {
        var doc = new XElement("properties", Entry("HOST", "localhost"), Entry("PORT", "3306"),
            Entry("USER", "uji"), Entry("DATABASE", "sik"), Entry("PAS", ""));
        using var plain = new MemoryStream(Encoding.UTF8.GetBytes(doc.ToString()));
        Assert.Empty(KhanzaDatabaseXml.Read(plain).Password);
        doc.Elements("entry").Single(e => (string?)e.Attribute("key") == "PORT").Value = "rusak";
        using var invalid = new MemoryStream(Encoding.UTF8.GetBytes(doc.ToString()));
        Assert.DoesNotContain("rusak", Assert.Throws<InvalidDataException>(() => KhanzaDatabaseXml.Read(invalid)).Message);
    }

    private static XElement Entry(string key, string value) => new("entry", new XAttribute("key", key), value);

    private static string Encode(string value)
    {
        using var aes = Aes.Create();
        aes.Key = "Bar12345Bar12345"u8.ToArray();
        return Convert.ToBase64String(aes.EncryptCbc(Encoding.UTF8.GetBytes(value), "sayangsamakhanza"u8, PaddingMode.PKCS7));
    }
}

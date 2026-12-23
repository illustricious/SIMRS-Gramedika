using System.Text;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Dekompresi LZString varian EncodedURIComponent, format isi "response" layanan BPJS (ApiBPJSLZString Khanza).</summary>
public static class LzString
{
    private const string Abjad = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+-$";

    public static string DecompressFromEncodedUriComponent(string masukan)
    {
        if (masukan.Length == 0) return "";
        var pembaca = new Pembaca(masukan.Replace(' ', '+'));
        // Indeks 0 sampai 2 adalah penanda: karakter 8 bit, karakter 16 bit, dan akhir data.
        var kamus = new List<string> { "", "", "" };
        string Karakter(int penanda) => ((char)pembaca.Ambil(penanda == 0 ? 8 : 16)).ToString();

        var awal = pembaca.Ambil(2);
        if (awal == 2) return "";
        if (awal > 2) throw Rusak();
        var lalu = Karakter(awal);
        kamus.Add(lalu);
        var hasil = new StringBuilder(lalu);
        int bit = 3, sisa = 4;

        while (true)
        {
            var kode = pembaca.Ambil(bit);
            if (kode == 2) return hasil.ToString();
            if (kode < 2)
            {
                kamus.Add(Karakter(kode));
                kode = kamus.Count - 1;
                Kurangi();
            }
            var kata = kode < kamus.Count ? kamus[kode] : kode == kamus.Count ? lalu + lalu[0] : throw Rusak();
            hasil.Append(kata);
            kamus.Add(lalu + kata[0]);
            Kurangi();
            lalu = kata;
        }

        void Kurangi()
        {
            if (--sisa == 0) sisa = 1 << bit++;
        }
    }

    private static InvalidDataException Rusak() => new("Isi jawaban terkompresi tidak valid.");

    private sealed class Pembaca(string teks)
    {
        private int _posisi;

        public int Ambil(int jumlah)
        {
            var nilai = 0;
            for (var i = 0; i < jumlah; i++, _posisi++)
            {
                if (_posisi / 6 >= teks.Length) throw Rusak();
                var huruf = Abjad.IndexOf(teks[_posisi / 6]);
                if (huruf < 0) throw Rusak();
                nilai |= (huruf >> (5 - _posisi % 6) & 1) << i;
            }
            return nilai;
        }
    }
}

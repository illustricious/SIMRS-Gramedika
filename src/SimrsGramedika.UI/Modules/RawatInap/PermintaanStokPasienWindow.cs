using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data;
using SimrsGramedika.Data.Farmasi;
using SimrsGramedika.Data.MenuA;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Controls;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.RawatInap;

/// <summary>Input permintaan stok obat pasien rawat inap (DlgPermintaanStokPasien).</summary>
internal sealed class PermintaanStokPasienWindow : FormDialog
{
    private readonly string _noRawat;
    private readonly string? _ubah;
    private readonly PermintaanStokInput _layanan;
    private readonly TextBlock _dokterLabel = new() { Text = "Dokter belum dipilih" };
    private readonly StackPanel _daftar = new() { Spacing = 8 };
    private readonly List<Baris> _obat = [];
    private string _dokter = "";
    public string Nomor { get; private set; } = "";

    public PermintaanStokPasienWindow(RawatInapListItem visit, AuthenticatedUser user)
        : this(visit.NoRawat, $"{visit.NamaPasien} · RM {visit.NoRekamMedis} · No. Rawat {visit.NoRawat}", user) { }

    public PermintaanStokPasienWindow(string noRawat, string pasien, AuthenticatedUser user, string? ubah = null)
        : base(ubah is null ? "Permintaan Stok Obat Pasien" : $"Ubah Permintaan Stok · {ubah}", 760)
    {
        _noRawat = noRawat;
        _ubah = ubah;
        _layanan = new(DatabaseSettings.Load(), user);
        SetBody(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                Ui.Hint(pasien),
                Ui.Bar(Ui.Btn("Pilih Dokter", async (_, _) => await PilihAsync(PilihDokterAsync)), _dokterLabel),
                Ui.Btn("Tambah Obat", async (_, _) => await PilihAsync(TambahObatAsync)),
                Ui.Hint("Jam pemberian diisi angka 0 sampai 23 dipisah koma, misalnya 8,14,20."),
                _daftar,
            },
        }, ubah is null ? "Kirim ke Farmasi" : "Simpan Perubahan");
        if (ubah is not null) Opened += async (_, _) => await PilihAsync(MuatAsync);
    }

    private async Task MuatAsync()
    {
        var isi = await _layanan.BacaAsync(_ubah!);
        _dokter = isi.Dokter;
        _dokterLabel.Text = isi.NamaDokter;
        foreach (var (b, nama, satuan) in isi.Baris)
            TambahBaris(b.Kode, nama, satuan, b.Jumlah, b.Aturan, string.Join(",", b.Jam));
    }

    private async Task PilihAsync(Func<Task> action)
    {
        ErrorText.Text = "";
        try { await action(); }
        catch (Exception ex) { ErrorText.Text = ex.Message; }
    }

    private async Task PilihDokterAsync()
    {
        var dokter = await SearchPickerDialog.ShowAsync<Row>(this, "Pilih Dokter",
            async q => (await CariDokterAsync(q)), r => $"{r.S("kode")} · {r.S("nama")}");
        if (dokter is null) return;
        _dokter = dokter.S("kode");
        _dokterLabel.Text = dokter.S("nama");
    }

    private static async Task<List<Row>> CariDokterAsync(string q)
    {
        await using var db = await Db.OpenAsync(DatabaseSettings.Load());
        return await db.QueryAsync("SELECT kd_dokter kode,nm_dokter nama FROM dokter WHERE status='1' AND (kd_dokter LIKE @p0 OR nm_dokter LIKE @p0) ORDER BY nm_dokter LIMIT 100", "%" + q.Trim() + "%");
    }

    private async Task TambahObatAsync()
    {
        var obat = await SearchPickerDialog.ShowAsync<Row>(this, "Pilih Obat",
            async q => await _layanan.CariObatAsync(q), r => $"{r.S("kode")} · {r.S("nama")} · {r.S("satuan")}");
        if (obat is null) return;
        var kode = obat.S("kode");
        if (_obat.Any(x => x.Kode == kode)) { ErrorText.Text = "Obat sudah ada di daftar."; return; }

        TambahBaris(kode, obat.S("nama"), obat.S("satuan"), 1, "", "").Focus();
    }

    private TextBox TambahBaris(string kode, string nama, string satuan, double nilai, string dosis, string pukul)
    {
        var jumlah = new NumericUpDown { Value = (decimal)Math.Clamp(nilai, 0, 99999), Minimum = 0, Maximum = 99999, Increment = 1, FormatString = "0.###", Width = 140 };
        var aturan = new TextBox { MaxLength = 150, PlaceholderText = "Aturan pakai", Width = 240, Text = dosis };
        var jam = new TextBox { PlaceholderText = "Jam, mis. 8,14,20", Width = 180, Text = pukul };
        var hapus = new Button { Content = "Hapus" };
        var row = new StackPanel
        {
            Spacing = 4,
            Children = { new TextBlock { Text = $"{nama} ({satuan})" }, Ui.Bar(jumlah, aturan, jam, hapus) },
        };
        var item = new Baris(kode, jumlah, aturan, jam);
        _obat.Add(item);
        _daftar.Children.Add(row);
        hapus.Click += (_, _) => { _obat.Remove(item); _daftar.Children.Remove(row); };
        return aturan;
    }

    protected override async Task OnSaveAsync()
    {
        var baris = _obat.Select(x => new BarisStokDiminta(x.Kode, (double)(x.Jumlah.Value ?? 0), x.Aturan.Text ?? "",
            (x.Jam.Text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(j => int.TryParse(j, out var n) && n is >= 0 and <= 23 ? n : throw new ArgumentException($"Jam '{j}' tidak valid.")).ToHashSet())).ToList();
        Nomor = await _layanan.SimpanAsync(_noRawat, _dokter, baris, _ubah);
    }

    private sealed record Baris(string Kode, NumericUpDown Jumlah, TextBox Aturan, TextBox Jam);
}

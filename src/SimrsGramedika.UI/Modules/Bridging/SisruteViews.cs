using Avalonia.Controls;
using Avalonia.Input;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Referensi faskes, alasan rujukan, dan diagnosa Sisrute.</summary>
public sealed class SisruteReferensiView : BridgingLayar
{
    private static readonly Col[] Kolom = [new("kode", "Kode"), new("nama", "Nama")];
    private readonly SisruteService _service;
    private readonly string _jalur, _judul;
    private readonly bool _query;
    private readonly TextBox _cari = Ui.Text("Key Word");
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    /// <param name="query">Kata cari dikirim ke server (diagnosa dan faskes), bukan disaring di sini.</param>
    public SisruteReferensiView(string judul, string jalur, bool query = false, DatabaseSettings? settings = null)
    {
        _service = new(settings ?? DatabaseSettings.Load());
        (_judul, _jalur, _query) = (judul, jalur, query);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        Perintah = Ui.Bar(Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build(judul, _grid, null, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync()
    {
        var cari = _cari.Text?.Trim() ?? "";
        Ui.Fill(_grid, _query
            ? await _service.ReferensiAsync(_jalur + (cari.Length > 0 ? "?query=" + Uri.EscapeDataString(cari) : ""))
            : await _service.ReferensiAsync(_jalur, cari));
        Ui.Ok(StatusText, _judul + " dimuat.");
    }
}

/// <summary>Rujukan Masuk Sisrute: daftar per tanggal dan jawaban diterima atau tidak.</summary>
public sealed class SisruteMasukView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("nomor", "No. Rujukan"), new("norm", "No. RM"), new("nama", "Nama"), new("jk", "J.K."), new("lahir", "Tgl. Lahir"),
        new("kontak", "Kontak"), new("alamat", "Alamat"), new("kartu", "No. Kartu"), new("nik", "NIK"), new("asal", "Faskes Asal"),
        new("alasan", "Alasan"), new("diagnosa", "Diagnosa"), new("dokter", "Dokter"), new("status", "Status"), new("pasien", "Pasien"),
    ];

    private readonly SisruteService _service;
    private readonly CalendarDatePicker _tanggal = Tanggal();
    private readonly ComboBox _status = Ui.Choice(["Semua", "Sudah Teregistrasi", "Belum Teregistrasi"], "Semua"),
        _terima = Ui.Choice(["Diterima", "Tidak Diterima"], "Diterima");
    private readonly TextBox _cari = Ui.Text("Key Word"), _keterangan = Ui.Text(maxLen: 200), _nik = Ui.Text(maxLen: 20), _nama = Ui.Text(maxLen: 50);
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public SisruteMasukView(DatabaseSettings? settings = null)
    {
        _service = new(settings ?? DatabaseSettings.Load());
        var isian = Isian([
            ("Tanggal", _tanggal), ("Status", _status), ("Jawaban", _terima), ("Keterangan", _keterangan),
            ("NIK Petugas", Dampingi(_nik, "Petugas", PetugasAsync)), ("Nama Petugas", _nama),
        ]);
        DockPanel.SetDock(isian, Dock.Top);
        _cari.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await KerjaAsync(MuatAsync); };
        var jawab = Ui.Btn("Jawab Rujukan", async (_, _) => await JawabAsync());
        jawab.Classes.Add("accent");
        Perintah = Ui.Bar(Ui.L("Key Word"), _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)), jawab);
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Rujukan Masuk Sisrute", new DockPanel { Children = { isian, _grid } }, null, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() =>
        Ui.Fill(_grid, await _service.MasukAsync(Hari(_tanggal), (string)_status.SelectedItem!, _cari.Text ?? ""));

    private async Task PetugasAsync()
    {
        if (await PilihAsync("Petugas", [new("nik", "NIP"), new("nama", "Nama"), new("no_ktp", "NIK")], _service.PegawaiAsync) is { } r)
            (_nik.Text, _nama.Text) = (r.S("no_ktp"), r.S("nama"));
    }

    private async Task JawabAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Pilih rujukan lebih dulu."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Kirim jawaban \"{_terima.SelectedItem}\" untuk rujukan {r.S("nama")}?")) return;
        await KerjaAsync(async () =>
        {
            var pesan = await _service.JawabAsync(r.S("nomor"), _terima.SelectedIndex == 0, T(_keterangan), T(_nik), T(_nama));
            Ui.Ok(StatusText, pesan.Length > 0 ? pesan : "Jawaban terkirim.");
        });
    }
}

/// <summary>Rujukan Keluar Sisrute.</summary>
public sealed class SisruteKeluarView : BridgingLayar
{
    private static readonly Col[] Kolom =
    [
        new("no_rawat", "No. Rawat"), new("no_rujuk", "No. Rujuk"), new("no_rkm_medis", "No. RM"), new("nm_pasien", "Pasien"),
        new("tgl_rujuk", "Tgl. Rujuk"), new("jns_rujukan", "Jenis"), new("nm_faskes_tujuan", "Faskes Tujuan"),
        new("alasan_rujuk", "Alasan"), new("diagnosa_rujuk", "Diagnosa"), new("dokter_perujuk", "Dokter"), new("petugas_entry", "Petugas"),
    ];

    private readonly SisruteService _service;
    private readonly Dictionary<string, TextBox> _isi = [];
    private readonly TextBox _noRawat = Baca(), _cari = Ui.Text("Key Word");
    private readonly ComboBox _jenis = Ui.Choice(RujukanSisrute.Jenis, RujukanSisrute.Jenis[0]),
        _sadar = Ui.Choice(RujukanSisrute.Kesadaran, RujukanSisrute.Kesadaran[0]), _nyeri = Ui.Choice(RujukanSisrute.Nyeri, RujukanSisrute.Nyeri[0]);
    private readonly CalendarDatePicker _dari = Tanggal(), _sampai = Tanggal();
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public SisruteKeluarView(DatabaseSettings? settings = null)
    {
        _service = new(settings ?? DatabaseSettings.Load());

        TextBox Kotak(string nama, bool baca = false, int maks = 1000)
        {
            var t = baca ? Baca() : Ui.Text(maxLen: maks);
            _isi[nama] = t;
            return t;
        }
        Control Ref(string nama, string label, string jalur, string? namaKolom = null)
        {
            var kode = Kotak(nama, maks: 12);
            var teks = namaKolom is null ? null : Kotak(namaKolom, true);
            var g = Dampingi(kode, label, () => ReferensiAsync(label, jalur, kode, teks));
            return teks is null ? g : new StackPanel { Spacing = 2, Children = { g, teks } };
        }
        Control Orang(string nik, string nama, string label) => new StackPanel
        {
            Spacing = 2, Children = { Dampingi(Kotak(nik, maks: 20), label, () => OrangAsync(label, nik, nama)), Kotak(nama, maks: 50) },
        };

        var rujukan = Isian([
            ("No. Rawat", Dampingi(_noRawat, "Kunjungan", KunjunganAsync)), ("Pasien", Kotak("nm_pasien", true)),
            ("No. RM", Kotak("no_rkm_medis", true)), ("NIK Pasien", Kotak("no_ktp", maks: 20)), ("No. Kartu", Kotak("no_peserta", maks: 25)),
            ("J.K.", Kotak("jk", true)), ("Tgl. Lahir", Kotak("tgl_lahir", true)), ("Tempat Lahir", Kotak("tmp_lahir", maks: 15)),
            ("Alamat", Kotak("alamat", maks: 200)), ("Kontak", Kotak("no_tlp", maks: 40)),
            ("Jenis Rujukan", _jenis), ("Tanggal Rujuk (yyyy-MM-dd HH:mm:ss)", Kotak("tgl_rujuk", maks: 19)),
            ("Faskes Tujuan", Ref("kd_faskes_tujuan", "Faskes", "/referensi/faskes", "nm_faskes_tujuan")),
            ("Alasan Rujukan", Ref("kd_alasan", "Alasan", "/referensi/alasanrujukan", "alasan_rujuk")),
            ("Alasan Lainnya", Kotak("alasan_lainnya", maks: 50)),
            ("Diagnosa", Ref("kd_diagnosa", "Diagnosa", "/referensi/diagnosa", "diagnosa_rujuk")),
            ("Dokter Perujuk (NIK, nama)", Orang("nik_dokter", "dokter_perujuk", "Dokter")),
            ("Petugas (NIK, nama)", Orang("nik_petugas", "petugas_entry", "Petugas")),
        ]);
        var kriteria = Isian([
            ("Pelayanan", Ref("pelayanan", "Pelayanan", "/referensi/jenispelayanan")),
            ("No. Rujukan BPJS", Kotak("no_rujukan_bpjs", maks: 40)),
            ("Kriteria Rujukan", Ref("k_rujukan", "Kriteria Rujukan", "/referensi/kriteria/rujukan?DIAGNOSA=")),
            ("Kriteria Khusus", Ref("k_khusus", "Kriteria Khusus", "/referensi/kriteria/khusus")),
            ("SDM", Ref("k_sdm", "SDM", "/rsonline/referensi/sdm")),
            ("Kriteria Pelayanan", Ref("k_pelayanan", "Kriteria Pelayanan", "/rsonline/referensi/pelayanan?start=0&limit=5000")),
            ("Kelas Perawatan", Ref("k_kelas", "Kelas", "/rsonline/referensi/kelas")),
            ("Jenis Perawatan", Ref("k_jenis", "Jenis Perawatan", "/rsonline/referensi/kategorilayanan")),
            ("Alat", Ref("k_alat", "Alat", "/rsonline/referensi/alkes")),
            ("Sarana", Ref("k_sarana", "Sarana", "/rsonline/referensi/sarana")),
        ]);
        var klinis = Isian([
            ("Anamnesis & Pemeriksaan", Kotak("anamnesis_pemeriksaan", maks: 700)), ("Kesadaran", _sadar),
            ("Tekanan Darah", Kotak("tekanan_darah", maks: 7)), ("Nadi", Kotak("nadi", maks: 3)), ("Suhu", Kotak("suhu", maks: 5)),
            ("Respirasi", Kotak("respirasi", maks: 3)), ("Keadaan Umum", Kotak("keadaan_umum", maks: 300)), ("Tingkat Nyeri", _nyeri),
            ("Alergi", Kotak("alergi", maks: 50)), ("Laboratorium", Kotak("laboratorium")), ("Radiologi", Kotak("radiologi")),
            ("Terapi atau Tindakan", Kotak("terapitindakan")),
        ]);
        var daftar = new DockPanel();
        var cari = Ui.Bar(Ui.L("Tanggal"), _dari, Ui.L("s.d."), _sampai, _cari, Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        DockPanel.SetDock(cari, Dock.Top);
        daftar.Children.Add(cari);
        daftar.Children.Add(_grid);
        foreach (var (judul, isi) in new (string, Control)[]
                 { ("Data Rujukan", daftar), ("Rujukan", new ScrollViewer { Content = rujukan }),
                   ("Kriteria", new ScrollViewer { Content = kriteria }), ("Kondisi & Penunjang", new ScrollViewer { Content = klinis }) })
            Tab.Items.Add(new TabItem { Header = judul, Content = isi });

        _grid.SelectionChanged += (_, _) => { if (Ui.Selected<Row>(_grid) is { } r) Isikan(r); };
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(SimpanAsync));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await BatalAsync());
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus,
            Ui.Btn("Ganti", async (_, _) => await KerjaAsync(GantiAsync)));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Rujukan Keluar Sisrute", Tab, null, Perintah);
        Kosongkan();
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _service.KeluarAsync(Hari(_dari), Hari(_sampai), _cari.Text ?? ""));

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        _noRawat.Text = "";
        foreach (var t in _isi.Values) t.Text = "";
        _isi["tgl_rujuk"].Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
    }

    private void Isikan(Row r)
    {
        _noRawat.Text = r.S("no_rawat");
        // Pelayanan dan kriteria tidak disimpan di tabel, jadi tetap kosong seperti di Khanza.
        foreach (var (kolom, t) in _isi) t.Text = r.S(kolom);
        if (r["tgl_rujuk"] is DateTime w) _isi["tgl_rujuk"].Text = w.ToString("yyyy-MM-dd HH:mm:ss");
        (_jenis.SelectedItem, _sadar.SelectedItem, _nyeri.SelectedItem) = (r.S("jns_rujukan"), r.S("kesadaran"), r.S("tingkat_nyeri"));
    }

    private RujukanSisrute Ambil()
    {
        var r = new RujukanSisrute { NoRawat = T(_noRawat) };
        foreach (var (kolom, t) in _isi) r[kolom] = T(t);
        (r["jns_rujukan"], r["kesadaran"], r["tingkat_nyeri"]) =
            ((string)_jenis.SelectedItem!, (string)_sadar.SelectedItem!, (string)_nyeri.SelectedItem!);
        return r;
    }

    private async Task SimpanAsync()
    {
        var nomor = await _service.SimpanAsync(Ambil());
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, $"Rujukan {nomor} terkirim.");
    }

    private async Task GantiAsync()
    {
        if (Ui.Selected<Row>(_grid) is not { } lama) throw new InvalidOperationException("Pilih rujukan di tab Data Rujukan lebih dulu.");
        await _service.UbahAsync(Ambil(), lama.S("no_rujuk"));
        await MuatAsync();
        Ui.Ok(StatusText, "Rujukan diperbarui.");
    }

    private async Task BatalAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Batalkan rujukan {r.S("no_rujuk")} untuk {r.S("nm_pasien")} di Sisrute?")) return;
        await KerjaAsync(async () =>
        {
            await _service.BatalAsync(r.S("no_rujuk"), T(_isi["nik_petugas"]), T(_isi["petugas_entry"]));
            Kosongkan();
            await MuatAsync();
            Ui.Ok(StatusText, "Rujukan dibatalkan.");
        });
    }

    private async Task KunjunganAsync()
    {
        if (await PilihAsync("Kunjungan", [new("no_rawat", "No. Rawat"), new("no_rkm_medis", "No. RM"), new("nm_pasien", "Pasien"), new("waktu", "Registrasi")],
                _service.KunjunganAsync) is not { } r) return;
        _noRawat.Text = r.S("no_rawat");
        foreach (var k in new[] { "no_rkm_medis", "nm_pasien", "no_ktp", "no_peserta", "jk", "tgl_lahir", "tmp_lahir", "alamat", "no_tlp" })
            _isi[k].Text = r.S(k);
    }

    private async Task ReferensiAsync(string label, string jalur, TextBox kode, TextBox? nama)
    {
        // Kriteria rujukan disaring menurut diagnosa yang sudah dipilih.
        if (jalur.EndsWith("DIAGNOSA=", StringComparison.Ordinal)) jalur += Uri.EscapeDataString(T(_isi["kd_diagnosa"]));
        var cariDiServer = jalur == "/referensi/diagnosa";
        if (await PilihAsync(label, [new("kode", "Kode"), new("nama", "Nama")], q => cariDiServer
                ? _service.ReferensiAsync(q.Trim().Length > 0 ? jalur + "?query=" + Uri.EscapeDataString(q.Trim()) : jalur)
                : _service.ReferensiAsync(jalur, q)) is not { } r) return;
        kode.Text = r.S("kode");
        if (nama is not null) nama.Text = r.S("nama");
    }

    private async Task OrangAsync(string label, string nik, string nama)
    {
        if (await PilihAsync(label, [new("nik", "NIP"), new("nama", "Nama"), new("no_ktp", "NIK")], _service.PegawaiAsync) is { } r)
            (_isi[nik].Text, _isi[nama].Text) = (r.S("no_ktp"), r.S("nama"));
    }
}

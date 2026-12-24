using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Bridging;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Bridging;

/// <summary>Riwayat Perawatan ICare BPJS. Halamannya dibuka di peramban.</summary>
public sealed class IcareView : BridgingLayar
{
    private readonly IcareService _service;
    private readonly TextBox _kartu = Ui.Text(maxLen: 40), _dokter = Ui.Text(maxLen: 20), _namaDokter = Baca();

    public IcareView(DatabaseSettings? settings = null)
    {
        _service = new(settings ?? DatabaseSettings.Load());
        var isian = Isian([
            ("No. Kartu / NIK", _kartu), ("Kode Dokter BPJS", Dampingi(_dokter, "Dokter", DokterAsync)), ("Dokter", _namaDokter),
        ]);
        var tampil = Ui.Btn("Buka Riwayat", async (_, _) => await KerjaAsync(async () =>
        {
            Buka((await _service.AlamatAsync(T(_kartu), T(_dokter))).AbsoluteUri);
            Ui.Ok(StatusText, "Riwayat perawatan dibuka di peramban.");
        }));
        tampil.Classes.Add("accent");
        Perintah = Ui.Bar(tampil);
        Perintah.Margin = default;
        Build("Riwayat Perawatan ICare BPJS", new ScrollViewer { Content = isian }, null, Perintah);
    }

    public override Task ReloadAsync() => Task.CompletedTask;

    private async Task DokterAsync()
    {
        if (await PilihAsync("Dokter", [new("kode", "Kode BPJS"), new("nama", "Nama")], _service.DokterAsync) is { } r)
            (_dokter.Text, _namaDokter.Text) = (r.S("kode"), r.S("nama"));
    }
}

/// <summary>Coder NIK INACBG.</summary>
public sealed class CoderNikView : BridgingLayar
{
    private static readonly Col[] Kolom = [new("nik", "NIP"), new("nama", "Nama"), new("no_ik", "NIK Coder")];
    private readonly InacbgService _service;
    private readonly TextBox _nik = Baca(), _nama = Baca(), _noIk = Ui.Text(maxLen: 30), _cari = Ui.Text("Key Word");
    private readonly DataGrid _grid = Ui.Grid(Kolom);

    public CoderNikView(DatabaseSettings? settings = null)
    {
        _service = new(settings ?? DatabaseSettings.Load());
        var isian = Isian([("NIP", Dampingi(_nik, "Pegawai", PegawaiAsync)), ("Nama", _nama), ("NIK Coder", _noIk)]);
        DockPanel.SetDock(isian, Dock.Top);
        _grid.SelectionChanged += (_, _) =>
        {
            if (Ui.Selected<Row>(_grid) is { } r) (_nik.Text, _nama.Text, _noIk.Text) = (r.S("nik"), r.S("nama"), r.S("no_ik"));
        };
        var simpan = Ui.Btn("Simpan", async (_, _) => await KerjaAsync(() => SimpanAsync(false)));
        simpan.Classes.Add("accent");
        var hapus = Ui.Btn("Hapus", async (_, _) => await HapusAsync());
        hapus.Classes.Add("danger");
        Perintah = Ui.Bar(simpan, Ui.Btn("Baru", (_, _) => Kosongkan()), hapus,
            Ui.Btn("Ganti", async (_, _) => await KerjaAsync(() => SimpanAsync(true))), _cari,
            Ui.Btn("Cari", async (_, _) => await KerjaAsync(MuatAsync)));
        Perintah.Margin = default;
        HitungRecord(_grid);
        Build("Coder NIK INACBG", new DockPanel { Children = { isian, _grid } }, null, Perintah);
    }

    public override Task ReloadAsync() => KerjaAsync(MuatAsync);

    private async Task MuatAsync() => Ui.Fill(_grid, await _service.CoderAsync(_cari.Text ?? ""));

    private void Kosongkan()
    {
        _grid.SelectedItem = null;
        _nik.Text = _nama.Text = _noIk.Text = "";
    }

    private async Task SimpanAsync(bool ganti)
    {
        await _service.SimpanAsync(T(_nik), T(_noIk), ganti);
        Kosongkan();
        await MuatAsync();
        Ui.Ok(StatusText, "Coder tersimpan.");
    }

    private async Task HapusAsync()
    {
        if (Sibuk) return;
        if (Ui.Selected<Row>(_grid) is not { } r) { Ui.Err(StatusText, "Silakan pilih dulu data yang mau dihapus."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Konfirmasi", $"Hapus coder {r.S("nama")}?")) return;
        await KerjaAsync(async () => { await _service.HapusAsync(r.S("nik")); Kosongkan(); await MuatAsync(); });
    }

    private async Task PegawaiAsync()
    {
        if (await PilihAsync("Pegawai", [new("nik", "NIP"), new("nama", "Nama")], _service.PegawaiAsync) is { } r)
            (_nik.Text, _nama.Text) = (r.S("nik"), r.S("nama"));
    }
}

/// <summary>Klaim Baru INACBG. Admin Utama memilih coder, pengguna lain memakai NIK coder miliknya.</summary>
public sealed class InacbgKlaimView : BridgingLayar
{
    private readonly InacbgService _service;
    private readonly string _halaman, _userId;
    private readonly bool _admin;
    private readonly TextBox _coder = Baca(), _nama = Baca();

    public InacbgKlaimView(string judul, string halaman, string userId, bool admin, DatabaseSettings? settings = null)
    {
        _service = new(settings ?? DatabaseSettings.Load());
        (_halaman, _userId, _admin) = (halaman, userId, admin);
        var isian = Isian([("NIK Coder", admin ? Dampingi(_coder, "Coder", CoderAsync) : _coder), ("Nama", _nama)]);
        var buka = Ui.Btn("Buka Klaim", async (_, _) => await KerjaAsync(() =>
        {
            Buka(_service.AlamatKlaim(_halaman, T(_coder)));
            Ui.Ok(StatusText, "Halaman klaim dibuka di peramban.");
            return Task.CompletedTask;
        }));
        buka.Classes.Add("accent");
        Perintah = Ui.Bar(buka);
        Perintah.Margin = default;
        Build(judul, new ScrollViewer { Content = isian }, null, Perintah);
    }

    public override Task ReloadAsync() => _admin ? Task.CompletedTask : KerjaAsync(async () => _coder.Text = await _service.NoIkAsync(_userId));

    private async Task CoderAsync()
    {
        if (await PilihAsync("Coder INACBG", [new("nik", "NIP"), new("nama", "Nama"), new("no_ik", "NIK Coder")], _service.CoderAsync) is { } r)
            (_coder.Text, _nama.Text) = (r.S("no_ik"), r.S("nama"));
    }
}

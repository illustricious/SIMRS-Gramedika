using System.Globalization;
using Avalonia.Controls;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Inventaris;
using SimrsGramedika.Data.Sql;
using SimrsGramedika.UI.Modules.Shared;

namespace SimrsGramedika.UI.Modules.Inventaris;

/// <summary>Bayar piutang toko (legacy TokoBayarPiutang): cicilan per nota piutang member, dijurnal terhadap Piutang Toko.</summary>
public class TokoBayarPiutangView : PageView
{
    private static double Angka(string s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

    private readonly TokoBayarPiutangService _svc;
    private readonly DateTimeBox _tanggal = new(DateTime.Today, withTime: false);
    private readonly LookupBox _member = new();
    private readonly TextBox _nota = Ui.Text("No. nota piutang"), _cicilan = Ui.Text(value: "0"), _ket = Ui.Text("Keterangan");
    private readonly ComboBox _akun = new() { MinWidth = 180 };
    private readonly TextBlock _sisa = new() { FontWeight = Avalonia.Media.FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly DataGrid _terbuka = Ui.Grid(new Col("nota", "No.Nota"), new Col("tgl", "Tanggal"), new Col("tempo", "Jatuh Tempo"), new Col("awal", "Piutang"), new Col("dibayar", "Dibayar"), new Col("sisa", "Sisa"));
    private readonly DataGrid _daftar = Ui.Grid(new Col("tgl_bayar", "Tanggal"), new Col("nota_piutang", "No.Nota"), new Col("member", "Member"), new Col("besar_cicilan", "Cicilan"), new Col("catatan", "Keterangan"), new Col("akun_bayar", "Akun Bayar"));
    private readonly TextBox _cariDaftar = Ui.Text("Cari...");
    private readonly PeriodPicker _period = new(false, DateTime.Today.AddDays(1 - DateTime.Today.Day));
    private List<TokoPiutangTerbuka> _data = [];
    private string KodeLegacy => SimrsGramedika.Core.Auth.AppSession.CurrentUser?.KodeLegacy ?? "";

    public TokoBayarPiutangView()
    {
        _svc = new TokoBayarPiutangService(DatabaseSettings.Load());
        _member.LostFocus += async (_, _) => await MuatPiutangAsync();
        _cicilan.TextChanged += (_, _) => UpdateSisa();
        _terbuka.SelectionChanged += (_, _) =>
        {
            if (_terbuka.SelectedItem is Row r) { _nota.Text = r.S("nota"); UpdateSisa(); }
        };
        _cariDaftar.KeyDown += async (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) await DaftarAsync(); };

        var top = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Ui.Bar(Ui.L("Tanggal"), _tanggal, Ui.L("Member"), _member, Ui.Btn("Tampilkan Piutang", async (_, _) => await MuatPiutangAsync())),
                Ui.Bar(Ui.L("No. Nota"), _nota, Ui.L("Cicilan"), _cicilan, Ui.L("Akun Bayar"), _akun, Ui.L("Keterangan"), _ket),
                Ui.Bar(Ui.Btn("Simpan", async (_, _) => await SaveAsync()), _sisa),
                Ui.Hint("Pilih member lalu klik nota yang mau dibayar. Cicilan tidak boleh melebihi sisa nota."),
            },
        };
        var input = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        input.Children.Add(top);
        input.Children.Add(_terbuka);

        var daftar = new DockPanel();
        var bar = Ui.Bar(_cariDaftar, _period, Ui.Btn("Tampilkan", async (_, _) => await DaftarAsync()),
            Ui.Btn("Batalkan Pembayaran Terpilih", async (_, _) => await BatalAsync()));
        DockPanel.SetDock(bar, Dock.Top);
        daftar.Children.Add(bar);
        daftar.Children.Add(_daftar);

        Build("Bayar Piutang Toko",
            new TabControl { Items = { new TabItem { Header = "Input", Content = input }, new TabItem { Header = "Daftar", Content = daftar } } },
            "Cicilan piutang toko dijurnal debit akun bayar dan kredit Piutang Toko.");
    }

    public override async Task ReloadAsync()
    {
        await RunAsync(async () =>
        {
            var (mem, akun) = await _svc.ReferensiAsync();
            _member.SetItems(mem);
            _akun.ItemsSource = akun;
            if (_akun.SelectedIndex < 0 && akun.Count > 0) _akun.SelectedIndex = 0;
        });
        await DaftarAsync();
    }

    private async Task MuatPiutangAsync()
    {
        if (_member.Kode.Length == 0) return;
        await RunAsync(async () =>
        {
            _data = await _svc.PiutangMemberAsync(_member.Kode);
            Ui.Fill(_terbuka, _data.Select(p => new Row(new Dictionary<string, object?>
            {
                ["nota"] = p.Nota, ["tgl"] = p.Tanggal.ToString("yyyy-MM-dd"), ["tempo"] = p.Tempo.ToString("yyyy-MM-dd"),
                ["awal"] = p.Awal, ["dibayar"] = p.Dibayar, ["sisa"] = p.Sisa,
            })).ToList());
            UpdateSisa();
        });
    }

    private void UpdateSisa()
    {
        var p = _data.FirstOrDefault(d => d.Nota == (_nota.Text ?? "").Trim());
        _sisa.Text = p is null ? $"Total sisa member {Ui.Money(_data.Sum(d => d.Sisa))}" : $"Sisa nota {Ui.Money(p.Sisa)} · setelah cicilan {Ui.Money(p.Sisa - Angka(_cicilan.Text ?? ""))}";
    }

    private async Task SaveAsync()
    {
        if (_member.Kode.Length == 0) { Ui.Err(StatusText, "Member wajib dipilih."); return; }
        if (_akun.SelectedItem is not string akun) { Ui.Err(StatusText, "Akun bayar wajib dipilih."); return; }
        var cicilan = Angka(_cicilan.Text ?? "");
        if (cicilan <= 0) { Ui.Err(StatusText, "Besar cicilan harus lebih dari 0."); return; }
        if (!await Dialogs.ConfirmAsync(this, "Simpan", $"Simpan cicilan {Ui.Money(cicilan)} untuk nota {(_nota.Text ?? "").Trim()}?")) return;
        await RunAsync(async () =>
        {
            await _svc.SimpanAsync(new TokoBayarPiutangInput(_tanggal.Value, _member.Kode, (_nota.Text ?? "").Trim(), cicilan, _ket.Text ?? "", akun), KodeLegacy);
            _cicilan.Text = "0";
            await MuatPiutangAsync();
            await DaftarAsync();
            Ui.Ok(StatusText, "Pembayaran piutang tersimpan.");
        });
    }

    private async Task BatalAsync()
    {
        if (Ui.Selected<Row>(_daftar) is not { } r) { Ui.Err(StatusText, "Pilih baris pada daftar terlebih dahulu."); return; }
        var no = r.S("nota_piutang");
        if (!await Dialogs.ConfirmAsync(this, "Batalkan Pembayaran Terpilih", $"Batalkan pembayaran cicilan nota {no}? Jurnal balik dibuat.")) return;
        await RunAsync(async () =>
        {
            await new TokoBatalService(DatabaseSettings.Load()).BayarPiutangAsync(Convert.ToDateTime(r["tgl_bayar"]), r.S("no_member"), no, r.S("kd_rek"), r.S("kd_rek_kontra"), KodeLegacy);
            await ReloadAsync();
            Ui.Ok(StatusText, $"{no} dibatalkan.");
        });
    }

    private async Task DaftarAsync() => await RunAsync(async () =>
        Ui.Fill(_daftar, await _svc.DaftarAsync(_period.From, _period.To, _cariDaftar.Text)));
}

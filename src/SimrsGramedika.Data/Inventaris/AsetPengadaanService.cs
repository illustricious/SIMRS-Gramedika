using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Keuangan;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Inventaris;

public enum JenisPengadaanAset { Pembelian, Penerimaan, Hibah }

public sealed record AsetBaris(string Kode, double Jumlah, double Harga, double Diskon);

/// <summary>Kepala faktur. Kredit: nama akun bayar (Pembelian). NoOrder/TglFaktur/TglTempo: Penerimaan.</summary>
public sealed record AsetFaktur(DateTime Tanggal, string Pemasok, string Nip, string AkunAset, IReadOnlyList<AsetBaris> Baris,
    double PpnPersen = 0, double Meterai = 0, string AkunBayar = "", string NoOrder = "", DateTime? TglFaktur = null, DateTime? TglTempo = null);

/// <summary>
/// Pengadaan (InventarisPembelian), Penerimaan (InventarisPemesanan) dan Hibah (InventarisHibah) aset, beserta pembatalannya
/// (InventarisCari...). Jurnal: debet akun aset (+ PPN Masukan), kredit kas / hutang aset / pendapatan hibah. Tidak ada stok.
/// Beda dari Java: batal memakai jurnal asal, dan penerimaan yang sudah dibayar atau dititip faktur tidak bisa dibatalkan.
/// </summary>
public sealed class AsetPengadaanService(DatabaseSettings settings, AuthenticatedUser user, JenisPengadaanAset jenis)
{
    private sealed record Meta(string Izin, string Tabel, string Detail, string Kunci, string Awalan, string Tanggal, string Judul, string Batal);

    private readonly Meta _m = jenis switch
    {
        JenisPengadaanAset.Pembelian => new("pengadaan_aset_inventaris", "inventaris_pembelian", "inventaris_detail_beli", "no_faktur", "PA", "tgl_beli",
            "PEMBELIAN ASET/INVETARIS", "PEMBATALAN PEMBELIAN ASET/INVENTARIS"),
        JenisPengadaanAset.Penerimaan => new("penerimaan_aset_inventaris", "inventaris_pemesanan", "inventaris_detail_pesan", "no_faktur", "PAI", "tgl_pesan",
            "PENERIMAAN BARANG ASET/INVENTARIS", "BATAL PENERIMAAN BARANG ASET/INVENTARIS"),
        _ => new("hibah_aset_inventaris", "inventaris_hibah", "inventaris_detail_hibah", "no_hibah", "HA", "tgl_hibah",
            "PENERIMAAN HIBAH ASET/INVENTARIS", "PEMBATALAN HIBAH ASET/INVENTARIS"),
    };

    public async Task<(List<(string Kode, string Nama)> Pemasok, List<(string Kode, string Nama)> Petugas, List<(string Kode, string Nama)> AkunAset, List<string> AkunBayar)> ReferensiAsync()
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        var sumber = jenis == JenisPengadaanAset.Hibah
            ? "SELECT kode_pemberi AS kode,nama_pemberi AS nama FROM pemberihibah ORDER BY nama_pemberi"
            : "SELECT kode_suplier AS kode,nama_suplier AS nama FROM inventaris_suplier ORDER BY nama_suplier";
        var s = (await db.QueryAsync(sumber)).Select(r => (r.S("kode"), r.S("nama"))).ToList();
        var p = (await db.QueryAsync("SELECT nip,nama FROM petugas WHERE status='1' ORDER BY nama")).Select(r => (r.S("nip"), r.S("nama"))).ToList();
        var a = (await db.QueryAsync("SELECT a.kd_rek,r.nm_rek FROM akun_aset_inventaris a JOIN rekening r ON r.kd_rek=a.kd_rek GROUP BY a.kd_rek,r.nm_rek ORDER BY r.nm_rek"))
            .Select(r => (r.S("kd_rek"), r.S("nm_rek"))).ToList();
        var b = (await db.QueryAsync("SELECT nama_bayar FROM akun_bayar ORDER BY nama_bayar")).Select(r => r.S("nama_bayar")).ToList();
        return (s, p, a, b);
    }

    public async Task<List<Row>> BarangAsync(string akunAset, string? cari)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT b.kode_barang,b.nama_barang,m.nama_merk,j.nama_jenis FROM inventaris_barang b
            JOIN akun_aset_inventaris a ON a.id_jenis=b.id_jenis AND a.kd_rek=@p0
            LEFT JOIN inventaris_merk m ON m.id_merk=b.id_merk LEFT JOIN inventaris_jenis j ON j.id_jenis=b.id_jenis
            WHERE CONCAT_WS(' ',b.kode_barang,b.nama_barang,m.nama_merk,j.nama_jenis) LIKE @p1
            ORDER BY b.nama_barang LIMIT 2000
            """, akunAset, "%" + (cari ?? "").Trim() + "%");
    }

    public async Task<string> NomorBerikutnyaAsync(DateTime tanggal)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        return await NomorAsync(db, tanggal);
    }

    private Task<string> NomorAsync(Db db, DateTime tanggal) => db.AutoNomorAsync(
        $"SELECT IFNULL(MAX(CONVERT(RIGHT({_m.Kunci},3),SIGNED)),0) FROM {_m.Tabel} WHERE {_m.Tanggal}=@p0", _m.Awalan + tanggal.ToString("yyyyMMdd"), 3, tanggal.Date);

    public async Task<string> SimpanAsync(AsetFaktur f)
    {
        Cek();
        var hibah = jenis == JenisPengadaanAset.Hibah;
        if (f.Pemasok.Length == 0) throw new ArgumentException(hibah ? "Pemberi hibah wajib dipilih." : "Suplier wajib dipilih.");
        if (f.Nip.Length == 0) throw new ArgumentException("Petugas wajib dipilih.");
        if (f.AkunAset.Length == 0) throw new ArgumentException("Akun aset wajib dipilih.");
        if (f.Baris.Count == 0 || f.Baris.Any(b => !(b.Jumlah > 0) || b.Harga < 0 || b.Diskon is < 0 or > 100)) throw new ArgumentException("Isi jumlah barang (lebih dari 0), harga, dan diskon 0-100%.");
        if (f.Baris.Select(b => b.Kode).Distinct().Count() != f.Baris.Count) throw new ArgumentException("Satu barang hanya boleh satu baris.");
        if (f.PpnPersen is < 0 or > 100 || f.Meterai < 0) throw new ArgumentException("PPN atau meterai tidak valid.");
        if (jenis == JenisPengadaanAset.Penerimaan && f.NoOrder.Trim().Length is 0 or > 20) throw new ArgumentException("No. order wajib diisi, maksimal 20 karakter.");

        var baris = f.Baris.Select(b =>
        {
            var sub = b.Jumlah * b.Harga;
            var dis = hibah ? 0 : sub * b.Diskon / 100;
            return (b, sub, dis, total: sub - dis);
        }).ToList();
        var subtotal = baris.Sum(x => x.sub);
        var potongan = baris.Sum(x => x.dis);
        var total = subtotal - potongan;
        var ppn = hibah ? 0 : Math.Round(f.PpnPersen / 100 * total, MidpointRounding.AwayFromZero);
        var meterai = hibah ? 0 : f.Meterai;
        var tagihan = total + ppn + meterai;
        if (!(tagihan > 0)) throw new ArgumentException("Nilai faktur harus lebih dari 0.");

        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            if (await db.CountAsync("SELECT COUNT(*) FROM petugas WHERE nip=@p0 AND status='1'", f.Nip) != 1) throw new InvalidOperationException("Petugas tidak valid.");
            foreach (var x in baris)
                if (await db.CountAsync("SELECT COUNT(*) FROM inventaris_barang b JOIN akun_aset_inventaris a ON a.id_jenis=b.id_jenis WHERE b.kode_barang=@p0 AND a.kd_rek=@p1", x.b.Kode, f.AkunAset) == 0)
                    throw new InvalidOperationException($"Barang {x.b.Kode} tidak termasuk akun aset yang dipilih.");
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun");
            var kontra = jenis switch
            {
                JenisPengadaanAset.Pembelian => await db.StrAsync("SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0", f.AkunBayar),
                JenisPengadaanAset.Penerimaan => akun.GetValueOrDefault("Kontra_Penerimaan_AsetInventaris", ""),
                _ => akun.GetValueOrDefault("Kontra_Hibah_Aset", ""),
            };
            if (string.IsNullOrEmpty(kontra)) throw new InvalidOperationException(jenis == JenisPengadaanAset.Pembelian ? "Akun bayar belum dipilih." : "Rekening kontra aset belum diatur di Pengaturan Rekening.");
            var rekPpn = akun.GetValueOrDefault("PPN_Masukan", "");
            if (ppn > 0 && rekPpn.Length == 0) throw new InvalidOperationException("Rekening PPN Masukan belum diatur di Pengaturan Rekening.");

            var no = await NomorAsync(db, f.Tanggal);
            switch (jenis)
            {
                case JenisPengadaanAset.Pembelian:
                    await db.ExecAsync("INSERT INTO inventaris_pembelian(no_faktur,kode_suplier,nip,tgl_beli,subtotal,potongan,total,ppn,meterai,tagihan,kd_rek,kd_rek_aset) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11)",
                        no, f.Pemasok, f.Nip, f.Tanggal.Date, subtotal, potongan, total, ppn, meterai, tagihan, kontra, f.AkunAset);
                    break;
                case JenisPengadaanAset.Penerimaan:
                    await db.ExecAsync("INSERT INTO inventaris_pemesanan(no_faktur,no_order,kode_suplier,nip,tgl_pesan,tgl_faktur,tgl_tempo,total1,potongan,total2,ppn,meterai,tagihan,status,kd_rek_aset) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,'Belum Dibayar',@p13)",
                        no, f.NoOrder.Trim(), f.Pemasok, f.Nip, f.Tanggal.Date, (f.TglFaktur ?? f.Tanggal).Date, (f.TglTempo ?? f.Tanggal).Date,
                        subtotal, potongan, total, ppn, meterai, tagihan, f.AkunAset);
                    break;
                default:
                    await db.ExecAsync("INSERT INTO inventaris_hibah(no_hibah,kode_pemberi,nip,tgl_hibah,totalhibah,kd_rek_aset) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)",
                        no, f.Pemasok, f.Nip, f.Tanggal.Date, subtotal, f.AkunAset);
                    break;
            }
            foreach (var (b, sub, dis, tot) in baris)
            {
                if (hibah)
                    await db.ExecAsync("INSERT INTO inventaris_detail_hibah(no_hibah,kode_barang,jumlah,h_hibah,subtotalhibah) VALUES(@p0,@p1,@p2,@p3,@p4)", no, b.Kode, b.Jumlah, b.Harga, sub);
                else
                    await db.ExecAsync($"INSERT INTO {_m.Detail}(no_faktur,kode_barang,jumlah,harga,subtotal,dis,besardis,total) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)",
                        no, b.Kode, b.Jumlah, b.Harga, sub, b.Diskon, dis, tot);
            }
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"{_m.Judul}, OLEH {user.KodeLegacy}",
                [new(f.AkunAset, "Aset", total + meterai, 0), new(rekPpn, "PPN Masukan", ppn, 0), new(kontra, "Kontra", 0, tagihan)]);
            await db.CommitAsync();
            return no;
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task<List<Row>> DaftarAsync(DateTime dari, DateTime sampai, string? cari)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        var (sumber, kode, nama) = jenis == JenisPengadaanAset.Hibah ? ("pemberihibah", "kode_pemberi", "nama_pemberi") : ("inventaris_suplier", "kode_suplier", "nama_suplier");
        var (nilai, status) = jenis switch
        {
            JenisPengadaanAset.Pembelian => ("h.tagihan", "''"),
            JenisPengadaanAset.Penerimaan => ("h.tagihan", "h.status"),
            _ => ("h.totalhibah", "''"),
        };
        return await db.QueryAsync($"""
            SELECT h.{_m.Kunci} AS no,h.{_m.Tanggal} AS tanggal,s.{nama} AS pemasok,p.nama AS petugas,{nilai} AS nilai,{status} AS status,
                   (SELECT GROUP_CONCAT(CONCAT(b.nama_barang,' x',d.jumlah) SEPARATOR ', ') FROM {_m.Detail} d
                    LEFT JOIN inventaris_barang b ON b.kode_barang=d.kode_barang WHERE d.{_m.Kunci}=h.{_m.Kunci}) AS barang
            FROM {_m.Tabel} h LEFT JOIN {sumber} s ON s.{kode}=h.{kode} LEFT JOIN petugas p ON p.nip=h.nip
            WHERE h.{_m.Tanggal} BETWEEN @p0 AND @p1 AND CONCAT_WS(' ',h.{_m.Kunci},s.{nama},p.nama) LIKE @p2
            ORDER BY h.{_m.Tanggal} DESC,h.{_m.Kunci} DESC LIMIT 2000
            """, dari.Date, sampai.Date, "%" + (cari ?? "").Trim() + "%");
    }

    public async Task BatalAsync(string no)
    {
        Cek();
        await using var db = await Db.OpenAsync(settings);
        await db.BeginAsync();
        try
        {
            var h = await db.FirstAsync($"SELECT * FROM {_m.Tabel} WHERE {_m.Kunci}=@p0 FOR UPDATE", no) ?? throw new InvalidOperationException("Faktur sudah tidak ada.");
            if (jenis == JenisPengadaanAset.Penerimaan && h.S("status") != "Belum Dibayar")
                throw new InvalidOperationException($"Penerimaan berstatus {h.S("status")}; batalkan pembayaran atau titip fakturnya dulu.");
            var nilai = h.D(jenis == JenisPengadaanAset.Hibah ? "totalhibah" : "tagihan");
            var jurnal = await db.StrAsync("SELECT no_jurnal FROM jurnal WHERE no_bukti=@p0 AND keterangan LIKE @p1 ORDER BY tgl_jurnal DESC,jam_jurnal DESC,no_jurnal DESC LIMIT 1",
                no, _m.Judul + "%");
            var asal = string.IsNullOrEmpty(jurnal) ? [] : await db.QueryAsync("SELECT kd_rek,debet,kredit FROM detailjurnal WHERE no_jurnal=@p0 FOR UPDATE", jurnal);
            if (asal.Count == 0 || Math.Abs(asal.Sum(x => x.D("debet")) - nilai) > 0.01 || Math.Abs(asal.Sum(x => x.D("kredit")) - nilai) > 0.01)
                throw new InvalidOperationException("Jurnal asal tidak cocok; batalkan lewat Khanza setelah rekonsiliasi.");
            await db.ExecAsync($"DELETE FROM {_m.Detail} WHERE {_m.Kunci}=@p0", no);
            await db.ExecAsync($"DELETE FROM {_m.Tabel} WHERE {_m.Kunci}=@p0", no);
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, no, $"{_m.Batal}, OLEH {user.KodeLegacy}",
                asal.Select(x => new JurnalLine(x.S("kd_rek"), "Pembalik", x.D("kredit"), x.D("debet"))));
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    private void Cek()
    {
        if (!user.HasPermission(_m.Izin)) throw new InvalidOperationException($"Akun tidak memiliki hak {_m.Izin}.");
    }
}

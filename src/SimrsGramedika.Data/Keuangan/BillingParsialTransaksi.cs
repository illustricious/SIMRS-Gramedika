using System.Text.Json;
using SimrsGramedika.Config;
using SimrsGramedika.Core.Auth;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Keuangan;

public sealed record RiwayatPembayaranParsial(string SourceKey, DateTime Waktu, string NamaLayanan, string NamaBayar,
    decimal Jumlah, string Status, string Petugas, DateTime? WaktuBatal, string PetugasBatal);

/// <summary>Payment and exact reversal for Gramedika-created partial outpatient billing rows.</summary>
public sealed class BillingParsialTransaksi(DatabaseSettings settings, AuthenticatedUser user)
{
    private const string Izin = "billing_ralan";
    private sealed record Komponen(string Kunci, string Jenis, string Kode, string Nama, string Status,
        string StatusBilling, decimal Nilai, decimal Jumlah, string AkunPendapatan, string? AkunSuspense);
    private sealed record BillingSidecar(long Id, string NoNota, string SourceKind, string BillingStatus,
        int NoIndex, DateTime TanggalBayar, string NamaBayar, decimal Jumlah, string NamaLayanan, string JurnalJson);

    public static bool BolehBukaDariRegistrasi(AuthenticatedUser user) =>
        user.HasPermission("billing_parsial") && BolehAksesBilling(user);

    public async Task<string?> PeriksaPembukaanRegistrasiAsync(string noRawat)
    {
        PastikanPembayaranDiizinkan();
        await using var db = await Db.OpenAsync(settings);
        var visit = await BacaKunjunganAsync(db, noRawat, kunci: false);
        await PastikanKunjunganLayakAsync(db, visit);
        return (await db.FirstAsync("""
            SELECT no_rawat FROM piutang_pasien
            WHERE no_rkm_medis=@p0 AND status='Belum Lunas'
            ORDER BY tgl_piutang ASC, no_rawat ASC LIMIT 1
            """, visit.S("no_rkm_medis")))?.S("no_rawat");
    }

    public async Task<IReadOnlyList<string>> AkunBayarAsync()
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        await PastikanMigrasiAsync(db);
        return (await db.QueryAsync("""
            SELECT nama_bayar FROM akun_bayar WHERE COALESCE(ppn,0)=0 AND COALESCE(kd_rek,'')<>'' ORDER BY nama_bayar
            """)).Select(r => r.S("nama_bayar")).ToArray();
    }

    public async Task<IReadOnlyList<RiwayatPembayaranParsial>> RiwayatAsync(string noRawat)
    {
        PastikanIzin();
        if (string.IsNullOrWhiteSpace(noRawat)) throw new ArgumentException("No. Rawat wajib diisi.", nameof(noRawat));
        await using var db = await Db.OpenAsync(settings);
        await PastikanMigrasiAsync(db);
        var rows = await db.QueryAsync("""
            SELECT source_key,waktu_buat,nama_layanan,nama_bayar,jumlah,status,petugas_buat,waktu_batal,petugas_batal
            FROM grm_billing_parsial WHERE no_rawat=@p0 ORDER BY id DESC
            """, noRawat);
        return rows.Select(r => new RiwayatPembayaranParsial(r.S("source_key"),
            Convert.ToDateTime(r["waktu_buat"]), r.S("nama_layanan"), r.S("nama_bayar"),
            Convert.ToDecimal(r["jumlah"]), r.S("status"), r.S("petugas_buat"),
            r["waktu_batal"] is null or DBNull ? null : Convert.ToDateTime(r["waktu_batal"]),
            r.S("petugas_batal"))).ToArray();
    }

    public async Task<string> BayarAsync(string noRawat, TindakanParsial dipilih, string akunBayar)
    {
        PastikanPembayaranDiizinkan();
        if (string.IsNullOrWhiteSpace(noRawat) || string.IsNullOrWhiteSpace(dipilih.SourceKey))
            throw new ArgumentException("Kunjungan dan identitas komponen wajib diisi.");
        if (string.IsNullOrWhiteSpace(akunBayar)) throw new ArgumentException("Pilih akun pembayaran.");

        await using var db = await Db.OpenAsync(settings);
        await PastikanMigrasiAsync(db);
        await db.BeginAsync();
        try
        {
            var visit = await KunciKunjunganAsync(db, noRawat);
            await PastikanKunjunganLayakAsync(db, visit);
            var notaLama = await db.StrAsync("SELECT COALESCE(no_nota,'') FROM nota_jalan WHERE no_rawat=@p0", noRawat);
            if (notaLama.Length > 0)
            {
                // Kunci nota yang ada saja. Mengunci celah nomor rawat tanpa nota membuat dua penerbitan baru saling menunggu.
                var notaTerkunci = await db.FirstAsync("SELECT no_nota FROM nota_jalan WHERE no_rawat=@p0 FOR UPDATE", noRawat);
                if (notaTerkunci?.S("no_nota") != notaLama)
                    throw new InvalidOperationException("Nota parsial berubah. Muat ulang daftar.");
                await PastikanNotaParsialBisaDilanjutkanAsync(db, noRawat, notaLama);
            }

            var komponen = await BacaKomponenAsync(db, noRawat, dipilih.SourceKey, forUpdate: true);
            if (komponen.Status != "Belum")
                throw new InvalidOperationException("Komponen sudah dibayar atau berubah. Muat ulang daftar.");
            if (komponen.Nilai <= 0 || komponen.Jumlah <= 0)
                throw new InvalidOperationException("Nilai komponen harus lebih dari nol.");
            if (await db.CountAsync("""
                    SELECT COUNT(*) FROM grm_billing_parsial WHERE no_rawat=@p0 AND source_key=@p1 AND status='Aktif'
                    """, noRawat, dipilih.SourceKey) > 0)
                throw new InvalidOperationException("Komponen ini sudah memiliki pembayaran parsial aktif.");

            var akunBayarRow = await db.FirstAsync("""
                SELECT kd_rek FROM akun_bayar WHERE nama_bayar=@p0 AND COALESCE(ppn,0)=0 AND COALESCE(kd_rek,'')<>''
                FOR UPDATE
                """, akunBayar) ?? throw new InvalidOperationException("Akun bayar tidak valid atau memiliki biaya admin.");
            var lines = new List<JurnalLine> { new(akunBayarRow.S("kd_rek"), akunBayar, (double)komponen.Nilai, 0) };
            var akun = await JurnalPoster.ReadAkunAsync(db.Conn, db.Tx, "set_akun_ralan");
            if (komponen.AkunSuspense is { } kolomSuspense)
            {
                var kodeSuspense = akun.GetValueOrDefault(kolomSuspense, "");
                if (string.IsNullOrWhiteSpace(kodeSuspense))
                    throw new InvalidOperationException($"Rekening {kolomSuspense} belum diatur.");
                var saldo = Convert.ToDecimal(await db.ScalarAsync("""
                    SELECT COALESCE(SUM(d.debet-d.kredit),0) FROM jurnal j
                    JOIN detailjurnal d ON d.no_jurnal=j.no_jurnal
                    WHERE j.no_bukti=@p0 AND d.kd_rek=@p1
                    """, noRawat, kodeSuspense) ?? 0m);
                if (saldo < komponen.Nilai)
                    throw new InvalidOperationException("Saldo suspense belum mencakup seluruh komponen. Selesaikan atau rekonsiliasi layanan di Khanza sebelum menagih parsial.");
                lines.Add(new(kodeSuspense, "Pelunasan Suspen Rawat Jalan", 0, (double)komponen.Nilai));
            }
            else
            {
                var akunPendapatan = akun.GetValueOrDefault(komponen.AkunPendapatan, "");
                if (string.IsNullOrWhiteSpace(akunPendapatan))
                    throw new InvalidOperationException($"Rekening {komponen.AkunPendapatan} belum diatur.");
                lines.Add(new(akunPendapatan, komponen.Nama, 0, (double)komponen.Nilai));
            }

            var now = Convert.ToDateTime(await db.ScalarAsync("SELECT NOW()"));
            var noNota = notaLama;
            var noIndex = checked((int)await db.CountAsync("""
                SELECT COALESCE(MAX(noindex),-1)+1 FROM billing WHERE no_rawat=@p0 FOR UPDATE
                """, noRawat));
            var noJurnal = await JurnalPoster.PostAsync(db.Conn, db.Tx!, noRawat,
                $"PEMBAYARAN PARSIAL RAWAT JALAN {noRawat} {komponen.Nama}, OLEH {user.KodeLegacy}", lines)
                ?? throw new InvalidOperationException("Jurnal pembayaran parsial kosong.");

            await TandaiTerbayarAsync(db, noRawat, komponen);
            if (notaLama.Length == 0)
                await db.WithNamedLockAsync($"simrs.nota.jalan.ps.{db.Conn.Database}.{now:yyyyMMdd}",
                    "Nomor nota parsial sedang dibuat oleh pengguna lain. Coba lagi.", async () =>
                {
                    noNota = await BuatNomorNotaAsync(db, now);
                    await db.ExecAsync("INSERT INTO nota_jalan(no_rawat,no_nota,tanggal,jam) VALUES (@p0,@p1,@p2,@p3)",
                        noRawat, noNota, now.Date, now.TimeOfDay);
                });
            await db.ExecAsync("""
                INSERT INTO billing(noindex,no_rawat,tgl_byr,no,nm_perawatan,pemisah,biaya,jumlah,tambahan,totalbiaya,status)
                VALUES (@p0,@p1,@p2,@p3,@p4,':',@p5,@p6,0,@p7,@p8)
                """, noIndex, noRawat, now.Date, komponen.Kode, komponen.Nama, komponen.Nilai / komponen.Jumlah,
                komponen.Jumlah, komponen.Nilai, komponen.StatusBilling);
            await db.ExecAsync("""
                INSERT INTO billing(noindex,no_rawat,tgl_byr,no,nm_perawatan,pemisah,biaya,jumlah,tambahan,totalbiaya,status)
                VALUES (@p0,@p1,@p2,'','Total Tagihan',':',0,0,0,@p3,'Tagihan')
                """, noIndex + 1, noRawat, now.Date, komponen.Nilai);
            await db.ExecAsync("""
                INSERT INTO detail_nota_jalan(no_rawat,nama_bayar,besarppn,besar_bayar) VALUES (@p0,@p1,0,@p2)
                ON DUPLICATE KEY UPDATE besar_bayar=besar_bayar+VALUES(besar_bayar)
                """, noRawat, akunBayar, komponen.Nilai);
            await SimpanSadewaAsync(db, visit, noRawat, komponen.Nilai, now);
            await db.ExecAsync("UPDATE reg_periksa SET status_bayar='Sudah Bayar' WHERE no_rawat=@p0", noRawat);
            await db.ExecAsync("""
                INSERT INTO grm_billing_parsial
                    (no_rawat,no_nota,source_key,source_kind,billing_status,billing_noindex,tanggal_byr,nama_bayar,
                     jumlah,nama_layanan,jurnal_json,status,waktu_buat,petugas_buat)
                VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,'Aktif',@p11,@p12)
                """, noRawat, noNota, dipilih.SourceKey, dipilih.SourceKey.Split('|')[0], komponen.StatusBilling,
                noIndex, now.Date, akunBayar, komponen.Nilai, komponen.Nama,
                JsonSerializer.Serialize(lines), now, user.KodeLegacy);
            await db.CommitAsync();
            return noNota;
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task BatalkanAsync(string noRawat, TindakanParsial dipilih)
    {
        PastikanIzin();
        if (!user.HasPermission("hapus_nota_salah"))
            throw new UnauthorizedAccessException("Akun tidak memiliki hak hapus nota salah.");
        await using var db = await Db.OpenAsync(settings);
        await PastikanMigrasiAsync(db);
        await db.BeginAsync();
        try
        {
            _ = await KunciKunjunganAsync(db, noRawat);
            var record = await BacaSidecarAsync(db, noRawat, dipilih.SourceKey)
                ?? throw new InvalidOperationException("Tidak ada pembayaran Gramedika aktif untuk komponen ini. Nota dari Khanza dibatalkan di Khanza.");
            if (await db.StrAsync("SELECT COALESCE(no_nota,'') FROM nota_jalan WHERE no_rawat=@p0", noRawat) != record.NoNota)
                throw new InvalidOperationException("Nota sudah berubah. Muat ulang sebelum membatalkan komponen.");
            var komponen = await BacaKomponenAsync(db, noRawat, dipilih.SourceKey, forUpdate: true, allowPaid: true);
            await BatalkanTandaTerbayarAsync(db, noRawat, komponen);

            var asli = JsonSerializer.Deserialize<List<JurnalLine>>(record.JurnalJson)
                ?? throw new InvalidOperationException("Rincian jurnal pembayaran tidak terbaca; pembatalan dihentikan.");
            var pembalik = asli.Select(x => new JurnalLine(x.KdRek, x.NmRek, x.Kredit, x.Debet)).ToList();
            await JurnalPoster.PostAsync(db.Conn, db.Tx!, noRawat,
                $"PEMBATALAN PEMBAYARAN PARSIAL RAWAT JALAN {noRawat} {record.NamaLayanan}, OLEH {user.KodeLegacy}", pembalik);

            var noIndex = checked((int)await db.CountAsync("SELECT COALESCE(MAX(noindex),-1)+1 FROM billing WHERE no_rawat=@p0 FOR UPDATE", noRawat));
            var now = Convert.ToDateTime(await db.ScalarAsync("SELECT NOW()"));
            var billingBatal = await db.ExecAsync("""
                INSERT INTO billing(noindex,no_rawat,tgl_byr,no,nm_perawatan,pemisah,biaya,jumlah,tambahan,totalbiaya,status)
                SELECT @p0,no_rawat,@p1,no,nm_perawatan,':',-biaya,jumlah,0,-totalbiaya,status
                FROM billing WHERE no_rawat=@p2 AND noindex=@p3 AND tgl_byr=@p4
                """, noIndex, now.Date, noRawat, record.NoIndex, record.TanggalBayar);
            if (billingBatal != 1) throw new InvalidOperationException("Baris billing asal berubah. Pembatalan dibatalkan.");
            await db.ExecAsync("""
                INSERT INTO billing(noindex,no_rawat,tgl_byr,no,nm_perawatan,pemisah,biaya,jumlah,tambahan,totalbiaya,status)
                VALUES (@p0,@p1,@p2,'','Pembatalan Tagihan Parsial',':',0,0,0,@p3,'Tagihan')
                """, noIndex + 1, noRawat, now.Date, -record.Jumlah);

            var berubah = await db.ExecAsync("""
                UPDATE detail_nota_jalan SET besar_bayar=besar_bayar-@p2
                WHERE no_rawat=@p0 AND nama_bayar=@p1 AND besar_bayar>=@p2
                """, noRawat, record.NamaBayar, record.Jumlah);
            if (berubah != 1) throw new InvalidOperationException("Saldo akun bayar sudah berubah; pembatalan dibatalkan.");
            await db.ExecAsync("DELETE FROM detail_nota_jalan WHERE no_rawat=@p0 AND besar_bayar=0 AND COALESCE(besarppn,0)=0", noRawat);
            var sadewa = await db.ExecAsync("""
                UPDATE tagihan_sadewa SET jumlah_tagihan=jumlah_tagihan-@p1,jumlah_bayar=jumlah_bayar-@p1
                WHERE no_nota=@p0 AND jumlah_tagihan>=@p1 AND jumlah_bayar>=@p1
                """, noRawat, record.Jumlah);
            if (sadewa != 1) throw new InvalidOperationException("Ringkasan penerimaan Sadewa tidak cocok; pembatalan dibatalkan.");
            await db.ExecAsync("DELETE FROM tagihan_sadewa WHERE no_nota=@p0 AND jumlah_tagihan=0 AND jumlah_bayar=0", noRawat);
            var sidecarBatal = await db.ExecAsync("""
                UPDATE grm_billing_parsial SET status='Dibatalkan',waktu_batal=NOW(),petugas_batal=@p2
                WHERE id=@p0 AND status='Aktif' AND no_rawat=@p1
                """, record.Id, noRawat, user.KodeLegacy);
            if (sidecarBatal != 1) throw new InvalidOperationException("Status pembayaran sudah berubah. Muat ulang daftarnya.");

            var tersisa = await db.CountAsync("SELECT COUNT(*) FROM grm_billing_parsial WHERE no_rawat=@p0 AND status='Aktif'", noRawat);
            var totalBilling = Convert.ToDecimal(await db.ScalarAsync("SELECT COALESCE(SUM(totalbiaya),0) FROM billing WHERE no_rawat=@p0", noRawat) ?? 0m);
            var masihDibayar = await db.CountAsync("SELECT COUNT(*) FROM detail_nota_jalan WHERE no_rawat=@p0", noRawat) > 0;
            if (tersisa == 0 && totalBilling == 0 && !masihDibayar)
            {
                await db.ExecAsync("DELETE FROM billing WHERE no_rawat=@p0", noRawat);
                await db.ExecAsync("DELETE FROM detail_nota_jalan WHERE no_rawat=@p0", noRawat);
                await db.ExecAsync("DELETE FROM tagihan_sadewa WHERE no_nota=@p0", noRawat);
                await db.ExecAsync("DELETE FROM nota_jalan WHERE no_rawat=@p0 AND no_nota=@p1", noRawat, record.NoNota);
                await db.ExecAsync("UPDATE reg_periksa SET status_bayar='Belum Bayar' WHERE no_rawat=@p0", noRawat);
            }
            await db.CommitAsync();
        }
        catch { await db.DisposeTxAsync(); throw; }
    }

    public async Task<bool> BisaDibatalkanAsync(string noRawat, string sourceKey)
    {
        PastikanIzin();
        await using var db = await Db.OpenAsync(settings);
        await PastikanMigrasiAsync(db);
        return await db.CountAsync("""
            SELECT COUNT(*) FROM grm_billing_parsial WHERE no_rawat=@p0 AND source_key=@p1 AND status='Aktif'
            """, noRawat, sourceKey) > 0;
    }

    private async Task<Komponen> BacaKomponenAsync(Db db, string rawat, string key, bool forUpdate, bool allowPaid = false)
    {
        var k = key.Split('|');
        if (k.Length < 2) throw new InvalidOperationException("Identitas komponen tidak dikenal.");
        var suffix = forUpdate ? " FOR UPDATE" : "";
        string sql; object?[] args;
        switch (k[0])
        {
            case "dr" when k.Length == 5:
                sql = """
                    SELECT t.kd_jenis_prw kode,j.nm_perawatan nama,t.stts_bayar status,t.biaya_rawat nilai,1 jumlah
                    FROM rawat_jl_dr t JOIN jns_perawatan j ON j.kd_jenis_prw=t.kd_jenis_prw
                    WHERE t.no_rawat=@p0 AND t.kd_jenis_prw=@p1 AND t.kd_dokter=@p2 AND t.tgl_perawatan=@p3 AND t.jam_rawat=@p4
                    """ + suffix; args = [rawat,k[1],k[2],DateTime.Parse(k[3]),TimeSpan.Parse(k[4])]; break;
            case "pr" when k.Length == 5:
                sql = """
                    SELECT t.kd_jenis_prw kode,j.nm_perawatan nama,t.stts_bayar status,t.biaya_rawat nilai,1 jumlah
                    FROM rawat_jl_pr t JOIN jns_perawatan j ON j.kd_jenis_prw=t.kd_jenis_prw
                    WHERE t.no_rawat=@p0 AND t.kd_jenis_prw=@p1 AND t.nip=@p2 AND t.tgl_perawatan=@p3 AND t.jam_rawat=@p4
                    """ + suffix; args = [rawat,k[1],k[2],DateTime.Parse(k[3]),TimeSpan.Parse(k[4])]; break;
            case "drpr" when k.Length == 6:
                sql = """
                    SELECT t.kd_jenis_prw kode,j.nm_perawatan nama,t.stts_bayar status,t.biaya_rawat nilai,1 jumlah
                    FROM rawat_jl_drpr t JOIN jns_perawatan j ON j.kd_jenis_prw=t.kd_jenis_prw
                    WHERE t.no_rawat=@p0 AND t.kd_jenis_prw=@p1 AND t.kd_dokter=@p2 AND t.nip=@p3 AND t.tgl_perawatan=@p4 AND t.jam_rawat=@p5
                    """ + suffix; args = [rawat,k[1],k[2],k[3],DateTime.Parse(k[4]),TimeSpan.Parse(k[5])]; break;
            case "reg" when k.Length == 2 && k[1] == rawat:
                var reg = await db.FirstAsync("SELECT biaya_reg nilai FROM reg_periksa WHERE no_rawat=@p0", rawat);
                var paidReg = await db.CountAsync("SELECT COUNT(*) FROM permintaan_registrasi WHERE no_rawat=@p0", rawat) > 0;
                if (reg is null) throw new InvalidOperationException("Registrasi tidak ditemukan.");
                return new(key,"Registrasi","REG","Registrasi poli",paidReg ? "Sudah" : "Belum","Registrasi",
                    Convert.ToDecimal(reg["nilai"] ?? 0m),1,"Registrasi_Ralan",null);
            case "rad" when k.Length == 3:
                sql = """
                    SELECT p.kd_jenis_prw kode,j.nm_perawatan nama,p.stts_bayar status,j.total_byr nilai,1 jumlah
                    FROM permintaan_pemeriksaan_radiologi p JOIN permintaan_radiologi r ON r.noorder=p.noorder
                    JOIN jns_perawatan_radiologi j ON j.kd_jenis_prw=p.kd_jenis_prw
                    WHERE r.no_rawat=@p0 AND p.noorder=@p1 AND p.kd_jenis_prw=@p2 AND r.status='ralan'
                    """ + suffix; args = [rawat,k[1],k[2]]; break;
            case "labpk" or "labpa" or "labmb" when k.Length == 3:
                var (tblOrder,tblRinci) = k[0] switch
                {
                    "labpk" => ("permintaan_lab","permintaan_pemeriksaan_lab"),
                    "labpa" => ("permintaan_labpa","permintaan_pemeriksaan_labpa"),
                    _ => ("permintaan_labmb","permintaan_pemeriksaan_labmb"),
                };
                sql = $"""
                    SELECT p.kd_jenis_prw kode,j.nm_perawatan nama,p.stts_bayar status,j.total_byr nilai,1 jumlah
                    FROM {tblRinci} p JOIN {tblOrder} r ON r.noorder=p.noorder JOIN jns_perawatan_lab j ON j.kd_jenis_prw=p.kd_jenis_prw
                    WHERE r.no_rawat=@p0 AND p.noorder=@p1 AND p.kd_jenis_prw=@p2 AND r.status='ralan'
                    """ + suffix; args = [rawat,k[1],k[2]]; break;
            case "obat" when k.Length == 4:
                sql = """
                    SELECT d.kode_brng kode,b.nama_brng nama,
                        CASE WHEN p.kode_brng IS NULL THEN 'Belum' ELSE 'Sudah' END status,d.total nilai,d.jml jumlah
                    FROM detail_pemberian_obat d JOIN databarang b ON b.kode_brng=d.kode_brng
                    LEFT JOIN permintaan_obat p ON p.tanggal=d.tgl_perawatan AND p.jam=d.jam AND p.no_rawat=d.no_rawat AND p.kode_brng=d.kode_brng
                    WHERE d.no_rawat=@p0 AND d.tgl_perawatan=@p1 AND d.jam=@p2 AND d.kode_brng=@p3 AND d.status='Ralan'
                    """ + suffix; args = [rawat,DateTime.Parse(k[1]),TimeSpan.Parse(k[2]),k[3]]; break;
            case "labdetailpk" or "labdetailmb" when k.Length == 4:
                var orderTable = k[0] == "labdetailpk" ? "permintaan_lab" : "permintaan_labmb";
                var detailTable = k[0] == "labdetailpk" ? "permintaan_detail_permintaan_lab" : "permintaan_detail_permintaan_labmb";
                sql = $"""
                    SELECT CONCAT(d.kd_jenis_prw,'/',d.id_template) kode,t.Pemeriksaan nama,d.stts_bayar status,t.biaya_item nilai,1 jumlah
                    FROM {detailTable} d JOIN {orderTable} r ON r.noorder=d.noorder JOIN template_laboratorium t ON t.id_template=d.id_template
                    WHERE r.no_rawat=@p0 AND d.noorder=@p1 AND d.kd_jenis_prw=@p2 AND d.id_template=@p3 AND r.status='ralan'
                    """ + suffix; args = [rawat,k[1],k[2],int.Parse(k[3])]; break;
            default: throw new InvalidOperationException("Jenis komponen billing parsial belum didukung.");
        }
        var row = await db.FirstAsync(sql, args) ?? throw new InvalidOperationException("Komponen sumber tidak ditemukan. Muat ulang daftar.");
        var status = row.S("status");
        if (!allowPaid && status != "Belum") throw new InvalidOperationException("Komponen sudah dibayar atau berubah. Muat ulang daftar.");
        var (kind, income, suspense) = k[0] switch
        {
            "dr" or "pr" or "drpr" => ("Tindakan", "Tindakan_Ralan", "Suspen_Piutang_Tindakan_Ralan"),
            "rad" => ("Radiologi", "Radiologi_Ralan", "Suspen_Piutang_Radiologi_Ralan"),
            "labpk" or "labpa" or "labmb" or "labdetailpk" or "labdetailmb" => ("Laborat", "Laborat_Ralan", "Suspen_Piutang_Laborat_Ralan"),
            "obat" => ("Obat", "Obat_Ralan", "Suspen_Piutang_Obat_Ralan"),
            _ => ("", "", ""),
        };
        return new(key, kind, row.S("kode"), row.S("nama"), status, kind switch
            { "Tindakan" => k[0] == "dr" ? "Ralan Dokter" : k[0] == "pr" ? "Ralan Paramedis" : "Ralan Dokter Paramedis", _ => kind },
            Convert.ToDecimal(row["nilai"] ?? 0m), Convert.ToDecimal(row["jumlah"] ?? 1m), income, suspense);
    }

    private static Task<Row> KunciKunjunganAsync(Db db, string noRawat) => BacaKunjunganAsync(db, noRawat, kunci: true);

    private static async Task<Row> BacaKunjunganAsync(Db db, string noRawat, bool kunci)
    {
        var row = await db.FirstAsync($"""
            SELECT no_rawat,status_lanjut,stts,status_bayar,no_rkm_medis,almt_pj,kd_pj,COALESCE(biaya_reg,0) biaya_reg
            FROM reg_periksa WHERE no_rawat=@p0 {(kunci ? "FOR UPDATE" : "")}
            """, noRawat) ?? throw new InvalidOperationException("No. Rawat tidak ditemukan.");
        if (row.S("status_lanjut") != "Ralan" || row.S("stts") == "Batal")
            throw new InvalidOperationException("Billing parsial hanya untuk kunjungan rawat jalan aktif.");
        return row;
    }

    private static async Task PastikanKunjunganLayakAsync(Db db, Row visit)
    {
        if (await db.CountAsync("SELECT COUNT(*) FROM kamar_inap WHERE no_rawat=@p0", visit.S("no_rawat")) > 0)
            throw new InvalidOperationException("Kunjungan pernah masuk rawat inap. Gunakan billing rawat inap.");
        if (await db.CountAsync("SELECT COUNT(*) FROM set_input_parsial WHERE kd_pj=@p0", visit.S("kd_pj")) == 0)
            throw new InvalidOperationException("Penjamin kunjungan tidak diizinkan untuk billing parsial.");
    }

    private async Task TandaiTerbayarAsync(Db db, string rawat, Komponen c)
    {
        var k = c.Kunci.Split('|'); int changed;
        switch (k[0])
        {
            case "dr": changed = await db.ExecAsync("UPDATE rawat_jl_dr SET stts_bayar='Suspen' WHERE no_rawat=@p0 AND kd_jenis_prw=@p1 AND kd_dokter=@p2 AND tgl_perawatan=@p3 AND jam_rawat=@p4 AND stts_bayar='Belum'", rawat,k[1],k[2],DateTime.Parse(k[3]),TimeSpan.Parse(k[4])); break;
            case "pr": changed = await db.ExecAsync("UPDATE rawat_jl_pr SET stts_bayar='Suspen' WHERE no_rawat=@p0 AND kd_jenis_prw=@p1 AND nip=@p2 AND tgl_perawatan=@p3 AND jam_rawat=@p4 AND stts_bayar='Belum'", rawat,k[1],k[2],DateTime.Parse(k[3]),TimeSpan.Parse(k[4])); break;
            case "drpr": changed = await db.ExecAsync("UPDATE rawat_jl_drpr SET stts_bayar='Suspen' WHERE no_rawat=@p0 AND kd_jenis_prw=@p1 AND kd_dokter=@p2 AND nip=@p3 AND tgl_perawatan=@p4 AND jam_rawat=@p5 AND stts_bayar='Belum'", rawat,k[1],k[2],k[3],DateTime.Parse(k[4]),TimeSpan.Parse(k[5])); break;
            case "reg": changed = await db.ExecAsync("INSERT INTO permintaan_registrasi(no_rawat,biaya) SELECT no_rawat,COALESCE(biaya_reg,0) FROM reg_periksa WHERE no_rawat=@p0 AND NOT EXISTS(SELECT 1 FROM permintaan_registrasi WHERE no_rawat=@p0)", rawat); break;
            case "rad": changed = await db.ExecAsync("UPDATE permintaan_pemeriksaan_radiologi SET stts_bayar='Sudah' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND stts_bayar='Belum'", k[1],k[2]); break;
            case "labpk": changed = await db.ExecAsync("UPDATE permintaan_pemeriksaan_lab SET stts_bayar='Sudah' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND stts_bayar='Belum'", k[1],k[2]); break;
            case "labpa": changed = await db.ExecAsync("UPDATE permintaan_pemeriksaan_labpa SET stts_bayar='Sudah' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND stts_bayar='Belum'", k[1],k[2]); break;
            case "labmb": changed = await db.ExecAsync("UPDATE permintaan_pemeriksaan_labmb SET stts_bayar='Sudah' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND stts_bayar='Belum'", k[1],k[2]); break;
            case "labdetailpk": changed = await db.ExecAsync("UPDATE permintaan_detail_permintaan_lab SET stts_bayar='Sudah' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND id_template=@p2 AND stts_bayar='Belum'", k[1],k[2],int.Parse(k[3])); break;
            case "labdetailmb": changed = await db.ExecAsync("UPDATE permintaan_detail_permintaan_labmb SET stts_bayar='Sudah' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND id_template=@p2 AND stts_bayar='Belum'", k[1],k[2],int.Parse(k[3])); break;
            case "obat": changed = await db.ExecAsync("INSERT INTO permintaan_obat(tanggal,jam,no_rawat,kode_brng) VALUES (@p0,@p1,@p2,@p3)", DateTime.Parse(k[1]),TimeSpan.Parse(k[2]),rawat,k[3]); break;
            default: throw new InvalidOperationException("Jenis komponen tidak dapat ditagih.");
        }
        if (changed != 1) throw new InvalidOperationException("Status sumber berubah saat transaksi. Tidak ada perubahan yang disimpan.");
    }

    private async Task BatalkanTandaTerbayarAsync(Db db, string rawat, Komponen c)
    {
        var k=c.Kunci.Split('|'); int changed;
        switch(k[0])
        {
            case "dr": changed=await db.ExecAsync("UPDATE rawat_jl_dr SET stts_bayar='Belum' WHERE no_rawat=@p0 AND kd_jenis_prw=@p1 AND kd_dokter=@p2 AND tgl_perawatan=@p3 AND jam_rawat=@p4 AND stts_bayar='Suspen'",rawat,k[1],k[2],DateTime.Parse(k[3]),TimeSpan.Parse(k[4]));break;
            case "pr": changed=await db.ExecAsync("UPDATE rawat_jl_pr SET stts_bayar='Belum' WHERE no_rawat=@p0 AND kd_jenis_prw=@p1 AND nip=@p2 AND tgl_perawatan=@p3 AND jam_rawat=@p4 AND stts_bayar='Suspen'",rawat,k[1],k[2],DateTime.Parse(k[3]),TimeSpan.Parse(k[4]));break;
            case "drpr": changed=await db.ExecAsync("UPDATE rawat_jl_drpr SET stts_bayar='Belum' WHERE no_rawat=@p0 AND kd_jenis_prw=@p1 AND kd_dokter=@p2 AND nip=@p3 AND tgl_perawatan=@p4 AND jam_rawat=@p5 AND stts_bayar='Suspen'",rawat,k[1],k[2],k[3],DateTime.Parse(k[4]),TimeSpan.Parse(k[5]));break;
            case "reg": changed=await db.ExecAsync("DELETE FROM permintaan_registrasi WHERE no_rawat=@p0",rawat);break;
            case "rad": changed=await db.ExecAsync("UPDATE permintaan_pemeriksaan_radiologi SET stts_bayar='Belum' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND stts_bayar='Sudah'",k[1],k[2]);break;
            case "labpk": changed=await db.ExecAsync("UPDATE permintaan_pemeriksaan_lab SET stts_bayar='Belum' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND stts_bayar='Sudah'",k[1],k[2]);break;
            case "labpa": changed=await db.ExecAsync("UPDATE permintaan_pemeriksaan_labpa SET stts_bayar='Belum' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND stts_bayar='Sudah'",k[1],k[2]);break;
            case "labmb": changed=await db.ExecAsync("UPDATE permintaan_pemeriksaan_labmb SET stts_bayar='Belum' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND stts_bayar='Sudah'",k[1],k[2]);break;
            case "labdetailpk": changed=await db.ExecAsync("UPDATE permintaan_detail_permintaan_lab SET stts_bayar='Belum' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND id_template=@p2 AND stts_bayar='Sudah'",k[1],k[2],int.Parse(k[3]));break;
            case "labdetailmb": changed=await db.ExecAsync("UPDATE permintaan_detail_permintaan_labmb SET stts_bayar='Belum' WHERE noorder=@p0 AND kd_jenis_prw=@p1 AND id_template=@p2 AND stts_bayar='Sudah'",k[1],k[2],int.Parse(k[3]));break;
            case "obat": changed=await db.ExecAsync("DELETE FROM permintaan_obat WHERE tanggal=@p0 AND jam=@p1 AND no_rawat=@p2 AND kode_brng=@p3",DateTime.Parse(k[1]),TimeSpan.Parse(k[2]),rawat,k[3]);break;
            default: throw new InvalidOperationException("Jenis komponen tidak dapat dibatalkan.");
        }
        if(changed!=1) throw new InvalidOperationException("Status sumber sudah berubah; pembatalan dibatalkan.");
    }

    private async Task<BillingSidecar?> BacaSidecarAsync(Db db,string rawat,string key)
    {
        var row=await db.FirstAsync("""
            SELECT id,no_nota,source_key,source_kind,billing_status,billing_noindex,tanggal_byr,nama_bayar,jumlah,nama_layanan,jurnal_json
            FROM grm_billing_parsial WHERE no_rawat=@p0 AND source_key=@p1 AND status='Aktif' ORDER BY id DESC LIMIT 1 FOR UPDATE
            """,rawat,key);
        return row is null?null:new(Convert.ToInt64(row["id"]),row.S("no_nota"),row.S("source_kind"),row.S("billing_status"),
            Convert.ToInt32(row["billing_noindex"]),Convert.ToDateTime(row["tanggal_byr"]),row.S("nama_bayar"),
            Convert.ToDecimal(row["jumlah"]),row.S("nama_layanan"),row.S("jurnal_json"));
    }

    private static async Task<string> BuatNomorNotaAsync(Db db,DateTime now)
    {
        var prefix=now.ToString("yyyy/MM/dd")+"/PS";
        return await db.AutoNomorAsync("SELECT COALESCE(MAX(CAST(RIGHT(no_nota,4) AS SIGNED)),0) FROM nota_jalan WHERE no_nota LIKE CONCAT(@p0,'%') FOR UPDATE",prefix,4,prefix);
    }

    private async Task SimpanSadewaAsync(Db db,Row visit,string rawat,decimal amount,DateTime now)
    {
        var nama=await db.StrAsync("SELECT COALESCE(nm_pasien,'') FROM pasien WHERE no_rkm_medis=@p0",visit.S("no_rkm_medis"));
        var ada=await db.CountAsync("SELECT COUNT(*) FROM tagihan_sadewa WHERE no_nota=@p0",rawat);
        if(ada==0)
            await db.ExecAsync("""
                INSERT INTO tagihan_sadewa(no_nota,no_rkm_medis,nama_pasien,alamat,tgl_bayar,jenis_bayar,jumlah_tagihan,jumlah_bayar,status,petugas)
                VALUES (@p0,@p1,@p2,@p3,@p4,'Pelunasan',@p5,@p5,'Sudah',@p6)
                """,rawat,visit.S("no_rkm_medis"),nama,visit.S("almt_pj"),now,amount,user.KodeLegacy);
        else
            await db.ExecAsync("""
                UPDATE tagihan_sadewa SET jumlah_tagihan=jumlah_tagihan+@p1,jumlah_bayar=jumlah_bayar+@p1,tgl_bayar=@p2,petugas=@p3,status='Sudah'
                WHERE no_nota=@p0
                """,rawat,amount,now,user.KodeLegacy);
    }

    private static async Task PastikanNotaParsialBisaDilanjutkanAsync(Db db, string noRawat, string nota)
    {
        if (!NomorParsial(nota))
            throw new InvalidOperationException("Kunjungan sudah memiliki nota pelunasan.");
        var bayar = await db.QueryAsync("""
            SELECT besar_bayar,besarppn FROM detail_nota_jalan WHERE no_rawat=@p0 FOR UPDATE
            """, noRawat);
        var ringkasan = await db.FirstAsync("""
            SELECT jumlah_tagihan,jumlah_bayar FROM tagihan_sadewa
            WHERE no_nota=@p0 AND status='Sudah' AND jenis_bayar='Pelunasan' FOR UPDATE
            """, noRawat);
        var total = bayar.Sum(row => Convert.ToDecimal(row["besar_bayar"] ?? 0));
        if (total <= 0 || bayar.Any(row => row.D("besarppn") != 0) || ringkasan is null ||
            Convert.ToDecimal(ringkasan["jumlah_tagihan"]) != total ||
            Convert.ToDecimal(ringkasan["jumlah_bayar"]) != total ||
            await db.FirstAsync("SELECT no_rawat FROM billing WHERE no_rawat=@p0 LIMIT 1 FOR UPDATE", noRawat) is null)
            throw new InvalidOperationException("Rincian nota parsial tidak cocok atau memiliki PPN. Lanjutkan di Khanza.");
    }

    private async Task PastikanMigrasiAsync(Db db)
    {
        if (await db.CountAsync("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name='grm_billing_parsial'") == 0)
            throw new InvalidOperationException("Belum dipasang docs/migrations/20261130_billing_parsial.sql. Pasang migrasi sebelum memakai billing parsial.");
    }

    private void PastikanIzin()
    {
        if (!BolehAksesBilling(user))
            throw new InvalidOperationException("Akun tidak memiliki hak billing rawat jalan.");
    }

    private static bool BolehAksesBilling(AuthenticatedUser akun) =>
        akun.HasPermission(Izin) || akun.HasPermission("kasir_ralan");

    private void PastikanPembayaranDiizinkan()
    {
        PastikanIzin();
        if (!user.HasPermission("billing_parsial"))
            throw new UnauthorizedAccessException("Akun tidak memiliki hak billing parsial.");
        if (!settings.AktifkanBillingParsial)
            throw new InvalidOperationException("Billing parsial belum diaktifkan pada profil koneksi.");
    }

    private static bool NomorParsial(string nomor) => nomor.Length >= 7 && nomor.AsSpan(nomor.Length-7,3).SequenceEqual("/PS") && nomor.AsSpan(nomor.Length-4).IndexOfAnyExceptInRange('0','9')<0;
}

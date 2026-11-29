using MySqlConnector;
using SimrsGramedika.Config;

namespace SimrsGramedika.Data.Kepegawaian;

public sealed record PetugasData(
    string Nip, string Nama, string JenisKelamin, string TempatLahir, DateTime TanggalLahir,
    string GolonganDarah, string Agama, string StatusNikah, string Alamat, string KodeJabatan,
    string Jabatan, string Telepon, string Email, string Status);

/// <summary>CRUD Petugas following legacy kepegawaian/DlgPetugas: a petugas is also a pegawai row.</summary>
public sealed class PetugasRepository(DatabaseSettings settings)
{
    private async Task<MySqlConnection> OpenAsync(CancellationToken ct)
    {
        var conn = new MySqlConnection(settings.ToConnectionString());
        await conn.OpenAsync(ct);
        return conn;
    }

    private static MySqlCommand Cmd(MySqlConnection conn, MySqlTransaction? tx, string sql,
        params (string Name, object? Value)[] args)
    {
        var cmd = new MySqlCommand(sql, conn, tx);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    public async Task<IReadOnlyList<(string Kode, string Nama)>> JabatanAsync(CancellationToken ct = default)
    {
        await using var conn = await OpenAsync(ct);
        await using var cmd = Cmd(conn, null, "SELECT kd_jbtn,nm_jbtn FROM jabatan ORDER BY nm_jbtn");
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<(string, string)>();
        while (await reader.ReadAsync(ct))
            rows.Add((reader.GetString(0), reader.IsDBNull(1) ? "" : reader.GetString(1)));
        return rows;
    }

    public async Task<IReadOnlyList<PetugasData>> ListAsync(string? cari, CancellationToken ct = default)
    {
        await using var conn = await OpenAsync(ct);
        await using var cmd = Cmd(conn, null, """
            SELECT t.nip,t.nama,t.jk,t.tmp_lahir,t.tgl_lahir,t.gol_darah,t.agama,t.stts_nikah,t.alamat,
                   t.kd_jbtn,COALESCE(j.nm_jbtn,''),t.no_telp,t.email,COALESCE(t.status,'1')
            FROM petugas t LEFT JOIN jabatan j ON j.kd_jbtn=t.kd_jbtn
            WHERE t.status='1' AND (@c='' OR CONCAT_WS(' ',t.nip,t.nama,t.tmp_lahir,t.tgl_lahir,t.gol_darah,
                  t.agama,t.alamat,j.nm_jbtn,t.no_telp,t.email) LIKE CONCAT('%',@c,'%'))
            ORDER BY t.nip
            """, ("@c", cari?.Trim() ?? ""));
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<PetugasData>();
        while (await reader.ReadAsync(ct))
            rows.Add(new PetugasData(reader.GetString(0), S(reader, 1), S(reader, 2) == "L" ? "LAKI-LAKI" : "PEREMPUAN", S(reader, 3),
                reader.IsDBNull(4) ? DateTime.Today : reader.GetDateTime(4), S(reader, 5), S(reader, 6),
                S(reader, 7), S(reader, 8), S(reader, 9), S(reader, 10), S(reader, 11), S(reader, 12), S(reader, 13)));
        return rows;
    }

    private static string S(MySqlDataReader r, int i) => r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i)) ?? "";

    public async Task SaveAsync(PetugasData p, string? originalNip = null, CancellationToken ct = default)
    {
        Validasi(p);
        await using var conn = await OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        try
        {
            if (originalNip is null)
            {
                // Khanza seeds these neutral lookup rows before creating pegawai so its FKs are valid.
                await Exec(conn, tx, "INSERT IGNORE INTO jnj_jabatan(kode,nama,tnj,indek) VALUES ('-','-',0,0)", ct);
                await Exec(conn, tx, "INSERT IGNORE INTO departemen(dep_id,nama) VALUES ('-','-')", ct);
                await Exec(conn, tx, "INSERT IGNORE INTO bidang(nama) VALUES ('-')", ct);
                await Exec(conn, tx, "INSERT IGNORE INTO bank(namabank) VALUES ('T')", ct);
                await Exec(conn, tx, "INSERT IGNORE INTO stts_wp(stts,ktg) VALUES ('-','-')", ct);
                await Exec(conn, tx, "INSERT IGNORE INTO stts_kerja(stts,ktg,indek,hakcuti) VALUES ('-','-',0,0)", ct);
                await Exec(conn, tx, "INSERT IGNORE INTO kelompok_jabatan(kode_kelompok,nama_kelompok,indek) VALUES ('-','-',0)", ct);
                await Exec(conn, tx, "INSERT IGNORE INTO resiko_kerja(kode_resiko,nama_resiko,indek) VALUES ('-','-',0)", ct);
                await Exec(conn, tx, "INSERT IGNORE INTO emergency_index(kode_emergency,nama_emergency,indek) VALUES ('-','-',0)", ct);
                await Exec(conn, tx, "INSERT IGNORE INTO pendidikan(tingkat,indek,gapok1,kenaikan,maksimal) VALUES ('-',0,0,0,0)", ct);

                await Exec(conn, tx, """
                    INSERT IGNORE INTO pegawai
                      (nik,nama,jk,jbtn,jnj_jabatan,kode_kelompok,kode_resiko,kode_emergency,departemen,bidang,stts_wp,stts_kerja,
                       npwp,pendidikan,gapok,tmp_lahir,tgl_lahir,alamat,kota,mulai_kerja,ms_kerja,indexins,bpd,rekening,stts_aktif,
                       wajibmasuk,pengurang,indek,mulai_kontrak,cuti_diambil,dankes,photo,no_ktp)
                    VALUES
                      (@nip,@nama,@jk,'-','-','-','-','-','-','-','-','-','-','-',0,@tmp,@tgl,@alamat,'-','1900-01-01','<1','-','T','-','AKTIF',0,0,0,'1900-01-01',0,0,'pages/pegawai/photo/','-')
                    """, ct, ("@nip", p.Nip), ("@nama", p.Nama), ("@jk", p.JenisKelamin == "LAKI-LAKI" ? "Pria" : "Wanita"), ("@tmp", p.TempatLahir),
                    ("@tgl", p.TanggalLahir.Date), ("@alamat", p.Alamat));
                await Exec(conn, tx, """
                    INSERT INTO petugas(nip,nama,jk,tmp_lahir,tgl_lahir,gol_darah,agama,stts_nikah,alamat,kd_jbtn,no_telp,email,status)
                    VALUES(@nip,@nama,@jk,@tmp,@tgl,@darah,@agama,@nikah,@alamat,@jbtn,@telp,@email,'1')
                    """, ct, Args(p));
            }
            else
            {
                await Exec(conn, tx, """
                    UPDATE pegawai SET nik=@nip,nama=@nama,jk=@jk,tmp_lahir=@tmp,tgl_lahir=@tgl,alamat=@alamat WHERE nik=@asal
                    """, ct, ("@nip", p.Nip), ("@nama", p.Nama), ("@jk", p.JenisKelamin == "LAKI-LAKI" ? "Pria" : "Wanita"), ("@tmp", p.TempatLahir),
                    ("@tgl", p.TanggalLahir.Date), ("@alamat", p.Alamat), ("@asal", originalNip));
                await Exec(conn, tx, """
                    UPDATE petugas SET nip=@nip,nama=@nama,jk=@jk,tmp_lahir=@tmp,tgl_lahir=@tgl,gol_darah=@darah,
                      agama=@agama,stts_nikah=@nikah,alamat=@alamat,kd_jbtn=@jbtn,no_telp=@telp,email=@email
                    WHERE nip=@nip
                    """, ct, Args(p));
            }
            await tx.CommitAsync(ct);
        }
        catch { await tx.RollbackAsync(ct); throw; }
    }

    private static (string Name, object? Value)[] Args(PetugasData p) =>
    [ ("@nip", p.Nip), ("@nama", p.Nama), ("@jk", p.JenisKelamin == "LAKI-LAKI" ? "L" : "P"),
      ("@tmp", p.TempatLahir), ("@tgl", p.TanggalLahir.Date), ("@darah", p.GolonganDarah),
      ("@agama", p.Agama), ("@nikah", p.StatusNikah), ("@alamat", p.Alamat), ("@jbtn", p.KodeJabatan),
      ("@telp", p.Telepon), ("@email", p.Email) ];

    private static async Task Exec(MySqlConnection conn, MySqlTransaction tx, string sql, CancellationToken ct,
        params (string Name, object? Value)[] args)
    {
        await using var cmd = Cmd(conn, tx, sql, args);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task NonaktifkanAsync(string nip, CancellationToken ct = default)
    {
        await using var conn = await OpenAsync(ct);
        await using var cmd = Cmd(conn, null, "UPDATE petugas SET status='0' WHERE nip=@nip", ("@nip", nip));
        if (await cmd.ExecuteNonQueryAsync(ct) == 0) throw new InvalidOperationException("Petugas tidak ditemukan.");
    }

    private static void Validasi(PetugasData p)
    {
        if (string.IsNullOrWhiteSpace(p.Nip)) throw new ArgumentException("NIP wajib diisi.");
        if (p.Nip.Length > 20) throw new ArgumentException("NIP maksimal 20 karakter.");
        if (string.IsNullOrWhiteSpace(p.Nama)) throw new ArgumentException("Nama petugas wajib diisi.");
        if (p.Nama.Length > 50) throw new ArgumentException("Nama petugas maksimal 50 karakter.");
        if (string.IsNullOrWhiteSpace(p.KodeJabatan)) throw new ArgumentException("Jabatan wajib dipilih.");
        if (p.Telepon.Length > 13 || p.Telepon.Any(c => !char.IsDigit(c))) throw new ArgumentException("No. telepon hanya angka dan maksimal 13 digit.");
        if (p.Email.Length > 70) throw new ArgumentException("Email maksimal 70 karakter.");
    }
}

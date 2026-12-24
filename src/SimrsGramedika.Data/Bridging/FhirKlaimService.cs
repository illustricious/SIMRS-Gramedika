using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using SimrsGramedika.Config;
using SimrsGramedika.Data.Sql;

namespace SimrsGramedika.Data.Bridging;

/// <summary>Rekam medis FHIR ke Smart Klaim BPJS, mengikuti SmartKlaimBPJSKirimFHIR Khanza.</summary>
public sealed class FhirKlaimService(DatabaseSettings settings, HttpClient? http = null, TimeProvider? jam = null)
{
    private readonly HttpClient _http = http ?? Integrasi.Http;
    private readonly TimeProvider _jam = jam ?? TimeProvider.System;

    public static readonly string[] Resource =
    [
        "Patient", "Organization", "Practitioner", "Encounter", "MedicationRequest", "Condition", "Procedure", "Device",
        "DiagnosticReport", "Composition",
    ];

    /// <param name="status">Semua, Sudah, atau Belum.</param>
    /// <param name="jenis">Semua, Ranap, atau Ralan.</param>
    public async Task<List<Row>> DaftarAsync(DateOnly dari, DateOnly sampai, string status, string jenis, string cari)
    {
        await using var db = await Db.OpenAsync(settings);
        return await db.QueryAsync("""
            SELECT s.no_sep,s.no_rawat,s.nomr,s.nama_pasien,
                   CONCAT_WS(', ',p.alamat,kel.nm_kel,kec.nm_kec,kab.nm_kab,prop.nm_prop) AS alamat,
                   p.no_ktp,s.no_kartu,DATE_FORMAT(s.tanggal_lahir,'%Y-%m-%d') AS tanggal_lahir,s.jkel,s.notelep,
                   DATE_FORMAT(s.tglsep,'%Y-%m-%d') AS tglsep,IF(s.jnspelayanan='1','1. Ranap','2. Ralan') AS jnspelayanan,
                   IFNULL(DATE_FORMAT(k.tanggal_kirim,'%Y-%m-%d'),'') AS tanggalkirim,s.kddpjp,s.nmdpdjp,s.nmpolitujuan,
                   IFNULL(DATE_FORMAT(s.tglpulang,'%Y-%m-%d'),'') AS tglpulang,s.no_rujukan,s.diagawal,
                   IFNULL(m.kode_snomed,'') AS kode_snomed,IFNULL(m.display,'') AS display,p.stts_nikah,kab.nm_kab,kec.kd_kec,kec.nm_kec
            FROM bridging_sep s JOIN pasien p ON p.no_rkm_medis=s.nomr
            JOIN kelurahan kel ON p.kd_kel=kel.kd_kel JOIN kecamatan kec ON p.kd_kec=kec.kd_kec
            JOIN kabupaten kab ON p.kd_kab=kab.kd_kab JOIN propinsi prop ON p.kd_prop=prop.kd_prop
            LEFT JOIN bridging_smart_klaim_bpjs k ON k.no_sep=s.no_sep
            LEFT JOIN mapping_penyakit_smart_klaim_bpjs m ON s.diagawal=m.icd10
            WHERE s.tglsep>=@p0 AND s.tglsep<@p1
              AND (@p2='Semua' OR (@p2='Sudah')=(k.tanggal_kirim IS NOT NULL))
              AND (@p3='Semua' OR s.jnspelayanan=IF(@p3='Ranap','1','2'))
              AND CONCAT_WS(' ',s.no_sep,s.no_rawat,s.nomr,s.nama_pasien,s.no_kartu,p.no_ktp) LIKE @p4
            ORDER BY s.tglsep
            """, dari.ToDateTime(TimeOnly.MinValue), sampai.AddDays(1).ToDateTime(TimeOnly.MinValue), status, jenis, "%" + cari.Trim() + "%");
    }

    /// <summary>UUID tetap dari sebuah kunci, sama dengan jadikanUUID Khanza.</summary>
    public static string Uuid(string kunci) => Guid.TryParseExact(kunci, "D", out var g)
        ? g.ToString()
        : new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(kunci)).AsSpan(0, 16), bigEndian: true).ToString();

    private static JsonObject O(params (string Nama, JsonNode? Nilai)[] isi)
    {
        var o = new JsonObject();
        foreach (var (n, v) in isi) o[n] = v;
        return o;
    }

    private static JsonArray A(params JsonNode?[] isi) => new(isi);
    private static JsonObject Kode(string? system, string? kode, string? display = null)
    {
        var o = new JsonObject();
        if (system is not null) o["system"] = system;
        if (kode is not null) o["code"] = kode;
        if (display is not null) o["display"] = display;
        return o;
    }

    private static string Baris(string teks) => teks.Replace("\r\n", "<br>").Replace("\r", "<br>").Replace("\n", "<br>").Replace("\t", " ");

    public async Task<string> SusunAsync(Row r, IReadOnlySet<string> pilih)
    {
        var sep = r.S("no_sep");
        var rawat = r.S("no_rawat");
        if (r.S("display").Length == 0) throw new InvalidOperationException("Display SNOMED diagnosa masih kosong, silakan mapping lebih dulu.");
        await using var db = await Db.OpenAsync(settings);
        var rs = await db.FirstAsync("""
            SELECT nama_instansi,alamat_instansi,kabupaten,propinsi,kontak,kode_ppk,kode_ppkkemenkes
            FROM setting ORDER BY (aktifkan='Yes') DESC,nama_instansi LIMIT 1
            """) ?? throw new InvalidOperationException("Identitas rumah sakit belum diisi pada pengaturan (tabel setting).");
        string ppk = rs.S("kode_ppk"), kemkes = rs.S("kode_ppkkemenkes"), namaRs = rs.S("nama_instansi"), propinsi = rs.S("propinsi");
        var ralan = r.S("jnspelayanan").StartsWith('2');
        var awalan = $"{ppk}-{kemkes}-{r.S("jnspelayanan")[..1]}-";
        string Id(string kunci) => awalan + Uuid(kunci);
        var pasienId = Id(r.S("nomr"));
        var dokterId = Id(r.S("kddpjp"));
        var orgId = Id(ppk + namaRs);
        var encounterId = Id(sep);
        JsonObject Ref(string jenis, string id, string? display = null) =>
            display is null ? O(("reference", $"{jenis}/{id}")) : O(("reference", $"{jenis}/{id}"), ("display", display));
        var rawatDi = $"Admitted to {r.S("nmpolitujuan")} {namaRs} between {r.S("tglsep")} and {r.S("tglpulang")}";
        var entri = new JsonArray();
        void Tambah(JsonNode resource) => entri.Add(O(("resource", resource)));

        if (pilih.Contains("Patient"))
            Tambah(O(("resourceType", "Patient"), ("id", pasienId),
                ("identifier", A(
                    Identitas("usual", "MR", r.S("nomr"), namaRs), Identitas("official", "MB", r.S("no_kartu"), "BPJS KESEHATAN"),
                    Identitas("official", "NNIDN", r.S("no_ktp"), "KEMENDAGRI"))),
                ("active", true), ("name", A(O(("use", "official"), ("text", r.S("nama_pasien"))))),
                ("maritalStatus", O(("coding", A(Kode("http://terminology.hl7.org/CodeSystem/v3-MaritalStatus",
                    r.S("stts_nikah") switch { "MENIKAH" => "M", "BELUM MENIKAH" => "S", _ => "U" }))))),
                ("telecom", A(O(("system", "phone"), ("value", r.S("notelep")), ("use", "mobile")))),
                ("gender", r.S("jkel") == "L" ? "male" : "female"), ("birthDate", r.S("tanggal_lahir")), ("deceasedBoolean", false),
                ("address", A(O(("line", A(r.S("alamat"))), ("city", r.S("nm_kab")), ("district", r.S("nm_kec")), ("state", propinsi),
                    ("postalCode", r.S("kd_kec")), ("text", r.S("alamat")), ("use", "home"), ("type", "both")))),
                ("managingOrganization", Ref("Organization", orgId, namaRs))));

        if (pilih.Contains("Organization"))
            Tambah(O(("resourceType", "Organization"), ("id", orgId),
                ("identifier", A(O(("use", "official"), ("system", "urn:oid:bpjs"), ("value", ppk)),
                    O(("use", "official"), ("system", "urn:oid:kemkes"), ("value", kemkes)))),
                ("type", A(O(("coding", A(Kode("http://hl7.org/fhir/organization-type", "prov", "Healthcare Provider"))), ("text", namaRs)))),
                ("name", r.S("nmpolitujuan")), ("alias", A(r.S("nmpolitujuan"))),
                ("telecom", A(O(("system", "phone"), ("value", rs.S("kontak")), ("use", "work")))),
                ("address", A(O(("use", "work"), ("type", "physical"), ("text", rs.S("alamat_instansi")), ("line", A(rs.S("alamat_instansi"))),
                    ("city", rs.S("kabupaten")), ("state", propinsi),
                    ("postalCode", settings.KhanzaProperties.GetValueOrDefault("KODEPOSSATUSEHAT", "")), ("country", "IDN")))),
                ("contact", A(O(("purpose", O(("coding", A(Kode("http://terminology.hl7.org/CodeSystem/contactentity-type", "PATINF", "Patient Information"))))),
                    ("telecom", A(O(("system", "phone"), ("value", rs.S("kontak"))))))))));

        if (pilih.Contains("Practitioner") && await db.FirstAsync("""
                SELECT d.no_ijn_praktek,g.no_ktp,d.no_telp,d.jk,DATE_FORMAT(d.tgl_lahir,'%Y-%m-%d') AS tgl_lahir,g.alamat,g.kota,d.email
                FROM reg_periksa r JOIN dokter d ON r.kd_dokter=d.kd_dokter JOIN pegawai g ON d.kd_dokter=g.nik WHERE r.no_rawat=@p0
                """, rawat) is { } d)
            Tambah(O(("resourceType", "Practitioner"), ("id", dokterId),
                ("identifier", A(O(("use", "official"), ("system", "urn:oid:nomor_sip"), ("value", d.S("no_ijn_praktek"))),
                    O(("use", "official"), ("type", O(("coding", A(Kode("http://hl7.org/fhir/v2/0203", "NNIDN"))))), ("value", d.S("no_ktp")),
                        ("assigner", O(("display", "KEMDAGRI")))))),
                ("name", A(O(("use", "official"), ("text", r.S("nmdpdjp"))))),
                ("telecom", A(O(("system", "phone"), ("value", d.S("no_telp")), ("use", "work")),
                    O(("system", "email"), ("value", d.S("email")), ("use", "work")),
                    O(("system", "fax"), ("value", rs.S("kontak")), ("use", "work")),
                    O(("system", "home"), ("value", d.S("alamat")), ("use", "home")))),
                ("address", A(O(("use", "work"), ("type", "physical"), ("text", "-"), ("line", A(d.S("alamat"))), ("city", d.S("kota")),
                    ("district", d.S("kota")), ("state", propinsi), ("postalCode", "1234567"), ("country", "IDN")))),
                ("gender", d.S("jk") == "L" ? "male" : "female"), ("birthDate", d.S("tgl_lahir"))));

        if (pilih.Contains("Encounter"))
        {
            var internalNo = await db.StrAsync("SELECT no_rujukan FROM bridging_sep_internal WHERE no_rawat=@p0 LIMIT 1", rawat) ?? "";
            var utama = await db.StrAsync("SELECT kd_penyakit FROM diagnosa_pasien WHERE no_rawat=@p0 ORDER BY prioritas LIMIT 1", rawat) ?? "";
            static string Rujukan(string v) => v.Length == 0 ? "Tidak Ada Nomor Rujukan" : v;
            var subjek = Ref("Patient", pasienId, r.S("nama_pasien"));
            subjek["noSep"] = sep;
            Tambah(O(("resourceType", "Encounter"), ("id", encounterId),
                ("identifier", A(O(("system", "http://api.bpjs-kesehatan.go.id:8080/Vclaim-rest/SEP/"), ("value", sep)))),
                ("subject", subjek),
                ("class", Kode("http://terminology.hl7.org/CodeSystem/v3-ActCode", ralan ? "AMB" : "IMP", ralan ? "ambulatory" : "inpatient encounter")),
                ("incomingReferral", A(O(("identifier", A(
                    O(("system", "http://sys-ids.kemkes.go.id/no-rujukan-bpjs"), ("value", Rujukan(r.S("no_rujukan")))),
                    O(("system", "http://sys-ids.kemkes.go.id/no-rujukan-internal"), ("value", Rujukan(internalNo)))))))),
                ("reason", A(Alasan(r))),
                ("diagnosis", A(O(("condition", O(("reference", "Condition/" + Id(rawat + utama)),
                    ("role", O(("coding", A(Kode("http://terminology.hl7.org/CodeSystem/diagnosis-role", "DD", "Discharge diagnosis"))))),
                    ("rank", 1)))))),
                ("hospitalization", O(("dischargeDisposition", A(O(("coding", A(Kode("http://terminology.hl7.org/CodeSystem/discharge-disposition", "home", "Home")))))))),
                ("period", O(("start", r.S("tglsep")), ("end", r.S("tglpulang")))), ("status", "finished"),
                ("text", O(("div", rawatDi), ("status", "generated")))));
        }

        if (pilih.Contains("Condition"))
            foreach (var x in await db.QueryAsync("""
                    SELECT d.kd_penyakit,p.nm_penyakit FROM diagnosa_pasien d JOIN penyakit p ON d.kd_penyakit=p.kd_penyakit
                    WHERE d.no_rawat=@p0 ORDER BY d.prioritas
                    """, rawat))
                Tambah(O(("resourceType", "Condition"), ("id", Id(rawat + x.S("kd_penyakit"))), ("clinicalStatus", "active"),
                    ("verificationStatus", "confirmed"),
                    ("category", A(O(("coding", A(Kode("http://hl7.org/fhir/condition-category", "encounter-diagnosis", "Encounter Diagnosis")))))),
                    ("code", O(("coding", A(Kode("http://hl7.org/fhir/sid/icd-10", x.S("kd_penyakit"), x.S("nm_penyakit")))), ("text", x.S("nm_penyakit")))),
                    ("subject", Ref("Patient", pasienId)), ("onsetDateTime", r.S("tglsep"))));

        var perjalanan = "";
        var resume = pilih.Contains("Composition") || pilih.Contains("Procedure") ? await db.FirstAsync(ralan
            ? """
              SELECT x.keluhan_utama,x.jalannya_penyakit,x.pemeriksaan_penunjang,x.hasil_laborat,x.kondisi_pulang,x.obat_pulang,
                     CONCAT(DATE_FORMAT(r.tgl_registrasi,'%Y-%m-%d'),' ',r.jam_reg) AS waktu
              FROM resume_pasien x JOIN reg_periksa r ON x.no_rawat=r.no_rawat WHERE x.no_rawat=@p0
              """
            : """
              SELECT x.*,CONCAT(DATE_FORMAT(r.tgl_registrasi,'%Y-%m-%d'),' ',r.jam_reg) AS waktu
              FROM resume_pasien_ranap x JOIN reg_periksa r ON x.no_rawat=r.no_rawat WHERE x.no_rawat=@p0
              """, rawat) : null;
        if (resume is not null) perjalanan = Baris(resume.S("jalannya_penyakit"));

        if (pilih.Contains("Composition") && resume is not null)
        {
            var bagian = new JsonObject();
            void Bagian(string judul, string loinc, string display, string isi, bool mode = false)
            {
                var o = O(("title", judul), ("code", O(("coding", A(Kode("http://loinc.org", loinc, display))))),
                    ("text", O(("status", "additional"), ("div", isi))));
                if (mode) o["mode"] = "working";
                o["entry"] = A(O(("reference", "Encounter/" + encounterId)));
                bagian[bagian.Count.ToString(CultureInfo.InvariantCulture)] = o;
            }
            string X(string k) => Baris(resume.S(k));
            if (ralan)
            {
                Bagian("Chief complaint", "10154-3", "Chief complaint Narrative", X("keluhan_utama"));
                Bagian("Clinical course", "8648-8", "Hospital course in medical records narrative", perjalanan);
                Bagian("Relevant diagnostic tests", "30954-2", "Relevant diagnostic tests/lab data",
                    $"Radiologi : {X("pemeriksaan_penunjang")}. Lab : {X("hasil_laborat")}");
                Bagian("Discharge counseling note", "74209-6", "Discharge counseling note", X("obat_pulang"), true);
                Bagian("Discharge condition", "89243-0", "Discharge condition", X("kondisi_pulang"), true);
            }
            else
            {
                Bagian("Reason for admission", "29299-5", "Reason for visit Narrative", X("alasan"));
                Bagian("Admission diagnosis", "42347-5", "Admission diagnosis Narrative", X("diagnosa_awal"));
                Bagian("Chief complaint", "10154-3", "Chief complaint Narrative", X("keluhan_utama"));
                Bagian("Physical findings", "29545-1", "Physical findings", X("pemeriksaan_fisik"));
                Bagian("Clinical course", "8648-8", "Hospital course in medical records narrative", perjalanan);
                Bagian("Relevant diagnostic tests", "30954-2", "Relevant diagnostic tests/lab data",
                    $"Radiologi: {X("pemeriksaan_penunjang")}. Lab: {X("hasil_laborat")}. Pending : {X("lab_belum")}");
                Bagian("History of procedures", "47519-4", "History of Procedures", X("tindakan_dan_operasi"));
                Bagian("History of medication use", "10160-0", "History of medication use", X("obat_di_rs"));
                Bagian("Medications on Discharge", "75311-1", "Hospital discharge medications Narrative", X("obat_pulang"), true);
                Bagian("Known allergies", "48765-2", "Allergies and adverse reactions", X("alergi"));
                Bagian("Diet", "42344-2", "Discharge diet", X("diet"), true);
                Bagian("Educations & Instructions", "69730-0", "Instructions at discharge", X("edukasi"), true);
                Bagian("Discharge condition", "89243-0", "Discharge condition", $"{X("keadaan")} - {X("ket_keadaan")}", true);
                Bagian("Plan of care", "18776-5", "Plan of care",
                    $"Cara Keluar : {X("cara_keluar")} - {X("ket_keluar")}. Dilanjutkan : {X("dilanjutkan")} - {X("ket_dilanjutkan")}. Kontrol : {X("kontrol")}", true);
            }
            Tambah(O(("resourceType", "Composition"), ("id", Id(sep + rawat)), ("status", "final"),
                ("type", O(("coding", A(Kode("http://loinc.org", "81218-0"))), ("text", "Discharge Summary"))),
                ("subject", Ref("Patient", pasienId, r.S("nama_pasien"))), ("encounter", Ref("Encounter", encounterId)),
                ("date", resume.S("waktu")), ("author", A(Ref("Practitioner", dokterId, r.S("nmdpdjp")))),
                ("title", "Discharge Summary"), ("confidentiality", "N"), ("section", bagian)));
        }

        if (pilih.Contains("Procedure"))
        {
            var daftar = new JsonArray();
            foreach (var x in await db.QueryAsync("""
                    SELECT t.kode,i.deskripsi_panjang,m.kode_snomed,m.display,m.system FROM prosedur_pasien t
                    JOIN icd9 i ON t.kode=i.kode JOIN mapping_prosedur_smart_klaim_bpjs m ON t.kode=m.icd9
                    WHERE t.no_rawat=@p0 ORDER BY t.prioritas
                    """, rawat))
                daftar.Add(O(("resourceType", "Procedure"), ("id", Id(rawat + x.S("kode"))),
                    ("text", O(("status", "generated"), ("div", "Generated Narrative with Details"))), ("status", "completed"),
                    ("code", O(("coding", A(Kode(x.S("system"), x.S("kode_snomed"), x.S("display")))))),
                    ("subject", Ref("Patient", pasienId, r.S("nama_pasien"))), ("context", Ref("Encounter", encounterId, rawatDi)),
                    ("performedPeriod", O(("start", r.S("tglsep")), ("end", r.S("tglpulang")))),
                    ("performer", A(O(("role", O(("coding", A(Kode("http://snomed.info/sct", "309343006", "Physician"))))),
                        ("actor", Ref("Practitioner", dokterId, r.S("nmdpdjp")))))),
                    ("reasonCode", A(O(("text", perjalanan)))),
                    ("note", A(O(("text", $"Prognosa : {(perjalanan.Length == 0 ? "Sesuai prognosa di resume" : perjalanan)}. Prosedur/Tindakan : {x.S("deskripsi_panjang")}"))))));
            // Khanza mengirim semua prosedur dalam satu entry berisi daftar.
            if (daftar.Count > 0) Tambah(daftar);
        }

        if (pilih.Contains("Device"))
            foreach (var x in await db.QueryAsync("""
                    SELECT b.kode_brng,b.nama_brng,DATE_FORMAT(t.tgl_kadaluarsa,'%Y-%m-%d') AS kadaluarsa,DATE_FORMAT(t.tgl_beli,'%Y-%m-%d') AS beli,
                           o.no_batch,f.nama_industri,f.no_telp
                    FROM detail_pemberian_obat o JOIN databarang b ON o.kode_brng=b.kode_brng
                    JOIN industrifarmasi f ON b.kode_industri=f.kode_industri JOIN jenis j ON j.kdjns=b.kdjns
                    JOIN data_batch t ON t.kode_brng=o.kode_brng AND o.no_batch=t.no_batch
                    WHERE o.no_rawat=@p0 AND (j.nama LIKE '%alkes%' OR j.nama LIKE '%alat kesehatan%')
                    """, rawat))
            {
                var id = Id(x.S("kode_brng") + x.S("no_batch"));
                var narasi = $"<div xmlns=\"http://www.w3.org/1999/xhtml\">id: {id}<br/>identifier: {x.S("kode_brng")}<br/>type: {x.S("nama_brng")} " +
                             $"(Details : {{http://acme.com/devices code = {x.S("kode_brng")}, given as {x.S("nama_brng")}}})<br/>lotNumber: {x.S("no_batch")}" +
                             $"<br/>manufacturer: {x.S("nama_industri")}<br/>model: <br/>patient: Patient/{pasienId}<br/>contact: {x.S("no_telp")}</div>";
                Tambah(O(("resourceType", "Device"), ("id", id), ("text", O(("status", "generated"), ("div", narasi))),
                    ("identifier", A(O(("system", "http://sys-ids.kemkes.go.id/device/" + kemkes), ("value", x.S("kode_brng"))))),
                    ("status", "active"),
                    ("type", O(("coding", A(Kode("http://acme.com/devices", x.S("kode_brng"), x.S("nama_brng")))), ("text", x.S("nama_brng")))),
                    ("lotNumber", x.S("no_batch")), ("manufacturer", x.S("nama_industri")), ("manufactureDate", x.S("beli")),
                    ("expirationDate", x.S("kadaluarsa")), ("model", ""), ("patient", Ref("Patient", pasienId)),
                    ("contact", A(O(("system", "phone"), ("value", x.S("no_telp")), ("use", "work"))))));
            }

        if (pilih.Contains("MedicationRequest"))
            foreach (var x in await db.QueryAsync("""
                    SELECT m.obat_code,m.obat_system,d.kode_brng,m.obat_display,m.route_code,m.route_system,m.route_display,
                           m.denominator_code,m.denominator_system,CONCAT(DATE_FORMAT(o.tgl_peresepan,'%Y-%m-%d'),' ',o.jam_peresepan) AS waktu,
                           d.aturan_pakai,d.no_resep
                    FROM resep_obat o JOIN resep_dokter d ON d.no_resep=o.no_resep
                    JOIN satu_sehat_mapping_obat m ON m.kode_brng=d.kode_brng JOIN satu_sehat_medication s ON s.kode_brng=m.kode_brng
                    WHERE o.no_rawat=@p0
                    """, rawat))
            {
                var aturan = x.S("aturan_pakai").ToLowerInvariant().Split('x');
                string Signa(int i) => i < aturan.Length && new string(aturan[i].Where(c => char.IsAsciiDigit(c) || c == '.').ToArray()) is { Length: > 0 } v ? v : "1";
                Tambah(O(("resourceType", "MedicationRequest"), ("text", O(("div", x.S("obat_display")))),
                    ("identifier", O(("system", "id_resep_pulang"), ("value", Id(x.S("no_resep") + x.S("kode_brng"))))),
                    ("subject", O(("display", r.S("nama_pasien")), ("reference", "Patient/" + pasienId))), ("intent", "final"),
                    ("medicationCodeableConcept", O(("coding", A(Kode(x.S("obat_system"), x.S("obat_code")))), ("text", x.S("obat_display")))),
                    ("dosageInstruction", A(O(
                        ("doseQuantity", O(("code", x.S("denominator_code")), ("system", x.S("denominator_system")),
                            ("unit", x.S("denominator_code")), ("value", Signa(1)))),
                        ("route", O(("coding", A(Kode(x.S("route_system"), x.S("route_code"), x.S("route_display")))))),
                        ("timing", O(("repeat", O(("frequency", Signa(0)), ("period", 1), ("periodUnit", "d"))))),
                        ("additionalInstruction", A(O(("text", x.S("aturan_pakai")))))))),
                    ("reasonCode", A(Alasan(r))),
                    ("requester", O(("agent", Ref("Practitioner", dokterId, r.S("nmdpdjp"))), ("onBehalfOf", Ref("Organization", orgId)))),
                    ("meta", O(("lastUpdated", x.S("waktu"))))));
            }

        if (pilih.Contains("DiagnosticReport"))
        {
            JsonObject Laporan(Row x, string kunci, string kategori, string nama, string teks, string kesimpulan, string periksa)
            {
                var subjek = Ref("Patient", pasienId, r.S("nama_pasien"));
                subjek["noSep"] = sep;
                var dokter = Ref("Practitioner", Id(x.S("kd_dokter")), x.S("nama"));
                return O(("resourceType", "DiagnosticReport"), ("id", Id(kunci)), ("subject", subjek),
                    ("category", O(("coding", Kode("http://hl7.org/fhir/v2/0074", kategori, nama)))), ("status", "final"),
                    ("performer", A(dokter.DeepClone())),
                    ("result", A(O(("resourceType", "Observation"), ("id", x.S("id_observation")), ("status", "final"),
                        ("text", O(("status", "generated"), ("div", Baris(teks)))), ("issued", x.S("waktu")), ("effectiveDateTime", x.S("waktu")),
                        ("code", O(("coding", Kode(x.S("system"), x.S("code"), x.S("display"))), ("text", periksa))),
                        ("performer", dokter),
                        ("image", A(O(("comment", ""), ("link", O(("reference", ""), ("display", "")))))),
                        ("conclusion", kesimpulan)))));
            }

            foreach (var x in await db.QueryAsync("""
                    SELECT p.kd_dokter,g.nama,q.noorder,CONCAT(DATE_FORMAT(q.tgl_hasil,'%Y-%m-%d'),' ',q.jam_hasil) AS waktu,q.diagnosa_klinis,
                           j.nm_perawatan,m.code,m.system,m.display,t.kd_jenis_prw,o.id_observation,h.hasil
                    FROM satu_sehat_encounter e JOIN permintaan_radiologi q ON q.no_rawat=e.no_rawat
                    JOIN permintaan_pemeriksaan_radiologi t ON t.noorder=q.noorder
                    JOIN jns_perawatan_radiologi j ON j.kd_jenis_prw=t.kd_jenis_prw
                    JOIN satu_sehat_mapping_radiologi m ON m.kd_jenis_prw=j.kd_jenis_prw
                    JOIN satu_sehat_servicerequest_radiologi v ON v.noorder=t.noorder AND v.kd_jenis_prw=t.kd_jenis_prw
                    JOIN satu_sehat_specimen_radiologi s ON v.noorder=s.noorder AND v.kd_jenis_prw=s.kd_jenis_prw
                    JOIN periksa_radiologi p ON p.no_rawat=q.no_rawat AND p.tgl_periksa=q.tgl_hasil AND p.jam=q.jam_hasil AND p.dokter_perujuk=q.dokter_perujuk
                    JOIN hasil_radiologi h ON p.no_rawat=h.no_rawat AND p.tgl_periksa=h.tgl_periksa AND p.jam=h.jam
                    JOIN satu_sehat_observation_radiologi o ON s.noorder=o.noorder AND s.kd_jenis_prw=o.kd_jenis_prw
                    JOIN pegawai g ON p.kd_dokter=g.nik WHERE e.no_rawat=@p0
                    """, rawat))
                Tambah(Laporan(x, x.S("noorder") + x.S("kd_jenis_prw"), "RAD", "Radiology", x.S("hasil"), x.S("diagnosa_klinis"), x.S("nm_perawatan")));

            // Laboratorium PK dan mikrobiologi memakai tabel berpasangan dengan akhiran berbeda.
            foreach (var (mb, akhiran) in new[] { ("", ""), ("mb", "_mb") })
                foreach (var x in await db.QueryAsync($"""
                        SELECT p.kd_dokter,g.nama,q.noorder,CONCAT(DATE_FORMAT(q.tgl_hasil,'%Y-%m-%d'),' ',q.jam_hasil) AS waktu,
                               tl.Pemeriksaan,m.code,m.system,m.display,t.id_template,o.id_observation,k.kesan
                        FROM satu_sehat_encounter e JOIN permintaan_lab{mb} q ON q.no_rawat=e.no_rawat
                        JOIN permintaan_detail_permintaan_lab{mb} t ON t.noorder=q.noorder
                        JOIN template_laboratorium tl ON tl.id_template=t.id_template
                        JOIN satu_sehat_mapping_lab m ON m.id_template=tl.id_template
                        JOIN satu_sehat_servicerequest_lab{akhiran} v ON v.noorder=t.noorder AND v.id_template=t.id_template AND v.kd_jenis_prw=t.kd_jenis_prw
                        JOIN satu_sehat_specimen_lab{akhiran} s ON v.noorder=s.noorder AND v.id_template=s.id_template AND v.kd_jenis_prw=s.kd_jenis_prw
                        JOIN periksa_lab p ON p.no_rawat=q.no_rawat AND p.tgl_periksa=q.tgl_hasil AND p.jam=q.jam_hasil AND p.dokter_perujuk=q.dokter_perujuk
                        JOIN saran_kesan_lab k ON p.no_rawat=k.no_rawat AND p.tgl_periksa=k.tgl_periksa AND p.jam=k.jam
                        JOIN satu_sehat_observation_lab{akhiran} o ON s.noorder=o.noorder AND s.id_template=o.id_template AND s.kd_jenis_prw=o.kd_jenis_prw
                        JOIN pegawai g ON p.kd_dokter=g.nik WHERE e.no_rawat=@p0
                        """, rawat))
                    Tambah(Laporan(x, x.S("noorder") + x.S("id_template") + mb, "LAB", "Laboratory", x.S("kesan"),
                        Baris(x.S("kesan")).Replace("<br>", " "), x.S("Pemeriksaan")));
        }

        var bundle = O(("resourceType", "Bundle"),
            // Khanza memakai huruf pertama No. Rawat pada ID bundle, bukan jenis pelayanan.
            ("id", $"{ppk}-{kemkes}-{(rawat.Length > 0 ? rawat[..1] : "")}-{Uuid(sep)}"),
            ("meta", O(("lastUpdated", _jam.GetLocalNow().ToString("yyyy-MM-dd'T'HH:mm:ss'.000'zzz", CultureInfo.InvariantCulture)))),
            ("identifier", O(("system", "sep"), ("value", sep))), ("type", "document"), ("entry", entri));
        return bundle.ToJsonString(Rapi);
    }

    private static readonly JsonSerializerOptions Rapi = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static JsonObject Identitas(string use, string kode, string nilai, string oleh) =>
        O(("use", use), ("type", O(("coding", A(Kode("http://hl7.org/fhir/v2/0203", kode))))), ("value", nilai),
            ("assigner", O(("display", oleh))));

    private static JsonObject Alasan(Row r) =>
        O(("coding", A(O(("code", r.S("kode_snomed")), ("display", r.S("display")), ("system", "http://snomed.info/sct")))), ("text", r.S("display")));

    /// <summary>Isi dataMR: gzip, base64, lalu AES dengan kunci dari Cons ID, Secret Key, dan kode faskes.</summary>
    public static string Sandikan(string json, string consId, string secretKey, string kodeFaskes)
    {
        using var keluar = new MemoryStream();
        using (var gzip = new GZipStream(keluar, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(Encoding.UTF8.GetBytes(json));
        var kunci = SHA256.HashData(Encoding.UTF8.GetBytes(consId + secretKey + kodeFaskes));
        using var aes = Aes.Create();
        aes.Key = kunci;
        return Convert.ToBase64String(aes.EncryptCbc(Encoding.UTF8.GetBytes(Convert.ToBase64String(keluar.ToArray())), kunci.AsSpan(0, 16), PaddingMode.PKCS7));
    }

    /// <returns>Tanggal kirim yang dicatat.</returns>
    public async Task<DateOnly> KirimAsync(Row r, string json)
    {
        try { using var cek = JsonDocument.Parse(json); }
        catch (JsonException) { throw new InvalidOperationException("JSON FHIR masih kosong atau tidak sah."); }
        var k = KredensialBpjs.Baca(settings, LayananBpjs.SmartClaim);
        await using var db = await Db.OpenAsync(settings);
        var ppk = await db.StrAsync("SELECT kode_ppk FROM setting ORDER BY (aktifkan='Yes') DESC,nama_instansi LIMIT 1") ?? "";
        if (ppk.Length == 0) throw new InvalidOperationException("Kode PPK BPJS belum diisi di Setting Instansi.");
        var tglSep = DateOnly.ParseExact(r.S("tglsep"), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var isi = O(("request", O(("noSep", r.S("no_sep")), ("jnsPelayanan", r.S("jnspelayanan")[..1]),
            // Khanza membuang semua angka 0 dari bulan sehingga Oktober terkirim sebagai 1.
            ("bulan", tglSep.Month.ToString(CultureInfo.InvariantCulture)), ("tahun", tglSep.Year.ToString(CultureInfo.InvariantCulture)),
            ("dataMR", Sandikan(json, k.ConsId, k.SecretKey, ppk)))));

        var waktu = _jam.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        using var minta = new HttpRequestMessage(HttpMethod.Post, k.Alamat.AbsoluteUri.TrimEnd('/') + "/eclaim/rekammedis/insert");
        minta.Headers.TryAddWithoutValidation("X-Cons-ID", k.ConsId);
        minta.Headers.TryAddWithoutValidation("X-Timestamp", waktu);
        minta.Headers.TryAddWithoutValidation("X-Signature", BpjsClient.TandaTangan(k.ConsId, k.SecretKey, waktu));
        minta.Headers.TryAddWithoutValidation("user_key", k.UserKey);
        minta.Content = new StringContent(isi.ToJsonString(), Encoding.UTF8, "text/plain");
        using var akar = await Integrasi.KirimAsync(_http, minta, "BPJS", CancellationToken.None);
        var meta = akar.RootElement.Isi("metaData");
        var kode = meta.Isi("code").Teks();
        if (kode != "200")
            throw new BpjsException(kode, meta.Isi("message").Teks() is { Length: > 0 } p ? p : $"BPJS menolak rekam medis (kode {kode}).");
        var hari = DateOnly.FromDateTime(_jam.GetLocalNow().DateTime);
        try
        {
            await db.ExecAsync("INSERT INTO bridging_smart_klaim_bpjs (no_sep,tanggal_kirim) VALUES (@p0,@p1) ON DUPLICATE KEY UPDATE tanggal_kirim=@p1",
                r.S("no_sep"), hari.ToDateTime(TimeOnly.MinValue));
        }
        catch (Exception)
        {
            throw new HasilTidakPastiException("Rekam medis sudah diterima BPJS tetapi tanggal kirimnya gagal dicatat.");
        }
        return hari;
    }
}

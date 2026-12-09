// Triase otomatis item non-tile: node tools/audit-otomatis.mjs
//
// Membaca fitur.tsv, peta-fungsi.tsv dan peta-tile.tsv. TIDAK mengubah status.json atau fitur.tsv: hasilnya indikasi
// statis untuk menentukan apa yang perlu diperiksa manual, bukan bukti bahwa sebuah fungsi setara.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dir = fileURLToPath(new URL('../docs/tracker/', import.meta.url));
const tsv = nama => {
  const [kepala, ...baris] = fs.readFileSync(path.join(dir, nama), 'utf8').replaceAll('\r', '').split('\n').filter(Boolean)
    .map(b => b.split('\t'));
  return baris.map(b => Object.fromEntries(kepala.map((k, i) => [k, b[i] ?? ''])));
};

const peta = new Map(tsv('peta-fungsi.tsv').map(r => [r.Sumber, r]));
// Jendela yang dibuka tile dengan mesin layar generik.
const mesin = new Map();
for (const t of tsv('peta-tile.tsv')) {
  const jenis = { master: 'master', formulir: 'formulir', 'baca saja': 'laporan' }[t['Layar Gramedika']];
  if (!jenis || !t['Jendela Java']) continue;
  if (!mesin.has(t['Jendela Java'])) mesin.set(t['Jendela Java'], new Set());
  mesin.get(t['Jendela Java']).add(jenis);
}

const INTI = new Set(['DlgReg', 'DlgIGD', 'DlgRawatJalan', 'DlgRawatInap', 'DlgKamarInap', 'DlgKasirRalan', 'DlgBilingRalan',
  'DlgBilingRanap', 'DlgPeriksaLaboratorium', 'DlgPeriksaRadiologi', 'DlgDaftarPermintaanResep', 'DlgPasien']);

const MANUAL = 'sudah dinilai manual';
const GENERIK = 'tercakup mesin layar';
const ADA = 'indikasi ada (tabel ditulis)';
const SEBAGIAN = 'indikasi sebagian';
const KURANG = 'indikasi kurang';
const INTI_CEK = 'cek manual: alur inti';
const LAIN_CEK = 'cek manual: lainnya';
const RENDAH = 'prioritas rendah';
const urutan = [MANUAL, GENERIK, ADA, SEBAGIAN, KURANG, INTI_CEK, LAIN_CEK, RENDAH];

function nilai(r) {
  if (r.Status !== 'belum diaudit') return [MANUAL, r.Status];
  const [, file, ...ids] = r.ID.split('|');
  const kontrol = ids.at(-1);
  const kelas = path.posix.basename(file, '.java');
  const j = peta.get(file);
  const m = mesin.get(kelas) ?? new Set();
  const cek = INTI.has(kelas) ? INTI_CEK : LAIN_CEK;

  if (/(Asc|Desc)$/.test(kontrol) || /^(Plot|Batang|Pie)$/.test(r.Jalur)) {
    return /(Asc|Desc)$/.test(kontrol) && m.size ? [GENERIK, 'urut lewat judul kolom'] : [RENDAH, 'urutan atau grafik'];
  }

  // Simpan/ubah/hapus: cocokkan aksi dengan pasangan tabel-aksi jendela itu.
  const aksi = r.Jenis === 'aksi' && (/^BtnSimpan\d*$/i.test(kontrol) ? 'tambah' : /^BtnEdit\d*$/i.test(kontrol) ? 'ubah'
    : /^BtnHapus\d*$/i.test(kontrol) ? 'hapus' : null);
  if (aksi && j) {
    const pasangan = kolom => j[kolom].split(' ').filter(k => k.endsWith('|' + aksi));
    const ada = pasangan('Tulis ada'), belum = pasangan('Tulis belum');
    if (ada.length || belum.length) {
      return [!belum.length ? ADA : ada.length ? SEBAGIAN : KURANG, `${aksi}: ${ada.length}/${ada.length + belum.length} tabel`];
    }
  }

  // Tombol umum hanya dihitung bila mesin layarnya memang menyediakannya.
  if (r.Jenis === 'aksi' && m.size) {
    if (/^BtnKeluar\d*$/i.test(kontrol)) return [GENERIK, 'tutup tab'];
    if (/^(BtnCari|BtnAll)\d*$/i.test(kontrol) && (m.has('master') || m.has('laporan'))) return [GENERIK, 'cari'];
    if (/^BtnBatal\d*$/i.test(kontrol) && (m.has('master') || m.has('formulir'))) return [GENERIK, 'baru/kosongkan'];
  }

  if (r.Jenis === 'jendela' && j) {
    if (j.Status === 'bridging') return [RENDAH, 'bridging'];
    if (j.Status === 'belum ada') return [KURANG, 'tabelnya tidak disentuh'];
    if (j.Status === 'hanya baca') return [KURANG, 'tabel hanya dibaca'];
    if (j.Status === 'tulis sebagian') return [SEBAGIAN, 'tulis sebagian'];
    if (j.Status === 'tulis ada') return [ADA, 'tulis ada'];
  }
  return [cek, ''];
}

const hasil = tsv('fitur.tsv').filter(r => r.Jenis !== 'tile').map(r => {
  const [kelompok, alasan] = nilai(r);
  return { ...r, kelompok, alasan, inti: INTI.has(path.posix.basename(r.ID.split('|')[1], '.java')) };
});

fs.writeFileSync(path.join(dir, 'audit-otomatis.tsv'), ['ID\tKelompok\tAlasan',
  ...hasil.map(h => [h.ID, h.kelompok, h.alasan].join('\t'))].join('\n') + '\n');

const angka = n => n.toLocaleString('id-ID');
const persen = n => (n / hasil.length * 100).toFixed(1).replace('.', ',') + '%';
const jumlah = (list, k) => list.filter(h => h.kelompok === k).length;
const jendelaInti = [...INTI].map(n => {
  const isi = hasil.filter(h => path.posix.basename(h.ID.split('|')[1], '.java') === n);
  return [n, isi.length, jumlah(isi, MANUAL), jumlah(isi, INTI_CEK)];
}).sort((a, b) => b[3] - a[3]);

const md = `# Triase otomatis item non-tile

Dihasilkan \`node tools/audit-otomatis.mjs\`. Jangan diubah tangan. Rincian per item: [audit-otomatis.tsv](audit-otomatis.tsv).
Cara membaca: [RANCANGAN_AUDIT.md](RANCANGAN_AUDIT.md).

**Ini indikasi statis, bukan hasil audit.** Status resmi tetap di \`status.json\`.

| Kelompok | Item | Persen |
|---|---:|---:|
${urutan.map(k => `| ${k} | ${angka(jumlah(hasil, k))} | ${persen(jumlah(hasil, k))} |`).join('\n')}
| **Total** | **${angka(hasil.length)}** | **100%** |

## Antrean cek manual alur inti

| Jendela | Item | Sudah dinilai | Perlu dicek |
|---|---:|---:|---:|
${jendelaInti.map(b => `| ${b[0]} | ${b.slice(1).map(angka).join(' | ')} |`).join('\n')}
`;
fs.writeFileSync(path.join(dir, 'AUDIT_OTOMATIS.md'), md);
console.log(md);

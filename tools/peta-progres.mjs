// Peta progres bergaya treemap: satu kotak kecil = satu tile menu Khanza. Dipanggil oleh tracker.mjs.
export const NAMA_MENU = {
  A:'Registrasi, Tagihan Ranap & Ralan, Pelayanan & Billing Pasien',
  B:'Tindakan & Obat & BHP Via Barcode, Lab Kesehatan Lingkungan',
  C:'Presensi, Manajemen & Penggajian Pegawai Rumah Sakit',
  D:'Transaksi Inventory Obat, BHP Medis, Alat Kesehatan Pasien',
  E:'Transaksi Inventory Barang Non Medis, Penunjang ( Lab & RO )',
  F:'Transaksi Inventory Barang Dapur Kering & Basah',
  G:'Aset, Inventaris Barang & Instalasi Kesehatan Lingkungan',
  H:'Menejemen Parkir Kendaraan Pasien & Karyawan',
  I:'Olah Data Tagihan Rawat Inap & Rawat Jalan',
  J:'Olah Data Penyakit, Laporan DKK, Laporal RL & Laporan Internal',
  K:'Tarif Pelayanan, Menejemen Keuangan & Akuntansi',
  L:'Bridging VClaim, Aplicare, PCare, INACBG, Kemenkes & Pihak Ke 3',
  M:'Olah Data Rekam Medis Pasien',
  N:'Unit Pelayanan Tranfusi Darah',
  O:'Analisa, Dashboard & Info Grafik',
  P:'Manajemen Surat Masuk & Keluar, Pengumuman E-Pasien',
  Q:'Manajemen Perpustakaan & Koleksi Pustaka Digital',
  R:'Pre-Construction & Infection Control Risk Assessment',
  S:'Toko / Minimarket / Koperasi',
  T:'Pengelolaan Data Filantropi, CSR, Zakat, Infaq & Shodaqoh',
  U:'Pengaturan Program Aplikasi HMS',
};
// Urutan = urutan kotak di dalam menu. Padanan tabel berasal dari peta-tile.tsv (analisis statis source Java dan C#).
const KEADAAN = {
  selesai: ['#ffffff', 'diaudit selesai'],
  tulis: ['#2ea043', 'semua tabel yang ditulis Khanza juga ditulis'],
  baca: ['#1f6feb', 'tampilan: semua tabel Khanza dibaca'],
  sebagian: ['#f2cc0c', 'baru sebagian tabel atau kurang'],
  hampa: ['#f85149', 'ada layar, tabelnya belum tersentuh'],
  tak: ['#db61a2', 'ada layar, tidak ada tabel untuk dibandingkan'],
  belum: ['#484f58', 'belum ada layar'],
};
const urut = Object.keys(KEADAAN);

export function keadaan(state, padanan) {
  if (state === 'selesai') return 'selesai';
  if (state === 'ditunda' || state === 'belum diaudit') return 'belum';
  if (state === 'kurang' || state === 'sebagian') return 'sebagian';
  return { 'tulis ada': 'tulis', 'baca ada': 'baca', 'tulis sebagian': 'sebagian', 'baca sebagian': 'sebagian', 'hanya baca': 'sebagian',
    'belum ada': 'hampa' }[padanan] ?? 'tak';
}

// Squarified treemap (Bruls dkk.): membagi bidang menjadi kotak sebanding jumlah tile, sedekat mungkin ke persegi.
function treemap(items, x, y, w, h) {
  const hasil = [], skala = w * h / items.reduce((a, i) => a + i.nilai, 0);
  let sisa = items.map(i => ({...i, luas: i.nilai * skala}));
  const terburuk = (baris, sisi) => {
    const s = baris.reduce((a, i) => a + i.luas, 0);
    return Math.max(...baris.map(i => Math.max(sisi * sisi * i.luas / (s * s), s * s / (sisi * sisi * i.luas))));
  };
  while (sisa.length) {
    const sisi = Math.min(w, h);
    let n = 1;
    while (n < sisa.length && terburuk(sisa.slice(0, n + 1), sisi) <= terburuk(sisa.slice(0, n), sisi)) n++;
    const baris = sisa.slice(0, n), tebal = baris.reduce((a, i) => a + i.luas, 0) / sisi;
    let geser = 0;
    for (const i of baris) {
      const panjang = i.luas / tebal;
      hasil.push(w >= h ? {...i, x, y: y + geser, w: tebal, h: panjang} : {...i, x: x + geser, y, w: panjang, h: tebal});
      geser += panjang;
    }
    if (w >= h) { x += tebal; w -= tebal; } else { y += tebal; h -= tebal; }
    sisa = sisa.slice(n);
  }
  return hasil;
}

const aman = t => t.replace(/[&<>"]/g, c => ({'&':'&amp;', '<':'&lt;', '>':'&gt;', '"':'&quot;'})[c]);
const persen = (a, b) => (100 * a / b).toFixed(2) + '%';
const angka = f => +f.toFixed(2);

/** @param tiles daftar {menu, label, state, padanan} */
export function petaProgres(tiles, namaMenu = NAMA_MENU) {
  tiles = tiles.map(t => ({...t, keadaan: keadaan(t.state, t.padanan)}));
  const menus = new Map();
  for (const t of tiles) (menus.get(t.menu) ?? menus.set(t.menu, []).get(t.menu)).push(t);
  const hitung = (list, ...k) => list.filter(t => k.includes(t.keadaan)).length;
  const setara = list => hitung(list, 'selesai', 'tulis', 'baca');
  const W = 1000, H = 780;
  const out = [`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${W} ${H}" width="${W}" height="${H}" font-family="Segoe UI,Arial,sans-serif">`,
    `<rect width="${W}" height="${H}" rx="6" fill="#0d1117"/>`,
    `<text x="10" y="24" font-size="17" font-weight="700" fill="#fff">Padanan tabel dengan Khanza: ${persen(setara(tiles), tiles.length)} (${setara(tiles)}/${tiles.length} menu)</text>`];
  urut.forEach((k, i) => {
    const x = 10 + (i % 3) * 330, y = 34 + Math.floor(i / 3) * 17;
    out.push(`<rect x="${x}" y="${y}" width="11" height="11" fill="${KEADAAN[k][0]}"/><text x="${x + 16}" y="${y + 10}" font-size="12" fill="#c9d1d9">${KEADAAN[k][1]}: ${hitung(tiles, k)}</text>`);
  });
  const items = [...menus].map(([menu, list]) => ({menu, list, nilai: list.length})).sort((a, b) => b.nilai - a.nilai || a.menu.localeCompare(b.menu));
  for (const k of treemap(items, 6, 90, W - 12, H - 96)) {
    const x = k.x + 2, y = k.y + 2, w = k.w - 4, h = k.h - 4;
    const judul = `${k.menu} · ${namaMenu[k.menu] ?? ''} · ${setara(k.list)}/${k.list.length}`;
    out.push(`<g><title>${aman(judul)}</title><rect x="${angka(x)}" y="${angka(y)}" width="${angka(w)}" height="${angka(h)}" fill="#161b22"/>`);
    const muat = Math.floor((w - 6) / 6);
    const teks = judul.length <= muat ? judul : `${k.menu} ${setara(k.list)}/${k.list.length}`;
    out.push(`<text x="${angka(x + 3)}" y="${angka(y + 12)}" font-size="11" fill="#fff">${aman(teks)}</text>`);
    const gw = w - 4, gh = h - 18, n = k.list.length;
    let kolom = Math.max(1, Math.round(Math.sqrt(n * gw / gh)));
    const barisN = Math.ceil(n / kolom), cw = gw / kolom, ch = gh / barisN;
    // Kotak sewarna dikumpulkan supaya terlihat sebagai blok, seperti bilah kemajuan.
    [...k.list].sort((a, b) => urut.indexOf(a.keadaan) - urut.indexOf(b.keadaan)).forEach((t, i) => {
      out.push(`<rect x="${angka(x + 2 + (i % kolom) * cw)}" y="${angka(y + 16 + Math.floor(i / kolom) * ch)}" width="${angka(cw - 1)}" height="${angka(ch - 1)}" fill="${KEADAAN[t.keadaan][0]}"><title>${aman(t.label + ': ' + KEADAAN[t.keadaan][1])}</title></rect>`);
    });
    out.push('</g>');
  }
  out.push('</svg>');
  return out.join('\n') + '\n';
}

/** Badge kecil bergaya shields.io, dibuat sendiri supaya tidak bergantung layanan luar. */
function badge(label, nilai, warna) {
  const l = Math.round(label.length * 6.6) + 14, n = Math.round(nilai.length * 6.8) + 14;
  return `<svg xmlns="http://www.w3.org/2000/svg" width="${l + n}" height="20" font-family="Verdana,Segoe UI,sans-serif" font-size="11">` +
    `<rect width="${l}" height="20" fill="#555"/><rect x="${l}" width="${n}" height="20" fill="${warna}"/>` +
    `<g fill="#fff" text-anchor="middle"><text x="${l / 2}" y="14">${aman(label)}</text><text x="${l + n / 2}" y="14">${aman(nilai)}</text></g></svg>\n`;
}

/** Nama file badge ke isinya; angkanya sama dengan peta. */
export function badgeProgres(tiles) {
  const k = tiles.map(t => keadaan(t.state, t.padanan)), n = k.length;
  const setara = k.filter(x => x === 'selesai' || x === 'tulis' || x === 'baca').length, layar = k.filter(x => x !== 'belum').length;
  return {
    'badge-tabel.svg': badge('padanan tabel', persen(setara, n), '#2ea043'),
    'badge-layar.svg': badge('menu punya layar', `${layar}/${n}`, '#1f6feb'),
    'badge-audit.svg': badge('diaudit selesai', `${k.filter(x => x === 'selesai').length}/${n}`, '#6e7681'),
  };
}

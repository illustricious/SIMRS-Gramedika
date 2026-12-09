# Triase otomatis item non-tile

Dihasilkan `node tools/audit-otomatis.mjs`. Jangan diubah tangan. Rincian per item: [audit-otomatis.tsv](audit-otomatis.tsv).
Cara membaca: [RANCANGAN_AUDIT.md](RANCANGAN_AUDIT.md).

**Ini indikasi statis, bukan hasil audit.** Status resmi tetap di `status.json`.

| Kelompok | Item | Persen |
|---|---:|---:|
| sudah dinilai manual | 1.509 | 10,3% |
| tercakup mesin layar | 2.980 | 20,4% |
| indikasi ada (tabel ditulis) | 1.039 | 7,1% |
| indikasi sebagian | 180 | 1,2% |
| indikasi kurang | 536 | 3,7% |
| cek manual: alur inti | 1.060 | 7,3% |
| cek manual: lainnya | 6.906 | 47,2% |
| prioritas rendah | 409 | 2,8% |
| **Total** | **14.619** | **100%** |

## Antrean cek manual alur inti

| Jendela | Item | Sudah dinilai | Perlu dicek |
|---|---:|---:|---:|
| DlgKasirRalan | 378 | 2 | 357 |
| DlgIGD | 274 | 31 | 239 |
| DlgKamarInap | 272 | 47 | 213 |
| DlgPasien | 105 | 0 | 100 |
| DlgBilingRanap | 67 | 11 | 53 |
| DlgBilingRalan | 62 | 10 | 47 |
| DlgDaftarPermintaanResep | 25 | 4 | 19 |
| DlgPeriksaRadiologi | 19 | 1 | 17 |
| DlgPeriksaLaboratorium | 18 | 1 | 15 |
| DlgReg | 375 | 375 | 0 |
| DlgRawatJalan | 207 | 207 | 0 |
| DlgRawatInap | 164 | 164 | 0 |

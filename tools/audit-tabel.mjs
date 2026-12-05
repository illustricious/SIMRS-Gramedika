import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

const { values } = parseArgs({
  options: { modul: { type: 'string' }, rincian: { type: 'boolean' } },
});
const ui = fileURLToPath(new URL('../src/SimrsGramedika.UI/', import.meta.url));
const modules = path.join(ui, 'Modules');
const defaults = {
  FontSize: '12',
  RowHeight: '26',
  GridLinesVisibility: 'Horizontal',
  HeadersVisibility: 'Column',
  CanUserResizeColumns: 'True',
};

function scan(directory) {
  const files = fs.readdirSync(directory, { recursive: true, withFileTypes: true })
    .filter(file => file.isFile() && /\.(axaml|cs)$/.test(file.name))
    .map(file => path.join(file.parentPath, file.name))
    .sort();
  const result = { standar: 0, khusus: 0, periksa: 0, helper: 0, langsung: 0, temuan: [] };

  for (const file of files) {
    const source = fs.readFileSync(file, 'utf8');
    if (file.endsWith('.cs')) {
      // Hitungan pemanggilan di kode. Gaya akhir dan override C# perlu ditinjau pada layar.
      result.helper += [...source.matchAll(/\bUi\.Grid\s*\(/g)].length;
      result.langsung += [...source.matchAll(/\bnew\s+DataGrid\s*(?:\(|\{)/g)].length;
      continue;
    }

    const markup = source.replace(/<!--[\s\S]*?-->/g, comment => comment.replace(/[^\r\n]/g, ' '));
    for (const match of markup.matchAll(/<(?:[\w.-]+:)?DataGrid(?=\s|\/?>)(?:[^"'<>]|"[^"]*"|'[^']*')*>/g)) {
      const attrs = Object.fromEntries([...match[0].matchAll(/([\w:.]+)\s*=\s*(?:"([^"]*)"|'([^']*)')/g)]
        .map(([, key, double, single]) => [key, double ?? single]));
      const active = (attrs.Classes ?? '').split(/\s+/).includes('compactColumns');
      const overrides = Object.entries(defaults).filter(([key, value]) =>
        key in attrs && attrs[key].toLowerCase() !== value.toLowerCase()).map(([key]) => `${key}=${attrs[key]}`);
      if (active && overrides.length === 0) {
        result.standar++;
        continue;
      }
      result[active ? 'khusus' : 'periksa']++;
      const line = markup.slice(0, match.index).split('\n').length;
      const name = attrs.Name ?? attrs['x:Name'] ?? 'DataGrid';
      const detail = active ? 'override ' + overrides.join(', ') : 'belum memakai compactColumns';
      result.temuan.push(`${path.relative(ui, file)}:${line} ${name} — ${detail}`);
    }
  }
  return result;
}

const folders = fs.readdirSync(modules, { withFileTypes: true })
  .filter(dir => dir.isDirectory() && (!values.modul || dir.name.toLowerCase() === values.modul.toLowerCase()))
  .sort((left, right) => left.name.localeCompare(right.name));
if (folders.length === 0) {
  console.error(`Modul tidak ditemukan: ${values.modul}`);
  process.exitCode = 1;
} else {
  const rows = folders.map(({ name }) => [name, scan(path.join(modules, name))]);
  console.log('AXAML: standar = memakai compactColumns, override = punya pengaturan lokal, periksa = belum memakai kelas.');
  console.table(rows.map(([modul, result]) => ({
    modul, standar: result.standar, override: result.khusus, periksa: result.periksa,
    'Ui.Grid (C#)': result.helper, 'new DataGrid (C#)': result.langsung,
  })));
  if (values.rincian) {
    const findings = rows.flatMap(([, result]) => result.temuan);
    console.log(findings.length ? findings.join('\n') : 'Semua DataGrid AXAML memakai gaya standar.');
  }
}

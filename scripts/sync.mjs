// يولّد ملفات المكتبة من MOD-UI (نسخة React) حتى تبقى النسختان بنفس التصميم حرفياً.
//   node scripts/sync.mjs          يولّد
//   node scripts/sync.mjs --check  يفحص فقط ويفشل إن اختلفت الملفات
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const react = path.resolve(process.env.MOD_UI_DIR || path.join(root, '..', 'MOD-UI'));
const lib = path.join(root, 'src', 'Mod.Ui.Mvc');
const check = process.argv.includes('--check');
const read = f => fs.readFileSync(f, 'utf8').replace(/^\uFEFF/, '').replace(/\r\n/g, '\n');
const stale = [];
const write = (file, text) => {
  if (fs.existsSync(file) && read(file) === text) return;
  stale.push(path.relative(root, file));
  if (!check) fs.writeFileSync(file, text);
};

const version = JSON.parse(read(path.join(react, 'package.json'))).version;

// 1) التصميم: الخطوط ثم ملفات المكتبة بترتيب index.css
const styles = path.join(react, 'src', 'styles');
const parts = [...read(path.join(styles, 'index.css')).matchAll(/@import '\.\/([\w-]+\.css)'/g)].map(m => m[1]);
if (parts.length < 20) throw new Error('index.css: لم تُقرأ قائمة الملفات');
write(path.join(lib, 'wwwroot', 'mod-ui.css'),
  `/* MOD-UI ${version} — ملف مولّد من مكتبة MOD-UI بالأمر node scripts/sync.mjs. لا يُعدَّل هنا. */\n`
  + read(path.join(lib, 'Assets', 'fonts.css')).trim() + '\n'
  + parts.map(p => `\n/* ═══ ${p} ═══ */\n${read(path.join(styles, p)).trim()}\n`).join(''));

// 2) الأيقونات: كل Lucide مضمّنة في المكتبة، ومجموعة شائعة في ملف واحد يستخدمه JavaScript
const dir = path.join(react, 'node_modules', 'lucide-react', 'dist', 'esm', 'icons');
const nodes = {}, alias = {};
for (const f of fs.readdirSync(dir).filter(f => f.endsWith('.js') && f !== 'index.js')) {
  const text = read(path.join(dir, f)), name = f.slice(0, -3);
  const same = text.match(/export \{ default \} from '\.\/([\w-]+)\.js'/);
  if (same) { alias[name] = same[1]; continue; }
  const m = text.match(/createLucideIcon\("[^"]+", (\[[\s\S]*\])\);/);
  if (!m) throw new Error('أيقونة غير مفهومة: ' + f);
  nodes[name] = Function(`return ${m[1]}`)().map(([tag, { key, ...a }]) => `<${tag}${Object.entries(a).map(([k, v]) => ` ${k}="${v}"`).join('')}/>`).join('');
}
for (const [a, b] of Object.entries(alias)) nodes[a] = nodes[b] ?? nodes[alias[b]];
const names = Object.keys(nodes).sort();
write(path.join(lib, 'Assets', 'icons.txt'), names.map(n => `${n}\t${nodes[n]}`).join('\n') + '\n');
const common = [...new Set(read(path.join(lib, 'Assets', 'sprite.txt')).split('\n').map(s => s.trim()).filter(Boolean))].sort();
const missing = common.filter(n => !nodes[n]);
if (missing.length) throw new Error('أيقونات غير موجودة في Lucide: ' + missing.join(', '));
write(path.join(lib, 'wwwroot', 'icons.svg'), '<svg xmlns="http://www.w3.org/2000/svg">\n<!-- Lucide, ISC License -->\n'
  + common.map(n => `<symbol id="${n}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${nodes[n]}</symbol>`).join('\n') + '\n</svg>\n');

if (check && stale.length) { console.error('ملفات قديمة، شغّل node scripts/sync.mjs:\n' + stale.join('\n')); process.exit(1); }
console.log(`MOD-UI ${version}: ${parts.length} ملف تصميم، ${names.length} أيقونة (${common.length} في icons.svg). ${stale.length ? 'تحدّث: ' + stale.join('، ') : 'لا تغيير.'}`);

// يبني الحزمة ويضعها في نظام أو أكثر:
//   node scripts/release.mjs                      يفحص التصميم ويبني releases/Mod.Ui.Mvc.<النسخة>.nupkg
//   node scripts/release.mjs ../HrSystem …        ثم ينسخها إلى packages-local في كل نظام ويحدّث رقم النسخة في مشاريعه
import { execFileSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(fileURLToPath(import.meta.url), '../..'), project = join(root, 'src/Mod.Ui.Mvc/Mod.Ui.Mvc.csproj');
const run = (cmd, ...args) => execFileSync(cmd, args, { cwd: root, stdio: 'inherit' });
const version = readFileSync(project, 'utf8').match(/<Version>(.+?)<\/Version>/)[1], file = `Mod.Ui.Mvc.${version}.nupkg`;
run(process.execPath, 'scripts/sync.mjs', '--check');
run('dotnet', 'pack', project, '-c', 'Release', '-v', 'q', '--nologo');
console.log(`releases/${file}`);

// NuGet يحفظ كل نسخة برقمها ولا يعيد قراءتها: إعادة بناء النسخة نفسها أثناء التطوير تحتاج حذف المحفوظة
rmSync(join(process.env.NUGET_PACKAGES || join(homedir(), '.nuget/packages'), 'mod.ui.mvc', version), { recursive: true, force: true });

const projects = dir => readdirSync(dir, { withFileTypes: true }).flatMap(e => e.isDirectory() ? /^(bin|obj|node_modules|\.git)$/.test(e.name) ? [] : projects(join(dir, e.name)) : e.name.endsWith('.csproj') ? [join(dir, e.name)] : []);
for (const target of process.argv.slice(2).map(p => resolve(p))) {
  if (!existsSync(target)) throw new Error(`المجلد غير موجود: ${target}`);
  const local = join(target, 'packages-local'); mkdirSync(local, { recursive: true });
  readdirSync(local).filter(f => /^Mod\.Ui\.Mvc\.\d.*\.nupkg$/.test(f) && f !== file).forEach(f => rmSync(join(local, f)));
  copyFileSync(join(root, 'releases', file), join(local, file));
  for (const p of projects(target)) { const s = readFileSync(p, 'utf8'), n = s.replace(/(Include="Mod\.Ui\.Mvc" Version=")[^"]+/, `$1${version}`); if (n !== s) writeFileSync(p, n); }
  console.log(`${target}: ${version}`);
}

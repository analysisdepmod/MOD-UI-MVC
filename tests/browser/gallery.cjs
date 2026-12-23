// فحص سلوك المكونات في متصفح حقيقي. يشغّل المعرض بنفسه.
//   node tests/browser/gallery.cjs            (بعد dotnet build playground)
// PLAYWRIGHT_MODULE وCHROME_PATH لتحديد المكتبة والمتصفح إن لم يكونا مثبتين هنا.
const { chromium } = require(process.env.PLAYWRIGHT_MODULE || 'playwright');
const { spawn } = require('child_process'), path = require('path');
const root = path.resolve(__dirname, '../../playground'), PORT = 5291, B = `http://localhost:${PORT}`;
let ok = 0, bad = 0;
const check = (name, cond, extra = '') => { cond ? ok++ : bad++; console.log(`  ${cond ? 'ok' : 'XX'}  ${name}  ${cond ? '' : extra}`); };
const app = spawn('dotnet', ['bin/Debug/net8.0/Playground.dll', '--SessionSeconds=40', '--WarnSeconds=36'], { cwd: root, env: { ...process.env, ASPNETCORE_URLS: B, ASPNETCORE_ENVIRONMENT: 'Development' }, stdio: 'ignore' });
const until = async fn => { for (let i = 0; i < 60; i++) { try { if (await fn()) return true; } catch { /* */ } await new Promise(r => setTimeout(r, 200)); } return false; };
(async () => {
  await until(async () => (await fetch(B)).ok);
  const browser = await chromium.launch(process.env.CHROME_PATH ? { executablePath: process.env.CHROME_PATH } : {});
  const problems = [];
  const make = async (opts = {}, tour = 'v1') => {
    const ctx = await browser.newContext({ baseURL: B, locale: 'ar-IQ', viewport: { width: 1400, height: 900 }, ...opts });
    if (tour) await ctx.addInitScript(t => localStorage.setItem('gallery.tour', t), tour);
    const p = await ctx.newPage(); p.setDefaultTimeout(6000);
    p.on('pageerror', e => problems.push('js: ' + e.message)); p.on('console', m => { if (m.type() === 'error' && !/Failed to load resource/.test(m.text())) problems.push(m.text()); });
    return p;
  };
  const part = async (name, fn, page) => { if (process.argv[2] && process.argv[2] !== name) return (await page).context().close(); const p = await page; try { await fn(p); } catch (e) { check(name, false, e.message.split('\n')[0]); } if (process.env.SHOTS) await p.screenshot({ path: `${process.env.SHOTS}/${name}.png`, fullPage: true }).catch(() => {}); await p.context().close(); };
  await Promise.all([
    part('shell', async p => {
      await p.goto('/'); const html = p.locator('html');
      await p.click('[data-theme-toggle]'); check('الوضع الليلي', await html.getAttribute('data-theme') === 'dark'); await p.reload(); check('الوضع الليلي يبقى', await html.getAttribute('data-theme') === 'dark');
      await p.click('.topbar [data-rail]'); await p.reload(); check('طي القائمة يبقى', await p.locator('.shell.collapsed').count() === 1); await p.click('.topbar [data-rail]');
      await p.locator('.rail-label').first().click(); await p.reload(); check('طي القسم يبقى', await p.locator('.rail-section.closed').count() === 1);
      await p.fill('#rail-filter', 'مؤشر'); check('البحث في القائمة بالكلمات', await p.locator('.rail-link:visible').count() === 1); await p.fill('#rail-filter', ''); check('الطي يرجع بعد البحث', await p.locator('.rail-section.closed').count() === 1);
      await p.locator('h1').click(); await p.keyboard.press('Control+k'); await p.keyboard.type('1003'); await p.waitForSelector('.palette-item .code:text("1003")'); await p.keyboard.press('Enter'); await p.waitForURL('**q=1003'); check('البحث السريع', true);
      await p.keyboard.press('Shift+Slash'); check('المساعدة بالاختصار ?', await p.locator('.modal .tabs').isVisible()); await p.click('.modal [data-tab=keys]'); check('الاختصارات', await p.locator('.modal tr:has-text("الشجرة") kbd').first().isVisible()); await p.keyboard.press('Escape'); check('Esc يغلق', await p.locator('.modal').count() === 0);
      await p.keyboard.press('g'); await p.keyboard.press('t'); await p.waitForURL('**/Home/Tree'); check('G ثم T', true);
      await p.click('.userchip'); check('قائمة المستخدم', await p.locator('.popover .menu-head').isVisible()); await p.keyboard.press('Escape'); check('Esc يغلق القائمة ويرجع التركيز', await p.evaluate(() => document.activeElement.className === 'userchip'));
      await p.click('[data-notes]'); await p.waitForSelector('.note-item'); check('التنبيهات', await p.locator('.note-item').count() === 3); await p.click('[data-notes-read]'); await until(async () => !(await p.locator('[data-notes] .dot').isVisible())); check('تعليم الكل كمقروء', !(await p.locator('[data-notes] .dot').isVisible()));
    }, make()),
    part('tour', async p => {
      await p.goto('/'); check('الجولة لأول دخول', await p.locator('.onboard:visible h2').innerText() === 'أهلاً بك'); await p.click('[data-tour-next]'); check('التالي', await p.locator('.modal-head h3').innerText() === '2 / 3'); await p.click('[data-tour-back]'); await p.click('[data-tour-next]'); await p.click('[data-tour-next]'); await p.click('[data-tour-next]');
      check('انتهت', await p.locator('.modal').count() === 0); await p.reload(); await p.waitForTimeout(300); check('لا تتكرر', await p.locator('.modal').count() === 0);
      await p.click('.topbar [data-help]'); await p.click('.modal [data-tour]'); check('إعادتها من المساعدة', await p.locator('.onboard:visible').count() === 1);
    }, make({}, null)),
    part('forms', async p => {
      await p.goto('/Home/Forms'); const f = p.locator('#ajax'); await f.locator('[name=Name]').fill('ab'); await f.locator('button.btn-primary').click(); await f.locator('.err').first().waitFor();
      check('الخطأ تحت الحقل', (await f.locator('.field:has([name=Name]) .err').innerText()).includes('من 3')); check('حقل المنتقي مؤشر', await f.locator('[data-picker] input.input-validation-error').count() === 1);
      await f.locator('[data-picker] input[type=text]').fill('تجريبي 2'); await p.waitForSelector('.popover.floating .pick-row'); const box = await p.locator('.popover.floating').boundingBox(), inp = await f.locator('[data-picker] input[type=text]').boundingBox(); check('القائمة تحت الحقل ومحاذية له', Math.abs(box.x + box.width - inp.x - inp.width) < 2, JSON.stringify([box, inp]));
      await p.keyboard.press('ArrowDown'); await p.keyboard.press('Enter'); check('الاختيار بلوحة المفاتيح', /^\d+$/.test(await f.locator('input[name=Parent]').inputValue()) && /\(\d+\)/.test(await f.locator('[data-picker] input[type=text]').inputValue()));
      await f.locator('.pick-clear').click(); check('المسح', await f.locator('input[name=Parent]').inputValue() === ''); await f.locator('[data-picker] input[type=text]').fill('1003'); await p.locator('.floating .pick-row').first().click();
      await f.locator('[name=Name]').fill('فوج جديد'); await f.locator('button.btn-primary').click(); await p.waitForSelector('.toast'); check('حُفظ وزالت الأخطاء', await f.locator('.err').count() === 0);
      await p.locator('#plain button.btn-primary').click(); await p.waitForLoadState(); check('الإرسال العادي يعرض الأخطاء', await p.locator('#plain .err').count() === 2);
    }, make()),
    part('dialogs', async p => {
      await p.goto('/Home/Dialogs'); await p.click('#remote'); await p.waitForSelector('.modal.wide form'); check('نافذة من الخادم عريضة', true); check('التركيز على أول حقل', await p.evaluate(() => document.activeElement.name === 'Name'));
      await p.locator('.modal [data-picker] input[type=text]').fill('تجريبي'); await p.waitForSelector('.floating .pick-row'); await p.keyboard.press('Escape'); check('Esc يغلق القائمة قبل النافذة', await p.locator('.modal').count() === 1 && await p.locator('.floating').count() === 0);
      for (let i = 0; i < 14; i++) await p.keyboard.press('Tab'); check('التركيز محبوس', await p.evaluate(() => !!document.activeElement.closest('.modal'))); await p.mouse.click(5, 5); check('النقر خارجها لا يضيّع المكتوب', await p.locator('.modal').count() === 1); await p.keyboard.press('Escape'); check('التركيز يرجع للزر', await p.evaluate(() => document.activeElement.id === 'remote'));
      await p.click('#inline'); check('نافذة من الصفحة', await p.locator('.modal h3').innerText() === 'نافذة من الصفحة 42'); await p.click('.modal-foot [data-close]');
      await p.click('#close-ok button'); const go = p.locator('.modal .btn-danger'); check('الملاحظة الإلزامية تمنع التأكيد', await go.isDisabled()); await p.fill('#confirm-text', 'انتهى العمل'); await go.click(); await p.waitForSelector('.toast:has-text("انتهى العمل")'); check('إجراء ناجح', await p.locator('.modal').count() === 0);
      await p.click('#close-bad button'); await p.click('.modal .btn-primary'); await p.waitForSelector('.modal .form-error'); check('خطأ الخادم داخل النافذة', (await p.locator('.form-error').innerText()).includes('وحدات فعالة')); await p.keyboard.press('Escape');
      await p.click('.menu > .btn:has-text("عمليات")'); await p.keyboard.press('ArrowDown'); await p.keyboard.press('Enter'); await p.waitForSelector('.modal'); check('القائمة بلوحة المفاتيح', await p.locator('.floating').count() === 0); await p.keyboard.press('Escape'); check('التركيز يرجع لزر القائمة', await p.evaluate(() => 'menu' in document.activeElement.dataset));
      await p.click('.menu > .btn:has-text("طباعة")'); const [d] = await Promise.all([p.waitForEvent('download'), p.click('.floating [data-download]')]); check('تنزيل باسم عربي', d.suggestedFilename() === 'الوحدات.xlsx', d.suggestedFilename());
      await p.click('text=رسائل بعد التوجيه'); await p.waitForSelector('.toast.error'); check('رسائل بعد التوجيه', await p.locator('.toast').count() === 2);
    }, make()),
    part('data', async p => {
      await p.goto('/Home/Data#history'); check('التبويب من الرابط', await p.locator('#unit-panel-history').isVisible()); await p.focus('#unit-tab-history'); await p.keyboard.press('ArrowLeft'); await p.waitForSelector('#unit-panel-lazy .note'); check('السهم الأيسر للتالي ويحمّل محتواه', p.url().endsWith('#lazy')); await p.keyboard.press('Home'); check('Home للأول', await p.locator('#unit-panel-diff').isVisible());
      await p.click('[rel=next]'); await p.waitForURL('**page=2'); await p.locator('tr[data-href]').first().focus(); await p.keyboard.press('Enter'); await p.waitForURL('**q=1011'); check('الترقيم وفتح الصف', true);
    }, make()),
    part('tree', async p => {
      await p.goto('/Home/Tree'); await p.waitForSelector('#static [data-id="6"]'); check('كل المستويات مفتوحة', await p.locator('#static .tree-row').count() === 6); check('المختار مؤشر', await p.locator('#static .on').getAttribute('data-id') === '4'); check('النص مرمّز', (await p.locator('#static [data-id="5"] .nm').innerText()).includes('<قديم>'));
      await p.focus('#static [data-id="4"]'); await p.keyboard.press('ArrowRight'); await p.keyboard.press('ArrowRight'); check('السهم الأيمن يصعد ثم يطوي', await p.locator('#static [data-id="4"]').count() === 0);
      await p.click('#remote [data-id="b"] .tw'); await p.waitForSelector('#remote [data-id="b1"]'); check('دفعة أولى 200', await p.locator('#remote [data-id^="b"][data-depth="1"]').count() === 200); await p.click('#remote .tree-more'); check('عرض الباقي', await p.locator('#remote [data-id^="b"][data-depth="1"]').count() === 450);
      await p.click('#remote [data-id="a"] .nm'); await p.waitForSelector('#card .code:text("a")'); check('البطاقة', true); await p.waitForSelector('#remote [data-id="a1"]');
    }, make()),
    part('mobile', async p => {
      await p.goto('/'); check('القائمة مخفية', !(await p.locator('.rail').isVisible())); await p.click('.topbar [data-rail]'); await p.waitForSelector('.rail:visible'); check('الدرج يفتح', true); await p.waitForTimeout(350); await p.keyboard.press('Escape'); await p.waitForTimeout(350); check('الدرج يغلق', !(await p.locator('.rail').isVisible()));
      for (const u of ['/', '/Home/Forms', '/Home/Dialogs', '/Home/Data', '/Home/Tree']) { await p.goto(u); const w = await p.evaluate(() => document.documentElement.scrollWidth - innerWidth); check('لا تمرير أفقي ' + u, w <= 0, w); }
    }, make({ viewport: { width: 390, height: 800 }, isMobile: true, hasTouch: true })),
    part('dark', async p => { await p.goto('/'); check('يتبع إعداد الجهاز', await p.locator('html').getAttribute('data-theme') === 'dark'); }, make({ colorScheme: 'dark' })),
    part('session', async p => {
      await p.goto('/Home/Login'); await p.click('button.btn-primary'); await p.waitForURL(B + '/'); await p.waitForSelector('.modal:has-text("ستنتهي جلستك")', { timeout: 12000 }); check('تحذير الجلسة', /^0:3\d$/.test(await p.locator('[data-left]').innerText()));
      const [r] = await Promise.all([p.waitForResponse('**/keep-alive'), p.click('.modal .btn-primary')]); check('متابعة العمل تمدد', r.ok()); check('أُغلق التحذير', await p.locator('.modal').count() === 0); await p.waitForSelector('.modal:has-text("ستنتهي جلستك")', { timeout: 12000 }); await p.click('[data-out]'); await p.waitForURL('**/Home/Login'); check('الخروج من التحذير', true);
    }, make()),
    part('crash', async p => { await p.goto('/'); const [r] = await Promise.all([p.waitForRequest('**/ClientError'), p.evaluate(() => { setTimeout(() => { throw new Error('تجربة'); }); })]); await p.waitForSelector('.toast.error:has-text("GAL-")'); check('عطل الواجهة برقم حادثة', r.method() === 'POST'); problems.splice(problems.findIndex(x => x.includes('تجربة')), 1); }, make()),
  ]);
  check('لا أخطاء في المتصفح', problems.length === 0, problems.join(' | '));
  console.log(`\n${ok} passed, ${bad} failed`); await browser.close(); app.kill(); process.exit(bad ? 1 : 0);
})().catch(e => { console.error(e); app.kill(); process.exit(1); });

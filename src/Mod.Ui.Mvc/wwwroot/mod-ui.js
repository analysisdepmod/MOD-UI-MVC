/* MOD-UI MVC — سلوك المكونات. بلا مكتبات خارجية ومتوافق مع CSP (لا سكربت داخل الصفحة).
   كل شيء يُعلن بخصائص data-* أو وسوم mod-*، والواجهة البرمجية للنظام في window.ModUi (آخر الملف). */
(() => {
  'use strict';
  const $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const cfg = JSON.parse($('#mod-config')?.textContent || '{}');
  const key = k => (cfg.prefix || 'mod') + '.' + k;
  const store = { get(k) { try { return localStorage.getItem(key(k)); } catch { return null; } }, set(k, v) { try { localStorage.setItem(key(k), v); } catch { /* التخزين غير متاح */ } } };
  const cookie = (k, v, days = 365) => { document.cookie = `${k}=${encodeURIComponent(v)};path=${cfg.base || '/'};max-age=${days * 86400};samesite=lax`; };
  const esc = t => String(t ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const icon = (n, s = 16) => `<svg width="${s}" height="${s}" aria-hidden="true"><use href="${document.getElementById('i-' + n) ? '' : cfg.icons || ''}#${document.getElementById('i-' + n) ? 'i-' : ''}${esc(n)}"></use></svg>`;
  const debounce = (fn, ms = 250) => { let h; return (...a) => { clearTimeout(h); h = setTimeout(() => fn(...a), ms); }; };
  const rtl = el => (el?.closest?.('[dir]')?.getAttribute('dir') || 'rtl') !== 'ltr';
  /** الروابط القادمة من البيانات: روابط هذا الموقع أو http فقط (لا javascript:). */
  const safe = u => { try { return /^https?:$/.test(new URL(u, location.href).protocol) ? u : '#'; } catch { return '#'; } };
  const FOCUSABLE = 'a[href],button:not([disabled]),input:not([type=hidden]):not([disabled]),select:not([disabled]),textarea:not([disabled]),[tabindex="0"]';

  /* ── التنسيق ── */
  const p2 = n => String(n).padStart(2, '0');
  const format = {
    num: n => n == null || n === '' ? '—' : Number(n).toLocaleString('en-US'),
    date: s => { if (!s) return '—'; const d = new Date(s); return `${d.getFullYear()}/${p2(d.getMonth() + 1)}/${p2(d.getDate())}`; },
    dateTime: s => { if (!s) return '—'; const d = new Date(s); return `${format.date(s)} ${p2(d.getHours())}:${p2(d.getMinutes())}`; },
    ago: s => { if (!s) return '—'; const t = (Date.now() - new Date(s)) / 1000; return t < 60 ? 'الآن' : t < 3600 ? `قبل ${Math.floor(t / 60)} د` : t < 86400 ? `قبل ${Math.floor(t / 3600)} س` : t < 2592000 ? `قبل ${Math.floor(t / 86400)} يوم` : format.date(s); },
    bytes: n => n < 1024 ? `${n} B` : n < 1048576 ? `${(n / 1024).toFixed(0)} KB` : `${(n / 1048576).toFixed(1)} MB`,
    todayIso: () => { const d = new Date(); return `${d.getFullYear()}-${p2(d.getMonth() + 1)}-${p2(d.getDate())}`; }
  };

  /* ── الطلبات ── */
  const csrf = () => cfg.csrf?.token || $('input[name=__RequestVerificationToken]')?.value || '';
  const problem = (status, body) => {
    const b = body && typeof body === 'object' ? body : {};
    const e = new Error(b.error || b.title || b.message || (status === 403 ? 'لا تملك صلاحية هذا الإجراء.' : status === 401 ? 'انتهت الجلسة. سجل الدخول من جديد.' : status === 400 ? 'انتهت صلاحية الصفحة. حدّثها وأعد المحاولة.' : status === 404 ? 'العنصر غير موجود.' : status === 413 ? 'الملف أكبر من الحد المسموح.' : 'حدث خطأ في الخادم. أعد المحاولة.'));
    e.status = status; e.errors = b.errors || null; e.fields = b.fields || Object.keys(b.errors || {}); return e;
  };
  async function fetchRaw(url, opt = {}) {
    let r;
    try { r = await fetch(url, { credentials: 'same-origin', ...opt, headers: { 'X-Requested-With': 'fetch', [cfg.csrf?.header || 'RequestVerificationToken']: csrf(), ...(opt.headers || {}) } }); }
    catch (e) { if (e.name === 'AbortError') throw e; throw new Error('تعذر الاتصال بالخادم. تأكد من الشبكة وأعد المحاولة.'); }
    if (r.ok) { session?.touch(); return r; }
    if (r.status === 401) setTimeout(() => location.reload(), 1500);
    let body = null; try { if ((r.headers.get('content-type') || '').includes('json')) body = await r.json(); } catch { /* رد غير صالح */ }
    throw problem(r.status, body);
  }
  /** يرجع JSON أو نصاً حسب الرد، ويرمي خطأ برسالة عربية جاهزة للعرض. */
  async function request(url, opt) {
    const r = await fetchRaw(url, opt);
    return (r.headers.get('content-type') || '').includes('json') ? r.json() : r.text();
  }
  const post = (url, data) => { let body = data; if (data && !(data instanceof FormData)) { body = new FormData(); Object.entries(data).forEach(([k, v]) => v != null && body.append(k, v)); } return request(url, { method: 'POST', body }); };
  /** نص عربي من أي خطأ، مع تفاصيل الحقول إن وُجدت. */
  const errorText = e => { const more = e?.errors ? Object.values(e.errors).flat().filter(m => m && m !== e.message) : []; return [e?.message || 'حدث خطأ غير متوقع.', ...new Set(more)].join('\n'); };

  /* ── الرسائل المنبثقة ── */
  function toast(text, kind = 'ok') {
    if (kind === true) kind = 'error';
    let host = $('#toasts'); if (!host) { host = document.createElement('div'); host.className = 'toasts'; host.id = 'toasts'; host.setAttribute('role', 'status'); document.body.append(host); }
    const t = document.createElement('div');
    t.className = 'toast' + (kind === 'error' ? ' error' : ''); if (kind === 'error') t.setAttribute('role', 'alert');
    t.innerHTML = icon(kind === 'error' ? 'circle-x' : kind === 'info' ? 'info' : 'circle-check') + `<span>${esc(text)}</span>`;
    host.append(t); arm(t);
  }
  const arm = t => { const h = setTimeout(() => t.remove(), t.classList.contains('error') ? 9000 : 4500); t.addEventListener('click', () => { clearTimeout(h); t.remove(); }); };
  /** رسالة تظهر بعد الانتقال لصفحة أخرى. */
  const toastNext = text => { try { sessionStorage.setItem(key('toast'), text || ''); } catch { /* */ } };

  /* ── الطبقات المنبثقة: تُنقل إلى جسم الصفحة فلا تقصّها حاوية، وتنقلب للأعلى إن ضاق المكان ── */
  const floats = [];
  function float(pop, anchor, { width, stretch, onClose } = {}) {
    const home = document.createComment('float'); pop.before(home);
    const place = () => {
      if (!anchor.isConnected) { entry.close(); return; }
      const r = anchor.getBoundingClientRect(), vw = document.documentElement.clientWidth, vh = innerHeight, pad = 8;
      const w = Math.min(width || r.width, vw - pad * 2), right = rtl(anchor) === !!stretch;
      const left = Math.max(pad, Math.min(right ? r.right - w : r.left, vw - w - pad));
      const below = vh - r.bottom - pad, above = r.top - pad, up = pop.scrollHeight > below && above > below;
      Object.assign(pop.style, { left: left + 'px', width: w + 'px', maxHeight: Math.max(140, Math.min(380, (up ? above : below) - 6)) + 'px', top: up ? 'auto' : r.bottom + 4 + 'px', bottom: up ? vh - r.top + 4 + 'px' : 'auto' });
    };
    const entry = { pop, anchor, place, close() { const i = floats.indexOf(entry); if (i < 0) return; floats.splice(i, 1); pop.hidden = true; pop.classList.remove('floating'); pop.removeAttribute('style'); removeEventListener('resize', place); removeEventListener('scroll', place, true); if (home.isConnected) home.replaceWith(pop); else pop.remove(); onClose?.(); } };
    document.body.append(pop); pop.classList.add('floating'); pop.hidden = false; place();
    addEventListener('resize', place); addEventListener('scroll', place, true);
    floats.push(entry); return entry;
  }
  const floatOf = el => floats.find(f => f.pop === el || f.anchor === el);
  document.addEventListener('mousedown', e => { [...floats].forEach(f => { if (!f.pop.contains(e.target) && !f.anchor.contains(e.target)) f.close(); }); });

  function menu(btn) {
    const now = floatOf(btn); if (now) { now.close(); return; }
    const pop = btn.nextElementSibling; [...floats].forEach(f => f.close());
    btn.setAttribute('aria-expanded', 'true');
    const f = float(pop, btn, { width: +pop.dataset.width || 220, onClose: () => btn.setAttribute('aria-expanded', 'false') });
    if ('notes' in btn.dataset) loadNotes(pop); else $('.menu-item', pop)?.focus();
    return f;
  }
  function menuKeys(e) {
    const pop = e.target.closest?.('.popover[role=menu]'); if (!pop || !['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(e.key)) return;
    const all = $$('.menu-item', pop), i = all.indexOf(document.activeElement); e.preventDefault();
    all[e.key === 'Home' ? 0 : e.key === 'End' ? all.length - 1 : (i + (e.key === 'ArrowDown' ? 1 : -1) + all.length) % all.length]?.focus();
  }

  /* ── النوافذ ── */
  const stack = [];
  function open(html, opts = {}) {
    const o = document.createElement('div');
    o.className = 'overlay';
    o.innerHTML = `<div class="modal" role="dialog" aria-modal="true" tabindex="-1">${html}</div>`;
    const m = o.firstElementChild, back = document.activeElement;
    const title = $('.modal-head h3', m); if (title) { title.id ||= 'm' + Date.now() + stack.length; m.setAttribute('aria-labelledby', title.id); }
    if (opts.wide || $('[data-wide]', m)) m.classList.add('wide');
    document.body.append(o); document.body.classList.add('lock');
    const entry = { el: o, dirty: false, close() { const i = stack.indexOf(entry); if (i < 0) return; stack.splice(i, 1); [...floats].forEach(f => { if (o.contains(f.anchor)) f.close(); }); o.remove(); if (!stack.length) document.body.classList.remove('lock'); back?.focus?.(); opts.onClose?.(); if (entry.reload) location.reload(); } };
    stack.push(entry);
    o.addEventListener('input', () => { entry.dirty = true; });
    // النقر خارج النافذة لا يضيّع ما كُتب فيها
    o.addEventListener('mousedown', e => { if (e.target === o && !entry.dirty && !opts.locked) entry.close(); });
    o.addEventListener('keydown', e => {
      if (e.key !== 'Tab') return;
      const f = $$(FOCUSABLE, m).filter(x => x.offsetParent); if (!f.length) { e.preventDefault(); return; }
      if (e.shiftKey && (document.activeElement === f[0] || document.activeElement === m)) { e.preventDefault(); f.at(-1).focus(); }
      else if (!e.shiftKey && document.activeElement === f.at(-1)) { e.preventDefault(); f[0].focus(); }
    });
    init(m);
    ($('[autofocus]', m) || $('.modal-body input:not([type=hidden]):not([type=checkbox]):not([type=radio]),.modal-body select,.modal-body textarea', m) || m).focus();
    return entry;
  }
  const skeleton = '<div class="modal-body"><div class="loading-block"><div class="skeleton"></div><div class="skeleton"></div><div class="skeleton"></div></div></div>';
  async function openUrl(url, opts) {
    if (url[0] === '#') return open($(url).innerHTML, opts);
    const e = open(skeleton, opts);
    try { const html = await request(url); if (!stack.includes(e)) return; e.close(); return open(html, opts); }
    catch (x) { e.close(); toast(errorText(x), 'error'); }
  }
  /** تأكيد إجراء. run تُنفّذ والنافذة مفتوحة، فإن فشلت ظهر الخطأ داخلها. يرجع { text } أو null عند الإلغاء. */
  function confirmBox({ title = 'تأكيد', text = '', ok = 'تأكيد', danger, field, required, run }) {
    return new Promise(done => {
      let result = null;
      const e = open(`<form novalidate><div class="modal-head"><h3>${esc(title)}</h3><button type="button" class="icon-btn" data-close aria-label="إغلاق">${icon('x')}</button></div>
        <div class="modal-body">${text ? `<p>${esc(text).replace(/\n/g, '<br>')}</p>` : ''}${field ? `<div class="field" style="margin-top:14px"><label for="confirm-text">${esc(field)}${required ? ' <span class="req">*</span>' : ''}</label><textarea class="textarea" id="confirm-text" rows="3" maxlength="500" autofocus></textarea></div>` : ''}</div>
        <div class="modal-foot"><button type="button" class="btn" data-close>رجوع</button><button class="btn ${danger ? 'btn-danger' : 'btn-primary'}" ${field ? '' : 'autofocus'}>${esc(ok)}</button></div></form>`, { onClose: () => done(result) });
      const f = $('form', e.el), go = $('.modal-foot .btn:last-child', f), area = $('#confirm-text', f);
      if (required) { const sync = () => { go.disabled = !area.value.trim(); }; area.addEventListener('input', sync); sync(); }
      f.addEventListener('submit', async ev => {
        ev.preventDefault(); ev.stopPropagation(); if (go.disabled || go.hasAttribute('aria-busy')) return;
        const answer = { text: area?.value.trim() || '' };
        if (run) { showError(f, null); busy(go, true); try { answer.value = await run(answer); } catch (x) { if (x.name !== 'AbortError') showError(f, errorText(x)); busy(go, false); return; } }
        result = answer; e.close();
      });
    });
  }

  /* ── النماذج: data-ajax ترسل بلا إعادة تحميل وتعرض الخطأ في مكانه ── */
  function showError(form, message) {
    const host = $('.modal-body', form) || $('[data-errors]', form) || form;
    $('.form-error', form)?.remove(); if (!message) return;
    const d = document.createElement('div'); d.className = 'form-error'; d.setAttribute('role', 'alert'); d.innerHTML = icon('circle-alert') + `<span>${esc(message)}</span>`;
    host.prepend(d); d.scrollIntoView({ block: 'nearest' });
  }
  function clearFields(form) {
    $$('.input-validation-error', form).forEach(i => { i.classList.remove('input-validation-error'); i.removeAttribute('aria-invalid'); });
    $$('.err[data-server]', form).forEach(x => x.remove());
  }
  /** يؤشر الحقول المرفوضة ويكتب رسالة كل حقل تحته داخل mod-field. */
  function markFields(form, e) {
    (e.fields || []).forEach(n => {
      const c = form.elements[n], el = c instanceof RadioNodeList ? c[0] : c; if (!el?.classList) return;
      const shown = el.type === 'hidden' ? $('input[type=text]', el.closest('[data-picker]') || document.createElement('i')) || el : el;
      shown.classList.add('input-validation-error'); shown.setAttribute('aria-invalid', 'true');
      const text = [].concat(e.errors?.[n] || []).join(' '), box = el.closest('.field');
      if (text && box) { const s = document.createElement('span'); s.className = 'err'; s.dataset.server = ''; s.textContent = text; box.append(s); }
    });
  }
  const busy = (b, on) => { if (!b) return; if (on) { b._html = b.innerHTML; b.setAttribute('aria-busy', 'true'); b.insertAdjacentHTML('afterbegin', '<span class="spinner"></span>'); } else if (b._html != null) { b.innerHTML = b._html; b._html = null; b.removeAttribute('aria-busy'); } };
  async function submit(form, button) {
    if (form.dataset.busy) return;
    const c = button?.dataset.confirm != null ? button.dataset : form.dataset;
    const data = new FormData(form); if (button?.name) data.append(button.name, button.value);
    const url = button?.getAttribute('formaction') || form.getAttribute('action') || location.href;
    const send = async () => { try { const r = await request(url, { method: 'POST', body: data }); clearFields(form); showError(form, null); return r; } catch (x) { clearFields(form); markFields(form, x); throw x; } };
    form.dataset.busy = '1'; busy(button, true);
    try {
      let r;
      if (c.confirm != null) {
        const done = await confirmBox({ title: c.confirmTitle, text: c.confirm, ok: c.confirmOk, danger: 'confirmDanger' in c, field: c.confirmField, required: 'confirmRequired' in c, run: a => { if (c.confirmField) data.set(c.confirmName || 'reason', a.text); return send(); } });
        if (!done) return; r = done.value;
      } else r = await send();
      const target = button?.dataset.into || form.dataset.into, host = stack.find(s => s.el.contains(form));
      if (target && typeof r === 'string') { const t = $(target, form) || $(target); t.innerHTML = r; init(t); form.dispatchEvent(new CustomEvent('loaded', { bubbles: true })); t.scrollIntoView({ block: 'nearest', behavior: 'smooth' }); return; }
      // رد HTML يحل محل النافذة، وdata-reload داخله يعيد تحميل الصفحة عند إغلاقها
      if (typeof r === 'string') { host?.close(); const n = open(r, { onClose: () => { if (reload) location.reload(); } }), reload = !!$('[data-reload]', n.el); return; }
      form.dispatchEvent(new CustomEvent('done', { bubbles: true, detail: r }));
      if (r.keep) { toast(r.message); $$('[data-clear]', form).forEach(i => { i.value = ''; }); $('[data-clear]', form)?.focus(); if (host) { host.reload = true; host.dirty = false; } return; }
      if (r.redirect || r.reload) { toastNext(r.message); const here = location.pathname + location.search; if (r.redirect && r.redirect !== here) location.assign(r.redirect); else location.reload(); return; }
      host?.close(); if (r.message) toast(r.message);
    } catch (x) {
      if (x.name === 'AbortError') return;
      if ($('.modal-body,[data-errors]', form)) showError(form, x.errors && $('.err[data-server]', form) ? x.message : errorText(x)); else toast(errorText(x), 'error');
    } finally { delete form.dataset.busy; busy(button, false); }
  }
  document.addEventListener('submit', e => {
    const f = e.target; if (e.defaultPrevented) return;
    if (f.matches('[data-ajax]')) { e.preventDefault(); submit(f, e.submitter); return; }
    if (f.method === 'get') { $$('input,select', f).forEach(i => { if (!i.value && !i.disabled) { i.disabled = true; setTimeout(() => { i.disabled = false; }, 50); } }); return; }
    const name = cfg.csrf?.field || '__RequestVerificationToken';
    if (f.method === 'post' && !f.elements[name] && new URL(f.action, location.href).origin === location.origin) f.insertAdjacentHTML('beforeend', `<input type="hidden" name="${name}" value="${esc(csrf())}">`);
  });

  /** تنزيل ملف مع حالة انشغال ورسالة خطأ مفهومة بدل صفحة بيضاء. */
  async function download(url, button) {
    busy(button, true);
    try {
      const r = await fetchRaw(url), blob = await r.blob(), h = r.headers.get('content-disposition') || '';
      const name = decodeURIComponent((h.match(/filename\*=UTF-8''([^;]+)/i) || h.match(/filename="?([^";]+)"?/i) || [])[1] || 'file');
      const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = name; document.body.append(a); a.click(); a.remove(); setTimeout(() => URL.revokeObjectURL(a.href), 60000);
      toast(/\.xlsx?$/i.test(name) ? 'بدأ تنزيل ملف Excel' : 'بدأ تنزيل الملف');
    } catch (x) { toast(errorText(x), 'error'); } finally { busy(button, false); }
  }

  /* ── النقرات ── */
  const ACTIONS = '[data-modal],[data-close],[data-menu],[data-copy],[data-copy-from],[data-rail],[data-palette],[data-print],[data-reveal],[data-tab],[data-help],[data-tour],[data-theme-toggle],[data-download],[data-notes-read],tr[data-href]';
  document.addEventListener('click', async e => {
    const t = e.target.closest(ACTIONS);
    // أي اختيار من القائمة يغلقها. ما يفتح نافذة يغلقها قبلها، فيرجع التركيز إلى زر القائمة
    if (e.target.closest('.popover[role=menu] .menu-item')) { const f = floats.find(x => x.pop.contains(e.target)); if (f && t && 'modal' in t.dataset) { f.close(); f.anchor.focus?.(); } else if (f) setTimeout(() => f.close(), 0); }
    if (!t) return;
    const d = t.dataset;
    if ('modal' in d) { e.preventDefault(); openUrl(d.modal, { wide: 'wide' in d }); }
    else if ('close' in d) { const s = stack.find(x => x.el.contains(t)); s?.close(); }
    else if ('menu' in d) menu(t);
    else if ('copy' in d || 'copyFrom' in d) { const v = d.copy || $(d.copyFrom)?.textContent || ''; try { await navigator.clipboard.writeText(v.trim()); toast('نُسخ إلى الحافظة'); } catch { toast(copyOld(v.trim()) ? 'نُسخ إلى الحافظة' : 'المتصفح منع النسخ. حدد النص وانسخه يدوياً.', copyOld.ok ? 'ok' : 'error'); } }
    else if ('rail' in d) toggleRail();
    else if ('palette' in d) palette();
    else if ('print' in d) print();
    else if ('reveal' in d) { const i = $('input', t.parentElement), on = i.type === 'password'; i.type = on ? 'text' : 'password'; t.innerHTML = icon(on ? 'eye-off' : 'eye', 17); t.setAttribute('aria-label', on ? 'إخفاء كلمة المرور' : 'إظهار كلمة المرور'); }
    else if ('tab' in d) showTab(t);
    else if ('help' in d) help();
    else if ('tour' in d) { stack.find(x => x.el.contains(t))?.close(); tour(); }
    else if ('themeToggle' in d) theme(document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark');
    else if ('download' in d && !e.ctrlKey && !e.metaKey) { e.preventDefault(); const b = floats.find(f => f.pop.contains(t))?.anchor || t; download(t.href, b); }
    else if ('notesRead' in d) { try { await post(cfg.notifications.readAll); badge(0); loadNotes(t.closest('.popover')); } catch (x) { toast(errorText(x), 'error'); } }
    else if (t.matches('tr[data-href]') && !e.target.closest('a,button,input,label,select')) { if (e.ctrlKey || e.metaKey) window.open(d.href); else location.assign(d.href); }
  });
  /** الحافظة الحديثة تعمل على https فقط؛ هذا للأنظمة الداخلية على http. */
  function copyOld(v) { const a = document.createElement('textarea'); a.value = v; a.style.cssText = 'position:fixed;opacity:0'; document.body.append(a); a.select(); copyOld.ok = false; try { copyOld.ok = document.execCommand('copy'); } catch { /* */ } a.remove(); return copyOld.ok; }

  /* ── التبويبات ── */
  function showTab(b, focus) {
    const box = b.closest('[data-tabs]'), mine = x => x.closest('[data-tabs]') === box;
    $$('[data-tab]', box).filter(mine).forEach(x => { const on = x === b; x.classList.toggle('on', on); x.setAttribute('aria-selected', String(on)); x.tabIndex = on ? 0 : -1; });
    $$('[data-panel]', box).filter(mine).forEach(p => { p.hidden = p.dataset.panel !== b.dataset.tab; if (!p.hidden) lazy(p); });
    if (box.dataset.tabs === 'hash') history.replaceState(null, '', '#' + b.dataset.tab);
    if (focus) b.focus();
    box.dispatchEvent(new CustomEvent('mod:tab', { bubbles: true, detail: { key: b.dataset.tab } }));
  }
  function tabKeys(e) {
    const b = e.target.closest?.('[data-tab]'); if (!b) return;
    const all = $$('[data-tab]', b.parentElement), i = all.indexOf(b), step = rtl(b) ? 1 : -1;
    const n = e.key === 'ArrowLeft' ? i + step : e.key === 'ArrowRight' ? i - step : e.key === 'Home' ? 0 : e.key === 'End' ? all.length - 1 : null;
    if (n === null) return; e.preventDefault(); showTab(all[(n + all.length) % all.length], true);
  }

  /* ── لوحة المفاتيح ── */
  let pendingG = 0;
  document.addEventListener('keydown', e => {
    tabKeys(e); menuKeys(e);
    if ((e.ctrlKey || e.metaKey) && e.code === 'KeyK' && $('[data-palette]')) { e.preventDefault(); palette(); return; }
    if (e.key === 'Escape') {
      if ($('.palette')) { $('.palette').close(); return; }
      if (floats.length) { const f = floats.at(-1); f.close(); f.anchor.focus?.(); return; }
      const s = stack.at(-1); if (s) s.close(); else if ($('#shell.nav-open')) nav(false); return;
    }
    const t = e.target;
    if ((e.key === 'Enter' || e.key === ' ') && t.matches?.('tr[data-href]')) { e.preventDefault(); location.assign(t.dataset.href); return; }
    if (e.defaultPrevented || e.ctrlKey || e.metaKey || e.altKey || t.matches?.('input,textarea,select,[contenteditable]') || stack.length || $('.palette')) return;
    // الحرف حسب موقعه على لوحة المفاتيح، فتعمل الاختصارات واللغة عربية
    const letter = e.code?.startsWith('Key') ? e.code.slice(3).toLowerCase() : '', keys = cfg.hotkeys || {};
    if (e.key === '?' || e.key === '؟') { if ($('#mod-help')) { e.preventDefault(); help(); } }
    else if ((e.key === '/' || e.code === 'Slash' && !e.shiftKey) && $('[data-palette]')) { e.preventDefault(); palette(); }
    else if (Date.now() - pendingG < 1200 && keys.go?.[letter]) { e.preventDefault(); pendingG = 0; location.assign(keys.go[letter]); }
    else if (letter === 'g' && keys.go) pendingG = Date.now();
    else if (letter === 'n' && keys.new) { e.preventDefault(); location.assign(keys.new); }
  });

  /* ── البحث السريع ── */
  /** النظام يسجل محوّلاً لشكل بياناته: ModUi.mappers.units = u => ({ id, code, title, subtitle, url, text, off, tag }). */
  const mappers = {};
  const hits = (list, map) => map && mappers[map] ? list.map(mappers[map]) : list;
  const tag = t => t ? `<span class="tag ${esc(t.tone || '')}">${esc(t.label)}</span>` : '';
  function palette() {
    if ($('.palette')) return;
    const c = cfg.palette || {}, box = document.createElement('div'); box.className = 'palette';
    box.innerHTML = `<div class="palette-box" role="dialog" aria-modal="true" aria-label="البحث السريع"><div class="palette-input">${icon('search', 18)}<input type="text" placeholder="${esc(c.placeholder || 'ابحث')}" aria-label="بحث سريع" autocomplete="off"><span class="spinner" hidden></span><kbd>Esc</kbd></div><div class="palette-list" role="listbox"></div><div class="palette-foot"><span><kbd>↑</kbd> <kbd>↓</kbd> تنقّل</span><span><kbd>Enter</kbd> فتح</span></div></div>`;
    const back = document.activeElement; document.body.append(box);
    const input = $('input', box), list = $('.palette-list', box), wait = $('.spinner', box);
    const pages = $$('.rail-link').map(a => ({ url: a.getAttribute('href'), title: $('span', a).textContent, words: a.dataset.keywords || '', page: true }));
    let items = [], at = 0, ctl;
    box.close = () => { ctl?.abort(); box.remove(); back?.focus?.(); };
    box.addEventListener('mousedown', e => { if (e.target === box) box.close(); });
    const mark = () => { $$('.palette-item', list).forEach((x, i) => { x.classList.toggle('hl', i === at); x.setAttribute('aria-selected', String(i === at)); }); $('.hl', list)?.scrollIntoView({ block: 'nearest' }); };
    const draw = note => { list.innerHTML = items.map(x => `<a class="palette-item" role="option" href="${esc(safe(x.url))}"><span class="code">${x.page ? 'صفحة' : esc(x.code)}</span><span>${esc(x.title)}${x.subtitle ? `<br><small class="muted">${esc(x.subtitle)}</small>` : ''}</span>${tag(x.tag) || '<span></span>'}</a>`).join('') || `<div class="menu-item muted">${esc(note || 'لا نتائج')}</div>`; mark(); };
    list.addEventListener('mousemove', e => { const i = $$('.palette-item', list).indexOf(e.target.closest('.palette-item')); if (i >= 0 && i !== at) { at = i; mark(); } });
    const run = async () => {
      const q = input.value.trim(), found = pages.filter(p => !q || p.title.includes(q) || p.words.includes(q)); at = 0; ctl?.abort();
      if (!q || !c.url) { items = found; draw(); return; }
      const mine = ctl = new AbortController(); wait.hidden = false;
      try { const r = await request(c.url + (c.url.includes('?') ? '&' : '?') + 'q=' + encodeURIComponent(q), { signal: mine.signal }); items = [...hits(r, c.map), ...found]; draw(); }
      catch (x) { if (x.name !== 'AbortError') { items = found; draw(x.message); } } finally { if (mine === ctl) wait.hidden = true; }
    };
    input.addEventListener('input', debounce(run, 160));
    input.addEventListener('keydown', e => {
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); at = Math.max(0, Math.min(at + (e.key === 'ArrowDown' ? 1 : -1), items.length - 1)); mark(); }
      else if (e.key === 'Tab') e.preventDefault();
      else if (e.key === 'Enter') { if (items[at]) location.assign(safe(items[at].url)); else if (c.submit && input.value.trim()) location.assign(c.submit + (c.submit.includes('?') ? '&' : '?') + 'q=' + encodeURIComponent(input.value.trim())); }
    });
    run(); input.focus();
  }

  /* ── منتقي بالبحث ── */
  function picker(box) {
    if (box.dataset.ready) return; box.dataset.ready = '1';
    const hidden = $('input[type=hidden]', box), input = $('input[type=text]', box), pop = $('.popover', box), clear = $('.pick-clear', box), src = box.dataset.src;
    const listId = pop.id ||= 'pick-' + Math.random().toString(36).slice(2, 8); input.setAttribute('aria-controls', listId);
    let items = [], at = -1, ctl;
    const shown = () => floatOf(pop), hide = () => shown()?.close();
    const text = u => u.text ?? u.title;
    const fire = detail => box.dispatchEvent(new CustomEvent('pick', { bubbles: true, detail }));
    const set = (value, label, item = null, quiet = false) => { hidden.value = value ?? ''; input.value = label || ''; clear.hidden = value == null || value === ''; input.setCustomValidity(''); input.classList.remove('input-validation-error'); hide(); if (!quiet) fire({ value: value ?? null, text: label || '', item }); };
    const choose = u => set(u.id, text(u), u);
    const mark = () => { $$('[data-i]', pop).forEach((x, i) => { x.classList.toggle('hl', i === at); x.setAttribute('aria-selected', String(i === at)); }); $('.hl', pop)?.scrollIntoView({ block: 'nearest' }); };
    const draw = () => {
      pop.innerHTML = items.length ? items.map((u, i) => `<button type="button" tabindex="-1" class="pick-row ${u.code == null ? 'no-code' : ''} ${u.off ? 'off' : ''}" role="option" data-i="${i}">${u.code == null ? '' : `<span class="code">${esc(u.code)}</span>`}<span><b>${esc(u.title)}</b>${u.subtitle ? `<small>${esc(u.subtitle)}</small>` : ''}</span>${tag(u.tag)}</button>`).join('') : `<div class="rail-empty">${esc(box.dataset.empty || 'لا توجد نتيجة مطابقة')}</div>`;
      if (shown()) shown().place(); else { float(pop, input, { stretch: true, width: Math.max(input.offsetWidth, 320), onClose: () => input.setAttribute('aria-expanded', 'false') }); input.setAttribute('aria-expanded', 'true'); }
      mark();
    };
    const find = async () => {
      const q = input.value.trim(); ctl?.abort(); if (!q) { hide(); return; }
      ctl = new AbortController();
      try { items = hits(await request(src + (src.includes('?') ? '&' : '?') + 'q=' + encodeURIComponent(q), { signal: ctl.signal }), box.dataset.map); at = items.length ? 0 : -1; if (document.activeElement === input) draw(); }
      catch (x) { if (x.name !== 'AbortError') toast(errorText(x), 'error'); }
    };
    const later = debounce(find, 180);
    input.addEventListener('input', () => { const had = hidden.value; hidden.value = ''; clear.hidden = !input.value; later(); input.setCustomValidity(input.value ? 'اختر من القائمة' : ''); if (had || !input.value) fire({ value: null, text: '', item: null }); });
    input.addEventListener('focus', () => input.select());
    input.addEventListener('keydown', e => {
      if (!shown()) { if (e.key === 'ArrowDown' && input.value) find(); return; }
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); at = Math.max(0, Math.min(at + (e.key === 'ArrowDown' ? 1 : -1), items.length - 1)); mark(); }
      else if (e.key === 'Enter') { e.preventDefault(); if (items[at]) choose(items[at]); }
      else if (e.key === 'Escape') { e.stopPropagation(); hide(); }
      else if (e.key === 'Tab' && items[at] && !hidden.value) choose(items[at]);
    });
    input.addEventListener('blur', () => setTimeout(() => { if (document.activeElement !== input) hide(); }, 150));
    pop.addEventListener('mousedown', e => { e.preventDefault(); const r = e.target.closest('[data-i]'); if (r) choose(items[r.dataset.i]); });
    clear.addEventListener('click', () => { set(null, ''); input.focus(); });
    box.pick = set;
  }

  /* ── الشجرة ── */
  /**
   * tree(el, { nodes | load(id|null), selected, openLevels, limit, indent, codeLast, filter, onSelect(node, row) })
   * العقدة: { id, label, code, count, retired, hasChildren, children, tag, title }. الفروع الكبيرة تُعرض على دفعات (limit).
   */
  function tree(box, o = {}) {
    const limit = o.limit || 200, indent = o.indent || 16, known = new Map();
    let selected = o.selected == null || o.selected === '' ? null : String(o.selected);
    const fetchKids = async id => { const n = id == null ? null : known.get(String(id)); return id == null && o.nodes ? o.nodes : n?.children || (o.load ? await o.load(id) : []); };
    const html = (n, depth, flat) => {
      known.set(String(n.id), n);
      const on = String(n.id) === selected, kids = !flat && (n.children?.length || n.hasChildren), code = n.code == null ? '' : `<span class="code">${esc(n.code)}</span>`;
      return `<div class="tree-row ${n.retired ? 'retired' : ''} ${on ? 'on' : ''}" role="treeitem" tabindex="-1" data-id="${esc(n.id)}" data-depth="${depth}" aria-level="${depth + 1}" ${flat ? 'data-hit="1"' : ''} ${kids ? 'aria-expanded="false"' : ''} aria-selected="${on}" style="padding-inline-start:${8 + depth * indent}px">${kids ? `<button type="button" class="tw" tabindex="-1" aria-label="فتح أو طي">${icon('chevron-left', 13)}</button>` : '<span class="tw"></span>'}${o.codeLast ? '' : code}<span class="nm">${esc(n.label)}${n.tag ? ' ' + tag(n.tag) : ''}${n.note ? `<br><small class="muted">${esc(n.note)}</small>` : ''}</span>${n.count == null || n.count === '' ? '' : `<span class="cnt" ${n.title ? `title="${esc(n.title)}"` : ''}>${esc(n.count)}</span>`}${o.codeLast ? code : ''}</div>`;
    };
    const rows = () => $$('.tree-row', box), row = id => $(`.tree-row[data-id="${CSS.escape(String(id))}"]`, box);
    const focusable = r => { $$('.tree-row[tabindex="0"]', box).forEach(x => { x.tabIndex = -1; }); if (r) r.tabIndex = 0; };
    function insert(list, depth, after) {
      const all = o.filter ? list.filter(o.filter) : list, text = all.slice(0, limit).map(n => html(n, depth)).join('') + (all.length > limit ? `<button type="button" class="tree-row tree-more" tabindex="-1" data-depth="${depth}" style="padding-inline-start:${30 + depth * indent}px">عرض ${format.num(all.length - limit)} أخرى</button>` : '');
      if (after) after.insertAdjacentHTML('afterend', text); else { box.innerHTML = text || '<div class="rail-empty">لا توجد عناصر</div>'; focusable($('.tree-row.on', box) || rows()[0]); }
      if (all.length > limit) { let m = after ? after.nextElementSibling : box.firstElementChild; while (!(m.matches('.tree-more') && +m.dataset.depth === depth)) m = m.nextElementSibling; m.rest = all.slice(limit); }
    }
    async function expand(r) {
      if (r?.getAttribute('aria-expanded') !== 'false') return; r.setAttribute('aria-expanded', 'true');
      try { const list = await fetchKids(r.dataset.id); if (r.isConnected && r.getAttribute('aria-expanded') === 'true' && !(+r.nextElementSibling?.dataset.depth > +r.dataset.depth)) insert(list, +r.dataset.depth + 1, r); }
      catch (x) { r.setAttribute('aria-expanded', 'false'); toast(errorText(x), 'error'); }
    }
    function collapse(r) { r.setAttribute('aria-expanded', 'false'); const d = +r.dataset.depth; while (r.nextElementSibling && +r.nextElementSibling.dataset.depth > d) r.nextElementSibling.remove(); if (!$('.tree-row[tabindex="0"]', box)) focusable(r); }
    const toggle = r => r.getAttribute('aria-expanded') === 'true' ? collapse(r) : expand(r);
    /** يؤشر العقدة دون إطلاق onSelect. */
    function mark(id) { selected = id == null ? null : String(id); $$('.tree-row.on', box).forEach(x => { x.classList.remove('on'); x.setAttribute('aria-selected', 'false'); }); const r = selected && row(selected); if (r) { r.classList.add('on'); r.setAttribute('aria-selected', 'true'); focusable(r); } return r; }
    function select(r) { mark(r.dataset.id); const n = known.get(r.dataset.id); o.onSelect?.(n, r); box.dispatchEvent(new CustomEvent('mod:select', { bubbles: true, detail: n })); }
    const more = b => { const d = +b.dataset.depth, first = b.rest[0]; b.outerHTML = b.rest.map(n => html(n, d)).join(''); const r = row(first.id); focusable(r); r.focus(); };
    async function reload() { insert(await fetchKids(null), 0); }
    /** يفتح المسار من الأعلى حتى العقدة ويُظهرها. path: أرقام من الأعلى للأسفل. */
    async function reveal(path) { for (const id of path.slice(0, -1)) { const r = row(id); if (!r) return; await expand(r); } const r = row(path.at(-1)); if (r) { focusable(r); r.scrollIntoView({ block: 'center' }); } }
    async function openTo(levels) { for (let d = 0; levels < 0 || d < levels; d++) { const next = rows().filter(r => +r.dataset.depth === d && r.getAttribute('aria-expanded') === 'false'); if (!next.length && !rows().some(r => +r.dataset.depth > d)) break; for (const r of next) await expand(r); } }
    const hitsView = list => { box.innerHTML = list.map(n => html(n, 0, true)).join('') || '<div class="rail-empty">لا توجد نتيجة مطابقة</div>'; focusable(rows()[0]); };
    box.addEventListener('click', e => { const m = e.target.closest('.tree-more'); if (m) { more(m); return; } const r = e.target.closest('.tree-row'); if (!r) return; if (e.target.closest('button.tw')) { focusable(r); r.focus(); toggle(r); } else { select(r); if (!r.dataset.hit) expand(r); } });
    box.addEventListener('dblclick', e => { const r = e.target.closest('.tree-row[data-id]'); if (r && !e.target.closest('.tw')) toggle(r); });
    box.addEventListener('keydown', e => {
      const r = e.target.closest('.tree-row'); if (!r) return;
      const all = rows(), i = all.indexOf(r), go = x => { if (x) { focusable(x); x.focus(); } }, state = r.getAttribute('aria-expanded'), inward = rtl(box) ? 'ArrowLeft' : 'ArrowRight', outward = rtl(box) ? 'ArrowRight' : 'ArrowLeft';
      if (e.key === 'ArrowDown') go(all[i + 1]); else if (e.key === 'ArrowUp') go(all[i - 1]); else if (e.key === 'Home') go(all[0]); else if (e.key === 'End') go(all.at(-1));
      else if (e.key === inward) { if (state === 'false') expand(r); else if (state) go(all[i + 1]); }
      else if (e.key === outward) { if (state === 'true') collapse(r); else go(all.slice(0, i).reverse().find(x => +x.dataset.depth < +r.dataset.depth)); }
      else if (e.key === 'Enter' || e.key === ' ') { if (r.matches('.tree-more')) more(r); else select(r); } else return;
      e.preventDefault();
    });
    const ready = reload().then(() => openTo(o.openLevels || 0));
    return { box, ready, reload, reveal, expand, collapse, mark, row, openTo, hits: hitsView, node: id => known.get(String(id)), focusable, get selected() { return selected; } };
  }
  /** <mod-org-tree>: الشجرة المعلنة في الصفحة. */
  function treeTag(box) {
    if (box.tree) return; const d = box.dataset, fill = (u, id) => u.replace('{id}', encodeURIComponent(id ?? ''));
    let ctl;
    box.tree = tree(box, {
      nodes: JSON.parse($('script[type="application/json"]', box)?.textContent || 'null') || undefined, load: d.childrenUrl ? id => request(fill(d.childrenUrl, id)) : undefined,
      selected: d.selected, openLevels: +d.openLevels,
      onSelect: async n => {
        if (d.href) { location.assign(fill(d.href, n.id)); return; } if (!d.cardUrl) return;
        ctl?.abort(); ctl = new AbortController(); const card = $(d.into); card.setAttribute('aria-busy', 'true');
        try { card.innerHTML = await request(fill(d.cardUrl, n.id), { signal: ctl.signal }); init(card); card.removeAttribute('aria-busy'); } catch (x) { if (x.name !== 'AbortError') { card.innerHTML = failed(x); card.removeAttribute('aria-busy'); } }
      }
    });
    box.tree.ready.catch(x => { box.innerHTML = failed(x); });
  }

  /* ── تحميل كسول ── */
  const failed = x => `<div class="banner bad" role="alert">${icon('triangle-alert')}<div style="white-space:pre-line">${esc(errorText(x))}</div></div>`;
  async function lazy(root) {
    for (const el of $$('[data-load]', root).concat(root.matches?.('[data-load]') ? [root] : [])) {
      if (el.closest('[hidden]') || el.dataset.loaded) continue; el.dataset.loaded = '1';
      const load = async first => { const html = await request(el.dataset.load); el.innerHTML = html; init(el); const again = $('[data-again]', el); if (again) setTimeout(() => load(false).catch(() => location.reload()), +again.dataset.again); else if (!first && el.dataset.then === 'reload') location.reload(); };
      load(el.dataset.then !== 'reload').catch(x => { el.innerHTML = failed(x) + '<button type="button" class="btn btn-sm" style="margin-top:8px">إعادة المحاولة</button>'; $('button', el).onclick = () => { delete el.dataset.loaded; lazy(el); }; });
    }
  }

  /* ── ترتيب بالسحب أو بالأسهم ── */
  function reorder(ul) {
    let drag;
    ul.addEventListener('dragstart', e => { drag = e.target.closest('li'); drag.classList.add('drag'); e.dataTransfer.effectAllowed = 'move'; });
    ul.addEventListener('dragover', e => { e.preventDefault(); const li = e.target.closest('li'); if (!li || li === drag || !drag) return; const r = li.getBoundingClientRect(); li[e.clientY > r.top + r.height / 2 ? 'after' : 'before'](drag); });
    ul.addEventListener('dragend', () => { drag?.classList.remove('drag'); drag = null; });
    ul.addEventListener('click', e => { const b = e.target.closest('[data-move]'); if (!b) return; const li = b.closest('li'); if (b.dataset.move === 'up') li.previousElementSibling?.before(li); else li.nextElementSibling?.after(li); b.focus(); });
  }

  /* ── تهيئة أي جزء يدخل الصفحة ── */
  const hooks = [], once = (sel, root, fn) => $$(sel, root).forEach(el => { let s = el._mod ||= new Set(); if (!s.has(fn)) { s.add(fn); fn(el); } });
  const checkAll = all => { const f = all.closest('form,table'), boxes = () => $$('input[data-check]', f); const sync = () => { const c = boxes(), n = c.filter(x => x.checked).length; all.checked = n > 0 && n === c.length; all.indeterminate = n > 0 && n < c.length; $$('[data-count]').forEach(x => { x.textContent = format.num(n); }); $$('[data-needs-check]').forEach(x => { x.disabled = n === 0; }); }; all.addEventListener('change', () => { boxes().forEach(x => { x.checked = all.checked; }); sync(); }); f.addEventListener('change', e => { if (e.target.matches('[data-check]')) sync(); }); sync(); };
  const showWhen = el => { const [n, vals] = el.dataset.showWhen.split('='), f = el.closest('form'); const run = () => { const c = f.elements[n], v = c?.type === 'checkbox' ? String(c.checked) : c?.value, on = vals.split('|').includes(v); el.hidden = !on; $$('input,select,textarea', el).forEach(i => { i.disabled = !on; }); }; f.addEventListener('change', run); run(); };
  const auto = f => { f.addEventListener('change', e => { if (e.target.matches('select,input[type=checkbox],input[type=radio],input[type=date]')) f.requestSubmit(); }); f.addEventListener('pick', () => f.requestSubmit()); };
  const fills = x => x.addEventListener('change', () => { const to = $(x.dataset.fills), v = x.selectedOptions[0]?.dataset.fill; if (to && v) to.value = v; });
  function init(root = document) {
    once('[data-picker]', root, picker); once('[data-tree]', root, treeTag); once('[data-reorder]', root, reorder); once('[data-check-all]', root, checkAll); once('[data-show-when]', root, showWhen); once('form[data-auto]', root, auto); once('select[data-fills]', root, fills);
    once('tr[data-href]', root, r => { r.tabIndex = 0; r.classList.add('clickable'); });
    once('img[data-avatar]', root, i => { const bad = () => i.remove(); if (i.complete && !i.naturalWidth) bad(); else i.addEventListener('error', bad); });
    $$('[data-tabs]', root).forEach(b => {
      const list = $$('[data-tab]', b).filter(x => x.closest('[data-tabs]') === b); list.forEach(x => { x.tabIndex = x.classList.contains('on') ? 0 : -1; });
      if (b.dataset.tabs === 'hash' && location.hash.length > 1) { const t = list.find(x => x.dataset.tab === decodeURIComponent(location.hash.slice(1))); if (t) showTab(t); }
    });
    lazy(root); hooks.forEach(fn => fn(root));
  }
  addEventListener('hashchange', () => { const t = location.hash.length > 1 && $(`[data-tabs="hash"] [data-tab="${CSS.escape(decodeURIComponent(location.hash.slice(1)))}"]`); if (t) showTab(t); });

  /* ── القالب: القائمة والوضع الليلي ── */
  const narrow = () => matchMedia('(max-width:1024px)').matches;
  function nav(on) { const s = $('#shell'); s.classList.toggle('nav-open', on); $('.rail-backdrop')?.remove(); if (on) { const b = document.createElement('div'); b.className = 'rail-backdrop'; b.onclick = () => nav(false); s.append(b); } }
  function toggleRail() { const s = $('#shell'); if (narrow()) nav(!s.classList.contains('nav-open')); else cookie(key('rail'), s.classList.toggle('collapsed') ? '1' : '0'); }
  function theme(t) { document.documentElement.dataset.theme = t; cookie(key('theme'), t); document.dispatchEvent(new CustomEvent('mod:theme', { detail: t })); }
  $$('.rail-label').forEach(b => b.addEventListener('click', () => { const s = b.closest('.rail-section'); b.setAttribute('aria-expanded', String(!s.classList.toggle('closed'))); cookie(key('railclosed'), $$('.rail-section.closed').map(x => x.dataset.key).join('.')); }));
  $('#rail-filter')?.addEventListener('input', e => {
    const q = e.target.value.trim(); let any = false;
    $$('.rail-section').forEach(s => { let n = 0; $$('.rail-link', s).forEach(a => { a.hidden = !!q && !a.textContent.includes(q) && !(a.dataset.keywords || '').includes(q); if (!a.hidden) n++; }); s.hidden = !n; any ||= n > 0; const saved = s._closed ??= s.classList.contains('closed'); s.classList.toggle('closed', !q && saved); if (!q) s._closed = null; });
    $('.rail-scroll .rail-empty').hidden = any;
  });
  $('.rail-link.active')?.scrollIntoView({ block: 'nearest' });

  /* ── المساعدة والجولة ── */
  const help = () => { if ($('#mod-help')) open($('#mod-help').innerHTML); };
  function tour() {
    const e = open($('#mod-tour').innerHTML, { locked: true, onClose: () => store.set('tour', cfg.tour) }), steps = $$('[data-step]', e.el), back = $('[data-tour-back]', e.el), next = $('[data-tour-next]', e.el); let i = 0;
    const show = n => { if (n >= steps.length) { e.close(); return; } i = n; steps.forEach((s, k) => { s.hidden = k !== i; }); $('.modal-head h3', e.el).textContent = `${i + 1} / ${steps.length}`; back.hidden = i === 0; next.textContent = i < steps.length - 1 ? 'التالي' : 'ابدأ العمل'; next.focus(); };
    back.onclick = () => show(i - 1); next.onclick = () => show(i + 1); next.focus();
  }

  /* ── التنبيهات ── */
  const badge = n => { const b = $('[data-notes] .dot'); if (b) { b.hidden = !n; b.textContent = n > 99 ? '99+' : n; } };
  const tones = { danger: 'bad', warning: 'warn', success: 'ok' };
  const readNotes = async () => { const r = await request(cfg.notifications.url), items = Array.isArray(r) ? r : r.items; badge(r.unread ?? items.filter(n => !n.isRead).length); return items; };
  async function loadNotes(pop) {
    const list = $('.notes-list', pop); list.innerHTML = '<div class="menu-item muted"><span class="spinner"></span> جارٍ التحميل…</div>';
    try {
      const items = await readNotes();
      list.innerHTML = items.map((n, i) => `<button type="button" class="menu-item note-item ${n.isRead ? 'read' : ''}" data-i="${i}"><span class="tag ${tones[n.kind] || 'info'} plain"></span><span class="grow"><b>${esc(n.title)}</b>${n.body ? `<small>${esc(n.body)}</small>` : ''}</span><span class="tiny faint nowrap">${format.ago(n.createdAt)}</span></button>`).join('') || '<div class="menu-item muted">لا توجد تنبيهات</div>';
      list.onclick = async e => { const n = items[e.target.closest('[data-i]')?.dataset.i]; if (!n) return; try { if (cfg.notifications.open && !n.isRead) await post(cfg.notifications.open, { id: n.id }); if (n.link) location.assign(safe(n.link)); else loadNotes(pop); } catch (x) { toast(errorText(x), 'error'); } };
    } catch (x) { list.innerHTML = `<div class="menu-item muted">${esc(x.message)}</div>`; }
    floatOf(pop)?.place();
  }
  function live(status) { const text = { live: 'تحديث لحظي', connecting: 'جارٍ الاتصال…', offline: 'تحديث دوري' }[status]; $$('[data-live]').forEach(x => { x.className = 'live-indicator is-' + status; x.title = text; $('.live-label', x).textContent = text; }); }

  /* ── الجلسة: الوقت من ملف الدخول نفسه، مشتركاً بين التبويبات. الخادم يجدد بعد نصف المدة عند أي طلب ── */
  const session = cfg.session && (() => {
    const c = cfg.session; let box;
    const write = left => store.set('session', JSON.stringify({ end: Date.now() + left * 1000, full: c.full })), left = () => { try { return Math.round((JSON.parse(store.get('session')).end - Date.now()) / 1000); } catch { return c.left; } };
    write(c.left);
    const keep = async () => { try { const r = await post(c.keep); write(r.seconds || c.full); } catch (x) { toast(errorText(x), 'error'); } };
    setInterval(() => {
      const n = left();
      if (n <= 0) { location.reload(); return; }
      if (n > c.warn) { if (box) { box.done = true; box.close(); } return; }
      if (!box) {
        const mine = box = open(`<div class="modal-head"><h3>ستنتهي جلستك قريباً</h3></div><div class="modal-body"><div class="row" style="gap:14px">${icon('clock', 34)}<div><div>لم يُسجَّل نشاط منذ مدة. ستنتهي الجلسة خلال <b class="mono" data-left></b> ويُطلب الدخول مجدداً.</div><div class="small muted" style="margin-top:4px">اضغط «متابعة العمل» حتى لا يضيع ما كتبته ولم تحفظه.</div></div></div></div><div class="modal-foot"><button type="button" class="btn" data-out>تسجيل الخروج</button><button type="button" class="btn btn-primary" data-close autofocus>متابعة العمل</button></div>`, { locked: true, onClose: () => { if (box === mine) box = null; if (!mine.done) keep(); } });
        $('[data-out]', box.el).onclick = () => { const f = document.createElement('form'); f.method = 'post'; f.action = c.logout; document.body.append(f); f.requestSubmit(); };
      }
      $('[data-left]', box.el).textContent = `${Math.floor(n / 60)}:${p2(n % 60)}`;
    }, 1000);
    return { touch() { if (left() < c.full / 2) write(c.full); } };
  })();

  /* ── أعطال JavaScript: رقم حادثة للمستخدم وتقرير للخادم ── */
  let lastCrash = 0;
  function crash(error) {
    if (!cfg.errors || Date.now() - lastCrash < 5000) return; lastCrash = Date.now();
    const incidentId = `${cfg.errors.prefix}-` + Array.from(crypto.getRandomValues(new Uint8Array(4)), b => b.toString(16).padStart(2, '0')).join('').toUpperCase();
    post(cfg.errors.url, { incidentId, message: String(error?.message || error).slice(0, 500), stack: String(error?.stack || '').slice(0, 4000), path: location.pathname }).catch(() => {});
    toast(`حدث خطأ غير متوقع وسُجّل. رقم الحادثة: ${incidentId}`, 'error');
  }
  addEventListener('error', e => { if (e.error) crash(e.error); });
  addEventListener('unhandledrejection', e => { if (e.reason?.name !== 'AbortError') crash(e.reason); });

  window.ModUi = {
    $, $$, config: cfg, request, post, download, errorText, toast, toastNext, open, openUrl, confirm: confirmBox, closeModal: () => stack.at(-1)?.close(),
    icon, esc, format, debounce, cookie: (k, v, days) => cookie(key(k), v, days), store, float, tree, mappers, submit, theme, palette, help, live, notifications: badge, init,
    /** يعمل على الصفحة الآن وعلى كل جزء يُحمّل لاحقاً (نافذة، تبويب…). */
    onInit(fn) { hooks.push(fn); if (ready) fn(document); }
  };

  let ready = false;
  $$('[data-toast]').forEach(arm);
  /* ── الرجوع ──
     صفحات هذا التبويب بالترتيب. الصفحة تُعرف بمسارها، فتغيير التصفية يحدّث عنوانها ولا يُعد صفحة جديدة. */
  const backBtn = $('[data-back]');
  if (backBtn) {
    const path = u => new URL(u, location.href).pathname.replace(/(\/index)?\/?$/i, '').toLowerCase();
    const read = () => { try { return JSON.parse(sessionStorage.getItem(key('trail'))) || []; } catch { return []; } };
    const save = t => { try { sessionStorage.setItem(key('trail'), JSON.stringify(t.slice(-40))); } catch { /* */ } };
    const track = back => {
      const t = read(), here = path(location.href);
      if (back && t.length > 1 && path(t[t.length - 2]) === here) t.pop();
      if (t.length && path(t[t.length - 1]) === here) t[t.length - 1] = location.href; else t.push(location.href);
      save(t); backBtn.hidden = t.length < 2;
      if (t.length > 1) backBtn.href = t[t.length - 2];
    };
    // العنوان يتغير داخل الصفحة أحياناً (الشجرة مثلاً)، فيُحفظ آخره عند المغادرة
    addEventListener('pagehide', () => { const t = read(); if (t.length && path(t[t.length - 1]) === path(location.href)) { t[t.length - 1] = location.href; save(t); } });
    addEventListener('pageshow', e => { if (e.persisted) track(true); });
    backBtn.addEventListener('click', e => { if (e.ctrlKey || e.metaKey || e.shiftKey) return; try { sessionStorage.setItem(key('back'), '1'); } catch { /* */ } });
    let went = performance.getEntriesByType('navigation')[0]?.type === 'back_forward';
    try { went = went || sessionStorage.getItem(key('back')) === '1'; sessionStorage.removeItem(key('back')); } catch { /* */ }
    track(went);
  } else if ($('input[type="password"]')) { try { sessionStorage.removeItem(key('trail')); } catch { /* */ } } // دخول مستخدم آخر يبدأ من جديد

  try { const t = sessionStorage.getItem(key('toast')); if (t) { sessionStorage.removeItem(key('toast')); toast(t); } } catch { /* */ }
  // بعد سكربتات النظام (defer) حتى تكون المحوّلات والإضافات مسجلة
  const start = () => { ready = true; init(document); if (cfg.tour && $('#mod-tour') && store.get('tour') !== cfg.tour) tour(); if (cfg.notifications?.poll) setInterval(() => { if (!document.hidden) readNotes().catch(() => {}); }, cfg.notifications.poll * 1000); };
  if (document.readyState === 'complete') start(); else document.addEventListener('DOMContentLoaded', start);
})();

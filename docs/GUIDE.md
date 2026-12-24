# دليل مكتبة MOD-UI MVC

1. [التركيب في نظام](#1-التركيب-في-نظام)
2. [الهيكل العام](#2-الهيكل-العام)
3. [المكونات](#3-المكونات)
4. [النماذج](#4-النماذج)
5. [النوافذ والقوائم](#5-النوافذ-والقوائم)
6. [الشجرة والمنتقي](#6-الشجرة-والمنتقي)
7. [سلوك بلا كتابة JavaScript](#7-سلوك-بلا-كتابة-javascript)
8. [JavaScript: الكائن ModUi](#8-javascript-الكائن-modui)
9. [التصميم والتخصيص](#9-التصميم-والتخصيص)
10. [تحويل نظام قديم](#10-تحويل-نظام-قديم)
11. [تعديل المكتبة وإصدارها](#11-تعديل-المكتبة-وإصدارها)
12. [حل المشاكل](#12-حل-المشاكل)

## 1. التركيب في نظام

**أ. الحزمة.** أضف ملف `nuget.config` بجانب ملف الحل:

```xml
<configuration>
  <packageSources>
    <add key="mod-local" value="packages-local" />
  </packageSources>
</configuration>
```

وأضف السطر إلى مشروع الويب:

```xml
<PackageReference Include="Mod.Ui.Mvc" Version="1.1.0" />
```

ثم من مجلد `MOD-UI-MVC` انسخ الحزمة إلى النظام:

```powershell
node scripts/release.mjs ../اسم-النظام
```

إن كان `.gitignore` يستبعد ملفات `*.nupkg` فأضف إليه `!packages-local/*.nupkg`، حتى يُبنى النظام على أي جهاز.

**ب. `Views/_ViewImports.cshtml`**

```cshtml
@using Mod.Ui
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
@addTagHelper *, Mod.Ui.Mvc
```

**ج. `Views/_ViewStart.cshtml`**

```cshtml
@{ Layout = "_ModLayout"; }
```

**د. `Program.cs`**

```csharp
builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddModUi<AppShell>(o =>
{
    o.SystemName = "نظام الملاك";
    o.StoragePrefix = "malak";                 // مختلف لكل نظام
    o.Favicon = "~/image/logo.png";
    o.Styles.Add("~/css/system.css");
    o.Scripts.Add("~/js/app.js");
});
// …
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapModUi();                                // تمديد الجلسة من التحذير
app.MapDefaultControllerRoute();
```

| الخيار | الافتراضي | المعنى |
|---|---|---|
| `SystemName` | — | يظهر في عنوان تبويب المتصفح |
| `StoragePrefix` | `mod` | بادئة حفظ اختيارات المستخدم. لا تكررها بين نظامين على الخادم نفسه |
| `DefaultTheme` | `System` | `Light` أو `Dark` أو حسب الجهاز |
| `AllowDarkMode` | `true` | `false` يلغي الوضع الليلي وزره |
| `Density` | عادي | `compact` أو `comfortable` |
| `Styles` و`Scripts` | — | ملفات النظام، وتُحمّل بعد ملفات المكتبة |
| `HomeUrl` و`Favicon` | `~/` | رابط الرئيسية وأيقونة التبويب |
| `ErrorReportUrl` | — | عنوان POST يستقبل أعطال JavaScript |
| `IncidentPrefix` | `ERR` | بادئة رقم الحادثة الذي يظهر للمستخدم |

`ErrorReportUrl` يستقبل نموذجاً فيه `incidentId` و`message` و`stack` و`path`. اختصر النصوص قبل تسجيلها. المثال في `HomeController.ClientError` في نظام الارتباطات.

## 2. الهيكل العام

يكتب كل نظام صنفاً واحداً فيه قوائمه ومستخدمه:

```csharp
public sealed class AppShell : IModShellProvider
{
    public Task<ModShell> BuildAsync(HttpContext http)
    {
        var u = http.User;
        return Task.FromResult(new ModShell(new("نظام الملاك", "مديرية التنظيم", "~/image/logo.png"),
        [
            new("main", "العمل اليومي",
                new("~/", "الرئيسية", "house"),
                new("~/Units", "الوحدات", "list-tree", Show: u.IsInRole("Units")) { Keywords = "شجرة ارتباط" })
        ])
        {
            User = new(u.Identity!.Name!, "ضابط تنظيم"),
            UserMenu = [new("تسجيل الخروج", "~/Account/Logout", "log-out", Post: true)],
            Palette = new("ابحث عن وحدة أو صفحة", "اسم وحدة أو رقمها", "~/Units/Search"),
            Session = new("~/Account/Logout"),
            FootText = "إعداد مديرية صنف الحاسبات"
        });
    }
}
```

كل خاصية غير مكتوبة يختفي جزؤها من الواجهة.

| الخاصية | المعنى |
|---|---|
| `Nav` | المجموعات والعناصر. `Show` للصلاحية، `Count` عداد، `Also` مسارات أخرى تُبقي العنصر مفعّلاً، `End` تطابق تام فقط |
| `User` و`UserMenuHeader` و`UserMenu` | المستخدم وقائمته. `Post: true` يرسل نموذجاً محمياً |
| `Palette` | البحث السريع `Ctrl K`. صفحات القائمة ضمن نتائجه دائماً. `SubmitUrl` عند الضغط على Enter بلا نتيجة |
| `Notifications` | التنبيهات. `LoadUrl` يرجع `[ModNotification]`، و`PollSeconds` للتحديث الدوري |
| `Help` | أقسام المساعدة والاختصارات والروابط. تفتح بالمفتاح `?` |
| `Tour` | جولة لأول دخول. غيّر `Key` عند إضافة خطوات لتظهر مرة أخرى |
| `Session` | تحذير قبل انتهاء الجلسة مع زر تمديد. الوقت يُقرأ من ملف الدخول نفسه |
| `Hotkeys` | `G` ثم حرف للانتقال، و`N` للإضافة. تعمل ولوحة المفاتيح عربية |
| `Live` | حالة الاتصال اللحظي |
| `FootText` و`FootVersion` | أسفل القائمة |

**القوالب:** `_ModLayout` للصفحات، و`_ModBare` لصفحة الدخول وما يشبهها (تصميم المكتبة بلا قوائم).

**زر الرجوع** يظهر في الشريط العلوي تلقائياً بعد أول انتقال، ويرجع إلى الصفحة السابقة بفلاترها كما كانت.

**أقسام اختيارية** في `_ModLayout`: ‏`Head`، و`TopbarCenter` وسط الشريط العلوي، و`Banner` تحته، و`Scripts`. إن احتاج النظام إضافة ثابتة، فاعمل `_Layout.cshtml` فيه السطر `Layout = "_ModLayout"` ثم الأقسام المطلوبة.

## 3. المكونات

كل الأيقونات من مجموعة Lucide، تُكتب باسمها. `class` و`id` وأي خاصية أخرى تنتقل إلى العنصر الناتج.

```cshtml
<mod-page-head title="الوحدات" sub="كل الوحدات الفعالة"><a class="btn btn-primary" href="/Units/Create"><mod-icon name="plus" />إضافة</a></mod-page-head>
<mod-page-head model='new ModPageHead("تعديل", null, new ModCrumb("الوحدات", "/Units"))' />
<mod-tag tone="ok">فعال</mod-tag>
<mod-banner tone="warn">توجد 3 فروق بحاجة إلى مراجعة.</mod-banner>
<mod-metrics><mod-metric label="وحدة فعالة" value="85,246" sub="من 85,249" href="/Units" /></mod-metrics>
<mod-empty title="لا توجد وحدات" icon="boxes">جرّب بحثاً آخر.</mod-empty>
<mod-pager model="Model.Pager" />
```

| الوسم | الخصائص |
|---|---|
| `mod-icon` | `name` و`size` (16) |
| `mod-page-head` | `title` و`sub` و`kicker` و`crumbs`، أو `model`. ما بداخله أزرار |
| `mod-tag` | `tone`: ‏ok warn bad info dim solid، و`plain` بلا مربع اللون |
| `mod-banner` | `tone`: ‏info warn bad ok، و`icon` |
| `mod-metric` داخل `mod-metrics` | `label value sub href icon`، و`tone`: ‏alert warn. و`cols` على `mod-metrics` |
| `mod-meter` | `value` من 0 إلى 100 و`label` |
| `mod-empty` | `title icon` |
| `mod-error-block` | `message` |
| `mod-loading` | `label`، و`load` عنوان يُحمّل محتواه بعد ظهور الصفحة |
| `mod-pager` | `model`، أو `page page-size total param`. يحافظ على معاملات البحث |
| `mod-avatar` | `src name size` |
| `mod-secret-box` | `value` مع زر نسخ، لما يظهر مرة واحدة |
| `mod-crash` | `title message icon incident retry-url` لصفحة الخطأ |
| `mod-diff-table` | `lines` من `ModDiffLine`، و`only-changed before-label after-label` |
| `mod-timeline` و`mod-timeline-item` | `range`، و`state`: ‏current future voided. وداخله `mod-timeline-badges` و`mod-timeline-actions` |
| `mod-stage-stepper` | `stages` من `ModStage` و`current` |
| `mod-live` و`mod-brand-mark` | حالة الاتصال، وشعار الجهة |

**التبويبات.** ‏`hash` يحفظ المفتوح في الرابط، و`load` يحمّل عند الفتح، و`href` يجعل التبويب صفحة:

```cshtml
<mod-tabs hash="true" id-base="unit" label="بيانات الوحدة">
    <mod-tab key="info" label="البيانات">…</mod-tab>
    <mod-tab key="history" label="التاريخ" count="@Model.History.Count" load="~/Units/History/5" />
</mod-tabs>
```

**الجداول** بأصناف CSS: ‏`<div class="table-wrap"><table class="t">`. و`tr data-href="/Units/5"` يجعل الصف كله رابطاً بالفأرة وEnter.

**التنسيق من C#:** ‏`ModFormat.Date` و`DateTime` و`Num` و`Bytes` و`Ago` و`Initials`.

## 4. النماذج

```cshtml
<form asp-action="Save" data-ajax novalidate>
    <div data-errors></div>
    <div class="form-grid">
        <mod-field label="اسم الوحدة" required="true" hint="كما في الأمر الإداري"><input asp-for="Name"></mod-field>
        <mod-field label="ملاحظات" class="span-2"><textarea asp-for="Notes"></textarea></mod-field>
    </div>
    <button class="btn btn-primary">حفظ</button>
</form>
```

```csharp
[HttpPost]
public async Task<IActionResult> Save(UnitForm f)
{
    if (!ModelState.IsValid) return this.ModInvalid();                    // كل خطأ تحت حقله
    if (await Exists(f.Name)) return this.ModFail("الاسم مستخدم.", nameof(f.Name));
    await _db.SaveChangesAsync();
    return this.ModDone("حُفظت الوحدة");                                  // رسالة وتحديث الصفحة
}
```

- `ModDone(message, redirect)` ينتقل إلى صفحة. `ModDone(message, stay: true)` يغلق النافذة دون تحديث الصفحة.
- النموذج العادي بلا `data-ajax` يعمل أيضاً، وتظهر أخطاء `ModelState` تحت الحقول. بعد التوجيه استعمل `this.ModToast("حُفظ")`.
- رمز الحماية من الطلبات المزورة يُرسل تلقائياً. أبقِ `AutoValidateAntiforgeryToken` مفعّلاً.
- إن رجع الخادم صفحة جزئية بدل JSON حلّت محل النافذة، أو ظهرت داخل العنصر المكتوب في `data-into`.

## 5. النوافذ والقوائم

زر بخاصية `data-modal` يفتح نافذة محتواها من الخادم:

```cshtml
<button type="button" class="btn" data-modal="/Units/Edit/5">تعديل</button>
```

والعنوان يرجع `PartialView`:

```cshtml
<form asp-action="Save" data-ajax novalidate>
    <mod-modal title="تعديل الوحدة" code="5" wide="true">
        …
        <mod-modal-foot><button type="button" class="btn" data-close>رجوع</button><button class="btn btn-primary">حفظ</button></mod-modal-foot>
    </mod-modal>
</form>
```

لنافذة محتواها في الصفحة نفسها ضعها داخل `<template id="x">` واكتب `data-modal="#x"`.

**إجراء مع تأكيد**، وملاحظة إلزامية عند الحاجة:

```cshtml
<mod-action action="~/Units/Close/5" label="إغلاق" icon="ban" tone="danger" title="إغلاق الوحدة"
            confirm="لن تظهر الوحدة في القوائم." require-comment="true" comment-name="reason" />
```

**قائمة منسدلة وتصدير:**

```cshtml
<mod-menu label="عمليات" icon="ellipsis-vertical">
    <mod-menu-item modal="/Units/Edit/5" icon="pencil">تعديل</mod-menu-item>
    <mod-menu-sep />
    <mod-menu-item post="~/Units/Delete/5" icon="trash-2" danger="true" confirm="حذف الوحدة؟">حذف</mod-menu-item>
</mod-menu>
<mod-export-menu pdf-url="~/Units/Pdf" excel-url="~/Units/Excel" />
```

## 6. الشجرة والمنتقي

**منتقي البحث** بدل القوائم الطويلة:

```cshtml
<mod-field label="الوحدة" required="true"><mod-picker name="UnitNo" src="~/Units/Search" value="@Model.UnitNo" text="@Model.UnitName" /></mod-field>
```

العنوان يستقبل `q` ويرجع `ModHit`:

```csharp
public async Task<IActionResult> Search(string q) =>
    Json((await _units.Find(q)).Select(u => new ModHit(u.No.ToString(), u.Name) { Code = u.No.ToString(), Subtitle = u.Parent }));
```

إن كان العنوان يرجع شكلاً آخر، فسجّل محوّلاً في ملف النظام واكتب `map="units"`:

```js
ModUi.mappers.units = u => ({ id: u.no, code: u.no, title: u.name, subtitle: u.parent, url: '/Units/Details/' + u.no });
```

**الشجرة** من الصفحة أو بالتحميل عند فتح الفرع:

```cshtml
<mod-org-tree nodes="Model.Tree" open-levels="1" href="/Units/{id}" />
<mod-org-tree children-url="~/Units/Children?id={id}" card-url="~/Units/Card/{id}" into="#card" />
```

`children-url` يرجع `[ModTreeNode]`، ويُطلب بلا رقم للجذور. اكتب `HasChildren = true` لما تحته فروع. الفروع الكبيرة تظهر على دفعات. للتحكم الكامل استعمل `ModUi.tree`، ومثاله `wwwroot/js/tree.js` في نظام الارتباطات.

## 7. سلوك بلا كتابة JavaScript

| الخاصية | مكانها | ما تفعله |
|---|---|---|
| `data-modal="url"`، `data-wide` | زر | نافذة |
| `data-close` | داخل نافذة | إغلاق |
| `data-ajax` | نموذج | إرسال بلا إعادة تحميل |
| `data-into="#x"` | نموذج أو زر إرسال | عرض الرد داخل عنصر |
| `data-confirm="نص"` | نموذج أو زر إرسال | تأكيد. ومعها `data-confirm-title` و`-ok` و`-danger` و`-field` و`-name` و`-required` |
| `data-auto` | نموذج تصفية | إرسال عند تغيير أي اختيار |
| `data-download` | رابط | تنزيل مع رسالة عند الخطأ |
| `data-copy="نص"`، `data-copy-from="#x"` | زر | نسخ. يعمل على http أيضاً |
| `data-print` | زر | طباعة |
| `data-reveal` | زر بجانب كلمة المرور | إظهار وإخفاء |
| `data-load="url"` | عنصر | تحميل محتواه من الخادم |
| `data-check-all` مع `data-check` و`data-count` | جدول | تحديد الكل والعدد |
| `data-needs-check` | زر | لا يعمل قبل التحديد |
| `data-show-when="Kind=فوج\|لواء"` | عنصر | يظهر حسب قيمة حقل |
| `data-reorder` مع `data-move="up"` | قائمة | ترتيب بالسحب والأسهم |

## 8. JavaScript: الكائن ModUi

```js
ModUi.onInit(root => { /* يعمل للصفحة ولكل نافذة أو جزء يُحمّل بعدها */ });
const rows = await ModUi.request('/Units/List');           // JSON أو HTML، والخطأ برسالة عربية
await ModUi.post('/Units/Touch/5');
ModUi.toast('تم');  ModUi.toast('تعذر الحفظ', 'error');
const a = await ModUi.confirm({ title: 'حذف', text: 'حذف الوحدة؟', danger: true });   // null عند الإلغاء
ModUi.openUrl('/Units/Edit/5');
ModUi.live('offline');
```

ومنه أيضاً `open` و`closeModal` و`download` و`debounce` و`esc` و`icon` و`format` و`store` و`theme` و`palette` و`tree`.

لأيقونة غير شائعة تستعملها في JavaScript، اكتب في الصفحة `<mod-icons names="satellite,warehouse" />`.

الأحداث: `pick` من المنتقي وفيه `{ value, text, item }`، و`done` من النموذج بعد نجاحه، و`mod:tab` و`mod:theme`.

## 9. التصميم والتخصيص

ملفات النظام تُحمّل بعد المكتبة فتتغلب عليها. لون مختلف لنظام واحد يُكتب في `system.css`:

```css
:root { --accent: #1f4e79; }
[data-theme="dark"] { --accent: #6ba7dd; }
```

استعمل متغيرات الألوان دائماً (`--ink` و`--muted` و`--paper` و`--sheet` و`--rule` و`--accent` و`--signal` و`--danger`) حتى يعمل الوضع الليلي.

أصناف جاهزة: `page`، `sheet` مع `sheet-head` و`sheet-body`، `grid-2`، `grid-4`، `row`، `between`، `stack`، `filters`، `form-grid`، `table-wrap`، `t`، `btn` مع `btn-primary` و`btn-danger` و`btn-ghost` و`btn-sm`، `check`، `note`، `muted`، `small`، `mono`، `code`.

| أريد أن أغيّر | أين |
|---|---|
| شكلاً في نظام واحد | `system.css` داخل النظام |
| شكلاً في كل الأنظمة، React وMVC | `MOD-UI/src/styles` ثم `node scripts/sync.mjs` هنا |
| شكلاً خاصاً بأنظمة MVC | `wwwroot/mod-ui-mvc.css` |
| سلوكاً | `wwwroot/mod-ui.js` |

لا تعدّل `mod-ui.css` مباشرة، فهو ناتج من `sync.mjs`.

## 10. تحويل نظام قديم

النظام القديم يبقى يعمل أثناء التحويل:

1. ركّب الحزمة كما في القسم 1، لكن أبقِ `_ViewStart` على قالبه القديم.
2. اكتب `AppShell.cs` من القائمة القديمة وصلاحياتها.
3. حوّل صفحة واحدة: ضع `Layout = "_ModLayout"` في أولها، وبدّل أجزاءها بوسوم المكتبة وجرّبها.
4. كرر مع باقي الصفحات. لا تحمّل Bootstrap أو CSS القديم في الصفحات المحوّلة، لأن أصنافاً مثل `btn` و`modal` تتعارض.
5. عند اكتمال الصفحات اجعل القالب الجديد في `_ViewStart`، ثم احذف القالب والمكتبات القديمة.

| القديم | الجديد |
|---|---|
| Bootstrap modal | `data-modal` مع `mod-modal` |
| Select2 | `mod-picker` |
| DataTables | `table.t` مع `mod-pager` والبحث من الخادم |
| SweetAlert و`confirm()` | `mod-action` أو `data-confirm` |
| Toastr وTempData | `ModToast` |
| Font Awesome | `mod-icon` |
| `$.ajax` للنماذج | `data-ajax` مع `ModDone` و`ModFail` |

نظام أقدم من .NET 8 يحتاج ترقية قبل استعمال المكتبة.

## 11. تعديل المكتبة وإصدارها

1. عدّل، وجرّب في `playground`.
2. شغّل الاختبارات:

```powershell
dotnet test tests/Mod.Ui.Mvc.Tests
```

```powershell
node tests/browser/gallery.cjs
```

3. ارفع `<Version>` في `src/Mod.Ui.Mvc/Mod.Ui.Mvc.csproj` واكتب التغيير في `CHANGELOG.md`.
4. ابنِ الحزمة وضعها في الأنظمة التي تريد تحديثها فقط:

```powershell
node scripts/release.mjs ../HrSystem
```

5. ابنِ كل نظام حُدّث وجرّبه. النظام الذي لم تذكره يبقى على نسخته.

بعد تغيير التصميم في `MOD-UI` شغّل `node scripts/sync.mjs` أولاً. الاختبارات وأمر الإصدار يتوقفان إن نُسي ذلك.

## 12. حل المشاكل

| المشكلة | السبب والحل |
|---|---|
| الصفحة بلا تصميم والملفات `/_content/…` ترجع 404 | النظام يعمل من مجلد البناء في غير بيئة Development. انشره بـ `dotnet publish`، أو أضف `builder.WebHost.UseStaticWebAssets()` |
| الوسوم `mod-…` تظهر كما هي | سطر `@addTagHelper *, Mod.Ui.Mvc` ناقص من `_ViewImports` |
| مربع مكان الأيقونة | الاسم خطأ، وتجده في خاصية `data-missing-icon` على العنصر |
| `Unable to resolve service IModShellProvider` | استعمل `AddModUi<AppShell>` |
| خطأ 400 عند الحفظ | رمز الحماية مفقود. تأكد أن الصفحة على `_ModLayout` أو `_ModBare` |
| تحذير الجلسة لا يظهر | `app.MapModUi()` ناقص، أو الدخول ليس بملف تعريف له وقت انتهاء |
| اختيارات نظام تظهر في آخر | `StoragePrefix` مكرر |
| التعديل لا يظهر بعد إعادة بناء النسخة نفسها | استعمل `release.mjs`، فهو يحذف النسخة المحفوظة، ثم `dotnet restore` |

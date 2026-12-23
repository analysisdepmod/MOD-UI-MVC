using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;

namespace Mod.Ui;

/// <summary>هوية النظام أعلى القائمة. دون LogoUrl يظهر الشعار الافتراضي بلون Primary.</summary>
public sealed record ModBrand(string Title, string? Subtitle = null, string? LogoUrl = null, string? Primary = null);

/// <summary>عنصر في القائمة الجانبية. Show للصلاحية. Also مسارات أخرى تُبقيه مفعّلاً.</summary>
public sealed record ModNavItem(string Url, string Label, string Icon, bool Show = true, int Count = 0)
{
    public string? Keywords { get; init; }
    /// <summary>يُفعّل عند تطابق المسار تماماً فقط.</summary>
    public bool End { get; init; }
    public IReadOnlyList<string> Also { get; init; } = [];
}

public sealed record ModNavGroup(string Key, string Label, params ModNavItem[] Items);

public sealed record ModUser(string Name, string? Subtitle = null, string? PhotoUrl = null, string? Url = null);

/// <summary>Post = true يرسل نموذجاً محمياً (مثل تسجيل الخروج) بدل رابط.</summary>
public sealed record ModMenuAction(string Label, string Url, string? Icon = null, bool Post = false, bool SeparatorBefore = false);

/// <summary>
/// التنبيهات: LoadUrl يرجع [ModNotification] أو { unread, items }.
/// OpenUrl (اختياري) يستقبل POST مع id عند فتح تنبيه، وReadAllUrl يستقبل POST لتعليم الكل كمقروء.
/// </summary>
public sealed record ModNotifications(int Unread, string LoadUrl, string? ReadAllUrl = null, string? OpenUrl = null, string? ViewAllUrl = null, int PollSeconds = 0);

/// <summary>
/// البحث السريع (Ctrl+K). SearchUrl يستقبل q ويرجع [ModHit]، أو أي شكل آخر مع Map (اسم دالة في ModUi.mappers).
/// صفحات القائمة الجانبية تظهر دائماً ضمن النتائج.
/// </summary>
public sealed record ModPalette(string OmniboxText, string Placeholder, string? SearchUrl = null)
{
    public string? Map { get; init; }
    /// <summary>عند Enter دون نتيجة: ينتقل إليه مع q.</summary>
    public string? SubmitUrl { get; init; }
}

public sealed record ModGuideSection(string Title, string Body);
public sealed record ModShortcut(string Keys, string Label);
public sealed record ModLink(string Label, string Url);

public sealed record ModHelp(IReadOnlyList<ModGuideSection> Guide)
{
    public string Title { get; init; } = "المساعدة";
    /// <summary>تضاف إلى الاختصارات العامة التي يعرضها الهيكل تلقائياً.</summary>
    public IReadOnlyList<ModShortcut> Shortcuts { get; init; } = [];
    public IReadOnlyList<ModLink> Links { get; init; } = [];
}

public sealed record ModTourStep(string Icon, string Title, string Body);

/// <summary>جولة تظهر لأول دخول. Key يتغير عند إضافة خطوات جديدة لتظهر مرة أخرى.</summary>
public sealed record ModTour(string Key, params ModTourStep[] Steps);

/// <summary>تحذير انتهاء الجلسة. الوقت يُقرأ من ملف تعريف الدخول نفسه.</summary>
public sealed record ModSessionWarning(string LogoutUrl, int WarnSeconds = 120);

/// <summary>Goto: حرف إنكليزي ← مسار (G ثم الحرف)؛ ما أُخفي من القائمة بالصلاحية يتوقف اختصاره. NewUrl: الاختصار N.</summary>
public sealed record ModHotkeys(IReadOnlyDictionary<string, string>? Goto = null, string? NewUrl = null);

public enum ModLive { Live, Connecting, Offline }

/// <summary>كل ما يخص النظام في الهيكل العام. المكتبة لا تعرف أي نظام؛ البيانات تأتي من هنا فقط.</summary>
public sealed record ModShell(ModBrand Brand, IReadOnlyList<ModNavGroup> Nav)
{
    public ModUser? User { get; init; }
    /// <summary>محتوى أعلى قائمة المستخدم (الاسم، الوحدة، الصلاحيات…).</summary>
    public IHtmlContent? UserMenuHeader { get; init; }
    public IReadOnlyList<ModMenuAction> UserMenu { get; init; } = [];
    public ModNotifications? Notifications { get; init; }
    public ModPalette? Palette { get; init; }
    public ModHelp? Help { get; init; }
    public ModTour? Tour { get; init; }
    public ModSessionWarning? Session { get; init; }
    public ModHotkeys? Hotkeys { get; init; }
    public ModLive? Live { get; init; }
    public string? FootText { get; init; }
    public string? FootVersion { get; init; }

    /// <summary>العنصر الأقرب للمسار الحالي: الأطول تطابقاً بين العناصر الظاهرة.</summary>
    public ModNavItem? Active(PathString path)
    {
        var at = path.HasValue ? path.Value!.TrimEnd('/') : "";
        ModNavItem? best = null;
        var length = -1;
        foreach (var item in Nav.SelectMany(g => g.Items).Where(i => i.Show))
            foreach (var url in item.Also.Prepend(item.Url))
            {
                var u = url.Split('?', '#')[0].TrimStart('~').TrimEnd('/');
                var hit = at.Equals(u, StringComparison.OrdinalIgnoreCase) || u.Length > 0 && !item.End && at.StartsWith(u + "/", StringComparison.OrdinalIgnoreCase);
                if (hit && u.Length > length) (best, length) = (item, u.Length);
            }
        return best;
    }
}

/// <summary>يكتبه كل نظام مرة واحدة: القوائم حسب الصلاحية، المستخدم، البحث، المساعدة…</summary>
public interface IModShellProvider
{
    Task<ModShell> BuildAsync(HttpContext http);
}

using Microsoft.AspNetCore.Html;
using Mod.Ui;

namespace Playground;

public sealed class GalleryShell : IModShellProvider
{
    public Task<ModShell> BuildAsync(HttpContext http)
    {
        var name = http.User.Identity?.Name;
        return Task.FromResult(new ModShell(new ModBrand("معرض MOD-UI", "مكونات ASP.NET MVC وRazor"),
        [
            new("components", "المكونات",
                new ModNavItem("~/", "الأساسيات", "blocks") { Keywords = "زر وسم مؤشر" },
                new ModNavItem("~/Home/Forms", "النماذج", "text-cursor-input"),
                new ModNavItem("~/Home/Dialogs", "النوافذ والقوائم", "app-window", Count: 3),
                new ModNavItem("~/Home/Data", "البيانات", "table-2", Count: 1200)),
            new("structure", "الهيكل",
                new ModNavItem("~/Home/Tree", "الشجرة", "list-tree"),
                new ModNavItem("~/Home/Hidden", "مخفي بالصلاحية", "lock", Show: false))
        ])
        {
            User = name == null ? new ModUser("زائر", "غير مسجل", Url: "~/Home/Login") : new ModUser(name, "مستخدم تجريبي", "~/no-photo.jpg", "~/"),
            UserMenuHeader = new HtmlContentBuilder().AppendHtml("<b class=\"small\">").Append(name ?? "زائر").AppendHtml("</b><div class=\"tiny muted\">بيانات وهمية للتجربة</div>"),
            UserMenu = name == null ? [new("تسجيل الدخول", "~/Home/Login", "log-in")] : [new("الأساسيات", "~/", "user"), new("تسجيل الخروج", "~/Home/Logout", "log-out", Post: true, SeparatorBefore: true)],
            Notifications = new(Demo.Notes.Count(n => !n.IsRead), "~/Home/Notifications", "~/Home/NotificationsRead", "~/Home/NotificationOpen", "~/Home/Data"),
            Palette = new("ابحث عن وحدة أو صفحة", "اسم وحدة أو رقمها أو اسم صفحة", "~/Home/Search") { SubmitUrl = "~/Home/Data" },
            Help = new([new("البحث السريع", "اضغط Ctrl K من أي صفحة واكتب اسم الوحدة."), new("القائمة الجانبية", "اضغط عنوان القسم لطيه، ويُحفظ اختيارك على جهازك.")]) { Shortcuts = [new("↑ ↓", "التنقل في الشجرة والقوائم")], Links = [new("صفحة البيانات", "~/Home/Data")] },
            Tour = new("v1", new ModTourStep("sparkles", "أهلاً بك", "هذا المعرض يعرض كل مكونات المكتبة."), new ModTourStep("search", "البحث السريع", "Ctrl K من أي مكان."), new ModTourStep("list-tree", "الشجرة", "تتنقل بالأسهم.")),
            Session = new("~/Home/Logout", http.RequestServices.GetRequiredService<IConfiguration>().GetValue("WarnSeconds", 120)),
            Hotkeys = new(new Dictionary<string, string> { ["b"] = "~/Home/Data", ["t"] = "~/Home/Tree" }, "~/Home/Forms"),
            Live = ModLive.Live,
            FootText = "مكتبة MOD-UI",
            FootVersion = "1.0.0"
        });
    }
}

public static class Demo
{
    public static readonly List<ModNotification> Notes =
    [
        new("1", "طلب بانتظار الاعتماد") { Body = "إعادة تنظيم لواء تجريبي", Kind = "warning", CreatedAt = DateTime.UtcNow.AddMinutes(-7), Link = "/Home/Data" },
        new("2", "اكتملت المزامنة") { Kind = "success", CreatedAt = DateTime.UtcNow.AddHours(-3) },
        new("3", "فشل تصدير ملف") { Body = "أعد المحاولة", Kind = "danger", IsRead = true, CreatedAt = DateTime.UtcNow.AddDays(-2) }
    ];
    static readonly string[] Kinds = ["فوج", "سرية", "لواء", "مديرية"];
    public static readonly IReadOnlyList<(int No, string Name, bool Active)> Units = Enumerable.Range(1, 230).Select(i => (1000 + i, $"{Kinds[i % 4]} تجريبي {i}", i % 9 != 0)).ToList();
    public static readonly IReadOnlyList<ModTreeNode> Tree =
    [
        new("1", "القيادة التجريبية") { Code = "100", Count = "5", Children =
        [
            new("2", "الفرقة الأولى") { Code = "110", Count = "2", Children = [new("4", "لواء أ") { Code = "111" }, new("5", "لواء ب <قديم>") { Code = "112", Retired = true, Tag = new("ملغى", "bad") }] },
            new("3", "الفرقة الثانية") { Code = "120", Count = "1", Children = [new("6", "لواء ج") { Code = "121" }] }
        ] }
    ];
}

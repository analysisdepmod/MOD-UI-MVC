using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Mod.Ui;

namespace Playground.Controllers;

public sealed class UnitForm
{
    [Required(ErrorMessage = "اكتب اسم الوحدة."), StringLength(60, MinimumLength = 3, ErrorMessage = "الاسم من 3 إلى 60 حرفاً.")] public string? Name { get; set; }
    [Range(1, 9999, ErrorMessage = "الرقم بين 1 و9999.")] public int? Number { get; set; }
    public string? Kind { get; set; }
    public string? Notes { get; set; }
    public bool Active { get; set; }
    [Required(ErrorMessage = "اختر الارتباط من القائمة.")] public string? Parent { get; set; }
}

public sealed class HomeController : Controller
{
    public IActionResult Index() => View();
    [HttpGet] public IActionResult Forms() => View(new UnitForm { Active = true });
    [HttpPost] public IActionResult Forms(UnitForm f)
    {
        if (!ModelState.IsValid) return View(f);
        this.ModToast("حُفظت الوحدة");
        return RedirectToAction(nameof(Forms));
    }
    [HttpPost] public IActionResult Save(UnitForm f) => ModelState.IsValid ? this.ModDone("حُفظت الوحدة", stay: true) : this.ModInvalid();

    public IActionResult Dialogs() => View();
    public IActionResult Edit(int id) => PartialView("_Edit", id);
    [HttpPost] public IActionResult Close(string reason) => this.ModDone($"أُغلقت. السبب: {reason}", stay: true);
    [HttpPost] public IActionResult CloseFails() => this.ModFail("لا يمكن الإغلاق: توجد وحدات فعالة تحتها.");
    [HttpPost] public IActionResult Toasts() { this.ModToast("رسالة بعد إعادة التوجيه"); this.ModToast("تعذر جزء من العملية", "error"); return RedirectToAction(nameof(Dialogs)); }
    public IActionResult Pdf() => Content("مكان وثيقة PDF", "text/plain; charset=utf-8");
    public IActionResult Excel() => File([1, 2, 3], "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "الوحدات.xlsx");
    public IActionResult Broken() => StatusCode(500);

    public IActionResult Data(int page = 1, string? q = null, string tab = "all")
    {
        var rows = Demo.Units.Where(u => q == null || u.Name.Contains(q) || u.No.ToString().Contains(q)).ToList();
        ViewBag.Tab = tab;
        ViewBag.Pager = new ModPager(page, 10, rows.Count);
        return View(rows.Skip((page - 1) * 10).Take(10).ToList());
    }
    public IActionResult Lazy() => Content("<div class=\"note ok\">وصل هذا المحتوى من الخادم عند فتح التبويب.</div>", "text/html; charset=utf-8");

    public IActionResult Tree() => View();
    public IActionResult Card(string id) => PartialView("_Card", id);
    public IActionResult Children(string? id) => Json(id switch
    {
        null or "" => new[] { Node("a", "التشكيل الأول", 3), Node("b", "التشكيل الكبير", 450) },
        "a" => Enumerable.Range(1, 3).Select(i => Node($"a{i}", $"وحدة أ {i}", 2)).ToArray(),
        "b" => Enumerable.Range(1, 450).Select(i => Node($"b{i}", $"وحدة ب {i}", 0)).ToArray(),
        _ => Enumerable.Range(1, 2).Select(i => Node($"{id}-{i}", $"سرية {id}-{i}", 0)).ToArray()
    });
    static ModTreeNode Node(string id, string label, int kids) => new(id, label) { Code = id, Count = kids > 0 ? ModFormat.Num(kids) : null, HasChildren = kids > 0 };

    public IActionResult Search(string q) => Json(Demo.Units.Where(u => u.Name.Contains(q) || u.No.ToString().StartsWith(q)).Take(12)
        .Select(u => new ModHit(u.No.ToString(), u.Name) { Code = u.No.ToString(), Subtitle = "القيادة التجريبية", Url = Url.Action("Data", new { q = u.No }), Text = $"{u.Name} ({u.No})", Off = !u.Active, Tag = u.Active ? null : new("ملغاة", "bad") }));

    public IActionResult Notifications() => Json(new { unread = Demo.Notes.Count(n => !n.IsRead), items = Demo.Notes });
    [HttpPost] public IActionResult NotificationsRead() { for (var i = 0; i < Demo.Notes.Count; i++) Demo.Notes[i] = Demo.Notes[i] with { IsRead = true }; return Json(new { ok = true }); }
    [HttpPost] public IActionResult NotificationOpen(string id) { var i = Demo.Notes.FindIndex(n => n.Id == id); if (i >= 0) Demo.Notes[i] = Demo.Notes[i] with { IsRead = true }; return Json(new { ok = true }); }
    [HttpPost] public IActionResult ClientError(string incidentId, string message, [FromServices] ILogger<HomeController> log) { log.LogWarning("عطل واجهة {Incident}: {Message}", incidentId, message); return Json(new { ok = true }); }

    [HttpGet] public IActionResult Login(string? returnUrl) => View(model: returnUrl);
    [HttpPost] public async Task<IActionResult> Login()
    {
        await HttpContext.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "مستخدم تجريبي")], "demo")));
        return RedirectToAction(nameof(Index));
    }
    [HttpPost] public async Task<IActionResult> Logout() { await HttpContext.SignOutAsync(); return RedirectToAction(nameof(Login)); }
}

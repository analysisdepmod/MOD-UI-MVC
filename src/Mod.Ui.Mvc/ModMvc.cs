using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Mod.Ui;

/// <summary>الردود التي تفهمها نماذج data-ajax ورسائل الواجهة.</summary>
public static class ModMvc
{
    /// <summary>الطلب من واجهة المكتبة ويحتاج JSON لا صفحة.</summary>
    public static bool IsModFetch(this HttpRequest r) => r.Headers.XRequestedWith == "fetch";

    /// <summary>نجاح: رسالة، ثم انتقال أو إعادة تحميل الصفحة. مع stay تُغلق النافذة وتظهر الرسالة فقط.</summary>
    public static IActionResult ModDone(this ControllerBase c, string message, string? redirect = null, bool stay = false) =>
        new JsonResult(new { ok = true, message, redirect = redirect == null ? null : ModAssets.Resolve(c.HttpContext, redirect), reload = redirect == null && !stay });

    /// <summary>رفض (422) برسالة تظهر داخل النموذج، مع تأشير الحقول.</summary>
    public static IActionResult ModFail(this ControllerBase c, string error, params string[] fields) =>
        new JsonResult(new { error, fields }) { StatusCode = StatusCodes.Status422UnprocessableEntity };

    /// <summary>أخطاء التحقق من ModelState: كل رسالة تحت حقلها.</summary>
    public static IActionResult ModInvalid(this ControllerBase c)
    {
        var bad = c.ModelState.Where(x => x.Value!.Errors.Count > 0).ToDictionary(x => x.Key, x => x.Value!.Errors.Select(e => e.ErrorMessage).Where(m => m.Length > 0).DefaultIfEmpty("القيمة غير صالحة.").ToArray());
        return new JsonResult(new { error = c.ModelState.FirstError(), errors = bad, fields = bad.Keys }) { StatusCode = StatusCodes.Status422UnprocessableEntity };
    }

    public static string FirstError(this ModelStateDictionary m) => m.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(e => e.Length > 0) ?? "تحقق من الحقول.";

    /// <summary>رسالة تظهر في الصفحة التالية بعد إعادة التوجيه. kind: ok | error | info.</summary>
    public static void ModToast(this Controller c, string message, string kind = "ok") => c.TempData[kind] = message;

    /// <summary>نفس الصفحة مع تغيير بعض معاملات الرابط؛ null يحذف المعامل.</summary>
    public static string With(this HttpRequest r, params (string Key, object? Value)[] set)
    {
        var q = r.Query.Where(x => set.All(s => !s.Key.Equals(x.Key, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(x => x.Value.Select(v => KeyValuePair.Create(x.Key, v)))
            .Concat(set.Where(s => s.Value?.ToString() is { Length: > 0 }).Select(s => KeyValuePair.Create(s.Key, s.Value!.ToString())));
        return r.PathBase + r.Path + QueryString.Create(q!).ToString();
    }
}

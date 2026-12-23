using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.WebEncoders;

namespace Mod.Ui;

public enum ModTheme { Light, Dark, System }

public sealed class ModUiOptions
{
    /// <summary>يظهر في عنوان تبويب المتصفح بعد اسم الصفحة.</summary>
    public string SystemName { get; set; } = "";
    /// <summary>بادئة خاصة بكل نظام لحفظ اختيارات المستخدم (الوضع الليلي، طي القائمة…) دون تداخل بين الأنظمة على نفس الخادم.</summary>
    public string StoragePrefix { get; set; } = "mod";
    public ModTheme DefaultTheme { get; set; } = ModTheme.System;
    public bool AllowDarkMode { get; set; } = true;
    public string? Favicon { get; set; }
    public string HomeUrl { get; set; } = "~/";
    /// <summary>ملفات النظام نفسه، تُحمّل بعد ملفات المكتبة فتتغلب عليها. مثال: ~/css/system.css</summary>
    public IList<string> Styles { get; } = new List<string>();
    public IList<string> Scripts { get; } = new List<string>();
    /// <summary>compact أو comfortable؛ null للعادي.</summary>
    public string? Density { get; set; }
    /// <summary>عنوان POST يستقبل أعطال JavaScript: { incidentId, message, stack, path }.</summary>
    public string? ErrorReportUrl { get; set; }
    public string IncidentPrefix { get; set; } = "ERR";
}

public static class ModUiSetup
{
    /// <summary>يسجل المكتبة والهيكل العام للنظام.</summary>
    public static IServiceCollection AddModUi<TShell>(this IServiceCollection services, Action<ModUiOptions> configure) where TShell : class, IModShellProvider
    {
        services.AddScoped<IModShellProvider, TShell>();
        return services.AddModUi(configure);
    }

    /// <summary>المكونات فقط، لنظام يبقى على قالبه القديم مؤقتاً.</summary>
    public static IServiceCollection AddModUi(this IServiceCollection services, Action<ModUiOptions> configure)
    {
        services.AddHttpContextAccessor();
        services.Configure(configure);
        // الحروف العربية تُكتب كما هي بدل &#x…; فتصغر الصفحات؛ ترميز الرموز الخطرة لا يتغير
        services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings ??= new TextEncoderSettings(UnicodeRanges.All));
        return services;
    }

    /// <summary>مسار تمديد الجلسة الذي يستخدمه تحذير انتهاء الجلسة.</summary>
    public static IEndpointConventionBuilder MapModUi(this IEndpointRouteBuilder app) => app.MapPost(ModAssets.KeepAlivePath, async (HttpContext http) =>
    {
        var result = http.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult;
        if (result is not { Succeeded: true, Ticket: { } ticket }) return Results.Unauthorized();
        // طلب من موقع آخر لا يمدد الجلسة
        if (http.Request.Headers.XRequestedWith != "fetch") return Results.BadRequest();
        var (properties, seconds) = (ticket.Properties, ModSession.Lifetime(ticket.Properties));
        properties.IssuedUtc = properties.ExpiresUtc = null;
        await http.SignInAsync(ticket.AuthenticationScheme, ticket.Principal, properties);
        return Results.Ok(new { seconds });
    }).RequireAuthorization();
}

static class ModSession
{
    public static int? Lifetime(AuthenticationProperties p) => p is { IssuedUtc: { } from, ExpiresUtc: { } to } ? (int)(to - from).TotalSeconds : null;

    /// <summary>الثواني المتبقية ومدة الجلسة الكاملة. بعد نصف المدة يجددها الخادم مع هذا الطلب نفسه.</summary>
    public static (int Left, int Full)? Read(HttpContext http)
    {
        var p = http.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Properties;
        if (p == null || Lifetime(p) is not { } full) return null;
        var left = (int)(p.ExpiresUtc!.Value - DateTimeOffset.UtcNow).TotalSeconds;
        return (left < full / 2 && p.AllowRefresh != false ? full : left, full);
    }
}

/// <summary>عناوين ملفات المكتبة، مع رقم البناء لتجاوز النسخة المحفوظة في المتصفح بعد كل تحديث.</summary>
public static class ModAssets
{
    internal const string KeepAlivePath = "/_mod/keep-alive";
    public static string Version { get; } = typeof(ModAssets).Assembly.ManifestModule.ModuleVersionId.ToString("N")[..8];
    static readonly string AppVersion = System.Reflection.Assembly.GetEntryAssembly()?.ManifestModule.ModuleVersionId.ToString("N")[..8] ?? Version;

    public static string Url(HttpContext http, string file) => $"{http.Request.PathBase}/_content/Mod.Ui.Mvc/{file}?v={Version}";

    /// <summary>~/x يصبح مساراً كاملاً حتى إن كان النظام منشوراً داخل مجلد فرعي على IIS.</summary>
    public static string Resolve(HttpContext http, string url) => url.StartsWith("~/") ? http.Request.PathBase + url[1..] : url;

    internal static string Own(HttpContext http, string url)
    {
        var u = Resolve(http, url);
        return u.Contains("//") || u.Contains("v=") ? u : u + (u.Contains('?') ? "&" : "?") + "v=" + AppVersion;
    }

    /// <summary>light أو dark حسب اختيار المستخدم ثم إعداد النظام؛ system يُحسم في المتصفح قبل أول رسم.</summary>
    public static string Theme(HttpContext http, ModUiOptions o)
    {
        if (!o.AllowDarkMode) return "light";
        var chosen = http.Request.Cookies[o.StoragePrefix + ".theme"];
        return chosen is "light" or "dark" ? chosen : o.DefaultTheme.ToString().ToLowerInvariant();
    }
}

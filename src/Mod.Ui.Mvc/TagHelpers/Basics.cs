using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Mod.Ui.TagHelpers;

/// <summary>أساس الوسوم: الأصناف التي يكتبها المطور في class تُضاف ولا تُستبدل.</summary>
public abstract class ModTagHelper : TagHelper
{
    [HtmlAttributeNotBound, ViewContext] public ViewContext View { get; set; } = null!;
    protected HttpContext Http => View.HttpContext;
    protected ModUiOptions Options => Http.RequestServices.GetRequiredService<IOptions<ModUiOptions>>().Value;
    protected string Url(string url) => ModAssets.Resolve(Http, url);

    static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, System.Reflection.PropertyInfo[]> Optional = new();

    /// <summary>Razor يمرر null في خاصية نصية كنص فارغ؛ نرجعها null حتى لا يظهر العنصر الاختياري فارغاً.</summary>
    public override void Init(TagHelperContext context)
    {
        var optional = Optional.GetOrAdd(GetType(), t =>
        {
            var nulls = new System.Reflection.NullabilityInfoContext();
            return t.GetProperties().Where(p => p.PropertyType == typeof(string) && p.CanWrite && nulls.Create(p).WriteState == System.Reflection.NullabilityState.Nullable).ToArray();
        });
        foreach (var p in optional) if (p.GetValue(this) is "") p.SetValue(this, null);
    }

    protected static void Start(TagHelperOutput output, string tag, params string?[] css)
    {
        output.TagName = tag;
        output.TagMode = TagMode.StartTagAndEndTag;
        var all = Build.Css([.. css, output.Attributes["class"]?.Value switch { null => null, IHtmlContent h => Text(h), var v => v.ToString() }]);
        if (all.Length > 0) output.Attributes.SetAttribute("class", all);
    }

    static string Text(IHtmlContent h) { using var w = new StringWriter(); h.WriteTo(w, NullHtmlEncoder.Default); return w.ToString(); }
}

/// <summary>&lt;mod-icon name="search" size="16" /&gt; — كل أيقونات Lucide.</summary>
[HtmlTargetElement("mod-icon", TagStructure = TagStructure.WithoutEndTag)]
public sealed class IconTagHelper : TagHelper
{
    public string Name { get; set; } = "";
    public int Size { get; set; } = 16;
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = null;
        output.Content.SetHtmlContent(ModIcons.Svg(Name, Size, output.Attributes["class"]?.Value?.ToString()));
        output.TagMode = TagMode.StartTagAndEndTag;
    }
}

/// <summary>&lt;mod-icons names="satellite,warehouse" /&gt; يتيح لـ ModUi.icon في JavaScript أيقونات غير موجودة في المجموعة الشائعة.</summary>
[HtmlTargetElement("mod-icons", TagStructure = TagStructure.WithoutEndTag)]
public sealed class IconSetTagHelper : TagHelper
{
    public string Names { get; set; } = "";
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "svg";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("hidden", "hidden");
        foreach (var n in Names.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            if (ModIcons.Body(n) is { } body)
                output.Content.AppendHtml($"<symbol id=\"i-{n}\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\">{body}</symbol>");
    }
}

/// <summary>رأس الصفحة: المسار والعنوان والوصف، وما بداخل الوسم أزرار الإجراءات.</summary>
[HtmlTargetElement("mod-page-head")]
public sealed class PageHeadTagHelper : ModTagHelper
{
    public ModPageHead? Model { get; set; }
    public string? Title { get; set; }
    public string? Sub { get; set; }
    /// <summary>سطر صغير فوق العنوان.</summary>
    public string? Kicker { get; set; }
    public IEnumerable<ModCrumb>? Crumbs { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var actions = await output.GetChildContentAsync();
        Start(output, "div", "page-head");
        var crumbs = (Crumbs ?? Model?.Crumbs ?? []).ToList();
        var h = output.Content.SetHtmlContent("<div class=\"grow\">");
        if (crumbs.Count > 0)
        {
            h.AppendHtml("<nav class=\"crumbs\" aria-label=\"المسار\">");
            for (var i = 0; i < crumbs.Count; i++)
            {
                if (i > 0) h.AppendHtml("<span aria-hidden=\"true\">‹</span>");
                if (crumbs[i].Url is { } url) h.AppendHtml("<a").Attr("href", Url(url)).AppendHtml(">").Append(crumbs[i].Text).AppendHtml("</a>");
                else h.AppendHtml("<span>").Append(crumbs[i].Text).AppendHtml("</span>");
            }
            h.AppendHtml("</nav>");
        }
        if (Kicker != null) h.AppendHtml("<div class=\"kicker\">").Append(Kicker).AppendHtml("</div>");
        h.AppendHtml("<h1>").Append(Title ?? Model?.Title ?? "").AppendHtml("</h1>");
        if ((Sub ?? Model?.Sub) is { } sub) h.AppendHtml("<p class=\"sub\">").Append(sub).AppendHtml("</p>");
        h.AppendHtml("</div>");
        if (!actions.IsEmptyOrWhiteSpace) h.AppendHtml("<div class=\"row wrap\">").AppendHtml(actions).AppendHtml("</div>");
    }
}

/// <summary>وسم حالة. tone: ok warn bad info dim solid، وplain بلا مربع اللون.</summary>
[HtmlTargetElement("mod-tag")]
public sealed class TagTagHelper : ModTagHelper
{
    public string? Tone { get; set; }
    public bool Plain { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output) => Start(output, "span", "tag", Tone, Plain ? "plain" : null);
}

/// <summary>شريط تنبيه داخل الصفحة. tone: info warn bad ok.</summary>
[HtmlTargetElement("mod-banner")]
public sealed class BannerTagHelper : ModTagHelper
{
    public string Tone { get; set; } = "info";
    public string? Icon { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "div", "banner", Tone);
        if (Tone == "bad") output.Attributes.SetAttribute("role", "alert");
        output.PreContent.AppendHtml(ModIcons.Svg(Icon ?? Tone switch { "bad" => "circle-x", "warn" => "triangle-alert", "ok" => "circle-check", _ => "info" })).AppendHtml("<div class=\"grow\">");
        output.PostContent.AppendHtml("</div>");
    }
}

/// <summary>خطأ يحجب العمل داخل صفحة أو نافذة. الأسطر الجديدة في الرسالة تبقى.</summary>
[HtmlTargetElement("mod-error-block", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class ErrorBlockTagHelper : ModTagHelper
{
    public string? Message { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (string.IsNullOrWhiteSpace(Message)) { output.SuppressOutput(); return; }
        Start(output, "div", "banner", "bad");
        output.Attributes.SetAttribute("role", "alert");
        output.Content.SetHtmlContent(ModIcons.Svg("triangle-alert")).AppendHtml("<div style=\"white-space:pre-line\">").Append(Message).AppendHtml("</div>");
    }
}

/// <summary>لا توجد بيانات. ما بداخل الوسم شرح أو زر.</summary>
[HtmlTargetElement("mod-empty")]
public sealed class EmptyTagHelper : ModTagHelper
{
    public string Title { get; set; } = "";
    public string Icon { get; set; } = "inbox";
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "div", "empty-state");
        output.PreContent.AppendHtml(ModIcons.Svg(Icon, 28)).AppendHtml("<b>").Append(Title).AppendHtml("</b>");
    }
}

/// <summary>هيكل تحميل. مع load يُحمّل المحتوى من الخادم بعد ظهور الصفحة ويحل محله.</summary>
[HtmlTargetElement("mod-loading", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class LoadingTagHelper : ModTagHelper
{
    public string? Label { get; set; }
    public string? Load { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "div");
        if (Load != null) output.Attributes.SetAttribute("data-load", Url(Load));
        var h = output.Content.SetHtmlContent("<div class=\"loading-block\" role=\"status\" aria-live=\"polite\">");
        if (Label != null) h.AppendHtml("<div class=\"row muted small\"><span class=\"spinner\"></span> ").Append(Label).AppendHtml("</div>");
        else h.AppendHtml("<span class=\"sr-only\">جارٍ التحميل…</span>");
        h.AppendHtml("<div class=\"loading-skeleton\" aria-hidden=\"true\"><div class=\"skeleton\"></div><div class=\"skeleton\"></div><div class=\"skeleton\"></div><div class=\"skeleton\"></div><div class=\"skeleton\"></div></div></div>");
    }
}

/// <summary>ترقيم الصفحات: يحافظ على كل معاملات البحث في الرابط ويغير رقم الصفحة فقط.</summary>
[HtmlTargetElement("mod-pager", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class PagerTagHelper : ModTagHelper
{
    public ModPager? Model { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public int Total { get; set; }
    /// <summary>اسم معامل الصفحة في الرابط.</summary>
    public string Param { get; set; } = "page";
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var p = Model ?? new ModPager(Page, PageSize, Total);
        Start(output, "div", "pager");
        var h = output.Content.SetHtmlContent("<span>");
        if (p.Total == 0) h.AppendHtml("لا توجد نتائج");
        else h.AppendHtml($"<span class=\"mono\">{ModFormat.Num(p.From)}–{ModFormat.Num(p.To)}</span> من <span class=\"mono\">{ModFormat.Num(p.Total)}</span>");
        h.AppendHtml("</span>");
        if (p.Pages == 1) return;
        h.AppendHtml("<span class=\"row\">");
        if (p.Page > 1) h.AppendHtml("<a class=\"btn btn-sm\" rel=\"prev\"").Attr("href", Http.Request.With((Param, p.Page - 1))).AppendHtml(">").Icon("chevron-right").AppendHtml("السابق</a>");
        h.AppendHtml($"<span>صفحة <span class=\"mono\">{ModFormat.Num(p.Page)}</span> من <span class=\"mono\">{ModFormat.Num(p.Pages)}</span></span>");
        if (p.Page < p.Pages) h.AppendHtml("<a class=\"btn btn-sm\" rel=\"next\"").Attr("href", Http.Request.With((Param, p.Page + 1))).AppendHtml(">التالي").Icon("chevron-left").AppendHtml("</a>");
        h.AppendHtml("</span>");
    }
}

/// <summary>شريط نسبة 0–100: أقل من 50 أحمر، وأقل من 80 كهرماني.</summary>
[HtmlTargetElement("mod-meter", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class MeterTagHelper : ModTagHelper
{
    public int Value { get; set; }
    public string Label { get; set; } = "نسبة الاكتمال";
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var v = Math.Clamp(Value, 0, 100);
        Start(output, "div", "meter");
        output.Attributes.SetAttribute("title", $"{Label} {v}٪");
        output.Content.SetHtmlContent($"<div class=\"{Build.Css("bar", v >= 80 ? null : v >= 50 ? "warn" : "bad")}\"><span style=\"width:{v}%\"></span></div><span class=\"mono muted\">{v}%</span>");
    }
}

/// <summary>مؤشر رقمي. label العنوان، والقيمة value أو ما بداخل الوسم. مع href يصبح رابطاً.</summary>
[HtmlTargetElement("mod-metric")]
public sealed class MetricTagHelper : ModTagHelper
{
    public string Label { get; set; } = "";
    public string? Value { get; set; }
    public string? Sub { get; set; }
    /// <summary>alert أحمر، warn كهرماني.</summary>
    public string? Tone { get; set; }
    public string? Href { get; set; }
    public string? Icon { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, Href == null ? "div" : "a", "metric", Tone);
        if (Href != null) output.Attributes.SetAttribute("href", Url(Href));
        output.PreContent.AppendHtml("<div class=\"k\">").Append(Label).Icon(Icon).AppendHtml("</div><div class=\"v\">").Append(Value ?? "");
        output.PostContent.AppendHtml("</div>");
        if (Sub != null) output.PostContent.AppendHtml("<div class=\"d\">").Append(Sub).AppendHtml("</div>");
    }
}

/// <summary>صف مؤشرات. دون cols يتوزع حسب عرض الشاشة.</summary>
[HtmlTargetElement("mod-metrics")]
public sealed class MetricsTagHelper : ModTagHelper
{
    public int? Cols { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "div", Cols == null ? "metrics" : "grid-4");
        if (Cols is { } n) output.Attributes.SetAttribute("style", $"grid-template-columns:repeat({n},1fr)");
    }
}

/// <summary>صورة المستخدم، أو أول حرفين من اسمه.</summary>
[HtmlTargetElement("mod-avatar", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class AvatarTagHelper : ModTagHelper
{
    public string? Src { get; set; }
    public string? Name { get; set; }
    public int Size { get; set; } = 28;
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "span", "avatar");
        output.Attributes.SetAttribute("style", $"width:{Size}px;height:{Size}px;font-size:{(int)Math.Round(Size * .4)}px");
        output.Attributes.SetAttribute("aria-hidden", "true");
        output.Content.SetContent(ModFormat.Initials(Name));
        // الحروف تبقى تحت الصورة، فإن لم تُحمّل الصورة يحذفها السكربت وتظهر الحروف
        if (Src != null) output.Content.AppendHtml("<img alt=\"\" data-avatar").Attr("src", Url(Src)).AppendHtml(">");
    }
}

/// <summary>شعار الجهة، أو الشعار الافتراضي.</summary>
[HtmlTargetElement("mod-brand-mark", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class BrandMarkTagHelper : ModTagHelper
{
    public ModBrand? Brand { get; set; }
    public int Size { get; set; } = 32;
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = null;
        if (Brand?.LogoUrl is { } logo) output.Content.SetHtmlContent($"<img class=\"brand-logo\" alt=\"\" width=\"{Size}\" height=\"{Size}\"").Attr("src", Url(logo)).AppendHtml(">");
        else output.Content.SetHtmlContent($"<svg class=\"brand-mark\" width=\"{Size}\" height=\"{Size}\" viewBox=\"0 0 32 32\" aria-hidden=\"true\"><rect width=\"32\" height=\"32\" rx=\"6\"").Attr("fill", Brand?.Primary ?? "var(--accent)")
            .AppendHtml("/><path d=\"M8 9h16M8 16h10M8 23h16\" stroke=\"#f4f2ec\" stroke-width=\"2.5\"/><rect x=\"21\" y=\"13.5\" width=\"5\" height=\"5\" fill=\"#d9a441\"/></svg>");
    }
}

/// <summary>حالة التحديث اللحظي. تتغير من JavaScript بـ ModUi.live('offline').</summary>
[HtmlTargetElement("mod-live", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class LiveTagHelper : ModTagHelper
{
    public ModLive Status { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var text = Status switch { ModLive.Live => "تحديث لحظي", ModLive.Connecting => "جارٍ الاتصال…", _ => "تحديث دوري" };
        Start(output, "span", "live-indicator", "is-" + Status.ToString().ToLowerInvariant());
        output.Attributes.SetAttribute("data-live", "");
        output.Attributes.SetAttribute("title", text);
        output.Attributes.SetAttribute("role", "status");
        output.Content.SetHtmlContent("<span class=\"live-dot\" aria-hidden=\"true\"></span><span class=\"live-label\">").Append(text).AppendHtml("</span>");
    }
}

/// <summary>سر يظهر مرة واحدة (كلمة مرور مؤقتة، مفتاح API) مع زر نسخ.</summary>
[HtmlTargetElement("mod-secret-box", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class SecretBoxTagHelper : ModTagHelper
{
    public string Value { get; set; } = "";
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "div", "row");
        output.Content.SetHtmlContent("<div class=\"secret-box grow\">").Append(Value).AppendHtml("</div><button class=\"btn\" type=\"button\" aria-label=\"نسخ\"").Attr("data-copy", Value).AppendHtml(">").Icon("copy").AppendHtml("</button>");
    }
}

/// <summary>شاشة عطل برقم حادثة، لصفحة الخطأ العامة في النظام.</summary>
[HtmlTargetElement("mod-crash")]
public sealed class CrashTagHelper : ModTagHelper
{
    public string Title { get; set; } = "تعذّر عرض هذه الشاشة";
    public string Message { get; set; } = "حدث خطأ غير متوقع وسُجّل تلقائياً. بياناتك محفوظة ولم يتغير شيء.";
    public string? Incident { get; set; }
    public string Icon { get; set; } = "octagon-alert";
    public string? RetryUrl { get; set; }
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var extra = await output.GetChildContentAsync();
        Start(output, "div", "crash");
        output.Attributes.SetAttribute("role", "alert");
        var h = output.Content.SetHtmlContent(ModIcons.Svg(Icon, 34)).AppendHtml("<h2>").Append(Title).AppendHtml("</h2><p>").Append(Message).AppendHtml("</p>");
        if (Incident != null) h.AppendHtml("<p class=\"crash-ref\">رقم الحادثة: <bdi class=\"mono\" dir=\"ltr\">").Append(Incident).AppendHtml("</bdi>. اذكره عند التواصل مع الدعم.</p>");
        h.AppendHtml(extra).AppendHtml("<div class=\"row\" style=\"gap:8px;justify-content:center\">");
        if (RetryUrl != null) h.AppendHtml("<a class=\"btn btn-primary\"").Attr("href", Url(RetryUrl)).AppendHtml(">").Icon("rotate-ccw").AppendHtml("إعادة المحاولة</a>");
        h.AppendHtml("<a class=\"btn\"").Attr("href", Url(Options.HomeUrl)).AppendHtml(">الرئيسية</a></div>");
    }
}

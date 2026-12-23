using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Mod.Ui.TagHelpers;

/// <summary>
/// محتوى نافذة: رأس بعنوان وزر إغلاق، ثم الجسم، ثم mod-modal-foot. تُفتح بـ data-modal="رابط يرجع هذا الجزء"
/// أو data-modal="#معرّف" لوسم template في نفس الصفحة. ضع form حوله عند الحاجة. class وبقية الخصائص تذهب إلى جسم النافذة.
/// </summary>
[HtmlTargetElement("mod-modal")]
public sealed class ModalTagHelper : ModTagHelper
{
    public string Title { get; set; } = "";
    /// <summary>نص صغير بخط ثابت العرض بجانب العنوان (رقم السجل مثلاً).</summary>
    public string? Code { get; set; }
    public bool Wide { get; set; }
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var slots = Slots.Open(context);
        var body = await output.GetChildContentAsync();
        output.TagName = null;
        var h = output.Content.SetHtmlContent("<div class=\"modal-head\"").Attr("data-wide", Wide ? "" : null).AppendHtml("><h3>").Append(Title);
        if (Code != null) h.AppendHtml(" <span class=\"mono muted\">").Append(Code).AppendHtml("</span>");
        h.AppendHtml("</h3><button type=\"button\" class=\"icon-btn\" data-close aria-label=\"إغلاق\">").Icon("x").AppendHtml("</button></div>");
        h.AppendHtml("<div").Attr("class", Build.Css("modal-body", output.Attributes["class"]?.Value?.ToString()));
        foreach (var a in output.Attributes.Where(a => a.Name != "class")) h.Attr(a.Name, a.Value?.ToString() ?? "");
        h.AppendHtml(">").AppendHtml(body).AppendHtml("</div>");
        if (slots["foot"] is { } foot) h.AppendHtml("<div class=\"modal-foot\">").AppendHtml(foot).AppendHtml("</div>");
    }
}

/// <summary>
/// زر إجراء مؤثر: نافذة تأكيد، ملاحظة اختيارية أو إلزامية، ثم إرسال محمي. خطأ الخادم يظهر داخل النافذة نفسها.
/// ما بداخل الوسم حقول مخفية ترسل مع الطلب.
/// </summary>
[HtmlTargetElement("mod-action")]
public sealed class ActionTagHelper : ModTagHelper
{
    public string Action { get; set; } = "";
    public string Label { get; set; } = "";
    public string? Icon { get; set; }
    /// <summary>primary danger signal، ودونها زر عادي.</summary>
    public string? Tone { get; set; }
    public bool Small { get; set; }
    public string Title { get; set; } = "تأكيد";
    public string? Confirm { get; set; }
    public string? ConfirmLabel { get; set; }
    public string? CommentLabel { get; set; }
    public bool RequireComment { get; set; }
    public string CommentName { get; set; } = "reason";
    public bool Disabled { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "form", "inline-form");
        var a = output.Attributes;
        a.SetAttribute("method", "post");
        a.SetAttribute("action", Url(Action));
        a.SetAttribute("data-ajax", "");
        var b = output.PostContent.AppendHtml("<button type=\"submit\"").Attr("class", Build.Css("btn", Small ? "btn-sm" : null, Tone == null ? null : "btn-" + Tone)).Attr("disabled", Disabled ? "" : null);
        var comment = CommentLabel ?? (RequireComment ? "السبب" : null);
        if (Confirm != null || comment != null)
            b.Attr("data-confirm", Confirm ?? "").Attr("data-confirm-title", Title).Attr("data-confirm-ok", ConfirmLabel ?? Label).Attr("data-confirm-danger", Tone == "danger" ? "" : null)
                .Attr("data-confirm-field", comment).Attr("data-confirm-name", comment == null ? null : CommentName).Attr("data-confirm-required", RequireComment ? "" : null);
        b.AppendHtml(">").Icon(Icon).Append(Label).AppendHtml("</button>");
    }
}

sealed class TabsState { public readonly List<(string Key, string Label, string? Icon, string? Count, bool Alert, string? Href, IHtmlContent? Body, string? Load)> Tabs = []; }

/// <summary>تبويبات بنمط WAI-ARIA. hash يحفظ التبويب في الرابط، وhref على التبويب يجعله صفحة مستقلة.</summary>
[HtmlTargetElement("mod-tabs")]
public sealed class TabsTagHelper : ModTagHelper
{
    public string IdBase { get; set; } = "tabs";
    public string? Label { get; set; }
    /// <summary>مفتاح التبويب المفتوح؛ الافتراضي الأول.</summary>
    public string? Value { get; set; }
    public bool Hash { get; set; }
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var s = new TabsState();
        context.Items[typeof(TabsState)] = s;
        await output.GetChildContentAsync();
        Start(output, "div");
        var on = s.Tabs.Any(t => t.Key == Value) ? Value : s.Tabs.FirstOrDefault().Key;
        var links = s.Tabs.Any(t => t.Href != null);
        if (!links) output.Attributes.SetAttribute("data-tabs", Hash ? "hash" : "");
        var h = output.Content.SetHtmlContent(links ? "<nav class=\"tabs\"" : "<div class=\"tabs\" role=\"tablist\"").Attr("aria-label", Label).AppendHtml(">");
        foreach (var t in s.Tabs)
        {
            var me = t.Key == on;
            if (links) h.AppendHtml("<a").Attr("class", me ? "on" : null).Attr("href", Url(t.Href ?? "#")).Attr("aria-current", me ? "page" : null);
            else h.AppendHtml("<button type=\"button\" role=\"tab\"").Attr("id", $"{IdBase}-tab-{t.Key}").Attr("data-tab", t.Key).Attr("aria-controls", $"{IdBase}-panel-{t.Key}")
                .Attr("aria-selected", me ? "true" : "false").Attr("tabindex", me ? "0" : "-1").Attr("class", me ? "on" : null);
            h.AppendHtml(">").Icon(t.Icon, 14).Append(t.Label);
            if (t.Count != null) h.AppendHtml(t.Alert ? "<span class=\"count alert\">" : "<span class=\"count\">").Append(t.Count).AppendHtml("</span>");
            h.AppendHtml(links ? "</a>" : "</button>");
        }
        h.AppendHtml(links ? "</nav>" : "</div>");
        foreach (var t in s.Tabs.Where(t => links ? t.Key == on : true))
        {
            if (links) { if (t.Body != null) h.AppendHtml(t.Body); continue; }
            h.AppendHtml("<div role=\"tabpanel\" class=\"tab-panel\" tabindex=\"0\"").Attr("id", $"{IdBase}-panel-{t.Key}").Attr("data-panel", t.Key).Attr("aria-labelledby", $"{IdBase}-tab-{t.Key}")
                .Attr("data-load", t.Load == null ? null : Url(t.Load)).Attr("hidden", t.Key == on ? null : "").AppendHtml(">");
            if (t.Body != null) h.AppendHtml(t.Body);
            h.AppendHtml("</div>");
        }
    }
}

/// <summary>تبويب داخل mod-tabs. load يحمّل محتواه من الخادم عند فتحه أول مرة.</summary>
[HtmlTargetElement("mod-tab", ParentTag = "mod-tabs")]
public sealed class TabTagHelper : ModTagHelper
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public string? Icon { get; set; }
    public string? Count { get; set; }
    public bool Alert { get; set; }
    public bool Show { get; set; } = true;
    public string? Href { get; set; }
    public string? Load { get; set; }
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        if (Show && context.Items.TryGetValue(typeof(TabsState), out var s))
            ((TabsState)s).Tabs.Add((Key, Label, Icon, Count, Alert, Href, await output.GetChildContentAsync(), Load));
        output.SuppressOutput();
    }
}

/// <summary>زر بقائمة منسدلة تضم mod-menu-item. القائمة تُرسم فوق كل المكونات وتنقلب للأعلى إن ضاق المكان.</summary>
[HtmlTargetElement("mod-menu")]
public sealed class MenuTagHelper : ModTagHelper
{
    public string? Label { get; set; }
    public string? Icon { get; set; }
    /// <summary>أصناف الزر.</summary>
    public string ButtonClass { get; set; } = "btn";
    public int Width { get; set; } = 220;
    public string? AriaLabel { get; set; }
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var items = await output.GetChildContentAsync();
        Start(output, "div", "menu");
        output.Content.SetHtmlContent("<button type=\"button\" data-menu aria-haspopup=\"menu\" aria-expanded=\"false\"").Attr("class", ButtonClass).Attr("aria-label", AriaLabel).AppendHtml(">")
            .Icon(Icon).Append(Label ?? "").AppendHtml(Label == null ? "" : ModIcons.Svg("chevron-down", 14).ToText()).AppendHtml($"</button><div class=\"popover\" role=\"menu\" data-width=\"{Width}\" hidden>").AppendHtml(items).AppendHtml("</div>");
    }
}

/// <summary>عنصر قائمة: href رابط، أو post إرسال محمي (مع confirm)، أو modal نافذة.</summary>
[HtmlTargetElement("mod-menu-item")]
public sealed class MenuItemTagHelper : ModTagHelper
{
    public string? Href { get; set; }
    public string? Post { get; set; }
    public string? Modal { get; set; }
    public string? Icon { get; set; }
    public string? Hint { get; set; }
    public string? Confirm { get; set; }
    public bool Danger { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.PreContent.Icon(Icon).AppendHtml("<span>");
        if (Hint != null) output.PostContent.AppendHtml("<div class=\"tiny muted\">").Append(Hint).AppendHtml("</div>");
        output.PostContent.AppendHtml("</span>");
        Start(output, Href != null ? "a" : "button", "menu-item", Danger ? "danger" : null);
        output.Attributes.SetAttribute("role", "menuitem");
        if (Href != null) { output.Attributes.SetAttribute("href", Url(Href)); return; }
        output.Attributes.SetAttribute("type", Post == null ? "button" : "submit");
        if (Modal != null) output.Attributes.SetAttribute("data-modal", Modal.StartsWith('#') ? Modal : Url(Modal));
        if (Post == null) return;
        if (Confirm != null) { output.Attributes.SetAttribute("data-confirm", Confirm); if (Danger) output.Attributes.SetAttribute("data-confirm-danger", ""); }
        output.PreElement.AppendHtml("<form method=\"post\" data-ajax").Attr("action", Url(Post)).AppendHtml(">");
        output.PostElement.AppendHtml("</form>");
    }
}

[HtmlTargetElement("mod-menu-sep", TagStructure = TagStructure.WithoutEndTag)]
public sealed class MenuSepTagHelper : TagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output) { output.TagName = "div"; output.TagMode = TagMode.StartTagAndEndTag; output.Attributes.SetAttribute("class", "menu-sep"); output.Attributes.SetAttribute("role", "separator"); }
}

/// <summary>زر الطباعة والتصدير الموحد. PDF يفتح في تبويب جديد، وExcel ينزل مع رسالة عند البدء أو الخطأ.</summary>
[HtmlTargetElement("mod-export-menu", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class ExportMenuTagHelper : ModTagHelper
{
    public string? PdfUrl { get; set; }
    public string? ExcelUrl { get; set; }
    public string Label { get; set; } = "طباعة";
    public bool Compact { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (PdfUrl == null && ExcelUrl == null) { output.SuppressOutput(); return; }
        if (PdfUrl == null || ExcelUrl == null)
        {
            Start(output, "a", "btn", "btn-sm", "no-print", Compact ? "btn-ghost" : null);
            output.Attributes.SetAttribute("href", Url(PdfUrl ?? ExcelUrl!));
            if (PdfUrl != null) output.Attributes.SetAttribute("target", "_blank"); else output.Attributes.SetAttribute("data-download", "");
            output.Attributes.SetAttribute("aria-label", Label);
            output.Content.SetHtmlContent(ModIcons.Svg(PdfUrl != null ? "printer" : "file-spreadsheet"));
            if (!Compact) output.Content.Append(Label);
            return;
        }
        Start(output, "div", "menu", "no-print");
        output.Content.SetHtmlContent("<button type=\"button\" class=\"btn btn-sm\" data-menu aria-haspopup=\"menu\" aria-expanded=\"false\">").Icon("printer").Append(Label).Icon("chevron-down", 14)
            .AppendHtml("</button><div class=\"popover\" role=\"menu\" data-width=\"230\" hidden><a role=\"menuitem\" class=\"menu-item\" target=\"_blank\"").Attr("href", Url(PdfUrl)).AppendHtml(">").Icon("file-text")
            .AppendHtml("<span>وثيقة PDF رسمية<div class=\"tiny muted\">للمعاينة والطباعة</div></span></a><a role=\"menuitem\" class=\"menu-item\" data-download").Attr("href", Url(ExcelUrl)).AppendHtml(">").Icon("file-spreadsheet")
            .AppendHtml("<span>تصدير Excel<div class=\"tiny muted\">كل الصفوف للتحليل</div></span></a></div>");
    }
}

static class ContentText
{
    public static string ToText(this IHtmlContent c) { using var w = new StringWriter(); c.WriteTo(w, System.Text.Encodings.Web.HtmlEncoder.Default); return w.ToString(); }
}

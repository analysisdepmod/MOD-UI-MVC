using System.Text.Json;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Mod.Ui.TagHelpers;

/// <summary>جدول قبل/بعد.</summary>
[HtmlTargetElement("mod-diff-table", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class DiffTableTagHelper : ModTagHelper
{
    public IEnumerable<ModDiffLine> Lines { get; set; } = [];
    public bool OnlyChanged { get; set; }
    public string BeforeLabel { get; set; } = "قبل";
    public string AfterLabel { get; set; } = "بعد";
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var rows = Lines.Where(l => !OnlyChanged || l.IsChanged).ToList();
        if (rows.Count == 0)
        {
            Start(output, "div", "empty-state");
            output.Content.SetHtmlContent(ModIcons.Svg("inbox", 28)).AppendHtml("<b>لا فروق</b>");
            return;
        }
        Start(output, "table", "t", "diff");
        var h = output.Content.SetHtmlContent("<thead><tr><th>الحقل</th><th>").Append(BeforeLabel).AppendHtml("</th><th>").Append(AfterLabel).AppendHtml("</th></tr></thead><tbody>");
        foreach (var l in rows)
            h.AppendHtml(l.IsChanged ? "<tr class=\"changed\">" : "<tr>").AppendHtml("<td class=\"label\">").Append(l.Label).AppendHtml("</td><td class=\"before\">").Append(l.Before ?? "—").AppendHtml("</td><td class=\"after\">").Append(l.After ?? "—").AppendHtml("</td></tr>");
        h.AppendHtml("</tbody>");
    }
}

/// <summary>خط زمني عمودي يضم mod-timeline-item.</summary>
[HtmlTargetElement("mod-timeline")]
public sealed class TimelineTagHelper : ModTagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output) => Start(output, "div", "timeline");
}

/// <summary>عنصر زمني. state: current future voided. الأزرار داخل mod-timeline-actions والأوسمة داخل mod-timeline-badges.</summary>
[HtmlTargetElement("mod-timeline-item")]
public sealed class TimelineItemTagHelper : ModTagHelper
{
    public string? State { get; set; }
    /// <summary>الفترة أو التاريخ.</summary>
    public string Range { get; set; } = "";
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var slots = Slots.Open(context);
        var body = await output.GetChildContentAsync();
        Start(output, "article", "tl-item", State);
        var h = output.Content.SetHtmlContent("<div class=\"between\"><div class=\"row wrap\"><span class=\"tl-range\">").Append(Range).AppendHtml("</span>");
        if (slots["badges"] is { } b) h.AppendHtml(b);
        h.AppendHtml("</div>");
        if (slots["actions"] is { } a) h.AppendHtml("<div class=\"row\">").AppendHtml(a).AppendHtml("</div>");
        h.AppendHtml("</div>");
        if (!body.IsEmptyOrWhiteSpace) h.AppendHtml("<div class=\"tl-card\">").AppendHtml(body).AppendHtml("</div>");
    }
}

/// <summary>أجزاء يلتقطها الوسم الأب ويضعها في مكانها (التذييل، الأوسمة، الأزرار).</summary>
sealed class Slots
{
    readonly Dictionary<string, IHtmlContent> _parts = new();
    public IHtmlContent? this[string name] { get => _parts.GetValueOrDefault(name); set => _parts[name] = value!; }
    public static Slots Open(TagHelperContext c) { var s = new Slots(); c.Items[typeof(Slots)] = s; return s; }
    public static Slots? Of(TagHelperContext c) => c.Items.TryGetValue(typeof(Slots), out var s) ? (Slots)s : null;
}

[HtmlTargetElement("mod-timeline-badges", ParentTag = "mod-timeline-item")]
[HtmlTargetElement("mod-timeline-actions", ParentTag = "mod-timeline-item")]
[HtmlTargetElement("mod-modal-foot")]
public sealed class SlotTagHelper : TagHelper
{
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var body = await output.GetChildContentAsync();
        if (Slots.Of(context) is { } slots) slots[context.TagName.Split('-')[^1]] = body;
        output.SuppressOutput();
    }
}

/// <summary>مراحل العمل: يُبرز الحالية وما أُنجز وما بقي. المرحلة ذات Url رابط للتنقل.</summary>
[HtmlTargetElement("mod-stage-stepper", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class StageStepperTagHelper : ModTagHelper
{
    public IReadOnlyList<ModStage> Stages { get; set; } = [];
    public string? Current { get; set; }
    public string Label { get; set; } = "مراحل العمل";
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "ol", "stages");
        output.Attributes.SetAttribute("aria-label", Label);
        var at = Math.Max(0, Stages.ToList().FindIndex(s => s.Key == Current));
        var h = output.Content;
        for (var i = 0; i < Stages.Count; i++)
        {
            var s = Stages[i];
            var state = s.State != ModStageState.Auto ? s.State : i < at ? ModStageState.Done : i == at ? ModStageState.Current : ModStageState.Upcoming;
            var link = s.Url != null && state != ModStageState.Blocked;
            h.AppendHtml($"<li class=\"stage {state.ToString().ToLowerInvariant()}\"><{(link ? "a" : "div")} class=\"stage-btn{(link ? "" : " is-static")}\"")
                .Attr("href", link ? Url(s.Url!) : null).Attr("aria-current", state == ModStageState.Current ? "step" : null)
                .AppendHtml("><span class=\"stage-no\">");
            if (state == ModStageState.Done) h.Icon("check"); else h.Append((i + 1).ToString());
            h.AppendHtml("</span><span class=\"stage-txt\"><b>").Append(s.Label).AppendHtml("</b>");
            if (s.Hint != null) h.AppendHtml("<small>").Append(s.Hint).AppendHtml("</small>");
            h.AppendHtml("</span>");
            if (s.Count > 0) h.AppendHtml($"<span class=\"stage-count\">{s.Count}</span>");
            h.AppendHtml(link ? "</a></li>" : "</div></li>");
        }
    }
}

/// <summary>
/// شجرة هيكل بتنقل كامل بلوحة المفاتيح. العقد من nodes، أو من children-url للهياكل الكبيرة (‎{id} يُستبدل برقم العقدة، وفارغ للأعلى).
/// عند الاختيار: href رابط صفحة، أو card-url مع into لتحميل البطاقة بجانب الشجرة، ويصدر دائماً الحدث mod:select.
/// </summary>
[HtmlTargetElement("mod-org-tree", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class OrgTreeTagHelper : ModTagHelper
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = ModClientConfig.Encoder, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault };
    public IReadOnlyList<ModTreeNode>? Nodes { get; set; }
    public string? ChildrenUrl { get; set; }
    public string? Selected { get; set; }
    /// <summary>المستويات المفتوحة مبدئياً؛ -1 للكل.</summary>
    public int OpenLevels { get; set; } = 1;
    public string? Href { get; set; }
    public string? CardUrl { get; set; }
    public string? Into { get; set; }
    public string Label { get; set; } = "الهيكل التنظيمي";
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "div", "tree");
        var a = output.Attributes;
        a.SetAttribute("role", "tree");
        a.SetAttribute("aria-label", Label);
        a.SetAttribute("data-tree", "");
        a.SetAttribute("data-open-levels", OpenLevels);
        if (Selected != null) a.SetAttribute("data-selected", Selected);
        if (ChildrenUrl != null) a.SetAttribute("data-children-url", Url(ChildrenUrl));
        if (Href != null) a.SetAttribute("data-href", Url(Href));
        if (CardUrl != null) a.SetAttribute("data-card-url", Url(CardUrl));
        if (Into != null) a.SetAttribute("data-into", Into);
        output.Content.Clear();
        // كتلة بيانات لا تُنفّذ، فلا تمنعها سياسة CSP. المرمّز الافتراضي يهرّب < و>
        if (Nodes != null) output.Content.AppendHtml("<script type=\"application/json\">").AppendHtml(JsonSerializer.Serialize(Nodes, Json)).AppendHtml("</script>");
    }
}

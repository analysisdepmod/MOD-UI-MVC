using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Mod.Ui.TagHelpers;

sealed class FieldState
{
    public string? Id, Name;
    public bool Required, HasHint;
    public IReadOnlyList<string> Errors = [];

    /// <summary>يربط العنصر بالحقل ويقرأ أخطاءه من ModelState إن لم تُكتب صراحة.</summary>
    public bool Bind(string id, string? name, Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary state)
    {
        (Id, Name) = (id, name);
        if (Errors.Count == 0 && name != null && state.TryGetValue(name, out var s)) Errors = s.Errors.Select(e => e.ErrorMessage).Where(m => m.Length > 0).ToList();
        return Errors.Count > 0;
    }

    public string? DescribedBy => Errors.Count > 0 ? Id + "-err" : HasHint ? Id + "-hint" : null;
}

/// <summary>
/// حقل نموذج: التسمية والإلزام والتلميح وخطأ التحقق. الخطأ يُقرأ تلقائياً من ModelState باسم العنصر الداخلي،
/// والتسمية والتلميح والخطأ تُربط بالعنصر لقارئ الشاشة.
/// </summary>
[HtmlTargetElement("mod-field")]
public sealed class FieldTagHelper : ModTagHelper
{
    public string? Label { get; set; }
    public bool Required { get; set; }
    public string? Hint { get; set; }
    public string? Error { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var f = new FieldState { Required = Required, HasHint = Hint != null, Errors = Error == null ? [] : [Error] };
        context.Items[typeof(FieldState)] = f;
        var body = await output.GetChildContentAsync();
        Start(output, "div", "field");
        var h = output.Content.SetHtmlContent("<label").Attr("for", f.Id).AppendHtml(">").Append(Label ?? "");
        if (f.Required) h.AppendHtml("<span class=\"req\" aria-hidden=\"true\">*</span>");
        h.AppendHtml("</label>").AppendHtml(body);
        if (f.Errors.Count > 0) h.AppendHtml("<span class=\"err\" role=\"alert\"").Attr("id", f.Id + "-err").AppendHtml(">").Append(string.Join(' ', f.Errors)).AppendHtml("</span>");
        else if (Hint != null) h.AppendHtml("<span class=\"hint\"").Attr("id", f.Id + "-hint").AppendHtml(">").Append(Hint).AppendHtml("</span>");
    }
}

/// <summary>العنصر داخل mod-field: يأخذ الصنف والمعرّف وخصائص الوصول تلقائياً.</summary>
[HtmlTargetElement("input", ParentTag = "mod-field")]
[HtmlTargetElement("select", ParentTag = "mod-field")]
[HtmlTargetElement("textarea", ParentTag = "mod-field")]
public sealed class FieldControlTagHelper : ModTagHelper
{
    public override int Order => 1000; // بعد asp-for

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!context.Items.TryGetValue(typeof(FieldState), out var o) || o is not FieldState f || f.Id != null) return;
        string? Read(string n) => output.Attributes[n]?.Value switch { null => null, IHtmlContent h => Raw(h), var v => v.ToString() };
        var type = Read("type");
        if (type is "hidden") return;
        var name = Read("name");
        var bad = f.Bind(Read("id") is { Length: > 0 } id ? id : "f-" + (name is { Length: > 0 } ? name.Replace('.', '_').Replace('[', '_').Replace(']', '_') : context.UniqueId), name, View.ViewData.ModelState);
        output.Attributes.SetAttribute("id", f.Id);
        if (output.Attributes.ContainsName("required")) f.Required = true;
        else if (f.Required && type is not ("checkbox" or "radio")) output.Attributes.SetAttribute("aria-required", "true");
        if (type is not ("checkbox" or "radio" or "range" or "color"))
        {
            var css = Read("class");
            var own = output.TagName == "input" ? "input" : output.TagName;
            if (css == null || !css.Split(' ').Contains(own)) css = Build.Css(own, css);
            output.Attributes.SetAttribute("class", Build.Css(css, bad ? "invalid" : null));
        }
        if (bad) output.Attributes.SetAttribute("aria-invalid", "true");
        if (f.DescribedBy is { } by) output.Attributes.SetAttribute("aria-describedby", Build.Css(Read("aria-describedby"), by));
    }

    static string Raw(IHtmlContent h) { using var w = new StringWriter(); h.WriteTo(w, NullHtmlEncoder.Default); return w.ToString(); }
}

/// <summary>حقل اختيار بالبحث (وحدة، شخص، ترميز…). src يستقبل q ويرجع [ModHit]؛ القيمة المرسلة هي Id.</summary>
[HtmlTargetElement("mod-picker", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class PickerTagHelper : ModTagHelper
{
    public string Name { get; set; } = "";
    public string Src { get; set; } = "";
    public string? Value { get; set; }
    public string? Text { get; set; }
    public string Placeholder { get; set; } = "ابحث بالاسم أو الرقم";
    public string EmptyText { get; set; } = "لا توجد نتيجة مطابقة";
    public string? Map { get; set; }
    public bool Required { get; set; }
    public bool Autofocus { get; set; }
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        Start(output, "div", "combo", "picker");
        output.Attributes.SetAttribute("data-picker", "");
        output.Attributes.SetAttribute("data-src", Url(Src));
        output.Attributes.SetAttribute("data-empty", EmptyText);
        if (Map != null) output.Attributes.SetAttribute("data-map", Map);
        var id = context.AllAttributes["id"] == null ? Name : Name + "-text";
        var aria = output.Attributes["aria-label"]?.Value?.ToString();
        output.Attributes.RemoveAll("aria-label");
        var field = context.Items.TryGetValue(typeof(FieldState), out var o) && o is FieldState { Id: null } f ? f : null;
        var bad = field?.Bind(id, Name, View.ViewData.ModelState) == true;
        output.Content.SetHtmlContent("<input type=\"hidden\"").Attr("name", Name).Attr("value", Value).AppendHtml("><input class=\"input" + (bad ? " invalid" : "") + "\" type=\"text\" autocomplete=\"off\" role=\"combobox\" aria-expanded=\"false\" aria-autocomplete=\"list\"")
            .Attr("id", id).Attr("aria-label", aria).Attr("placeholder", Placeholder).Attr("value", Text).Attr("required", Required ? "" : null).Attr("autofocus", Autofocus ? "" : null).Attr("aria-invalid", bad ? "true" : null).Attr("aria-describedby", field?.DescribedBy)
            .AppendHtml("><button type=\"button\" class=\"pick-clear\" aria-label=\"مسح\"").Attr("hidden", string.IsNullOrEmpty(Value) ? "" : null).AppendHtml(">").Icon("x", 14)
            .AppendHtml("</button><div class=\"popover\" role=\"listbox\" hidden></div>");
    }
}

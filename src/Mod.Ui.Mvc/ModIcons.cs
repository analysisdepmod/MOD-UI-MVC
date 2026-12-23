using System.Collections.Frozen;
using Microsoft.AspNetCore.Html;

namespace Mod.Ui;

/// <summary>أيقونات Lucide كلها (نفس مجموعة lucide-react) تُرسم داخل الصفحة مباشرة.</summary>
public static class ModIcons
{
    static readonly Lazy<FrozenDictionary<string, string>> All = new(Load);

    static FrozenDictionary<string, string> Load()
    {
        using var stream = typeof(ModIcons).Assembly.GetManifestResourceStream("mod-icons")!;
        using var reader = new StreamReader(stream);
        var map = new Dictionary<string, string>(1800);
        while (reader.ReadLine() is { } line)
            if (line.IndexOf('\t') is > 0 and var i) map[line[..i]] = line[(i + 1)..];
        return map.ToFrozenDictionary();
    }

    public static IReadOnlyCollection<string> Names => All.Value.Keys;
    public static bool Exists(string name) => All.Value.ContainsKey(name);

    /// <summary>اسم غير معروف يُرسم علامة استفهام مع data-missing-icon ليُكتشف بسهولة.</summary>
    public static IHtmlContent Svg(string name, int size = 16, string? css = null)
    {
        var known = All.Value.TryGetValue(name, out var body);
        return new HtmlContentBuilder()
            .AppendHtml($"<svg width=\"{size}\" height=\"{size}\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"")
            .Attr("class", css).Attr("data-missing-icon", known ? null : name)
            .AppendHtml(">").AppendHtml(known ? body! : All.Value["circle-help"]).AppendHtml("</svg>");
    }

    /// <summary>محتوى الأيقونة وحده، لتعريفها كرمز يستخدمه JavaScript.</summary>
    internal static string? Body(string name) => All.Value.GetValueOrDefault(name);
}

static class Build
{
    /// <summary>خاصية HTML مرمّزة؛ لا تُكتب إن كانت القيمة null.</summary>
    public static IHtmlContentBuilder Attr(this IHtmlContentBuilder b, string name, string? value) =>
        value == null ? b : b.AppendHtml($" {name}=\"").Append(value).AppendHtml("\"");

    public static IHtmlContentBuilder Icon(this IHtmlContentBuilder b, string? name, int size = 16) =>
        string.IsNullOrEmpty(name) ? b : b.AppendHtml(ModIcons.Svg(name, size));

    public static string Css(params string?[] parts) => string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p)));
}

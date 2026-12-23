using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Mod.Ui;

/// <summary>ما يحتاجه mod-ui.js من الخادم، ككتلة JSON لا تُنفّذ (متوافقة مع CSP بلا unsafe-inline).</summary>
public static class ModClientConfig
{
    /// <summary>العربية كما هي، مع تهريب وسوم HTML دائماً.</summary>
    internal static readonly System.Text.Encodings.Web.JavaScriptEncoder Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All);
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = Encoder, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static IHtmlContent Render(HttpContext http, ModShell? shell = null)
    {
        var o = http.RequestServices.GetRequiredService<IOptions<ModUiOptions>>().Value;
        var csrf = http.RequestServices.GetService<IAntiforgery>()?.GetAndStoreTokens(http);
        string? U(string? url) => url == null ? null : ModAssets.Resolve(http, url);
        var session = shell?.Session == null ? null : ModSession.Read(http);
        var config = new
        {
            @base = http.Request.PathBase.Value ?? "",
            icons = ModAssets.Url(http, "icons.svg"),
            prefix = o.StoragePrefix,
            csrf = csrf == null ? null : new { header = csrf.HeaderName, field = csrf.FormFieldName, token = csrf.RequestToken },
            errors = o.ErrorReportUrl == null ? null : new { url = U(o.ErrorReportUrl), prefix = o.IncidentPrefix },
            palette = shell?.Palette is not { } p ? null : new { placeholder = p.Placeholder, url = U(p.SearchUrl), map = p.Map, submit = U(p.SubmitUrl) },
            notifications = shell?.Notifications is not { } n ? null : new { url = U(n.LoadUrl), open = U(n.OpenUrl), readAll = U(n.ReadAllUrl), all = U(n.ViewAllUrl), poll = n.PollSeconds },
            hotkeys = shell?.Hotkeys is not { } k ? null : new { go = k.Goto?.Where(x => shell.Nav.SelectMany(g => g.Items).Where(i => i.Url == x.Value).All(i => i.Show)).ToDictionary(x => x.Key.ToLowerInvariant(), x => U(x.Value)), @new = U(k.NewUrl) },
            tour = shell?.Tour?.Key,
            session = session is not { } s ? null : new { left = s.Left, full = s.Full, warn = shell!.Session!.WarnSeconds, keep = U("~" + ModAssets.KeepAlivePath), logout = U(shell.Session.LogoutUrl) }
        };
        return new HtmlString($"<script type=\"application/json\" id=\"mod-config\">{JsonSerializer.Serialize(config, Json)}</script>");
    }
}

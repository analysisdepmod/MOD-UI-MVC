using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Mod.Ui.Tests;

/// <summary>صفحات المعرض كما يستلمها المتصفح.</summary>
public class PageTests(WebApplicationFactory<Program> app) : IClassFixture<WebApplicationFactory<Program>>
{
    HttpClient Client(WebApplicationFactory<Program>? a = null) => (a ?? app).CreateClient(new() { AllowAutoRedirect = false });
    async Task<string> Get(string url, HttpClient? c = null) { var r = await (c ?? Client()).GetAsync(url); Assert.Equal(HttpStatusCode.OK, r.StatusCode); return await r.Content.ReadAsStringAsync(); }
    static string Token(string html) => JsonDocument.Parse(Regex.Match(html, "id=\"mod-config\">(.*?)</script>").Groups[1].Value).RootElement.GetProperty("csrf").GetProperty("token").GetString()!;
    static async Task<HttpResponseMessage> Post(HttpClient c, string page, string url, params (string, string)[] form)
    {
        var token = Token(await c.GetStringAsync(page));
        var m = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(form.Append(("__RequestVerificationToken", token)).Select(x => KeyValuePair.Create(x.Item1, x.Item2))) };
        m.Headers.Add("X-Requested-With", "fetch");
        return await c.SendAsync(m);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Forms")]
    [InlineData("/Home/Dialogs")]
    [InlineData("/Home/Data?page=3")]
    [InlineData("/Home/Tree")]
    [InlineData("/Home/Login")]
    public async Task PageIsCompleteAndCspSafe(string url)
    {
        var html = await Get(url);
        Assert.DoesNotMatch("<mod-|</mod-", html);
        Assert.DoesNotContain("data-missing-icon", html);
        Assert.DoesNotMatch(" on(click|change|submit|load)=", html);
        Assert.All(Regex.Matches(html, "<script(?![^>]*(src=|application/json))"), m => Assert.Fail(m.Value));
        var ids = Regex.Matches(Regex.Replace(html, "<template.*?</template>", "", RegexOptions.Singleline), " id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        if (!url.Contains("Forms")) Assert.Empty(ids.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key));
        foreach (Match m in Regex.Matches(html, "(?:src|href)=\"(/_content/[^\"]+)\"")) Assert.Equal(HttpStatusCode.OK, (await Client().GetAsync(m.Groups[1].Value)).StatusCode);
    }

    [Fact]
    public async Task ShellShowsAllowedItemsAndMarksTheCurrentOne()
    {
        var html = await Get("/Home/Data");
        Assert.DoesNotContain("مخفي بالصلاحية", html);
        Assert.Matches("class=\"rail-link active\" href=\"/Home/Data\"[^>]*aria-current=\"page\"", html);
        Assert.Contains("999&#x2B;", html);
        Assert.Contains("id=\"mod-help\"", html);
        Assert.Contains("id=\"mod-tour\"", html);
        Assert.Contains("<title>البيانات — معرض المكونات</title>", html);
    }

    [Fact]
    public async Task WorksInsideAVirtualDirectory()
    {
        var html = await Get("/hr/Home/Data", Client(app.WithWebHostBuilder(b => b.UseSetting("PathBase", "/hr"))));
        Assert.All(Regex.Matches(html, "(?:src|href|action)=\"(/[^\"]*)\"").Select(m => m.Groups[1].Value), u => Assert.StartsWith("/hr", u));
        Assert.Contains("\"base\":\"/hr\"", html);
    }

    [Fact]
    public async Task FieldLinksLabelHintAndServerError()
    {
        var c = Client();
        Assert.Matches("<label for=\"Name\">اسم الوحدة<span class=\"req\"", await Get("/Home/Forms", c));
        var r = await Post(c, "/Home/Forms", "/Home/Forms", ("Name", "ab"), ("Number", "0"));
        var html = await r.Content.ReadAsStringAsync();
        var plain = html[html.IndexOf("id=\"plain\"")..];
        var input = Regex.Match(plain, "<input[^>]*name=\"Name\"[^>]*>").Value;
        Assert.Contains("aria-invalid=\"true\"", input);
        Assert.Contains("aria-describedby=\"Name-err\"", input);
        Assert.Matches("class=\"[^\"]*input[^\"]*invalid", input);
        Assert.Contains("value=\"ab\"", input);
        Assert.Contains("id=\"Name-err\">الاسم من 3 إلى 60 حرفاً.</span>", plain);
        Assert.Contains("id=\"Number-err\"", plain);
        Assert.Contains("اختر الارتباط من القائمة.", plain);
    }

    [Fact]
    public async Task AjaxResultsHaveTheAgreedShape()
    {
        var c = Client();
        var bad = await Post(c, "/Home/Forms", "/Home/Save", ("Name", ""));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        var j = await bad.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("اكتب اسم الوحدة.", j.GetProperty("errors").GetProperty("Name")[0].GetString());
        Assert.Contains("Name", j.GetProperty("fields").EnumerateArray().Select(x => x.GetString()));
        var ok = await (await Post(c, "/Home/Forms", "/Home/Save", ("Name", "وحدة"), ("Parent", "1"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(ok.GetProperty("reload").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsync("/Home/Save", new FormUrlEncodedContent([]))).StatusCode);
    }

    [Fact]
    public async Task TextIsEncodedEverywhere()
    {
        var html = await Get("/Home/Data?q=" + Uri.EscapeDataString("\"><script>alert(1)</script>"));
        Assert.DoesNotContain("<script>alert", html);
        var tree = await Get("/Home/Tree");
        Assert.DoesNotContain("<قديم>", tree);
        Assert.Contains("لواء ب", JsonDocument.Parse(Regex.Match(tree, "id=\"static\"[^>]*><script type=\"application/json\">(.*?)</script>").Groups[1].Value).RootElement.ToString());
    }

    [Fact]
    public async Task PagerKeepsTheFilterAndHidesEdges()
    {
        var first = await Get("/Home/Data?q=" + Uri.EscapeDataString("فوج"));
        Assert.DoesNotContain("rel=\"prev\"", first);
        Assert.Matches("rel=\"next\" href=\"/Home/Data\\?q=[^\"]+&amp;page=2\"", first);
        Assert.Contains("لا توجد نتائج", await Get("/Home/Data?q=zzz"));
        Assert.DoesNotContain("rel=\"next\"", await Get("/Home/Data?page=23"));
    }

    [Fact]
    public async Task NullTextLeavesNoEmptyParts()
    {
        var html = await Get("/");
        Assert.Single(Regex.Matches(html, "crash-ref"));
        Assert.Contains("<div class=\"metric\"><div class=\"k\">بلا شرح</div><div class=\"v\">1</div></div>", html);
    }

    [Fact]
    public async Task TabsStagesAndDiff()
    {
        var html = await Get("/Home/Data");
        Assert.Matches("role=\"tab\" id=\"unit-tab-diff\"[^>]*aria-controls=\"unit-panel-diff\" aria-selected=\"true\" tabindex=\"0\"", html);
        Assert.Matches("id=\"unit-panel-lazy\"[^>]*data-load=\"/Home/Lazy\" hidden", html);
        Assert.DoesNotContain("unit-tab-secret", html);
        Assert.Matches("<a class=\"on\" href=\"/Home/Data\" aria-current=\"page\"", html);
        Assert.Matches("stage done.*stage current.*aria-current=\"step\".*stage upcoming\"><a.*stage blocked\"><div", Regex.Replace(html, "\\s+", " "));
        Assert.Equal(2, Regex.Matches(html, "<tr class=\"changed\">").Count);
        Assert.Contains("لا فروق", html);
    }

    [Fact]
    public async Task ModalFragmentPutsFootOutsideBody()
    {
        var html = Regex.Replace(await Get("/Home/Edit/7"), "\\s+", " ");
        Assert.Matches("<form.*<div class=\"modal-head\" data-wide=\"\"><h3>تعديل الوحدة <span class=\"mono muted\">7</span>.*<div class=\"modal-body\">.*</div><div class=\"modal-foot\">.*</form>", html);
    }

    [Fact]
    public async Task KeepAliveNeedsLoginAndOurHeader()
    {
        var c = Client();
        Assert.Equal(HttpStatusCode.Redirect, (await Post(c, "/", "/_mod/keep-alive")).StatusCode);
        Assert.DoesNotContain("\"session\"", await Get("/", c));
        await Post(c, "/Home/Login", "/Home/Login");
        var html = await Get("/", c);
        Assert.Matches("\"session\":\\{\"left\":1[78]\\d\\d,\"full\":1800,\"warn\":120", html);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsync("/_mod/keep-alive", null)).StatusCode);
        var r = await Post(c, "/", "/_mod/keep-alive");
        Assert.Equal(1800, (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("seconds").GetInt32());
        Assert.True(r.Headers.Contains("Set-Cookie"));
    }
}

using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Mod.Ui;

namespace Mod.Ui.Tests;

public class CoreTests
{
    static ModShell Shell(params ModNavItem[] items) => new(new("x"), [new("g", "g", items)]);
    static readonly ModShell Nav = Shell(new("/", "الرئيسية", "house"), new("/Units", "الوحدات", "x"), new("/Units/All", "الجدول", "x"), new("~/UnitTypes", "الأنواع", "x"),
        new("/Secret", "سري", "x", Show: false), new("/Codes", "التراميز", "x") { Also = ["/Colors"] }, new("/History", "السجل", "x") { End = true });

    [Theory]
    [InlineData("/", "الرئيسية")]
    [InlineData("/Units", "الوحدات")]
    [InlineData("/units/details/5", "الوحدات")]
    [InlineData("/Units/All/", "الجدول")]
    [InlineData("/UnitTypes/Edit", "الأنواع")]
    [InlineData("/Colors/Edit/1", "التراميز")]
    [InlineData("/History", "السجل")]
    [InlineData("/History/Batch", null)]
    [InlineData("/Secret", null)]
    [InlineData("/Other", null)]
    public void ActiveItemIsTheLongestVisibleMatch(string path, string? label) => Assert.Equal(label, Nav.Active(path)?.Label);

    [Theory]
    [InlineData(1, 50, 0, 1, 0, 0)]
    [InlineData(1, 50, 50, 1, 1, 50)]
    [InlineData(2, 50, 51, 2, 51, 51)]
    [InlineData(1, 100, int.MaxValue, 21474837, 1, 100)]
    public void Pager(int page, int size, int total, int pages, int from, int to)
    {
        var p = new ModPager(page, size, total);
        Assert.Equal((pages, from, to), (p.Pages, p.From, p.To));
    }

    [Fact]
    public void DiffTreatsEmptyAndNullAsEqual()
    {
        Assert.False(new ModDiffLine("", null, "").IsChanged);
        Assert.True(new ModDiffLine("", "أ", "ب").IsChanged);
        Assert.False(new ModDiffLine("", "أ", "ب", false).IsChanged);
    }

    [Fact]
    public void Format()
    {
        Assert.Equal("أع", ModFormat.Initials("  أحمد علي حسين"));
        Assert.Equal("؟", ModFormat.Initials(null));
        Assert.Equal("1,284", ModFormat.Num(1284));
        Assert.Equal("—", ModFormat.Num((long?)null));
        Assert.Equal("2.3 MB", ModFormat.Bytes(2400000));
        Assert.Equal("2026/12/03", ModFormat.Date(new DateOnly(2026, 12, 3)));
        Assert.Equal("قبل 5 د", ModFormat.Ago(DateTime.UtcNow.AddMinutes(-5)));
        Assert.Equal("قبل 5 د", ModFormat.Ago(DateTime.Now.AddMinutes(-5)));
        Assert.Equal("الآن", ModFormat.Ago(DateTime.UtcNow));
    }

    [Fact]
    public void WithKeepsOtherParametersAndPathBase()
    {
        var http = new DefaultHttpContext();
        http.Request.PathBase = "/hr"; http.Request.Path = "/Units";
        http.Request.QueryString = new("?q=a%26b&type=1&type=2&page=3");
        Assert.Equal("/hr/Units?q=a%26b&type=1&type=2&page=4", http.Request.With(("page", 4)));
        Assert.Equal("/hr/Units?q=a%26b&page=3", http.Request.With(("type", null)));
        Assert.Equal("/hr/x", ModAssets.Resolve(http, "~/x"));
        Assert.Equal("/x", ModAssets.Resolve(http, "/x"));
    }

    [Fact]
    public void ThemeFollowsUserThenSystem()
    {
        var http = new DefaultHttpContext();
        var o = new ModUiOptions { StoragePrefix = "s" };
        Assert.Equal("system", ModAssets.Theme(http, o));
        http.Request.Headers.Cookie = "s.theme=dark";
        Assert.Equal("dark", ModAssets.Theme(http, o));
        o.AllowDarkMode = false;
        Assert.Equal("light", ModAssets.Theme(http, o));
        http.Request.Headers.Cookie = "s.theme=\"><script>";
        o.AllowDarkMode = true;
        Assert.Equal("system", ModAssets.Theme(http, o));
    }

    [Fact]
    public void Icons()
    {
        string Html(string n) { using var w = new StringWriter(); ModIcons.Svg(n).WriteTo(w, HtmlEncoder.Default); return w.ToString(); }
        Assert.True(ModIcons.Names.Count > 1500);
        Assert.Contains("<path", Html("house"));
        Assert.DoesNotContain("data-missing-icon", Html("house"));
        Assert.Contains("data-missing-icon=\"x&quot;y\"", Html("x\"y"));
    }

    [Fact]
    public void FirstErrorHasAFallback()
    {
        var m = new ModelStateDictionary();
        Assert.Equal("تحقق من الحقول.", m.FirstError());
        m.AddModelError("a", "خطأ");
        Assert.Equal("خطأ", m.FirstError());
    }
}

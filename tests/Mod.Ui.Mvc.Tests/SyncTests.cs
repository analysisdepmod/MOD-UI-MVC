using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Mod.Ui.Tests;

/// <summary>التصميم يجب أن يبقى مطابقاً لمكتبة React. يعمل عندما يكون مجلد MOD-UI بجانب هذه المكتبة.</summary>
public class SyncTests
{
    static string Root([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));
    static string Lib => Path.Combine(Root(), "src", "Mod.Ui.Mvc");

    [Fact]
    public void StylesMatchTheReactLibrary()
    {
        var styles = Path.Combine(Root(), "..", "MOD-UI", "src", "styles");
        if (!Directory.Exists(styles)) return;
        string N(string f) => File.ReadAllText(f).Replace("\r\n", "\n").Trim('\uFEFF').Trim();
        var ours = N(Path.Combine(Lib, "wwwroot", "mod-ui.css"));
        Assert.All(Directory.GetFiles(styles, "*.css").Where(f => !f.EndsWith("index.css")), f => Assert.True(ours.Contains(N(f)), $"{Path.GetFileName(f)} تغير في MOD-UI: شغّل node scripts/sync.mjs"));
    }

    [Fact]
    public void ScriptUsesOnlySpriteIcons()
    {
        var sprite = Regex.Matches(File.ReadAllText(Path.Combine(Lib, "wwwroot", "icons.svg")), "symbol id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        var js = File.ReadAllText(Path.Combine(Lib, "wwwroot", "mod-ui.js"));
        var used = Regex.Matches(js, @"icon\(([^;`]*?)\)").SelectMany(m => Regex.Matches(m.Groups[1].Value, "'([a-z][a-z0-9-]+)'").Select(x => x.Groups[1].Value)).Where(n => n is not ("error" or "info")).Distinct().ToList();
        Assert.NotEmpty(used);
        Assert.All(used, n => Assert.Contains(n, sprite));
    }
}

namespace Mod.Ui;

public sealed record ModCrumb(string Text, string? Url = null);

/// <summary>رأس صفحة جاهز لـ mod-page-head.</summary>
public sealed record ModPageHead(string Title, string? Sub = null, params ModCrumb[] Crumbs);

/// <summary>ترقيم الصفحات.</summary>
public sealed record ModPager(int Page, int Size, int Total)
{
    public int Pages => Math.Max(1, (int)(((long)Total + Size - 1) / Size));
    public int From => Total == 0 ? 0 : (Page - 1) * Size + 1;
    public int To => (int)Math.Min((long)Page * Size, Total);
}

/// <summary>سطر مقارنة قبل/بعد. إن لم يُحدد Changed يُحسب من اختلاف القيمتين.</summary>
public sealed record ModDiffLine(string Label, string? Before, string? After, bool? Changed = null)
{
    public bool IsChanged => Changed ?? !string.Equals(Before ?? "", After ?? "", StringComparison.Ordinal);
}

public enum ModStageState { Auto, Done, Current, Upcoming, Blocked }

/// <summary>مرحلة عمل. Url يجعلها رابطاً للتنقل.</summary>
public sealed record ModStage(string Key, string Label, string? Hint = null, int Count = 0, ModStageState State = ModStageState.Auto, string? Url = null);

public sealed record ModTagInfo(string Label, string? Tone = null);

/// <summary>عقدة شجرة. HasChildren مع children-url يحمّل الأبناء عند الفتح.</summary>
public sealed record ModTreeNode(string Id, string Label)
{
    public string? Code { get; init; }
    public string? Count { get; init; }
    public bool Retired { get; init; }
    public bool HasChildren { get; init; }
    public ModTagInfo? Tag { get; init; }
    public IReadOnlyList<ModTreeNode>? Children { get; init; }
}

/// <summary>نتيجة بحث: تُستخدم في البحث السريع (Url) وفي mod-picker (Id وText).</summary>
public sealed record ModHit(string Id, string Title)
{
    public string? Code { get; init; }
    public string? Subtitle { get; init; }
    public string? Url { get; init; }
    public ModTagInfo? Tag { get; init; }
    /// <summary>ما يظهر في الحقل بعد الاختيار؛ الافتراضي العنوان.</summary>
    public string? Text { get; init; }
    /// <summary>عنصر موقوف: يظهر مشطوباً.</summary>
    public bool Off { get; init; }
}

/// <summary>Kind: danger | warning | success | info.</summary>
public sealed record ModNotification(string Id, string Title)
{
    public string? Body { get; init; }
    public string? Kind { get; init; }
    public bool IsRead { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? Link { get; init; }
}

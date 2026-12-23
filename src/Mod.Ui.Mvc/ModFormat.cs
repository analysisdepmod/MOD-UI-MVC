using System.Globalization;

namespace Mod.Ui;

/// <summary>تنسيق العرض الموحد: تواريخ ميلادية وأرقام لاتينية مهما كانت لغة الخادم.</summary>
public static class ModFormat
{
    static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public static string Date(DateTime? d) => d?.ToString("yyyy/MM/dd", C) ?? "—";
    public static string Date(DateOnly? d) => d?.ToString("yyyy/MM/dd", C) ?? "—";
    public static string DateTime(DateTime? d) => d?.ToString("yyyy/MM/dd HH:mm", C) ?? "—";
    public static string Num(long? n) => n?.ToString("#,0", C) ?? "—";
    public static string Num(decimal? n) => n?.ToString("#,0.##", C) ?? "—";
    public static string Bytes(long n) => n < 1024 ? $"{n} B" : n < 1048576 ? (n / 1024d).ToString("0", C) + " KB" : (n / 1048576d).ToString("0.0", C) + " MB";
    public static string TodayIso() => System.DateTime.Today.ToString("yyyy-MM-dd", C);

    /// <summary>«قبل 5 د». الوقت بتوقيت الخادم، وUTC إن كان نوعه Utc.</summary>
    public static string Ago(DateTime? d)
    {
        if (d is not { } at) return "—";
        var s = ((at.Kind == DateTimeKind.Utc ? System.DateTime.UtcNow : System.DateTime.Now) - at).TotalSeconds;
        return s < 60 ? "الآن" : s < 3600 ? $"قبل {(int)(s / 60)} د" : s < 86400 ? $"قبل {(int)(s / 3600)} س" : s < 86400 * 30 ? $"قبل {(int)(s / 86400)} يوم" : Date(at);
    }

    /// <summary>أول حرفين من الاسم للصورة الرمزية.</summary>
    public static string Initials(string? name)
    {
        var words = (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(w => w.SkipWhile(c => !char.IsLetter(c)).FirstOrDefault()).Where(c => c != 0).Take(2).ToArray();
        return words.Length == 0 ? "؟" : string.Concat(words);
    }
}

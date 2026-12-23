using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Mod.Ui;
using Playground;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
// SessionSeconds قصيرة عند تجربة تحذير الجلسة
var session = TimeSpan.FromSeconds(builder.Configuration.GetValue("SessionSeconds", 1800));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o => { o.LoginPath = "/Home/Login"; o.ExpireTimeSpan = session; o.SlidingExpiration = true; });
builder.Services.AddAuthorization();
builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddModUi<GalleryShell>(o =>
{
    o.SystemName = "معرض المكونات";
    o.StoragePrefix = "gallery";
    o.IncidentPrefix = "GAL";
    o.ErrorReportUrl = "~/Home/ClientError";
});

var app = builder.Build();
if (builder.Configuration["PathBase"] is { Length: > 0 } pathBase) app.UsePathBase(pathBase);
app.Use((c, next) =>
{
    // نفس سياسة أنظمتنا: لا سكربت داخل الصفحة ولا ملفات خارجية
    c.Response.Headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self'";
    return next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapDefaultControllerRoute();
app.MapModUi();
app.Run();

public partial class Program;

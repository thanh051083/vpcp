using VPCP.Infrastructure;
using VPCP.Infrastructure.Data;
using VPCP.Infrastructure.Middleware;
using VPCP.Web.Resources;
using VPCP.Web.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Serilog;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

// Serilog — configured entirely from appsettings.json
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .CreateLogger();

builder.Host.UseSerilog();

// Infrastructure services (DB, Identity, Authorization, etc.)
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
// PhieuXuatPdfService removed (TPL-05): PDF export replaced by DOCX via IDocxExportService
builder.Services.AddTransient<ThongKeExcelService>();
builder.Services.AddScoped<IDocxExportService, DocxExportService>();
// i18n: localization services (D-08)
builder.Services.AddLocalization(options => options.ResourcesPath = "");

builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
    {
        options.DataAnnotationLocalizerProvider = (type, factory) =>
            factory.Create(typeof(SharedResources));
    });

var supportedCultures = new[] { new CultureInfo("vi-VN"), new CultureInfo("en-US") };
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("vi-VN");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
    options.RequestCultureProviders.Insert(0, new UserCultureProvider()); // D-14: FIRST in chain
});

builder.Services.AddRazorPages();

// Persist Data Protection keys to disk so antiforgery tokens survive IIS app pool restarts
var keysDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtection-Keys");
Directory.CreateDirectory(keysDir);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
    .SetApplicationName("VPCP_Portal");

// Configure antiforgery for HTTPS behind IIS
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// Trust IIS to set the scheme correctly (InProcess hosting)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

var app = builder.Build();

// CLI: dotnet run -- --migrate | --seed | --fixup
var cliCommands = new[] { "--migrate", "--seed", "--fixup", "--reseed", "--dbinit" };
if (args.Length > 0 && args.Any(a => cliCommands.Contains(a, StringComparer.OrdinalIgnoreCase)))
{
    using var scope = app.Services.CreateScope();
    var exitCode = await DbSeeder.RunCliAsync(scope.ServiceProvider, args);
    return;
}

// ── Error handling pipeline (order matters!) ──
//
// UseExceptionHandler MUST be the very first middleware to catch ALL unhandled
// exceptions — including those from Authentication (SecurityStampValidator queries DB),
// Session, TenantResolution, etc.
//
// In Development, ASP.NET Core auto-adds DeveloperExceptionPage BEFORE everything.
// We do NOT use it — our ErrorController shows technical details in Development mode
// with a much better UX than the raw stack trace page.
//
// Pipeline:
//   UseExceptionHandler (outermost catcher → /Error/Handle)
//     UseStatusCodePages (404, 403, etc.)
//       ErrorLoggingMiddleware (best-effort DB log, then re-throw)
//         UseSession, UseAuthentication, TenantResolution, etc.
//           Controller action

// UseExceptionHandler with path — renders our friendly ErrorController.
// In Development, .NET auto-adds DeveloperExceptionPage which sits OUTSIDE this.
// To ensure our error page ALWAYS wins (including DB-down scenarios), we also add
// a catch-all middleware before everything else that handles exceptions the
// DeveloperExceptionPage would normally show.
// Forward headers from IIS/reverse proxy (required for HTTPS behind IIS, anti-forgery tokens)
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

app.UseExceptionHandler("/Error/Handle");
app.UseStatusCodePagesWithReExecute("/Error/Status/{0}");

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// Error logging — inside UseExceptionHandler so re-throws are caught and rendered.
// When DB is down, WriteErrorLogAsync fails silently (internal try/catch) and the
// exception still propagates to UseExceptionHandler for the friendly error page.
app.UseMiddleware<VPCP.Infrastructure.Middleware.ErrorLoggingMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRouting();
app.UseSession();

// Tenant resolution — after authentication, before authorization.
// Both Authentication and TenantResolution query DB. When DB is down:
// - Authentication: SecurityStampValidator throws → caught by UseExceptionHandler
// - TenantResolution: has internal try/catch + skips /Error/* paths
app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseRequestLocalization();   // D-15: after Auth+Tenant, before Authz
app.UseAuthorization();

app.UseSerilogRequestLogging();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.MapRazorPages();

app.Run();

// Make Program accessible to integration tests
public partial class Program { }

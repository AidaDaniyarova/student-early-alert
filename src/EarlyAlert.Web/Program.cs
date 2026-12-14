using EarlyAlert.Application;
using EarlyAlert.Infrastructure;
using EarlyAlert.Infrastructure.Identity;
using EarlyAlert.Infrastructure.Persistence;
using EarlyAlert.Web.Api;
using EarlyAlert.Web.Background;
using EarlyAlert.Web.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Background work (the risk assessment worker) has no request culture, so set the process default too.
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = new System.Globalization.CultureInfo("en-GB");
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = new System.Globalization.CultureInfo("en-GB");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddDefaultIdentity<ApplicationUser>(o =>
    {
        o.SignIn.RequireConfirmedAccount = false;
        o.Password.RequiredLength = 8;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();

builder.Services.AddDatabaseDeveloperPageExceptionFilter();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Info.Title = "Student Early Alert integration API";
    doc.Info.Description = "Send the X-Api-Key header with every request.";
    return Task.CompletedTask;
}));

// Compress dynamic responses (HTML, JSON). Static files are pre-compressed at build time by MapStaticAssets.
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true; // see docs/adr/0003-performance.md for the BREACH trade-off
    o.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
    o.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
});
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(o =>
    o.Level = System.IO.Compression.CompressionLevel.Fastest);

// MiniProfiler: per-request timings and every SQL statement, visible to admins only (corner widget + /profiler/results-index).
builder.Services.AddMiniProfiler(o =>
{
    o.RouteBasePath = "/profiler";
    o.ShouldProfile = req => req.HttpContext.User.IsInRole(Roles.Admin);
    o.ResultsAuthorize = req => req.HttpContext.User.IsInRole(Roles.Admin);
    o.ResultsListAuthorize = req => req.HttpContext.User.IsInRole(Roles.Admin);
    o.ColorScheme = StackExchange.Profiling.ColorScheme.Auto;
}).AddEntityFramework();

if (builder.Configuration.GetValue("RiskAssessment:Enabled", true))
    builder.Services.AddHostedService<RiskAssessmentWorker>();

var app = builder.Build();

// Apply migrations and seed demo data when configured (on in Development and Docker).
// Runs before the host starts, so the risk assessment worker always sees a ready database.
if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    if (app.Configuration.GetValue("Database:SeedDemoData", false))
        await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// UK university: format dates and numbers as en-GB regardless of the server's locale.
app.UseResponseCompression();
app.UseRequestLocalization("en-GB");
app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiniProfiler(); // after authentication, so ShouldProfile can see the user's roles
app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/health");
app.MapOpenApi();
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/openapi/v1.json", "Integration API v1");
    o.RoutePrefix = "swagger";
});
app.MapIntegrationApi();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();

public partial class Program;

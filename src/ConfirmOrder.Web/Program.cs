using System.Diagnostics;
using System.Net.NetworkInformation;
using ConfirmOrder.BLL;
using ConfirmOrder.DAL;
using ConfirmOrder.DAL.Data;
using ConfirmOrder.Shared.Options;
using ConfirmOrder.Web.Middleware;
using ConfirmOrder.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.AddDataAccessLayer(builder.Configuration);
builder.Services.AddBusinessLogicLayer(builder.Configuration);
builder.Services.AddScoped<IWebCookieAuthService, WebCookieAuthService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.ExpireTimeSpan = TimeSpan.FromDays(1);
    });

builder.Services.AddControllersWithViews();

var app = builder.Build();

ApplyDatabaseMigrations(app.Services);
TryEnsureWhatsAppGatewayProcessRunning(app.Environment.ContentRootPath);
ConfigurePipeline(app);

app.Run();

static void ApplyDatabaseMigrations(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

static void TryEnsureWhatsAppGatewayProcessRunning(string contentRootPath)
{
    const int gatewayPort = 3005;

    try
    {
        var gatewayScript = Path.GetFullPath(Path.Combine(contentRootPath, "..", "ConfirmOrder.WhatsAppGateway", "server.js"));
        if (!File.Exists(gatewayScript))
            return;

        var isRunning = IPGlobalProperties.GetIPGlobalProperties()
            .GetActiveTcpListeners()
            .Any(ep => ep.Port == gatewayPort);

        if (isRunning)
            return;

        var startInfo = new ProcessStartInfo
        {
            FileName = "node",
            Arguments = $"\"{gatewayScript}\"",
            WorkingDirectory = Path.GetDirectoryName(gatewayScript)!,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        Process.Start(startInfo);
    }
    catch
    {
        // Ignore if Node.js is not installed or gateway is already running
    }
}

static void ConfigurePipeline(WebApplication app)
{
    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Home/Error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    app.UseRouting();

    app.UseAuthentication();
    app.UseMiddleware<WebTenantMiddleware>();
    app.UseAuthorization();

    app.MapStaticAssets();

    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Dashboard}/{action=Index}/{id?}")
        .WithStaticAssets();
}

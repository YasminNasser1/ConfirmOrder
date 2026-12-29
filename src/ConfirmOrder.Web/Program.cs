using System.Diagnostics;
using System.Net.NetworkInformation;
using ConfirmOrder.BLL;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL;
using ConfirmOrder.DAL.Data;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Enums;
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

ApplyDatabaseMigrations(app.Services, app.Configuration);
TryEnsureWhatsAppGatewayProcessRunning(app.Environment.ContentRootPath);
ConfigurePipeline(app);

app.Run();

static void ApplyDatabaseMigrations(IServiceProvider services, IConfiguration configuration)
{
    using var scope = services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    if (!db.Users.Any(u => u.Role == UserRole.SuperAdmin))
    {
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var adminEmail = (configuration["Admin:Email"] ?? "admin@confirmorder.com").Trim().ToLowerInvariant();
        var adminPassword = configuration["Admin:Password"] ?? "Admin@2026!";

        if (!db.Users.Any(u => u.Email == adminEmail))
        {
            db.Users.Add(new User
            {
                TenantId = null,
                FullName = "ConfirmOrder Admin",
                Email = adminEmail,
                PasswordHash = hasher.HashPassword(adminPassword),
                Role = UserRole.SuperAdmin,
                IsActive = true
            });
            db.SaveChanges();
        }
    }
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

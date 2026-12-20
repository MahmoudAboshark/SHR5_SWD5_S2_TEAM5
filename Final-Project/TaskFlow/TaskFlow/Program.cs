using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.Services;

var builder = WebApplication.CreateBuilder(args);

// MVC: controllers + Razor views (no REST API layer)
builder.Services.AddControllersWithViews();

// Localization (point 7): English and Arabic strings live in Resources/SharedResource.resx and
// Resources/SharedResource.ar.resx. Arabic is the default for a first-time visitor and the choice
// is remembered in a cookie (set by LanguageController).
// The marker class TaskFlow.Resources.SharedResource matches Resources/SharedResource.resx,
// so no ResourcesPath is needed here.
builder.Services.AddLocalization();

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var supported = new List<CultureInfo> { new("ar"), new("en") };
    // Times show as 12-hour "hh:mm AM/PM" in both languages (Arabic would otherwise print the AM/PM marks as ص/م)
    foreach (var culture in supported)
    {
        culture.DateTimeFormat.AMDesignator = "AM";
        culture.DateTimeFormat.PMDesignator = "PM";
    }

    options.DefaultRequestCulture = new RequestCulture("ar", "ar");
    options.SupportedCultures = supported;
    options.SupportedUICultures = supported;

    // Only the AR/EN switch decides: Arabic for a first-time visitor, whatever the browser asks for
    options.RequestCultureProviders.Clear();
    options.RequestCultureProviders.Add(new CookieRequestCultureProvider());
});

// Database (SQL Server). Set ConnectionStrings:DefaultConnection in appsettings.json / appsettings.Development.json
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' was not found. Copy appsettings.example.json to appsettings.Development.json and edit it.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

// Application services (controllers call these directly through dependency injection)
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<ITeamMemberService, TeamMemberService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IAppEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<IVerificationCodeService, VerificationCodeService>();
builder.Services.AddScoped<IAccountActivationService, AccountActivationService>();
builder.Services.AddScoped<IInviteService, InviteService>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<IAttachmentService, AttachmentService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<ITaskReminderService, TaskReminderService>();
builder.Services.AddHostedService<TaskReminderBackgroundService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddHostedService<AttendanceReminderService>();
builder.Services.AddScoped<ITeamworkService, TeamworkService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

// Cookie authentication
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Home/AccessDenied";
        options.Cookie.Name = "TaskFlow.Auth";
        options.Cookie.HttpOnly = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;

        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
            else
                context.Response.Redirect(context.RedirectUri);

            return Task.CompletedTask;
        };

        // AJAX calls (the Kanban drag and drop) get a 401 instead of a redirect to the login page
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            else
                context.Response.Redirect(context.RedirectUri);

            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();

TaskFlow.AppClock.Configure(builder.Configuration["App:TimeZone"]);
var app = builder.Build();

// Development only: reset the database and create the admin (needs Seed:AdminPassword). Run `dotnet ef database update --project TaskFlow` first.
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await DevDatabaseReset.RunAsync(db, builder.Configuration, app.Logger);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex,
            "Development reset failed. Is the database created? Run: dotnet ef database update --project TaskFlow");
    }
}

// Hosting: apply pending EF migrations when the app starts. Off by default; turn it on with the
// setting Database:MigrateOnStartup=true (environment variable Database__MigrateOnStartup=true).
if (builder.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        app.Logger.LogInformation("Database migrations applied.");
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Applying migrations on startup failed.");
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Empty 404 / 403 / 500 responses get a real page (Home/StatusPage) that keeps the status code
app.UseStatusCodePagesWithReExecute("/Home/StatusPage", "?code={0}");

// Profile pictures are uploaded while the app runs, and MapStaticAssets only serves files that existed
// at publish time. So /uploads/avatars is served straight from disk. Only that folder: task attachments
// live next to it and must stay behind the permission check in AttachmentsController.
var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var avatarFolder = Path.Combine(webRoot, "uploads", "avatars");
Directory.CreateDirectory(avatarFolder);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(avatarFolder),
    RequestPath = "/uploads/avatars"
});

// Reads the AR/EN cookie (or the browser language) and sets the culture for this request
app.UseRequestLocalization();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
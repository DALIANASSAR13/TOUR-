using AutoMapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TourGuide.BLL;
using TourGuide.BLL.Domain;
using TourGuide.BLL.Options;
using TourGuide.BLL.Services.Account;
using TourGuide.BLL.Services.Interfaces;
using TourGuide.DAL;
using TourGuide.DAL.Data;
using TourGuide.DAL.Data.Seed;
using TourGuide.DAL.Entities;
using TourGuide.PL.Services;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");




// Layers: DAL (DbContext, repositories, Unit of Work) and BLL (services, validators, options).
builder.Services.AddDataAccess(builder.Configuration);
builder.Services.AddBusinessLogic(builder.Configuration);
// Uploaded files live outside wwwroot (NFR-02). A relative RootPath is placed under the content root.
builder.Services.PostConfigure<FileStorageOptions>(options =>
    options.RootPath = Path.Combine(builder.Environment.ContentRootPath, options.RootPath));

// AutoMapper profiles from BLL (entity <-> DTO) and PL (DTO <-> ViewModel).
builder.Services.AddAutoMapper(typeof(TourGuide.BLL.DependencyInjection).Assembly, typeof(Program).Assembly);

// Identity: hashed passwords (NFR-03) and roles (NFR-01).
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();
// // 
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";

    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddHostedService<ExpiredBookingHostedService>();

// Every POST must carry the anti-forgery token.
builder.Services.AddScoped<TourGuide.PL.Filters.GuideApprovalFilter>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.AddService<TourGuide.PL.Filters.GuideApprovalFilter>();
});

var app = builder.Build();




if (app.Environment.IsDevelopment())
{
    // A missing or wrong mapping fails here, at startup.
    app.Services.GetRequiredService<IMapper>().ConfigurationProvider.AssertConfigurationIsValid();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Admin account (roles, languages and specializations are seeded by the migration).
try
{
    using var scope = app.Services.CreateScope();

    var services = scope.ServiceProvider;

    var context = services.GetRequiredService<AppDbContext>();

    // Apply pending database migrations
    await context.Database.MigrateAsync();

    // Seed admin account
    await AdminSeeder.SeedAsync(
        services,
        app.Configuration,
        app.Logger
    );

    // Seed demo data only when explicitly enabled
    if (app.Configuration.GetValue<bool>("Seed:DemoData"))
    {
        var storage = app.Configuration
            .GetSection(FileStorageOptions.SectionName)
            .Get<FileStorageOptions>() ?? new FileStorageOptions();

        await DemoDataSeeder.SeedAsync(
            services,
            new DemoSeedSettings(
                Password: app.Configuration["Seed:DemoPassword"]
                    ?? throw new InvalidOperationException(
                        "Set Seed:DemoPassword in configuration."
                    ),
                UploadsRootPath: Path.Combine(
                    app.Environment.ContentRootPath,
                    storage.RootPath
                ),
                HoursPerDay: BookingRules.HoursPerDay,
                PendingExpiryHours: BookingRules.PendingExpiryHours,
                PaymentWindowHours: BookingRules.PaymentWindowHours
            ),
            app.Logger
        );
    }
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Database migration or seeding failed.");
    throw;
}
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
